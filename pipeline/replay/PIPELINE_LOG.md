# Wake the Temple — pipeline log (the "rewind")

Every step from the phone video to the Quest 2 game, with the exact command, its numbers, and
whether it was **re-run** for the film on 12 Dec 2026 or **stored** (taken from the original run's files).
To redo the re-runnable steps and the film in one go: `~/SplatData/temple_replay/replay_all.sh`.

| # | Step | Tool | Status for the film | Key numbers |
|---|---|---|---|---|
| 1 | Frames from the walk video | ffmpeg 9.0.2 | stored (source video not on disk) | 972 frames, 1 every 0.6 s, 1600×900 |
| 2 | Keep the sharpest frame per window | Python (`frames_pipeline.py`) | stored (`frames_report.csv`) | 324 kept, 648 dropped |
| 3 | Structure from motion | COLMAP 4.2.1 | **mapper re-run** on the stored features | 431 images, 117,689 points, 0.53 px |
| 4 | Gaussian splat training | Brush 0.3.0 | **3,000-step replay re-run**; full run stored | replay 121,168 → 209,937 splats in 5 min 44 s; full run 1,000,000 splats |
| 5 | Cleaning passes | Python scripts | stored PLYs, **re-read** for the film | 886,147 → 717,109 splats |
| 6 | Colliders fitted to the scan | Unity 6 | stored (screenshots) | stone overlap 9% → 74% |
| 7 | Wand and village models | Blender 5.2.3 | **turntables re-rendered** | wand 20 parts, 20,444 tris; village 963 meshes, 92,208 tris |
| 8 | Game on the headset | Unity 6 URP + OpenXR, Quest 2 | stored (VRproject.mp4) | — |
| 9 | Frame-rate work | Quest 2 profiling | stored (report Table 2) | flight 6.6 → 38.5 FPS (target 72) |

## 1. Frames (stored)
```
ffmpeg -hwaccel videotoolbox -i 00_source/Temple.mp4 -an \
  -vf "fps=5/3,scale=1600:-2:flags=lanczos,showinfo" -fps_mode passthrough \
  -c:v mjpeg -q:v 2 -qmin 1 -pix_fmt yuvj420p 01_frames_raw/raw_%04d.jpg
```
972 frames, one every 0.6 s. A second pass at 5 fps over 03:00–03:24 gave the 107 `col_*` colonnade frames.

## 2. Frame selection (stored)
- Sharpness = variance of the 3×3 Laplacian on the 1600×900 greyscale frame.
- Windows of 3 frames (1.8 s); the sharpest frame in each window is kept → **324 kept**.
- Per-frame scores: `~/SplatData/temple/frames_report.csv`. The film shows windows 40–47 with their real scores.

## 3. COLMAP (mapper re-run)
Stored, from the original run:
```
colmap feature_extractor --database_path 03_colmap/database.db --image_path 02_frames_selected \
  --ImageReader.camera_model OPENCV --ImageReader.single_camera 1 \
  --FeatureExtraction.use_gpu 0 --FeatureExtraction.max_image_size -1 --SiftExtraction.max_num_features 8192
colmap sequential_matcher --database_path 03_colmap/database.db --FeatureMatching.use_gpu 0 \
  --SequentialMatching.overlap 10 --SequentialMatching.quadratic_overlap 1 --SequentialMatching.loop_detection 0
```
Re-run for the film (same database, copied):
```
colmap mapper --database_path replay.db --image_path images_with_colonnade --output_path colmap_out \
  --Mapper.snapshot_path colmap_snapshots --Mapper.snapshot_frames_freq 10
```
- Model used by the game: `sparse_with_colonnade/0`: **431 / 431 images, 117,689 points, mean reprojection error 0.529 px**.
- Replay result (12 Dec, re-run): **431 / 431 images registered, 107,092 points, 0.514 px**, one model, 42 snapshots saved. The stored model (117,689 points) was built differently: the 107 colonnade frames were added to the 324-frame model in four rounds of `image_registrator` + `point_triangulator`, then filtered. Running the mapper once from scratch registers all 431 images with similar accuracy but triangulates about 10,000 fewer points.
- Original runtimes: extraction 36 s, matching 91 s, mapping 97 s (324-image model).
- In the film, points appear in **capture order** (each point at the first frame that sees it). That is a visual ordering of the final model, not the mapper's own registration order.

## 4. Brush training
Replay (re-run, 12 Dec):
```
brush brush_dataset --total-steps 3000 --export-every 250 --export-path brush_exports \
  --export-name 'step_{iter}.ply' --max-resolution 1280 --eval-every 100000 --seed 42
```
5 min 44 s on the Mac. Splats per export: 250: 121,168 · 1,000: 133,266 · 2,000: 164,152 · 3,000: 209,937.

Full run (stored, 2 Dec): `--total-steps 30000 --max-splats 1000000`, 45 min 47 s → `temple_master.ply`, 1,000,000 splats.

## 5. Cleaning (stored files, re-read)
| File | Rule | Splats |
|---|---|---|
| temple_master.ply | trained | 1,000,000 |
| v01_crop | crop to the site box | 886,147 |
| v02_opacity | remove opacity < 0.02 | 862,030 |
| v04_needles | remove longest/middle axis > 100 | 843,168 |
| v06_croptop | crop the top to z = 2.4 | 828,138 |
| v08b_region | cut to the building region + ground layer | 717,109 |

The Quest build uses a later 75,000-splat version (report Table 2).

## 6. Colliders (stored)
Colliders fitted to the scan: stone/collider overlap **9% → 74%**; body-height coverage 15% → 80% (`DEV_LOG.md`).

## 7. Blender (turntables re-rendered)
```
Blender -b wand_hands.blend  -P blender_turntable.py -- wand    shaded|wire <out> 120
Blender -b oia_village.blend -P blender_turntable.py -- village shaded|wire <out> 150
```
`render_blender_all.sh` runs all four and encodes MP4s. Blender 5.2.3 headless, EEVEE (shaded) / Workbench (wire), 1920×1080, 30 fps. Total 6 min 50 s.

## 8–9. Game and performance (stored)
| Build | Change | Flight FPS |
|---|---|---|
| v8 | test camera drew the scene twice | 6.6 |
| v8.1 | removed the test camera | 16.5 |
| v8.2 | lighter preset, 150,000 splats | 29.7 |
| v8.6 | 75,000 splats, per-version settings | 38.5 |

## The film
- Project: `media/linkedin-video/buildfilm/` (HyperFrames). `build_scenes.py` writes every scene on the 124 BPM grid.
- 3D shots are drawn with Three.js from the real data: `~/SplatData/temple_replay/export_viz_data.py` (seeded sampling: 70,000 COLMAP points, 160,000 cleaning splats, 60,000 per training export).
- Music: the game's own 124 BPM loop (`Assets/Audio/Journey/music_loop_124.wav`). Swap `assets/audio/music.wav` for another licensed track.
