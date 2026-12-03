#!/usr/bin/env python3
"""Stage B4: stencil RGBA training images from the region-cut splat (v08b), plus the Brush dataset.

  python stencil_rgba.py --ply 05_cleaned/temple_v08b_region.ply --undist 04_training/dataset_2400_undist \
      --out-rgba 02_frames_rgba --dataset 04_training/dataset_rgba --drop col_1870,... --heldout-csv 04_training/psnr_30000.csv

Per image (undistorted 2400 px camera, from colmap image_undistorter on the scaled model):
  1. one render of v08b with a label colour: alpha = accumulated alpha, red channel = weight of floor splats
     (splats in the thin ground/step layer, floor_masks.surface_layer of the v08b ground surface map)
  2. mask = (alpha > 0.5), morphological closing (disk radius --close px), OR floor weight >= 0.1, so floor and
     steps are fully filled even where the splat is translucent
  3. feather: Gaussian blur sigma --feather px of the binary mask -> alpha channel; RGB = the undistorted photo
Dataset for Brush (same held-out split): Brush holds out sorted index % 8 == 0. Images are renamed
"NNNN_<orig>.png" so the original held-out frames sit exactly in the held-out slots after dropped frames are
removed; held-out frames that are themselves dropped (bad pose) are left out first. A mapping CSV is written.
"""
import argparse
import csv
import shutil
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import repair_merge as rm  # noqa: E402
import render_splat as rs  # noqa: E402
import temple_frame as tf  # noqa: E402
from plyfile import PlyData  # noqa: E402


def disk(r):
    y, x = np.mgrid[-r:r + 1, -r:r + 1]
    return x * x + y * y <= r * r


