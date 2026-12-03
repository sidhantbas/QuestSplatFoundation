#!/usr/bin/env python3
"""Fixed per-frame building masks for gating the cleaning passes.

  python building_mask.py --before master.ply --after v01_crop.ply --cameras <txt> --eval-list <dir> \
      --out building_mask.npz --csv building_frames.csv [--alpha-min 0.9 --max-diff 0.04 --frame-frac 0.5]

A pixel is a building pixel if, in the cropped version, it is solid (alpha >= --alpha-min) AND its colour is
essentially unchanged by the crop (max channel |before - after| < --max-diff), i.e. it is explained by
geometry inside the play-area box rather than by the trees/sky that the crop removed.
A frame is a building frame if at least --frame-frac of its pixels are building pixels.
"""
import argparse
import csv
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--before", required=True)
    ap.add_argument("--after", required=True)
    ap.add_argument("--cameras", required=True)
    ap.add_argument("--eval-list", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--csv", required=True)
    ap.add_argument("--alpha-min", type=float, default=0.9)
    ap.add_argument("--max-diff", type=float, default=0.04)
    ap.add_argument("--frame-frac", type=float, default=0.5)
    a = ap.parse_args()
    p = Path(a.eval_list)
    names = sorted(x.stem for x in p.glob("*.png")) if p.is_dir() else [l.strip() for l in open(p) if l.strip()]
    s0, s1 = rs.load_splats(a.before), rs.load_splats(a.after)
    cams = rs.load_cameras(a.cameras)
    masks, rows = {}, []
    for n in names:
        rgb0, _ = rs.render(s0, cams[n])
        rgb1, al1 = rs.render(s1, cams[n])
        m = (al1 >= a.alpha_min) & (np.abs(rgb0 - rgb1).max(2) < a.max_diff)
        masks[n] = np.packbits(m)
        frac = float(m.mean())
        rows.append((n, round(frac, 4), frac >= a.frame_frac))
    np.savez_compressed(a.out, shape=np.array(m.shape), **masks)
    with open(a.csv, "w", newline="") as fh:
        w = csv.writer(fh)
        w.writerow(["image", "building_pixel_frac", "building_frame"])
        w.writerows(rows)
    b = [r for r in rows if r[2]]
    print("building frames: %d / %d (pixel fraction >= %.2f)" % (len(b), len(rows), a.frame_frac))
    print("excluded:", ", ".join("%s(%.2f)" % (r[0], r[1]) for r in rows if not r[2]))


if __name__ == "__main__":
    main()
