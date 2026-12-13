#!/usr/bin/env python3
"""Shadow-casting stand-in for the temple splat (meshes as helpers: never seen, only casts shadows).

  python -I temple_shadow_proxy.py --ply Assets/Splats/Temple/temple_core_deblob_top4_backstage.ply \
      --transform Assets/Splats/Temple/temple_transform.json --out Assets/Landscape/Lighting/temple_shadow_proxy.bytes

A splat has no surface, so it casts no shadow on the terrace or on people walking past. This voxelises the splat in
Unity metres (matrix_colmap_to_unity, the same matrix as the Temple GameObject) and writes a blocky mesh:
- only solid splats count: opacity > 0.5, largest axis < 0.6 m (no haze, no big soft blobs)
- a voxel is solid with >= MIN_HITS splats; a 1-voxel closing fills pin holes (column gaps of ~2 m stay open)
- ground level is dropped (Y < 0.3 m: the terrace paving is a real mesh and must not be shadowed by itself)
- connected pieces under MIN_PIECE voxels are dropped (floaters)
- faces between solid voxels are not emitted; coplanar faces are merged into rectangles (greedy meshing)
Output: little-endian int32 vertexCount, int32 indexCount, float32 xyz * vertexCount, int32 indices (Unity space).
"""
import argparse
import json
import struct
import sys
from pathlib import Path

import numpy as np
from plyfile import PlyData
from scipy import ndimage

VOX = 0.4
MIN_HITS = 3
MIN_PIECE = 40
BOUNDS = ((-42.0, 42.0), (0.3, 26.0), (-18.0, 30.0))   # X, Y, Z in Unity metres


def load(ply, transform):
    v = PlyData.read(str(ply))["vertex"].data
    xyz = np.stack([v["x"], v["y"], v["z"]], 1).astype(np.float64)
    op = 1.0 / (1.0 + np.exp(-v["opacity"].astype(np.float64)))
    sc = np.exp(np.stack([v["scale_%d" % i] for i in range(3)], 1).astype(np.float64)).max(1)
    M = np.array(json.load(open(transform))["matrix_colmap_to_unity"])
    k = float(np.linalg.norm(M[1, :3]))
    return xyz @ M[:, :3].T + M[:, 3], op, sc * k


def greedy_quads(mask):
    """Rectangles covering a 2D bool mask: list of (i0, j0, i1, j1) half-open."""
    m = mask.copy(); out = []
    ni, nj = m.shape
    for i in range(ni):
        j = 0
        row = m[i]
        while j < nj:
            if not row[j]:
                nz = np.flatnonzero(row[j:])
                if len(nz) == 0: break
                j += nz[0]
            j1 = j
            while j1 < nj and row[j1]: j1 += 1
            i1 = i + 1
            while i1 < ni and m[i1, j:j1].all(): i1 += 1
            m[i:i1, j:j1] = False
            out.append((i, j, i1, j1))
            j = j1
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True); ap.add_argument("--transform", required=True); ap.add_argument("--out", required=True)
    a = ap.parse_args()
    U, op, sc = load(a.ply, a.transform)
    lo = np.array([b[0] for b in BOUNDS]); hi = np.array([b[1] for b in BOUNDS])
    keep = (op > 0.5) & (sc < 0.6) & np.all(U >= lo, 1) & np.all(U < hi, 1)
    shape = np.ceil((hi - lo) / VOX).astype(int)
    idx = np.floor((U[keep] - lo) / VOX).astype(int)
    hits = np.zeros(shape, np.int32)
    np.add.at(hits, (idx[:, 0], idx[:, 1], idx[:, 2]), 1)
    solid = hits >= MIN_HITS
    solid = ndimage.binary_closing(solid, structure=np.ones((3, 3, 3)), iterations=1, border_value=0) | solid
    lab, n = ndimage.label(solid, structure=np.ones((3, 3, 3)))
    sizes = ndimage.sum(solid, lab, range(1, n + 1))
    solid = np.isin(lab, 1 + np.flatnonzero(sizes >= MIN_PIECE))
    print(f"splats used {keep.sum()} of {len(U)}; voxels {solid.sum()} ({n} pieces, kept {(sizes >= MIN_PIECE).sum()})")

    verts, tris = [], []
    pad = np.pad(solid, 1)
    for ax in range(3):
        for sgn in (1, -1):
            nb = np.roll(pad, -sgn, axis=ax)[1:-1, 1:-1, 1:-1]
            face = solid & ~nb                       # exposed faces on this side
            o = [a_ for a_ in range(3) if a_ != ax]   # the two in-plane axes
            for s in range(shape[ax]):
                sl = np.take(face, s, axis=ax)
                if not sl.any(): continue
                plane = s + (1 if sgn > 0 else 0)
                for (i0, j0, i1, j1) in greedy_quads(sl):
                    corners = []
                    for (ci, cj) in ((i0, j0), (i1, j0), (i1, j1), (i0, j1)):
                        p = [0, 0, 0]; p[ax] = plane; p[o[0]] = ci; p[o[1]] = cj
                        corners.append(lo + np.array(p) * VOX)
                    b = len(verts); verts.extend(corners)
                    # outward winding for Unity (left-handed, clockwise front faces)
                    flip = (sgn > 0) ^ (ax == 1)
                    tris.extend([b, b + 2, b + 1, b, b + 3, b + 2] if flip else [b, b + 1, b + 2, b, b + 2, b + 3])
    V = np.array(verts, np.float32); I = np.array(tris, np.int32)
    out = Path(a.out); out.parent.mkdir(parents=True, exist_ok=True)
    with open(out, "wb") as f:
        f.write(struct.pack("<ii", len(V), len(I))); f.write(V.tobytes()); f.write(I.tobytes())
    ys = np.nonzero(solid.any((0, 2)))[0]
    print(f"mesh: {len(V)} verts, {len(I) // 3} tris; height {lo[1] + ys.min() * VOX:.1f}..{lo[1] + (ys.max() + 1) * VOX:.1f} m -> {out}")


if __name__ == "__main__":
    sys.exit(main())
