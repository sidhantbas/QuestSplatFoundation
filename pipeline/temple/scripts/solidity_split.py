#!/usr/bin/env python3
"""Split a solidity run's building pixels into floor vs walls/columns/roof using a reference run's masks.

  python solidity_split.py --run DIR [--ref DIR_v06] [--frames @file]
Building pixels = ref masks.npz; floor = building & ref floor_masks.npz; walls = building & ~floor.
Pooled % of pixels with alpha < 0.9 (and < 0.5) in each class, from DIR/alpha/*.png.
"""
import argparse, json
from pathlib import Path
import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("--run", required=True)
ap.add_argument("--ref", default="05_cleaned/analysis_v06/solidity")
ap.add_argument("--frames", default="@05_cleaned/diagnostic/building_frames_46.txt")
a = ap.parse_args()
names = [l.strip() for l in open(a.frames[1:]) if l.strip()]
zb, zf = np.load(Path(a.ref) / "masks.npz"), np.load(Path(a.ref) / "floor_masks.npz")
shape = tuple(zb["shape"])
U = lambda x: np.unpackbits(x)[: shape[0] * shape[1]].reshape(shape).astype(bool)
tot = {k: [0, 0, 0] for k in ("all", "floor", "walls")}
for n in names:
    al = np.asarray(Image.open(Path(a.run) / "alpha" / ("%s.png" % n)), dtype=np.float32) / 255.0
    b = U(zb[n]); f = b & U(zf[n])
    for k, m in (("all", b), ("floor", f), ("walls", b & ~f)):
        tot[k][0] += int(m.sum()); tot[k][1] += int((m & (al < 0.9)).sum()); tot[k][2] += int((m & (al < 0.5)).sum())
res = {k: {"pixels": v[0], "alpha_lt_0.9_pct": 100.0 * v[1] / max(1, v[0]), "alpha_lt_0.5_pct": 100.0 * v[2] / max(1, v[0])}
       for k, v in tot.items()}
print(json.dumps(res, indent=2))
(Path(a.run) / "split_floor_walls.json").write_text(json.dumps(res, indent=2))
