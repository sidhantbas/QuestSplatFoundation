#!/usr/bin/env python3
"""Split of the "other" category of deficit_attrib.py. Which still-missing v06 splats explain v07b's remaining loss? Diagnostic only.
Renders v06 with the removed-and-not-restored splats labelled by category (R floor in footprint, G walls/columns/roof
in footprint below the cornice base, B everything else) and, on v06 building pixels that v07b made translucent
(v06 alpha >= 0.9, v07b alpha < 0.9), records which category carries the most v06 weight."""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs, repair_merge as rm, temple_frame as tf
from plyfile import PlyData
work = Path("05_cleaned/repair_v07b"); out = Path(sys.argv[1])
z = np.load(work / "selection.npz")
s = rm.splats_from_raw(PlyData.read("05_cleaned/temple_v06_croptop.ply")["vertex"].data)
al = tf.to_aligned(s["xyz"]); _, _, g = tf.level_frame()
fp = tf.in_footprint(al)
missing = z["removed"] & ~z["attic"] & ~z["paving"]
small = s["scale"].max(1) <= 0.25
cat = np.zeros(len(al), int)
cat[missing & fp & ~small & (al[:, 2] <= 2.0)] = 1
cat[missing & fp & (al[:, 2] > 2.0)] = 2
cat[missing & ~fp] = 3
print("missing splats by category: large-in-footprint %d, above-2.0 %d, outside-footprint %d" % tuple((cat == k).sum() for k in (1, 2, 3)))
lab = dict(s); sh = np.zeros((len(al), 1, 3))
for k in range(3):
    sh[:, 0, k] = ((cat == k + 1).astype(float) - 0.5) / rs.SH_C0
lab["sh"] = sh
cams = rs.load_cameras("05_cleaned/render_cameras_txt")
names = [l.strip() for l in open("05_cleaned/diagnostic/building_frames_46.txt") if l.strip()]
zb = np.load("05_cleaned/analysis_v06/solidity/masks.npz"); zf = np.load("05_cleaned/analysis_v06/solidity/floor_masks.npz")
shape = tuple(zb["shape"]); U = lambda x: np.unpackbits(x)[: shape[0] * shape[1]].reshape(shape).astype(bool)
tot = {"floor_px": np.zeros(4), "walls_px": np.zeros(4)}
per = {}
for n in names:
    w, _ = rs.render(lab, cams[n])
    a6 = np.asarray(Image.open("05_cleaned/analysis_v06/solidity/alpha/%s.png" % n), dtype=np.float32) / 255
    a7 = np.asarray(Image.open("05_cleaned/analysis_v07b/solidity/alpha/%s.png" % n), dtype=np.float32) / 255
    b = U(zb[n]); f = b & U(zf[n])
    lost = b & (a6 >= 0.9) & (a7 < 0.9)
    dom = np.where(w.max(2) > 0.05, w.argmax(2) + 1, 0)
    per[n] = {}
    for key, m in (("floor_px", lost & f), ("walls_px", lost & ~f)):
        cnt = np.bincount(dom[m], minlength=4)
        tot[key] += cnt
        per[n][key] = cnt.tolist()
res = {k: {"total_lost_px": int(v.sum()), "share_pct": {nm: round(100 * float(v[i]) / max(1, v.sum()), 1) for i, nm in
       enumerate(["no missing splat dominant", "missing large >0.25 in footprint", "missing above 2.0 in footprint", "missing outside footprint"])}}
       for k, v in tot.items()}
print(json.dumps(res, indent=2))
out.write_text(json.dumps({"summary": res, "per_frame": per}, indent=2))
