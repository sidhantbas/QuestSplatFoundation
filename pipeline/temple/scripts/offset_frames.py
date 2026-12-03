#!/usr/bin/env python3
"""Stage B3: find frames whose pose is offset (col_1926-style): the render from the frame's camera is shifted
against the photo. Renders the splat at half resolution from every camera and measures the image translation
between render and photo by masked phase correlation on gradient images (only where the render is solid).
  python offset_frames.py --ply V.ply --cameras 05_cleaned/render_cameras_txt --gt 04_training/dataset/images --out CSV
"""
import argparse, csv, sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs, repair_merge as rm
from plyfile import PlyData

def grad(im):
    gx = np.zeros_like(im); gy = np.zeros_like(im)
    gx[:, 1:-1] = im[:, 2:] - im[:, :-2]; gy[1:-1] = im[2:] - im[:-2]
    return np.hypot(gx, gy)

def shift(a, b, m):
    w = np.outer(np.hanning(a.shape[0]), np.hanning(a.shape[1])) * m
    A = np.fft.fft2((a - a[m > 0].mean()) * w); B = np.fft.fft2((b - b[m > 0].mean()) * w)
    R = A * np.conj(B); R /= np.abs(R) + 1e-9
    r = np.fft.ifft2(R).real
    pk = np.unravel_index(np.argmax(r), r.shape)
    dy, dx = [p if p <= s // 2 else p - s for p, s in zip(pk, r.shape)]
    srt = np.sort(r.ravel())
    return dx, dy, float(srt[-1] / (np.abs(srt[:-10]).mean() + 1e-9))

ap = argparse.ArgumentParser(); ap.add_argument("--ply", required=True); ap.add_argument("--cameras", required=True)
ap.add_argument("--gt", required=True); ap.add_argument("--out", required=True); ap.add_argument("--scale", type=float, default=0.5)
a = ap.parse_args()
s = rm.splats_from_raw(PlyData.read(a.ply)["vertex"].data)
cams = rs.load_cameras(a.cameras)
rows = []
for n in sorted(cams):
    c = dict(cams[n]); k = a.scale
    c.update(W=int(c["W"] * k), H=int(c["H"] * k), fx=c["fx"] * k, fy=c["fy"] * k, cx=c["cx"] * k, cy=c["cy"] * k)
    rgb, al = rs.render(s, c)
    gt = np.asarray(Image.open(Path(a.gt) / ("%s.jpg" % n)).convert("L").resize((c["W"], c["H"]), Image.LANCZOS), dtype=np.float32) / 255
    m = (al > 0.5).astype(float)
    if m.mean() < 0.05:
        rows.append([n, "", "", "", round(float(m.mean()), 3)]); continue
    dx, dy, conf = shift(grad(rgb.mean(2)), grad(gt), m)
    rows.append([n, dx / k, dy / k, round(conf, 2), round(float(m.mean()), 3)])
    print(n, dx / k, dy / k, round(conf, 2), flush=True)
with open(a.out, "w", newline="") as fh:
    w = csv.writer(fh); w.writerow(["image", "shift_x_px_full", "shift_y_px_full", "peak_ratio", "solid_frac"]); w.writerows(rows)
