#!/usr/bin/env python3
"""PSNR of Brush's held-out eval renders against the ground-truth training images.

Usage: python3 -I -B eval_psnr.py <eval_dir> <gt_images_dir> [--csv out.csv]

<eval_dir> holds Brush's --eval-save-to-disk renders (<name>.png). The ground truth is
<gt_images_dir>/<name>.jpg (the undistorted images Brush trained from). PSNR is computed per
image over RGB in [0,1] (10*log10(1/MSE)) and averaged over images (the usual 3DGS convention).
"""
import argparse
import csv
import math
from pathlib import Path

import numpy as np
from PIL import Image


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("eval_dir")
    ap.add_argument("gt_dir")
    ap.add_argument("--csv")
    a = ap.parse_args()
    rows = []
    for r in sorted(Path(a.eval_dir).glob("*.png")):
        gt = Path(a.gt_dir) / (r.stem + ".jpg")
        x = np.asarray(Image.open(r).convert("RGB"), dtype=np.float64) / 255.0
        y = np.asarray(Image.open(gt).convert("RGB"), dtype=np.float64) / 255.0
        if x.shape != y.shape:
            raise SystemExit("size mismatch for %s: %s vs %s" % (r.name, x.shape, y.shape))
        mse = float(np.mean((x - y) ** 2))
        rows.append((r.stem, 10 * math.log10(1.0 / mse) if mse > 0 else float("inf")))
    ps = [p for _, p in rows]
    print("images: %d  mean PSNR: %.2f dB  median: %.2f  min: %.2f (%s)  max: %.2f (%s)" % (
        len(ps), np.mean(ps), np.median(ps), min(ps), min(rows, key=lambda t: t[1])[0],
        max(ps), max(rows, key=lambda t: t[1])[0]))
    if a.csv:
        with open(a.csv, "w", newline="") as fh:
            w = csv.writer(fh)
            w.writerow(["image", "psnr_db"])
            w.writerows((n, round(p, 3)) for n, p in rows)


if __name__ == "__main__":
    main()
