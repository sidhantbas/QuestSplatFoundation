#!/usr/bin/env python3
"""Diagnostic only (writes renders and stats, never edits a .ply): is the building solid?

  python solidity_diag.py --ply V.ply --label v06 --out DIR --frames a,b,c|@file \
      --cameras <txt> --gt <images> --footprint building_footprint.json --frame-json analysis_report.json \
      [--sky R,G,B | --sky-from-gt] [--ref-dir DIR_of_reference_run]

For each frame it renders twice:
  1. colour (black background) + accumulated alpha
  2. a label pass where every splat whose centre lies in the building footprint has colour 1 and all others 0,
     giving per pixel the building's share of the composited weight.
Building pixel: building weight >= 0.5 x total alpha and building weight >= 0.1 (the building is the dominant
visible surface). With --ref-dir, the reference run's building pixels are reused, so different versions are
compared on identical pixels; void pixels (ref alpha >= 0.9, this alpha < 0.5) are split into building vs background.
Sky render: rgb + (1 - alpha) * sky (simulates a Unity skybox). --sky-from-gt estimates the sky colour as the
median of real-frame pixels where nothing is rendered (alpha < 0.05), in the upper 45% of the frame, bright
(mean > 0.55) and low-saturation (max-min < 0.25).

Outputs in DIR: color_black/, alpha/ (8-bit), sky/, masks.npz (building pixels), stats.csv, summary.json
"""
import argparse
import csv
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--label", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--frames", required=True)
    ap.add_argument("--cameras", required=True)
    ap.add_argument("--gt", required=True)
    ap.add_argument("--footprint", required=True)
    ap.add_argument("--frame-json", required=True)
    ap.add_argument("--sky")
    ap.add_argument("--sky-from-gt", action="store_true")
    ap.add_argument("--ref-dir")
    ap.add_argument("--max-height", type=float, default=2.0,
                    help="building splats: centre height <= this in the level frame (building top is ~1.95)")
    ap.add_argument("--max-scale", type=float, default=0.25,
                    help="building splats: largest axis <= this (excludes large sky-backdrop / haze splats)")
    a = ap.parse_args()
    out = Path(a.out)
    for d in ("color_black", "alpha", "sky"):
        (out / d).mkdir(parents=True, exist_ok=True)
    frames = [l.strip() for l in open(a.frames[1:])] if a.frames.startswith("@") else a.frames.split(",")
    frames = [f for f in frames if f]

    s = rs.load_splats(a.ply)
    fr = json.load(open(a.frame_json))
    fp = json.load(open(a.footprint))
    al = (s["xyz"] - np.array(fr["centre_colmap_coords"])) @ np.array(fr["aligned_axes_rows_axis1_axis2_up"]).T
    flag = ((al[:, 0] >= fp["footprint_axis1"][0]) & (al[:, 0] <= fp["footprint_axis1"][1]) &
            (al[:, 1] >= fp["footprint_axis2"][0]) & (al[:, 1] <= fp["footprint_axis2"][1]) &
            (al[:, 2] <= a.max_height) & (s["scale"].max(1) <= a.max_scale)).astype(float)
    print("building-flagged splats: %d of %d" % (int(flag.sum()), len(flag)))
    lab = dict(s)
    sh = np.zeros((len(flag), 1, 3))
    sh[:, 0, :] = ((flag - 0.5) / rs.SH_C0)[:, None]
    lab["sh"] = sh
    cams = rs.load_cameras(a.cameras)

    ref_masks = ref_alpha = None
    if a.ref_dir:
        z = np.load(Path(a.ref_dir) / "masks.npz")
        shape = tuple(z["shape"])
        ref_masks = {n: np.unpackbits(z[n])[: shape[0] * shape[1]].reshape(shape).astype(bool) for n in frames}
        ref_alpha = {n: np.asarray(Image.open(Path(a.ref_dir) / "alpha" / ("%s.png" % n)), dtype=np.float32) / 255.0 for n in frames}

    res, sky_samples = {}, []
    for n in frames:
        rgb, alpha = rs.render(s, cams[n])
        bw, _ = rs.render(lab, cams[n])
        bweight = bw[..., 0]
        gt = np.asarray(Image.open(Path(a.gt) / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255.0
        bmask = (bweight >= 0.5 * np.maximum(alpha, 1e-6)) & (bweight >= 0.1)
        res[n] = (rgb, alpha, bmask, gt)
        if a.sky_from_gt:
            H = gt.shape[0]
            up = np.zeros(alpha.shape, bool)
            up[: int(0.45 * H)] = True
            cand = up & (alpha < 0.05) & (gt.mean(2) > 0.55) & ((gt.max(2) - gt.min(2)) < 0.25)
            if cand.any():
                sky_samples.append(gt[cand][:: max(1, int(cand.sum() // 20000))])
    if a.sky_from_gt:
        allsky = np.concatenate(sky_samples)
        sky = np.median(allsky, 0)
        print("sky colour (median of %d real sky pixels): RGB %s = %s" % (len(allsky), np.round(sky, 4).tolist(),
                                                                            (sky * 255).round().astype(int).tolist()))
    else:
        sky = np.array([float(x) for x in a.sky.split(",")])

    rows, masks = [], {}
    for n in frames:
        rgb, alpha, bmask, gt = res[n]
        use = ref_masks[n] if ref_masks is not None else bmask
        masks[n] = np.packbits(bmask)
        skyimg = np.clip(rgb + (1.0 - alpha)[..., None] * sky[None, None, :], 0, 1)
        Image.fromarray(rs.to_u8(rgb)).save(out / "color_black" / ("%s.png" % n))
        Image.fromarray(rs.to_u8(alpha)).save(out / "alpha" / ("%s.png" % n))
        Image.fromarray(rs.to_u8(skyimg)).save(out / "sky" / ("%s.jpg" % n), quality=92)
        nb = max(1, int(use.sum()))
        r = {"image": n, "building_pixel_frac": float(use.mean()),
             "bld_alpha_lt_0.9_pct": 100.0 * float((alpha[use] < 0.9).sum()) / nb,
             "bld_alpha_lt_0.5_pct": 100.0 * float((alpha[use] < 0.5).sum()) / nb,
             "bld_alpha_mean": float(alpha[use].mean()) if use.any() else float("nan"),
             "psnr_black": rs.psnr(rgb, gt), "psnr_sky": rs.psnr(skyimg, gt),
             "psnr_sky_building_px": rs.psnr(skyimg, gt, use)}
        if ref_alpha is not None:
            void = (ref_alpha[n] >= 0.9) & (alpha < 0.5)
            r["void_px"] = int(void.sum())
            r["void_in_building_px"] = int((void & use).sum())
            r["void_in_background_px"] = int((void & ~use).sum())
            r["void_building_share_pct"] = 100.0 * r["void_in_building_px"] / max(1, r["void_px"])
            r["void_frac_of_building_pct"] = 100.0 * r["void_in_building_px"] / nb
            np.save(out / ("void_%s.npy" % n), np.packbits(void))
        rows.append(r)
    np.savez_compressed(out / "masks.npz", shape=np.array(alpha.shape), **masks)
    cols = list(rows[0].keys())
    with open(out / "stats.csv", "w", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=cols)
        w.writeheader()
        for r in rows:
            w.writerow({k: (round(v, 4) if isinstance(v, float) else v) for k, v in r.items()})
    tot_b = sum(int((res[n][2] if ref_masks is None else ref_masks[n]).sum()) for n in frames)
    tot_lt09 = sum(int(((res[n][1] < 0.9) & (res[n][2] if ref_masks is None else ref_masks[n])).sum()) for n in frames)
    tot_lt05 = sum(int(((res[n][1] < 0.5) & (res[n][2] if ref_masks is None else ref_masks[n])).sum()) for n in frames)
    summ = {"label": a.label, "ply": a.ply, "frames": frames, "sky_rgb": sky.tolist(),
            "building_splat_rule": "centre in footprint, height <= %.2f, largest axis <= %.2f" % (a.max_height, a.max_scale),
            "building_splats_flagged": int(flag.sum()),
            "building_pixels_total": tot_b,
            "building_alpha_lt_0.9_pct_pooled": 100.0 * tot_lt09 / max(1, tot_b),
            "building_alpha_lt_0.5_pct_pooled": 100.0 * tot_lt05 / max(1, tot_b),
            "psnr_black_median": float(np.median([r["psnr_black"] for r in rows])),
            "psnr_sky_median": float(np.median([r["psnr_sky"] for r in rows])),
            "psnr_sky_building_px_median": float(np.median([r["psnr_sky_building_px"] for r in rows]))}
    if ref_alpha is not None:
        vt = sum(r["void_px"] for r in rows)
        vb = sum(r["void_in_building_px"] for r in rows)
        summ.update({"void_px_total": vt, "void_in_building_px_total": vb,
                     "void_building_share_pct": 100.0 * vb / max(1, vt),
                     "void_frac_of_building_pct_pooled": 100.0 * vb / max(1, tot_b)})
    (out / "summary.json").write_text(json.dumps(summ, indent=2))
    print(json.dumps({k: v for k, v in summ.items() if k != "frames"}, indent=2))


if __name__ == "__main__":
    main()
