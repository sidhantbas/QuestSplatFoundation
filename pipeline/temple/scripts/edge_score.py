#!/usr/bin/env python3
"""Edge score: how many of the real photo's edges the splat reproduces, and how many edges it invents.

  python edge_score.py --ply A.ply [--ply B.ply ...] --out report.json [--frames @list]

Held-out building frames (never trained), 1629 px cameras. For each frame: render on the sky colour; Canny edges
(sigma 1.5) on the render and on the real photo, restricted to v06 building pixels minus the exclusion masks.
  recall    = photo edges with a render edge within 2 px   (detail the splat keeps)
  precision = render edges with a photo edge within 2 px   (edges that are real, not blur/floater artefacts)
  F1        = harmonic mean;  also building PSNR and a per-frame colour gain (median photo / render, per channel)
Writes medians, per-frame values and an edge sheet for 4 frames (photo edges green, render edges magenta, overlap white).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from skimage.feature import canny

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SKY = np.array([247, 250, 255]) / 255.0


def masks(path):
    z = np.load(path)
    sh = tuple(z["shape"])
    return lambda k: np.unpackbits(z[k])[: sh[0] * sh[1]].reshape(sh).astype(bool)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", action="append", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--frames", default="@" + str(ROOT / "05_cleaned/diagnostic/building_frames_46.txt"))
    ap.add_argument("--tol", type=float, default=2.0)
    ap.add_argument("--gains", default=None, help="gains.csv from normalize_exposure.py: compare against exposure-corrected photos")
    a = ap.parse_args()
    names = [l.strip() for l in open(a.frames[1:]) if l.strip()] if a.frames.startswith("@") else a.frames.split(",")
    names = [n for n in names if n != "col_1926"]  # wrong camera pose: edges cannot line up
    B = masks(ROOT / "05_cleaned/analysis_v06/solidity/masks.npz")
    X = masks(ROOT / "05_cleaned/exclusion_masks.npz")
    cams = rs.load_cameras(ROOT / "05_cleaned/render_cameras_txt")
    gains = {}
    if a.gains:
        import csv
        gains = {r["image"]: np.array([float(r["gain_r"]), float(r["gain_g"]), float(r["gain_b"])]) for r in csv.DictReader(open(a.gains))}
    res, sheet_rows = {}, []
    gt_cache = {}
    for p in a.ply:
        key = Path(p).stem
        s = rs.load_splats(p)
        per = {}
        for n in names:
            if n not in gt_cache:
                gt = np.asarray(Image.open(ROOT / "04_training/dataset/images" / ("%s.jpg" % n)).convert("RGB"), np.float32) / 255
                if n in gains:
                    gt = np.clip(gt * gains[n][None, None, :], 0, 1)
                gt_cache[n] = (gt, canny(gt.mean(2), sigma=1.5))
            gt, eg = gt_cache[n]
            rgb, al = rs.render(s, cams[n])
            im = np.clip(rgb + (1 - al)[..., None] * SKY, 0, 1)
            er = canny(im.mean(2), sigma=1.5)
            m = B(n) & ~X(n)
            dg = ndimage.distance_transform_edt(~eg)
            dr = ndimage.distance_transform_edt(~er)
            eg_m, er_m = eg & m, er & m
            rec = float((dr[eg_m] <= a.tol).mean()) if eg_m.any() else float("nan")
            pre = float((dg[er_m] <= a.tol).mean()) if er_m.any() else float("nan")
            f1 = 2 * rec * pre / max(1e-9, rec + pre)
            sel = m & (al > 0.9) & (gt.mean(2) > 0.08) & (gt.mean(2) < 0.92)
            gain = (np.median(gt[sel], 0) / np.maximum(np.median(im[sel], 0), 1e-3)).tolist() if sel.sum() > 500 else [1, 1, 1]
            per[n] = {"recall": rec, "precision": pre, "f1": f1, "psnr": rs.psnr(im, gt, m), "colour_gain": gain}
            if len(sheet_rows) < 4 * len(a.ply) and n in ("raw_0186", "raw_0546", "raw_0904", "col_1908"):
                vis = np.zeros(gt.shape)
                vis[eg_m] = [0.2, 1, 0.2]
                vis[er_m] = [1, 0.2, 1]
                vis[eg_m & (dr <= a.tol) & er_m] = [1, 1, 1]
                sheet_rows.append((key, n, im, vis))
        med = {k: float(np.nanmedian([v[k] for v in per.values()])) for k in ("recall", "precision", "f1", "psnr")}
        gains = np.array([v["colour_gain"] for v in per.values()])
        med["colour_gain_spread"] = float(np.std(np.log(gains.mean(1))))  # frame-to-frame brightness mismatch
        res[key] = {"median": med, "frames": per}
        print(key, json.dumps({k: round(v, 4) for k, v in med.items()}))
    Path(a.out).write_text(json.dumps(res, indent=1))
    if sheet_rows:
        W = 520
        H = int(W * 909 / 1629)
        sheet = Image.new("RGB", (2 * W + 4, len(sheet_rows) * (H + 2)))
        for i, (key, n, im, vis) in enumerate(sheet_rows):
            sheet.paste(Image.fromarray(rs.to_u8(im)).resize((W, H)), (0, i * (H + 2)))
            sheet.paste(Image.fromarray(rs.to_u8(vis)).resize((W, H)), (W + 4, i * (H + 2)))
        sheet.save(str(Path(a.out).with_suffix(".jpg")), quality=88)


if __name__ == "__main__":
    main()
