#!/usr/bin/env python3
"""Open the stage door: remove the splats that paint the closed door panel, and the never-seen haze in the volume
behind the niche wall where the backstage room is built in Unity. Writes a NEW ply (refuses to overwrite) + report.

  python door_cut.py --ply IN.ply --transform temple_transform.json --out OUT.ply --report OUT.json

Boxes are in Unity metres (the Temple GameObject transform, `matrix_colmap_to_unity`, maps the ply into the scene;
the arch faces +Z, the niche back wall is at z ~ -1.66, the stage-door opening was measured from an orthographic
render of that wall: x -0.59..0.75, threshold y 1.72 (the top stage step), head y 3.75).

A splat is removed when its centre is inside a box, or when it is a large splat whose 2-sigma footprint covers the
doorway centre region (it would leave a veil across the opening) and its centre is no more than `--veil-reach` m
outside the doorway.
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
ap.add_argument("--door", default="-0.59,0.75,1.66,3.75,-2.10,-1.25", help="x0,x1,y0,y1,z0,z1 (door panel layer)")
ap.add_argument("--room", default="-4.2,4.2,1.55,5.6,-9.0,-1.95", help="x0,x1,y0,y1,z0,z1 (behind the wall)")
ap.add_argument("--veil-reach", type=float, default=0.25)
ap.add_argument("--veil-sigma", type=float, default=2.0)
a = ap.parse_args()
if os.path.exists(a.out):
    raise SystemExit("refusing to overwrite " + a.out)

ply = PlyData.read(a.ply)
v = ply["vertex"].data
M = np.array(json.load(open(a.transform))["matrix_colmap_to_unity"], float)
P = np.stack([v["x"], v["y"], v["z"]], 1).astype(float)
W = P @ M[:, :3].T + M[:, 3]
unit = float(np.cbrt(abs(np.linalg.det(M[:, :3]))))
sig = np.exp(np.stack([v["scale_0"], v["scale_1"], v["scale_2"]], 1).astype(float)).max(1) * unit   # metres


def box(s):
    return np.array([float(t) for t in s.split(",")])


def inside(b, pad=0.0):
    return ((W[:, 0] > b[0] - pad) & (W[:, 0] < b[1] + pad) & (W[:, 1] > b[2] - pad) & (W[:, 1] < b[3] + pad)
            & (W[:, 2] > b[4] - pad) & (W[:, 2] < b[5] + pad))


D, R = box(a.door), box(a.room)
in_door = inside(D)
in_room = inside(R)
# veils: big splats near the opening whose 2-sigma radius reaches the inner half of the doorway
cx, cy = (D[0] + D[1]) / 2, (D[2] + D[3]) / 2
hw, hh = (D[1] - D[0]) / 4, (D[3] - D[2]) / 4
dx = np.maximum(np.abs(W[:, 0] - cx) - hw, 0)
dy = np.maximum(np.abs(W[:, 1] - cy) - hh, 0)
veil = inside(D, a.veil_reach) & ~in_door & (np.hypot(dx, dy) < a.veil_sigma * sig)
rm = in_door | in_room | veil
out = PlyElement.describe(v[~rm], "vertex")
PlyData([out], text=False, byte_order=ply.byte_order).write(a.out)
rep = {"input": a.ply, "output": a.out, "splats_in": int(len(v)), "splats_out": int((~rm).sum()),
       "removed_door_panel": int(in_door.sum()), "removed_room_volume": int((in_room & ~in_door).sum()),
       "removed_veils": int((veil & ~in_room).sum()), "door_box": D.tolist(), "room_box": R.tolist(),
       "veil_reach_m": a.veil_reach, "veil_sigma": a.veil_sigma}
json.dump(rep, open(a.report, "w"), indent=1)
print(json.dumps(rep, indent=1))
