#!/usr/bin/env python3
"""Stage B0: automatic region cut of v06 -> v08 (reads v06, writes a NEW file, no manual edits).

  python region_cut.py --src 05_cleaned/temple_v06_croptop.ply --out 05_cleaned/temple_v08_region.ply \
      --work 05_cleaned/region_v08 [--margin 0.10] [--top 2.0]

Building region (building frame u, f from 05_cleaned/diagnostic/building_frame.npz, rotated ~9.7 deg from the
level-frame axes; fitted to v06's solid splats: opacity > 0.5, largest axis <= 0.1, inside the old footprint box):
  arch box  u, f = 0.5/99.5 percentiles of the tall splats (height > 0.75, the arch block above the wing roofs),
            front edge extended to the 99.5th percentile of the low stage-front splats (steps, railings) in front of it
  wing box  u = 0.2/99.8 percentiles of all wall-band splats (wing ends), f = 0.5/99.5 percentiles of the wing-band
            splats (0.3 above ground to 0.6) beyond the arch block
  each box grown by --margin on every side; height from the crop-box bottom up to --top (2.0).
Ground layer (floor_masks.ground_surface built from v06, as in the v07b repair, but across the whole crop box):
  -0.05 <= h - S <= +0.06, surface no higher than ground + 0.35 (paving and steps, not roofs), outside small object
  clusters (<= 60 cells: bin, bike rack, bush, benches, people; larger clusters are steps), DC colour saturation <= 0.2
  (keeps grey and shadowed paving, drops green benches and the maroon bush).
Large splats (largest axis > 0.25) whose extent overlaps the region (centre within region grown by 1 x largest axis)
are kept: they tint the building (see supersplat_worklist.md).
v08 = v06 splats inside (region OR ground layer), in v06's row order. Header: no SplatRenderMode (render plain).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from plyfile import PlyData, PlyElement
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import repair_merge as rm  # noqa: E402
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402

OBJ_ABOVE, OBJ_MASS = 0.05, 2.0  # object = opacity mass > 2 more than 0.05 above the surface (steps rise ~0.017 each)
OBJ_MAX_CELLS = 60  # object clusters up to ~11 m2 (bin+rack, bench row, bush, people); larger = steps
LARGE_GROW = 1.0  # large splats (> 0.25) kept if their centre is within the region grown by 1 x their largest axis


def fit_region(s, al, b, ground, margin, top, bottom):
    fp = tf.in_footprint(al)
    solid = fp & (s["opacity"] > 0.5) & (s["scale"].max(1) <= 0.1) & (al[:, 2] <= top)
    tall = solid & (al[:, 2] > 0.75)
    au = np.percentile(b[tall, 0], [0.5, 99.5])
    af = np.percentile(b[tall, 1], [0.5, 99.5])
    stage = solid & (al[:, 2] > ground + 0.02) & (al[:, 2] < ground + 0.3) & (b[:, 0] > au[0]) & (b[:, 0] < au[1]) & \
        (b[:, 1] > af[1]) & (b[:, 1] < af[1] + 0.6)
    af_front = max(af[1], float(np.percentile(b[stage, 1], 99.5))) if stage.sum() > 50 else af[1]
    wallband = solid & (al[:, 2] > ground + 0.3)
    wu = np.percentile(b[wallband, 0], [0.2, 99.8])
    wing = wallband & (al[:, 2] < 0.6) & ((b[:, 0] < au[0] - 0.15) | (b[:, 0] > au[1] + 0.15))
    wf = np.percentile(b[wing, 1], [0.5, 99.5])
    boxes = {"arch": {"u": [au[0] - margin, au[1] + margin], "f": [af[0] - margin, af_front + margin]},
             "wings": {"u": [wu[0] - margin, wu[1] + margin], "f": [wf[0] - margin, wf[1] + margin]}}
    for v in boxes.values():
        v["h"] = [bottom, top]
        v["u"] = [round(float(x), 4) for x in v["u"]]
        v["f"] = [round(float(x), 4) for x in v["f"]]
    return boxes


def in_boxes(b, al, boxes, grow=0.0):
    m = np.zeros(len(b), bool)
    grow = np.broadcast_to(np.asarray(grow, float), (len(b),))
    for v in boxes.values():
        m |= (b[:, 0] >= v["u"][0] - grow) & (b[:, 0] <= v["u"][1] + grow) & (b[:, 1] >= v["f"][0] - grow) & \
             (b[:, 1] <= v["f"][1] + grow) & (al[:, 2] >= v["h"][0]) & (al[:, 2] <= v["h"][1])
    return m


def ground_layer(s, al, surf, ground, below=0.05, above=0.06, max_surface_h=0.35, max_sat=0.2):
    layer = fm.surface_layer(surf, al, (below, above), exclude_objects=True)
    low = fm.surface_at(surf, al) <= ground + max_surface_h
    dc = np.clip(0.5 + rs.SH_C0 * s["sh"][:, 0, :], 0, 1)
    return layer & low & ((dc.max(1) - dc.min(1)) <= max_sat)


def _components(cells_xy, cell, min_cells):
    """Connected components of occupied grid cells; returns list of index arrays into cells_xy rows."""
    ij = np.floor(cells_xy / cell).astype(int)
    ij0 = ij.min(0)
    ij -= ij0
    grid = np.zeros(ij.max(0) + 1, bool)
    grid[ij[:, 0], ij[:, 1]] = True
    lab, n = ndimage.label(grid, np.ones((3, 3), bool))
    pl = lab[ij[:, 0], ij[:, 1]]
    return [np.flatnonzero(pl == k) for k in range(1, n + 1) if len(np.unique(ij[pl == k], axis=0)) >= min_cells]


def fit_keep_boxes(s, al, b, ground, boxes, bottom, margin=0.04, surf=None):
    """Extra KEEP boxes (v08b): stone planters at the foot of the front steps, the low rear wall with the brick arch
    behind the arch block, and green hedges adjacent to the building region. All fitted to v06's splats."""
    main = in_boxes(b, al, boxes)
    h = al[:, 2] - ground
    solid = (s["opacity"] > 0.4) & (s["scale"].max(1) <= 0.1) & ~main
    arch = boxes["arch"]
    extra = {}
    # planters: compact standing clusters (peak > 0.10 above ground, footprint <= 0.4 x 0.4) in front of the steps
    cand = solid & (b[:, 1] > arch["f"][1] + 0.4) & (b[:, 1] < arch["f"][1] + 1.6) & (h > -0.2) & (h < 0.4)
    tall = cand & (h > 0.10)
    idx = np.flatnonzero(tall)
    k = 0
    for comp in _components(b[idx, :2], 0.05, 6):
        sel = idx[comp]
        u0, u1 = np.percentile(b[sel, 0], [1, 99])
        f0, f1 = np.percentile(b[sel, 1], [1, 99])
        if u1 - u0 > 0.4 or f1 - f0 > 0.4:
            continue  # hedge beds and kerbs, not planters
        k += 1
        extra["planter_%d" % k] = {"u": [u0 - margin, u1 + margin], "f": [f0 - margin, f1 + margin],
                                   "h": [bottom, float(np.percentile(al[sel, 2], 99.5)) + 0.05]}
    # rear wall with the brick arch: wall-top splats (0.1-0.6 above ground) behind the arch block
    wall = solid & (b[:, 1] < arch["f"][0]) & (b[:, 1] > arch["f"][0] - 1.3) & \
        (b[:, 0] > arch["u"][0] - 0.3) & (b[:, 0] < arch["u"][1] + 0.3) & (h > 0.1) & (h < 0.6)
    if wall.sum() > 200:
        extra["rear_wall"] = {"u": [float(np.percentile(b[wall, 0], 0.5)) - margin, float(np.percentile(b[wall, 0], 99.5)) + margin],
                              "f": [float(np.percentile(b[wall, 1], 0.5)) - margin, arch["f"][0]],
                              "h": [bottom, float(np.percentile(al[wall, 2], 99.5)) + 0.05]}
    # hedges: olive foliage (0 <= G-R <= 0.12, G-B >= 0.06: not the teal bin, the bright-green benches or the maroon
    # bush), standing on the ground (cluster peak >= 0.05 above the surface), within 2.1 of the building region
    # (reaches the hedge beds between the planters at the foot of the front steps)
    dc = np.clip(0.5 + rs.SH_C0 * s["sh"][:, 0, :], 0, 1)
    olive = (dc[:, 1] - dc[:, 0] >= 0.0) & (dc[:, 1] - dc[:, 0] <= 0.12) & (dc[:, 1] - dc[:, 2] >= 0.06)
    near = in_boxes(b, al, boxes, grow=2.1) & ~main
    hed = (s["opacity"] > 0.3) & (s["scale"].max(1) <= 0.1) & olive & near & (h > -0.25) & (h < 0.4)
    if surf is not None:
        dS = al[:, 2] - np.nan_to_num(fm.surface_at(surf, al), nan=-9)
    idx = np.flatnonzero(hed)
    k = 0
    for comp in _components(b[idx, :2], 0.05, 15):
        sel = idx[comp]
        if surf is not None and np.percentile(dS[sel], 95) < 0.05:
            continue  # flat green patch (lawn, moss), not a hedge
        k += 1
        extra["hedge_%d" % k] = {"u": [float(b[sel, 0].min()) - margin, float(b[sel, 0].max()) + margin],
                                 "f": [float(b[sel, 1].min()) - margin, float(b[sel, 1].max()) + margin],
                                 "h": [bottom, float(np.percentile(al[sel, 2], 99.5)) + 0.03]}
    for v in extra.values():
        v["u"] = [round(float(x), 4) for x in v["u"]]
        v["f"] = [round(float(x), 4) for x in v["f"]]
        v["h"] = [round(float(x), 4) for x in v["h"]]
    return extra


