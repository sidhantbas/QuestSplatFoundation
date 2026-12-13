# Review — Wake the Temple: the build, re-run (81.3 s, 1920×1080, 30 fps)

## Structure (124 BPM, cuts on the bar)
| # | Scene | Beats | What it shows (all real data) |
|---|---|---|---|
| — | hook | 12 | Quest 2 footage → the first phone frame |
| 01 | capture | 12 | 20-frame flipbook of the walk, ffmpeg command, 972-frame counter |
| 02 | select | 12 | windows 40–47 from frames_report.csv: real sharpness bars, kept frames lit, 972 → 324 |
| 03 | colmap | 24 | 431 camera frustums + 70k of 117,689 points (Three.js), frame thumbnail synced, 0.53 px |
| 04 | train | 20 | the 12 Brush replay exports (step 250 → 3,000), one per beat |
| 05 | clean | 20 | the 160k-splat sample; each pass's removed splats flash, then vanish; 886,147 → 717,109 |
| 06 | model | 20 | collider debug view (9% → 74%), wand turntable wire/shaded, village wire → shaded wipe |
| 07 | game | 24 | 6× hill-road timelapse, wand flight, plaza, DJ |
| 08 | perf | 12 | Table 2 bars 6.6 → 38.5 FPS against the 72 FPS target |
| — | endcard | 12 | title + tool chain + where the commands live |

## Checks
- `hyperframes check`: 0 errors. Remaining warnings: Three.js r150 deprecation notice, nested media start note,
  timeline density in two scenes, the counter proxies' fromTo baseline (initial values are set in the HTML).
- Text: all reading text ≥ 28 px; small file names / window labels are marked texture (`data-layout-ignore`).
- Holds: every line meets the 0.5 s + 0.3 s/word floor.
- Fixed in review: tilted point clouds (levelled from the camera-path plane), oversized near points (size cap + near
  fade), the hook's in-game volume overlay (cropped), empty first beats of the training scene (now starts on step 250),
  colliders counter reading "74% → 74%", stats unreadable over the sky (panel), FPS target label cut off.

## Honesty notes on screen
- COLMAP points appear in capture order (a visual ordering of the final model).
- Training: replay is 3,000 steps; the full 30,000-step run is stated in the terminal.
- Clean: "drawn: 160,000-splat sample".
- Perf: "target 72 FPS · not reached yet".
