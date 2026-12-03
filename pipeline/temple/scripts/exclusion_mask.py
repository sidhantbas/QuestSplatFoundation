#!/usr/bin/env python3
"""Fair-gate exclusion masks: pixels showing things removed on purpose, ignored in all version comparisons.

  python exclusion_mask.py --frames @list|a,b --out 05_cleaned/exclusion_masks.npz \
      [--ref 05_cleaned/temple_v06_croptop.ply] [--cameras DIR] [--sheet SHEET.jpg]

Deliberately removed objects are defined in 3D on the reference splat set (v06), independently of any cut version:
  hull     = building region boxes (05_cleaned/building_region.json) grown by --hull-grow (0.10 units, ~1 m)
  ground   = thin surface layer of floor_masks.ground_surface(ref): -0.04 <= h - S <= 0.05, not an object cell
  excluded splat = outside the hull AND
      (a) plaza beyond the colonnade steps: |u| > wing end + --beyond (0.45), any height, ground included; or
      (b) standing on the ground, not part of it: trees and branches, the red bush, the bin and bike rack, benches,
          people (h - S > 0.05, or an object cell, or no surface known).
A pixel is excluded when excluded splats carry >= --dominance (0.5) of the reference's composited weight there,
then dilated by --dilate px. Category shares per frame are written next to the masks (.json).
Masks are per camera in image space: re-run this script for a new camera set (e.g. the 2400 px model).
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import region_cut as rc  # noqa: E402
import repair_merge as rm  # noqa: E402
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402
from plyfile import PlyData  # noqa: E402

CATS = ["plaza beyond colonnade steps", "trees / vegetation (> 0.3 above ground)",
        "low standing objects (bin, bike rack, bush, benches, people)"]


def excluded_splats(s, hull_grow=0.10, beyond=0.45):
    al = tf.to_aligned(s["xyz"])
    _, _, ground = tf.level_frame()
    bf, reg = rc.load_frame()
    b = tf.to_building(al, bf["origin"], bf["u"], bf["f"])
    boxes = reg["boxes_building_frame"]
    hull = rc.in_boxes(b, al, boxes, grow=hull_grow)
    surf = fm.ground_surface(al, s)
    # not part of the thin ground layer: above it, below it, in an object cell, or no surface known
    standing = ~fm.surface_layer(surf, al, (0.04, 0.05), exclude_objects=True)
    wing_end = boxes["wings"]["u"][1]
    out = ~hull
    cat = np.zeros(len(al), int)
    cat[out & (np.abs(b[:, 0]) > wing_end + beyond)] = 1
    cat[(cat == 0) & out & standing & (al[:, 2] > ground + 0.3)] = 2
    cat[(cat == 0) & out & standing] = 3
    return cat


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--frames", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--ref", default=str(tf.ROOT / "05_cleaned/temple_v06_croptop.ply"))
    ap.add_argument("--cameras", default=str(tf.ROOT / "05_cleaned/render_cameras_txt"))
    ap.add_argument("--hull-grow", type=float, default=0.10)
    ap.add_argument("--beyond", type=float, default=0.45)
    ap.add_argument("--dominance", type=float, default=0.5)
    ap.add_argument("--dilate", type=int, default=2)
    ap.add_argument("--sheet")
    a = ap.parse_args()
    frames = [l.strip() for l in open(a.frames[1:]) if l.strip()] if a.frames.startswith("@") else a.frames.split(",")
    s = rm.splats_from_raw(PlyData.read(a.ref)["vertex"].data)
    cat = excluded_splats(s, a.hull_grow, a.beyond)
    print("excluded splats: " + ", ".join("%s %d" % (CATS[k], (cat == k + 1).sum()) for k in range(3)))
    lab = dict(s)
    sh = np.zeros((len(cat), 1, 3))
    for k in range(3):
        sh[:, 0, k] = ((cat == k + 1).astype(float) - 0.5) / rs.SH_C0
    lab["sh"] = sh
    cams = rs.load_cameras(a.cameras)
    masks, stats, previews = {}, {}, []
    st = np.ones((2 * a.dilate + 1, 2 * a.dilate + 1), bool)
    for n in frames:
        w, alpha = rs.render(lab, cams[n])
        tot = w.sum(2)
        m = (tot >= a.dominance * np.maximum(alpha, 1e-6)) & (tot > 0.05)
        if a.dilate:
            m = ndimage.binary_dilation(m, st)
        masks[n] = np.packbits(m)
        dom = w.argmax(2)
        stats[n] = {"excluded_pct": round(100 * float(m.mean()), 2),
                    **{CATS[k]: round(100 * float((m & (dom == k)).mean()), 2) for k in range(3)}}
        print(n, stats[n])
        if a.sheet and len(previews) < 12:
            previews.append((n, m))
    np.savez_compressed(a.out, shape=np.array(m.shape), **masks)
    meta = {"rule": __doc__.split("Masks are per camera")[0].strip(), "ref": a.ref, "cameras": a.cameras,
            "hull_grow": a.hull_grow, "beyond": a.beyond, "dominance": a.dominance, "dilate": a.dilate,
            "excluded_splats": {CATS[k]: int((cat == k + 1).sum()) for k in range(3)}, "frames": stats}
    Path(str(a.out).replace(".npz", ".json")).write_text(json.dumps(meta, indent=2))
    if a.sheet:
        gt = tf.ROOT / "04_training/dataset/images"
        tiles = []
        for n, m in previews:
            im = np.asarray(Image.open(gt / ("%s.jpg" % n)).convert("RGB"), dtype=np.float32)
            im[m] = im[m] * 0.4 + np.array([255, 0, 200]) * 0.6
            tiles.append(Image.fromarray(im.astype(np.uint8)).resize((480, int(480 * im.shape[0] / im.shape[1]))))
        W, H = tiles[0].size
        sheet = Image.new("RGB", (4 * W, ((len(tiles) + 3) // 4) * H))
        for i, t in enumerate(tiles):
            sheet.paste(t, ((i % 4) * W, (i // 4) * H))
        sheet.save(a.sheet, quality=88)
    print("saved %d masks -> %s" % (len(frames), a.out))


if __name__ == "__main__":
    main()
