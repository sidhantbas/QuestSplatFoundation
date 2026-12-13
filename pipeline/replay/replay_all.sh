#!/bin/zsh
# Re-runs every step of the Wake the Temple pipeline that can run from the stored data, then
# rebuilds and renders the LinkedIn film. Each step logs to $REPLAY_DIR/*.log (copies in logs/).
# The source video (00_source/Temple.mp4) and the 2.14M-splat v4 data are not on this disk, so
# frame extraction and the full 30,000-step training are documented (PIPELINE_LOG.md), not re-run.
set -e
HERE=${0:A:h}                                  # this folder (pipeline/replay)
REPO=${HERE:h:h}                               # repository root
T=${SPLAT_DATA:-$HOME/SplatData/temple}        # stored capture + COLMAP data
W=${REPLAY_DIR:-$HOME/SplatData/temple_replay} # scratch output (several GB)
FILM=$REPO/media/linkedin-video/buildfilm
mkdir -p $W

# 1. COLMAP: incremental mapping on the stored features + matches (431 images), snapshot every 10 frames
cp $T/03_colmap/database_with_colonnade.db $W/replay.db
cd $T/03_colmap
colmap mapper --database_path $W/replay.db --image_path images_with_colonnade \
  --output_path $W/colmap_out --Mapper.snapshot_path $W/colmap_snapshots \
  --Mapper.snapshot_frames_freq 10 > $W/colmap_mapper.log 2>&1

# 2. Brush: 3,000-step training replay on the stored COLMAP model, a PLY every 250 steps
mkdir -p $W/brush_dataset
ln -sfn $T/03_colmap/images_with_colonnade $W/brush_dataset/images
mkdir -p $W/brush_dataset/sparse && ln -sfn $T/03_colmap/sparse_with_colonnade/0 $W/brush_dataset/sparse/0
brush $W/brush_dataset --total-steps 3000 --export-every 250 --export-path $W/brush_exports \
  --export-name 'step_{iter}.ply' --max-resolution 1280 --eval-every 100000 --seed 42 > $W/brush_train.log 2>&1

# 3. Blender: turntables of the wand and the village (shaded + wireframe)
$HERE/render_blender_all.sh > $W/blender_render.log 2>&1

# 4. Export the real data for the film's 3D scenes (seeded sampling)
python3 -I $HERE/export_viz_data.py $W/viz
cp $W/viz/*.js $FILM/assets/data/

# 5. Build, check and render the film
cd $FILM
python3 build_scenes.py
npx hyperframes check
npx hyperframes render -o ../Wake_the_Temple_build_film.mp4
