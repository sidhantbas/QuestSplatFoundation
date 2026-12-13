# SPEC: Wake the Temple, build timelapse (LinkedIn)

GOAL:    a stranger scrolling LinkedIn sees a phone photo of a real building turn, stage by stage,
         into a VR game they can fly through, and remembers "phone video → VR world".
OUTPUT:  HyperFrames, 1920 x 1080 (the headset footage is 16:9), 30 fps.
TIME:    90 beats at 124 BPM = 43.55 s = 1306 frames. Beat b = 0.48387 s (14.52 frames),
         bar = 4 b = 1.935 s. Music file starts on its first beat (media-start 0.255 s).
LOOK:    the medium is a survey/site label on real photographs: every picture is a real capture
         (phone frame, Unity editor, headset recording, game screenshot), always full bleed.
         Label plate: sandstone #E8D5B0 (the temple's own stone), flat, no shadow, no radius.
         Ink #22190F for the line; one accent, terracotta #A4471B, only on dates and counted numbers.
         Line face Archivo Black 64 px, tracking -1%; date face Oswald 600 40 px, tracking +6%, caps.
         Plate sits bottom-left: left 96 px, bottom 96 px, padding 26/40 px. Never centred.
         End card: sandstone ground, ink type, terracotta on the dates only.
OBJECTS: the temple (Spreckels Temple of Music, real photo → splat → game); the Quest view of the
         hill road; the DJ and dancers; the white town from map data; the wand in the hand.
MOTION:  plate enter = clip-path wipe left→right 0.45 s expo.out, words blur 6→0 px, 0.067 s apart,
         starting 0.12 s after; landed titles dead still. Camera on stills = one move per shot,
         scale 1.00→1.06 or x 0→-48 px, power1.inOut across the shot. Counters ease expo.out.
         Whip = 0.22 s x ±220 px + blur 18 px, power3.in out / power3.out in.
         Blur swap = 0.16 s, 14 px. Zoom through = scale 1→1.7 + blur 10 px in 0.4 s power3.in,
         next shot lands at scale 1.15→1 in 0.45 s expo.out.
SHOTS (beats; seconds):
  hook     0–6b   (0–2.90)   phone photo full frame, plate already on at frame 0:
                             NOVEMBER / "This was a phone video". Camera push. Hard cut on beat.
           6–12b  (2.90–5.81) flipbook: 12 phone frames on half beats; counter 0→583 (terracotta),
                             line "frames, every camera solved". Hard cut.
  scan     12–16b (5.81–7.74) masks sheet, line "Masking what to keep". Blur swap.
           16–22b (7.74–10.65) raw splat floating in the editor; counter 0→2,140,000,
                             line "splats: the temple in 3D". Hard cut.
  solid    22–26b colliders front: 25 NOV / "Splats aren't solid".
           26–30b colliders on the stairs: "76 shapes made it walkable". Whip out.
  world    30–33b empty hill with the road: 3 DEC / "Then it needed a world". Blur swap.
           33–36b the temple on the hill; zoom through into the headset footage.
  firstrun 36–52b headset recording, hill walk at 3.9x: 7 DEC / "First run on a Quest 2".
           52–60b dancers + DJ at real speed: "A DJ and dancers on the beat". Whip out.
  town     60–64b town plan from OpenStreetMap: 9 DEC / "A town from real map data". Blur swap.
           64–68b the white town with the temple above it. Hard cut on bar.
  flight   68–72b wand in the hand over the temple: "Flown with a magic wand".
           72–76b rings over the town; DJ counts down; giant 3 / 2 / 1 (terracotta-on-sandstone
                  is the plate; numbers are ink-white 300 px, right third) on his words.
  finale   76–82b the plaza finale on "Make some noise!", camera push, no text.
  endcard  82–90b sandstone floods in from the left: "Wake the Temple" (per letter),
                  "From a phone video to a Quest 2 game", "12 Nov – 11 Dec · Unity · Gaussian
                  splatting · Blender". Holds 2 s+.
SOUND:   the game's own music_loop_124 (×3, fade under the end card); the DJ's own line
         "Three! Two! One! Make some noise!" placed so "Make" lands on the finale cut (34.774 s).
         Footage muted (its recording has the copyrighted track). No other effects.
BANNED:  dark void; glow/particles; gradients; cream paper + serif; pill chips; corner labels;
         everything centred; fade-and-slide-up on every element; titles drifting after landing;
         a title over a dimmed screenshot; the logo docked in a corner; the Tame Impala track.
QA:      t=0 (plate readable, photo full), 4.5 (counter mid-roll legible), 9.5 (2,140,000 landed),
         13 (plate 2), 17.6 (zoom seam), 21 (footage + plate), 27 (dancers), 31 (town),
         35.5 (number 2), 37.5 (finale), 42.5 (end card landed).
