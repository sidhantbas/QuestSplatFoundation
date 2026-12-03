#!/usr/bin/env python3
"""Deblob a temple splat: remove floating haze, wisps, smears and floaters, close the never-seen attic top.

  python deblob.py --ply IN.ply --out OUT.ply [--report OUT.json] [--contrib CACHE.npz] [--rules sky,front,attic,...]

Reads IN (never modified), writes a NEW ply (refuses to overwrite) and a JSON report (counts per rule, parameters).
Works on any temple splat in the COLMAP frame of 04_training/dataset (temple_core, refined_cut, a retrain).

Evidence (scripts/splat_contrib.py, training views only = every image except the held-out every-8th and the 11
pose-outlier frames): each splat's largest per-pixel weight (maxw), total weight (sumw), weight while lying in front
of the pixel's surface (front), weight over pixels that are SKY in the real photo (sky, scripts/sky_mask.py) and the
number of cameras that see it. Computed once per input and cached (--contrib).

Rules (each one is a mask; the union is removed; the report lists every rule's own count and the overlap):
  sky      haze against the sky, seen over photo-sky pixels in >= 2 cameras and either >= 50% of its weight on sky
           with maxw < 0.5, or >= 80% on sky, or sky-coloured (white/grey, lum > 0.85) with >= 30% on sky in >= 3
           cameras (the big white blobs over the wing balustrades are opaque, so maxw alone cannot tell them).
           Wisps around the attic, cornices, balustrades and between the columns where the photo shows sky.
  front    floaters / seen-through haze: >= 60% of its weight is supplied in front of the pixel's surface and it
           never dominates a pixel (maxw < 0.25).
  unseen   supplies no weight in any training view (sumw < 1e-3) and is not part of the floor layer: unconstrained
           junk (inside the closed stage house, under the floors), invisible from the photos, blobs in VR.
  faint    large and faint: largest axis > 0.06 units (~0.5 m), opacity < 0.08, maxw < 0.04 (veils).
  attic    the arch block's attic top (never seen by the cameras): the top plane h = c + a u + b f is fitted to
           the photos' sky silhouettes together with the attic's rectangular footprint (coordinate descent on 24
           training photos where the attic is against the sky: sky pixels inside the projected attic box + non-sky
           pixels just outside it; defaults are the values measured for this capture, override with --attic);
           removed: everything above the plane + 1.2 cm within the attic footprint
           grown by 0.25 units unless it is solid, dominant and photo-consistent (opacity > 0.5, maxw > 0.35,
           sky fraction < 0.15, not white) such as the floodlight; the invented dark roof smear inside the
           footprint (inset 0.10) from 0.40 below the plane up to it; and white/grey haze (lum > 0.85, never
           dominant) on the attic's upper 0.30 units (the stone is beige, never white).
  above    open sky over the building: anything higher than the attic top plane (|u| < 4.6), and anything higher
           than the wings' balustrade top + 0.06 over the wings (balustrade top measured per input), unless solid,
           dominant and photo-consistent (floodlights).
  colgap   (optional) never-dominant haze (maxw < 0.15) in the open colonnade volume between the column shafts.
  cap      adds a flat, opaque cap of splats in the attic stone colour on the top plane, inset 0.03 from the
           attic's outer faces, so the top reads as a clean plane from above and the edge as a straight line.
"""
import argparse
import hashlib
import json
import os
import sys
import time
from pathlib import Path

import numpy as np
from plyfile import PlyData, PlyElement
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import render_splat as rs  # noqa: E402
import repair_merge as rm  # noqa: E402
import splat_contrib as sc  # noqa: E402
import temple_frame as tf  # noqa: E402
from sky_mask import sky_mask  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
POSE_OUTLIERS = {"col_1870", "col_1872", "raw_0033", "raw_0173", "raw_0769", "raw_0804", "raw_0874", "raw_0888",
                 "raw_0298", "col_1926", "col_1930"}
ATTIC = {"c": 1.8275, "a": 0.02, "b": 0.10, "u": [-1.3175, 1.375], "f": [-0.8675, 0.795]}   # fitted to 24 photos
ALL_RULES = ["sky", "attic", "above", "cap"]   # default = the gated set; "front", "unseen", "faint" are optional


def training_views():
    names = sorted(x[:-4] for x in os.listdir(ROOT / "04_training/dataset/images") if x.endswith(".jpg"))
    held = set(names[::8])
    return [n for n in names if n not in held and n not in POSE_OUTLIERS]


