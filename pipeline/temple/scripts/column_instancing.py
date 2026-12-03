#!/usr/bin/env python3
"""Consistent columns: rebuild every colonnade column from the best-captured column of its row.

  python column_instancing.py --ply IN.ply --out OUT.ply [--report DIR]

The 24 wing columns are identical in reality (4 rows of 6: front and back row on each wing, ~0.35-unit spacing), but
the capture saw some up close and others only from far away. Steps:
  1 find the rows and columns: opaque small splats at shaft height, top-down density, a regular grid
    u = +-(u_inner + k * spacing), refined to the local density peak of each column
  2 measure each column: its height profile gives the floor, the base top and the capital top; quality = number of
    opaque small splats in the shaft cylinder (dense = seen up close)
  3 the template of each row type (front / back) = the best column of that type over both wings
  4 every other column of that type: delete its splats inside the column cylinder (floor to capital top), insert the
    template's splats translated by the centre offset (no rotation, so the baked lighting stays the same down the row)
Report: per-column quality, template choice, splats removed and added (report.json) and a top-view figure.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from plyfile import PlyData, PlyElement
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import repair_merge as rm  # noqa: E402
import temple_frame as tf  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--report", default=None)
    ap.add_argument("--radius", type=float, default=0.085, help="template cylinder radius (units), shaft + base + capital")
    ap.add_argument("--clear-radius", type=float, default=0.11, help="cylinder cleared at each rebuilt column (wider, so no remnant survives)")
    ap.add_argument("--min-ratio", type=float, default=0.8, help="keep a column as captured if its quality >= this x template")
    a = ap.parse_args()
    ply = PlyData.read(a.ply)
    v = ply["vertex"].data
    s = rm.splats_from_raw(v)
    al = tf.to_aligned(s["xyz"])
    _, _, g = tf.level_frame()
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    h = al[:, 2] - g
    solid = (s["opacity"] > 0.5) & (s["scale"].max(1) < 0.02)
    shaft = solid & (h > 0.35) & (h < 0.75) & (np.abs(b[:, 0]) > 1.6) & (np.abs(b[:, 0]) < 3.95) & (b[:, 1] > -0.6) & (b[:, 1] < 0.7)
    # rows: peaks of the f histogram of shaft splats
    fh, fe = np.histogram(b[shaft, 1], np.arange(-0.6, 0.7, 0.01))
    fs = ndimage.gaussian_filter1d(fh.astype(float), 2)
    rows = [fe[i] + 0.005 for i in range(1, len(fs) - 1) if fs[i] >= fs[i - 1] and fs[i] >= fs[i + 1] and fs[i] > 0.2 * fs.max()]
    rows = sorted(rows, key=lambda r: -fs[int((r + 0.6) / 0.01)])[:2]
    rows = sorted(rows)                      # back (smaller f), front
    # columns along u: autocorrelation of the u histogram gives the spacing; the inner column comes from the peaks
    uh, ue = np.histogram(np.abs(b[shaft, 0]), np.arange(1.6, 3.95, 0.005))
    us = ndimage.gaussian_filter1d(uh.astype(float), 3)
    ac = np.correlate(us - us.mean(), us - us.mean(), "full")[len(us) - 1:]
    lag0 = int(0.25 / 0.005)
    spacing = (lag0 + int(np.argmax(ac[lag0:int(0.5 / 0.005)]))) * 0.005
    phase = np.argmax([us[np.clip(((np.arange(0, 6) * spacing + p) - 1.6) / 0.005, 0, len(us) - 1).astype(int)].sum()
                       for p in np.arange(1.6, 1.6 + spacing, 0.005)])
    u_inner = 1.6 + phase * 0.005
    cols = []
    for ri, fr in enumerate(rows):
        for side in (-1, 1):
            for k in range(8):
                uc = side * (u_inner + k * spacing)
                if abs(uc) > 3.85:
                    break
                near = solid & (np.abs(b[:, 0] - uc) < 0.1) & (np.abs(b[:, 1] - fr) < 0.1) & (h > 0.15) & (h < 0.95)
                c = np.array([uc, fr])
                if near.sum() > 15:   # column centre = peak of the smoothed top-down density in a 0.2-unit window
                    hd, ex, ey = np.histogram2d(b[near, 0], b[near, 1], bins=40, range=[[uc - 0.1, uc + 0.1], [fr - 0.1, fr + 0.1]])
                    hd = ndimage.gaussian_filter(hd, 3)
                    ix, iy = np.unravel_index(np.argmax(hd), hd.shape)
                    c = np.array([(ex[ix] + ex[ix + 1]) / 2, (ey[iy] + ey[iy + 1]) / 2])
                cyl = solid & (np.hypot(b[:, 0] - c[0], b[:, 1] - c[1]) < 0.06) & (h > 0.35) & (h < 0.75)
                cols.append({"row": "back" if ri == 0 else "front", "side": "left" if side < 0 else "right", "k": k,
                             "u": float(c[0]), "f": float(c[1]), "quality": int(cyl.sum())})
    # height span of a column (from the best one): floor -> capital top, where the profile ends / widens
    best_any = max(cols, key=lambda c: c["quality"])
    inner = (np.hypot(b[:, 0] - best_any["u"], b[:, 1] - best_any["f"]) < a.radius) & (s["opacity"] > 0.3)
    hh = np.histogram(h[inner], np.arange(-0.2, 1.4, 0.01))[0]
    wide = (np.hypot(b[:, 0] - best_any["u"], b[:, 1] - best_any["f"]) < 2.5 * a.radius) & (s["opacity"] > 0.3)
    hw = np.histogram(h[wide], np.arange(-0.2, 1.4, 0.01))[0]
    ratio = hw / np.maximum(hh, 1)
    # capital top: first height above the shaft middle where the wide ring holds > 4x the cylinder (entablature)
    hs = np.arange(-0.2, 1.4, 0.01)
    mid = int((0.55 + 0.2) / 0.01)
    top_i = next((i for i in range(mid, len(hs)) if ratio[i] > 4 and hh[i] > 0), len(hs) - 1)
    floor_i = int(np.argmax(hh[: mid] > 0.05 * hh.max()))
    h_lo, h_hi = float(hs[floor_i]) + 0.01, float(hs[top_i])
    out = np.ones(len(v), bool)
    add = []
    templates = {}
    for rt in ("back", "front"):
        tc = max((c for c in cols if c["row"] == rt), key=lambda c: c["quality"])
        templates[rt] = tc
        tsel = (np.hypot(b[:, 0] - tc["u"], b[:, 1] - tc["f"]) < a.radius) & (h >= h_lo) & (h <= h_hi)
        for c in cols:
            if c["row"] != rt or c is tc:
                c["action"] = "template" if c is tc else c.get("action")
                continue
            if c["quality"] >= a.min_ratio * tc["quality"]:
                c["action"] = "kept (well captured)"
                continue
            csel = (np.hypot(b[:, 0] - c["u"], b[:, 1] - c["f"]) < a.clear_radius) & (h >= h_lo) & (h <= h_hi)
            out &= ~csel
            d_al = (c["u"] - tc["u"]) * bf["u"] + (c["f"] - tc["f"]) * bf["f"]     # offset in the level frame
            A = np.array(json.load(open(ROOT / "05_cleaned/analysis/analysis_report.json"))["aligned_axes_rows_axis1_axis2_up"])
            d_colmap = A.T @ d_al
            new = v[tsel].copy()
            new["x"] = new["x"] + d_colmap[0]
            new["y"] = new["y"] + d_colmap[1]
            new["z"] = new["z"] + d_colmap[2]
            add.append(new)
            c["action"] = "rebuilt from %s %s %d" % (tc["side"], tc["row"], tc["k"])
            c["removed"], c["added"] = int(csel.sum()), int(tsel.sum())
    res = np.concatenate([v[out]] + add) if add else v[out]
    PlyData([PlyElement.describe(res, "vertex")], text=False, byte_order="<",
            comments=["column_instancing.py: weak colonnade columns rebuilt from the best column of their row",
                      "Render plain (not mip)"]).write(a.out)
    rep = {"rows_f": rows, "spacing_units": spacing, "u_inner": u_inner, "height_span_above_ground": [h_lo, h_hi],
           "radius": a.radius, "templates": templates, "columns": cols, "splats_in": int(len(v)), "splats_out": int(len(res))}
    if a.report:
        Path(a.report).mkdir(parents=True, exist_ok=True)
        (Path(a.report) / "columns.json").write_text(json.dumps(rep, indent=1))
    print(json.dumps({k: rep[k] for k in ("rows_f", "spacing_units", "u_inner", "height_span_above_ground", "splats_in", "splats_out")}, indent=1))
    for c in sorted(cols, key=lambda c: (c["row"], c["side"], c["k"])):
        print("%-5s %-5s k=%d u=%+.3f f=%+.3f quality=%5d  %s" % (c["row"], c["side"], c["k"], c["u"], c["f"], c["quality"], c.get("action")))


if __name__ == "__main__":
    main()
