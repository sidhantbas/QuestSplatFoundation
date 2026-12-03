#!/bin/zsh
# Stage B2: re-extract the exact training frames from the 4K source at 2400 px wide.
# Same ffmpeg filter graphs as the original extraction (README: Settings 1 and Colonnade densification), only the
# scale changed 1600 -> 2400, so the fps filter picks the same source frames. Keeps only the 431 training images.
#   scripts/extract_2400.sh   (run from the temple folder)
set -e
cd "$(dirname "$0")/.."
OUT=02_frames_2400
TMP=02_frames_2400/_tmp
mkdir -p $TMP/raw $TMP/col
ffmpeg -hide_banner -loglevel error -hwaccel videotoolbox -i 00_source/Temple.mp4 -an \
  -vf "fps=5/3,scale=2400:-2:flags=lanczos" -fps_mode passthrough \
  -c:v mjpeg -q:v 2 -qmin 1 -pix_fmt yuvj420p $TMP/raw/raw_%04d.jpg
ffmpeg -hide_banner -loglevel error -hwaccel videotoolbox -ss 180 -i 00_source/Temple.mp4 -t 24 -an \
  -vf "fps=5,scale=2400:-2:flags=lanczos" -fps_mode passthrough \
  -c:v mjpeg -q:v 2 -qmin 1 -pix_fmt yuvj420p $TMP/col/c_%04d.jpg
# colonnade frames are named col_NNNN by label time (0.1 s units, 180.0 s + 0.2 s steps): frame k -> 1800 + 2(k-1)
for f in $TMP/col/c_*.jpg; do k=${${f:t:r}#c_}; k=$((10#$k)); mv $f $TMP/col/col_$(printf %04d $((1800 + 2*(k-1)))).jpg; done
n=0
for img in 03_colmap/images_with_colonnade/*.jpg; do
  b=${img:t}
  if [[ -f $TMP/raw/$b ]]; then mv $TMP/raw/$b $OUT/; n=$((n+1));
  elif [[ -f $TMP/col/$b ]]; then mv $TMP/col/$b $OUT/; n=$((n+1));
  else echo "MISSING $b"; fi
done
rm -rf $TMP
echo "kept $n training frames in $OUT"
