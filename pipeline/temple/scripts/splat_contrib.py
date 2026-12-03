#!/usr/bin/env python3
"""Per-splat contribution statistics over the training views (library for deblob.py; never edits a .ply).

For every camera, the scene is rasterised exactly like render_splat.render() (same projection, tiles, depth order and
alpha rules). Each pixel is walked twice: pass 1 finds the pixel's surface depth z50 (depth of the splat where the
accumulated alpha first reaches 0.5; +inf if it never does = background pixel), pass 2 credits every splat that
blends into the pixel with its weight w = alpha * T. Per splat, summed over all pixels of all cameras:

  maxw    largest weight it ever has in any pixel (dominance: ~1 for a solid surface splat)
  sumw    total weight (pixels' worth of colour it supplies)
  front   weight it supplies while lying in front of the pixel's surface (z < (1 - margin) z50): haze / floater weight
  bg      weight it supplies over background pixels (alpha never reaches 0.5: thin haze against the sky)
  npix    pixels it touches with alpha >= 1/255
  sky     weight it supplies over pixels that are sky in the real photo (sky_fn(name) -> bool mask): haze against the sky
  nsky    cameras in which it puts > 0.02 weight on photo-sky pixels
  ncam    cameras in which it supplies any weight

Library: contrib_stats(splats, cams, names) -> dict of float32 arrays (len = n splats).
"""
import math
import sys
import time
from pathlib import Path

import numpy as np
from numba import njit, prange

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402


def project_gi(s, cam, eps2d=0.3, near=0.01):
    """render_splat.project() that also returns the global splat index of each projected splat."""
    R, t = cam["R"], cam["t"]
    pc = s["xyz"] @ R.T + t
    z = pc[:, 2]
    idx = np.nonzero(z > near)[0]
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
    det_s = det[sel]
    conic = np.stack([c[sel] / det_s, -b[sel] / det_s, a[sel] / det_s], 1)
    return (idx[sel], u[sel].astype(np.float32), v[sel].astype(np.float32), z[sel].astype(np.float32),
            radius[sel].astype(np.int32), conic.astype(np.float32), s["opacity"][idx[sel]].astype(np.float32))


@njit(parallel=True, cache=True)
def _raster_stats(W, H, tw, starts, ends, gids, u, v, z, conic, opac, margin, sky, e_max, e_sum, e_front, e_bg, e_npix, e_sky):
    for t in prange(starts.shape[0]):
        ty0 = (t // tw) * 16
        tx0 = (t % tw) * 16
        s0 = starts[t]
        s1 = ends[t]
        for py in range(ty0, min(ty0 + 16, H)):
            for px in range(tx0, min(tx0 + 16, W)):
                fxp = px + 0.5
                fyp = py + 0.5
                # pass 1: surface depth (first depth where accumulated alpha reaches 0.5)
                T = 1.0
                z50 = 1e30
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
                        if T > 0.5:
                            z50 = z[g]
                        break
                    if T > 0.5 and nT <= 0.5:
                        z50 = z[g]
                        break
                    T = nT
                bgpix = z50 > 1e29
                skypix = sky[py, px]
                zf = (1.0 - margin) * z50
                # pass 2: credit weights
                T = 1.0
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
                    e_npix[k] += 1.0
                    e_sum[k] += w
                    if w > e_max[k]:
                        e_max[k] = w
                    if skypix:
                        e_sky[k] += w
                    if bgpix:
                        e_bg[k] += w
                    elif z[g] < zf:
                        e_front[k] += w
                    T = nT


def view_stats(s, cam, margin=0.1, sky=None):
    gi, u, v, z, r, conic, opac = project_gi(s, cam)
    W, H = cam["W"], cam["H"]
    tw, th = (W + 15) // 16, (H + 15) // 16
    order = np.argsort(z, kind="stable").astype(np.int64)
    n = rs._count(u, v, r, tw, th, order)
    tiles = np.empty(n, np.int64)
    gids = np.empty(n, np.int64)
    rs._emit(u, v, r, tw, th, order, tiles, gids)
    perm = np.argsort(tiles, kind="stable")
    tiles, gids = tiles[perm], gids[perm]
    starts = np.searchsorted(tiles, np.arange(tw * th), "left")
    ends = np.searchsorted(tiles, np.arange(tw * th), "right")
    e = [np.zeros(n, np.float32) for _ in range(6)]
    if sky is None:
        sky = np.zeros((H, W), np.bool_)
    _raster_stats(W, H, tw, starts, ends, gids, u, v, z, conic, opac, np.float32(margin), sky, *e)
    g = gi[gids]  # global splat index per entry
    N = len(s["opacity"])
    mx = np.zeros(N, np.float32)
    np.maximum.at(mx, g, e[0])
    return mx, np.bincount(g, e[1], N), np.bincount(g, e[2], N), np.bincount(g, e[3], N), np.bincount(g, e[4], N), np.bincount(g, e[5], N)


def contrib_stats(s, cams, names, margin=0.1, verbose=True, sky_fn=None):
    N = len(s["opacity"])
    out = {k: np.zeros(N, np.float64) for k in ("maxw", "sumw", "front", "bg", "npix", "ncam", "sky", "nsky")}
    t0 = time.time()
    for i, n in enumerate(names):
        mx, sw, fr, bg, npx, sk = view_stats(s, cams[n], margin, sky_fn(n) if sky_fn else None)
        out["sky"] += sk
        out["nsky"] += sk > 0.02
        out["maxw"] = np.maximum(out["maxw"], mx)
        out["sumw"] += sw
        out["front"] += fr
        out["bg"] += bg
        out["npix"] += npx
        out["ncam"] += sw > 1e-3
        if verbose and (i % 25 == 0 or i == len(names) - 1):
            print("  contrib %d/%d %s  %.0fs" % (i + 1, len(names), n, time.time() - t0), flush=True)
    return {k: v.astype(np.float32) for k, v in out.items()}
