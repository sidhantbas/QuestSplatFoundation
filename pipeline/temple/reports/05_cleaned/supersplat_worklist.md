# SuperSplat worklist: temple

**File to edit:** `05_cleaned/temple_v06_croptop.ply` (828,138 splats). This is v04 with the crop top lowered to 2.4.
Save your edit as a new file (for example `temple_v07_manual.ply`); don't overwrite v06.

**Where to look:**
- A **frame** is a held-out training view.
- v06 render on a sky-coloured background: `05_cleaned/analysis_v06/solidity/sky/<frame>.jpg`
- v06 alpha (coverage) map: `05_cleaned/analysis_v06/solidity/alpha/<frame>.png`
- Real photo for comparison: `04_training/dataset/images/<frame>.jpg`
- `raw_0616` and `raw_0640` aren't in the 46 building frames. For those, use `05_cleaned/analysis_v04/all_renders/<frame>.jpg`
  (v04; nothing below 2.4 changed between v04 and v06).

Priority: **P1** = clearly visible in VR, **P2** = noticeable, **P3** = minor or optional.

---

## 1. Front of the arch: stage, front steps, front plaza

| Priority | Item | Frames | Notes |
|---|---|---|---|
| P1 | **Person ghost**: two women with a pram, a blue/pink blur | `raw_0904` | On the front steps, just left of the stone planter. Real people, baked into the splat. |
| P2 | Bundle / belongings on the top stage step | `raw_0832`, `raw_0112` | A **real static object** that is also in the footage. Keep it or remove it, your choice. |
| P2 | Smeared, over-bright paving and warped green benches | `raw_0857`, `raw_0880`, `raw_0904` | Front plaza at ground level. Haze splats lying on the paving. |
| P3 | Semi-transparent paving | `raw_0857`, `raw_0880` | Floor alpha is below 0.9 in places, so the sky could faintly show through. Fill in or leave. |

## 2. Colonnade: wings, columns, colonnade floor

| Priority | Item | Frames | Notes |
|---|---|---|---|
| P1 | **Person ghost**: man in a red checked shirt, red/purple smear | `col_1890` | Left of the second column, at the colonnade edge facing the plaza. |
| P1 | **Person ghost** (probably the same man): maroon streak | `raw_0209` | At the base of the right-most column of the exterior colonnade, near the steps. |
| P2 | Doubled, see-through columns | `raw_0426` | Left side of the frame, behind the end wall of the wing. |
| P2 | Vertical haze streaks between columns | `raw_0186`, `raw_0808` | In the gaps between columns, at mid height. |
| P3 | Blurred column edges close to the camera | `col_1944`, `col_1962` | Left edge of frame. These views are in the colonnade pose-jitter zone (about 03:12–03:16), so this may be view-dependent blur rather than floaters. Inspect before deleting. |
| P3 | Semi-transparent colonnade floor | `col_1854`, `col_1872`, `col_1836`, `raw_0594` | Floor alpha about 0.6–0.9. Don't delete anything here. If it matters in VR, it needs filling, not cleaning. |

## 3. Plaza: curved stairs, benches, seen through the colonnade

| Priority | Item | Frames | Notes |
|---|---|---|---|
| P1 | **Person ghosts**: faint purple/blue standing figures | `col_1854`, `col_1908` | By the curved stairs and benches beyond the colonnade. People sitting on the benches are also baked in. |
| P2 | Smoky haze over the plaza | `col_1854`, `col_1872`, `col_1926` | Looking out from the colonnade. Large translucent splats at plaza level, below the 2.4 top. |
| P2 | Ground smears on the plaza paving | `raw_0594`, `raw_0616`, `raw_0640`, `col_1854` (foreground stairs) | Whitish smears at ground level outside the building footprint. |

## 4. Sky above and around: remnants below the 2.4 crop top

The 2.4 top already removed the canopy remnants above the colonnade wing (`raw_0832`, `raw_0952`) and the sky streaks
in `raw_0017`. No action is needed for those. What remains:

| Priority | Item | Frames | Notes |
|---|---|---|---|
| P1 | Tree / branch remnant, large | `raw_0354` | Right half of the frame, beside the end of the wing. |
| P2 | Branch remnants | `raw_0546` (upper left), `raw_0520` (left), `raw_0857` (top left and right), `raw_0880` (left), `raw_0930` (top right) | Dark, wispy splats against the sky. |
| P3 | Real trees just behind the colonnade, inside the crop box | `raw_0712`, `raw_0498`, `raw_0040`, `raw_0832` (left) | Real vegetation, blurry. Keep it for context or remove it for a clean skyline. |

---

**Don't bulk-delete large splats near the building.** The diagnostic showed that the largest splats (> 1.0 unit) act as
a brightness/tint layer on the dome and colonnade ceiling. Removing them darkens the building by 1–4 dB in upward views,
without making holes. Statistical outlier removal also thins the building. Delete by selection in SuperSplat instead.
