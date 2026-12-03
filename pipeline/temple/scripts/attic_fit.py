#!/usr/bin/env python3
"""Fit the arch block's attic top plane and rectangular footprint to the real photos' sky silhouettes.

  python attic_fit.py --out attic_plane.json      (then: deblob.py --attic attic_plane.json)

The roof was never seen, so the splat cannot say where the attic top is; the photos can: in every training photo
where the attic stands against the sky, the projected attic box (footprint u0..u1, f0..f1 in building units, from
height 1.62 up to the plane h = c + a u + b f, level-frame aligned height) must cover no sky pixels and have sky right
outside it. Score = sky pixels inside + 0.5 x non-sky pixels in an 8 px ring outside (half resolution, sky masks from
sky_mask.py); coarse grid on (c, b), then coordinate descent on all 7 parameters. Uses only cameras + photos, so the
result holds for any splat trained on this COLMAP model (temple_core, a retrain).
"""
import argparse
import json
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.spatial import ConvexHull

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402
from sky_mask import sky_mask  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
S = 0.5


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    c, A, _ = tf.level_frame()
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    o, u, f = bf["origin"], bf["u"], bf["f"]

    def b2c(P):
        al = np.zeros_like(P)
        al[:, :2] = o[:2] + P[:, :1] * u[:2] + P[:, 1:2] * f[:2]
        al[:, 2] = P[:, 2]
        return al @ A + c

    def poly(cam, p, hb=1.62):
        cor = []
        for uu in (p["u0"], p["u1"]):
            for ff in (p["f0"], p["f1"]):
                cor += [(uu, ff, hb), (uu, ff, p["c"] + p["a"] * uu + p["b"] * ff)]
        pc = b2c(np.array(cor)) @ cam["R"].T + cam["t"]
        if (pc[:, 2] < 0.05).any():
            return None
        uv = np.c_[cam["fx"] * pc[:, 0] / pc[:, 2] + cam["cx"], cam["fy"] * pc[:, 1] / pc[:, 2] + cam["cy"]] * S
        return [tuple(q) for q in uv[ConvexHull(uv).vertices]]

    cams = rs.load_cameras(ROOT / "05_cleaned/render_cameras_txt")
    names = sorted(x[:-4] for x in os.listdir(ROOT / "04_training/dataset/images"))
    held = set(names[::8])
    p = {"c": 1.9, "a": 0.0, "b": 0.0, "u0": -1.51, "u1": 1.39, "f0": -0.875, "f1": 0.90}
    views = []
    for n in names:
        if n in held:
            continue
        cam = cams[n]
        pp = poly(cam, p)
        if pp is None:
            continue
        W, H = int(cam["W"] * S), int(cam["H"] * S)
        P = np.array(pp)
        if P[:, 1].min() < 10 or P[:, 0].min() < -W or P[:, 0].max() > 2 * W:
            continue
        im = np.asarray(Image.open(ROOT / "04_training/dataset/images" / ("%s.jpg" % n)).convert("RGB").resize((W, H)), np.float32) / 255
        sky = sky_mask(im, erode=2)
        m = Image.new("L", (W, H), 0)
        ImageDraw.Draw(m).polygon(pp, fill=1)
        m = np.array(m, bool)
        ring = ndimage.binary_dilation(m, iterations=12) & ~m
        if sky[ring].mean() < 0.3 or m.sum() < 500:
            continue
        views.append((n, cam, sky, W, H))
    print(len(views), "views")

    def score(p):
        tot = 0.0
        for n, cam, sky, W, H in views:
            pp = poly(cam, p)
            m = Image.new("L", (W, H), 0)
            ImageDraw.Draw(m).polygon(pp, fill=1)
            m = np.array(m, bool)
            ring = ndimage.binary_dilation(m, iterations=8) & ~m
            tot += (sky[m].sum() + (~sky[ring]).sum() * 0.5) / max(1, ring.sum())
        return tot / len(views)

    best = None
    for b in np.arange(-0.04, 0.121, 0.02):
        for cc in np.arange(1.70, 2.01, 0.01):
            q = {**p, "c": cc, "b": b}
            v = score(q)
            if best is None or v < best[0]:
                best = (v, q)
    cur, p = best
    steps = {"c": 0.01, "b": 0.01, "a": 0.01, "u0": 0.02, "u1": 0.02, "f0": 0.02, "f1": 0.02}
    for rnd in range(5):
        for k in steps:
            for d in (-3, -2, -1, 1, 2, 3):
                q = dict(p)
                q[k] = p[k] + d * steps[k]
                v = score(q)
                if v < cur - 1e-5:
                    cur, p = v, q
        print("round", rnd, round(cur, 4), {k: round(v, 4) for k, v in p.items()})
        steps = {k: v * 0.5 for k, v in steps.items()}
    out = {"c": p["c"], "a": p["a"], "b": p["b"], "u": [p["u0"], p["u1"]], "f": [p["f0"], p["f1"]], "score": cur,
           "views": [v[0] for v in views]}
    Path(a.out).write_text(json.dumps(out, indent=1))
    print(json.dumps(out))


if __name__ == "__main__":
    main()
