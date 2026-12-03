#!/usr/bin/env python3
"""Invisible collision geometry for walking in the temple, derived from the splat (Unity metres, Unity frame).

  python walkable_geometry.py --ply 04_training/temple_core.ply \
      --transform <Unity>/Assets/Splats/Temple/temple_transform.json \
      --out <Unity>/Assets/Walkable/walkable_geometry.json --work 05_cleaned/walkable

Everything is in Unity coordinates (X right, Y up, Z towards the plaza; y = 0 = the upper plaza terrace), via the
Temple GameObject's COLMAP -> Unity matrix. Steps:

 1 floor height field, 0.1 m cells: per cell an opacity-weighted height histogram of the splats (flat splats weigh
   more, vertical ones ~0), smoothed; the floor is the strongest histogram peak (a lower peak only if it is >= 80% as
   strong): walls and haze spread over many heights and never form a strong peak, sub-floor junk forms weak ones.
   Cells without enough splats take the same estimate at 0.3 m and 0.6 m smoothing. Small patches that deviate
   > 0.25 m from the 1.1 m median of their neighbourhood (pits, bumps < 2 m2) are replaced by that median.
 2 walkable region (ROI): the colonnade wings box and the front of the arch block (stage, side stairs, stage-front
   wall) from building_region_v08b.json, grown; floors above 2.3 m (inside the closed stage house) are dropped.
   The terrace and plaza outside stay on the Playground's "Ground (clean paving)" collider.
 3 stairs: a uniform staircase model (top edge, tread, rise, number of steps, roll slope across the stair) is
   fitted to the flat-splat density inside each stair box by grid search, then written into the height field, so
   every riser is a vertical face of one real step height (a 0.1 m height field alone blurs pairs of steps into
   0.3+ m jumps that a CharacterController cannot climb).
 4 blockers: columns = density peaks of opaque splats at shaft height in the colonnade (capsules, radius from the
   splats); walls = cells with opaque splats over >= 55% of the 0.1 m height bins from floor+0.4 to floor+2.4 m
   (vertically continuous = solid; haze is patchy), cleaned, minus the column discs, merged into boxes.
 5 floor mesh: one quad per cell; corner heights shared between neighbours that differ by < 6 cm (smooth floor),
   split where they differ more (vertical riser faces); outer edges get a <= 30 deg ramp down to the Playground ground mesh.
Outputs: JSON for Assets/Editor/Walkable/WalkableBuilder.cs (flat arrays, Unity metres), an OBJ of the floor mesh
(Unity coordinates, for inspection), check points (confident splat floor heights for the Editor raycast test) and
figures in --work.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import render_splat as rs  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
CELL = 0.1
BOUNDS = (-36.0, 36.0, -12.0, 24.0)       # X0, X1, Z0, Z1 (Unity metres)
YB = (-1.8, 2.6, 0.02)                    # histogram height range and bin


def load_unity(ply, transform):
    T = json.load(open(transform))
    M = np.array(T["matrix_colmap_to_unity"])
    L, t = M[:, :3], M[:, 3]
    s = rs.load_splats(ply)
    U = s["xyz"] @ L.T + t
    k = float(np.linalg.norm(L[1]))
    vs = fm.vertical_sigma(s, L[1] / k) * k
    return T, U, vs, s["scale"].max(1) * k, s["opacity"]


def grid_shape():
    x0, x1, z0, z1 = BOUNDS
    return int(round((x1 - x0) / CELL)), int(round((z1 - z0) / CELL))


def cell_centres():
    x0, x1, z0, z1 = BOUNDS
    nx, nz = grid_shape()
    return x0 + (np.arange(nx) + 0.5) * CELL, z0 + (np.arange(nz) + 0.5) * CELL


def floor_field(U, vs, mx, op):
    x0, x1, z0, z1 = BOUNDS
    nx, nz = grid_shape()
    yb0, yb1, yd = YB
    ny = int(round((yb1 - yb0) / yd))
    ix = np.floor((U[:, 0] - x0) / CELL).astype(int)
    iz = np.floor((U[:, 2] - z0) / CELL).astype(int)
    iy = np.floor((U[:, 1] - yb0) / yd).astype(int)
    ok = (op > 0.02) & (mx < 1.5) & (ix >= 0) & (ix < nx) & (iz >= 0) & (iz < nz) & (iy >= 0) & (iy < ny)
    w = (op * np.clip(1 - vs / 0.15, 0.02, 1) * np.clip(mx / 0.1, 0.3, 3))[ok]
    Hh = np.zeros((nz, nx, ny), np.float32)
    np.add.at(Hh, (iz[ok], ix[ok], iy[ok]), w)

    def at(sig, thr_abs):
        Hs = ndimage.gaussian_filter(Hh, (sig, sig, 1.5))
        mxv = Hs.max(2)
        pk = (Hs >= np.roll(Hs, 1, 2)) & (Hs >= np.roll(Hs, -1, 2))
        cand = pk & (Hs >= 0.3 * mxv[..., None])
        has = cand.any(2) & (mxv > thr_abs)
        i_low = np.argmax(cand, axis=2)
        i_mode = np.argmax(Hs, axis=2)
        # the strongest layer is the floor; a lower layer wins only when it is nearly as strong (>= 80%): sub-floor
        # junk (dark smears under the colonnade floor) forms weaker low peaks that must not pull the floor down
        zi_, xi_ = np.arange(nz)[:, None], np.arange(nx)[None, :]
        i = np.where(Hs[zi_, xi_, i_low] >= 0.8 * mxv, i_low, i_mode)
        zi, xi = np.arange(nz)[:, None], np.arange(nx)[None, :]
        a, b, c = Hs[zi, xi, np.clip(i - 1, 0, ny - 1)], Hs[zi, xi, i], Hs[zi, xi, np.clip(i + 1, 0, ny - 1)]
        den = a - 2 * b + c
        off = np.clip(np.divide(0.5 * (a - c), den, out=np.zeros_like(den), where=np.abs(den) > 1e-9), -0.5, 0.5)
        F = np.full((nz, nx), np.nan, np.float32)
        F[has] = (yb0 + (i + 0.5 + off) * yd)[has]
        return F, mxv

    F, mass = at(1.5, 0.02)
    conf, _ = at(0.8, 0.05)                     # sharp, confident estimate (for the check points)
    src = np.where(np.isfinite(F), 1, 0)
    for k, (sig, thr) in enumerate([(3.0, 0.004), (6.0, 0.001)]):
        Fk, _ = at(sig, thr)
        fill = ~np.isfinite(F) & np.isfinite(Fk)
        F[fill] = Fk[fill]
        src[fill] = k + 2
    return F, conf, mass, src


def unity_boxes(T):
    k = T["metres_per_unit"]
    reg = json.load(open(ROOT / "05_cleaned/building_region_v08b.json"))["boxes_building_frame"]
    return {n: {"x": [b["u"][0] * k, b["u"][1] * k], "z": [b["f"][0] * k, b["f"][1] * k]} for n, b in reg.items()}


def roi_mask(T, F):
    """Walkable cells: every cell with a splat floor that is connected to the building (colonnades, stage, stairs,
    stage-front, the terrace inside the curved kerb and the paving strips around the building that the capture
    holds); detached islands (planters, hedges, bins) are obstacles, not floor."""
    xs, zs = cell_centres()
    X, Z = np.meshgrid(xs, zs)
    bx = unity_boxes(T)
    w, a = bx["wings"], bx["arch"]
    core = ((X >= w["x"][0]) & (X <= w["x"][1]) & (Z >= w["z"][0]) & (Z <= w["z"][1])) | \
           ((X >= a["x"][0]) & (X <= a["x"][1]) & (Z >= 0) & (Z <= a["z"][1]))
    zone = ((X >= w["x"][0] - 4.0) & (X <= w["x"][1] + 4.0) & (Z >= w["z"][0] - 3.0) & (Z <= w["z"][1] + 4.5)) | \
           ((np.abs(X) <= 12.0) & (Z >= -3.0) & (Z <= 22.5))
    ok = zone & np.isfinite(F) & (F < 2.3) & (F > -1.6)
    lab, n = ndimage.label(ok)
    keep = np.unique(lab[core & ok])
    return np.isin(lab, keep[keep > 0])


def playground_ground():
    """Bilinear sampler of the Playground's ground mesh heights (Assets/Playground/ground_height.json)."""
    g = json.load(open("/Users/sid/UnityProjects/QuestSplatFoundation/Assets/Playground/ground_height.json"))
    Hm = np.array(g["mesh_heights"], float)
    x0, z0, st = g["x0"], g["z0"], g["step"]

    def f(x, z):
        c = np.clip((np.asarray(x) - x0) / st, 0, Hm.shape[1] - 1.001)
        r = np.clip((np.asarray(z) - z0) / st, 0, Hm.shape[0] - 1.001)
        c0, r0 = np.floor(c).astype(int), np.floor(r).astype(int)
        fc, fr = c - c0, r - r0
        return (Hm[r0, c0] * (1 - fc) * (1 - fr) + Hm[r0, c0 + 1] * fc * (1 - fr) + Hm[r0 + 1, c0] * (1 - fc) * fr +
                Hm[r0 + 1, c0 + 1] * fc * fr)
    return f