def contrib(ply, s, cache=None, step=1):
    st = os.stat(ply)
    key = hashlib.sha1(("%s|%d|%d" % (os.path.abspath(ply), st.st_size, int(st.st_mtime))).encode()).hexdigest()[:12]
    if cache and Path(cache).exists():
        z = np.load(cache)
        if str(z.get("key", "")) in (key, "") and len(z["sumw"]) == len(s["opacity"]):
            print("contribution stats from cache", cache)
            return {k: z[k] for k in z.files if k not in ("names", "key")}
    names = training_views()[::step]
    cams = rs.load_cameras(ROOT / "05_cleaned/render_cameras_txt")
    skyf = lambda n: sky_mask(np.asarray(Image.open(ROOT / "04_training/dataset/images" / ("%s.jpg" % n)).convert("RGB"),
                                         np.float32) / 255)
    stats = sc.contrib_stats(s, cams, names, sky_fn=skyf)
    if cache:
        np.savez(cache, **stats, names=np.array(names), key=key)
    return stats


def attic_frame(al, b):
    h = al[:, 2]
    U, F = b[:, 0], b[:, 1]
    plane = ATTIC["c"] + ATTIC["a"] * U + ATTIC["b"] * F
    return h, U, F, plane


def in_fp(U, F, grow):
    return (U > ATTIC["u"][0] - grow) & (U < ATTIC["u"][1] + grow) & (F > ATTIC["f"][0] - grow) & (F < ATTIC["f"][1] + grow)


def rule_masks(s, st, al, b, floor_layer):
    op = s["opacity"]
    mx = s["scale"].max(1)
    dc = np.clip(0.5 + rs.SH_C0 * s["sh"][:, 0, :], 0, 1)
    lum = dc.mean(1)
    sumw, maxw = st["sumw"], st["maxw"]
    skyf = st["sky"] / np.maximum(sumw, 1e-9)
    frontf = st["front"] / np.maximum(sumw, 1e-9)
    M = {}
    white = (lum > 0.85) & ((dc.max(1) - dc.min(1)) < 0.10)       # sky-coloured (the stone is beige, lum < 0.8)
    M["sky"] = (sumw > 1e-3) & (st["nsky"] >= 2) & (((skyf >= 0.5) & (maxw < 0.5)) | (skyf >= 0.8) |
                                                     ((skyf >= 0.3) & white & (st["nsky"] >= 3)))
    M["front"] = (sumw > 1e-3) & (frontf >= 0.6) & (maxw < 0.25)
    M["unseen"] = (sumw < 1e-3) & ~floor_layer
    M["faint"] = (mx > 0.06) & (op < 0.08) & (maxw < 0.04)
    h, U, F, plane = attic_frame(al, b)
    # kept above the plane: anything dominant in some training view and not over photo sky (floodlight, the real
    # top mouldings where the photo-fitted plane runs a little low)
    keep_real = (maxw > 0.3) & (skyf < 0.3)
    above = in_fp(U, F, 0.25) & (h > plane + 0.025) & ~keep_real
    # invented roof smear: deep inside the footprint (inset 0.22: the walls' real faces sit up to ~0.12 inside the
    # photo-fitted top edge, which includes the crown moulding), never dominant
    smear = in_fp(U, F, -0.22) & (h > plane - 0.40) & (h <= plane + 0.025) & (maxw < 0.3)
    # white / grey fringe along the attic's top edge (the stone is beige): the ring around the footprint edge, from
    # 0.06 below the plane up, sky-coloured and never strongly dominant
    white_a = (lum > 0.85) & ((dc.max(1) - dc.min(1)) < 0.08)
    fringe = in_fp(U, F, 0.25) & ~in_fp(U, F, -0.12) & (h > plane - 0.04) & white_a
    M["attic"] = above | smear | fringe
    over_top = (np.abs(U) < 4.6) & (h > plane + 0.025) & ~(keep_real & in_fp(U, F, 0.25))
    wing = (np.abs(U) > 1.6) & (np.abs(U) < 3.95) & (F > -0.6) & (F < 0.72)
    wsol = wing & (op > 0.5) & (mx < 0.03) & (maxw > 0.4)
    wing_top = float(np.percentile(h[wsol], 99.5)) if wsol.sum() > 500 else 0.51
    over_wing = wing & ~in_fp(U, F, 0.25) & (h > wing_top + 0.06) & ~keep_real
    M["above"] = over_top | over_wing
    # haze in the open air between the colonnade columns: never-dominant splats (maxw < 0.15) inside the colonnade
    # volume (wings, floor + ~0.3 m to under the architrave), away from the 24 column shafts (positions from the
    # walkable geometry report, scripts/walkable_geometry.py; rule skipped if it is missing)
    M["colgap"] = np.zeros(len(h), bool)
    rep_p = ROOT / "05_cleaned/walkable/walkable_report.json"
    if rep_p.exists():
        k_ = 8.23
        near = np.zeros(len(h), bool)
        for c_ in json.loads(rep_p.read_text())["columns"]:
            near |= np.hypot(U - c_["x"] / k_, F - c_["z"] / k_) < c_["r"] / k_ + 0.03
        zone = (np.abs(U) > 1.75) & (np.abs(U) < 3.85) & (F > -0.45) & (F < 0.6) & (h > -0.80) & (h < -0.30)
        M["colgap"] = zone & ~near & (maxw < 0.15)
    extra_info = {"wing_top_aligned": wing_top}
    return M, {"sky_fraction": skyf, "front_fraction": frontf, **extra_info}


