#!/usr/bin/env python3
"""CPU Gaussian-splat renderer (3DGS / gsplat-style forward pass) for evaluating cleaned splats.

Brush only renders eval images during training, so this renders any .ply from COLMAP cameras:
EWA projection with a 0.3 px low-pass on the 2D covariance, SH degree 0-3 colour (+0.5, clamped at 0),
16x16 tiles, front-to-back alpha compositing (alpha = min(0.99, o*exp(-0.5 d^T C d)), skip < 1/255,
stop when transmittance < 1e-4), black background. Validated against Brush's own eval renders.

Library use: load_splats(), load_cameras(), render(splats, cam) -> (rgb float [H,W,3], alpha [H,W]).

CLI:
  python render_splat.py <ply> --cameras <colmap_txt_dir> --names a,b,c --out <dir>      # save PNGs
  python render_splat.py <ply> --cameras <dir> --eval-list <file|dir> --gt <images_dir> \
        --csv out.csv [--mask-from <ply>] [--save-dir <dir>]                               # PSNR table
"""
import argparse
import csv
import math
import time
from pathlib import Path

import numpy as np
from numba import njit, prange
from plyfile import PlyData
from PIL import Image

SH_C0 = 0.28209479177387814
SH_C1 = 0.4886025119029199
SH_C2 = (1.0925484305920792, -1.0925484305920792, 0.31539156525252005, -1.0925484305920792, 0.5462742152960396)
SH_C3 = (-0.5900435899266435, 2.890611442640554, -0.4570457994644658, 0.3731763325901154,
         -0.4570457994644658, 1.445305721320277, -0.5900435899266435)
TILE = 16


def load_splats(path):
    v = PlyData.read(str(path))["vertex"].data
    names = v.dtype.names
    xyz = np.stack([v["x"], v["y"], v["z"]], 1).astype(np.float64)
    opac = 1.0 / (1.0 + np.exp(-v["opacity"].astype(np.float64)))
    scale = np.exp(np.stack([v["scale_%d" % i] for i in range(3)], 1).astype(np.float64))
    q = np.stack([v["rot_%d" % i] for i in range(4)], 1).astype(np.float64)  # w, x, y, z
    q /= np.linalg.norm(q, axis=1, keepdims=True)
    dc = np.stack([v["f_dc_%d" % i] for i in range(3)], 1).astype(np.float64)
    n_rest = sum(1 for n in names if n.startswith("f_rest_"))
    rest = np.stack([v["f_rest_%d" % i] for i in range(n_rest)], 1).astype(np.float64) if n_rest else np.zeros((len(v), 0))
    k = n_rest // 3  # coefficients per channel beyond DC; layout is channel-major [c*k + j]
    sh = np.zeros((len(v), k + 1, 3))
    sh[:, 0, :] = dc
    for c in range(3):
        sh[:, 1:, c] = rest[:, c * k:(c + 1) * k]
    return {"xyz": xyz, "opacity": opac, "scale": scale, "quat": q, "sh": sh}


def load_cameras(model_dir):
    model_dir = Path(model_dir)
    cams = {}
    for l in open(model_dir / "cameras.txt"):
        if l.startswith("#") or not l.strip():
            continue
        f = l.split()
        if f[1] != "PINHOLE":
            raise SystemExit("renderer expects undistorted PINHOLE cameras, got %s" % f[1])
        cams[f[0]] = tuple(map(float, f[2:8]))
    lines = [l for l in open(model_dir / "images.txt").read().splitlines() if l and not l.startswith("#")]
    out = {}
    for a in lines[0::2]:
        f = a.split()
        w, x, y, z = map(float, f[1:5])
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        t = np.array(list(map(float, f[5:8])))
        W, H, fx, fy, cx, cy = cams[f[8]]
        out[f[9].rsplit(".", 1)[0]] = {"R": R, "t": t, "W": int(W), "H": int(H), "fx": fx, "fy": fy, "cx": cx, "cy": cy}
    return out


def sh_colour(sh, dirs):
    deg_coeffs = sh.shape[1]
    x, y, z = dirs[:, 0:1], dirs[:, 1:2], dirs[:, 2:3]
    c = SH_C0 * sh[:, 0]
    if deg_coeffs > 1:
        c = c - SH_C1 * y * sh[:, 1] + SH_C1 * z * sh[:, 2] - SH_C1 * x * sh[:, 3]
    if deg_coeffs > 4:
        xx, yy, zz, xy, yz, xz = x * x, y * y, z * z, x * y, y * z, x * z
        c = (c + SH_C2[0] * xy * sh[:, 4] + SH_C2[1] * yz * sh[:, 5] + SH_C2[2] * (2 * zz - xx - yy) * sh[:, 6]
             + SH_C2[3] * xz * sh[:, 7] + SH_C2[4] * (xx - yy) * sh[:, 8])
        if deg_coeffs > 9:
            c = (c + SH_C3[0] * y * (3 * xx - yy) * sh[:, 9] + SH_C3[1] * xy * z * sh[:, 10]
                 + SH_C3[2] * y * (4 * zz - xx - yy) * sh[:, 11] + SH_C3[3] * z * (2 * zz - 3 * xx - 3 * yy) * sh[:, 12]
                 + SH_C3[4] * x * (4 * zz - xx - yy) * sh[:, 13] + SH_C3[5] * z * (xx - yy) * sh[:, 14]
                 + SH_C3[6] * x * (xx - 3 * yy) * sh[:, 15])
    return np.maximum(c + 0.5, 0.0)