def fit_stair(U, vs, op, mx, box, axis, down_sign, n_range, rise_range, tread_range, h_top_guess):
    """Uniform staircase in a box {x:[..], z:[..]}: steps descend along `axis` (0 = X, 2 = Z) in direction down_sign.
    Model: tread k (0 = top landing edge) spans s in [s0 + k t, s0 + (k+1) t), height h0 - (k+1) r + roll * across.
    Returns dict with the parameters and a score (density of flat splats within +-2.5 cm of the model treads)."""
    m = (U[:, 0] > box["x"][0]) & (U[:, 0] < box["x"][1]) & (U[:, 2] > box["z"][0]) & (U[:, 2] < box["z"][1]) & \
        (op > 0.05) & (mx < 0.6) & (vs < 0.08)
    P = U[m]
    w = op[m] * np.clip(1 - vs[m] / 0.08, 0, 1)
    along = P[:, axis] * down_sign
    across = P[:, 2 if axis == 0 else 0]
    y = P[:, 1]
    lo = (box["z"][0] if axis == 2 else box["x"][0]) * down_sign
    hi = (box["z"][1] if axis == 2 else box["x"][1]) * down_sign
    a0, a1 = min(lo, hi), max(lo, hi)
    c_mid = float(np.median(across))
    # roll across the stair: from a plane fit of the flat splats' height vs (along, across)
    X = np.c_[along, across - c_mid, np.ones(len(y))]
    coef, *_ = np.linalg.lstsq(X, y, rcond=None)
    roll = float(coef[1])
    yc = y - roll * (across - c_mid)
    best = None
    for t in tread_range:
        for r in rise_range:
            for s0 in np.arange(a0 - 0.1, a0 + 1.2, 0.02):
                k = np.floor((along - s0) / t)
                ok = (k >= 0) & (k < n_range[1])
                # for this (t, r, s0) the best h0 is the weighted median of yc + (k+1) r
                hv = yc[ok] + (k[ok] + 1) * r
                if ok.sum() < 50:
                    continue
                edges = np.arange(h_top_guess - 0.3, h_top_guess + 0.3, 0.005)
                hist, _ = np.histogram(hv, edges, weights=w[ok])
                win = np.convolve(hist, np.ones(10), "same")      # +-2.5 cm window
                ib = int(np.argmax(win))
                sc = float(win[ib])
                if best is None or sc > best[0]:
                    best = (sc, t, r, s0, float(edges[ib] + 0.0025))
    sc, t, r, s0, h0 = best
    # number of steps: until the tread height reaches the ground below (density stops)
    k = np.floor((along - s0) / t)
    counts = [w[(k == i) & (np.abs(yc + (i + 1) * r - h0) < 0.03)].sum() for i in range(n_range[1])]
    n = max(n_range[0], int(np.max(np.nonzero(np.array(counts) > 0.15 * max(counts))[0])) + 1)
    return {"tread": float(t), "rise": float(r), "s0": float(s0), "h0": float(h0), "roll": roll, "c_mid": c_mid,
            "n": n, "axis": axis, "down_sign": down_sign, "box": box, "score": float(sc), "tread_mass": [float(c) for c in counts]}


