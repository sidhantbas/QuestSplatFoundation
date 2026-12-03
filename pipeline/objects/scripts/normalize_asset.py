#!/usr/bin/env python3
"""Put an object asset 'in correctly': upright, standing on y = 0, centred, real-world metres, facing +Z.

  python normalize_asset.py --ply SPLAT.ply --sparse-txt TXT --length-m 5.8 --name truck --out ASSET_DIR
      [--quest QUEST.ply] [--front-flip]

Writes ASSET_DIR/<name>.asset.json: the transform from the splat's own (COLMAP) coordinates to an asset-local Unity
frame (left-handed, Y up, metres), plus the footprint (width x length x height in metres). Nothing is baked into the
.ply: Unity puts the splat on a child object with this transform, and the layout places the parent.
  up      = mean 'up' of the capture cameras (people hold phones upright)
  ground  = 0.5th percentile of the solid splats along up (wheel bottoms / feet)
  forward = the longest horizontal axis of the solid splats (PCA), flipped with --front-flip
  scale   = --length-m / measured length along forward (or --height-m along up)
"""
import argparse
import json
import shutil
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, "/Users/sid/SplatData/temple/scripts")
import render_splat as rs  # noqa: E402


def unity_euler(R):
    x = np.degrees(np.arcsin(-np.clip(R[1, 2], -1, 1)))
    y = np.degrees(np.arctan2(R[0, 2], R[2, 2]))
    z = np.degrees(np.arctan2(R[1, 0], R[1, 1]))
    return [float(x), float(y), float(z)]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--quest")
    ap.add_argument("--sparse-txt", required=True)
    ap.add_argument("--name", required=True)
    ap.add_argument("--out", required=True)
    g = ap.add_mutually_exclusive_group(required=True)
    g.add_argument("--length-m", type=float)
    g.add_argument("--height-m", type=float)
    ap.add_argument("--front-flip", action="store_true")
    a = ap.parse_args()
    s = rs.load_splats(a.ply)
    cams = rs.load_cameras(a.sparse_txt)
    up = np.mean([-c["R"][1] for c in cams.values()], 0)
    up /= np.linalg.norm(up)
    P = s["xyz"][(s["opacity"] > 0.5) & (s["scale"].max(1) < 0.2)]
    h = P @ up
    ground = np.percentile(h, 0.5)
    top = np.percentile(h, 99.5)
    flat = P - np.outer(h, up)
    c0 = np.median(flat, 0)
    w, V = np.linalg.eigh(np.cov((flat - c0).T))
    fwd = V[:, -1] - (V[:, -1] @ up) * up
    fwd /= np.linalg.norm(fwd)
    if a.front_flip:
        fwd = -fwd
    right = np.cross(fwd, up)  # physical right of a viewer facing fwd (right-handed splat coordinates) -> Unity +X
    pf, pr = flat @ fwd, flat @ right
    lo_f, hi_f = np.percentile(pf, [0.5, 99.5])
    lo_r, hi_r = np.percentile(pr, [0.5, 99.5])
    length, width, height = hi_f - lo_f, hi_r - lo_r, top - ground
    k = a.length_m / length if a.length_m else a.height_m / height
    centre = ((lo_f + hi_f) / 2) * fwd + ((lo_r + hi_r) / 2) * right + ground * up
    L = k * np.stack([right, up, fwd])            # rows: Unity X, Y, Z (metres) from splat coordinates
    t = -L @ centre
    det = np.linalg.det(L)
    S = np.diag([k, k, -k]) if det < 0 else np.diag([k, k, k])
    R = L @ np.linalg.inv(S)
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    shutil.copy(a.ply, out / ("%s.ply" % a.name))
    if a.quest:
        shutil.copy(a.quest, out / ("%s_quest.ply" % a.name))
    man = {"name": a.name, "splat": "%s.ply" % a.name, "splat_quest": ("%s_quest.ply" % a.name) if a.quest else None,
           "metres_per_unit": float(k), "scale_from": ("length %.2f m" % a.length_m) if a.length_m else ("height %.2f m" % a.height_m),
           "footprint_m": {"width_x": float(width * k), "length_z": float(length * k), "height_y": float(height * k)},
           "local_position": t.tolist(), "local_rotation_euler_deg": unity_euler(R), "local_scale": [float(S[0, 0]), float(S[1, 1]), float(S[2, 2])],
           "matrix_splat_to_local": np.c_[L, t].tolist(),
           "notes": "Child transform for the splat: local frame has the object's base centre at the origin, Y up, front +Z, metres."}
    (out / ("%s.asset.json" % a.name)).write_text(json.dumps(man, indent=2))
    print(json.dumps({k_: man[k_] for k_ in ("name", "metres_per_unit", "footprint_m", "local_rotation_euler_deg", "local_scale")}, indent=1))


if __name__ == "__main__":
    main()
