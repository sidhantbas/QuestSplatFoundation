#!/usr/bin/env python3
"""Which v06 splats dropped by a cut explain its loss on building pixels (exclusions applied)? Diagnostic only.
  python cut_attrib.py --selection 05_cleaned/region_v08/selection.npz --test-dir DIR --out JSON
Dropped splats are labelled: R large (largest axis > 0.25), G near-ground small (h < ground + 0.35), B other small.
On building pixels that are solid in v06 and translucent in the test (alpha >= 0.9 -> < 0.9), and on all building
pixels (weight share), it reports which category carries the most v06 weight."""
import argparse, json, sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs, repair_merge as rm, temple_frame as tf
from plyfile import PlyData
ap = argparse.ArgumentParser(); ap.add_argument("--selection", required=True); ap.add_argument("--test-dir", required=True)
ap.add_argument("--out", required=True); ap.add_argument("--frames", default="@05_cleaned/diagnostic/building_frames_46.txt")
a = ap.parse_args()
keep = np.load(a.selection)["keep"]
s = rm.splats_from_raw(PlyData.read("05_cleaned/temple_v06_croptop.ply")["vertex"].data)
al = tf.to_aligned(s["xyz"]); _, _, g = tf.level_frame()
big = s["scale"].max(1) > 0.25
cat = np.zeros(len(al), int)
cat[~keep & big] = 1; cat[~keep & ~big & (al[:, 2] < g + 0.35)] = 2; cat[~keep & ~big & (al[:, 2] >= g + 0.35)] = 3
names3 = ["large > 0.25", "near-ground small", "other small"]
print("dropped: " + ", ".join("%s %d" % (names3[k], (cat == k + 1).sum()) for k in range(3)))
lab = dict(s); sh = np.zeros((len(al), 1, 3))
for k in range(3): sh[:, 0, k] = ((cat == k + 1).astype(float) - 0.5) / rs.SH_C0
lab["sh"] = sh
cams = rs.load_cameras("05_cleaned/render_cameras_txt")
names = [l.strip() for l in open(a.frames[1:]) if l.strip()]
def L(p):
    z = np.load(p); sh_ = tuple(z["shape"]); return lambda k: np.unpackbits(z[k])[: sh_[0] * sh_[1]].reshape(sh_).astype(bool)
B, F, X = L("05_cleaned/analysis_v06/solidity/masks.npz"), L("05_cleaned/analysis_v06/solidity/floor_masks.npz"), L("05_cleaned/exclusion_masks.npz")
tot = {"floor_lost": np.zeros(4), "walls_lost": np.zeros(4)}; wsum = np.zeros(3); per = {}
for n in names:
    w, _ = rs.render(lab, cams[n])
    a6 = np.asarray(Image.open("05_cleaned/analysis_v06/solidity/alpha/%s.png" % n), dtype=np.float32) / 255
    at = np.asarray(Image.open(Path(a.test_dir) / "alpha" / ("%s.png" % n)), dtype=np.float32) / 255
    b = B(n) & ~X(n); f = b & F(n); lost = b & (a6 >= 0.9) & (at < 0.9)
    dom = np.where(w.max(2) > 0.05, w.argmax(2) + 1, 0)
    for k, m in (("floor_lost", lost & f), ("walls_lost", lost & ~f)):
        tot[k] += np.bincount(dom[m], minlength=4)
    ws = w[b].sum(0); wsum += ws
    per[n] = {"mean_weight_on_building_px": (ws / max(1, b.sum())).round(4).tolist()}
res = {k: {"lost_px": int(v.sum()), "share_pct": dict(zip(["none dominant"] + names3, (100 * v / max(1, v.sum())).round(1).tolist()))} for k, v in tot.items()}
res["mean_dropped_weight_on_building_px"] = dict(zip(names3, (wsum / sum(int((B(n) & ~X(n)).sum()) for n in names)).round(4).tolist()))
print(json.dumps(res, indent=1))
Path(a.out).write_text(json.dumps({"summary": res, "per_frame": per}, indent=1))
