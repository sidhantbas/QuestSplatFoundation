# Stage B0: `temple_v08_region.ply` (automatic region cut of v06). GATE B0 FAILED

## What was built
`temple_v08_region.ply` has **670,934 splats** and is read-only. It is built by `scripts/region_cut.py`: no manual edits, header without mip.

| Part | Rule | Splats |
|---|---|---|
| Building region | Two boxes in the building frame (rotated −9.7° from the level-frame axes), fitted to v06's solid splats with a 0.10 margin, from the crop bottom up to 2.0. **Arch box:** u −1.55…1.55, f −1.06…1.37 (front edge reaches the stage-front steps and railings). **Wing box:** u −3.86…3.86, f −0.51…0.62 (wing corners included). | 554,194 |
| Large splats overlapping the region | Largest axis > 0.25, centre within the region grown by 1 × largest axis. These are the tint layer. | 201 (included above) |
| Ground layer, whole crop box | −0.05 ≤ h − S ≤ +0.06 on the median-filtered lower-envelope surface; surface no higher than ground + 0.35; not in a small object cluster (≤ 60 cells: bin, rack, bush, benches, people); saturation ≤ 0.2 | 116,740 |

The box definitions are in `05_cleaned/building_region.json`. The first attempt is kept as `temple_v08_region_try1_REJECTED.ply`; its object test also caught the curved stage steps.

## Exclusion mask (B0.4)
`scripts/exclusion_mask.py` writes `05_cleaned/exclusion_masks.npz` and `.json`; a preview is in `exclusion_masks_sheet.jpg`.

**Excluded objects** are v06 splats outside the region grown by 0.10 that are either:
- beyond the wing-end steps (|u| > wing end + 0.45, any height: the plaza beyond the colonnade steps); or
- standing on the ground rather than part of it (trees, the red bush, the bin, the bike rack, benches, people).

**Excluded pixels** are those where these splats carry at least 50% of v06's composited weight, dilated by 2 px. The rule was fixed before any results were seen.

## Gate B0 (46 building frames, v06 building pixels, exclusions applied: `gate_B0.json`)

| | v06 | v08 | Change | Limit | Result |
|---|---|---|---|---|---|
| Walls, columns, roof: alpha < 0.9 | 2.61% | 3.33% | +0.72 points | ≤ 0.3 | **FAIL** |
| Floor: alpha < 0.9 | 16.61% | 20.13% | +3.52 points | ≤ 1 | **FAIL** |
| Sky-background PSNR, median | 22.55 dB | 20.38 dB | −2.17 dB | ≥ −0.3 | **FAIL** |

## Why: the gate can't be met while those objects are removed
**Diagnostic:** `diag_v06_minus_excluded.ply` is v06 with **only** the excluded objects taken out, and no cut at all. It fails the same gate by the same amounts.

| | v06 | v06 minus excluded objects only | v08 |
|---|---|---|---|
| Walls, alpha < 0.9 | 2.61% | 3.50% | **3.33%** |
| Floor, alpha < 0.9 | 16.61% | 19.87% | **20.13%** |
| PSNR median | 22.55 | 20.43 | **20.38** |

**Against that reference, v08 would pass all three limits:**
- walls 0.17 points better;
- floor 0.26 points worse (limit 1);
- PSNR 0.05 dB lower (limit 0.3), with a per-frame median difference of 0.00 dB.

The pixel mask misses the removed objects wherever they only *partly* cover a building pixel:
- trees and sky haze behind thin column edges and balustrade gaps;
- distant trees behind a translucent patch of floor;
- haze lying on the paving.

v06 scored those pixels as solid because of the trees behind them.

## Also removed by v08 (not on the deliberate list)
These sit outside the region and stand above the ground layer:
- the stone planters with bonsai at the foot of the front steps (`raw_0904`, `raw_0832`);
- the low rear wall with the brick arch behind the arch block (`raw_0448`, `raw_0354`);
- hedges.

The ground layer also leaves the front-plaza floor patchy (`raw_0857`, `raw_0904`) and the walkway paving thin (`raw_0520`).

Sheet: `v06_vs_v08_sheet.jpg`.
