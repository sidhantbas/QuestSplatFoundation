#!/usr/bin/env python3
"""Evaluate one splat version on Brush's held-out frames and compare it to the previous version.

  python eval_version.py --ply V.ply --label v01 --out 05_cleaned/analysis_v01 \
      --cameras 05_cleaned/render_cameras_txt --gt 04_training/dataset/images --eval-list 04_training/eval_30000 \
      [--prev-dir 05_cleaned/analysis_v00_master --prev-label master] \
      [--mask-dir 05_cleaned/analysis_v01] [--building-cov 0.7]

Writes to --out:
  psnr.csv       per frame: full-frame PSNR, coverage (alpha > 0.5), building-mask PSNR, delta vs prev,
                 hole fraction vs prev
  alpha.npz      per-frame alpha (uint8) for later hole checks / masks
  renders/       the 3 standard views (raw_0832, raw_0209, col_1908) + prev|new side-by-sides
  eval_summary.json / .md

Building frames: held-out frames whose coverage in the --mask-dir version (the crop, v01) is >= --building-cov,
so far-field-dominated views are excluded. Building mask: pixels with alpha > 0.5 in that version.
Hole pixels: inside the building mask, alpha >= 0.9 in the previous version but < 0.5 in this one.
"""
import argparse
import csv
import json
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402

