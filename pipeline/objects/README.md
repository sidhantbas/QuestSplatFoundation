# objcap: photos or video of an object → photoreal 3D asset

The Gaussian splat is the asset you look at. The mesh is only a helper (collision, physics, shadows).

```
tools/venv-ml/bin/python scripts/objcap.py --video clip.mp4 --out runs/NAME            # phone video
tools/venv-ml/bin/python scripts/objcap.py --images DIR --sparse COLMAP_DIR --out runs/NAME
```
`--point x y` picks the subject (normalized, default the frame centre). Each step skips itself if its output exists.

| Step | What it does | Tool |
|---|---|---|
| frames | sharpest of every 3 frames at `--fps` (default 3) | ffmpeg |
| cameras | camera poses + undistortion | COLMAP |
| masks | cuts the subject out of every frame (on-device, nothing downloaded) | Apple Vision "lift subject", `scripts/subject_masks.swift` |
| dataset | photo + mask → transparent PNG | `scripts/make_rgba_dataset.py` |
| splat | Brush, transparent mode: only the object is learned | Brush 0.3.0 |
| mesh | TSDF fusion of splat renders → coloured mesh (helper) | `scripts/splat_to_mesh.py` |
| quest | second Brush training capped at 100k splats (start points thinned so the cap holds) | Brush |
| realism | held-out photos: PSNR / SSIM / silhouette IoU of every splat | `scripts/realism_report.py` |

`scripts/turntable.py` renders new viewpoints around the object.

## First test: Tanks and Temples "Truck" (251 photos, truck in a busy street, poses supplied)

| Output | Splats | PSNR | SSIM | Silhouette IoU | Time |
|---|---|---|---|---|---|
| `runs/truck/splat/truck_15000.ply` | 286,105 | 23.1 | 0.911 | 0.982 | 6 min |
| `runs/truck/splat/truck_quest_15000.ply` | 100,000 | 23.2 | 0.899 | 0.983 | 5 min |
| `runs/truck/mesh/truck_mesh.ply` (+ .obj) | 299k vertices | helper only: shape right, surface fuzzy | | | 1.5 min |

Masks for all 251 photos took 8.5 s. Where a per-frame mask was wrong (a second truck behind, thin mirror arms cut off),
the 3D training averaged the error out. Sheets: `runs/truck/vision_masks_sheet.jpg`, `realism.jpg`,
`turntable_full_vs_quest.jpg`.

**Not yet tested:** the video → COLMAP path on a real phone clip. The SAM2 install (click-to-track segmentation) was
blocked by a permission check; Apple Vision replaces it.
