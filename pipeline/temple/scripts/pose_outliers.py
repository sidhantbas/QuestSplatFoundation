#!/usr/bin/env python3
"""Stage B3: col_1926-style offset frames = cameras off the smooth walking path.
For each registered frame (time from frames_report.csv / colonnade_frames.csv, with the README's fps-slot offsets
+0.28 s raw, +0.08 s col), fit a quadratic in time to the camera centres of the other frames within +-2.5 s
(leave-one-out) and measure the frame's distance from that fit. Also the viewing-direction deviation.
  python pose_outliers.py --out 03_colmap/pose_outliers.csv
"""
import argparse, csv, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent))
import temple_frame as tf
ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); ap.add_argument("--win", type=float, default=2.5)
a = ap.parse_args()
t = {}
for r in csv.DictReader(open(tf.ROOT / "frames_report.csv")):
    k = [c for c in r if "file" in c.lower() or "frame" in c.lower()][0]
    ts = [c for c in r if "time" in c.lower()][0]
    t[r[k].rsplit(".", 1)[0]] = float(r[ts]) + 0.28
for r in csv.DictReader(open(tf.ROOT / "02_frames_colonnade/colonnade_frames.csv")):
    t[r["frame_file"].rsplit(".", 1)[0]] = float(r["timestamp_s"]) + 0.08
cams = tf.camera_centres()
names = sorted([n for n in cams if n in t], key=lambda n: t[n])
T = np.array([t[n] for n in names]); C = np.array([cams[n]["C"] for n in names])
D = np.array([cams[n]["R"][2] for n in names])  # viewing direction (camera z in world)
rows = []
for i, n in enumerate(names):
    m = (np.abs(T - T[i]) <= a.win); m[i] = False
    if m.sum() < 4:
        rows.append((n, T[i], np.nan, np.nan, int(m.sum()))); continue
    tt = T[m] - T[i]
    A = np.stack([np.ones_like(tt), tt, tt * tt], 1)
    coef, *_ = np.linalg.lstsq(A, C[m], rcond=None)
    dev = float(np.linalg.norm(C[i] - coef[0]))
    cd, *_ = np.linalg.lstsq(A, D[m], rcond=None)
    dd = cd[0] / np.linalg.norm(cd[0])
    ang = float(np.degrees(np.arccos(np.clip(dd @ D[i], -1, 1))))
    rows.append((n, T[i], dev, ang, int(m.sum())))
dev = np.array([r[2] for r in rows]); med = np.nanmedian(dev); mad = np.nanmedian(np.abs(dev - med))
with open(a.out, "w", newline="") as fh:
    w = csv.writer(fh); w.writerow(["image", "time_s", "path_dev_units", "dir_dev_deg", "neighbours"])
    for r in rows: w.writerow([r[0], round(r[1], 2), round(r[2], 4), round(r[3], 2), r[4]])
print("path deviation median %.4f, MAD %.4f units" % (med, mad))
o = np.argsort(-np.nan_to_num(dev))
for i in o[:15]: print("  %-10s t=%6.1f s dev %.4f units (%.1f x median) dir %.1f deg n=%d" % (rows[i][0], rows[i][1], rows[i][2], rows[i][2] / med, rows[i][3], rows[i][4]))
