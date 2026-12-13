# Facts only: write each section in your own words

## 1. Overview
- Quest 2, standalone; temple on a hill, town below, DJ party
- loop: hear call → find wand → fly → start party
- 5 golden rings to the sides → each lights 1 town section; missed = dark
- landing → DJ says score → "Drop the Beat" button → whole town lit
- Unity 6, URP, OpenXR
- phone video → splat 2.14M → 75k
- touched parts (columns, steps, stage) = meshes; splat = carvings and surroundings
- dropped: ball-throwing table → time for performance and comfort
- FPS 6.6 → 38.5 flight
- wand = interaction + movement + reward together
- vignette + auto landing → Fernandes & Feiner (2016)
- splats → Kerbl et al. (2023); mobile VR = open problem

## 2. Design and implementation
**2.1 Real place**
- goal: looks like the real temple, from a phone video
- why: hand modelling = weeks, less real
- ffmpeg frames → COLMAP (Schönberger & Frahm 2016), 583/583 frames
- Brush 30k steps → 2.14M splats
- clean: crop, fix 7° lean, scale to metres, 5,591 stage splats removed
- keep the 75k most important → 80.5% of importance (Fig 1)
- splat has no surface → columns/stage/steps rebuilt as meshes + colliders
- labels: observed / inferred / verified
- collider fit 9% → 74%

**2.2 Guidance without menus**
- goal: always know where to go, no map/menu
- why: menus break immersion
- temple visible from spawn (Fig 2)
- DJ voice over PA; 3D music, heard up to 260 m, louder closer
- low-pass: muffled far, clear near
- fireflies → forest → wand
- "following the sound"

**2.3 Comfortable flight**
- goal: free-feeling flight, no sickness
- why: eyes see motion, inner ear doesn't (LaViola 2000)
- camera never tilts; banking via wand, hands, sound, vibration
- vignette grows with speed (Fernandes & Feiner 2016)
- snap turn at take-off; min 2.2 m above ground; auto soft landing (Fig 3)

**2.4 Visible reward**
- goal: skill changes the world, not just a score
- town from OpenStreetMap: 34 houses, church, windmill, high street
- 5 sections ↔ 5 rings; 67 glowing parts, 13 lamps
- finale: count-in, whole town lit, confetti, end card (rings, % lit, time) (Fig 4)

**2.5 Table 1:** keep as is
**2.6 Testing:** benchmark with headset on the desk; Table 2 + Fig 6 keep as is

## 3. Design decisions (chosen / rejected / why / player effect)
- a. press A to start / menu or controls screen / menus confuse new VR users / starts in seconds
- b. wand: trigger = speed, point = steer, slight lag like weight / thumbstick (Boletsis & Cedergren 2019) / fits magic, physical / vibration on bump + landing
- c. corridor first, free flight after finale / free flight from start / learn safely, stay on ring path / reward; invisible limits, no walls
- d. subtitles / audio only / deaf or hard of hearing, noisy lab / no missed cues (Fig 5)

## 4. Challenges (problem / cause / fix / result)
- flicker / leftover AI screenshot camera, scene drawn twice / delete + one-camera check before builds / gone; 6.6 → 16.5 FPS
- low FPS / GPU 98% busy, 24 ms vs 13.9 ms budget; no splat = 72 FPS / 75k splats + lighter preset / 38.5 flight, 43.4 plaza; still < 72 (see 6a)
- no collisions / splat = points / meshes + 76 simple shapes instead of ~105k collider triangles / fit 9% → 74%
- old settings / same save name every version / save per version / new defaults each build
- wrong build / build list pointed at old scene / fixed scene list / final scene every build

## 5. AI use
- Claude Code: most C# scripts, builds, Quest tests, Blender help (wand, gloves, town pieces), finding causes
- yours: design decisions, headset testing, final choices
- Tripo: DJ model (rigged in Blender); Gemini: mood image only; macOS text-to-speech: DJ voice; music loop: [how?]
- AI wrong: stray camera → flicker; leg joint direction → measured bones; benchmark while worn → desk-only rule
- report: AI suggested structure, drafted and edited text; you rewrote and checked numbers; name from AI suggestions
- COLMAP + Brush = reconstruction, not generative

## 6. Future
- a. FPS 38.5–43.4 < 72; splat sort + draw for 2 eyes; no collisions/lighting (Kerbl 2023)
- b. phone video → VR place; heritage/tourism, virtual concerts, school trips; labels = honesty for heritage
- c. eye-tracked foveated rendering, splat LOD; auto splat → mesh with labels; real player comfort study (testing so far small, informal)

## 7. Conclusion
- real place from phone video works
- splat + meshes; wand flight, 5 rings, finale
- comfort and no menus
- 6.6 → 38.5 FPS, not 72
- lesson: measure first, then fix
- future: faster headsets, smarter splat loading
