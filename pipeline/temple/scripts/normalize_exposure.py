#!/usr/bin/env python3
"""Colour consistency: undo the phone's per-frame auto-exposure / white balance before retraining.

  python normalize_exposure.py --ply REF.ply --dataset 04_training/dataset_rgba --undist 04_training/dataset_2400_undist \
      --out-rgba 02_frames_rgba_norm --out-dataset 04_training/dataset_rgba_norm

The reference splat averages all frames, so it holds the 'consensus' stone colour. For every training image:
render the reference at 1/4 of the 2445 px camera, and on pixels that are solid in both (stencil alpha > 0.9, render
alpha > 0.95) and well exposed (photo luminance 0.08-0.92) take per-channel gain = median(render) / median(photo).
Gains are smoothed along the walk (median of the frame and its 2 neighbours on each side, by name order within the
raw / colonnade sequences), clipped to 0.6-1.6, and applied to the RGBA photo (alpha unchanged).
Writes gains.csv; the new dataset reuses the original COLMAP model and image names.
"""
import argparse
import csv
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--dataset", required=True)
    ap.add_argument("--undist", required=True)
    ap.add_argument("--rgba", default="02_frames_rgba")
    ap.add_argument("--out-rgba", required=True)
    ap.add_argument("--out-dataset", required=True)
    ap.add_argument("--scale", type=float, default=0.25)
    a = ap.parse_args()
    order = list(csv.DictReader(open(Path(a.dataset) / "image_order.csv")))
    cams = rs.load_cameras(Path(a.undist) / "sparse_txt")
    s = rs.load_splats(a.ply)
    raw = {}
    for row in order:
        n = row["original"].rsplit(".", 1)[0]
        c = dict(cams[n]); k = a.scale
        c.update(W=int(c["W"] * k), H=int(c["H"] * k), fx=c["fx"] * k, fy=c["fy"] * k, cx=c["cx"] * k, cy=c["cy"] * k)
        ph = np.asarray(Image.open(Path(a.rgba) / (n + ".png")).convert("RGBA").resize((c["W"], c["H"]), Image.BOX), np.float32) / 255
        rgb, al = rs.render(s, c)
        lum = ph[..., :3].mean(2)
        sel = (ph[..., 3] > 0.9) & (al > 0.95) & (lum > 0.08) & (lum < 0.92)
        if sel.sum() < 2000:
            raw[n] = (np.array([1.0, 1.0, 1.0]), int(sel.sum()))
            continue
        g = np.median(rgb[sel] / np.maximum(al[sel, None], 1e-3), 0) / np.maximum(np.median(ph[..., :3][sel], 0), 1e-3)
        raw[n] = (g, int(sel.sum()))
        print(n, np.round(g, 3), sel.sum(), flush=True)
    # smooth along each sequence
    names = sorted(raw)
    G = np.array([raw[n][0] for n in names])
    seq = np.array([n.split("_")[0] for n in names])
    Gs = G.copy()
    for sq in np.unique(seq):
        idx = np.flatnonzero(seq == sq)
        for c in range(3):
            Gs[idx, c] = ndimage.median_filter(G[idx, c], size=5, mode="nearest")
    Gs = np.clip(Gs, 0.6, 1.6)
    out = Path(a.out_rgba)
    out.mkdir(parents=True, exist_ok=True)
    with open(out / "gains.csv", "w", newline="") as fh:
        w = csv.writer(fh)
        w.writerow(["image", "gain_r", "gain_g", "gain_b", "raw_r", "raw_g", "raw_b", "pixels"])
        for i, n in enumerate(names):
            w.writerow([n, *np.round(Gs[i], 4), *np.round(G[i], 4), raw[n][1]])
    gain = dict(zip(names, Gs))
    ds = Path(a.out_dataset)
    (ds / "images").mkdir(parents=True, exist_ok=True)
    for row in order:
        n = row["original"].rsplit(".", 1)[0]
        dst = out / (n + ".png")
        if not dst.exists():
            im = np.asarray(Image.open(Path(a.rgba) / (n + ".png")).convert("RGBA"), np.float32)
            im[..., :3] = np.clip(im[..., :3] * gain[n][None, None, :], 0, 255)
            Image.fromarray((im + 0.5).astype(np.uint8), "RGBA").save(dst, compress_level=3)
        link = ds / "images" / row["dataset_name"]
        if not link.exists():
            link.hardlink_to(dst)
    shutil.copytree(Path(a.dataset) / "sparse", ds / "sparse", dirs_exist_ok=True)
    shutil.copy(Path(a.dataset) / "image_order.csv", ds / "image_order.csv")
    lg = np.log(Gs.mean(1))
    print("gains: brightness spread (std of log gain) %.3f, range %.2f-%.2f; images %d -> %s" %
          (lg.std(), np.exp(lg.min()), np.exp(lg.max()), len(order), ds))


if __name__ == "__main__":
    main()
