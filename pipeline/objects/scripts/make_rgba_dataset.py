#!/usr/bin/env python3
"""Object pipeline step 2: photos + subject masks -> Brush transparent-mode dataset.

  python make_rgba_dataset.py --images DIR --masks DIR --sparse COLMAP_SPARSE_DIR --out DATASET_DIR [--erode 1 --feather 1.0]

Alpha = subject mask, eroded by --erode px (drops background fringe on the silhouette) and feathered with a Gaussian
of sigma --feather px. Images are written as RGBA PNG; the COLMAP model is copied with image names changed to .png.
Frames whose mask is empty or covers < 0.5% of the image are left out of the model (reported).
"""
import argparse
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ap = argparse.ArgumentParser()
ap.add_argument("--images", required=True)
ap.add_argument("--masks", required=True)
ap.add_argument("--sparse", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--erode", type=int, default=1)
ap.add_argument("--feather", type=float, default=1.0)
a = ap.parse_args()
out = Path(a.out)
(out / "images").mkdir(parents=True, exist_ok=True)
(out / "sparse" / "0").mkdir(parents=True, exist_ok=True)
keep, skipped = set(), []
for f in sorted(Path(a.images).iterdir()):
    if f.suffix.lower() not in (".jpg", ".jpeg", ".png"):
        continue
    mp = Path(a.masks) / (f.stem + ".png")
    if not mp.exists():
        skipped.append((f.name, "no mask")); continue
    m = np.asarray(Image.open(mp).convert("L")) > 127
    if m.mean() < 0.005:
        skipped.append((f.name, "mask %.4f" % m.mean())); continue
    if a.erode:
        m = ndimage.binary_erosion(m, iterations=a.erode)
    alpha = ndimage.gaussian_filter(m.astype(np.float32), a.feather) if a.feather else m.astype(np.float32)
    rgb = np.asarray(Image.open(f).convert("RGB"))
    Image.fromarray(np.dstack([rgb, np.clip(alpha * 255 + 0.5, 0, 255).astype(np.uint8)]), "RGBA").save(
        out / "images" / (f.stem + ".png"), compress_level=3)
    keep.add(f.name)
with tempfile.TemporaryDirectory() as td:
    subprocess.run(["colmap", "model_converter", "--input_path", a.sparse, "--output_path", td, "--output_type", "TXT"],
                   check=True, capture_output=True)
    lines = open(Path(td) / "images.txt").read().splitlines(True)
    hdr = [l for l in lines if l.startswith("#")]
    data = [l for l in lines if not l.startswith("#")]
    outl, kept_ids = list(hdr), set()
    for i in range(0, len(data) - 1, 2):
        f = data[i].split()
        if f and f[9] in keep:
            kept_ids.add(f[0])
            f[9] = Path(f[9]).stem + ".png"
            outl += [" ".join(f) + "\n", data[i + 1]]
    (Path(td) / "images.txt").write_text("".join(outl))
    pts = []
    for l in open(Path(td) / "points3D.txt"):
        if l.startswith("#") or not l.strip():
            pts.append(l); continue
        f = l.split(); tr = f[8:]
        kp = [x for i in range(0, len(tr), 2) if tr[i] in kept_ids for x in (tr[i], tr[i + 1])]
        if kp:
            pts.append(" ".join(f[:8] + kp) + "\n")
    (Path(td) / "points3D.txt").write_text("".join(pts))
    fr = Path(td) / "frames.txt"
    if fr.exists():
        fl = [l for l in open(fr) if l.startswith("#") or not l.strip() or l.split()[-1] in kept_ids]
        fr.write_text("".join(fl))
    subprocess.run(["colmap", "model_converter", "--input_path", td, "--output_path", str(out / "sparse" / "0"),
                    "--output_type", "BIN"], check=True, capture_output=True)
print("dataset %s: %d images, skipped %d %s" % (out, len(keep), len(skipped), skipped[:10]))
