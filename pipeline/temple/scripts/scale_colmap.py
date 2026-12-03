#!/usr/bin/env python3
"""Stage B2: scale a COLMAP text model's intrinsics (and 2D keypoints) by a factor; poses and 3D points unchanged.

  python scale_colmap.py --src 03_colmap/sparse_with_colonnade_txt/0 --factor 1.5 --width 2400 --height 1350 \
      --out-txt 03_colmap/sparse_2400_txt/0 --out-bin 03_colmap/sparse_2400/0

COLMAP's image origin is the top-left corner of the top-left pixel, so a pure resize by s maps x -> s*x:
fx, fy, cx, cy and every keypoint are multiplied by s; OPENCV distortion (k1, k2, p1, p2) acts on normalised
coordinates and is unchanged.
"""
import argparse
import shutil
import subprocess
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument("--src", required=True)
ap.add_argument("--factor", type=float, required=True)
ap.add_argument("--width", type=int, required=True)
ap.add_argument("--height", type=int, required=True)
ap.add_argument("--out-txt", required=True)
ap.add_argument("--out-bin", required=True)
a = ap.parse_args()
src, ot, ob = Path(a.src), Path(a.out_txt), Path(a.out_bin)
for p in (ot, ob):
    if p.exists() and any(p.iterdir()):
        raise SystemExit("refusing to overwrite %s" % p)
    p.mkdir(parents=True, exist_ok=True)
s = a.factor
out = []
for l in open(src / "cameras.txt"):
    if l.startswith("#") or not l.strip():
        out.append(l)
        continue
    f = l.split()
    model = f[1]
    p = list(map(float, f[4:]))
    if model not in ("OPENCV", "PINHOLE"):
        raise SystemExit("unsupported model %s" % model)
    p[0] *= s; p[1] *= s; p[2] *= s; p[3] *= s
    out.append(" ".join([f[0], model, str(a.width), str(a.height)] + [repr(x) for x in p]) + "\n")
(ot / "cameras.txt").write_text("".join(out))
lines = open(src / "images.txt").read().splitlines(True)
out, data = [], [l for l in lines if not l.startswith("#")]
out += [l for l in lines if l.startswith("#")]
for i in range(0, len(data), 2):
    out.append(data[i])
    f = data[i + 1].split()
    for j in range(0, len(f), 3):
        f[j] = repr(float(f[j]) * s)
        f[j + 1] = repr(float(f[j + 1]) * s)
    out.append(" ".join(f) + "\n")
(ot / "images.txt").write_text("".join(out))
shutil.copy(src / "points3D.txt", ot / "points3D.txt")
if (src / "rigs.txt").exists():
    shutil.copy(src / "rigs.txt", ot / "rigs.txt")
if (src / "frames.txt").exists():
    shutil.copy(src / "frames.txt", ot / "frames.txt")
subprocess.run(["colmap", "model_converter", "--input_path", str(ot), "--output_path", str(ob), "--output_type", "BIN"],
               check=True)
print("scaled model x%.3f -> %s, %s" % (s, ot, ob))
