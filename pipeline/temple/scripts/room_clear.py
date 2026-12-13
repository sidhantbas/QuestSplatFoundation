#!/usr/bin/env python3
"""Keep a mesh room behind the splat clear of splat haze: every splat whose Gaussian reaches into the room (or the
doorway passage) is shrunk about its own centre just enough that its `--sigma`-ellipsoid no longer touches them.
Splats far from the room are untouched; a splat whose centre is inside is effectively removed (shrunk to nothing,
then dropped). Writes a NEW ply (refuses to overwrite) + report.

  python room_clear.py --ply IN.ply --transform temple_transform.json --out OUT.ply --report OUT.json

Why shrink instead of delete: the large "fill" splats of the never-filmed stage house also back the walls seen from
outside; deleting them makes those walls see-through, shrinking keeps their footprint near their centres.
Boxes are in Unity metres (x0,x1,y0,y1,z0,z1); the defaults are the backstage room of Assets/Editor/Backstage.
The distance to a box is the exact Mahalanobis distance to a 0.15 m grid of points filling it.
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
ap.add_argument("--box", action="append", help="x0,x1,y0,y1,z0,z1 (repeatable)")
ap.add_argument("--sigma", type=float, default=2.5)
ap.add_argument("--grid", type=float, default=0.15)
ap.add_argument("--min-opacity", type=float, default=0.01)
ap.add_argument("--drop-below", type=float, default=0.15, help="shrink factors below this delete the splat")
a = ap.parse_args()
if os.path.exists(a.out):
    raise SystemExit("refusing to overwrite " + a.out)
boxes = a.box or ["-3.65,3.65,1.70,4.95,-8.25,-1.94",     # room (walls / floor / ceiling planes included)
                  "-0.55,0.70,1.75,3.70,-1.96,-1.15"]     # doorway passage, up to just in front of the wall

ply = PlyData.read(a.ply)
v = ply["vertex"].data
T = np.array(json.load(open(a.transform))["matrix_colmap_to_unity"], float)
A, t = T[:, :3], T[:, 3]
Ainv = np.linalg.inv(A)
mu = np.stack([v["x"], v["y"], v["z"]], 1).astype(float)
ls = np.stack([v["scale_0"], v["scale_1"], v["scale_2"]], 1).astype(float)
S = np.exp(ls)
q = np.stack([v["rot_0"], v["rot_1"], v["rot_2"], v["rot_3"]], 1).astype(float)
q /= np.linalg.norm(q, axis=1, keepdims=True)
w, x, y, z = q.T
R = np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)], 1),
              np.stack([2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)], 1),
              np.stack([2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)], 1)], 1)   # (N,3,3)
op = 1 / (1 + np.exp(-v["opacity"].astype(float)))
W = mu @ A.T + t
unit = float(np.cbrt(abs(np.linalg.det(A))))
reach = S.max(1) * unit * a.sigma

dmin = np.full(len(v), np.inf)
for bs in boxes:
    b = np.array([float(s) for s in bs.split(",")])
    lo, hi = b[[0, 2, 4]], b[[1, 3, 5]]
    dbox = np.linalg.norm(np.maximum(np.maximum(lo - W, W - hi), 0), axis=1)
    cand = np.where((dbox < reach) & (op > a.min_opacity))[0]
    g = [np.arange(lo[k], hi[k] + 1e-6, a.grid) for k in range(3)]
    G = np.stack(np.meshgrid(*g, indexing="ij"), -1).reshape(-1, 3)
    Gc = (G - t) @ Ainv.T                                  # grid in the ply frame
    for i0 in range(0, len(cand), 256):
        c = cand[i0:i0 + 256]
        d = Gc[None, :, :] - mu[c, None, :]                # (n, G, 3)
        loc = np.einsum("nij,ngi->ngj", R[c], d) / S[c, None, :]
        dm = np.sqrt((loc ** 2).sum(-1).min(1))
        dmin[c] = np.minimum(dmin[c], dm)

hit = dmin < a.sigma
f = np.ones(len(v))
f[hit] = dmin[hit] / a.sigma
drop = hit & (f < a.drop_below)
shrink = hit & ~drop
out = v.copy()
for k in range(3):
    out[f"scale_{k}"] = (ls[:, k] + np.log(np.maximum(f, 1e-6))).astype(np.float32)
out = out[~drop]
PlyData([PlyElement.describe(out, "vertex")], text=False, byte_order=ply.byte_order).write(a.out)
rep = {"input": a.ply, "output": a.out, "boxes": boxes, "sigma": a.sigma, "splats_in": int(len(v)),
       "splats_out": int(len(out)), "shrunk": int(shrink.sum()), "dropped": int(drop.sum()),
       "shrink_factor_median": float(np.median(f[shrink])) if shrink.any() else None,
       "opacity_weight_touched": float(op[hit].sum())}
json.dump(rep, open(a.report, "w"), indent=1)
print(json.dumps(rep, indent=1))