def project(s, cam, eps2d=0.3, near=0.01):
    R, t = cam["R"], cam["t"]
    pc = s["xyz"] @ R.T + t
    z = pc[:, 2]
    keep = z > near
    idx = np.nonzero(keep)[0]
    pc, z = pc[idx], z[idx]
    fx, fy, cx, cy, W, H = cam["fx"], cam["fy"], cam["cx"], cam["cy"], cam["W"], cam["H"]
    q = s["quat"][idx]
    w, x, y, zq = q[:, 0], q[:, 1], q[:, 2], q[:, 3]
    Rq = np.empty((len(idx), 3, 3))
    Rq[:, 0, 0] = 1 - 2 * (y * y + zq * zq); Rq[:, 0, 1] = 2 * (x * y - w * zq); Rq[:, 0, 2] = 2 * (x * zq + w * y)
    Rq[:, 1, 0] = 2 * (x * y + w * zq); Rq[:, 1, 1] = 1 - 2 * (x * x + zq * zq); Rq[:, 1, 2] = 2 * (y * zq - w * x)
    Rq[:, 2, 0] = 2 * (x * zq - w * y); Rq[:, 2, 1] = 2 * (y * zq + w * x); Rq[:, 2, 2] = 1 - 2 * (x * x + y * y)
    M = Rq * s["scale"][idx][:, None, :]
    cov3 = M @ M.transpose(0, 2, 1)
    covc = R[None] @ cov3 @ R.T[None]
    tanx, tany = 0.5 * W / fx, 0.5 * H / fy
    tx = np.clip(pc[:, 0] / z, -1.3 * tanx, 1.3 * tanx) * z
    ty = np.clip(pc[:, 1] / z, -1.3 * tany, 1.3 * tany) * z
    J = np.zeros((len(idx), 2, 3))
    J[:, 0, 0] = fx / z; J[:, 0, 2] = -fx * tx / (z * z)
    J[:, 1, 1] = fy / z; J[:, 1, 2] = -fy * ty / (z * z)
    cov2 = J @ covc @ J.transpose(0, 2, 1)
    a = cov2[:, 0, 0] + eps2d
    b = cov2[:, 0, 1]
    c = cov2[:, 1, 1] + eps2d
    det = a * c - b * b
    ok = det > 0
    mid = 0.5 * (a + c)
    lam = mid + np.sqrt(np.maximum(0.1, mid * mid - det))
    radius = np.ceil(3.0 * np.sqrt(lam))
    u = fx * pc[:, 0] / z + cx
    v = fy * pc[:, 1] / z + cy
    ok &= (u + radius > 0) & (u - radius < W) & (v + radius > 0) & (v - radius < H) & (radius > 0)
    sel = np.nonzero(ok)[0]
    gi = idx[sel]
    camc = -R.T @ t
    d = s["xyz"][gi] - camc
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    col = sh_colour(s["sh"][gi], d)
    det_s = det[sel]
    conic = np.stack([c[sel] / det_s, -b[sel] / det_s, a[sel] / det_s], 1)
    return (u[sel].astype(np.float32), v[sel].astype(np.float32), z[sel].astype(np.float32),
            radius[sel].astype(np.int32), conic.astype(np.float32), col.astype(np.float32),
            s["opacity"][gi].astype(np.float32))


@njit(cache=True)
def _count(u, v, r, tw, th, order):
    n = 0
    for k in range(order.shape[0]):
        i = order[k]
        x0 = max(int(math.floor((u[i] - r[i]) / 16.0)), 0); x1 = min(int(math.floor((u[i] + r[i]) / 16.0)), tw - 1)
        y0 = max(int(math.floor((v[i] - r[i]) / 16.0)), 0); y1 = min(int(math.floor((v[i] + r[i]) / 16.0)), th - 1)
        if x1 >= x0 and y1 >= y0:
            n += (x1 - x0 + 1) * (y1 - y0 + 1)
    return n


@njit(cache=True)
def _emit(u, v, r, tw, th, order, tiles, gids):
    n = 0
    for k in range(order.shape[0]):
        i = order[k]
        x0 = max(int(math.floor((u[i] - r[i]) / 16.0)), 0); x1 = min(int(math.floor((u[i] + r[i]) / 16.0)), tw - 1)
        y0 = max(int(math.floor((v[i] - r[i]) / 16.0)), 0); y1 = min(int(math.floor((v[i] + r[i]) / 16.0)), th - 1)
        for ty in range(y0, y1 + 1):
            for tx in range(x0, x1 + 1):
                tiles[n] = ty * tw + tx
                gids[n] = i
                n += 1


