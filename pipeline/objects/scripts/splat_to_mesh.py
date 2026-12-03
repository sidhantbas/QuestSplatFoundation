#!/usr/bin/env python3
"""Object pipeline step 4: object splat -> coloured triangle mesh (TSDF fusion of splat renders + marching cubes).

  python splat_to_mesh.py --ply OBJECT.ply --sparse-txt COLMAP_TXT_DIR --images DIR --out mesh.ply
      [--masks DIR] [--res 320] [--every 2] [--scale 0.5]

1. Renders the splat from every --every-th camera at --scale of the photo size: colour, alpha and expected depth
   (sum w*z / sum w, via a label pass whose colour is the camera depth).
2. Fuses a TSDF over the bounds of the solid splats (voxel = longest side / --res): where alpha >= 0.5 the signed
   distance d_render - d_voxel (truncated at 4 voxels) is averaged; where the subject mask (or alpha < 0.05) says
   background, voxels in front of the camera are carved (set empty).
3. Marching cubes at 0, keeps the largest connected component, colours vertices from the fused colour volume.
Writes a binary PLY mesh with vertex colours and an OBJ (vertex colours as v x y z r g b).
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from numba import njit, prange
from PIL import Image
from plyfile import PlyData, PlyElement
from scipy import ndimage
from skimage import measure

sys.path.insert(0, "/Users/sid/SplatData/temple/scripts")
import render_splat as rs  # noqa: E402


@njit(parallel=True, cache=True)
def integrate(tsdf, wsum, col, carve, origin, vox, R, t, fx, fy, cx, cy, W, H, depth, alpha, rgb, bg, trunc):
    nx, ny, nz = tsdf.shape
    for i in prange(nx):
        for j in range(ny):
            for k in range(nz):
                px = origin[0] + (i + 0.5) * vox
                py = origin[1] + (j + 0.5) * vox
                pz = origin[2] + (k + 0.5) * vox
                xc = R[0, 0] * px + R[0, 1] * py + R[0, 2] * pz + t[0]
                yc = R[1, 0] * px + R[1, 1] * py + R[1, 2] * pz + t[1]
                zc = R[2, 0] * px + R[2, 1] * py + R[2, 2] * pz + t[2]
                if zc <= 0.01:
                    continue
                u = int(fx * xc / zc + cx)
                v = int(fy * yc / zc + cy)
                if u < 0 or v < 0 or u >= W or v >= H:
                    continue
                if bg[v, u]:
                    carve[i, j, k] += 1.0
                    continue
                if alpha[v, u] < 0.5:
                    continue
                sdf = depth[v, u] - zc
                if sdf < -trunc:
                    continue
                s = min(1.0, sdf / trunc)
                w = 1.0
                tsdf[i, j, k] = (tsdf[i, j, k] * wsum[i, j, k] + s * w) / (wsum[i, j, k] + w)
                if abs(sdf) < trunc:
                    for c in range(3):
                        col[i, j, k, c] = (col[i, j, k, c] * wsum[i, j, k] + rgb[v, u, c] * w) / (wsum[i, j, k] + w)
                wsum[i, j, k] += w


def load_cams(txt, img_size, scale):
    cams = rs.load_cameras(txt)
    out = {}
    for n, c in cams.items():
        W0, H0 = img_size
        sx, sy = W0 / c["W"] * scale, H0 / c["H"] * scale
        c = dict(c)
        c.update(W=int(round(W0 * scale)), H=int(round(H0 * scale)), fx=c["fx"] * sx, fy=c["fy"] * sy,
                 cx=c["cx"] * sx, cy=c["cy"] * sy)
        out[n] = c
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--sparse-txt", required=True)
    ap.add_argument("--images", required=True)
    ap.add_argument("--masks")
    ap.add_argument("--out", required=True)
    ap.add_argument("--res", type=int, default=320)
    ap.add_argument("--every", type=int, default=2)
    ap.add_argument("--scale", type=float, default=0.5)
    a = ap.parse_args()
    s = rs.load_splats(a.ply)
    first = sorted(Path(a.images).iterdir())[0]
    cams = load_cams(a.sparse_txt, Image.open(first).size, a.scale)
    solid = s["opacity"] > 0.5
    lo = np.percentile(s["xyz"][solid], 0.5, axis=0)
    hi = np.percentile(s["xyz"][solid], 99.5, axis=0)
    pad = 0.05 * (hi - lo).max()
    lo, hi = lo - pad, hi + pad
    vox = (hi - lo).max() / a.res
    dims = np.ceil((hi - lo) / vox).astype(int)
    print("volume %s voxels, voxel %.4f" % (dims.tolist(), vox))
    tsdf = np.ones(dims, np.float32)
    wsum = np.zeros(dims, np.float32)
    col = np.zeros(tuple(dims) + (3,), np.float32)
    carve = np.zeros(dims, np.float32)
    names = sorted(cams)[:: a.every]
    for n in names:
        c = cams[n]
        rgb, alpha = rs.render(s, c)
        pc = s["xyz"] @ c["R"].T + c["t"]
        lab = dict(s)
        sh = np.zeros((len(pc), 1, 3))
        zmax = float(np.percentile(pc[:, 2], 99.9)) * 1.5
        sh[:, 0, :] = ((np.clip(pc[:, 2], 0, zmax) / zmax - 0.5) / rs.SH_C0)[:, None]
        lab["sh"] = sh
        dl, _ = rs.render(lab, c)
        depth = dl[..., 0] / np.maximum(alpha, 1e-6) * zmax
        if a.masks:
            m = np.asarray(Image.open(Path(a.masks) / (n + ".png")).convert("L").resize((c["W"], c["H"])), np.float32) / 255
            bg = m < 0.1
        else:
            bg = alpha < 0.05
        integrate(tsdf, wsum, col, carve, lo.astype(np.float64), vox, c["R"], c["t"], c["fx"], c["fy"], c["cx"], c["cy"],
                  c["W"], c["H"], depth.astype(np.float32), alpha.astype(np.float32), rgb.astype(np.float32),
                  bg, 4 * vox)
    # carved voxels (seen as background from enough views, never observed on a surface) are empty
    tsdf[(carve >= 2) & (wsum < 1)] = 1.0
    tsdf[wsum == 0] = 1.0
    verts, faces, _, _ = measure.marching_cubes(tsdf, level=0.0, spacing=(vox, vox, vox))
    # largest connected component
    lab_ = np.arange(len(verts))
    parent = np.arange(len(verts))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x
    for f in faces:
        ra, rb, rc = find(f[0]), find(f[1]), find(f[2])
        parent[rb] = ra
        parent[find(rc)] = ra
    roots = np.array([find(v) for v in lab_])
    main_root = np.bincount(roots).argmax()
    keepv = roots == main_root
    remap = -np.ones(len(verts), int)
    remap[keepv] = np.arange(keepv.sum())
    faces = faces[keepv[faces].all(1)]
    faces = remap[faces]
    verts = verts[keepv]
    # vertex colours from the colour volume (nearest voxel)
    idx = np.clip((verts / vox).astype(int), 0, np.array(dims) - 1)
    vc = col[idx[:, 0], idx[:, 1], idx[:, 2]]
    vc = np.clip(vc * 255 + 0.5, 0, 255).astype(np.uint8)
    verts_w = verts + lo
    v = np.zeros(len(verts_w), dtype=[("x", "f4"), ("y", "f4"), ("z", "f4"), ("red", "u1"), ("green", "u1"), ("blue", "u1")])
    v["x"], v["y"], v["z"] = verts_w.T
    v["red"], v["green"], v["blue"] = vc.T
    fa = np.zeros(len(faces), dtype=[("vertex_indices", "i4", (3,))])
    fa["vertex_indices"] = faces[:, ::-1]  # outward normals for the TSDF sign convention
    PlyData([PlyElement.describe(v, "vertex"), PlyElement.describe(fa, "face")], text=False).write(a.out)
    with open(Path(a.out).with_suffix(".obj"), "w") as fh:
        for p, c3 in zip(verts_w, vc):
            fh.write("v %.5f %.5f %.5f %.4f %.4f %.4f\n" % (p[0], p[1], p[2], c3[0] / 255, c3[1] / 255, c3[2] / 255))
        for f in faces[:, ::-1] + 1:
            fh.write("f %d %d %d\n" % tuple(f))
    print("mesh: %d vertices, %d faces (largest component) -> %s (+ .obj)" % (len(verts_w), len(faces), a.out))


if __name__ == "__main__":
    main()
