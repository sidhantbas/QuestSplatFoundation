# REVIEW: Wake the Temple build timelapse (render 12 Dec)

Output: ../Wake_the_Temple_timelapse.mp4, 1920x1080, 30 fps, 43.5 s, 39.4 MB.

## Creative calls
- Storyline A (stages in date order, sandstone site-label plates), with the 7 Dec headset
  recording (VRproject.mp4) as the centre of the film, as the person asked.
- Landscape 16:9 instead of the proposed 4:5: the headset recording is 16:9 and would lose half its width.
- Not built: B (result first, then rewind), C (numbers on the beat). See ../STORYLINES.md.
- Music: the game's own music_loop_124 (x3). The DJ's own "Three! Two! One! Make some noise!"
  drives the countdown and the finale cut. The footage is muted (its recording carries the
  copyrighted Tame Impala track).
- Phone frames chosen without passers-by in them.

## Measured
- check: 0 errors. Warnings kept on purpose: timeline_track_too_dense (the flipbook needs 12
  clips; splitting files would not help), nested_media_start_basis_ambiguous (run-dance's 7.742 s is
  local to the firstrun scene, as intended).
- Audio (measured, not heard): -13.2 LUFS integrated, true peak -1.8 dBTP, no clipping. The renderer
  lowered the mix 0.6 dB for the ceiling. Slightly louder than the -14 social target; LinkedIn normalises.
- Frames checked: every scene start and middle, every cut ±0.2 s, plus 4.4 / 9.6 / 35.6 / 38 / 43.3 s.

## Fixed after the first look
- Counter overlapped "splats" (width 6.3ch → 7.9ch); counters now land in 1.1–1.3 s.
- Whips showed a dark band on the left (x 220 px) → x 120 px with scale 1.14.
- Finale had no words for muted viewers → plate: THE DJ / "Make some noise!".

## Weakest shot / with more time
- The hill walk (17.4–25.2 s): the controller's pink pointer dot shows at the bottom for ~1.5 s.
  A cleaner headset take, or cropping 6% from the bottom, would fix it.
- The finale is a still screenshot; a headset recording of the drop with confetti would be stronger.
- Dates: Nov phone video, 25 Nov colliders, 3 Dec hill, 7 Dec headset run, 9 Dec town and wand
  (from DEV_LOG and file dates). Masks/splat shots carry no date on purpose.
