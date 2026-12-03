#!/usr/bin/env python3
"""Novel-view turntable of an object splat (and optionally its mesh, as a z-buffered vertex-colour point render).
  python turntable.py --ply SPLAT.ply --sparse-txt TXT [--mesh MESH.ply] --out sheet.jpg [--views 6]
Up = mean camera up vector; orbit centre = median of solid splats; radius and height = median of the real cameras."""
import argparse, sys
import numpy as np
from PIL import Image, ImageDraw
from plyfile import PlyData
sys.path.insert(0, "/Users/sid/SplatData/temple/scripts")
import render_splat as rs

def look_at(eye, target, up):
    z = target - eye; z /= np.linalg.norm(z)
    x = np.cross(z, up); x /= np.linalg.norm(x)    # camera x right (y = z x x points down)
    y = np.cross(z, x)                               # camera y down
    R = np.stack([x, y, z]); return R, -R @ eye

def points_render(P, C, cam):
    pc = P @ cam["R"].T + cam["t"]; z = pc[:, 2]; ok = z > 0.05
    u = (cam["fx"] * pc[ok, 0] / z[ok] + cam["cx"]).astype(int); v = (cam["fy"] * pc[ok, 1] / z[ok] + cam["cy"]).astype(int)
    col, zz = C[ok], z[ok]; W, H = cam["W"], cam["H"]
    img = np.full((H, W, 3), 0.5); zb = np.full((H, W), np.inf)
    o = np.argsort(-zz)
    for du in (0, 1):
        for dv in (0, 1):
            uu, vv = u[o] + du, v[o] + dv; m = (uu >= 0) & (vv >= 0) & (uu < W) & (vv < H)
            img[vv[m], uu[m]] = col[o][m]  # far-to-near overwrite = z-buffer
    return img

ap = argparse.ArgumentParser(); ap.add_argument("--ply", required=True); ap.add_argument("--sparse-txt", required=True)
ap.add_argument("--mesh"); ap.add_argument("--out", required=True); ap.add_argument("--views", type=int, default=6)
a = ap.parse_args()
s = rs.load_splats(a.ply); cams = rs.load_cameras(a.sparse_txt)
C = np.array([-c["R"].T @ c["t"] for c in cams.values()]); ups = np.array([-c["R"][1] for c in cams.values()])
up = ups.mean(0); up /= np.linalg.norm(up)
ctr = np.median(s["xyz"][s["opacity"] > 0.5], 0)
d = C - ctr; h = d @ up; rad = np.median(np.linalg.norm(d - np.outer(h, up), axis=1)); hh = np.median(h)
e1 = np.cross(up, [1, 0, 0]); e1 /= np.linalg.norm(e1); e2 = np.cross(up, e1)
W, H = 640, 400; f = 0.9 * W
mesh = None
if a.mesh:
    mv = PlyData.read(a.mesh)["vertex"].data
    mesh = (np.stack([mv["x"], mv["y"], mv["z"]], 1).astype(float), np.stack([mv["red"], mv["green"], mv["blue"]], 1) / 255)
tiles = []
for k in range(a.views):
    ang = 2 * np.pi * k / a.views + 0.3
    eye = ctr + rad * (np.cos(ang) * e1 + np.sin(ang) * e2) + hh * up
    R, t = look_at(eye, ctr, up)
    cam = {"R": R, "t": t, "W": W, "H": H, "fx": f, "fy": f, "cx": W / 2, "cy": H / 2}
    rgb, al = rs.render(s, cam); row = [np.clip(rgb + (1 - al)[..., None] * 0.5, 0, 1)]
    if mesh is not None: row.append(points_render(mesh[0], mesh[1], cam))
    tiles.append(row)
cols = len(tiles[0]); sheet = Image.new("RGB", (cols * (W + 4), a.views * (H + 4)))
for i, row in enumerate(tiles):
    for j, im in enumerate(row): sheet.paste(Image.fromarray(rs.to_u8(im)), (j * (W + 4), i * (H + 4)))
ImageDraw.Draw(sheet).text((6, 6), "novel views: splat" + (" | mesh (vertex colours)" if mesh is not None else ""), fill=(255, 255, 0))
sheet.save(a.out, quality=88); print("->", a.out)