def fit_stair_fixed_roll(U, vs, op, mx, box, axis, down_sign, st):
    """Refit a stair with roll forced to 0 (when the plane fit of the box was polluted by other structure)."""
    m = (U[:, 0] > box["x"][0]) & (U[:, 0] < box["x"][1]) & (U[:, 2] > box["z"][0]) & (U[:, 2] < box["z"][1]) & \
        (op > 0.05) & (mx < 0.6) & (vs < 0.08)
    along = U[m, axis] * down_sign
    y = U[m, 1]
    w = op[m] * np.clip(1 - vs[m] / 0.08, 0, 1)
    lo = (box["z"][0] if axis == 2 else box["x"][0]) * down_sign
    hi = (box["z"][1] if axis == 2 else box["x"][1]) * down_sign
    a0 = min(lo, hi)
    best = None
    for t in np.arange(0.28, 0.46, 0.01):
        for r in np.arange(0.13, 0.205, 0.005):
            for s0 in np.arange(a0 - 0.1, a0 + 1.2, 0.02):
                k = np.floor((along - s0) / t)
                ok = (k >= 0) & (k < 10)
                if ok.sum() < 50:
                    continue
                hv = y[ok] + (k[ok] + 1) * r
                edges = np.arange(st["h0"] - 0.5, st["h0"] + 0.5, 0.005)
                hist, _ = np.histogram(hv, edges, weights=w[ok])
                win = np.convolve(hist, np.ones(10), "same")
                ib = int(np.argmax(win))
                if best is None or win[ib] > best[0]:
                    best = (float(win[ib]), t, r, s0, float(edges[ib] + 0.0025))
    sc, t, r, s0, h0 = best
    k = np.floor((along - s0) / t)
    counts = [w[(k == i) & (np.abs(y + (i + 1) * r - h0) < 0.03)].sum() for i in range(10)]
    n = max(3, int(np.max(np.nonzero(np.array(counts) > 0.15 * max(counts))[0])) + 1)
    return {**st, "tread": float(t), "rise": float(r), "s0": float(s0), "h0": float(h0), "roll": 0.0, "n": n,
            "score": sc, "tread_mass": [float(c) for c in counts]}


def stair_height(st, X, Z):
    along = (X if st["axis"] == 0 else Z) * st["down_sign"]
    across = Z if st["axis"] == 0 else X
    k = np.floor((along - st["s0"]) / st["tread"])
    h = st["h0"] - (k + 1) * st["rise"] + st["roll"] * (across - st["c_mid"])
    inside = (k >= 0) & (k < st["n"])
    return np.where(inside, h, np.nan), inside


def occupancy(U, op, mx, F, lo=0.5, hi=2.0, op_min=0.3, mx_max=0.3):
    """Fraction of 0.1 m height bins from floor+lo to floor+hi that hold opaque splats (3x3 cell neighbourhood).
    Solid walls and column shafts are vertically continuous (frac ~1 on their faces); haze is patchy."""
    xs, zs = cell_centres()
    x0, _, z0, _ = BOUNDS
    nx, nz = len(xs), len(zs)
    ix = np.floor((U[:, 0] - x0) / CELL).astype(int)
    iz = np.floor((U[:, 2] - z0) / CELL).astype(int)
    ok = (ix >= 0) & (ix < nx) & (iz >= 0) & (iz < nz) & (op > op_min) & (mx < mx_max)
    Fl = np.full(len(U), np.nan)
    Fl[ok] = F[iz[ok], ix[ok]]
    h = U[:, 1] - Fl
    band = ok & np.isfinite(h) & (h > lo) & (h < hi)
    nb = int(round((hi - lo) / 0.1))
    hb = np.clip(np.floor((h[band] - lo) / 0.1).astype(int), 0, nb - 1)
    occ = np.zeros((nz, nx, nb), np.float32)
    np.add.at(occ, (iz[band], ix[band], hb), op[band])
    occ = ndimage.uniform_filter(occ, (3, 3, 1)) * 9
    return (occ > 0.3).mean(2)


