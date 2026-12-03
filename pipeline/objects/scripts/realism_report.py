#!/usr/bin/env python3
"""Realism score: how close each splat comes to the real photos it never trained on.

  python realism_report.py --dataset DATASET_RGBA --sparse-txt TXT --splat full.ply --splat quest.ply --out report.json

Held-out frames = Brush's split (sorted image names, index % 8 == 0). Each splat is rendered at the photo resolution
and composited over mid-grey, like the photo (photo RGB x mask + grey x (1 - mask)). Scores per frame:
  PSNR and SSIM on the object (pixels where the photo mask or the render alpha > 0.1, bounding box),
  silhouette IoU (render alpha > 0.5 vs photo mask > 0.5).
Writes medians and per-frame values, plus a sheet of the 6 worst frames (photo | each splat).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from skimage.metrics import structural_similarity

sys.path.insert(0, "/Users/sid/SplatData/temple/scripts")
import render_splat as rs  # noqa: E402

GREY = 0.5


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dataset", required=True)
    ap.add_argument("--sparse-txt", required=True)
    ap.add_argument("--splat", action="append", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--max-frames", type=int, default=40)
    a = ap.parse_args()
    imgs = sorted(Path(a.dataset, "images").glob("*.png"))
    held = imgs[::8][: a.max_frames]
    cams0 = rs.load_cameras(a.sparse_txt)
    W0, H0 = Image.open(held[0]).size
    splats = {Path(p).stem: rs.load_splats(p) for p in a.splat}
    res = {k: {"splats": int(len(v["xyz"])), "frames": {}} for k, v in splats.items()}
    sheet_rows = []
    for f in held:
        n = f.stem
        c = dict(cams0[n])
        sx, sy = W0 / c["W"], H0 / c["H"]
        c.update(W=W0, H=H0, fx=c["fx"] * sx, fy=c["fy"] * sy, cx=c["cx"] * sx, cy=c["cy"] * sy)
        ph = np.asarray(Image.open(f).convert("RGBA"), np.float32) / 255
        m = ph[..., 3]
        gt = ph[..., :3] * m[..., None] + GREY * (1 - m[..., None])
        row = [gt]
        for k, s in splats.items():
            rgb, al = rs.render(s, c)
            im = np.clip(rgb + (1 - al)[..., None] * GREY, 0, 1)
            obj = (m > 0.1) | (al > 0.1)
            ys, xs = np.nonzero(obj)
            y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
            ps = rs.psnr(im, gt, obj)
            ss = structural_similarity(im[y0:y1, x0:x1], gt[y0:y1, x0:x1], channel_axis=2, data_range=1.0)
            iou = float(((al > 0.5) & (m > 0.5)).sum() / max(1, ((al > 0.5) | (m > 0.5)).sum()))
            res[k]["frames"][n] = {"psnr": ps, "ssim": float(ss), "iou": iou}
            row.append(im)
        sheet_rows.append((n, row))
    for k in res:
        fr = res[k]["frames"].values()
        res[k]["median"] = {m_: float(np.median([x[m_] for x in fr])) for m_ in ("psnr", "ssim", "iou")}
    first = list(res)[0]
    worst = sorted(sheet_rows, key=lambda r: res[first]["frames"][r[0]]["psnr"])[:6]
    W = 400
    H = int(W * H0 / W0)
    sheet = Image.new("RGB", ((W + 4) * (1 + len(splats)), (H + 16) * len(worst)))
    for i, (n, row) in enumerate(worst):
        for j, im in enumerate(row):
            sheet.paste(Image.fromarray(rs.to_u8(im)).resize((W, H)), (j * (W + 4), i * (H + 16) + 16))
        ImageDraw.Draw(sheet).text((4, i * (H + 16) + 2), "%s   photo | %s" % (n, " | ".join(splats)), fill=(255, 255, 255))
    sheet.save(Path(a.out).with_suffix(".jpg"), quality=88)
    Path(a.out).write_text(json.dumps(res, indent=2))
    print(json.dumps({k: {"splats": v["splats"], **v["median"]} for k, v in res.items()}, indent=1))


if __name__ == "__main__":
    main()
