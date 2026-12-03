#!/usr/bin/env python3
"""Read-only analysis of a Gaussian-splat .ply against its COLMAP reconstruction.

Re-run on every cleaned version, e.g.:
  tools/venv-analysis/bin/python -I -B scripts/analyse_splat.py 04_training/temple_master.ply \
      --colmap 03_colmap/sparse_with_colonnade_txt/0 --out 05_cleaned/analysis \
      --psnr 04_training/psnr_30000.csv

Nothing is modified. Outputs written to --out:
  hist_opacity.png, hist_max_scale.png, hist_aspect_ratio.png, hist_distance.png
  colonnade_vs_rest.png   (normalised distributions per region)
  scene_views.png         (top/side views: cameras, crop box, colonnade region, arch box)
  analysis_report.md, analysis_report.json

Conventions (3DGS / Brush .ply):
  opacity  = sigmoid(stored "opacity")
  scales   = exp(stored "scale_0..2")  (scene units)
  max_scale = largest axis; aspect = largest / smallest axis
  centre   = median of the COLMAP 3D points; distance = Euclidean distance to it
Aligned frame (for the bounding box, heights and regions):
  up   = normal of a plane fitted to the camera centres (camera walked on level ground),
         oriented to agree with the mean camera "up" vector
  axis1, axis2 = principal horizontal directions of the camera path; origin = centre
"""
import argparse
import csv
import json
import math
from pathlib import Path

import numpy as np
from plyfile import PlyData
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

OPACITY_CUTS = (0.02, 0.05)
SCALE_PCTS = (99.0, 99.9)
ASPECT_CUTS = (10.0, 20.0)
DIST_PCTS = (95.0, 99.0)


def load_splats(path):
    v = PlyData.read(str(path))["vertex"].data
    xyz = np.stack([v["x"], v["y"], v["z"]], 1).astype(np.float64)
    opacity = 1.0 / (1.0 + np.exp(-v["opacity"].astype(np.float64)))
    scales = np.exp(np.stack([v["scale_%d" % i] for i in range(3)], 1).astype(np.float64))
    return xyz, opacity, scales


def quat_to_R(w, x, y, z):
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def load_colmap_txt(model_dir):
    model_dir = Path(model_dir)
    pts = np.array([[float(t) for t in l.split()[1:4]] for l in open(model_dir / "points3D.txt")
                    if l.strip() and not l.startswith("#")])
    lines = [l for l in open(model_dir / "images.txt").read().splitlines() if l and not l.startswith("#")]
    names, centres, ups = [], [], []
    for a in lines[0::2]:
        f = a.split()
        R = quat_to_R(*map(float, f[1:5]))
        t = np.array(list(map(float, f[5:8])))
        names.append(f[9])
        centres.append(-R.T @ t)
        ups.append(-R.T @ np.array([0.0, 1.0, 0.0]))  # COLMAP camera y points down
    return pts, names, np.array(centres), np.array(ups)


def aligned_frame(points, centres, ups):
    centre = np.median(points, 0)
    mean_up = ups.mean(0)
    mean_up /= np.linalg.norm(mean_up)
    _, vecs = np.linalg.eigh(np.cov((centres - centres.mean(0)).T))
    up = vecs[:, 0] * np.sign(vecs[:, 0] @ mean_up)
    rel = centres - centre
    horiz = rel - np.outer(rel @ up, up)
    _, hv = np.linalg.eigh(np.cov(horiz.T))
    e1 = hv[:, -1] - up * (hv[:, -1] @ up)
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(up, e1)
    A = np.stack([e1, e2, up])
    tilt = math.degrees(math.acos(float(np.clip(up @ mean_up, -1, 1))))
    return centre, A, tilt