def blockers(frac, zone, thr=0.25):
    """Solid footprints: occupied faces, closed, holes filled (a pylon's faces enclose its never-seen interior).
    Columns = round blobs in the colonnade (|X| > 12.5 m) -> capsules; everything else -> wall cells."""
    xs, zs = cell_centres()
    X, Z = np.meshgrid(xs, zs)
    occ = (frac >= thr) & zone
    occ = ndimage.binary_closing(occ, np.ones((3, 3), bool))
    occ = ndimage.binary_fill_holes(occ)
    occ = ndimage.binary_opening(occ, np.ones((2, 2), bool))
    lab, n = ndimage.label(occ)
    cols, wall = [], np.zeros_like(occ)
    for k in range(1, n + 1):
        m = lab == k
        a = m.sum() * CELL * CELL
        if a < 0.06:
            continue
        cx, cz = X[m].mean(), Z[m].mean()
        r_eq = np.sqrt(a / np.pi)
        r_max = np.hypot(X[m] - cx, Z[m] - cz).max() + CELL / 2
        if abs(cx) > 12.5 and 0.3 < r_eq < 0.9 and r_max < 1.45 * r_eq + 0.1:
            cols.append({"x": float(cx), "z": float(cz), "r": float(r_eq), "cells": int(m.sum())})
        else:
            wall |= m
    return cols, wall


def niche_wall(U, op, mx):
    """The stage niche's back wall (a half cylinder under the half dome): circle fit (RANSAC) in plan to the opaque
    splats between 2.5 and 6 m, |X| < 8 m, Z in [-4, 9]. Returns (cx, cz, r) in Unity metres."""
    m = (op > 0.5) & (mx < 0.3) & (U[:, 1] > 2.5) & (U[:, 1] < 6.0) & (np.abs(U[:, 0]) < 8.0) & (U[:, 2] > -4) & (U[:, 2] < 9)
    P = U[m][:, [0, 2]]
    rng = np.random.default_rng(1)
    best = None
    for _ in range(3000):
        a, b, c = P[rng.choice(len(P), 3, replace=False)]
        A_ = np.array([[b[0] - a[0], b[1] - a[1]], [c[0] - a[0], c[1] - a[1]]]) * 2
        rhs = np.array([b @ b - a @ a, c @ c - a @ a])
        if abs(np.linalg.det(A_)) < 1e-6:
            continue
        ctr = np.linalg.solve(A_, rhs)
        r = np.linalg.norm(a - ctr)
        if not (4.0 < r < 12.0):
            continue
        inl = np.abs(np.linalg.norm(P - ctr, axis=1) - r) < 0.12
        if best is None or inl.sum() > best[0]:
            best = (inl.sum(), ctr, r, inl)
    _, ctr, r, inl = best
    # refine: algebraic circle fit on inliers
    Q = P[inl]
    A_ = np.c_[2 * Q, np.ones(len(Q))]
    sol, *_ = np.linalg.lstsq(A_, (Q ** 2).sum(1), rcond=None)
    ctr = sol[:2]
    r = float(np.sqrt(sol[2] + ctr @ ctr))
    return float(ctr[0]), float(ctr[1]), r, int(inl.sum())


def greedy_rects(mask):
    """Cover a boolean grid with axis-aligned rectangles (row-major greedy). Returns (i0, i1, j0, j1) inclusive-exclusive."""
    m = mask.copy()
    out = []
    nz, nx = m.shape
    for i in range(nz):
        j = 0
        while j < nx:
            if not m[i, j]:
                j += 1
                continue
            j1 = j
            while j1 < nx and m[i, j1]:
                j1 += 1
            i1 = i + 1
            while i1 < nz and m[i1, j:j1].all():
                i1 += 1
            m[i:i1, j:j1] = False
            out.append((i, i1, j, j1))
            j = j1
    return out


