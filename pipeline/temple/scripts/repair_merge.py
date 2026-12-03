#!/usr/bin/env python3
"""Scripted repair: v07b = v07a + selected splats copied back from v06 (reads both, never edits them).

  python repair_merge.py --v06 V06.ply --v07a V07A.ply --out V07B.ply --work DIR [--drop DROP.npy] [--dry-run]

Parts (each restores only v06 rows that v07a removed):
  attic   centre in the building footprint, level-frame height in [cornice base, 2.0]. The cornice base is measured
          from v06: the solid-splat height profile of the arch block has its top-cornice density peak near 1.2-1.3;
          the base is the lowest height below the peak where the profile stays >= 25% of the peak.
  paving  thin layer on the local ground / step surface S(x, y) (floor_masks.ground_surface, built from v06):
          -tol_below <= h - S <= tol_above where S <= ground + --max-surface-h, outside object cells (bin, rack, benches, people:
          see floor_masks.ground_surface), inside regions found from the paving evidence
          frames (restored splats must also be paving-coloured: grey, DC saturation <= --max-sat, luminance >= --min-lum,
          not a dark needle, so green benches, the maroon bush and dark branch streaks stay out): pixels where v06 is floor-dominated (floor_masks surface-layer labels) and v07a is a hole; layer
          splats within --max-dist of that camera projecting into those pixels mark 0.25-unit cells, which are
          closed, filled and dilated by one cell to make each region.
--drop: v06 row indices to leave out (ghost-safety removals); written to the pass json.
Output: v07a's rows unchanged, in v07a's column order, then the restored v06 rows. Header has no SplatRenderMode
comment (the splat was trained without mip; render it plain).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from plyfile import PlyData, PlyElement
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402

REGIONS = {"walkway beside the colonnade": ["raw_0520"],
           "front plaza and lower steps": ["raw_0832", "raw_0040", "raw_0857", "raw_0880"],
           "in front of the side steps": ["raw_0616", "raw_0640"]}


def row_key(v):
    a = np.ascontiguousarray(np.stack([v[n] for n in ("x", "y", "z", "rot_0", "rot_1", "rot_2", "rot_3")], 1)
                             .astype(np.float32))
    return a.view(np.dtype((np.void, 28))).ravel()


def splats_from_raw(v):
    """render_splat-style dict from a plyfile structured array (any column order)."""
    xyz = np.stack([v["x"], v["y"], v["z"]], 1).astype(np.float64)
    q = np.stack([v["rot_%d" % i] for i in range(4)], 1).astype(np.float64)
    q /= np.linalg.norm(q, axis=1, keepdims=True)
    k = 15
    sh = np.zeros((len(v), k + 1, 3))
    sh[:, 0, :] = np.stack([v["f_dc_%d" % i] for i in range(3)], 1)
    for c in range(3):
        sh[:, 1:, c] = np.stack([v["f_rest_%d" % (c * k + j)] for j in range(k)], 1)
    return {"xyz": xyz, "opacity": 1 / (1 + np.exp(-v["opacity"].astype(np.float64))),
            "scale": np.exp(np.stack([v["scale_%d" % i] for i in range(3)], 1).astype(np.float64)),
            "quat": q, "sh": sh}


def subset(s, m):
    return {k: v[m] for k, v in s.items()}


def cornice_base(al, s, fp, bf):
    b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    arch = fp & (b[:, 0] > -0.69) & (b[:, 0] < 2.20) & (b[:, 1] > -1.39) & (b[:, 1] < 0.53)
    solid = (s["scale"].max(1) <= 0.25) & (s["opacity"] > 0.3)
    bins = np.arange(1.0, 1.6001, 0.02)
    h, _ = np.histogram(al[arch & solid, 2], bins)
    hs = np.convolve(h, np.ones(3) / 3, mode="same")
    pk = int(np.argmax(hs))
    i = pk
    while i > 0 and hs[i - 1] >= 0.25 * hs[pk]:
        i -= 1
    j = pk
    while j < len(hs) - 1 and hs[j + 1] >= 0.25 * hs[pk]:
        j += 1
    return float(bins[i]), float(bins[pk] + 0.01), float(bins[j + 1]), {"bins": bins.tolist(), "hist": h.tolist()}


def project(cam, xyz):
    pc = xyz @ cam["R"].T + cam["t"]
    z = pc[:, 2]
    with np.errstate(divide="ignore", invalid="ignore"):
        u = cam["fx"] * pc[:, 0] / z + cam["cx"]
        v = cam["fy"] * pc[:, 1] / z + cam["cy"]
    ok = (z > 0.05) & (u >= 0) & (v >= 0) & (u < cam["W"]) & (v < cam["H"])
    return u, v, ok


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--v06", required=True)
    ap.add_argument("--v07a", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--work", required=True)
    ap.add_argument("--tol-below", type=float, default=0.04)
    ap.add_argument("--tol-above", type=float, default=0.025)
    ap.add_argument("--attic-top", type=float, default=2.0)
    ap.add_argument("--cell", type=float, default=0.25)
    ap.add_argument("--min-marks", type=int, default=3)
    ap.add_argument("--max-sat", type=float, default=0.12, help="paving colour: DC saturation (max-min) <= this")
    ap.add_argument("--dark-needle", type=float, default=3.0, help="drop dark (lum < 0.25) splats with largest/middle axis > this")
    ap.add_argument("--min-lum", type=float, default=0.2, help="paving colour: DC luminance >= this (dark streaks stay out)")
    ap.add_argument("--max-dist", type=float, default=3.0, help="only mark layer splats this close to the camera")
    ap.add_argument("--max-surface-h", type=float, default=0.25, help="paving surface no higher than ground + this")
    ap.add_argument("--drop")
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    out, work = Path(a.out), Path(a.work)
    work.mkdir(parents=True, exist_ok=True)
    if out.exists() and not a.dry_run:
        raise SystemExit("refusing to overwrite %s" % out)

    p6, p7 = PlyData.read(a.v06), PlyData.read(a.v07a)
    v6, v7 = p6["vertex"].data, p7["vertex"].data
    k6, k7 = row_key(v6), row_key(v7)
    o = np.argsort(k6)
    pos = np.clip(np.searchsorted(k6[o], k7), 0, len(k6) - 1)
    idx = o[pos]
    if not (k6[idx] == k7).all() or len(np.unique(idx)) != len(idx):
        raise SystemExit("v07a is not a subset of v06 (transformed or edited rows)")
    removed = np.ones(len(v6), bool)
    removed[idx] = False
    print("v06 %d, v07a %d, removed %d" % (len(v6), len(v7), removed.sum()))

    s6 = splats_from_raw(v6)
    al = tf.to_aligned(s6["xyz"])
    _, _, ground = tf.level_frame()
    fp = tf.in_footprint(al)
    bf = np.load(tf.ROOT / "05_cleaned/diagnostic/building_frame.npz")

    # ---- attic
    cb, cpk, ctop, prof = cornice_base(al, s6, fp, bf)
    attic = removed & fp & (al[:, 2] >= cb) & (al[:, 2] <= a.attic_top)
    print("top cornice band %.2f-%.2f (peak %.2f); attic restore %d splats" % (cb, ctop, cpk, attic.sum()))

    # ---- paving
    surf = fm.ground_surface(al, s6)
    fm.save_surface(surf, work / "ground_surface_v06.npz")
    layer = fm.surface_layer(surf, al, (a.tol_below, a.tol_above))  # floor labels for the hole masks
    layer_restore = fm.surface_layer(surf, al, (a.tol_below, a.tol_above), exclude_objects=True)
    low = fm.surface_at(surf, al) <= ground + a.max_surface_h
    dc = np.clip(0.5 + rs.SH_C0 * s6["sh"][:, 0, :], 0, 1)
    ss = np.sort(s6["scale"], 1)
    paving_colour = ((dc.max(1) - dc.min(1)) <= a.max_sat) & (dc.mean(1) >= a.min_lum) & \
        ~((dc.mean(1) < 0.25) & (ss[:, 2] / np.maximum(ss[:, 1], 1e-9) > a.dark_needle))
    cand = removed & layer_restore & low & paving_colour & ~attic
    print("surface map %s cells, object cells excluded %d; removed layer splats (restore candidates) %d" %
          (surf["S"].shape, surf["object_cells"], cand.sum()))
    cams = rs.load_cameras(tf.ROOT / "05_cleaned/render_cameras_txt")
    lab = dict(s6)
    sh = np.zeros((len(v6), 1, 3))
    sh[:, 0, :] = ((layer.astype(float) - 0.5) / rs.SH_C0)[:, None]
    lab["sh"] = sh
    s7 = subset(s6, ~removed)
    x0 = np.floor(al[:, 0].min() / a.cell) * a.cell
    y0 = np.floor(al[:, 1].min() / a.cell) * a.cell
    nx = int((al[:, 0].max() - x0) / a.cell) + 2
    ny = int((al[:, 1].max() - y0) / a.cell) + 2
    cix = ((al[:, 0] - x0) / a.cell).astype(int)
    ciy = ((al[:, 1] - y0) / a.cell).astype(int)
    paving = np.zeros(len(v6), bool)
    region_of = np.full(len(v6), -1, int)
    reg_info = {}
    hole_dir = work / "paving_holes"
    hole_dir.mkdir(exist_ok=True)
    for ri, (rname, frames) in enumerate(REGIONS.items()):
        marks = np.zeros((nx, ny), int)
        for n in frames:
            cam = cams[n]
            fw, a6 = rs.render(lab, cam)
            _, a7 = rs.render(s7, cam)
            floor_px = fw[..., 0] >= 0.5 * np.maximum(a6, 1e-6)
            hole = floor_px & (a6 >= 0.5) & (a7 < 0.5 * a6)
            Image.fromarray((np.stack([hole, floor_px, np.zeros_like(hole)], -1) * 255).astype(np.uint8)).save(
                hole_dir / ("%s.png" % n))
            u, v, ok = project(cam, s6["xyz"])
            near = np.linalg.norm(s6["xyz"] - (-cam["R"].T @ cam["t"]), axis=1)
            sel = cand & ok & (near <= a.max_dist)  # level frame is a pure rotation: same units
            hit = np.zeros(len(v6), bool)
            hit[sel] = hole[v[sel].astype(int), u[sel].astype(int)]
            np.add.at(marks, (cix[hit], ciy[hit]), 1)
            print("  %s: floor px %d, hole px %d, layer splats hit %d" % (n, floor_px.sum(), hole.sum(), hit.sum()))
        reg = marks >= a.min_marks
        reg = ndimage.binary_closing(reg, np.ones((3, 3)))
        reg = ndimage.binary_fill_holes(reg)
        reg = ndimage.binary_dilation(reg, np.ones((3, 3)))
        inreg = reg[np.clip(cix, 0, nx - 1), np.clip(ciy, 0, ny - 1)]
        part = cand & inreg & ~paving
        paving |= part
        region_of[part] = ri
        reg_info[rname] = {"frames": frames, "cells": int(reg.sum()), "restored": int(part.sum())}
        np.save(work / ("region_%d.npy" % ri), reg)
        print("region '%s': %d cells, restores %d splats" % (rname, reg.sum(), part.sum()))

    restore = attic | paving
    dropped = np.zeros(len(v6), bool)
    if a.drop:
        dropped[np.load(a.drop)] = True
        dropped &= restore
        restore &= ~dropped
        print("ghost-safety drop: %d restored splats left out" % dropped.sum())
    np.savez_compressed(work / "selection.npz", removed=removed, attic=attic & ~dropped, paving=paving & ~dropped,
                        region_of=region_of, dropped=dropped, v07a_to_v06=idx,
                        cell=a.cell, x0=x0, y0=y0, nx=nx, ny=ny)
    summary = {"v06": a.v06, "v07a": a.v07a, "out": str(out), "v06_splats": int(len(v6)),
               "v07a_splats": int(len(v7)), "removed_by_v07a": int(removed.sum()),
               "top_cornice_band_level_frame": [cb, ctop], "top_cornice_peak": cpk,
               "attic_zone": "footprint, height %.2f..%.2f" % (cb, a.attic_top),
               "attic_restored": int((attic & ~dropped).sum()),
               "paving_band_below_above": [a.tol_below, a.tol_above], "paving_max_sat": a.max_sat, "paving_min_lum": a.min_lum, "dark_needle_ratio": a.dark_needle,
               "max_surface_h": a.max_surface_h, "max_dist": a.max_dist, "paving_regions": reg_info,
               "paving_restored": int((paving & ~dropped).sum()),
               "ghost_safety_dropped": int(dropped.sum()),
               "restored_total": int(restore.sum()), "v07b_splats": int(len(v7) + restore.sum()),
               "cornice_profile": prof}
    (work / "repair_summary.json").write_text(json.dumps(summary, indent=2))
    if a.dry_run:
        print("dry run: nothing written")
        return
    add = v6[restore]
    new = np.empty(len(v7) + len(add), dtype=v7.dtype)
    new[: len(v7)] = v7
    for name in v7.dtype.names:
        new[name][len(v7):] = add[name]
    el = PlyElement.describe(new, "vertex")
    PlyData([el], text=False, byte_order="<",
            comments=["temple v07b: v07a + %d splats restored from v06 (scripted repair_merge.py)" % restore.sum(),
                      "Render plain (not mip): trained without mip filter"]).write(str(out))
    Path(str(out) + ".pass.json").write_text(json.dumps({k: v for k, v in summary.items() if k != "cornice_profile"},
                                                        indent=2))
    print("wrote %s: %d splats" % (out, len(new)))


if __name__ == "__main__":
    main()