def mode_height(h, lo=None, hi=None, bin_w=0.05):
    sel = h
    if lo is not None:
        sel = sel[sel >= lo]
    if hi is not None:
        sel = sel[sel <= hi]
    hist, edges = np.histogram(sel, bins=np.arange(sel.min(), sel.max() + bin_w, bin_w))
    i = int(np.argmax(hist))
    return float(edges[i] + bin_w / 2)


def top_edge(h, frac=0.05, bin_w=0.05):
    """Highest height bin whose count is >= frac x the peak bin count (top of the dense structure)."""
    hist, edges = np.histogram(h, bins=np.arange(h.min(), h.max() + bin_w, bin_w))
    ok = np.nonzero(hist >= frac * hist.max())[0]
    return float(edges[ok[-1]] + bin_w)


def pct(mask):
    n = int(mask.sum())
    return n, 100.0 * n / mask.size if mask.size else float("nan")


def region_stats(mask, opacity, max_scale, aspect, dist, thr, elong=None):
    s = {"splats": int(mask.sum())}
    if not mask.any():
        return s
    o, m, a, d = opacity[mask], max_scale[mask], aspect[mask], dist[mask]
    s["median_opacity"] = float(np.median(o))
    for c in OPACITY_CUTS:
        s["opacity_lt_%g_pct" % c] = 100.0 * float((o < c).mean())
    s["median_max_scale"] = float(np.median(m))
    for p in SCALE_PCTS:
        s["max_scale_gt_p%g_pct" % p] = 100.0 * float((m > thr["max_scale_p%g" % p]).mean())
    s["median_aspect"] = float(np.median(a))
    for c in ASPECT_CUTS:
        s["aspect_gt_%g_pct" % c] = 100.0 * float((a > c).mean())
    s["median_distance"] = float(np.median(d))
    for p in DIST_PCTS:
        s["distance_gt_p%g_pct" % p] = 100.0 * float((d > thr["distance_p%g" % p]).mean())
    if elong is not None:
        e = elong[mask]
        s["median_elongation"] = float(np.median(e))
        for c in ASPECT_CUTS:
            s["elongation_gt_%g_pct" % c] = 100.0 * float((e > c).mean())
    return s


