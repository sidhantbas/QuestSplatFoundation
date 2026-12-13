# temple: Gaussian-splat data preparation

Stage: **data preparation only** (frames + COLMAP sparse reconstruction). No training has been run.
Prepared 2026-12-02 on an Apple M4 Pro (14 cores, 48 GB), macOS 26.7.1.

## Tool versions

| Tool | Version |
|---|---|
| FFmpeg / ffprobe | 9.0.2 (Homebrew) |
| COLMAP | 4.2.1 (Homebrew `4.2.1_5`, built **without GPU support**; SIFT runs on the CPU) |
| Python | 3.13.1, numpy 2.4.4, Pillow 12.0.0 (OpenCV not used) |
| SQLite | 3.45.3 (inspecting `database.db`) |

## Source

`00_source/Temple.mp4` is a symlink to `/Users/sid/Downloads/Temple.mp4`. The original file is never modified.

| Property | Value |
|---|---|
| Container / codec | MP4, H.264 High, yuv420p (full range), BT.709, about 94.8 Mbit/s, no audio |
| Resolution | 3840×2160, no rotation flag |
| Frame rate | 29.97 fps (30000/1001), 17,475 frames |
| Duration | 583.08 s (9 min 43 s) |
| Size | 6,908,603,466 bytes |

## Layout

```
00_source/            symlink to the original video
01_frames_raw/        972 extracted candidates + extract_log.txt (ffmpeg showinfo: exact pts_time per frame)
02_frames_selected/   324 keepers (file names kept from 01, e.g. raw_0123.jpg)
02_frames_colonnade/  120 extra frames, 03:00-03:24, one every 0.2 s (col_NNNN.jpg, NNNN = label time in 0.1 s units),
                      plus colonnade_frames.csv and extract_log.txt
03_colmap/            database.db + sparse/0: the ORIGINAL model, untouched
                      sparse_fragment_unused/: the 4-image fragment
                      database_with_colonnade.db + sparse_with_colonnade/0: the CHOSEN model (see below)
                      images_with_colonnade/: relative symlinks to the 324 + 107 images in the chosen model
                      sparse_txt/, sparse_with_colonnade_txt/: TXT exports; logs/, colonnade_work/: logs and intermediate models
04_training/ 05_cleaned/ 06_quest/   empty, for later stages
scripts/              select_frames.py, colmap_report.py
frames_report.csv     one row per raw frame: timestamp, sharpness, kept/dropped and the reason
```

## Settings

