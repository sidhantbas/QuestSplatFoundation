#!/usr/bin/env python3
"""Top-down site map of the temple in Unity metres (for the playground planner).

  python site_map.py --ply HANDOFF.ply --transform temple_transform.json --out site_map.png [--half-m 45] [--px 2048]

Renders the splat from far above (camera 1000 units up, long lens: effectively orthographic) looking straight down
the level frame's up axis. Image right = Unity +X, image up = Unity +Z (the arch opening faces up the image).
Writes site_map.png (sky background transparent) and site_map.json with the pixel <-> Unity metres mapping:
  X_m = (px - cx) * m_per_px,  Z_m = (cy - py) * m_per_px   (px, py = pixel column, row from the top-left)
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("--ply", required=True)
ap.add_argument("--transform", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--half-m", type=float, default=45.0)
ap.add_argument("--px", type=int, default=2048)
ap.add_argument("--max-height-m", type=float, default=None, help="plan view: only splats up to this height above y = 0")
ap.add_argument("--region", default=None, help="building_region json: footprint boxes written to the map json (Unity metres)")
a = ap.parse_args()
T = json.load(open(a.transform))
k = T["metres_per_unit"]
c = np.array(T["level_frame"]["centre_colmap"])
A = np.array(T["level_frame"]["axes_rows_axis1_axis2_up"])
bf = T["building_frame"]
o = np.array(bf["origin_level"]); u = np.array(bf["u_level"]); f = np.array(bf["f_level"])
up = np.array([0.0, 0.0, 1.0])
H = 1000.0
centre_al = o + H * up
C = A.T @ centre_al + c
R = np.stack([A.T @ u, A.T @ (-f), A.T @ (-up)])   # camera x = +X (u), camera y (down the image) = -Z (-f), looking down
t = -R @ C
half_units = a.half_m / k
fpx = (a.px / 2) * H / half_units
cam = {"R": R, "t": t, "W": a.px, "H": a.px, "fx": fpx, "fy": fpx, "cx": a.px / 2, "cy": a.px / 2}
s = rs.load_splats(a.ply)
al_ = (s["xyz"] - c) @ A.T
if a.max_height_m is not None:
    y0 = T["y0_plaza_level_aligned"]
    keep = (al_[:, 2] - y0) * k <= a.max_height_m
    s = {kk: v[keep] for kk, v in s.items()}
rgb, al = rs.render(s, cam)
img = np.dstack([rs.to_u8(rgb / np.maximum(al, 1e-3)[..., None] * (al > 0.02)[..., None]), rs.to_u8(np.clip(al * 1.2, 0, 1))])
Image.fromarray(img, "RGBA").save(a.out)
mpp = a.half_m / (a.px / 2)
meta = {"image": Path(a.out).name, "width_px": a.px, "height_px": a.px, "m_per_px": mpp, "cx": a.px / 2, "cy": a.px / 2,
        "mapping": "X_m = (px - cx) * m_per_px ; Z_m = (cy - py) * m_per_px ; Unity Y up, arch opening faces +Z (image up)",
        "extent_m": [-a.half_m, a.half_m], "xr_origin_unity": T["xr_origin_unity"], "metres_per_unit": k}
if a.region:
    reg = json.load(open(a.region))
    boxes = {**reg["boxes_building_frame"], **reg.get("keep_boxes_building_frame", {})}
    meta["footprints_m"] = {n: {"x": [b["u"][0] * k, b["u"][1] * k], "z": [b["f"][0] * k, b["f"][1] * k],
                                "kind": "building" if n in reg["boxes_building_frame"] else n.split("_")[0]}
                            for n, b in boxes.items()}
Path(a.out).with_suffix(".json").write_text(json.dumps(meta, indent=2))
# preview with a 10 m grid over grey
prev = Image.new("RGBA", (a.px, a.px), (60, 64, 70, 255))
prev.alpha_composite(Image.open(a.out))
d = ImageDraw.Draw(prev)
for m in range(-int(a.half_m) // 10 * 10, int(a.half_m) + 1, 10):
    p = a.px / 2 + m / mpp
    d.line([(p, 0), (p, a.px)], fill=(255, 255, 255, 60)); d.line([(0, p), (a.px, p)], fill=(255, 255, 255, 60))
xr = T["xr_origin_unity"]
xp, yp = a.px / 2 + xr[0] / mpp, a.px / 2 - xr[2] / mpp
d.ellipse([xp - 10, yp - 10, xp + 10, yp + 10], outline=(0, 255, 120, 255), width=3)
prev.convert("RGB").save(Path(a.out).with_name(Path(a.out).stem + "_preview.jpg"), quality=88)
print(json.dumps(meta, indent=1))
