#!/bin/bash
# Evaluate one cleaned version against the previous one, then run the splat analysis.
# Usage (from /Users/sid/SplatData/temple): scripts/run_pass_eval.sh <ply> <label> <prev_label> <prev_dir>
# Writes 05_cleaned/analysis_<label>/ (psnr.csv, eval_summary.json, renders/, alpha.npz, analysis_report.*, histograms).
set -euo pipefail
PLY="$1"; LABEL="$2"; PREV_LABEL="$3"; PREV_DIR="$4"
PY=tools/venv-analysis/bin/python
OUT="05_cleaned/analysis_${LABEL}"
"$PY" -I -B scripts/eval_version.py --ply "$PLY" --label "$LABEL" --out "$OUT" \
  --prev-dir "$PREV_DIR" --prev-label "$PREV_LABEL" \
  --cameras 05_cleaned/render_cameras_txt --gt 04_training/dataset/images --eval-list 04_training/eval_30000 \
  --mask-file 05_cleaned/building_mask.npz --frames-csv 05_cleaned/building_frames.csv
"$PY" -I -B scripts/analyse_splat.py "$PLY" --colmap 03_colmap/sparse_with_colonnade_txt/0 --out "$OUT" \
  --psnr "$OUT/psnr.csv" > "$OUT/analyse_stdout.txt"
echo "done: $OUT"