def hist_plot(path, data, title, xlabel, cuts, log_x=False, bins=200, xlim=None):
    fig, ax = plt.subplots(figsize=(10, 5))
    d = data[np.isfinite(data)]
    if log_x:
        lo, hi = np.percentile(d, 0.01), d.max()
        b = np.logspace(math.log10(max(lo, 1e-12)), math.log10(hi), bins)
        ax.set_xscale("log")
    else:
        b = bins
    ax.hist(d, bins=b, color="#4a6fa5")
    ax.set_yscale("log")
    for label, x, colour in cuts:
        ax.axvline(x, color=colour, ls="--", lw=1.2, label="%s = %s" % (label, ("%.4g" % x)))
    if xlim:
        ax.set_xlim(*xlim)
    ax.set_title(title)
    ax.set_xlabel(xlabel)
    ax.set_ylabel("splats (log)")
    ax.legend(fontsize=8)
    ax.grid(alpha=0.3)
    fig.tight_layout()
    fig.savefig(path, dpi=110)
    plt.close(fig)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("ply")
    ap.add_argument("--colmap", required=True, help="COLMAP model directory in TXT format")
    ap.add_argument("--out", required=True)
    ap.add_argument("--psnr", help="per-image PSNR csv (image,psnr_db) from eval_psnr.py")
    ap.add_argument("--colonnade-prefix", default="col_")
    ap.add_argument("--colonnade-margin", type=float, default=1.0,
                    help="horizontal margin (scene units) around the colonnade camera positions")
    ap.add_argument("--band-below", type=float, default=0.3, help="regions start this far below ground")
    ap.add_argument("--colonnade-band-above", type=float, default=2.0, help="colonnade region height above ground")
    ap.add_argument("--arch-box", default="-0.9,2.1,-1.8,0.7",
                    help="axis1min,axis1max,axis2min,axis2max of the arch block in the aligned frame")
    a = ap.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    xyz, opacity, scales = load_splats(a.ply)
    N = len(xyz)
    pts, names, cams, ups = load_colmap_txt(a.colmap)
    centre, A, tilt = aligned_frame(pts, cams, ups)
    sp = (xyz - centre) @ A.T  # splats in aligned frame
    pp = (pts - centre) @ A.T  # COLMAP points
    cp = (cams - centre) @ A.T  # camera centres

    max_scale = scales.max(1)
    aspect = max_scale / np.maximum(scales.min(1), 1e-30)
    # Extra (not one of the requested four): elongation = largest / middle axis. Splats that are
    # flat discs have a huge largest/smallest ratio but elongation ~1; true needles have high elongation.
    elong = max_scale / np.maximum(np.median(scales, 1), 1e-30)
    dist = np.linalg.norm(xyz - centre, axis=1)
    thr = {"max_scale_p%g" % p: float(np.percentile(max_scale, p)) for p in SCALE_PCTS}
    thr.update({"distance_p%g" % p: float(np.percentile(dist, p)) for p in DIST_PCTS})

    cuts = {}
    for c in OPACITY_CUTS:
        cuts["opacity < %g" % c] = pct(opacity < c)
    for p in SCALE_PCTS:
        cuts["max scale > p%g (%.4g units)" % (p, thr["max_scale_p%g" % p])] = pct(max_scale > thr["max_scale_p%g" % p])
    for c in ASPECT_CUTS:
        cuts["aspect ratio > %g" % c] = pct(aspect > c)
    for p in DIST_PCTS:
        cuts["distance > p%g (%.4g units)" % (p, thr["distance_p%g" % p])] = pct(dist > thr["distance_p%g" % p])
    extra_cuts = {"elongation (largest/middle) > %g" % c: pct(elong > c) for c in ASPECT_CUTS}
    flat_frac = 100.0 * float((np.sort(scales, 1)[:, 0] < 0.1 * np.median(scales, 1)).mean())

    # Ground, arch and scale cues (from COLMAP points, aligned frame)
    footprint = (cp[:, 0].min() <= pp[:, 0]) & (pp[:, 0] <= cp[:, 0].max()) & \
                (cp[:, 1].min() <= pp[:, 1]) & (pp[:, 1] <= cp[:, 1].max())
    cam_h = float(np.median(cp[:, 2]))
    ground = mode_height(pp[footprint, 2], hi=cam_h)
    ab = [float(x) for x in a.arch_box.split(",")]
    in_arch = (ab[0] <= pp[:, 0]) & (pp[:, 0] <= ab[1]) & (ab[2] <= pp[:, 1]) & (pp[:, 1] <= ab[3]) & (pp[:, 2] > ground)
    arch_top = top_edge(pp[in_arch, 2])
    arch_height = arch_top - ground
    eye_height = cam_h - ground

    # Regions for the colonnade comparison
    col = np.array([n.startswith(a.colonnade_prefix) for n in names])
    cmin, cmax = cp[col, :2].min(0) - a.colonnade_margin, cp[col, :2].max(0) + a.colonnade_margin
    band_lo = ground - a.band_below
    in_col = (sp[:, 0] >= cmin[0]) & (sp[:, 0] <= cmax[0]) & (sp[:, 1] >= cmin[1]) & (sp[:, 1] <= cmax[1]) & \
             (sp[:, 2] >= band_lo) & (sp[:, 2] <= ground + a.colonnade_band_above)
    bmin, bmax = cp[:, :2].min(0), cp[:, :2].max(0)
    in_core = (sp[:, 0] >= bmin[0]) & (sp[:, 0] <= bmax[0]) & (sp[:, 1] >= bmin[1]) & (sp[:, 1] <= bmax[1]) & \
              (sp[:, 2] >= band_lo) & (sp[:, 2] <= arch_top + 0.5) & ~in_col
    regions = {
        "colonnade region": in_col,
        "rest of scene (all non-colonnade)": ~in_col,
        "  of which building core (inside camera footprint)": in_core,
        "  of which outside core (far field: trees, sky, background)": ~in_col & ~in_core,
    }
    reg_stats = {k: region_stats(m, opacity, max_scale, aspect, dist, thr, elong) for k, m in regions.items()}

    # Histograms
    hist_plot(out / "hist_opacity.png", opacity, "Opacity (sigmoid) - %d splats" % N, "opacity",
              [("cut", 0.02, "red"), ("cut", 0.05, "orange")], bins=100)
    hist_plot(out / "hist_max_scale.png", max_scale, "Largest scale axis (exp) - scene units", "largest axis (scene units, log)",
              [("p99", thr["max_scale_p99"], "orange"), ("p99.9", thr["max_scale_p99.9"], "red")], log_x=True)
    hist_plot(out / "hist_aspect_ratio.png", aspect, "Aspect ratio (largest / smallest axis)", "aspect ratio (log)",
              [("cut", 10.0, "orange"), ("cut", 20.0, "red")], log_x=True)
    hist_plot(out / "hist_elongation_extra.png", elong, "EXTRA: elongation (largest / middle axis) - needle indicator",
              "elongation (log)", [("cut", 10.0, "orange"), ("cut", 20.0, "red")], log_x=True)
    hist_plot(out / "hist_distance.png", dist, "Distance from scene centre (median COLMAP point)", "distance (scene units, log)",
              [("p95", thr["distance_p95"], "orange"), ("p99", thr["distance_p99"], "red")], log_x=True)

    # Colonnade vs rest (normalised)
    fig, axs = plt.subplots(2, 2, figsize=(14, 9))
    series = [("opacity", opacity, False, (0, 1)), ("largest scale axis", max_scale, True, None),
              ("aspect ratio", aspect, True, None), ("distance from centre", dist, True, None)]
    groups = [("colonnade", in_col, "#d1495b"), ("building core", in_core, "#2e86ab"), ("far field", ~in_col & ~in_core, "#888888")]
    for ax, (title, data, logx, rng) in zip(axs.flat, series):
        if logx:
            b = np.logspace(math.log10(max(np.percentile(data, 0.01), 1e-12)), math.log10(data.max()), 120)
            ax.set_xscale("log")
        else:
            b = np.linspace(rng[0], rng[1], 101)
        for label, m, colour in groups:
            ax.hist(data[m], bins=b, density=True, histtype="step", lw=1.5, color=colour, label="%s (%d)" % (label, m.sum()))
        ax.set_title(title)
        ax.grid(alpha=0.3)
        ax.legend(fontsize=8)
    fig.suptitle("Normalised distributions by region")
    fig.tight_layout()
    fig.savefig(out / "colonnade_vs_rest.png", dpi=100)
    plt.close(fig)

    # Scene views
    rng = np.random.default_rng(0)
    sel = rng.choice(N, min(N, 120000), replace=False)
    fig, axs = plt.subplots(1, 2, figsize=(20, 8))
    ax = axs[0]
    ax.scatter(sp[sel, 0], sp[sel, 1], s=0.2, c=np.clip(sp[sel, 2] - ground, -0.5, 4), cmap="viridis", alpha=0.5)
    ax.plot(cp[:, 0], cp[:, 1], "r.", ms=2, label="cameras")
    ax.plot(cp[col, 0], cp[col, 1], "m.", ms=4, label="colonnade cameras")
    ax.add_patch(plt.Rectangle(bmin, *(bmax - bmin), fill=False, ec="red", lw=1.5, label="camera bounding box"))
    ax.add_patch(plt.Rectangle(cmin, *(cmax - cmin), fill=False, ec="magenta", lw=1.5, label="colonnade region"))
    ax.add_patch(plt.Rectangle((ab[0], ab[2]), ab[1] - ab[0], ab[3] - ab[2], fill=False, ec="orange", lw=1.5, label="arch box"))
    lim = max(abs(bmin).max(), abs(bmax).max()) * 2.5
    ax.set_xlim(-lim, lim); ax.set_ylim(-lim, lim); ax.set_aspect("equal"); ax.grid(alpha=0.3)
    ax.set_xlabel("axis1"); ax.set_ylabel("axis2"); ax.set_title("Top view (splats, colour = height above ground)")
    ax.legend(fontsize=8, loc="upper right")
    ax = axs[1]
    ax.scatter(sp[sel, 0], sp[sel, 2] - ground, s=0.2, c="k", alpha=0.15)
    ax.plot(cp[:, 0], cp[:, 2] - ground, "r.", ms=2)
    ax.axhline(0, color="brown", lw=1, label="ground (0)")
    ax.axhline(arch_height, color="orange", lw=1, ls="--", label="arch top (%.2f)" % arch_height)
    ax.set_xlim(-lim, lim); ax.set_ylim(-1, max(6, arch_height * 2)); ax.set_aspect("equal"); ax.grid(alpha=0.3)
    ax.set_xlabel("axis1"); ax.set_ylabel("height above ground"); ax.set_title("Side view")
    ax.legend(fontsize=8)
    fig.tight_layout()
    fig.savefig(out / "scene_views.png", dpi=90)
    plt.close(fig)

    # PSNR
    psnr = None
    if a.psnr:
        rows = [(r["image"], float(r["psnr_db"])) for r in csv.DictReader(open(a.psnr))]
        vals = np.array([p for _, p in rows])
        psnr = {"images": len(rows), "mean_db": float(vals.mean()), "median_db": float(np.median(vals)),
                "worst5": sorted(rows, key=lambda t: t[1])[:5]}

    report = {
        "ply": str(a.ply), "colmap": str(a.colmap), "splats": N,
        "centre_colmap_coords": centre.tolist(),
        "aligned_axes_rows_axis1_axis2_up": A.tolist(), "up_tilt_vs_mean_camera_up_deg": tilt,
        "thresholds": thr,
        "cutoffs": {k: {"count": v[0], "pct": v[1]} for k, v in cuts.items()},
        "extra_cutoffs": {k: {"count": v[0], "pct": v[1]} for k, v in extra_cuts.items()},
        "flat_disc_pct_smallest_lt_0.1x_middle": flat_frac,
        "summary": {"opacity_median": float(np.median(opacity)), "max_scale_median": float(np.median(max_scale)),
                    "aspect_median": float(np.median(aspect)), "distance_median": float(np.median(dist))},
        "camera_bbox_aligned": {"min": cp.min(0).tolist(), "max": cp.max(0).tolist(), "size": np.ptp(cp, 0).tolist()},
        "camera_bbox_colmap": {"min": cams.min(0).tolist(), "max": cams.max(0).tolist()},
        "ground_height_aligned": ground, "arch_top_aligned": arch_top, "arch_height_units": arch_height,
        "median_camera_height_above_ground_units": eye_height,
        "colonnade_region_aligned": {"axis1": [float(cmin[0]), float(cmax[0])], "axis2": [float(cmin[1]), float(cmax[1])],
                                     "height_above_ground": [-a.band_below, a.colonnade_band_above]},
        "regions": reg_stats, "psnr": psnr,
    }
    (out / "analysis_report.json").write_text(json.dumps(report, indent=2))

    L = ["# Splat analysis: %s" % a.ply, "",
         "COLMAP model: `%s`. Splats: **%d**." % (a.colmap, N), "",
         "## Distributions", "",
         "| | median | p99 | p99.9 |", "|---|---|---|---|",
         "| opacity | %.3f | %.3f | %.3f |" % (np.median(opacity), np.percentile(opacity, 99), np.percentile(opacity, 99.9)),
         "| largest scale (units) | %.4g | %.4g | %.4g |" % (np.median(max_scale), thr["max_scale_p99"], thr["max_scale_p99.9"]),
         "| aspect ratio | %.2f | %.1f | %.1f |" % (np.median(aspect), np.percentile(aspect, 99), np.percentile(aspect, 99.9)),
         "| distance from centre (units) | %.3f | %.2f | %.2f |" % (np.median(dist), thr["distance_p99"], np.percentile(dist, 99.9)),
         "", "## Candidate cut-offs (splats beyond each)", "", "| cut-off | count | % |", "|---|---|---|"]
    L += ["| %s | %d | %.2f%% |" % (k, v[0], v[1]) for k, v in cuts.items()]
    L += ["", "Extra (not requested): %.1f%% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why "
          "largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:" % flat_frac, "",
          "| extra cut-off | count | % |", "|---|---|---|"]
    L += ["| %s | %d | %.2f%% |" % (k, v[0], v[1]) for k, v in extra_cuts.items()]
    L += ["", "Median elongation %.2f, p99 %.1f, p99.9 %.1f." % (np.median(elong), np.percentile(elong, 99), np.percentile(elong, 99.9))]
    L += ["", "## Scene frame and size (aligned frame, scene units)", "",
          "Up = camera-path plane normal (%.1f deg from mean camera up). Centre = median COLMAP point %s (COLMAP coords)." % (tilt, np.round(centre, 3).tolist()),
          "", "| | axis1 | axis2 | up |", "|---|---|---|---|",
          "| camera min | %.2f | %.2f | %.2f |" % tuple(cp.min(0)), "| camera max | %.2f | %.2f | %.2f |" % tuple(cp.max(0)),
          "| camera extent | %.2f | %.2f | %.2f |" % tuple(np.ptp(cp, 0)), "",
          "Ground level: %.2f. Arch top: %.2f. **Arch height: %.2f units.** Median camera height above ground: %.2f units." % (
              ground, arch_top, arch_height, eye_height), "",
          "## Colonnade vs rest", "",
          "Colonnade region: axis1 %.2f..%.2f, axis2 %.2f..%.2f, height %.1f..%.1f above ground (colonnade camera box +- %.1f)." % (
              cmin[0], cmax[0], cmin[1], cmax[1], -a.band_below, a.colonnade_band_above, a.colonnade_margin), "",
          "| region | splats | opacity<0.02 | opacity<0.05 | scale>p99 | scale>p99.9 | aspect>10 | aspect>20 | dist>p95 | dist>p99 | elong>10 (extra) | elong>20 (extra) | median opacity | median scale | median aspect |",
          "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|"]
    for k, s in reg_stats.items():
        if s["splats"] == 0:
            continue
        L.append("| %s | %d | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.2f%% | %.3f | %.4g | %.2f |" % (
            k.strip(), s["splats"], s["opacity_lt_0.02_pct"], s["opacity_lt_0.05_pct"], s["max_scale_gt_p99_pct"],
            s["max_scale_gt_p99.9_pct"], s["aspect_gt_10_pct"], s["aspect_gt_20_pct"], s["distance_gt_p95_pct"],
            s["distance_gt_p99_pct"], s["elongation_gt_10_pct"], s["elongation_gt_20_pct"],
            s["median_opacity"], s["median_max_scale"], s["median_aspect"]))
    if psnr:
        L += ["", "## Held-out PSNR", "", "Images: %d. Mean %.2f dB, median %.2f dB." % (psnr["images"], psnr["mean_db"], psnr["median_db"]),
              "", "Worst 5: " + ", ".join("%s %.2f dB" % t for t in psnr["worst5"])]
    (out / "analysis_report.md").write_text("\n".join(L) + "\n")
    print("\n".join(L))


if __name__ == "__main__":
    main()
