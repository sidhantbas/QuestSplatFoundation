#!/usr/bin/env python3
"""Before/after crops for the v07b repair evidence frames: v06 | v07a (before) | v07b (after) | real, sky background.
Reads <work>/check/<frame>_{v06,v07a,v07b}.png written by repair_check.py. Diagnostic only.

  python evidence_crops.py --work 05_cleaned/repair_v07b --out SHEET.jpg --crops "raw_0448:0,0,1629,500:attic;..."
"""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw
ap = argparse.ArgumentParser()
ap.add_argument("--work", required=True); ap.add_argument("--out", required=True); ap.add_argument("--crops", required=True)
ap.add_argument("--width", type=int, default=480)
a = ap.parse_args()
gt = Path("04_training/dataset/images")
rows = []
for spec in a.crops.split(";"):
    n, box, label = spec.split(":")
    box = tuple(int(v) for v in box.split(","))
    ims = [Image.open(Path(a.work) / "check" / ("%s_%s.png" % (n, t))) for t in ("v06", "v07a", "v07b")]
    ims.append(Image.open(gt / ("%s.jpg" % n)).convert("RGB"))
    H = int(a.width * (box[3] - box[1]) / (box[2] - box[0]))
    row = Image.new("RGB", (4 * a.width + 12, H + 18))
    for i, im in enumerate(ims):
        row.paste(im.crop(box).resize((a.width, H), Image.LANCZOS), (i * (a.width + 4), 18))
    ImageDraw.Draw(row).text((4, 3), "%s  %s   |  v06  |  v07a (before)  |  v07b (after)  |  real" % (n, label), fill=(255, 255, 255))
    rows.append(row)
sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows)))
y = 0
for r in rows:
    sheet.paste(r, (0, y)); y += r.height
sheet.save(a.out, quality=90); print("->", a.out)
