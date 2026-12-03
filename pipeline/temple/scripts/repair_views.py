#!/usr/bin/env python3
"""Top and side views of the v07b repair selection (work/selection.npz). Diagnostic only."""
import sys
from pathlib import Path
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from plyfile import PlyData
sys.path.insert(0, str(Path(__file__).parent))
import temple_frame as tf
work = Path(sys.argv[1]); out = Path(sys.argv[2])
z = np.load(work / "selection.npz")
v6 = PlyData.read("05_cleaned/temple_v06_croptop.ply")["vertex"].data
al = tf.to_aligned(np.stack([v6["x"], v6["y"], v6["z"]], 1).astype(float))
_, _, g = tf.level_frame()
bf = np.load("05_cleaned/diagnostic/building_frame.npz")
b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
kept = ~z["removed"]; att = z["attic"]; pav = z["paving"]; reg = z["region_of"]; drop = z["dropped"]
names = ["walkway beside colonnade", "front plaza + lower steps", "in front of side steps"]
cols = ["tab:green", "tab:blue", "tab:purple"]
rng = np.random.default_rng(0)
ks = np.where(kept)[0]; ks = ks[rng.random(len(ks)) < 0.15]
fig = plt.figure(figsize=(24, 15))
ax = fig.add_subplot(2, 2, (1, 3))
ax.scatter(al[ks, 0], al[ks, 1], s=0.05, c="0.75", label="v07a kept (15% sample)")
ax.scatter(al[att, 0], al[att, 1], s=0.4, c="red", label="attic restored (%d)" % att.sum())
for i in range(3):
    m = pav & (reg == i)
    ax.scatter(al[m, 0], al[m, 1], s=0.3, c=cols[i], label="paving: %s (%d)" % (names[i], m.sum()))
if drop.any():
    ax.scatter(al[drop, 0], al[drop, 1], s=2, c="k", marker="x", label="ghost-safety dropped (%d)" % drop.sum())
f1, f2 = tf.footprint()
ax.plot([f1[0], f1[1], f1[1], f1[0], f1[0]], [f2[0], f2[0], f2[1], f2[1], f2[0]], "k--", lw=1, label="building footprint")
cams = tf.camera_centres()
for n in ["raw_0520", "raw_0832", "raw_0040", "raw_0857", "raw_0880", "raw_0616", "raw_0640", "raw_0448", "raw_0474", "raw_0400", "raw_0426"]:
    c = tf.to_aligned(cams[n]["C"][None])[0]; ax.plot(c[0], c[1], "k^", ms=5); ax.text(c[0] + .08, c[1] + .08, n, fontsize=8)
ax.set_aspect("equal"); ax.set_xlim(-6, 7.5); ax.set_ylim(-5, 6); ax.grid(alpha=.3)
ax.set_xlabel("level frame axis1"); ax.set_ylabel("axis2 (front = +)"); ax.set_title("Top view: restored regions")
ax.legend(loc="upper left", markerscale=12, fontsize=9)
for k, (j, lab) in enumerate(((0, "u: along the building (level-frame units)"), (1, "f: front-back (front = +)"))):
    a2 = fig.add_subplot(2, 2, 2 + 2 * k)
    a2.scatter(b[ks, j], al[ks, 2], s=0.05, c="0.75")
    a2.scatter(b[att, j], al[att, 2], s=0.4, c="red")
    for i in range(3):
        m = pav & (reg == i); a2.scatter(b[m, j], al[m, 2], s=0.3, c=cols[i])
    for y, t in ((2.0, "attic top 2.0"), (1.12, "cornice base 1.12"), (g, "ground")):
        a2.axhline(y, color="k", lw=.7, ls=":"); a2.text(a2.get_xlim()[0] if False else -5.8, y + .02, t, fontsize=8)
    a2.set_xlim(-6, 6); a2.set_ylim(g - 0.2, 2.5); a2.set_xlabel(lab); a2.set_ylabel("height (level frame)")
    a2.set_title("Side view (%s)" % ("front elevation" if j == 0 else "end elevation")); a2.grid(alpha=.3)
plt.tight_layout(); plt.savefig(out, dpi=80)
print("->", out)