@njit(parallel=True, cache=True)
def _raster(W, H, tw, th, starts, ends, gids, u, v, conic, col, opac, img, alpha_out):
    for t in prange(tw * th):
        ty0 = (t // tw) * 16
        tx0 = (t % tw) * 16
        s0 = starts[t]
        s1 = ends[t]
        for py in range(ty0, min(ty0 + 16, H)):
            for px in range(tx0, min(tx0 + 16, W)):
                T = 1.0
                cr = 0.0; cg = 0.0; cb = 0.0
                fxp = px + 0.5
                fyp = py + 0.5
                for k in range(s0, s1):
                    g = gids[k]
                    dx = u[g] - fxp
                    dy = v[g] - fyp
                    pw = -0.5 * (conic[g, 0] * dx * dx + conic[g, 2] * dy * dy) - conic[g, 1] * dx * dy
                    if pw > 0.0:
                        continue
                    a = min(0.99, opac[g] * math.exp(pw))
                    if a < 1.0 / 255.0:
                        continue
                    nT = T * (1.0 - a)
                    if nT < 1e-4:
                        break
                    w = a * T
                    cr += col[g, 0] * w; cg += col[g, 1] * w; cb += col[g, 2] * w
                    T = nT
                img[py, px, 0] = cr; img[py, px, 1] = cg; img[py, px, 2] = cb
                alpha_out[py, px] = 1.0 - T


def render(s, cam):
    u, v, z, r, conic, col, opac = project(s, cam)
    W, H = cam["W"], cam["H"]
    tw, th = (W + TILE - 1) // TILE, (H + TILE - 1) // TILE
    order = np.argsort(z, kind="stable").astype(np.int64)
    n = _count(u, v, r, tw, th, order)
    tiles = np.empty(n, np.int64)
    gids = np.empty(n, np.int64)
    _emit(u, v, r, tw, th, order, tiles, gids)
    perm = np.argsort(tiles, kind="stable")  # stable keeps depth order within each tile
    tiles, gids = tiles[perm], gids[perm]
    starts = np.searchsorted(tiles, np.arange(tw * th), "left")
    ends = np.searchsorted(tiles, np.arange(tw * th), "right")
    img = np.zeros((H, W, 3), np.float32)
    alpha = np.zeros((H, W), np.float32)
    _raster(W, H, tw, th, starts, ends, gids, u, v, conic, col, opac, img, alpha)
    return np.clip(img, 0.0, 1.0), alpha


def psnr(a, b, mask=None):
    d = (a - b) ** 2
    if mask is not None:
        if mask.sum() == 0:
            return float("nan")
        mse = float(d[mask].mean())
    else:
        mse = float(d.mean())
    return 10.0 * math.log10(1.0 / mse) if mse > 0 else float("inf")


def to_u8(x):
    return (np.clip(x, 0, 1) * 255.0 + 0.5).astype(np.uint8)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("ply")
    ap.add_argument("--cameras", required=True)
    ap.add_argument("--names", help="comma-separated image names (no extension) to render")
    ap.add_argument("--eval-list", help="file with names, or a directory of <name>.png (e.g. Brush eval dir)")
    ap.add_argument("--gt", help="ground-truth images dir (<name>.jpg)")
    ap.add_argument("--csv")
    ap.add_argument("--out", help="directory to save renders as PNG (with --names)")
    ap.add_argument("--save-dir", help="also save every eval render here")
    ap.add_argument("--alpha-dir", help="save per-frame alpha (npy, float16) here")
    a = ap.parse_args()
    s = load_splats(a.ply)
    cams = load_cameras(a.cameras)
    if a.names:
        out = Path(a.out)
        out.mkdir(parents=True, exist_ok=True)
        for n in a.names.split(","):
            t0 = time.time()
            rgb, alpha = render(s, cams[n])
            Image.fromarray(to_u8(rgb)).save(out / ("%s.png" % n))
            print("%s rendered in %.1fs" % (n, time.time() - t0))
        return
    p = Path(a.eval_list)
    names = sorted(x.stem for x in p.glob("*.png")) if p.is_dir() else [l.strip() for l in open(p) if l.strip()]
    rows = []
    for n in names:
        rgb, alpha = render(s, cams[n])
        gt = np.asarray(Image.open(Path(a.gt) / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255.0
        rows.append((n, psnr(rgb, gt), float((alpha > 0.5).mean())))
        if a.save_dir:
            Path(a.save_dir).mkdir(parents=True, exist_ok=True)
            Image.fromarray(to_u8(rgb)).save(Path(a.save_dir) / ("%s.png" % n))
        if a.alpha_dir:
            Path(a.alpha_dir).mkdir(parents=True, exist_ok=True)
            np.save(Path(a.alpha_dir) / ("%s.npy" % n), alpha.astype(np.float16))
    if a.csv:
        with open(a.csv, "w", newline="") as fh:
            w = csv.writer(fh)
            w.writerow(["image", "psnr_db", "coverage_alpha_gt_0.5"])
            w.writerows((n, round(p_, 3), round(c_, 4)) for n, p_, c_ in rows)
    ps = [r[1] for r in rows]
    print("frames %d  mean PSNR %.2f  median %.2f" % (len(ps), np.mean(ps), np.median(ps)))


if __name__ == "__main__":
    main()
