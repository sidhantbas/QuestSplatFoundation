#!/usr/bin/env python3
"""Fair comparison of two solidity_diag runs on the reference's building pixels, with exclusion masks applied.

  python gate_compare.py --ref 05_cleaned/analysis_v06/solidity --test DIR --out DIR/gate.json \
      [--exclusions 05_cleaned/exclusion_masks.npz] [--frames @05_cleaned/diagnostic/building_frames_46.txt]

Pixels compared: building pixels (--masks-from or ref: masks.npz) minus exclusion pixels; floor = those & ref/floor_masks.npz,
walls/columns/roof = the rest. Both runs are rebuilt from their PNGs (color_black + alpha) the same way, so the
comparison is like for like: sky render = rgb + (1 - alpha) * sky, PSNR against the real frame on those pixels.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image

SKY = np.array([247, 250, 255]) / 255.0


def load_masks(p):
    z = np.load(p)
    shape = tuple(z["shape"])
    return z, lambda k: np.unpackbits(z[k])[: shape[0] * shape[1]].reshape(shape).astype(bool)


def psnr(a, b, m):
    if m.sum() == 0:
        return float("nan")
    mse = float(((a[m] - b[m]) ** 2).mean())
    return 10 * np.log10(1.0 / max(mse, 1e-12))


def run_stats(d, names, B, F, X, gtdir):
    tot = {k: [0, 0] for k in ("all", "floor", "walls")}
    per = {}
    for n in names:
        rgb = np.asarray(Image.open(Path(d) / "color_black" / ("%s.png" % n)), dtype=np.float32) / 255
        al = np.asarray(Image.open(Path(d) / "alpha" / ("%s.png" % n)), dtype=np.float32) / 255
        gt = np.asarray(Image.open(Path(gtdir) / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255
        b = B(n) & ~X(n)
        f = b & F(n)
        for k, m in (("all", b), ("floor", f), ("walls", b & ~f)):
            tot[k][0] += int(m.sum())
            tot[k][1] += int((m & (al < 0.9)).sum())
        sky = np.clip(rgb + (1 - al)[..., None] * SKY, 0, 1)
        per[n] = {"psnr_sky_building": psnr(sky, gt, b), "building_px": int(b.sum())}
    sol = {k: 100.0 * v[1] / max(1, v[0]) for k, v in tot.items()}
    ps = np.array([per[n]["psnr_sky_building"] for n in names])
    return {"solidity_alpha_lt_0.9_pct": sol, "pixels": {k: v[0] for k, v in tot.items()},
            "psnr_sky_building_median": float(np.nanmedian(ps)), "per_frame": per}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ref", required=True)
    ap.add_argument("--test", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--exclusions", default="05_cleaned/exclusion_masks.npz")
    ap.add_argument("--frames", default="@05_cleaned/diagnostic/building_frames_46.txt")
    ap.add_argument("--gt", default="04_training/dataset/images")
    ap.add_argument("--masks-from", help="dir with the building masks.npz / floor_masks.npz (default: --ref)")
    a = ap.parse_args()
    names = [l.strip() for l in open(a.frames[1:]) if l.strip()] if a.frames.startswith("@") else a.frames.split(",")
    md = Path(a.masks_from or a.ref)
    _, B = load_masks(md / "masks.npz")
    _, F = load_masks(md / "floor_masks.npz")
    if a.exclusions and a.exclusions != "none":
        _, X = load_masks(a.exclusions)
    else:
        X = lambda n: np.zeros_like(B(n))  # noqa: E731
    r = run_stats(a.ref, names, B, F, X, a.gt)
    t = run_stats(a.test, names, B, F, X, a.gt)
    d = {n: t["per_frame"][n]["psnr_sky_building"] - r["per_frame"][n]["psnr_sky_building"] for n in names}
    worst = sorted(d.items(), key=lambda kv: kv[1])[:5]
    res = {"ref": a.ref, "test": a.test, "exclusions": a.exclusions,
           "ref_solidity": r["solidity_alpha_lt_0.9_pct"], "test_solidity": t["solidity_alpha_lt_0.9_pct"],
           "delta_points": {k: t["solidity_alpha_lt_0.9_pct"][k] - r["solidity_alpha_lt_0.9_pct"][k] for k in r["solidity_alpha_lt_0.9_pct"]},
           "ref_psnr_median": r["psnr_sky_building_median"], "test_psnr_median": t["psnr_sky_building_median"],
           "delta_psnr_median": t["psnr_sky_building_median"] - r["psnr_sky_building_median"],
           "worst5_delta": worst,
           "test_worst5_abs": sorted(((n, t["per_frame"][n]["psnr_sky_building"]) for n in names), key=lambda kv: kv[1])[:5],
           "pixels_compared": r["pixels"],
           "per_frame": {n: {"ref": r["per_frame"][n]["psnr_sky_building"], "test": t["per_frame"][n]["psnr_sky_building"],
                             "delta": d[n]} for n in names}}
    Path(a.out).write_text(json.dumps(res, indent=2))
    print(json.dumps({k: v for k, v in res.items() if k != "per_frame"}, indent=1))


if __name__ == "__main__":
    main()
