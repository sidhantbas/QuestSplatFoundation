# Review of `temple_v07b_repaired.ply` (scripted repair of v07a): GATE A FAILED again

- **Splats:** 684,102. That's v07a's 668,780 unchanged, plus 15,322 copied back from v06 (7,910 attic and 7,412 paving).
- **Built by:** `scripts/repair_merge.py`. The run settings are in `temple_v07b_repaired.ply.pass.json`; the per-splat selection is in `repair_v07b/selection.npz`.
- **Header:** v07a's column order, with no `SplatRenderMode: mip` comment. The splat was trained without mip, so it renders plain.
- **Unchanged:** v06 and v07a are untouched. v07b is a working file, so there is no `temple_final_clean.ply`.

## 1. What was restored

| Part | Rule | Restored |
|---|---|---|
| Attic | Inside the footprint, height 1.12 to 2.00 in the level frame. The top-cornice band measures 1.12–1.34 (density peak 1.25). Nothing above 2.0 was restored. | 7,910 splats (4,945 on the arch block, 2,965 sparse elsewhere in the footprint) |
| Paving: walkway beside the colonnade | thin ground layer, holes in `raw_0520` | 343 |
| Paving: front plaza and lower steps | thin ground layer, holes in `raw_0832`, `raw_0040`, `raw_0857`, `raw_0880` | 5,171 |
| Paving: in front of the side steps | thin ground layer, holes in `raw_0616`, `raw_0640` | 1,898 |

The top and side views are in `repair_v07b/restored_regions_top_side.png`.

**Paving layer: why it isn't ±0.05.**
- The walking camera is only 0.17 units above the ground, so 1 unit is roughly 9 m.
- The litter bin is only about 0.07 units tall, and 64% of its splats sat inside a ±0.05 layer.
- The first trial brought back the bin, the bike rack, the red bush and bench slats.

**The final rule** (`floor_masks.ground_surface`, built from v06):
- **Surface:** a lower-envelope ground/step map, median-filtered so small objects don't lift it.
- **Band:** from 0.04 below to 0.025 above that surface.
- **Object cells excluded:** any ground cell with dense splats standing on it.
- **Colour:** only paving-coloured splats (grey: saturation ≤ 0.12, luminance ≥ 0.2, not a dark needle).
- **Region:** where the named frames show holes, marking only splats within 3 units of the camera.

## 2. Ghost safety check: passed, nothing removed

Sheet: `repair_v07b/ghost_check_sheet.jpg`. Each row shows v06 | v07a | v07b | restored overlay | real frame.

| Item (fixed in v07a) | Frames | In v07b |
|---|---|---|
| Ghost: red shirt | `col_1890` | still fixed (no splat restored in view) |
| Ghost: maroon streak | `raw_0209` | still fixed |
| Ghosts: plaza figures | `col_1854`, `col_1908` | still fixed |
| Haze between columns | `raw_0186`, `raw_0808` | still fixed |
| Branch remnants | `raw_0546`, `raw_0857`, `raw_0880`, `raw_0930` | still fixed. In `raw_0930`, faint attic-zone splats add at most 0.2 alpha in the sky (median 0.02), with no visible branches |
| Trees behind colonnade | `raw_0712`, `raw_0498`, `raw_0040`, `raw_0832` | still fixed |
| Bin and bike rack (must stay removed) | `raw_0520` | still removed |
| Pram ghost | `raw_0904` | no change from v07a |

**Seen but not ghosts:**
- **`raw_0880`:** a few grey streaks of restored front-plaza paving at the lower left. These are low-opacity needle splats, the smeared paving that v06 had there.
- **`raw_0520`:** some darker streaks on the walkway.

## 3. Stage A re-run (A3–A6) against v06

A3: `analysis_v07b/analysis_report.md`.

| Check | v06 (target) | v07a | **v07b** | Result |
|---|---|---|---|---|
| Walls, columns, roof: alpha < 0.9 | 4.78% | 7.87% | **6.27%** | **FAIL** |
| Floor: alpha < 0.9 | 18.64% | 29.14% | **28.71%** | **FAIL** |
| Building PSNR on sky background, median | 21.03 dB | 16.78 | **17.75** | **FAIL** (need ≥ 20.53) |
| Frames dropping more than 0.5 dB | — | 38 / 46 | 34 / 46 | |

v07b is better than v07a in 25 frames and worse in none.

**Attic: fixed.** Before/after crops are in `evidence_before_after.jpg`.

| Frame | v06 | v07a | v07b |
|---|---|---|---|
| `raw_0448` | 26.43 | 15.21 | **26.20** |
| `raw_0474` | 24.28 | 16.36 | **23.89** |
| `raw_0426` | 20.27 | 14.58 | **19.80** |

`raw_0400`'s attic is fixed too, but the frame is still −5.2 dB: its lower half lost the colonnade foreground, and the real "REST ROOMS" sign is gone in v07a.

**Paving: partly fixed.**

| Frame | Hole pixels filled to alpha ≥ 0.5 | Filled to alpha ≥ 0.9 |
|---|---|---|
| `raw_0616` | 83% | 16% |
| `raw_0640` | 64% | 2% |
| `raw_0040` | 53% | 10% |
| `raw_0832` | 50% | 9% |
| `raw_0880` | 39% | 10% |
| `raw_0857` | 36% | 3% |
| `raw_0520` | 34% | 2% |

The restored floor is translucent: the thin-layer rule keeps only part of each paving area's splats.

## 4. Why the gate still fails

**Attribution** of building pixels that are solid in v06 and translucent in v07b (`repair_v07b/deficit_attribution*.json`):

| Pixel class | Splats behind most of the remaining loss |
|---|---|
| Floor | 72% are footprint floor splats v07a removed outside the three named paving areas (47,394 still missing). Of the rest, missing splats outside the footprint box account for about 32% and large (> 0.25) footprint splats for about 20%. |
| Walls, columns, roof | 58% are splats outside the axis-aligned footprint box. The building is rotated about 10° relative to it, so the wing corners and ends fall outside it; this is the 6,390-splat building edge zone. 21% are wall-band splats v07a removed inside the footprint. 12% are large footprint splats. |

**Parts of the target that can't be met by design.** These were removed on purpose but are real objects in the photos, so v06 parity can't be fully reached while they stay removed:
- the bin, bike rack and red bush (`raw_0520`, about −8.5 dB);
- the plaza beyond the colonnade steps (`raw_0378`, −9.9 dB);
- the tree near the low wall (`raw_0354`, −8.4 dB).
