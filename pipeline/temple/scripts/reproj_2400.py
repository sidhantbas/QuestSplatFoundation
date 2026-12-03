#!/usr/bin/env python3
"""Stage B2/B3 checks for the 2400 px frames and scaled model (read-only).

  python reproj_2400.py verify --model 03_colmap/sparse_2400_txt/0 --frames 02_frames_2400 \
      --orig-frames 03_colmap/images_with_colonnade --names a,b,c,d,e
      1. same source frame: the 2400 frame downscaled to 1600x900 vs the original frame (PSNR)
      2. reprojection: COLMAP 3D points projected with the scaled OPENCV camera vs the scaled keypoints, and an image
         check: the 1600 px patch around each keypoint (upsampled x1.5) is matched by NCC in the 2400 px frame
         within +-4 px of the projected point; the offset is the image-space reprojection error
  python reproj_2400.py errors --model DIR --out CSV
      per-image mean reprojection error (px) of all its 3D-point observations
"""
import argparse
import csv
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def read_model(d):
    d = Path(d)
    cam = None
    for l in open(d / "cameras.txt"):
        if l.startswith("#") or not l.strip():
            continue
        f = l.split()
        cam = (f[1], int(f[2]), int(f[3]), np.array(list(map(float, f[4:]))))
    pts = {}
    for l in open(d / "points3D.txt"):
        if l.startswith("#") or not l.strip():
            continue
        f = l.split()
        pts[int(f[0])] = np.array(list(map(float, f[1:4])))
    lines = [l for l in open(d / "images.txt").read().splitlines() if not l.startswith("#")]
    ims = {}
    for i in range(0, len(lines), 2):
        f = lines[i].split()
        if not f:
            continue
        w, x, y, z = map(float, f[1:5])
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        t = np.array(list(map(float, f[5:8])))
        k = lines[i + 1].split()
        xy = np.array(list(map(float, k))).reshape(-1, 3) if k else np.zeros((0, 3))
        ims[f[9]] = (R, t, xy)
    return cam, pts, ims


def project(cam, R, t, X):
    model, W, H, p = cam
    pc = X @ R.T + t
    x, y = pc[:, 0] / pc[:, 2], pc[:, 1] / pc[:, 2]
    if model == "OPENCV":
        fx, fy, cx, cy, k1, k2, p1, p2 = p
        r2 = x * x + y * y
        rad = 1 + k1 * r2 + k2 * r2 * r2
        xd = x * rad + 2 * p1 * x * y + p2 * (r2 + 2 * x * x)
        yd = y * rad + p1 * (r2 + 2 * y * y) + 2 * p2 * x * y
    else:
        fx, fy, cx, cy = p[:4]
        xd, yd = x, y
    return np.stack([fx * xd + cx, fy * yd + cy], 1)


def per_image_errors(cam, pts, ims):
    out = {}
    for n, (R, t, xy) in ims.items():
        m = xy[:, 2] >= 0
        if not m.any():
            out[n] = (float("nan"), 0)
            continue
        X = np.array([pts[int(i)] for i in xy[m, 2] if int(i) in pts])
        obs = np.array([xy[j, :2] for j in np.flatnonzero(m) if int(xy[j, 2]) in pts])
        e = np.linalg.norm(project(cam, R, t, X) - obs, axis=1)
        out[n] = (float(e.mean()), len(e))
    return out


def ncc_offset(big, small_up, cx, cy, r=4, half=10):
    best, bo = -2, (0, 0)
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            x0, y0 = int(round(cx)) + dx - half, int(round(cy)) + dy - half
            if x0 < 0 or y0 < 0 or x0 + 2 * half + 1 > big.shape[1] or y0 + 2 * half + 1 > big.shape[0]:
                return None
            p = big[y0:y0 + 2 * half + 1, x0:x0 + 2 * half + 1]
            a, b = p - p.mean(), small_up - small_up.mean()
            v = (a * b).sum() / (np.sqrt((a * a).sum() * (b * b).sum()) + 1e-9)
            if v > best:
                best, bo = v, (dx, dy)
    return bo, best


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("mode", choices=["verify", "errors"])
    ap.add_argument("--model", required=True)
    ap.add_argument("--frames")
    ap.add_argument("--orig-frames")
    ap.add_argument("--orig-model", default="03_colmap/sparse_with_colonnade_txt/0")
    ap.add_argument("--names")
    ap.add_argument("--out")
    a = ap.parse_args()
    cam, pts, ims = read_model(a.model)
    if a.mode == "errors":
        e = per_image_errors(cam, pts, ims)
        with open(a.out, "w", newline="") as fh:
            w = csv.writer(fh)
            w.writerow(["image", "mean_reproj_px", "n_obs"])
            for n in sorted(e):
                w.writerow([n, round(e[n][0], 4), e[n][1]])
        v = np.array([x[0] for x in e.values()])
        print("per-image mean reprojection error: median %.3f px, max %.3f px, images %d" % (np.median(v), v.max(), len(v)))
        return
    ocam, _, oims = read_model(a.orig_model)
    s = cam[3][0] / ocam[3][0]
    rng = np.random.default_rng(0)
    for n in a.names.split(","):
        n = n if n.endswith(".jpg") else n + ".jpg"
        big = np.asarray(Image.open(Path(a.frames) / n).convert("L"), dtype=np.float32)
        orig_img = Image.open(Path(a.orig_frames) / n).convert("L")
        small = np.asarray(orig_img, dtype=np.float32)
        down = np.asarray(Image.open(Path(a.frames) / n).convert("L").resize(orig_img.size, Image.LANCZOS), dtype=np.float32)
        mse = ((down - small) ** 2).mean()
        same_psnr = 10 * np.log10(255 ** 2 / max(mse, 1e-9))
        R, t, xy = ims[n]
        m = np.flatnonzero(xy[:, 2] >= 0)
        X = np.array([pts[int(xy[j, 2])] for j in m])
        proj = project(cam, R, t, X)
        geo = np.linalg.norm(proj - xy[m, :2], axis=1)
        _, _, oxy = oims[n]
        sel = rng.choice(len(m), size=min(150, len(m)), replace=False)
        offs = []
        up = Image.fromarray(small).resize((int(small.shape[1] * s), int(small.shape[0] * s)), Image.BICUBIC)
        up = np.asarray(up, dtype=np.float32)
        for k in sel:
            ox, oy = oxy[m[k], 0] * s, oxy[m[k], 1] * s  # keypoint in upsampled-original coords
            hx, hy = int(round(ox - 0.5)), int(round(oy - 0.5))
            if hx < 12 or hy < 12 or hx + 12 > up.shape[1] or hy + 12 > up.shape[0]:
                continue
            patch = up[hy - 10:hy + 11, hx - 10:hx + 11]
            if patch.std() < 8:
                continue
            r = ncc_offset(big, patch, proj[k, 0] - 0.5, proj[k, 1] - 0.5)
            if r and r[1] > 0.8:
                offs.append(np.hypot(*r[0]))
        print("%s: same-frame PSNR (2400->1600 vs original) %.2f dB | geometric reproj %.3f px (n=%d) | "
              "image-matched offset median %.2f px, p90 %.2f px (n=%d patches)" %
              (n, same_psnr, geo.mean(), len(geo), np.median(offs), np.percentile(offs, 90), len(offs)))


if __name__ == "__main__":
    main()