def attic_cap(v_dtype, s, al, b, spacing=0.018, inset=0.15):
    """Flat opaque cap on the attic top plane (structured rows in the input's dtype)."""
    c, A, g = tf.level_frame()
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    o, uu, ff = bf["origin"], bf["u"], bf["f"]
    h, U, F, plane = attic_frame(al, b)
    # stone colour: opaque, non-white splats on the attic walls just below the top
    dc = np.clip(0.5 + rs.SH_C0 * s["sh"][:, 0, :], 0, 1)
    wall = in_fp(U, F, 0.04) & ~in_fp(U, F, -0.12) & (h > plane - 0.12) & (h < plane) & (s["opacity"] > 0.5) & \
        (dc.mean(1) < 0.85) & (dc.mean(1) > 0.25)
    stone = np.median(dc[wall], 0) if wall.sum() > 30 else np.array([0.49, 0.5, 0.48])
    us = np.arange(ATTIC["u"][0] + inset, ATTIC["u"][1] - inset + 1e-9, spacing)
    fs = np.arange(ATTIC["f"][0] + inset, ATTIC["f"][1] - inset + 1e-9, spacing)
    Ug, Fg = np.meshgrid(us, fs)
    Ug, Fg = Ug.ravel(), Fg.ravel()
    Hg = ATTIC["c"] + ATTIC["a"] * Ug + ATTIC["b"] * Fg - 0.02
    al_c = np.c_[o[0] + Ug * uu[0] + Fg * ff[0], o[1] + Ug * uu[1] + Fg * ff[1], Hg]
    xyz = al_c @ A + c
    # orientation: local z = plane normal (COLMAP frame), local x = building u
    n_al = np.array([-ATTIC["a"] * uu[0] - ATTIC["b"] * ff[0], -ATTIC["a"] * uu[1] - ATTIC["b"] * ff[1], 1.0])
    n_al /= np.linalg.norm(n_al)
    x_al = np.array([uu[0], uu[1], 0.0])
    x_al -= (x_al @ n_al) * n_al
    x_al /= np.linalg.norm(x_al)
    y_al = np.cross(n_al, x_al)
    Rm = np.stack([x_al @ A, y_al @ A, n_al @ A], 1)       # columns: local axes in COLMAP
    if np.linalg.det(Rm) < 0:
        Rm[:, 1] *= -1
    q = rot_to_quat(Rm)                                    # w, x, y, z
    rng = np.random.default_rng(7)
    col = np.clip(stone[None, :] * 0.94 * (1 + 0.015 * rng.standard_normal((len(xyz), 1))), 0, 1)
    rows = np.zeros(len(xyz), dtype=v_dtype)
    rows["x"], rows["y"], rows["z"] = xyz[:, 0], xyz[:, 1], xyz[:, 2]
    for i in range(3):
        rows["f_dc_%d" % i] = (col[:, i] - 0.5) / rs.SH_C0
    for nme in v_dtype.names:
        if nme.startswith("f_rest_"):
            rows[nme] = 0.0
    rows["opacity"] = np.log(0.985 / 0.015)
    sx = spacing * 0.75
    rows["scale_0"], rows["scale_1"], rows["scale_2"] = np.log(sx), np.log(sx), np.log(0.0015)
    for i in range(4):
        rows["rot_%d" % i] = q[i]
    for nme in ("nx", "ny", "nz"):
        if nme in v_dtype.names:
            rows[nme] = 0.0
    return rows, {"splats": int(len(rows)), "stone_rgb": stone.round(3).tolist(), "spacing_units": spacing,
                  "inset_units": inset, "plane": {k: ATTIC[k] for k in ("c", "a", "b")},
                  "footprint_u": ATTIC["u"], "footprint_f": ATTIC["f"]}


