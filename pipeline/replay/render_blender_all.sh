#!/bin/zsh
# Renders every Blender turntable used in the film. Re-run to reproduce.
B=${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}
HERE=${0:A:h}
P=${HERE:h}                                    # pipeline/
W=${REPLAY_DIR:-$HOME/SplatData/temple_replay}
$B -b $P/props/blender/wand_hands.blend -P $HERE/blender_turntable.py -- wand shaded $W/blender/wand_shaded 120
$B -b $P/props/blender/wand_hands.blend -P $HERE/blender_turntable.py -- wand wire $W/blender/wand_wire 120
$B -b $P/village/blender/oia_village.blend -P $HERE/blender_turntable.py -- village wire $W/blender/village_wire 150
$B -b $P/village/blender/oia_village.blend -P $HERE/blender_turntable.py -- village shaded $W/blender/village_shaded 150
for d in wand_shaded wand_wire village_wire village_shaded; do
  ffmpeg -v error -y -framerate 30 -i $W/blender/$d/f_%04d.jpg -c:v libx264 -crf 18 -pix_fmt yuv420p -movflags +faststart $W/blender/$d.mp4
done
echo BLENDER_DONE