def plan_order(names, heldout, drop):
    """Return ordered list [(new_name, orig, role)] with held-out frames at sorted index % 8 == 0."""
    train = [n for n in sorted(names) if n not in heldout and n not in drop]
    hold = [n for n in sorted(names) if n in heldout]
    hold_ok = [n for n in hold if n not in drop] + [n for n in hold if n in drop]  # dropped held-out ones last
    T = len(train)
    N = T
    while N - (N + 7) // 8 != T:
        N += 1
    E = N - T
    if E > len(hold_ok):
        raise SystemExit("not enough held-out frames (%d) for %d eval slots" % (len(hold_ok), E))
    ev = sorted(hold_ok[:E])
    left_out = hold_ok[E:]
    order, ti, ei = [], 0, 0
    for i in range(N):
        if i % 8 == 0:
            order.append((ev[ei], "heldout")); ei += 1
        else:
            order.append((train[ti], "train")); ti += 1
    return [("%04d_%s" % (i, o.rsplit(".", 1)[0]), o, r) for i, (o, r) in enumerate(order)], left_out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--undist", required=True)
    ap.add_argument("--out-rgba", required=True)
    ap.add_argument("--dataset", required=True)
    ap.add_argument("--drop", default="")
    ap.add_argument("--heldout-csv", required=True)
    ap.add_argument("--surface", default=str(tf.ROOT / "05_cleaned/region_v08b/ground_surface_v06.npz"))
    ap.add_argument("--close", type=int, default=5)
    ap.add_argument("--feather", type=float, default=1.2)
    ap.add_argument("--sheet")
    a = ap.parse_args()
    und = Path(a.undist)
    txt = und / "sparse_txt"
    if not txt.exists():
        txt.mkdir()
        subprocess.run(["colmap", "model_converter", "--input_path", str(und / "sparse"), "--output_path", str(txt),
                        "--output_type", "TXT"], check=True, capture_output=True)
    cams = rs.load_cameras(txt)
    names = [n + ".jpg" for n in cams]
    heldout = {r["image"] + ".jpg" for r in csv.DictReader(open(a.heldout_csv))}
    drop = {d.strip() + ".jpg" for d in a.drop.split(",") if d.strip()}
    order, left_out = plan_order(names, heldout, drop)
    out = Path(a.out_rgba)
    out.mkdir(parents=True, exist_ok=True)
    s = rm.splats_from_raw(PlyData.read(a.ply)["vertex"].data)
    al = tf.to_aligned(s["xyz"])
    floor = fm.surface_layer(fm.load_surface(a.surface), al, (0.05, 0.06)).astype(float)
    lab = dict(s)
    sh = np.zeros((len(floor), 1, 3))
    sh[:, 0, 0] = (floor - 0.5) / rs.SH_C0
    sh[:, 0, 1] = -0.5 / rs.SH_C0
    sh[:, 0, 2] = -0.5 / rs.SH_C0
    lab["sh"] = sh
    print("floor splats in stencil: %d of %d" % (int(floor.sum()), len(floor)))
    stats = []
    for new, orig, role in order:
        n = orig.rsplit(".", 1)[0]
        p = out / ("%s.png" % n)
        if not p.exists():
            w, alpha = rs.render(lab, cams[n])
            m = ndimage.binary_closing(alpha > 0.5, structure=disk(a.close)) | (w[..., 0] >= 0.1)
            feat = ndimage.gaussian_filter(m.astype(np.float32), a.feather)
            img = np.asarray(Image.open(und / "images" / orig).convert("RGB"))
            rgba = np.dstack([img, np.clip(feat * 255 + 0.5, 0, 255).astype(np.uint8)])
            Image.fromarray(rgba, "RGBA").save(p, compress_level=3)
            stats.append((n, role, round(float(m.mean()), 4)))
            print(n, role, "mask %.3f" % m.mean(), flush=True)
    # dataset: hard links with ordering names + model with renamed images, dropped frames removed
    ds = Path(a.dataset)
    (ds / "images").mkdir(parents=True, exist_ok=True)
    (ds / "sparse_txt").mkdir(parents=True, exist_ok=True)
    (ds / "sparse" / "0").mkdir(parents=True, exist_ok=True)
    rename = {orig: new + ".png" for new, orig, _ in order}
    for orig, newname in rename.items():
        dst = ds / "images" / newname
        if not dst.exists():
            dst.hardlink_to(out / (orig.rsplit(".", 1)[0] + ".png"))
    shutil.copy(txt / "cameras.txt", ds / "sparse_txt" / "cameras.txt")
    for extra in ("rigs.txt", "frames.txt"):
        if (txt / extra).exists():
            shutil.copy(txt / extra, ds / "sparse_txt" / extra)
    lines = open(txt / "images.txt").read().splitlines(True)
    outl = [l for l in lines if l.startswith("#")]
    data = [l for l in lines if not l.startswith("#")]
    kept_ids = set()
    for i in range(0, len(data) - 1, 2):
        f = data[i].split()
        if not f:
            continue
        if f[9] in rename:
            f[9] = rename[f[9]]
            outl.append(" ".join(f) + "\n")
            outl.append(data[i + 1])
            kept_ids.add(f[0])
    # points3D: drop track entries of removed images; points left with no observation are removed
    pl, dead = [], set()
    for l in open(txt / "points3D.txt"):
        if l.startswith("#") or not l.strip():
            pl.append(l)
            continue
        f = l.split()
        tr = f[8:]
        keep = [(tr[i], tr[i + 1]) for i in range(0, len(tr), 2) if tr[i] in kept_ids]
        if not keep:
            dead.add(f[0])
            continue
        pl.append(" ".join(f[:8] + [x for pair in keep for x in pair]) + "\n")
    (ds / "sparse_txt" / "points3D.txt").write_text("".join(pl))
    if dead:
        for j in range(len(outl)):
            if outl[j].startswith("#") or (j % 2 == 0):
                continue
        fixed = []
        img_line = True
        for l in outl:
            if l.startswith("#"):
                fixed.append(l)
                continue
            if img_line:
                fixed.append(l)
            else:
                k = l.split()
                for i in range(2, len(k), 3):
                    if k[i] in dead:
                        k[i] = "-1"
                fixed.append(" ".join(k) + "\n")
            img_line = not img_line
        outl = fixed
    (ds / "sparse_txt" / "images.txt").write_text("".join(outl))
    if (txt / "frames.txt").exists():
        # keep only frames whose image is kept (COLMAP 4 frames.txt: FRAME_ID RIG_ID NUM_DATA SENSOR... DATA_ID)
        fl = []
        for l in open(txt / "frames.txt"):
            if l.startswith("#") or not l.strip():
                fl.append(l)
                continue
            if l.split()[-1] in kept_ids:
                fl.append(l)
        (ds / "sparse_txt" / "frames.txt").write_text("".join(fl))
    subprocess.run(["colmap", "model_converter", "--input_path", str(ds / "sparse_txt"), "--output_path",
                    str(ds / "sparse" / "0"), "--output_type", "BIN"], check=True)
    with open(ds / "image_order.csv", "w", newline="") as fh:
        wtr = csv.writer(fh)
        wtr.writerow(["dataset_name", "original", "role"])
        wtr.writerows([(new + ".png", orig, role) for new, orig, role in order])
    print("dataset: %d images (%d held out, %d train); dropped: %s; held-out frames left out: %s" %
          (len(order), sum(r == "heldout" for _, _, r in order), sum(r == "train" for _, _, r in order),
           sorted(drop), left_out))
    if a.sheet:
        pick = [o for o in order[:: max(1, len(order) // 12)]][:12]
        tiles = []
        for new, orig, _ in pick:
            im = Image.open(out / (orig.rsplit(".", 1)[0] + ".png"))
            bg = Image.new("RGBA", im.size, (255, 0, 200, 255))
            bg.alpha_composite(im)
            tiles.append(bg.convert("RGB").resize((480, int(480 * im.size[1] / im.size[0]))))
        W, H = tiles[0].size
        sheet = Image.new("RGB", (4 * W, 3 * H))
        for i, t in enumerate(tiles):
            sheet.paste(t, ((i % 4) * W, (i // 4) * H))
        sheet.save(a.sheet, quality=88)


if __name__ == "__main__":
    main()