def build_mesh(H, roi, split=0.06, skirt=1.5, ground=None):
    """Floor mesh. H, roi on the cell grid. Corner heights shared where neighbours differ < split, risers vertical."""
    xs, zs = cell_centres()
    x0, _, z0, _ = BOUNDS
    nz, nx = H.shape
    verts, tris = [], []
    # corner height per cell corner: cell (i, j) corners c in {(0,0),(0,1),(1,0),(1,1)} -> grid vertex (i+ci, j+cj)
    Hn = np.where(roi, H, np.nan)
    pad = np.pad(Hn, 1, constant_values=np.nan)
    corner = np.zeros((nz, nx, 2, 2))
    for ci in (0, 1):
        for cj in (0, 1):
            # the 4 cells around grid vertex (i+ci, j+cj): rows i+ci-1..i+ci, cols j+cj-1..j+cj (in padded coords +1)
            own = Hn
            acc = np.zeros_like(Hn)
            cnt = np.zeros_like(Hn)
            for di in (ci - 1, ci):
                for dj in (cj - 1, cj):
                    nb = pad[1 + di:1 + di + nz, 1 + dj:1 + dj + nx]
                    near = np.isfinite(nb) & (np.abs(nb - own) < split)
                    acc += np.where(near, nb, 0)
                    cnt += near
            corner[:, :, ci, cj] = np.where(cnt > 0, acc / np.maximum(cnt, 1), own)

    def vx(i, j):  # grid vertex world X, Z
        return x0 + j * CELL, z0 + i * CELL

    ii, jj = np.nonzero(roi)
    # top quads, merged along rows: cells j..j1-1 of row i become one quad when their corners are continuous and
    # linear along the run (within 3 mm), so flat and evenly sloped floors cost two triangles per run
    def lin_ok(vals):
        if len(vals) < 3:
            return True
        t = np.linspace(0, 1, len(vals))
        return np.abs(vals - (vals[0] + (vals[-1] - vals[0]) * t)).max() < 0.003
    for i in range(nz):
        row = np.nonzero(roi[i])[0]
        if not len(row):
            continue
        k = 0
        while k < len(row):
            j = row[k]
            j1 = j + 1
            while j1 < nx and roi[i, j1]:
                cont = abs(corner[i, j1 - 1, 0, 1] - corner[i, j1, 0, 0]) < 1e-3 and abs(corner[i, j1 - 1, 1, 1] - corner[i, j1, 1, 0]) < 1e-3
                if not cont:
                    break
                bot = np.r_[corner[i, j:j1 + 1, 0, 0], corner[i, j1, 0, 1]]
                top = np.r_[corner[i, j:j1 + 1, 1, 0], corner[i, j1, 1, 1]]
                if not (lin_ok(bot) and lin_ok(top)):
                    break
                j1 += 1
            b = len(verts)
            for (ci, cc, cj) in ((0, j, 0), (0, j1 - 1, 1), (1, j1 - 1, 1), (1, j, 0)):
                x, z = vx(i + ci, cc + cj)
                verts.append((x, corner[i, cc, ci, cj], z))
            # Unity is left-handed: clockwise seen from above gives an up-facing triangle
            tris += [(b, b + 2, b + 1), (b, b + 3, b + 2)]
            k += j1 - j
    # vertical faces: along each cell edge where this cell's edge is higher than the neighbour's (or neighbour absent)
    def edge(i, j, side):
        # returns the two corner keys of cell (i, j) on that side and the neighbour's matching corner keys
        if side == "E":
            return ((0, 1), (1, 1)), (i, j + 1), ((0, 0), (1, 0))
        if side == "W":
            return ((1, 0), (0, 0)), (i, j - 1), ((1, 1), (0, 1))
        if side == "N":
            return ((1, 1), (1, 0)), (i + 1, j), ((0, 1), (0, 0))
        return ((0, 0), (0, 1)), (i - 1, j), ((1, 0), (1, 1))
    for i, j in zip(ii, jj):
        for side in "EWNS":
            (ca, cb), (ni, nj), (na, nb) = edge(i, j, side)
            inside = 0 <= ni < nz and 0 <= nj < nx and roi[ni, nj]
            ya, yb = corner[i, j][ca], corner[i, j][cb]
            if inside:
                ya2, yb2 = corner[ni, nj][na], corner[ni, nj][nb]
                if not (ya - ya2 > 1e-3 or yb - yb2 > 1e-3):
                    continue
                ya2, yb2 = min(ya2, ya), min(yb2, yb)
            xa, za = vx(i + ca[0], j + ca[1])
            xb, zb = vx(i + cb[0], j + cb[1])
            dx, dz = {"E": (1, 0), "W": (-1, 0), "N": (0, 1), "S": (0, -1)}[side]
            if not inside and ground is not None:
                # outer edge: a ramp (<= 30 deg) down to the Playground ground just below, so the floor joins the plaza
                ga, gb = float(ground(xa, za)) - 0.03, float(ground(xb, zb)) - 0.03
                drop = max(ya - ga, yb - gb)
                d = float(np.clip(drop / np.tan(np.radians(30)), 0.05, 2.5))
                b = len(verts)
                verts += [(xa, ya, za), (xb, yb, zb), (xb + dx * d, min(gb, yb - 0.02), zb + dz * d),
                          (xa + dx * d, min(ga, ya - 0.02), za + dz * d)]
                tris += [(b, b + 1, b + 2), (b, b + 2, b + 3)]
                continue
            if not inside:
                ya2, yb2 = ya - skirt, yb - skirt
            b = len(verts)
            verts += [(xa, ya, za), (xb, yb, zb), (xb, yb2, zb), (xa, ya2, za)]
            # outward normal points from the cell to the neighbour; winding chosen for Unity (left-handed)
            tris += [(b, b + 1, b + 2), (b, b + 2, b + 3)]
    return np.array(verts, np.float32), np.array(tris, np.int32)