def rot_to_quat(R):
    t = np.trace(R)
    if t > 0:
        s_ = 0.5 / np.sqrt(t + 1.0)
        return np.array([0.25 / s_, (R[2, 1] - R[1, 2]) * s_, (R[0, 2] - R[2, 0]) * s_, (R[1, 0] - R[0, 1]) * s_])
    i = int(np.argmax(np.diag(R)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s_ = 2.0 * np.sqrt(1.0 + R[i, i] - R[j, j] - R[k, k])
    q = np.zeros(4)
    q[0] = (R[k, j] - R[j, k]) / s_
    q[1 + i] = 0.25 * s_
    q[1 + j] = (R[j, i] + R[i, j]) / s_
    q[1 + k] = (R[k, i] + R[i, k]) / s_
    return q


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--report", default=None)
    ap.add_argument("--contrib", default=None, help="cache file for the contribution statistics (.npz)")
    ap.add_argument("--rules", default=",".join(ALL_RULES))
    ap.add_argument("--view-step", type=int, default=1, help="use every n-th training view for the evidence (2 halves the time)")
    ap.add_argument("--attic", default=None, help="JSON with c,a,b[,u,f] to override the attic top plane")
    a = ap.parse_args()
    out = Path(a.out)
    if out.exists():
        raise SystemExit("refusing to overwrite %s" % out)
    if a.attic:
        ATTIC.update(json.loads(Path(a.attic).read_text()) if Path(a.attic).exists() else json.loads(a.attic))
    rules = [r for r in a.rules.split(",") if r]
    t0 = time.time()
    ply = PlyData.read(a.ply)
    v = ply["vertex"].data
    s = rm.splats_from_raw(v)
    al = tf.to_aligned(s["xyz"])
    bf = np.load(ROOT / "05_cleaned/diagnostic/building_frame.npz")
    b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    b[:, 2] = al[:, 2]
    # floor layer (paving and steps) is never 'unseen junk': splats within the thin layer of the ground map
    import floor_masks as fm
    surf = fm.load_surface(ROOT / "05_cleaned/region_v08b/ground_surface_v06.npz")
    floor_layer = fm.surface_layer(surf, al, (0.05, 0.06))
    st = contrib(a.ply, s, a.contrib, a.view_step)
    M, extra = rule_masks(s, st, al, b, floor_layer)
    remove = np.zeros(len(v), bool)
    counts = {}
    for r in rules:
        if r in M:
            counts[r] = {"own": int(M[r].sum()), "new_after_previous_rules": int((M[r] & ~remove).sum())}
            remove |= M[r]
    keep = ~remove
    new = v[keep]
    cap_info = None
    if "cap" in rules:
        rows, cap_info = attic_cap(v.dtype, s, al, b)
        new = np.concatenate([new, rows])
    PlyData([PlyElement.describe(new, "vertex")], text=False, byte_order="<",
            comments=["temple deblob of %s (scripts/deblob.py, rules %s)" % (Path(a.ply).name, ",".join(rules)),
                      "Render plain (not mip)"]).write(str(out))
    op = s["opacity"]
    rep = {"wing_top_aligned": extra.get("wing_top_aligned"), "input": a.ply, "output": str(out), "input_splats": int(len(v)), "removed": int(remove.sum()),
           "removed_pct": float(100 * remove.mean()), "added_cap_splats": cap_info["splats"] if cap_info else 0,
           "output_splats": int(len(new)), "rules": rules, "per_rule": counts, "attic_cap": cap_info,
           "removed_opacity_median": float(np.median(op[remove])) if remove.any() else None,
           "removed_weight_share_of_training_views": float(st["sumw"][remove].sum() / max(st["sumw"].sum(), 1e-9)),
           "seconds": round(time.time() - t0, 1)}
    if a.report:
        Path(a.report).write_text(json.dumps(rep, indent=1))
    print(json.dumps(rep, indent=1))


if __name__ == "__main__":
    main()
