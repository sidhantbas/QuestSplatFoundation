#!/usr/bin/env python3
"""Floor tools (diagnostic, never edits a .ply).

1. Per-frame floor-dominated pixel masks for a splat version:

  python floor_masks.py --ply V.ply --frames @list.txt --alpha-dir <solidity>/alpha --out <solidity>/floor_masks.npz \
      [--surface-layer SURFACE.npz]

   Default floor splats: building splats (centre in footprint, height <= 2.0 level frame, largest axis <= 0.25)
   whose centre is within --floor-h of ground. With --surface-layer, floor splats are instead the splats lying in
   the thin layer of a ground/step surface map (|h - S(x, y)| <= tol, anywhere in xy).
   A pixel is floor-dominated if floor weight >= 0.5 x total alpha.

2. Library: a local ground / step surface map S(x, y) in the level frame, built from a reference version:
   ground_surface(), surface_at(), surface_layer().
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402


def vertical_sigma(s, up_colmap):
    """Std-dev of each splat along the level-frame up axis (thickness of the splat as seen from above)."""
    q = s["quat"]
    w, x, y, z = q[:, 0], q[:, 1], q[:, 2], q[:, 3]
    R = np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], -1),
                  np.stack([2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], -1),
                  np.stack([2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1)], 1)
    proj = np.einsum("nij,i->nj", R, up_colmap)  # up expressed in each splat's local axes
    return np.sqrt(((proj * s["scale"]) ** 2).sum(1))


def ground_surface(al, s, cell=0.05, h_min=-0.3, h_max=0.7, min_opacity=0.3, max_thick=0.03, max_scale=0.25,
                   median_radius=0.1, low_pct=20, obj_above=0.03, obj_mass=5.0, obj_max_cells=None):
    """Local ground / step surface height map from a reference splat set (aligned coords al).

    Scene scale: the walking camera is ~0.17 units above the ground, so 1 unit is roughly 9 m and a litter bin is
    only ~0.07 units tall. Steps:
    1. raw map: per cell, the low_pct percentile of the heights of flat, fairly opaque splats from h_min to h_max
       around the global ground plane. Paving is the lower envelope: objects stand on it, little lies below it.
    2. surface S: median of the raw map within median_radius. A median keeps straight step edges but removes small
       raised blobs (a cell fully covered by a bin, whose own low percentile is the bin), so S is the ground under them.
    3. object cells: opaque splat mass (sum of opacity, splats <= max_scale) between obj_above and 0.4 above S
       exceeding obj_mass (a bin cell is ~11-24, open paving < 2); dilated by one cell. Something stands there.
       obj_max_cells: keep only connected object clusters of at most this many cells (bin, rack, bench, bush,
       person); larger clusters are built structure (curved stage steps, wing-end steps) and stay surface.
    Empty cells take the nearest known cell within 3 cells; cells further away stay NaN (no surface known)."""
    c, A, ground = tf.level_frame()
    th = vertical_sigma(s, A[2])
    h = al[:, 2]
    m = (s["opacity"] > min_opacity) & (th <= max_thick) & (s["scale"].max(1) <= max_scale) & \
        (h >= ground + h_min) & (h <= ground + h_max)
    x0, y0 = np.floor(al[m, 0].min() / cell) * cell, np.floor(al[m, 1].min() / cell) * cell
    ix = ((al[m, 0] - x0) / cell).astype(int)
    iy = ((al[m, 1] - y0) / cell).astype(int)
    nx, ny = ix.max() + 1, iy.max() + 1
    order = np.lexsort((h[m], ix * ny + iy))
    keys = (ix * ny + iy)[order]
    hs = h[m][order]
    starts = np.r_[0, np.flatnonzero(np.diff(keys)) + 1]
    counts = np.diff(np.r_[starts, len(keys)])
    raw = np.full((nx, ny), np.nan)
    pick = starts + np.floor((counts - 1) * low_pct / 100.0).astype(int)
    good = counts >= 3
    raw.ravel()[keys[starts[good]]] = hs[pick[good]]
    known = ~np.isnan(raw)
    dist, (ii, jj) = ndimage.distance_transform_edt(~known, return_indices=True)
    rawf = raw[ii, jj]
    r = int(round(median_radius / cell))
    yy, xx = np.mgrid[-r:r + 1, -r:r + 1]
    S = ndimage.median_filter(rawf, footprint=(xx ** 2 + yy ** 2) <= r * r)
    S[dist > 3] = np.nan
    # object cells
    ia = np.floor((al[:, 0] - x0) / cell).astype(int)
    ja = np.floor((al[:, 1] - y0) / cell).astype(int)
    ok = (ia >= 0) & (ja >= 0) & (ia < nx) & (ja < ny)
    Sa = np.full(len(al), np.nan)
    Sa[ok] = S[ia[ok], ja[ok]]
    above = ok & ~np.isnan(Sa) & (h > np.nan_to_num(Sa) + obj_above) & (h < np.nan_to_num(Sa) + 0.4) & \
        (s["scale"].max(1) <= max_scale)
    mass = np.zeros((nx, ny))
    np.add.at(mass, (ia[above], ja[above]), s["opacity"][above])
    obj = mass > obj_mass
    if obj_max_cells:
        lab, nlab = ndimage.label(obj, np.ones((3, 3), bool))
        sizes = np.bincount(lab.ravel())
        big = np.flatnonzero(sizes > obj_max_cells)
        obj &= ~np.isin(lab, big[big > 0])
    obj = ndimage.binary_dilation(obj, np.ones((3, 3), bool))
    return {"S": S, "raw": raw, "objects": obj, "mass_above": mass, "x0": x0, "y0": y0, "cell": cell,
            "object_cells": int(obj.sum()), "ground": ground}


def surface_at(surf, al):
    ix = np.floor((al[:, 0] - surf["x0"]) / surf["cell"]).astype(int)
    iy = np.floor((al[:, 1] - surf["y0"]) / surf["cell"]).astype(int)
    S = surf["S"]
    ok = (ix >= 0) & (iy >= 0) & (ix < S.shape[0]) & (iy < S.shape[1])
    out = np.full(len(al), np.nan)
    out[ok] = S[ix[ok], iy[ok]]
    return out


def surface_layer(surf, al, tol=0.05, exclude_objects=False):
    """True for splat centres within the band around the local surface (False where the surface is unknown).
    tol: half-width, or (below, above).
    exclude_objects: also False in object cells (something stands on the surface there)."""
    sh = surface_at(surf, al)
    lo_t, hi_t = (tol, tol) if np.isscalar(tol) else tol
    d = al[:, 2] - np.nan_to_num(sh, nan=1e9)
    out = ~np.isnan(sh) & (d >= -lo_t) & (d <= hi_t)
    if exclude_objects:
        ix = np.floor((al[:, 0] - surf["x0"]) / surf["cell"]).astype(int)
        iy = np.floor((al[:, 1] - surf["y0"]) / surf["cell"]).astype(int)
        O = surf["objects"]
        ok = (ix >= 0) & (iy >= 0) & (ix < O.shape[0]) & (iy < O.shape[1])
        obj = np.zeros(len(al), bool)
        obj[ok] = O[ix[ok], iy[ok]]
        out &= ~obj
    return out


def save_surface(surf, path):
    np.savez_compressed(path, **{k: np.asarray(v) for k, v in surf.items()})


def load_surface(path):
    z = np.load(path)
    return {k: (z[k] if z[k].ndim else z[k].item()) for k in z.files}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ply", required=True)
    ap.add_argument("--frames", required=True)
    ap.add_argument("--alpha-dir", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--cameras", default=str(tf.ROOT / "05_cleaned/render_cameras_txt"))
    ap.add_argument("--floor-h", type=float, default=0.2)
    ap.add_argument("--surface-layer", help="surface map .npz (from ground_surface); floor = thin layer on it")
    ap.add_argument("--tol", type=float, default=0.025)
    a = ap.parse_args()
    frames = [l.strip() for l in open(a.frames[1:]) if l.strip()] if a.frames.startswith("@") else a.frames.split(",")
    s = rs.load_splats(a.ply)
    _, _, ground = tf.level_frame()
    al = tf.to_aligned(s["xyz"])
    if a.surface_layer:
        floor = surface_layer(load_surface(a.surface_layer), al, a.tol).astype(float)
    else:
        bld = tf.in_footprint(al) & (al[:, 2] <= 2.0) & (s["scale"].max(1) <= 0.25)
        floor = (bld & (al[:, 2] <= ground + a.floor_h)).astype(float)
    lab = dict(s)
    sh = np.zeros((len(floor), 1, 3))
    sh[:, 0, :] = ((floor - 0.5) / rs.SH_C0)[:, None]
    lab["sh"] = sh
    cams = rs.load_cameras(a.cameras)
    masks = {}
    for n in frames:
        alpha = np.asarray(Image.open(Path(a.alpha_dir) / ("%s.png" % n)), dtype=np.float32) / 255.0
        fw, _ = rs.render(lab, cams[n])
        m = fw[..., 0] >= 0.5 * np.maximum(alpha, 1e-6)
        masks[n] = np.packbits(m)
    np.savez_compressed(a.out, shape=np.array(alpha.shape), **masks)
    print("saved floor masks for %d frames -> %s" % (len(frames), a.out))


if __name__ == "__main__":
    main()
