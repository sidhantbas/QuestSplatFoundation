#!/usr/bin/env python3
"""Ground height grid in Unity metres (for placing playground assets on the real ground).
  python ground_height_grid.py --transform temple_transform.json --surface ground_surface_v06.npz --out ground_height.json
Samples the v06 ground map (median-filtered low envelope) every --step metres over +-45 m around the arch, in Unity
coordinates (X right, Z towards the plaza). Cells with no ground data take the nearest known cell (flagged in 'known').
Builder use: height(x, z) = bilinear sample of heights[row][col], row = (z - z0) / step, col = (x - x0) / step."""
import argparse, json, sys
from pathlib import Path
import numpy as np
from scipy import ndimage
sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm
ap = argparse.ArgumentParser(); ap.add_argument("--transform", required=True); ap.add_argument("--surface", required=True)
ap.add_argument("--out", required=True); ap.add_argument("--step", type=float, default=1.0); ap.add_argument("--half", type=float, default=45.0)
a = ap.parse_args()
T = json.load(open(a.transform)); k = T["metres_per_unit"]; y0 = T["y0_plaza_level_aligned"]
bf = T["building_frame"]; o = np.array(bf["origin_level"]); u = np.array(bf["u_level"]); f = np.array(bf["f_level"])
surf = fm.load_surface(a.surface)
xs = np.arange(-a.half, a.half + 1e-6, a.step); zs = xs.copy()
X, Z = np.meshgrid(xs, zs)                       # rows = z, cols = x
al = o[None, :2] + (X.ravel() / k)[:, None] * u[None, :2] + (Z.ravel() / k)[:, None] * f[None, :2]
S = fm.surface_at(surf, np.c_[al, np.zeros(len(al))]).reshape(X.shape)
H = k * (S - y0)
# outside the building (region boxes) the plaza lies between -2 m and +1 m; anything else is a hedge, bench, wall top
# or tree base that the ground map picked up, so it does not count as ground there
reg = json.load(open(Path(__file__).resolve().parent.parent / "05_cleaned/building_region_v08b.json"))["boxes_building_frame"]
inside = np.zeros(X.shape, bool)
for b in reg.values():
    inside |= (X >= b["u"][0] * k) & (X <= b["u"][1] * k) & (Z >= b["f"][0] * k) & (Z <= b["f"][1] * k)
H[~inside & ((H > 1.0) | (H < -2.0))] = np.nan
known = ~np.isnan(H)
# fill gaps: plaza cells only borrow from plaza cells, building cells only from building cells
def fill(src, mask):
    good = mask & ~np.isnan(src)
    if not good.any():
        return np.zeros_like(src)
    _, (ii, jj) = ndimage.distance_transform_edt(~good, return_indices=True)
    return src[ii, jj]
H = np.where(inside, fill(H, inside), fill(H, ~inside))
H = np.where(inside, ndimage.median_filter(H, size=3), ndimage.median_filter(H, size=5))
# ground mesh: never above the splat floor -> local minimum over 3 m, smoothed, 5 cm down; inside the building it stays
# at or below the terrace (y = 0) so the building's own splat floors (colonnade, stage) draw over it
Hm = ndimage.minimum_filter(H, size=int(round(3 / a.step)) | 1)
Hm = ndimage.gaussian_filter(Hm, 1.5 / a.step) - 0.05
Hm[inside] = np.minimum(Hm[inside], -0.05)
Hm = ndimage.gaussian_filter(Hm, 0.75 / a.step)
out = {"description": __doc__.split("\n")[0], "mesh_heights": np.round(Hm, 3).tolist(), "x0": float(xs[0]), "z0": float(zs[0]), "step": a.step, "cols": len(xs), "rows": len(zs),
       "heights": np.round(H, 3).tolist(), "known_fraction": float(known.mean()),
       "note": "y = 0 is the upper plaza terrace (XR start); the lower plaza bowl beyond the curved kerb is ~0.5 m lower"}
Path(a.out).write_text(json.dumps(out))
print("grid %dx%d, known %.0f%%, height range %.2f..%.2f m (p5 %.2f, p95 %.2f)" % (len(zs), len(xs), 100 * known.mean(), H.min(), H.max(), *np.percentile(H, [5, 95])))