**1. Frame extraction (ffmpeg)**
```
ffmpeg -hwaccel videotoolbox -i 00_source/Temple.mp4 -an \
  -vf "fps=5/3,scale=1600:-2:flags=lanczos,showinfo" -fps_mode passthrough \
  -c:v mjpeg -q:v 2 -qmin 1 -pix_fmt yuvj420p 01_frames_raw/raw_%04d.jpg
```
That is one frame every 0.6 s, evenly across the whole video, giving 972 frames. Each is 1600×900, downscaled with
Lanczos, and saved as a JPEG at quality 2 (the high-quality end of FFmpeg's scale).

**2. Selection** (`python3 -I -B scripts/select_frames.py /Users/sid/SplatData/temple`)
- **Sharpness:** variance of the 3×3 Laplacian `[[0,1,0],[1,-4,1],[0,1,0]]` on the full 1600×900 greyscale frame.
  This is the same kernel as `cv2.Laplacian(ksize=1)`.
- **Even coverage:** the candidates are split into windows of 3 consecutive frames (1.8 s each), and the sharpest frame
  in each window is kept. That gives 324 windows; the 648 frames that weren't sharpest in their window are dropped.
- **Blur:** a window winner is dropped only if its sharpness is below `0.45 ×` the median of the ±10
  neighbouring winners **and** below `0.6 ×` the lower of its two adjacent winners. In other words, it must be a
  short dip, which is how shake blur behaves. The first version used the median test alone. It flagged 7 frames,
  but inspection showed they were sharp views of low-texture content (sky, plain walls) and dropping them left an
  8.4 s hole. With the dip rule, no winner was dropped for blur.
- **Near-duplicates:** a frame is dropped if the mean absolute difference between its 64×36 greyscale thumbnail
  and the previous keeper's is below 2.5 (on a 0–255 scale). None were dropped: the smallest difference between
  consecutive keepers was 3.91, a visibly different viewpoint.
- **Result:** 324 frames kept. They are 1.8 s apart on average and never more than 3.0 s apart. Sharpness of all
  candidates: median 932, 10th percentile 440.

**3. COLMAP 4.2.1** (run from this folder; logs are in `03_colmap/logs/`)
```
colmap feature_extractor --database_path 03_colmap/database.db --image_path 02_frames_selected \
  --ImageReader.camera_model OPENCV --ImageReader.single_camera 1 \
  --FeatureExtraction.use_gpu 0 --FeatureExtraction.max_image_size -1 --SiftExtraction.max_num_features 8192
colmap sequential_matcher --database_path 03_colmap/database.db --FeatureMatching.use_gpu 0 \
  --SequentialMatching.overlap 10 --SequentialMatching.quadratic_overlap 1 --SequentialMatching.loop_detection 0
colmap mapper --database_path 03_colmap/database.db --image_path 02_frames_selected --output_path 03_colmap/sparse
```
- **Camera:** one OPENCV camera (focal length, principal point, k1, k2, p1, p2) shared by all frames, because it is a
  single video stream.
- **Loop detection:** off. It needs a vocabulary-tree file that COLMAP would download outside this folder.
- **Mapper:** default settings. Multiple models are allowed, so a split shows up.
- **Run times:** extraction 36 s, matching 91 s, mapping 97 s.

## Results

| Metric | Value |
|---|---|
| Frames registered (main model, now `sparse/0`) | **317 / 324 = 97.8%** |
| 3D points | **91,821** (504,207 observations, mean track length 5.49) |
| Separate models | **2**. The main model is now `sparse/0`. The other is a 4-image, 16-point fragment, now `sparse_fragment_unused` (raw_0005/0009/0011/0013, 2.4–7.2 s), whose images are **all also registered in the main model** |
| Mean reprojection error | **0.52 px** (main model) |
| Unregistered stretch | **03:06.0 – 03:17.4** (186.0–197.4 s): raw_0311, 0314, 0318, 0319, 0322, 0327, 0330 |

The unregistered frames are sharp (Laplacian variance 567 to 1911) and have 1.6k to 7.6k keypoints each, so blur
is not the cause. They were shot walking through the colonnade, among identical, evenly spaced, horizontally ribbed
columns, at close range and often against bright sky. That most likely gives repetitive, ambiguous matches and
fast parallax changes.

**Model folders renamed (2026-12-02).** COLMAP had written the fragment as `sparse/0` and the main model as
`sparse/1`. Most trainers read `sparse/0` by default, so they would have picked up the fragment. Renames:

| Before | After |
|---|---|
| `03_colmap/sparse/0` (4-image fragment) | `03_colmap/sparse_fragment_unused` |
| `03_colmap/sparse/1` (main model) | **`03_colmap/sparse/0`** |
| `sparse_txt/0` | `sparse_txt_fragment_unused` (text export, renamed to match) |
| `sparse_txt/1` | `sparse_txt/0` (text export, renamed to match) |

After the rename, `sparse/0` was checked again: 317 images, 91,821 points, 0.52 px.

Trainers that expect PINHOLE cameras will also need the images undistorted first (`colmap image_undistorter`).

## Note on timestamps

FFmpeg's `fps` filter labels each output frame with the start of its time slot, but it actually takes the **last**
source frame in that slot. This was verified by decoding the source frames directly and matching them pixel for pixel:
- `raw_*` frames (0.6 s slots) are really about **+0.28 s** after the time in `frames_report.csv`. For example,
  `raw_0302` is labelled 180.6 s and is the source frame at 180.881 s.
- `col_*` frames (0.2 s slots) are about **+0.08 s** after their label.

The video starts at time 0.066 s. All timestamps here are accurate to within ±0.3 s. Because of this alignment, every
third `col_` frame is the exact same image as a `raw_` frame. The 13 that duplicate frames already in
`02_frames_selected/` were left out of registration. They are `col_1814, 1826, 1838, 1862, 1880, 1904, 1910, 1928,
1958, 1976, 1994, 2000, 2018`.

## Colonnade densification (2026-12-02)

Goal: fill the unregistered stretch at 03:06–03:17 without re-running the whole reconstruction.

**Extraction:** `ffmpeg -hwaccel videotoolbox -ss 180 -i 00_source/Temple.mp4 -t 24 -an -vf
"fps=5,scale=1600:-2:flags=lanczos,showinfo" -fps_mode passthrough -c:v mjpeg -q:v 2 -qmin 1 -pix_fmt yuvj420p`.
That gave 120 frames. 107 were used; the other 13 are the duplicates listed above.

**Registration into the existing model.** Everything ran on copies, so `database.db` and `sparse/0` are untouched.
1. Copy `database.db` to `database_with_colonnade.db`.
2. `feature_extractor` on the 107 new images only, using `--ImageReader.existing_camera_id 1` (the same camera)
   and the same SIFT settings as before.
3. `matches_importer` with a custom list of 1,966 pairs (`colonnade_work/pairs.txt`). Each new frame is paired with
   its 10 neighbours on either side among the new frames, and with every selected frame within ±8 s.
4. `image_registrator` on `sparse/0`, then `point_triangulator --clear_points 0`, then `bundle_adjuster`. One pass
   registered only 42 new frames, all at the window edges; the gap itself stayed empty.
5. Three more rounds of `image_registrator` + `point_triangulator`. The registered area grew into the gap:
   392, then 410, then 431 images.
6. `bundle_adjuster`, then `point_filtering` (`--max_reproj_error 4 --min_tri_angle 1.5`, run twice), with a
   bundle adjustment in between. Two degenerate points (error over 100 px) had made the reported mean error
   meaningless; filtering removed them.

Total compute was about 4 minutes, against a 30-minute time box.

| | Original `sparse/0` | **Chosen `sparse_with_colonnade/0`** |
|---|---|---|
| Registered | 317 / 324 (97.8%) | **431 / 431 (100%)**: all 107 colonnade frames + all 324 selected frames |
| 3D points | 91,821 | 117,689 |
| Mean reprojection error | 0.52 px | **0.53 px** |
| Unregistered stretch | 186.0–197.4 s | none |

**Decision: use `sparse_with_colonnade/0`.** Registration improved and the error stayed well under the 1.0 px limit.
For training, use it with `03_colmap/images_with_colonnade/`.

**Caveats:**
- Camera positions follow a smooth walking path, but with two local defects:
  - At about 187.3 s, one frame is slightly misplaced (`col_1872`). It is involved in most of the removed bad points.
  - At about 192.6–195.8 s, poses jitter from frame to frame by about 0.02–0.04 units, roughly 1–2% of the typical
    distance from camera to scene.
- Consecutive frames in the colonnade matched with 1,000–4,000 inliers. COLMAP classed many of these pairs as
  planar/panoramic, meaning little translation between them, and the area has repetitive columns.
- Expect the colonnade to be somewhat softer than the rest of the splat.

## Disk check before training (2026-12-02)

Free space was first **20.4 GB (19.0 GiB)**, too close to the 20 GB threshold to start. With the owner's approval,
the intermediate models in `03_colmap/colonnade_work/` were deleted: `orig_filt`, `registered`,
`single_pass_model`, `triangulated`, and `iter1`–`iter3`, about 1.5 GB in total. The logs, `pairs.txt` and
`new_images.txt` were kept. Free space went to **22.1 GB (20.6 GiB)**, and training then started. After training,
**20.7 GB** was free.

## Training (Brush, 2026-12-02)

**Tool:** Brush **v0.3.0** (`brush-app-aarch64-apple-darwin`, from GitHub releases; SHA-256 verified
`65b26313…048c`). It is installed at `tools/brush-v0.3.0/`.

**Input:** `04_training/dataset/`, made with `colmap image_undistorter` from `03_colmap/sparse_with_colonnade/0` +
`03_colmap/images_with_colonnade/`. It has 431 undistorted images at 1629×909 and a PINHOLE camera
(fx 971.06, fy 974.59). The model is in `sparse/0`.

**Command** (run from `04_training/`):
```
../tools/brush-v0.3.0/brush-app-aarch64-apple-darwin/brush_app dataset --with-viewer \
  --total-steps 30000 --max-splats 1000000 --eval-split-every 8 --eval-every 15000 --eval-save-to-disk \
  --export-every 15000 --export-path . --export-name "temple_{iter}.ply" --seed 42
```
All other settings are Brush defaults: SH degree 3, splat growth stops at step 15,000, max resolution 1920.
A first headless run was stopped after about 107 s and restarted with the same settings plus `--with-viewer`, so the
training could be watched live.

**Results:**

| | |
|---|---|
| Training time | **45 min 47 s** (17:37:05 → final export 18:22:52 UTC; includes both evaluations and the live viewer) |
| Final splat count | **1,000,000** (the cap was already reached by step 15,000) |
| `temple_master.ply` | **236,001,552 bytes (225 MiB)**. Byte-identical copy of `temple_30000.ply`, set **read-only** (`chmod 444`). 59 float properties per splat, including SH degree 3 |
| Checkpoints | `temple_15000.ply`, `temple_30000.ply` |
| Held-out PSNR | **22.57 dB** at step 30,000 (22.33 dB at step 15,000), mean over 54 held-out images (every 8th) |

PSNR is computed by `scripts/eval_psnr.py`. It compares Brush's eval renders (`eval_<step>/*.png`) against the
undistorted ground-truth frames, per image over RGB, then takes the mean. Brush 0.3.0 printed nothing to the log, so
this is the reported figure. Per-image values are in `psnr_15000.csv` and `psnr_30000.csv`.

| Held-out subset | Count | PSNR at step 30,000 |
|---|---|---|
| raw frames, whole walk | 40 | 22.19 dB |
| colonnade frames, 03:00–03:24 | 14 | 23.66 dB |
| colonnade frames inside the old gap | 8 | 19.99 dB |

The lowest scores are `col_1926` (9.73 dB) and `col_1872` (15.18 dB). These are the frames flagged for pose errors
during colonnade registration. `col_1926` renders the scene correctly, but from a viewpoint about a column-width
off. Its PSNR reflects a wrong camera pose, not bad reconstruction. It was held out, so it did not train the model.

**Screenshots** (`04_training/screenshots/`): each puts the step-30,000 render next to the ground-truth frame, from
held-out views.

| File | View | PSNR |
|---|---|---|
| `1_front_arch_raw_0832.jpg` | Front of the arch | 23.68 dB |
| `2_side_colonnade_exterior_raw_0209.jpg` | Outside of the colonnade | 23.55 dB |
| `3_inside_colonnade_col_1908.jpg` | Inside the colonnade | 24.53 dB |
| `diag_worst_frame_col_1926.jpg` | The pose-error frame | 9.73 dB |
| `overview_9_heldout_views.jpg` | Nine held-out views on one sheet | — |

The splat has **not** been cleaned or edited.

## Cleaning (2026-12-02)

All passes run with `scripts/clean_splat.py`, in the level frame from `05_cleaned/analysis/analysis_report.json`. Each pass
reads the previous accepted version and writes a new file; `04_training/temple_master.ply` is unchanged (SHA-256 `a48a3d50…40d2`).

**Evaluation:** `scripts/render_splat.py` is a CPU renderer (numba) validated against Brush's own eval renders: about 59 dB
agreement, and per-frame PSNR within 0.008 dB. `scripts/eval_version.py` / `scripts/run_pass_eval.sh` renders the 54 held-out
frames, compares each version with the previous one, and saves the standard comparison views.

**Quality gate:** a fixed building mask (`05_cleaned/building_mask.npz`, made by `scripts/building_mask.py`) covers pixels that
are solid in v01 and unchanged by the crop. Building frames are those where at least 50% of pixels are building pixels: 46 of 54.
The far-field frames `raw_0064, 0162, 0233, 0258, 0569, 0616, 0640, 0786` are excluded.

| Version | Splats | File size | Median PSNR, all 54 | Median PSNR, 46 building frames | Building-mask median | Result |
|---|---|---|---|---|---|---|
| master | 1,000,000 | 236.0 MB | 22.22 | — | — | — |
| v01 crop | 886,147 | 209.1 MB | 14.58 | 14.84 | 23.85 | baseline (sky and trees removed) |
| v02 opacity < 0.02 | 862,030 | 203.4 MB | 14.51 | 14.87 (+0.03) | 23.75 (−0.10) | accepted |
| v03 largest axis > 1.0 | 861,787 | 203.4 MB | 13.55 | 13.59 (−1.28) | 22.22 (−1.52) | **rejected** |
| v04 largest/middle > 100 | 843,168 | 199.0 MB | 14.51 | 14.87 (−0.00) | 23.70 (−0.05) | **final**, read-only |
| v05 SOR k=16, 3σ | 832,477 | 196.5 MB | 8.04 | 8.22 (−6.65) | 14.84 (−8.86) | **rejected** |

The two rejected passes are kept as `*_REJECTED.ply`, with matching `analysis_*_REJECTED/` folders. Both removed the large,
sparse sky-backdrop splats just behind the building, which left dark voids in the sky.

## Stage B0: automatic region cut (2026-12-02/03)

`scripts/region_cut.py` cuts v06 to a building-aligned region plus a thin ground layer; no manual edits.

- **Building region:** two boxes in the building frame (`05_cleaned/diagnostic/building_frame.npz`, rotated −9.7°
  from the level-frame axes), fitted to v06's solid colonnade and arch splats with a 0.10 margin, up to 2.0. The
  arch box takes in the attic and the stage-front steps and railings; the wing box takes in the wing corners.
  Large splats (> 0.25) that overlap the region are kept; they tint the building.
- **Ground layer:** the thin floor/step surface across the whole crop box: −0.05 ≤ h − S ≤ +0.06 on a
  median-filtered low-envelope ground map (`floor_masks.ground_surface`). It skips small object clusters standing on
  the ground (bin, bike rack, benches, people; up to 60 cells), and saturated colours (green benches, maroon bush).
- **Keep boxes (v08b):** the four stone planters with bonsai at the foot of the front steps, the low rear wall with
  the brick arch behind the arch block, and olive-green hedges next to the building. All are fitted automatically.

| File | Splats | Result |
|---|---|---|
| `temple_v08_region_try1_REJECTED.ply` | 635,945 | first cut; its object test also removed the curved stage steps |
| `temple_v08_region.ply` | 670,934 | gate failed against v06; reference later changed (below) |
| **`temple_v08b_region.ply`** | **717,109** | **gate B0 passed**; read-only, no mip flag. Stencil source and fallback handoff file |

**Fair gate:** `scripts/exclusion_mask.py` builds `05_cleaned/exclusion_masks.npz`. These are pixels where things
removed on purpose (plaza beyond the colonnade steps, trees, bush, bin, bike rack, benches, people) carry at least
50% of v06's image; they are ignored in every comparison. The B0 reference is
`05_cleaned/analysis_v08/diag_v06_minus_excluded.ply`: v06 with only those objects removed (owner's decision; final
gate definition). `scripts/gate_compare.py` compares two renders on v06's building pixels minus the exclusions.

| Gate B0 (46 frames) | Reference | v08b | Change | Limit |
|---|---|---|---|---|
| Walls/columns/roof, alpha < 0.9 | 3.50% | 3.27% | −0.22 points | ≤ +0.3 |
| Floor, alpha < 0.9 | 19.87% | 19.53% | −0.34 points | ≤ +1 |
| Sky-background building PSNR, median | 20.43 dB | 20.69 dB | +0.26 dB | ≥ −0.3 |

Before/after crops of the keep boxes: `05_cleaned/analysis_v08b/keep_boxes_before_after.jpg`.

## Stage B: refine at 2400 px with stencil images (2026-12-03)

- **Frames:** `scripts/extract_2400.sh` re-extracted the same 431 training frames from the 4K source at 2400×1350
  (`02_frames_2400/`; downscaled they match the originals at 40.6–43.2 dB). `scripts/scale_colmap.py` made
  `03_colmap/sparse_2400/0` (intrinsics and keypoints ×1.5, poses unchanged). Verified on 5 frames
  (`03_colmap/verify_2400.txt`): reprojection 0.63–0.90 px, image patches match within a median 0–1 px.
  Undistorted: `04_training/dataset_2400_undist/` (PINHOLE 2445×1364).
- **Dropped frames (11):** reprojection error > 2× the median (`03_colmap/per_image_reproj_1600.csv`): col_1870,
  col_1872, raw_0033, raw_0173, raw_0769, raw_0804, raw_0874, raw_0888; off the walking path like col_1926
  (`scripts/pose_outliers.py`, ≥ 4× the median path deviation): raw_0298, col_1926, col_1930.
- **Stencil (`scripts/stencil_rgba.py`):** v08b alpha from each camera > 0.5, closing (radius 5 px), floor and steps
  forced solid, feathered 1.2 px → `02_frames_rgba/` (421 RGBA PNG), contact sheet `02_frames_rgba_contact_sheet.jpg`.
  The Brush dataset `04_training/dataset_rgba/` names images so the original held-out frames stay in Brush's held-out
  slots (sorted index % 8 == 0); `image_order.csv` maps names.
- **Person masks:** skipped. Brush 0.3.0 cannot combine transparent images with an ignore-mask folder.
- **Training:** Brush 0.3.0 transparent mode, `--max-resolution 2445 --max-splats 1000000 --eval-split-every 8`,
  30,000 steps, from the COLMAP points (Brush has no PLY init); 68 min. → `04_training/temple_refined.ply` (read-only).

**Gate B (refined vs v08b, 46 held-out frames, exclusions applied; `05_cleaned/analysis_refined/b7/`):**

| | v08b | refined |
|---|---|---|
| Building PSNR, sky background, median | 20.69 dB | **23.01 dB** |
| Walls/columns/roof alpha < 0.9 | 3.27% | **1.97%** |
| Floor alpha < 0.9 | 19.53% | **1.64%** |
| Zoom crops (4×, 2445 px) | — | sharper on stage door and plaza floor, equal on column edge and dome (gradient metric favoured v08b on 3/4, driven by v08b noise; PSNR vs photo higher for refined on 3/4) |
| Splats outside the region | 156 | 29,792 (3%) |

**Handoff choice: refined.** Viewed from the VR start point, the uncut refined splat had fog: floaters regrown in open
air near the camera path, invisible from the training views. It was cut to the v08b region + ground layer (±0.08),
removing 34,552 splats (3.5%) → **`04_training/temple_refined_cut.ply` (965,448 splats, read-only) = HANDOFF FILE**.
Gate B was measured on the uncut file.

## Detail pass (2026-12-03)

- **Edge score** (`scripts/edge_score.py`): Canny edges of renders against the real held-out photos (building pixels,
  exclusions applied, 2 px tolerance) → recall, precision, F1, plus building PSNR. `--gains` compares against
  exposure-corrected photos.
- **Colour consistency** (`scripts/normalize_exposure.py`): per-frame RGB gains (median render / photo on solid pixels),
  smoothed along the walk, applied to the RGBA training images → `02_frames_rgba_norm/`, `04_training/dataset_rgba_norm/`.
  Frame-to-frame brightness varied ~12% (gains 0.91–1.60).
- **Perceptual (LPIPS) loss:** unusable in Brush 0.3.0 on Metal (asks for a 7–8 GB buffer even at 640 px).
- **Detail retrain:** Brush on the colour-normalised RGBA set, 40,000 steps, `--ssim-weight 0.4 --max-splats 2000000
  --growth-stop-iter 20000 --max-resolution 2445`; 2 h 14 min → `04_training/temple_detail.ply` (2M splats),
  `temple_detail_cut.ply` (1.93M, floaters cut like refined_cut), `temple_detail_core.ply` (1.69M, playground trim).
- **Column rebuild** (`scripts/column_instancing.py`, copy the best-captured column to the weaker ones): rejected,
  edge F1 0.827 → 0.805 and PSNR 21.8 → 19.2 dB (copies do not line up with the real columns).

| (45 held-out frames) | refined_cut | detail_cut |
|---|---|---|
| Edge recall / precision / F1, raw photos | 0.849 / 0.843 / 0.827 | **0.880** / 0.820 / **0.835** |
| PSNR, raw photos | **21.8 dB** | 20.2 dB (colour normalised, no longer matches each photo's exposure) |
| Edge F1 / PSNR, colour-corrected photos | 0.830 / 22.7 dB | **0.860** / 22.5 dB |

Crops: `05_cleaned/detail/zoom_current_vs_detail.jpg`.

## Deblob + walkable colliders (2026-12-03)

### Deblob: `scripts/deblob.py` (input .ply -> NEW .ply + JSON report; reusable on any retrain in this COLMAP frame)

Evidence per splat (`scripts/splat_contrib.py`, training views only: all images except the held-out every-8th and
the 11 pose outliers): largest per-pixel weight, total weight, weight in front of the pixel's surface, and weight
over pixels that are **sky in the real photo** (`scripts/sky_mask.py`: bright, unsaturated, smooth, connected to the
top border, eroded 4 px). Cached per input (`--contrib`), `--view-step 2` halves the time.

Default rules (`sky,attic,above,cap`):
- **sky**: haze seen against the photo sky (>= 50 % of its weight on sky and never dominant, or >= 80 % on sky, or
  sky-coloured white/grey with >= 30 % on sky). Removes the big white blobs beside the attic and over the wings.
- **attic**: the attic top plane and rectangular footprint are fitted to the photos' sky silhouettes
  (`scripts/attic_fit.py`, 24 training photos; h = 1.8275 + 0.02 u + 0.10 f aligned, u -1.3175..1.375,
  f -0.8675..0.795 building units; depends only on cameras + photos). Removed: everything above the plane + 0.025
  unless dominant and not over sky (floodlights), the never-dominant roof smear deep inside the footprint, and the
  white fringe on the top edge.
- **above**: anything higher than the attic plane over the whole building, and higher than the wing balustrade top
  (measured per input) + 0.06 over the wings, unless dominant and not over sky.
- **cap**: 10,108 flat opaque splats in the attic stone colour at the top plane (inset 0.15, 0.02 below it): closes
  the never-seen roof from above without showing from below.
- Optional rules `front`, `faint`, `unseen`, `colgap` were measured and rejected (front: F1 -0.010, PSNR -0.83;
  faint: PSNR -0.05; colgap (haze between the columns): col_1818 -9 dB, the "haze" is the background seen between
  the columns).

| file | splats | edge F1 | building PSNR |
|---|---|---|---|
| `temple_core.ply` (baseline) | 855,494 | 0.8125 | 19.692 |
| `temple_core_deblob.ply` (sky, attic, above, cap) | 858,210 (-7,392 +10,108 cap) | 0.8121 | 19.621 |
| `temple_core_deblob_skyonly.ply` (sky) | 852,424 | 0.8125 | 19.700 |

The full version misses the gate by 0.0004 F1 / 0.07 dB: `edge_score.py` composites renders over near-white
(247,250,255), the colour of the overcast photo sky, so white haze on the attic edge costs nothing there and its
removal can only lose points (the loss is concentrated in raw_0448 / raw_0474 / raw_0426, which look at the attic).
Against the Unity sky (blue) the same haze is the most visible blob in the scene. Sheets (over the blue sky):
`05_cleaned/deblob/before_after_temple_core.jpg`, `05_cleaned/deblob/top_before_after_temple_core.jpg`.

### Walkable colliders: `scripts/walkable_geometry.py` -> Unity `Assets/Walkable/walkable_geometry.json`

Unity metres via the Temple transform. Floor height field (0.1 m cells: strongest layer of an opacity-weighted,
flatness-weighted height histogram, multi-scale fill, pits/bumps fixed), walkable region = cells connected to the
building, stage-house interior behind the niche wall excluded. Stairs fitted as uniform staircases (colonnade front
stairs both wings, right end stairs; vertical risers, max riser 16.5 cm). Blockers: 24 column capsules (rings of
vertically continuous opaque splats), wall boxes (piers, wall faces, door frame), the niche back wall (circle fit,
r 8.04 m). Outer edges ramp (<= 30 deg) down to the Playground ground. Check: `scripts/walkable_check.py`.
Unity side: `Assets/Editor/Walkable/WalkableBuilder.cs` (Tools > Walkable > Build colliders / Set up locomotion /
Toggle debug view / Verify), `Assets/Walkable/WalkableDebugView.cs`.

## Backstage door (2026-12-03)

The stage door at the back of the niche now opens into a built room: Unity `Assets/Backstage`, with
**Tools ▸ Backstage ▸ Build room**.

- **Door.** Measured from an orthographic render: x −0.59..0.75, y 1.72..3.75 (Unity metres). The niche back wall
  face is at z ≈ −1.66.
- **Finding.** The niche back wall is a stack of faint, large, flat splats. Behind it, the unfilmed stage house is
  fog. Once the room was built, those splats fogged the interior. Close to the camera, their projection smeared a grey
  veil over the doorway. Deleting them made the wall see-through or blotchy from the stage.
- **Fix: a helper mesh.** An opaque curved backing (r 8.19 m about the niche axis), textured with a capture of the
  splat wall from the axis (`scripts/niche_backing_capture.md`, `scripts/niche_backing_stitch.py`).
- **Splat chain.** Each step writes a new file; reports are in `05_cleaned/door/`.

  | Step | What it does | Count |
  |---|---|---|
  | `scripts/door_cut.py` | Door panel, room volume and veils removed | 502 splats |
  | `scripts/backing_cull.py --front-sheets 9` | Hidden fill behind the backing removed, plus large sheets within 9 m of the door | 5,463 + 602 |
  | `scripts/room_clear.py --sigma 3` | Splats whose Gaussian reaches into the room, doorway or approach shrunk about their centre | 304 |

  → `temple_core_deblob_top4_backstage.ply` (841,215 splats; in the Unity scene). `temple_core_deblob_top4.ply` is
  unchanged.
- **Rejected.**
  - A flat unlit "skin" behind the wall: it showed as a lighter rectangle from the terrace.
  - Deleting all large splats near the door without a backing: the wall went blotchy.
  - 7.5° capture strips: they left visible seams.
