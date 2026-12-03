# Review of `temple_v07a_croptop.ply` (manual SuperSplat clean): GATE A FAILED

- **Splats:** 668,780, down from 828,138 in v06. 159,358 removed.
- **Transform:** none. Positions, rotations and SH are bit-identical to v06.
- **Evidence:** `GATE_A_building_damage_evidence.jpg`, `compare_v06_v07a_worst.jpg`, and `worklist_check/` (sheets show v06 | v07a | the real frame, on the sky background).

## Building damage (blocks the gate)

1. **Arch attic removed.** The plain stone band above the arch block's top cornice, with its floodlights, is gone. It leaves a ragged top edge with dark fragments.
   Visible in `raw_0448`, `raw_0474`, `raw_0400`, `raw_0426`, `raw_0880`, `raw_0930`.
   About 22% of the solid splats more than 2.2 units above ground inside the footprint were removed.
   This is the arch-top band between about 1.3 and 1.95 in the level frame. The 2.4 crop top had kept it.
2. **Paving and steps holes.** The floor is see-through in:
   - the walkway beside the colonnade (`raw_0520`; the bin and bike rack are also gone);
   - the front plaza and the lower front steps (`raw_0832`, `raw_0040`, `raw_0857`, `raw_0880`);
   - the paving in front of the side steps (`raw_0616`, `raw_0640`).
   19% of the solid floor-level splats inside the footprint were removed.
3. **Colonnade ceiling patch** (minor). A ragged area on the underside of the colonnade roof in `raw_0546`.

**Measured on v06's building pixels (46 frames):**
- Walls, columns and roof with alpha < 0.9: **4.78% → 7.87%**.
- Floor with alpha < 0.9: 18.6% → 29.1%.
- Sky-background PSNR on building pixels: median **21.03 → 16.78 dB**. 38 of 46 frames drop more than 0.5 dB; the worst is `raw_0448` at −11.2 dB.

**Suggested fix:** start again from v06. Use v07a only as a reference for what to remove. Delete by selection only *outside* the building
footprint, plus the ghosts listed below, and keep everything under 2.0 that's inside the footprint.

## Worklist status

| Worklist item | Frames | Status in v07a |
|---|---|---|
| Ghost: man in red shirt | `col_1890` | **Fixed** (a faint white haze strip is left where he was) |
| Ghost: maroon streak | `raw_0209` | **Fixed** |
| Ghosts: plaza figures | `col_1854`, `col_1908` | **Fixed** (the whole plaza beyond the colonnade was removed) |
| Ghost: two women with a pram | `raw_0904` | **Partly** (a faint blue-white smear remains on the steps) |
| Bundle on the stage | `raw_0832`, `raw_0112` | **Still there** (your choice to keep or remove) |
| Smeared paving / benches, front plaza | `raw_0857`, `raw_0880`, `raw_0904` | **Removed, but by deleting the floor**, which is now a hole |
| Semi-transparent paving | `raw_0857`, `raw_0880` | **Worse** (holes) |
| Doubled see-through columns | `raw_0426` | **Partly** |
| Haze between columns | `raw_0186`, `raw_0808` | **Fixed** |
| Blurred near-camera column edges | `col_1944`, `col_1962` | **Still there** |
| Semi-transparent colonnade floor | `col_1836`, `col_1854`, `col_1872`, `raw_0594` | **Still there** (unchanged) |
| Haze over the plaza | `col_1854`, `col_1872`, `col_1926` | **Partly** (a grey smudge is left in `col_1872`) |
| Ground smears on the plaza | `raw_0594`, `raw_0616`, `raw_0640`, `col_1854` | **Partly** (smears gone with the floor; dark fragments left near the steps in `raw_0616`) |
| Large tree / branch remnant | `raw_0354` | **Partly** (dark and blue fragments left near the low wall) |
| Branch remnants | `raw_0546`, `raw_0520`, `raw_0857`, `raw_0880`, `raw_0930` | **Fixed** in `raw_0546`, `raw_0857`, `raw_0880`, `raw_0930`; **partly** in `raw_0520` (dark streaks left) |
| Real trees behind the colonnade | `raw_0712`, `raw_0498`, `raw_0040`, `raw_0832` | **Fixed** (smeared red-hedge remnants left at lower left of `raw_0498`) |
