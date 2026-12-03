#!/usr/bin/env python3
"""Top-down surface height map of a splat in Unity metres (library + CLI; never edits a .ply).

A camera 1000 units above the scene looks straight down Unity -Y with a long lens (effectively orthographic,
parallax < 1 cm per metre of height). Image right = Unity +X, image up = Unity +Z, one pixel = --cell metres.
Every pixel is rasterised like render_splat.render() and reports
  height  Unity Y of the splat where the accumulated alpha first reaches 0.5 (the visible top surface; NaN if never)
  alpha   final accumulated alpha
Splats above --cap metres (Unity Y) are dropped first, so roofs, ceilings and the attic do not hide the floors; walls
and columns show up as their cut tops at <= cap.

  python topdown_depth.py --ply X.ply --transform temple_transform.json --out hm.npz [--cell 0.05] [--cap 3.0]
"""
import argparse
import json
import math
import sys
from pathlib import Path

import numpy as np
from numba import njit, prange

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import splat_contrib as sc  # noqa: E402

D_UNITS = 1000.0


@njit(parallel=True, cache=True)
def _raster_z50(W, H, tw, starts, ends, gids, u, v, z, conic, opac, z50_out, alpha_out):
    for t in prange(starts.shape[0]):
        ty0 = (t // tw) * 16
        tx0 = (t % tw) * 16
        s0 = starts[t]
        s1 = ends[t]
        for py in range(ty0, min(ty0 + 16, H)):
            for px in range(tx0, min(tx0 + 16, W)):
                fxp = px + 0.5
                fyp = py + 0.5
                T = 1.0
                z50 = np.nan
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
                        T = nT
                        break
                    if T > 0.5 and nT <= 0.5:
                        z50 = z[g]
                    T = nT
                z50_out[py, px] = z50
                alpha_out[py, px] = 1.0 - T


def topdown(s, L, t, x0, x1, z0, z1, cell=0.05, cap=None):
    """s: render_splat dict (COLMAP frame); L, t: COLMAP -> Unity (unity = L p + t). Returns (height, alpha, meta);
    height[row, col] with row 0 at z1 (top of the image = +Z max)."""
    k = float(np.linalg.norm(L[1]))
    Q = L / k
    dX, dY, dZ = Q[0], Q[1], Q[2]                     # COLMAP directions of the Unity axes
    Linv = np.linalg.inv(L)
    if cap is not None:
        Uy = s["xyz"] @ L[1] + t[1]
        keep = Uy <= cap
        s = {kk: v[keep] for kk, v in s.items()}
    yc = 1000.0                                         # irrelevant: depth is measured from the camera
    xc, zc = 0.5 * (x0 + x1), 0.5 * (z0 + z1)
    Cu = np.array([xc, yc, zc])
    C = Linv @ (Cu - t) + D_UNITS * dY                  # far above along Unity up
    R = np.stack([dX, -dZ, -dY])
    tc = -R @ C
    W = int(round((x1 - x0) / cell))
    H = int(round((z1 - z0) / cell))
    fx = D_UNITS * k / cell
    cam = {"R": R, "t": tc, "W": W, "H": H, "fx": fx, "fy": fx, "cx": W / 2.0, "cy": H / 2.0}
    gi, u, v, z, r, conic, opac = sc.project_gi(s, cam, eps2d=0.3)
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
    z50 = np.full((H, W), np.nan, np.float32)
    alpha = np.zeros((H, W), np.float32)
    _raster_z50(W, H, tw, starts, ends, gids, u, v, z, conic, opac, z50, alpha)
    # depth (COLMAP units along -Unity up from the camera) -> Unity Y. Camera Unity Y = Cu_y + D*k... compute exactly:
    cam_y = float(L[1] @ C + t[1])
    height = cam_y - z50.astype(np.float64) * k
    meta = {"x0": x0, "x1": x1, "z0": z0, "z1": z1, "cell": cell, "cap": cap,
            "layout": "row 0 = Z max (image top), col 0 = X min; pixel centre X = x0 + (col+0.5)*cell, Z = z1 - (row+0.5)*cell"}
    return height, alpha, meta


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--transform", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--cell", type=float, default=0.05)
    ap.add_argument("--cap", type=float, default=3.0)
    ap.add_argument("--bounds", default="-36,36,-20,24", help="x0,x1,z0,z1 Unity metres")
    a = ap.parse_args()
    T = json.load(open(a.transform))
    M = np.array(T["matrix_colmap_to_unity"])
    s = rs.load_splats(a.ply)
    x0, x1, z0, z1 = map(float, a.bounds.split(","))
    h, al, meta = topdown(s, M[:, :3], M[:, 3], x0, x1, z0, z1, a.cell, a.cap)
    np.savez_compressed(a.out, height=h.astype(np.float32), alpha=al, meta=json.dumps(meta))
    print("height map %dx%d, known %.0f%%" % (h.shape[1], h.shape[0], 100 * np.isfinite(h).mean()))


if __name__ == "__main__":
    main()