def load_frame(work=None):
    """Building frame + region boxes for other scripts (exclusion_mask.py, Unity transform)."""
    bf = np.load(tf.ROOT / "05_cleaned/diagnostic/building_frame.npz")
    reg = json.load(open(tf.ROOT / "05_cleaned/building_region.json"))
    return bf, reg


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--work", required=True)
    ap.add_argument("--margin", type=float, default=0.10)
    ap.add_argument("--top", type=float, default=2.0)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--keep-extras", action="store_true", help="v08b: add planter, rear-wall and hedge KEEP boxes")
    ap.add_argument("--region-json", default=str(tf.ROOT / "05_cleaned/building_region.json"))
    ap.add_argument("--label", default="v08")
    a = ap.parse_args()
    out, work = Path(a.out), Path(a.work)
    work.mkdir(parents=True, exist_ok=True)
    if out.exists() and not a.dry_run:
        raise SystemExit("refusing to overwrite %s" % out)
    ply = PlyData.read(a.src)
    v = ply["vertex"].data
    s = rm.splats_from_raw(v)
    al = tf.to_aligned(s["xyz"])
    _, _, ground = tf.level_frame()
    crop = json.load(open(tf.ROOT / "05_cleaned/crop_box.json"))
    bottom = float(crop["min_aligned"][2])
    bf = np.load(tf.ROOT / "05_cleaned/diagnostic/building_frame.npz")
    b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    boxes = fit_region(s, al, b, ground, a.margin, a.top, bottom)
    region = in_boxes(b, al, boxes)
    surf = fm.ground_surface(al, s, obj_above=OBJ_ABOVE, obj_mass=OBJ_MASS, obj_max_cells=OBJ_MAX_CELLS)
    extra = fit_keep_boxes(s, al, b, ground, boxes, bottom, surf=surf) if a.keep_extras else {}
    extra_m = in_boxes(b, al, extra) & ~region if extra else np.zeros(len(al), bool)
    region |= extra_m
    big = s["scale"].max(1) > 0.25
    large_overlap = big & ~region & in_boxes(b, al, boxes, grow=np.where(big, LARGE_GROW * s["scale"].max(1), 0.0))
    region |= large_overlap
    fm.save_surface(surf, work / "ground_surface_v06.npz")
    glayer = ground_layer(s, al, surf, ground) & ~region
    keep = region | glayer
    yaw = float(np.degrees(np.arctan2(bf["u"][1], bf["u"][0])))
    info = {"src": a.src, "out": str(out), "src_splats": int(len(v)),
            "building_frame": {"origin_level": bf["origin"].tolist(), "u_level": bf["u"].tolist(),
                               "f_level": bf["f"].tolist(), "yaw_vs_level_axis1_deg": yaw},
            "boxes_building_frame": boxes, "keep_boxes_building_frame": extra,
            "keep_box_splats": int(extra_m.sum()), "margin": a.margin, "top": a.top,
            "ground_layer_rule": "-0.05 <= h-S <= 0.06, S <= ground+0.35, not in an object cluster of <= %d cells, "
                                 "DC saturation <= 0.2" % OBJ_MAX_CELLS,
            "large_splat_rule": "largest axis > 0.25 kept if centre within region grown by %.1f x largest axis" % LARGE_GROW,
            "region_splats": int(region.sum()), "large_overlap_splats": int(large_overlap.sum()), "ground_layer_splats": int(glayer.sum()),
            "kept_splats": int(keep.sum()), "dropped": int((~keep).sum())}
    print(json.dumps({k: v_ for k, v_ in info.items() if k != "boxes_building_frame"}, indent=1))
    print(json.dumps(boxes, indent=1))
    np.savez_compressed(work / "selection.npz", region=region, ground=glayer, keep=keep, extra=extra_m)
    print(json.dumps(extra, indent=1))
    if a.dry_run:
        return
    Path(a.region_json).write_text(json.dumps(
        {"description": "Building-aligned region (building frame: u along the building, f towards the front, h = level-"
                        "frame height). point_building = [(p_level - origin)[:2] @ u[:2], (p_level - origin)[:2] @ "
                        "f[:2], p_level_z]. Region = union of boxes (h in level-frame height).",
         **info}, indent=2))
    new = v[keep]
    PlyData([PlyElement.describe(new, "vertex")], text=False, byte_order="<",
            comments=["temple %s: v06 cut to building region + ground layer (scripts/region_cut.py)" % a.label,
                      "Render plain (not mip): trained without mip filter"]).write(str(out))
    Path(str(out) + ".pass.json").write_text(json.dumps(info, indent=2))
    print("wrote %s: %d splats" % (out, len(new)))


if __name__ == "__main__":
    main()
