#!/usr/bin/env python3
"""Score extracted frames for sharpness and pick keepers for COLMAP.

Usage:
  python3 -I -B select_frames.py <temple_dir> [--window 3] [--blur-ratio 0.45]
                                 [--blur-context 10] [--dup-mad 2.5] [--stats-only]

Inputs:  <temple_dir>/01_frames_raw/raw_NNNN.jpg and extract_log.txt (ffmpeg showinfo).
Outputs: <temple_dir>/02_frames_selected/raw_NNNN.jpg (copies of keepers)
         <temple_dir>/frames_report.csv (one row per raw frame)

Sharpness = variance of the 3x3 Laplacian [[0,1,0],[1,-4,1],[0,1,0]] on the full-res
grayscale frame (same kernel as cv2.Laplacian with ksize=1).

Selection:
 1. Split the candidates into consecutive windows of --window frames; keep the sharpest
    of each window (even temporal coverage).
 2. Drop a window winner as blurry if its sharpness < --blur-ratio x the median sharpness
    of the neighbouring winners (+-blur-context) AND < --dip-ratio x the lower of its two
    adjacent winners. Shake blur is a short dip; a low-texture view (e.g. mostly sky) stays
    low across neighbours and is kept, so coverage isn't lost.
 3. Drop a winner as a near-duplicate if the mean absolute difference between its 64x36
    grayscale thumbnail and the previous kept frame's is < --dup-mad (0-255 scale),
    i.e. the camera barely moved.
"""
import argparse
import csv
import re
import shutil
import statistics
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def laplacian_var(gray):
    g = gray.astype(np.float32)
    lap = g[1:-1, :-2] + g[1:-1, 2:] + g[:-2, 1:-1] + g[2:, 1:-1] - 4.0 * g[1:-1, 1:-1]
    return float(lap.var())


def hms(t):
    m, s = divmod(t, 60.0)
    return "%02d:%05.2f" % (int(m), s)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("temple_dir")
    ap.add_argument("--window", type=int, default=3)
    ap.add_argument("--blur-ratio", type=float, default=0.45)
    ap.add_argument("--blur-context", type=int, default=10)
    ap.add_argument("--dip-ratio", type=float, default=0.6)
    ap.add_argument("--dup-mad", type=float, default=2.5)
    ap.add_argument("--stats-only", action="store_true")
    a = ap.parse_args()

    root = Path(a.temple_dir)
    raw_dir, sel_dir = root / "01_frames_raw", root / "02_frames_selected"
    times = [float(m.group(1)) for m in re.finditer(r"pts_time:\s*([0-9.]+)", (raw_dir / "extract_log.txt").read_text())]
    files = sorted(raw_dir.glob("raw_*.jpg"))
    if len(times) != len(files):
        sys.exit("timestamp count %d != frame count %d" % (len(times), len(files)))

    rows, thumbs = [], []
    for i, (f, t) in enumerate(zip(files, times)):
        im = Image.open(f).convert("L")
        rows.append({"frame_file": f.name, "index": i, "timestamp_s": round(t, 3), "timestamp": hms(t),
                     "sharpness": laplacian_var(np.asarray(im)), "window": i // a.window,
                     "status": "dropped", "reason": "not sharpest in window", "dup_mad_vs_prev_kept": ""})
        thumbs.append(np.asarray(im.resize((64, 36), Image.BILINEAR), dtype=np.float32))

    # 1. sharpest per window
    winners = []
    for w in range(rows[-1]["window"] + 1):
        members = [r for r in rows if r["window"] == w]
        winners.append(max(members, key=lambda r: r["sharpness"]))
    # 2. local blur threshold
    ws = [r["sharpness"] for r in winners]
    blur_ok = []
    for k, r in enumerate(winners):
        ctx = ws[max(0, k - a.blur_context):k] + ws[k + 1:k + 1 + a.blur_context]
        med = statistics.median(ctx) if ctx else r["sharpness"]
        nb = [ws[j] for j in (k - 1, k + 1) if 0 <= j < len(ws)]
        is_dip = r["sharpness"] < a.dip_ratio * min(nb) if nb else False
        if r["sharpness"] < a.blur_ratio * med and is_dip:
            r["reason"] = "blurry (%.0f < %.2f x local median %.0f and < %.2f x both neighbours)" % (
                r["sharpness"], a.blur_ratio, med, a.dip_ratio)
        else:
            blur_ok.append(r)
    # 3. near-duplicates vs previous kept frame
    prev = None
    mads = []
    for r in blur_ok:
        if prev is not None:
            mad = float(np.abs(thumbs[r["index"]] - thumbs[prev["index"]]).mean())
            r["dup_mad_vs_prev_kept"] = round(mad, 2)
            mads.append(mad)
            if mad < a.dup_mad:
                r["reason"] = "near-duplicate of %s (MAD %.2f < %.2f)" % (prev["frame_file"], mad, a.dup_mad)
                continue
        r["status"], r["reason"] = "kept", ""
        prev = r

    kept = [r for r in rows if r["status"] == "kept"]
    sh = [r["sharpness"] for r in rows]
    print("candidates=%d windows=%d blur_dropped=%d dup_dropped=%d kept=%d" % (
        len(rows), len(winners), len(winners) - len(blur_ok), len(blur_ok) - len(kept), len(kept)))
    print("sharpness all: min=%.0f p10=%.0f median=%.0f p90=%.0f max=%.0f" % (
        min(sh), np.percentile(sh, 10), np.median(sh), np.percentile(sh, 90), max(sh)))
    if mads:
        print("thumb MAD vs prev kept: min=%.2f p5=%.2f p10=%.2f median=%.2f" % (
            min(mads), np.percentile(mads, 5), np.percentile(mads, 10), np.median(mads)))
    gaps = np.diff([r["timestamp_s"] for r in kept])
    print("gap between keepers: median=%.2fs max=%.2fs" % (np.median(gaps), gaps.max()))
    if a.stats_only:
        return

    sel_dir.mkdir(exist_ok=True)
    for old in sel_dir.glob("*.jpg"):
        old.unlink()
    for r in kept:
        shutil.copy2(raw_dir / r["frame_file"], sel_dir / r["frame_file"])
    with open(root / "frames_report.csv", "w", newline="") as fh:
        cols = ["frame_file", "index", "timestamp_s", "timestamp", "sharpness", "window", "status", "reason", "dup_mad_vs_prev_kept"]
        w = csv.DictWriter(fh, fieldnames=cols)
        w.writeheader()
        for r in rows:
            r = dict(r, sharpness=round(r["sharpness"], 2))
            w.writerow(r)
    print("copied %d keepers to %s; report: %s" % (len(kept), sel_dir, root / "frames_report.csv"))


if __name__ == "__main__":
    main()
