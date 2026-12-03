#!/usr/bin/env python3
"""Summarise a COLMAP sparse reconstruction against the selected frames.

Usage: python3 -I -B colmap_report.py <temple_dir>

Expects TXT exports of each model at <temple_dir>/03_colmap/sparse_txt/<n>/{images,points3D}.txt
(colmap model_converter --output_type TXT) and <temple_dir>/frames_report.csv.
Prints per-model image/point counts and the stretches of selected frames (by video
timestamp) that are not registered in the largest model.
"""
import csv
import sys
from pathlib import Path


def registered_names(images_txt):
    names, lines = [], [l for l in images_txt.read_text().splitlines() if l and not l.startswith("#")]
    for l in lines[0::2]:  # image line, then its 2D-points line
        names.append(l.split()[9])
    return names


def num_points(points_txt):
    return sum(1 for l in points_txt.read_text().splitlines() if l and not l.startswith("#"))


def main():
    root = Path(sys.argv[1])
    rows = [r for r in csv.DictReader(open(root / "frames_report.csv")) if r["status"] == "kept"]
    ts = {r["frame_file"]: float(r["timestamp_s"]) for r in rows}
    order = [r["frame_file"] for r in rows]
    models = sorted((root / "03_colmap" / "sparse_txt").iterdir(), key=lambda p: p.name)
    stats = []
    for m in models:
        names = registered_names(m / "images.txt")
        stats.append((m.name, names, num_points(m / "points3D.txt")))
    print("models: %d" % len(stats))
    for name, names, npts in stats:
        t = sorted(ts[n] for n in names)
        print("  model %s: %d images, %d points, video span %.1fs-%.1fs" % (name, len(names), npts, t[0], t[-1]))
    main_name, main_imgs, _ = max(stats, key=lambda s: len(s[1]))
    reg = set(main_imgs)
    print("largest model %s: %d / %d selected frames registered (%.1f%%)" % (
        main_name, len(reg), len(order), 100.0 * len(reg) / len(order)))
    other = {n: s[0] for s in stats if s[0] != main_name for n in s[1]}
    runs, cur = [], []
    for n in order:
        if n in reg:
            if cur: runs.append(cur); cur = []
        else:
            cur.append(n)
    if cur: runs.append(cur)
    if not runs:
        print("unregistered stretches: none")
    for run in runs:
        where = sorted({other.get(n, "none") for n in run})
        print("unregistered: %s .. %s  (%.1fs-%.1fs, %d frames; in other model: %s)" % (
            run[0], run[-1], ts[run[0]], ts[run[-1]], len(run), ",".join(where)))


if __name__ == "__main__":
    main()
