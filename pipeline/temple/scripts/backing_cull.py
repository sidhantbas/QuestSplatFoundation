#!/usr/bin/env python3
"""Drop the splats hidden behind the niche backing mesh (Unity Assets/Backstage, a cylinder r 8.19 m about the niche
axis x 0.05, z 6.5, from y 1.2 to 6.6, the half facing the stage): the never-filmed stage-house "fill" right behind
the niche wall. The opaque backing hides them anyway; through the open stage door they veiled the room.
Only centres between the backing and `--depth` m behind it are dropped (the stage house's outside walls stay).
Writes a NEW ply (refuses to overwrite) + report.

  python backing_cull.py --ply IN.ply --transform temple_transform.json --out OUT.ply --report OUT.json
"""
import argparse
import json
import os

import numpy as np
from plyfile import PlyData, PlyElement

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--ply", required=True)
ap.add_argument("--transform", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--report", required=True)
ap.add_argument("--radius", type=float, default=8.19)
ap.add_argument("--axis", default="0.05,6.5")
ap.add_argument("--y", default="1.2,6.6")
ap.add_argument("--depth", type=float, default=3.0)
ap.add_argument("--margin", type=float, default=0.03)
ap.add_argument("--front-sheets", type=float, default=0.0,
                help="also drop large faint sheets (max sigma > --sheet-sigma m) in front of the backing whose centre is"
                     " within this many metres of --door; the backing texture already shows them (0 = off)")
ap.add_argument("--sheet-sigma", type=float, default=0.8)
ap.add_argument("--door", default="0.1,3.0,0.0")
a = ap.parse_args()
if os.path.exists(a.out):
    raise SystemExit("refusing to overwrite " + a.out)
ply = PlyData.read(a.ply)
v = ply["vertex"].data
T = np.array(json.load(open(a.transform))["matrix_colmap_to_unity"], float)
W = np.stack([v["x"], v["y"], v["z"]], 1).astype(float) @ T[:, :3].T + T[:, 3]
cx, cz = (float(s) for s in a.axis.split(","))
y0, y1 = (float(s) for s in a.y.split(","))
r = np.hypot(W[:, 0] - cx, W[:, 2] - cz)
m = (r > a.radius + a.margin) & (r < a.radius + a.depth) & (W[:, 2] < cz) & (W[:, 1] > y0) & (W[:, 1] < y1)
unit = float(np.cbrt(abs(np.linalg.det(T[:, :3]))))
sig = np.exp(np.stack([v["scale_0"], v["scale_1"], v["scale_2"]], 1).astype(float)).max(1) * unit
door = np.array([float(s) for s in a.door.split(",")])
fs = np.zeros(len(v), bool)
if a.front_sheets > 0:
    fs = (sig > a.sheet_sigma) & (np.linalg.norm(W - door, axis=1) < a.front_sheets) & (r <= a.radius + a.margin) & ~m
m = m | fs
PlyData([PlyElement.describe(v[~m], "vertex")], text=False, byte_order=ply.byte_order).write(a.out)
rep = {"input": a.ply, "output": a.out, "splats_in": int(len(v)), "dropped_behind_backing": int((m & ~fs).sum()), "dropped_front_sheets": int(fs.sum()),
       "radius": a.radius, "axis": [cx, cz], "y": [y0, y1], "depth": a.depth,
       "front_sheets_m": a.front_sheets, "sheet_sigma": a.sheet_sigma}
json.dump(rep, open(a.report, "w"), indent=1)
print(json.dumps(rep, indent=1))
