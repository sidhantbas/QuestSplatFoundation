#!/usr/bin/env python3
"""Clean the temple's top edges: remove the white / grey wisps that stick up from the arch attic's top line and the
wing balustrade tops into the sky (the stone is beige; these are overcast-sky colour baked onto edge splats, which
deblob.py kept because some training view saw them against stone).

  python top_edge_clean.py --ply IN.ply --out OUT.ply [--report OUT.json]

Rule (building frame, units; `deblob.attic_frame` plane h = c + a u + b f):
  attic band   within the attic footprint grown by 0.35, from 0.10 below the top plane upwards
  wing band    over the colonnade wings (1.6 < |u| < 4.6), from 0.06 below the balustrade top upwards
  removed      sky-coloured splats in a band: luminance > 0.62 and saturation < 0.12 (beige stone has saturation
               ~0.15-0.25 and luminance < 0.6 here), or needle-shaped (longest / middle scale > 5) and translucent
               (opacity < 0.5); on the attic, also near-black smear right on the top line (luminance < 0.33,
               opacity < 0.8, from 0.05 below the plane up: the stone there is beige ~0.46, the cornice shadows
               lie lower). The attic cap added by deblob.py (flat, stone colour) is never touched.
"""
import argparse, json, sys
from pathlib import Path
import numpy as np
from plyfile import PlyData, PlyElement
sys.path.insert(0, str(Path(__file__).parent))
import deblob as db, repair_merge as rm, temple_frame as tf  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
C0 = 0.28209479177387814

