#!/usr/bin/env python3
"""Cleaning passes for a Gaussian-splat .ply. Each pass reads one file and writes a NEW file.

  python clean_splat.py crop     --in A.ply --out B.ply --frame analysis_report.json --box-json crop_box.json
                                 [--cam-margin 1.5 --below 0.25 --top-opacity 0.2 --top-pct 99.5 --top-margin 0.5]
  python clean_splat.py opacity  --in A.ply --out B.ply [--min 0.02]
  python clean_splat.py scale    --in A.ply --out B.ply [--max 1.0 --info 0.5]
  python clean_splat.py needles  --in A.ply --out B.ply [--max-elong 100]     (largest / middle axis)
  python clean_splat.py isolated --in A.ply --out B.ply [--k 16 --std 3]      (statistical outlier removal)

Conventions: opacity = sigmoid(stored), scales = exp(stored). The level frame (centre, axes) comes from
analyse_splat.py's analysis_report.json: aligned = (xyz - centre) @ A.T with rows axis1, axis2, up.
Every property, the property order and the header comments are preserved. A JSON summary is written
next to the output (<out>.pass.json) and printed.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from plyfile import PlyData, PlyElement


def read(path):
    p = PlyData.read(str(path))
    return p, p["vertex"].data


def write(src, data, path):
    out = PlyData([PlyElement.describe(data, "vertex")], text=False, byte_order="<",
                  comments=list(src.comments), obj_info=list(src.obj_info))
    out.write(str(path))


def splat_values(v):
    xyz = np.stack([v["x"], v["y"], v["z"]], 1).astype(np.float64)
    opac = 1.0 / (1.0 + np.exp(-v["opacity"].astype(np.float64)))
    scales = np.exp(np.stack([v["scale_%d" % i] for i in range(3)], 1).astype(np.float64))
    return xyz, opac, scales


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("pass_name", choices=["crop", "croptop", "opacity", "scale", "needles", "isolated"])
    ap.add_argument("--top", type=float, help="croptop: new top height in the level frame (box from --box-json)")
    ap.add_argument("--box-out", help="croptop: where to write the updated crop box (defaults to --box-json)")
    ap.add_argument("--in", dest="inp", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--frame", help="analysis_report.json with centre/axes/camera bbox/ground (crop)")
    ap.add_argument("--box-json", help="where to save the crop box (crop)")
    ap.add_argument("--cam-margin", type=float, default=1.5)
    ap.add_argument("--below", type=float, default=0.25)
    ap.add_argument("--top-opacity", type=float, default=0.2)
    ap.add_argument("--top-pct", type=float, default=99.5)
    ap.add_argument("--top-margin", type=float, default=0.5)
    ap.add_argument("--min", type=float, default=0.02)
    ap.add_argument("--max", type=float, default=1.0)
    ap.add_argument("--info", type=float, default=0.5)
    ap.add_argument("--max-elong", type=float, default=100.0)
    ap.add_argument("--k", type=int, default=16)
    ap.add_argument("--std", type=float, default=3.0)
    a = ap.parse_args()
    if Path(a.out).resolve() == Path(a.inp).resolve():
        raise SystemExit("refusing to overwrite the input")
    if Path(a.out).exists():
        raise SystemExit("output exists, refusing to overwrite: %s" % a.out)

    src, v = read(a.inp)
    xyz, opac, scales = splat_values(v)
    n = len(v)
    info = {"pass": a.pass_name, "input": a.inp, "output": a.out, "splats_in": n}

    if a.pass_name == "crop":
        fr = json.load(open(a.frame))
        centre = np.array(fr["centre_colmap_coords"])
        A = np.array(fr["aligned_axes_rows_axis1_axis2_up"])
        al = (xyz - centre) @ A.T
        cmin = np.array(fr["camera_bbox_aligned"]["min"])
        cmax = np.array(fr["camera_bbox_aligned"]["max"])
        ground = float(fr["ground_height_aligned"])
        lo = [cmin[0] - a.cam_margin, cmin[1] - a.cam_margin, ground - a.below]
        hi1 = [cmax[0] + a.cam_margin, cmax[1] + a.cam_margin]
        horiz = (al[:, 0] >= lo[0]) & (al[:, 0] <= hi1[0]) & (al[:, 1] >= lo[1]) & (al[:, 1] <= hi1[1])
        top_sel = horiz & (opac > a.top_opacity)
        highest = float(np.percentile(al[top_sel, 2], a.top_pct))
        top = highest + a.top_margin
        keep = horiz & (al[:, 2] >= lo[2]) & (al[:, 2] <= top)
        bounds_min = np.array([lo[0], lo[1], lo[2]])
        bounds_max = np.array([hi1[0], hi1[1], top])
        corners_al = np.array([[x, y, z] for x in (bounds_min[0], bounds_max[0])
                               for y in (bounds_min[1], bounds_max[1]) for z in (bounds_min[2], bounds_max[2])])
        corners_colmap = corners_al @ A + centre
        box = {
            "description": "Play-area crop box in the level (gravity-aligned) frame of the temple COLMAP model. "
                           "aligned = (p_colmap - centre) @ axes.T ; p_colmap = aligned @ axes + centre. "
                           "Rows of axes: axis1, axis2, up (unit vectors in COLMAP coordinates). Scene units = COLMAP units.",
            "colmap_model": fr.get("colmap"),
            "centre_colmap": centre.tolist(),
            "axes_rows_axis1_axis2_up_colmap": A.tolist(),
            "min_aligned": bounds_min.tolist(),
            "max_aligned": bounds_max.tolist(),
            "size_aligned": (bounds_max - bounds_min).tolist(),
            "ground_aligned": ground,
            "top_rule": "99.5th pct height of splats with opacity > %.2f inside the horizontal box (%.4f) + %.2f" % (
                a.top_opacity, highest, a.top_margin),
            "horizontal_rule": "camera bounding box expanded by %.2f units on every side" % a.cam_margin,
            "bottom_rule": "ground %.4f - %.2f" % (ground, a.below),
            "corners_colmap": corners_colmap.tolist(),
            "arch_top_aligned_from_colmap_points": fr.get("arch_top_aligned"),
        }
        Path(a.box_json).write_text(json.dumps(box, indent=2))
        info.update({"highest_point_p%.1f" % a.top_pct: highest, "top_used": top, "box_min": bounds_min.tolist(),
                     "box_max": bounds_max.tolist(), "outside_horizontal": int((~horiz).sum()),
                     "below_bottom": int((horiz & (al[:, 2] < lo[2])).sum()),
                     "above_top": int((horiz & (al[:, 2] > top)).sum())})
    elif a.pass_name == "croptop":
        box = json.load(open(a.box_json))
        centre = np.array(box["centre_colmap"])
        A = np.array(box["axes_rows_axis1_axis2_up_colmap"])
        al = (xyz - centre) @ A.T
        bmin = np.array(box["min_aligned"], dtype=float)
        bmax = np.array(box["max_aligned"], dtype=float)
        old_top = float(bmax[2])
        bmax[2] = a.top
        keep = np.all((al >= bmin) & (al <= bmax), axis=1)
        corners_al = np.array([[x, y, z] for x in (bmin[0], bmax[0]) for y in (bmin[1], bmax[1]) for z in (bmin[2], bmax[2])])
        box.update({"max_aligned": bmax.tolist(), "size_aligned": (bmax - bmin).tolist(),
                    "corners_colmap": (corners_al @ A + centre).tolist(),
                    "top_rule": "fixed top %.4f (arch top + ~0.5); previous top %.4f came from the 99.5th-percentile rule "
                                "and was set by tree canopies" % (a.top, old_top)})
        Path(a.box_out or a.box_json).write_text(json.dumps(box, indent=2))
        info.update({"rule": "crop top to %.4f (was %.4f), same horizontal box and bottom" % (a.top, old_top),
                     "outside_box_total": int((~keep).sum()), "above_new_top": int((al[:, 2] > a.top).sum())})
    elif a.pass_name == "opacity":
        keep = opac >= a.min
        info["rule"] = "remove opacity < %g" % a.min
    elif a.pass_name == "scale":
        mx = scales.max(1)
        keep = mx <= a.max
        info["rule"] = "remove largest axis > %g units" % a.max
        info["info_above_%g_not_removed" % a.info] = int(((mx > a.info) & (mx <= a.max)).sum())
        info["info_above_%g_total" % a.info] = int((mx > a.info).sum())
    elif a.pass_name == "needles":
        srt = np.sort(scales, 1)
        elong = srt[:, 2] / np.maximum(srt[:, 1], 1e-30)
        keep = elong <= a.max_elong
        info["rule"] = "remove largest/middle axis > %g" % a.max_elong
    elif a.pass_name == "isolated":
        from scipy.spatial import cKDTree
        tree = cKDTree(xyz)
        d, _ = tree.query(xyz, k=a.k + 1, workers=-1)  # first neighbour is the point itself
        md = d[:, 1:].mean(1)
        thr = md.mean() + a.std * md.std()
        keep = md <= thr
        info.update({"rule": "SOR k=%d, remove mean neighbour distance > mean + %g std" % (a.k, a.std),
                     "mean_nn_dist": float(md.mean()), "std_nn_dist": float(md.std()), "threshold": float(thr)})

    removed = int((~keep).sum())
    info.update({"removed": removed, "removed_pct": 100.0 * removed / n, "splats_out": int(keep.sum())})
    write(src, v[keep], a.out)
    info["output_bytes"] = Path(a.out).stat().st_size
    Path(str(a.out) + ".pass.json").write_text(json.dumps(info, indent=2))
    print(json.dumps(info, indent=2))


if __name__ == "__main__":
    main()