def visible_floor(ply, transform, H, below=0.25, above=0.45):
    """Top-down render of the splats within [H - below, H + above] (Unity Y): visible floor height + alpha per cell."""
    import topdown_depth as td
    T = json.load(open(transform))
    M = np.array(T["matrix_colmap_to_unity"])
    s = rs.load_splats(ply)
    U = s["xyz"] @ M[:, :3].T + M[:, 3]
    x0, x1, z0, z1 = BOUNDS
    ix = np.floor((U[:, 0] - x0) / CELL).astype(int)
    iz = np.floor((U[:, 2] - z0) / CELL).astype(int)
    ok = (ix >= 0) & (ix < H.shape[1]) & (iz >= 0) & (iz < H.shape[0])
    Hs = np.full(len(U), np.nan)
    Hs[ok] = H[iz[ok], ix[ok]]
    keep = np.isfinite(Hs) & (U[:, 1] <= Hs + above) & (U[:, 1] >= Hs - below)
    h, alpha, _ = td.topdown({k: v[keep] for k, v in s.items()}, M[:, :3], M[:, 3], x0, x1, z0, z1, CELL, None)
    return h[::-1], alpha[::-1]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--transform", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--work", required=True)
    a = ap.parse_args()
    work = Path(a.work)
    work.mkdir(parents=True, exist_ok=True)
    T, U, vs, mx, op = load_unity(a.ply, a.transform)
    print("splats", len(U))
    F, conf, mass, src = floor_field(U, vs, mx, op)
    xs, zs = cell_centres()
    X, Z = np.meshgrid(xs, zs)
    bx = unity_boxes(T)
    w, ar = bx["wings"], bx["arch"]
    # niche back wall: cells behind it (inside the closed stage house) are not walkable
    ncx, ncz, nr, nin = niche_wall(U, op, mx)
    behind = (np.hypot(X - ncx, Z - ncz) > nr - 0.05) & (Z < ncz) & (np.abs(X) < 8.6)
    print("niche wall circle centre (%.2f, %.2f) r %.2f m (%d inliers)" % (ncx, ncz, nr, nin))
    roi = roi_mask(T, F) & ~(behind & (np.abs(X) < 8.6))
    # blockers from vertically continuous opaque splats (floor reference: the broad floor field)
    zone = ((X >= w["x"][0] - 1.0) & (X <= w["x"][1] + 1.0) & (Z >= w["z"][0] - 1.0) & (Z <= w["z"][1] + 0.6)) | \
           ((X >= ar["x"][0] - 1.0) & (X <= ar["x"][1] + 1.0) & (Z >= -3.0) & (Z <= ar["z"][1] + 1.2))
    frac = occupancy(U, op, mx, F)
    cols, wall = blockers(frac, zone)
    wall &= ~(behind & (np.abs(X) < 8.4) & (Z < ncz + nr - 0.6))       # stage-house interior: the niche wall covers it
    # the stage side stairs' handrails (thin diagonal rails beside the piers) would close the only way up onto the
    # stage: the stairs stay open (the height field ramps up the steps there), the rails are not blockers
    wall &= ~((np.abs(X) > 5.8) & (np.abs(X) < 8.6) & (Z > 8.9) & (Z < 12.4))
    # columns: floor and top from the splats
    for c in cols:
        r_ = np.hypot(X - c["x"], Z - c["z"])
        ring = roi & (r_ > c["r"] + 0.3) & (r_ < c["r"] + 1.0)
        c["floor"] = float(np.nanmedian(F[ring])) if ring.any() else float(np.nanmedian(F[r_ < 1.5]))
    print("columns", len(cols), "wall cells", int(wall.sum()))
    # piers between the niche and the colonnades (solid masonry, interior never seen): inside the arch block, the
    # cells beside the niche with no walkable floor are solid
    pier_zone = (np.abs(X) > 7.0) & (np.abs(X) < ar["x"][1] - 1.2) & (Z > -2.6) & (Z < 8.8) & \
        (np.hypot(X - ncx, Z - ncz) > nr - 0.3)
    pier = pier_zone & ~roi
    pier = ndimage.binary_opening(pier, np.ones((3, 3), bool))
    lab, n = ndimage.label(pier)
    sizes = np.bincount(lab.ravel())
    pier = np.isin(lab, np.nonzero(sizes >= 40)[0][1:]) if n else pier
    wall |= pier
    print("pier cells", int(pier.sum()))
    # walkable cells: ROI plus the cells under walls (no holes under a wall), minus columns; fill holes
    roi = roi | wall
    for c in cols:
        roi &= np.hypot(X - c["x"], Z - c["z"]) > c["r"] - 0.05
    holes = ndimage.binary_fill_holes(roi) & ~roi
    lab, n = ndimage.label(holes)
    sizes = np.bincount(lab.ravel())
    small = np.isin(lab, np.nonzero(sizes <= 2000)[0][1:]) if n else np.zeros_like(roi)
    roi_f = roi | small
    for c in cols:
        roi_f &= np.hypot(X - c["x"], Z - c["z"]) > c["r"] - 0.05
    # smooth the floor inside the ROI (edge-preserving median over valid cells), fill the remaining gaps from neighbours
    Fm = np.where(roi & ~wall, F, np.nan)
    med = ndimage.generic_filter(np.nan_to_num(Fm, nan=-99), lambda v: np.median(v[v > -50]) if (v > -50).any() else -99,
                                 size=5)
    med[med < -50] = np.nan
    good = np.isfinite(med)
    _, (gi_, gj_) = ndimage.distance_transform_edt(~good, return_indices=True)
    H = np.where(roi_f, med[gi_, gj_], np.nan)
    roi = roi_f
    ref = ndimage.median_filter(np.nan_to_num(H, nan=0.0), size=11)
    dev = roi & ~wall & (np.abs(H - ref) > 0.25)
    lab, n = ndimage.label(dev)
    sizes = np.bincount(lab.ravel())
    fix = np.isin(lab, np.nonzero(sizes <= 200)[0][1:]) if n else dev
    H[fix] = ref[fix]
    print("pits/bumps fixed: %d cells" % int(fix.sum()))
    # stairs
    zt = w["z"][1] - 0.8
    stairs = {}
    specs = {
        "colonnade_front_right": ({"x": [13.5, w["x"][1] - 0.8], "z": [zt, zt + 3.0]}, 2, +1, 0.95),
        "colonnade_front_left": ({"x": [w["x"][0] + 0.8, -13.5], "z": [zt, zt + 3.0]}, 2, +1, 0.80),
        "colonnade_end_right": ({"x": [w["x"][1] - 1.6, w["x"][1] + 2.6], "z": [-1.5, 4.0]}, 0, +1, 0.95),
        "colonnade_end_left": ({"x": [w["x"][0] - 2.6, w["x"][0] + 1.6], "z": [-1.5, 4.0]}, 0, -1, 0.70),
        "stage_side_left": ({"x": [-8.0, -6.3], "z": [8.6, 12.2]}, 2, +1, 0.75),
        "stage_side_right": ({"x": [6.3, 8.0], "z": [8.6, 12.2]}, 2, +1, 0.75),
    }
    vis, valpha = visible_floor(a.ply, a.transform, H)
    for name, (box, axis, sgn, hg) in specs.items():
        st = fit_stair(U, vs, op, mx, box, axis, sgn, (3, 10), np.arange(0.13, 0.205, 0.005), np.arange(0.28, 0.46, 0.01), hg)
        if abs(st["roll"]) > 0.05:
            st["roll_fit"] = st["roll"]
            st["roll"] = 0.0
            st = {**fit_stair_fixed_roll(U, vs, op, mx, box, axis, sgn, st), "roll_fit": st["roll_fit"]}
        # phase / height refinement against the visible tread surfaces (top-down render of the floor band): the
        # density fit locks onto the tread splats, which overhang the nosings, so the risers can sit ~0.1 m early
        inbox = (X >= box["x"][0]) & (X <= box["x"][1]) & (Z >= box["z"][0]) & (Z <= box["z"][1]) & (valpha > 0.9)
        if inbox.sum() > 200:
            best = None
            for ds in np.arange(-0.15, 0.151, 0.01):
                for dh in np.arange(-0.06, 0.061, 0.01):
                    t_ = {**st, "s0": st["s0"] + ds, "h0": st["h0"] + dh}
                    hs_, ins_ = stair_height(t_, X, Z)
                    e = np.abs(hs_ - vis)[inbox & ins_]
                    if len(e) > 100:
                        sc_ = float(np.mean(np.minimum(e, 0.2)))
                        if best is None or sc_ < best[0]:
                            best = (sc_, ds, dh)
            if best:
                st["s0"] += best[1]
                st["h0"] += best[2]
                st["refine_shift_m"] = [round(best[1], 3), round(best[2], 3)]
                st["refine_mean_clipped_err_m"] = round(best[0], 4)
        hs, inside = stair_height(st, X, Z)
        inb = (X >= box["x"][0]) & (X <= box["x"][1]) & (Z >= box["z"][0]) & (Z <= box["z"][1]) & inside
        # accept a fit only if most treads are supported by flat splats; override where it agrees with the data
        tm = np.array(st["tread_mass"][:st["n"]])
        st["accepted"] = bool(st["score"] > 80 and (tm > 0.15 * tm.max()).mean() >= 0.7)
        use = inb & roi & (np.abs(hs - np.nan_to_num(H, nan=hs)) < 0.3) & st["accepted"]
        H[use] = hs[use]
        st["cells"] = int(use.sum())
        stairs[name] = st
        print(name, {k: (round(v, 3) if isinstance(v, float) else v) for k, v in st.items() if k not in ("box", "tread_mass")})
    H = np.round(H, 3)
    rects = greedy_rects(wall)
    boxes = []
    for (i0, i1, j0, j1) in rects:
        sub = F[i0:i1, j0:j1]
        fl = float(np.nanmin(sub)) if np.isfinite(sub).any() else 0.0
        boxes.append({"x0": float(BOUNDS[0] + j0 * CELL), "x1": float(BOUNDS[0] + j1 * CELL),
                      "z0": float(BOUNDS[2] + i0 * CELL), "z1": float(BOUNDS[2] + i1 * CELL),
                      "y0": fl - 0.3, "y1": fl + 4.0})
    # niche wall as thin boxes along the arc (from the floor to 6 m), only the half behind the opening
    arc = []
    for ang in np.arange(0, np.pi + 1e-6, np.pi / 36):
        x = ncx + (nr + 0.15) * np.cos(ang + np.pi)
        z = ncz - (nr + 0.15) * np.sin(ang)
        arc.append((x, z))
    for (xa, za), (xb, zb) in zip(arc[:-1], arc[1:]):
        boxes.append({"x0": min(xa, xb), "x1": max(xa, xb), "z0": min(za, zb), "z1": max(za, zb), "y0": 0.0, "y1": 6.0,
                      "segment": [xa, za, xb, zb]})
    verts, tris = build_mesh(H, roi, ground=playground_ground())
    print("floor mesh: %d verts, %d tris; wall boxes %d" % (len(verts), len(tris), len(boxes)))
    # check points: confident sharp floor estimates (dense data, flat neighbourhood), away from walls/columns/stairs
    loc_std = ndimage.generic_filter(np.nan_to_num(conf, nan=0), np.std, size=5)
    near_wall = ndimage.binary_dilation(wall, iterations=4)
    colmask = np.zeros_like(roi)
    for c in cols:
        colmask |= np.hypot(X - c["x"], Z - c["z"]) < c["r"] + 0.5
    stair_cells = np.zeros_like(roi)
    for st in stairs.values():
        _, ins = stair_height(st, X, Z)
        b_ = st["box"]
        stair_cells |= ins & (X >= b_["x"][0] - 0.3) & (X <= b_["x"][1] + 0.3) & (Z >= b_["z"][0] - 0.3) & (Z <= b_["z"][1] + 0.3)
    good = roi & np.isfinite(conf) & (mass > 0.3) & (loc_std < 0.02) & ~near_wall & ~colmask & ~stair_cells & (src == 1)
    gi, gj = np.nonzero(good)
    rng = np.random.default_rng(0)
    pick = rng.choice(len(gi), size=min(600, len(gi)), replace=False) if len(gi) else []
    checks = [(float(xs[gj[p]]), float(conf[gi[p], gj[p]]), float(zs[gi[p]])) for p in pick]
    stair_checks = []
    for name, st in stairs.items():
        if not st["accepted"]:
            continue
        b_ = st["box"]
        for kk in range(st["n"]):
            along = st["s0"] + (kk + 0.5) * st["tread"]
            for frac_ in (0.25, 0.5, 0.75):
                if st["axis"] == 2:
                    x = b_["x"][0] + frac_ * (b_["x"][1] - b_["x"][0]); z = along * st["down_sign"]
                else:
                    z = b_["z"][0] + frac_ * (b_["z"][1] - b_["z"][0]); x = along * st["down_sign"]
                y = st["h0"] - (kk + 1) * st["rise"] + st["roll"] * ((z if st["axis"] == 0 else x) - st["c_mid"])
                stair_checks.append((float(x), float(y), float(z)))
    out = {
        "description": "Walkable collision geometry for the temple in Unity metres (scripts/walkable_geometry.py)",
        "source_ply": str(a.ply), "cell_m": CELL,
        "floor_vertices": verts.ravel().round(4).tolist(), "floor_triangles": tris.ravel().tolist(),
        "column_x": [c["x"] for c in cols], "column_z": [c["z"] for c in cols], "column_r": [c["r"] for c in cols],
        "column_floor": [c["floor"] for c in cols],
        "box_x0": [b["x0"] for b in boxes], "box_x1": [b["x1"] for b in boxes], "box_z0": [b["z0"] for b in boxes],
        "box_z1": [b["z1"] for b in boxes], "box_y0": [b["y0"] for b in boxes], "box_y1": [b["y1"] for b in boxes],
        "check_xyz": np.array(checks).ravel().round(4).tolist(),
        "stair_check_xyz": np.array(stair_checks).ravel().round(4).tolist(),
        "max_riser_m": float(max([st["rise"] for st in stairs.values() if st["accepted"]] or [0])),
    }
    Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    Path(a.out).write_text(json.dumps(out))
    rep = {"stairs": stairs, "columns": cols, "niche_wall": {"cx": ncx, "cz": ncz, "r": nr, "inliers": nin}, "wall_boxes": len(boxes), "floor_tris": int(len(tris)),
           "roi_cells": int(roi.sum()), "check_points": len(checks), "stair_check_points": len(stair_checks)}
    (work / "walkable_report.json").write_text(json.dumps(rep, indent=1))
    with open(work / "walkable_floor_unity.obj", "w") as fh:
        fh.write("# walkable floor mesh, Unity coordinates (left-handed, Y up); importers may mirror X\n")
        for v in verts:
            fh.write("v %.4f %.4f %.4f\n" % tuple(v))
        for t in tris:
            fh.write("f %d %d %d\n" % (t[0] + 1, t[1] + 1, t[2] + 1))
    np.savez_compressed(work / "walkable_fields.npz", F=F, H=H, conf=conf, roi=roi, wall=wall, frac=frac, mass=mass)
    # figure
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, ax = plt.subplots(figsize=(26, 12))
    x0, x1, z0, z1 = BOUNDS
    im = ax.imshow(np.where(roi, H, np.nan), origin="lower", extent=[x0, x1, z0, z1], cmap="turbo", vmin=-1.2, vmax=2.0,
                   interpolation="nearest")
    ax.imshow(np.where(wall, 1.0, np.nan), origin="lower", extent=[x0, x1, z0, z1], cmap="gray", vmin=0, vmax=1.5,
              interpolation="nearest")
    for c in cols:
        ax.add_patch(plt.Circle((c["x"], c["z"]), c["r"], fill=False, color="k", lw=1.5))
    for st in stairs.values():
        b_ = st["box"]
        ax.add_patch(plt.Rectangle((b_["x"][0], b_["z"][0]), b_["x"][1] - b_["x"][0], b_["z"][1] - b_["z"][0], fill=False,
                                   color="m", lw=1, ls="--"))
    plt.colorbar(im, ax=ax, label="floor Y (m)")
    ax.set_xlim(-37, 37); ax.set_ylim(-8, 15); ax.grid(alpha=0.3)
    ax.set_xticks(np.arange(-36, 37, 2)); ax.set_yticks(np.arange(-8, 16, 1)); ax.tick_params(labelsize=6)
    ax.set_title("Walkable floor (colour), wall boxes (grey), columns (circles), stair boxes (magenta)")
    plt.savefig(work / "walkable_plan.png", dpi=70, bbox_inches="tight")


if __name__ == "__main__":
    main()
