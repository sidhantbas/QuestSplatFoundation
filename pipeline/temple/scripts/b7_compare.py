#!/usr/bin/env python3
"""Stage B7: refined vs v08b, exclusions applied. Diagnostic only.

  python b7_compare.py --refined 04_training/temple_refined.ply --v08b 05_cleaned/temple_v08b_region.ply --out DIR

1. Building PSNR (sky background) and solidity: from solidity_diag runs of both (46 held-out building frames,
   1629 px cameras), compared with gate_compare.py on v06's building pixels minus exclusion pixels.
2. Evidence frames raw_0448, raw_0426, raw_0520, raw_0832, raw_0616: v08b | refined | real (1629 px, sky background).
3. Regrowing floaters: refined splats outside the v08b region (building boxes + keep boxes, building_region_v08b.json)
   and off the thin ground layer (|h - S| > 0.1) -> count, share, opacity-weighted share.
4. 4x zoom crops at the 2445 px cameras (undistorted 2400 frames): column edges against the sky, the coffered dome,
   the stage door, the plaza floor. Sharpness = mean gradient magnitude (Tenengrad) relative to the real crop, plus
   crop PSNR against the real frame.
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import region_cut as rc  # noqa: E402
import render_splat as rs  # noqa: E402
import repair_merge as rm  # noqa: E402
import temple_frame as tf  # noqa: E402
from plyfile import PlyData  # noqa: E402

SKY = np.array([247, 250, 255]) / 255.0
ROOT = tf.ROOT
# zoom crops (frame, x0, y0, w, h in 2445x1364 pixels, label); all frames are held out (never trained)
ZOOMS = [("raw_0546", 640, 380, 240, 135, "column edge against the sky"),
         ("raw_0904", 1000, 300, 240, 135, "coffered dome"),
         ("raw_0904", 970, 690, 200, 112, "stage door"),
         ("raw_0832", 650, 1180, 280, 157, "plaza floor")]


def sky(rgb, a):
    return np.clip(rgb + (1 - a)[..., None] * SKY, 0, 1)


def tenengrad(img):
    g = img.mean(2)
    gx = g[1:-1, 2:] - g[1:-1, :-2]
    gy = g[2:, 1:-1] - g[:-2, 1:-1]
    return float(np.sqrt(gx * gx + gy * gy).mean())


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--refined", required=True)
    ap.add_argument("--v08b", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--refined-solidity", required=True, help="solidity_diag output dir for the refined splat")
    ap.add_argument("--v08b-solidity", default=str(ROOT / "05_cleaned/analysis_v08b/solidity"))
    a = ap.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    py = sys.executable
    res = {}
    # 1. PSNR + solidity
    subprocess.run([py, str(ROOT / "scripts/gate_compare.py"), "--ref", a.v08b_solidity, "--test", a.refined_solidity,
                    "--masks-from", str(ROOT / "05_cleaned/analysis_v06/solidity"), "--out", str(out / "gate_B.json")],
                   check=True, capture_output=True)
    g = json.load(open(out / "gate_B.json"))
    pf = g["per_frame"]
    res["psnr_median_v08b"] = g["ref_psnr_median"]
    res["psnr_median_refined"] = g["test_psnr_median"]
    res["psnr_worst5_v08b"] = sorted(((n, v["ref"]) for n, v in pf.items()), key=lambda kv: kv[1])[:5]
    res["psnr_worst5_refined"] = sorted(((n, v["test"]) for n, v in pf.items()), key=lambda kv: kv[1])[:5]
    res["solidity_v08b"] = g["ref_solidity"]
    res["solidity_refined"] = g["test_solidity"]
    # splats
    v8 = rm.splats_from_raw(PlyData.read(a.v08b)["vertex"].data)
    rf = rm.splats_from_raw(PlyData.read(a.refined)["vertex"].data)
    res["splats_v08b"], res["splats_refined"] = len(v8["xyz"]), len(rf["xyz"])
    # 3. floaters outside the region
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    reg = json.load(open(ROOT / "05_cleaned/building_region_v08b.json"))
    boxes = {**reg["boxes_building_frame"], **reg.get("keep_boxes_building_frame", {})}
    surf = fm.load_surface(ROOT / "05_cleaned/region_v08b/ground_surface_v06.npz")
    for name, s in (("v08b", v8), ("refined", rf)):
        al = tf.to_aligned(s["xyz"])
        b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
        inside = rc.in_boxes(b, al, boxes, grow=0.05)
        S = fm.surface_at(surf, al)
        onground = ~np.isnan(S) & (np.abs(al[:, 2] - np.nan_to_num(S, nan=1e9)) <= 0.1)
        fl = ~inside & ~onground
        res["outside_region_%s" % name] = {"count": int(fl.sum()), "share_pct": 100 * float(fl.mean()),
                                           "opacity_weighted_pct": 100 * float(s["opacity"][fl].sum() / s["opacity"].sum())}
    # 2. evidence frames (1629 px)
    cams = rs.load_cameras(ROOT / "05_cleaned/render_cameras_txt")
    W = 520
    rows = []
    for n in ["raw_0448", "raw_0426", "raw_0520", "raw_0832", "raw_0616"]:
        ims = []
        for s in (v8, rf):
            rgb, al_ = rs.render(s, cams[n])
            ims.append(sky(rgb, al_))
        gt = np.asarray(Image.open(ROOT / "04_training/dataset/images" / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255
        H = int(W * gt.shape[0] / gt.shape[1])
        row = Image.new("RGB", (3 * W + 8, H + 16))
        for i, im in enumerate(ims + [gt]):
            row.paste(Image.fromarray(rs.to_u8(im)).resize((W, H), Image.LANCZOS), (i * (W + 4), 16))
        ImageDraw.Draw(row).text((4, 2), "%s   v08b | refined | real (sky background)" % n, fill=(255, 255, 255))
        rows.append(row)
    sheet = Image.new("RGB", (rows[0].width, sum(r.height for r in rows)))
    y = 0
    for r in rows:
        sheet.paste(r, (0, y)); y += r.height
    sheet.save(out / "evidence_v08b_vs_refined.jpg", quality=88)
    # 4. zoom crops at 2445 px
    c24 = rs.load_cameras(ROOT / "04_training/dataset_2400_undist/sparse_txt")
    zrows, zstats = [], []
    cache = {}
    for n, x0, y0, w, h, label in ZOOMS:
        gt = np.asarray(Image.open(ROOT / "04_training/dataset_2400_undist/images" / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32) / 255
        crops = []
        for tag, s in (("v08b", v8), ("refined", rf)):
            key = (tag, n)
            if key not in cache:
                rgb, al_ = rs.render(s, c24[n])
                cache[key] = sky(rgb, al_)
            crops.append(cache[key][y0:y0 + h, x0:x0 + w])
        gc = gt[y0:y0 + h, x0:x0 + w]
        st = {"crop": label, "frame": n, "tenengrad_real": tenengrad(gc),
              "tenengrad_v08b": tenengrad(crops[0]), "tenengrad_refined": tenengrad(crops[1]),
              "psnr_v08b": rs.psnr(crops[0], gc), "psnr_refined": rs.psnr(crops[1], gc)}
        zstats.append(st)
        row = Image.new("RGB", (3 * w * 4 + 8, h * 4 + 16))
        for i, c in enumerate(crops + [gc]):
            row.paste(Image.fromarray(rs.to_u8(c)).resize((w * 4, h * 4), Image.NEAREST), (i * (w * 4 + 4), 16))
        ImageDraw.Draw(row).text((4, 2), "%s (%s, 4x)   v08b | refined | real" % (label, n), fill=(255, 255, 255))
        zrows.append(row)
    Wz = max(r.width for r in zrows)
    zs = Image.new("RGB", (Wz, sum(r.height for r in zrows)))
    y = 0
    for r in zrows:
        zs.paste(r, (0, y)); y += r.height
    zs.save(out / "zoom_crops_4x.jpg", quality=90)
    res["zoom_crops"] = zstats
    res["zoom_sharper_count"] = int(sum(z["tenengrad_refined"] > z["tenengrad_v08b"] for z in zstats))
    (out / "b7_summary.json").write_text(json.dumps(res, indent=2))
    print(json.dumps(res, indent=1))


if __name__ == "__main__":
    main()