VIEWS = [("front arch", "raw_0832"), ("colonnade exterior", "raw_0209"), ("colonnade interior", "col_1908")]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--label", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--cameras", required=True)
    ap.add_argument("--gt", required=True)
    ap.add_argument("--eval-list", required=True)
    ap.add_argument("--prev-dir")
    ap.add_argument("--prev-label")
    ap.add_argument("--mask-dir")
    ap.add_argument("--building-cov", type=float, default=0.7)
    ap.add_argument("--mask-file", help="building_mask.npz from building_mask.py (preferred over --mask-dir)")
    ap.add_argument("--frames-csv", help="building_frames.csv from building_mask.py (which frames are building frames)")
    a = ap.parse_args()
    out = Path(a.out)
    (out / "renders").mkdir(parents=True, exist_ok=True)
    p = Path(a.eval_list)
    names = sorted(x.stem for x in p.glob("*.png")) if p.is_dir() else [l.strip() for l in open(p) if l.strip()]

    t0 = time.time()
    s = rs.load_splats(a.ply)
    cams = rs.load_cameras(a.cameras)
    alphas, rows = {}, {}
    for n in names:
        rgb, alpha = rs.render(s, cams[n])
        gt = np.asarray(Image.open(Path(a.gt) / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255.0
        alphas[n] = (alpha * 255 + 0.5).astype(np.uint8)
        rows[n] = {"image": n, "psnr_db": rs.psnr(rgb, gt), "coverage": float((alpha > 0.5).mean()), "_rgb": rgb, "_gt": gt}
        if n in dict((v, k) for k, v in VIEWS):
            Image.fromarray(rs.to_u8(rgb)).save(out / "renders" / ("%s_%s.png" % (a.label, n)))
    np.savez_compressed(out / "alpha.npz", **alphas)
    render_s = time.time() - t0

    mask_alpha = np.load(Path(a.mask_dir) / "alpha.npz") if a.mask_dir else None
    fixed_masks, fixed_frames = None, None
    if a.mask_file:
        z = np.load(a.mask_file)
        shape = tuple(z["shape"])
        fixed_masks = {n: np.unpackbits(z[n])[: shape[0] * shape[1]].reshape(shape).astype(bool) for n in names}
        fixed_frames = {r["image"]: r["building_frame"] == "True" for r in csv.DictReader(open(a.frames_csv))}
    prev_alpha = np.load(Path(a.prev_dir) / "alpha.npz") if a.prev_dir else None
    prev_rows = {}
    if a.prev_dir:
        for r in csv.DictReader(open(Path(a.prev_dir) / "psnr.csv")):
            prev_rows[r["image"]] = r
    building = []
    for n in names:
        r = rows[n]
        m = None
        if fixed_masks is not None:
            m = fixed_masks[n]
            r["mask_coverage"] = float(m.mean())
            r["building_frame"] = fixed_frames[n]
        elif mask_alpha is not None:
            m = mask_alpha[n] > 127
            r["mask_coverage"] = float(m.mean())
            r["building_frame"] = r["mask_coverage"] >= a.building_cov
        if m is not None:
            r["psnr_building_mask_db"] = rs.psnr(r["_rgb"], r["_gt"], m)
            if r["building_frame"]:
                building.append(n)
        if prev_rows:
            r["delta_vs_prev_db"] = r["psnr_db"] - float(prev_rows[n]["psnr_db"])
        if prev_alpha is not None and m is not None:
            holes = m & (prev_alpha[n] >= 230) & (alphas[n] < 128)
            r["hole_frac_of_mask"] = float(holes.sum()) / max(1, int(m.sum()))
            r["hole_pixels"] = int(holes.sum())

    cols = ["image", "psnr_db", "coverage", "mask_coverage", "building_frame", "psnr_building_mask_db",
            "delta_vs_prev_db", "hole_pixels", "hole_frac_of_mask"]
    with open(out / "psnr.csv", "w", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for n in names:
            w.writerow({k: (round(v, 4) if isinstance(v, float) else v) for k, v in rows[n].items() if not k.startswith("_")})

    allp = np.array([rows[n]["psnr_db"] for n in names])
    summ = {"label": a.label, "ply": a.ply, "frames": len(names), "render_seconds": round(render_s, 1),
            "psnr_all_mean": float(allp.mean()), "psnr_all_median": float(np.median(allp))}
    if building:
        bp = np.array([rows[n]["psnr_db"] for n in building])
        bm = np.array([rows[n]["psnr_building_mask_db"] for n in building])
        summ.update({"building_frames": len(building), "building_frame_names": building,
                     "psnr_building_frames_median": float(np.median(bp)), "psnr_building_frames_mean": float(bp.mean()),
                     "psnr_building_mask_median": float(np.median(bm))})
    if prev_rows:
        pb = [float(prev_rows[n]["psnr_db"]) for n in building] if building else []
        summ["prev_label"] = a.prev_label
        if pb:
            summ["prev_psnr_building_frames_median"] = float(np.median(pb))
            summ["delta_building_frames_median_db"] = summ["psnr_building_frames_median"] - float(np.median(pb))
            pm = [float(prev_rows[n]["psnr_building_mask_db"]) for n in building if prev_rows[n].get("psnr_building_mask_db")]
            if len(pm) == len(building):
                summ["delta_building_mask_median_db"] = summ["psnr_building_mask_median"] - float(np.median(pm))
        summ["delta_all_median_db"] = summ["psnr_all_median"] - float(np.median([float(prev_rows[n]["psnr_db"]) for n in names]))
    if prev_alpha is not None and (mask_alpha is not None or fixed_masks is not None):
        hf = sorted(((rows[n]["hole_frac_of_mask"], n) for n in names), reverse=True)
        summ["hole_frac_max"] = hf[0][0]
        summ["hole_worst_frames"] = [(n, round(f, 5)) for f, n in hf[:5]]
        summ["hole_frac_median"] = float(np.median([f for f, _ in hf]))

    # side-by-side renders prev | new
    if a.prev_dir:
        for title, n in VIEWS:
            prev_png = Path(a.prev_dir) / "renders" / ("%s_%s.png" % (a.prev_label, n))
            new_png = out / "renders" / ("%s_%s.png" % (a.label, n))
            if not prev_png.exists():
                continue
            A = Image.open(prev_png).convert("RGB").resize((960, 536))
            B = Image.open(new_png).convert("RGB").resize((960, 536))
            c = Image.new("RGB", (1920, 566), "black")
            c.paste(A, (0, 30)); c.paste(B, (960, 30))
            d = ImageDraw.Draw(c)
            pr = prev_rows.get(n, {})
            d.text((8, 8), "%s - %s (%s)  PSNR %s dB" % (a.prev_label, title, n, pr.get("psnr_db", "?")), fill="white")
            d.text((968, 8), "%s - %s (%s)  PSNR %.2f dB" % (a.label, title, n, rows[n]["psnr_db"]), fill="white")
            c.save(out / "renders" / ("compare_%s_vs_%s_%s.jpg" % (a.prev_label, a.label, n)), quality=90)

    (out / "eval_summary.json").write_text(json.dumps(summ, indent=2))
    print(json.dumps({k: v for k, v in summ.items() if k != "building_frame_names"}, indent=2))


if __name__ == "__main__":
    main()
