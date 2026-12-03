#!/usr/bin/env python3
"""Before/after sheet for deblob.py: real photo | render of each .ply, composited over the Unity blue sky.

  python deblob_sheet.py --ply BEFORE.ply --ply AFTER.ply --views raw_0186,raw_0808 --out sheet.jpg
        [--crop top] [--high] [--width 760]

The sky behind the splat is the Unity skybox gradient (horizon (214,229,244) -> zenith (142,184,230), by the
elevation of each pixel's view ray), so haze shows the way the user sees it in the headset.
--crop top: crop every image to the box around the arch block's attic top (projected), padded.
--high: add synthetic high viewpoints (drone-like, 30-45 deg down onto the attic) that no photo covers.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
HORIZON = np.array([214, 229, 244]) / 255.0
ZENITH = np.array([142, 184, 230]) / 255.0
TRANSFORM = Path("/Users/sid/UnityProjects/QuestSplatFoundation/Assets/Splats/Temple/temple_transform.json")


def unity_matrix():
    T = json.load(open(TRANSFORM))
    M = np.array(T["matrix_colmap_to_unity"])
    return M[:, :3], M[:, 3]


def sky_image(cam):
    L, _ = unity_matrix()
    up = L[1] / np.linalg.norm(L[1])            # COLMAP direction of Unity up
    H, W = cam["H"], cam["W"]
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.stack([(xx + 0.5 - cam["cx"]) / cam["fx"], (yy + 0.5 - cam["cy"]) / cam["fy"], np.ones((H, W))], -1)
    dw = d @ cam["R"]                             # camera -> world (R^T applied to row vectors)
    dw /= np.linalg.norm(dw, axis=-1, keepdims=True)
    e = np.clip(dw @ up, 0, 1) ** 0.6
    return HORIZON[None, None] + (ZENITH - HORIZON)[None, None] * e[..., None]


def look_at_unity(eye_u, target_u, W=1629, H=909, fx=971.06, fy=974.59):
    """COLMAP camera dict for a camera at Unity position eye_u looking at target_u."""
    L, t = unity_matrix()
    Li = np.linalg.inv(L)
    C = Li @ (np.asarray(eye_u, float) - t)
    Tc = Li @ (np.asarray(target_u, float) - t)
    z = Tc - C
    z /= np.linalg.norm(z)
    up = L[1] / np.linalg.norm(L[1])
    y = -up - (-up @ z) * z
    y /= np.linalg.norm(y)
    x = np.cross(y, z)
    R = np.stack([x, y, z])
    return {"R": R, "t": -R @ C, "W": W, "H": H, "fx": fx, "fy": fy, "cx": W / 2, "cy": H / 2}


HIGH_VIEWS = {  # Unity metres: attic top is ~ (0, 22, 0); arch opening faces +Z
    "high_front_left": ([-28.0, 38.0, 40.0], [0.0, 20.0, 0.0]),
    "high_back_right": ([30.0, 36.0, -38.0], [0.0, 20.0, 0.0]),
    "high_side_close": ([-22.0, 30.0, 6.0], [0.0, 21.0, 0.0]),
    "terrace_left_eye": ([-14.0, 1.8, 34.0], [0.0, 15.0, 0.0]),
}


def attic_crop(cam, pad=0.35):
    """Pixel box around the projected attic block (top part of the arch block), padded by pad x size."""
    c, A, _ = tf.level_frame()
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    o, u, f = bf["origin"], bf["u"], bf["f"]
    pts = []
    for uu in (-1.62, 1.50):
        for ff in (-1.0, 1.02):
            for hh in (1.25, 2.05):
                al = np.array([o[0] + uu * u[0] + ff * f[0], o[1] + uu * u[1] + ff * f[1], hh])
                pts.append(A.T @ al + c)
    P = np.array(pts) @ cam["R"].T + cam["t"]
    if (P[:, 2] <= 0.05).any():
        return None
    uv = np.c_[cam["fx"] * P[:, 0] / P[:, 2] + cam["cx"], cam["fy"] * P[:, 1] / P[:, 2] + cam["cy"]]
    x0, y0 = uv.min(0)
    x1, y1 = uv.max(0)
    w, h = x1 - x0, y1 - y0
    box = [x0 - pad * w, y0 - pad * h, x1 + pad * w, y1 + pad * h]
    box = [max(0, box[0]), max(0, box[1]), min(cam["W"], box[2]), min(cam["H"], box[3])]
    if box[2] - box[0] < 40 or box[3] - box[1] < 40:
        return None
    # keep the sheet aspect: expand to 16:9
    bw, bh = box[2] - box[0], box[3] - box[1]
    if bw / bh < 16 / 9:
        cx = 0.5 * (box[0] + box[2]); bw = bh * 16 / 9
        box[0], box[2] = cx - bw / 2, cx + bw / 2
    else:
        cy = 0.5 * (box[1] + box[3]); bh = bw * 9 / 16
        box[1], box[3] = cy - bh / 2, cy + bh / 2
    # keep the box inside the image (shift, then shrink keeping 16:9)
    bw, bh = box[2] - box[0], box[3] - box[1]
    if bw > cam["W"] or bh > cam["H"]:
        sc_ = min(cam["W"] / bw, cam["H"] / bh)
        cx, cy = 0.5 * (box[0] + box[2]), 0.5 * (box[1] + box[3])
        bw, bh = bw * sc_, bh * sc_
        box = [cx - bw / 2, cy - bh / 2, cx + bw / 2, cy + bh / 2]
    dx = max(0, -box[0]) - max(0, box[2] - cam["W"])
    dy = max(0, -box[1]) - max(0, box[3] - cam["H"])
    box = [box[0] + dx, box[1] + dy, box[2] + dx, box[3] + dy]
    return [int(round(v)) for v in box]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", action="append", required=True)
    ap.add_argument("--label", action="append", default=None)
    ap.add_argument("--views", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--crop", default=None, choices=[None, "top"])
    ap.add_argument("--high", action="store_true")
    ap.add_argument("--width", type=int, default=760)
    a = ap.parse_args()
    cams = rs.load_cameras(ROOT / "05_cleaned/render_cameras_txt")
    views = [(n, cams[n], True) for n in a.views.split(",") if n]
    if a.high:
        views += [(k, look_at_unity(*v), False) for k, v in HIGH_VIEWS.items()]
    labels = a.label or [Path(p).stem for p in a.ply]
    splats = [rs.load_splats(p) for p in a.ply]
    W = a.width
    H = int(W * 9 / 16)
    ncol = 1 + len(splats)
    sheet = Image.new("RGB", (ncol * (W + 4), len(views) * (H + 4) + 26), "white")
    d = ImageDraw.Draw(sheet)
    for j, lab in enumerate(["photo"] + labels):
        d.text((j * (W + 4) + 6, 6), lab, fill="black")
    for i, (n, cam, has_photo) in enumerate(views):
        sky = sky_image(cam)
        box = attic_crop(cam) if a.crop == "top" else None
        tiles = []
        if has_photo:
            tiles.append(Image.open(ROOT / "04_training/dataset/images" / ("%s.jpg" % n)).convert("RGB"))
        else:
            tiles.append(Image.new("RGB", (cam["W"], cam["H"]), (90, 90, 90)))
        for s in splats:
            rgb, al = rs.render(s, cam)
            tiles.append(Image.fromarray(rs.to_u8(rgb + (1 - al)[..., None] * sky)))
        for j, t in enumerate(tiles):
            if box:
                t = t.crop(box)
            t = t.resize((W, H), Image.LANCZOS) if t.width / t.height > 1.7 else t.resize((W, int(W * t.height / t.width)), Image.LANCZOS).crop((0, 0, W, H))
            sheet.paste(t, (j * (W + 4), 26 + i * (H + 4)))
        d.text((6, 28 + i * (H + 4)), n + ("" if has_photo else " (synthetic, no photo)"), fill=(255, 255, 0))
        print("sheet row", n, flush=True)
    Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    sheet.save(a.out, quality=90)


if __name__ == "__main__":
    main()
