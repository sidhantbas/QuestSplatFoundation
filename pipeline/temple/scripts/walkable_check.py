#!/usr/bin/env python3
"""Independent accuracy check of the walkable floor against the VISIBLE splat floor.

  python walkable_check.py --ply X.ply --transform temple_transform.json --fields walkable_fields.npz --out check.json

The visible floor is rendered, not histogrammed: a top-down (orthographic) render of the splat in which every splat
higher than 0.45 m above the collider floor at its position is dropped (roofs, columns, people, haze above), so each
pixel's surface height is where the accumulated alpha of the remaining splats reaches 0.5 (scripts/topdown_depth.py).
Splats more than 0.25 m below the collider are dropped too, so a see-through splat floor (alpha of the floor band
< 0.9: the right colonnade, the stage apron) is reported as 'not solid' instead of measuring the junk underneath.
Splats larger than 0.4 m are left out (a big flat plaza splat would report the plaza height under a colonnade end).
Compared with the collider floor height on the same 0.1 m cells, on cells where the render is solid (alpha > 0.9),
away from walls / columns and off step edges (collider height range < 3 cm in the 3x3 neighbourhood).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import topdown_depth as td  # noqa: E402
import walkable_geometry as wg  # noqa: E402

ABOVE, BELOW = 0.45, 0.25


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--transform", required=True)
    ap.add_argument("--fields", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--above", type=float, default=0.45)
    ap.add_argument("--below", type=float, default=0.25)
    a = ap.parse_args()
    global ABOVE, BELOW
    ABOVE, BELOW = a.above, a.below
    z = np.load(a.fields)
    H, roi, wall = z["H"], z["roi"], z["wall"]
    T = json.load(open(a.transform))
    M = np.array(T["matrix_colmap_to_unity"])
    s = rs.load_splats(a.ply)
    U = s["xyz"] @ M[:, :3].T + M[:, 3]
    x0, x1, z0, z1 = wg.BOUNDS
    ix = np.floor((U[:, 0] - x0) / wg.CELL).astype(int)
    iz = np.floor((U[:, 2] - z0) / wg.CELL).astype(int)
    ok = (ix >= 0) & (ix < H.shape[1]) & (iz >= 0) & (iz < H.shape[0])
    Hs = np.full(len(U), np.nan)
    Hs[ok] = H[iz[ok], ix[ok]]
    keep = np.isfinite(Hs) & (U[:, 1] <= Hs + ABOVE) & (U[:, 1] >= Hs - BELOW)
    keep &= s["scale"].max(1) * float(np.linalg.norm(M[1, :3])) < 0.4   # big splats smear neighbouring heights in
    sub = {k: v[keep] for k, v in s.items()}
    h, alpha, _ = td.topdown(sub, M[:, :3], M[:, 3], x0, x1, z0, z1, wg.CELL, None)
    h = h[::-1]          # topdown row 0 = Z max; field row 0 = Z min
    alpha = alpha[::-1]
    rng = ndimage.maximum_filter(np.nan_to_num(H, nan=-9), 3) - ndimage.minimum_filter(np.nan_to_num(H, nan=9), 3)
    near = ndimage.binary_dilation(wall | ~roi, iterations=3)
    m = roi & ~near & (alpha > 0.9) & np.isfinite(h) & (rng < 0.03)
    err = (H - h)[m]
    ae = np.abs(err)
    xs, zs = wg.cell_centres()
    X, Z = np.meshgrid(xs, zs)
    zones = {"colonnade wings (|X| > 12.5)": np.abs(X) > 12.5, "stage / niche (|X| < 8.5, Z < 12)": (np.abs(X) < 8.5) & (Z < 12),
             "terrace (Z > 12)": Z > 12}
    walk = roi & ~near
    rep_path = Path(a.fields).with_name("walkable_report.json")
    stair_m = np.zeros_like(roi)
    col_m = np.zeros_like(roi)
    if rep_path.exists():
        wr = json.loads(rep_path.read_text())
        for st in wr["stairs"].values():
            if st.get("accepted"):
                b_ = st["box"]
                stair_m |= (X >= b_["x"][0]) & (X <= b_["x"][1]) & (Z >= b_["z"][0]) & (Z <= b_["z"][1])
        for c in wr["columns"]:
            col_m |= np.hypot(X - c["x"], Z - c["z"]) < c["r"] + 1.0
    zones["flat floors (no stair boxes, > 1 m from columns)"] = ~stair_m & ~col_m
    zones["stairs (fitted stair boxes)"] = stair_m
    rep = {"walkable_cells": int(walk.sum()), "solid_splat_floor_pct": float(100 * (alpha[walk] > 0.9).mean()),
           "cells": int(m.sum()), "median_abs_err_m": float(np.median(ae)), "p90_abs_err_m": float(np.percentile(ae, 90)),
           "mean_signed_err_m": float(err.mean()), "within_5cm_pct": float(100 * (ae <= 0.05).mean()), "zones": {}}
    for k, zm in zones.items():
        e = np.abs((H - h)[m & zm])
        if len(e):
            rep["zones"][k] = {"cells": int(len(e)), "median_abs_err_m": float(np.median(e)),
                               "p90_abs_err_m": float(np.percentile(e, 90)), "within_5cm_pct": float(100 * (e <= 0.05).mean())}
    Path(a.out).write_text(json.dumps(rep, indent=1))
    print(json.dumps(rep, indent=1))
    np.savez_compressed(Path(a.out).with_suffix(".npz"), visible=h.astype(np.float32), alpha=alpha, mask=m)


if __name__ == "__main__":
    main()
