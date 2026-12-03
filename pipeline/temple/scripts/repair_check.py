#!/usr/bin/env python3
"""Before/after sheets for the v07b repair: v06 | v07a | v07b | real frame, on the sky background, plus the
restored-splat contribution (red = attic, green = paving) over v07b. Diagnostic only.

  python repair_check.py --v07b V07B.ply --work 05_cleaned/repair_v07b --frames a,b,c --out SHEET.jpg [--crop x0,y0,x1,y1 per frame via name:x0:y0:x1:y1]
Per frame it also writes <work>/check/<frame>_{v06,v07a,v07b,restored}.png and prints the share of pixels where the
restored splats carry >= 30% of the composited weight, split attic / paving.
"""
import argparse, json, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs
import repair_merge as rm
import temple_frame as tf
from plyfile import PlyData

SKY = np.array([247, 250, 255]) / 255.0

ap = argparse.ArgumentParser()
ap.add_argument("--v06", default="05_cleaned/temple_v06_croptop.ply")
ap.add_argument("--work", default="05_cleaned/repair_v07b")
ap.add_argument("--frames", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--width", type=int, default=520)
ap.add_argument("--labels", default="", help="name=text;name=text")
a = ap.parse_args()
work = Path(a.work); (work / "check").mkdir(parents=True, exist_ok=True)
z = np.load(work / "selection.npz")
v6 = PlyData.read(a.v06)["vertex"].data
s6 = rm.splats_from_raw(v6)
kept = ~z["removed"]
att, pav = z["attic"], z["paving"]
s7a = rm.subset(s6, kept)
s7b = rm.subset(s6, kept | att | pav)
lab = rm.subset(s6, kept | att | pav)
sh = np.zeros((len(lab["xyz"]), 1, 3))
sh[:, 0, 0] = (att[kept | att | pav].astype(float) - 0.5) / rs.SH_C0
sh[:, 0, 1] = (pav[kept | att | pav].astype(float) - 0.5) / rs.SH_C0
sh[:, 0, 2] = -0.5 / rs.SH_C0
lab["sh"] = sh
cams = rs.load_cameras(tf.ROOT / "05_cleaned/render_cameras_txt")
labels = dict(kv.split("=", 1) for kv in a.labels.split(";") if kv)
gtdir = tf.ROOT / "04_training/dataset/images"
rows, stats = [], {}
for n in a.frames.split(","):
    cam = cams[n]
    imgs = []
    for tag, s in (("v06", s6), ("v07a", s7a), ("v07b", s7b)):
        rgb, al = rs.render(s, cam)
        sky = np.clip(rgb + (1 - al)[..., None] * SKY, 0, 1)
        Image.fromarray(rs.to_u8(sky)).save(work / "check" / ("%s_%s.png" % (n, tag)))
        imgs.append(sky)
        if tag == "v07b":
            al7b = al
    w, _ = rs.render(lab, cam)
    ra, rp = w[..., 0], w[..., 1]
    share_a = (ra >= 0.3 * np.maximum(al7b, 1e-6)) & (ra > 0.05)
    share_p = (rp >= 0.3 * np.maximum(al7b, 1e-6)) & (rp > 0.05)
    ov = imgs[2] * 0.55
    ov[share_a] = ov[share_a] * 0.4 + np.array([0.9, 0.1, 0.1]) * 0.6
    ov[share_p] = ov[share_p] * 0.4 + np.array([0.1, 0.85, 0.1]) * 0.6
    Image.fromarray(rs.to_u8(ov)).save(work / "check" / ("%s_restored.png" % n))
    gt = np.asarray(Image.open(gtdir / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255.0
    stats[n] = {"attic_px_pct": 100 * float(share_a.mean()), "paving_px_pct": 100 * float(share_p.mean())}
    print(n, json.dumps(stats[n]))
    panels = [imgs[0], imgs[1], imgs[2], ov, gt]
    H = int(a.width * cam["H"] / cam["W"])
    row = Image.new("RGB", (a.width * 5 + 16, H + 18), (0, 0, 0))
    for i, p in enumerate(panels):
        row.paste(Image.fromarray(rs.to_u8(p)).resize((a.width, H), Image.LANCZOS), (i * (a.width + 4), 18))
    ImageDraw.Draw(row).text((4, 3), "%s  %s   |  v06  |  v07a  |  v07b  |  restored (red attic, green paving)  |  real" %
                            (n, labels.get(n, "")), fill=(255, 255, 255))
    rows.append(row)
sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows)))
y = 0
for r in rows:
    sheet.paste(r, (0, y)); y += r.height
sheet.save(a.out, quality=90)
json.dump(stats, open(str(a.out) + ".json", "w"), indent=2)
print("sheet ->", a.out)