def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True); ap.add_argument("--out", required=True); ap.add_argument("--report")
    ap.add_argument("--cap-keep-u", type=float, default=None, help="drop deblob's attic cap splats with |u| below this (the middle span, where the real top is lower than the fitted plane and the cap shows as a grey band from below)")
    ap.add_argument("--repaint-parapet", action="store_true", help="repaint the attic's top parapet strip (outer ring, 0.10 below the plane up to it) in the measured attic stone colour, view-independent; it was only ever seen against the sky and came out as a translucent grey-blue band")
    ap.add_argument("--max-strip-scale", type=float, default=0.012, help="with --repaint-parapet: remove strip splats larger than this (units; 0.012 = 10 cm)")
    ap.add_argument("--straight-edge", action="store_true", help="with --repaint-parapet: shrink parapet-strip splats whose vertical extent pokes above the top plane, so the roofline is a straight line")
    ap.add_argument("--wing-top", type=float, default=None, help="wing balustrade top (aligned height); default from the deblob report")
    a = ap.parse_args()
    if Path(a.out).exists(): sys.exit("refusing to overwrite " + a.out)
    v = PlyData.read(a.ply)["vertex"].data
    s = rm.splats_from_raw(v); al = tf.to_aligned(s["xyz"])
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz"); b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    h, U, F, plane = db.attic_frame(al, b)
    rgb = np.clip(0.5 + C0 * np.stack([v["f_dc_0"], v["f_dc_1"], v["f_dc_2"]], 1), 0, 1)
    lum = rgb.mean(1); sat = (rgb.max(1) - rgb.min(1)) / np.maximum(rgb.max(1), 1e-3)
    sc = np.sort(s["scale"], 1); needle = (sc[:, 2] / np.maximum(sc[:, 1], 1e-6) > 5) & (s["opacity"] < 0.5)
    skyc = (lum > 0.62) & (sat < 0.12)
    rep = json.load(open(ROOT / "05_cleaned/deblob/temple_core_deblob_report.json"))
    wing_top = a.wing_top if a.wing_top is not None else rep["wing_top_aligned"]
    g = tf.level_frame()[2]
    cap = (np.abs(h - (plane - 0.02)) < 0.004) & db.in_fp(U, F, -0.10) & (s["opacity"] > 0.95)   # deblob's cap rows
    attic_band = db.in_fp(U, F, 0.35) & (h > plane - 0.10)
    wing_band = (np.abs(b[:, 0]) > 1.6) & (np.abs(b[:, 0]) < 4.6) & (al[:, 2] - g > wing_top - g - 0.06) & ~db.in_fp(U, F, 0.35)
    dark = db.in_fp(U, F, 0.30) & (h > plane - 0.05) & (lum < 0.33) & (s["opacity"] < 0.8)
    rm_attic = (attic_band & (skyc | needle) | dark) & ~cap
    rm_wing = wing_band & (skyc | needle)
    rm_cap = cap & (np.abs(U) < a.cap_keep_u) if a.cap_keep_u is not None else np.zeros(len(v), bool)
    keep = ~(rm_attic | rm_wing | rm_cap)
    n_paint = n_big = n_shrunk = n_drop = 0
    if a.repaint_parapet:
        wall = db.in_fp(U, F, 0.04) & ~db.in_fp(U, F, -0.12) & (h > plane - 0.25) & (h < plane - 0.10) & (s["opacity"] > 0.5) & (lum > 0.33) & ~skyc
        stone = np.median(rgb[wall], 0)
        strip = db.in_fp(U, F, 0.30) & ~db.in_fp(U, F, -0.12) & (h >= plane - 0.10) & (h <= plane + 0.01) & keep & ~cap & (s["opacity"] > 0.15)
        v = v.copy()
        for c in range(3):
            v["f_dc_%d" % c][strip] = (stone[c] - 0.5) / C0
        for name in v.dtype.names:
            if name.startswith("f_rest_"):
                v[name][strip] = 0
        n_paint = int(strip.sum())
        keep &= ~(db.in_fp(U, F, 0.30) & (h > plane + 0.01) & ~cap & (s["opacity"] < 0.5))   # translucent bits above the top line
        # crisp roofline: big soft splats in the strip make the top edge wavy; keep the small ones that define it
        big = strip & (s["scale"].max(1) > a.max_strip_scale)
        keep &= ~big
        n_big = int(big.sum())
        if a.straight_edge:
            # vertical extent (2 sigma) of each strip splat in the level frame; shrink uniformly so it ends at the plane
            c0, A, _ = tf.level_frame()
            ring = db.in_fp(U, F, 0.30) & ~db.in_fp(U, F, -0.12) & (h > plane - 0.25) & keep & ~cap
            idx = np.flatnonzero(ring)
            q = s["quat"][idx]; w, x, y, z = q.T
            R = np.stack([np.stack([1-2*(y*y+z*z), 2*(x*y-w*z), 2*(x*z+w*y)], -1),
                          np.stack([2*(x*y+w*z), 1-2*(x*x+z*z), 2*(y*z-w*x)], -1),
                          np.stack([2*(x*z-w*y), 2*(y*z+w*x), 1-2*(x*x+y*y)], -1)], 1)     # rows
            Ra = np.einsum("ij,njk->nik", A, R)                                                     # to level frame
            sz = np.sqrt(np.einsum("nk,nk->n", Ra[:, 2, :] ** 2, s["scale"][idx] ** 2))             # sigma along up
            top = h[idx] + 2 * sz
            lim = plane[idx] + 0.004
            over = top > lim
            above = h[idx] >= lim
            k = np.clip((lim - h[idx]) / np.maximum(2 * sz, 1e-6), 0.2, 1.0)
            shrink = idx[over & ~above]
            for i in range(3):
                v["scale_%d" % i][shrink] += np.log(k[over & ~above]).astype(v["scale_%d" % i].dtype)
            drop = idx[over & above & (s["opacity"][idx] < 0.9)]
            keep[drop] = False
            n_shrunk, n_drop = int(len(shrink)), int(len(drop))
        else:
            n_shrunk = n_drop = 0
    PlyData([PlyElement.describe(v[keep], "vertex")], text=False, byte_order="<",
            comments=["top_edge_clean.py: white/needle wisps removed along the attic top and wing balustrade tops", "Render plain (not mip)"]).write(a.out)
    r = {"input": a.ply, "output": a.out, "input_splats": int(len(v)), "removed_attic": int(rm_attic.sum()), "removed_wing": int(rm_wing.sum()), "removed_dark_top": int((dark & ~cap).sum()),
         "output_splats": int(keep.sum()), "cap_protected": int(cap.sum()), "cap_removed_middle": int(rm_cap.sum()), "parapet_repainted": n_paint, "parapet_big_removed": n_big, "edge_shrunk": n_shrunk, "edge_dropped": n_drop, "attic_band": int(attic_band.sum()), "wing_band": int(wing_band.sum())}
    if a.report: Path(a.report).write_text(json.dumps(r, indent=1))
    print(json.dumps(r))

if __name__ == "__main__":
    main()
