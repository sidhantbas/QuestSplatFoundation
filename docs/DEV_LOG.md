# Temple of Music: development log + to-do

The working record for the report: what was done, why, what was measured, and what's next.
**Rule:** every entry gets a date, a number (before → after), and where the evidence is (file, screenshot, video time).
The deadline is **Fri 11 Dec 2026, 4 pm**. Report plan: `REPORT_PLAN.md`.

---

## PART A: what has been done

### Week 5–6 (by 6 Nov): planning (dev log 1)
- Covered the lab topics; planned the project. No build yet.

### 12–19 Nov: first build, first splat (dev log 3)
- Unity 6000.3 URP project for Quest (OpenXR + XR Interaction Toolkit); first Android build (about 4 min, 0 errors).
- **Pipeline:** phone video → ffmpeg frames → COLMAP poses (285/292 frames placed, 0.61 px error) → Brush training → own Python tools to clean, level, scale and cut the splat (500k / 300k / 150k).
- Second training: 583 sharper frames, all placed; 2.14M splats after cleaning.

### 25–28 Nov: making the temple solid (dev logs 3 and 4 draft)
- Colliders fitted to the scan: stone/collider overlap **9% → 74%**; body-height coverage **15% → 80%**.
- Fast throws went through walls: **3/17 → 0/17** with continuous collision detection.
- **Proxy geometry:** 76 measured primitives replace about 105k collider triangles; colour overlay on key O.
- **Hybrid building:** 28 mesh columns measured from the scan (the scan leans about 7°); stage, steps and kerbs as meshes; backing wall (sky showing through **18.5% → 0%**).
- **Camouflage panels:** see-through in the attic band **29.5% → 9.2%**.
- *Note for the report:* the throwing table, targets and reset button described in log 3 are **no longer in the build**. The project moved to the guided journey. Say so.

### 2 Dec: foundation re-verified + v4 data preparation
- Quest foundation re-checked: XR switched to **Multi-Pass** (the splat plugin needs it for XR); simulator about 70 fps; SSAO removed so the Mac view matches the Quest.
- v4 data prep and training (30k steps); cleaning passes with checks after each one (crop top, stencil, a "never modify master" rule).

### 3 Dec: playground + characters
- Sky, plaza clean-up, a clean paving ground, hill blockout, terrace wall and staircase.
- Guide character (Tripo → rig → Unity); Tripo DCC bridge connected.
- Playground planner page → `layout.json` → **Tools ▸ Playground ▸ Build** (truck splat, benches, lamps).
- Git commit "Playground, walkable temple, guide character and image-to-3D pipeline".

### 4–6 Dec: structure from the splat
- **Splat-to-mesh converter** proven on one column, then the Ionic column kit (28).
- Principle adopted: **observed / inferred / verified**. Every element records its evidence (dissection view, evidence cards).
- Back and front of the temple enhanced; brighter stone shader; reproducible frame-extraction script.

### 7 Dec: DJ set + wand journey + first headset run
- Stage smear removed: **5,591** splats within 0.8 m of the stage (`v4_stage_trim.py`); APK rebuilt; backup to the external drive.
- **DJ set** (`TempleV4_DJSet.unity`): booth, LED wall, PA, lights, bar, food truck.
- **DJ:** Tripo model (8,774 triangles) → own Blender rig script (Tripo rigging failed) → Unity Humanoid, **22/22 bones**; 124 BPM groove animation.
- **8 NPCs:** recoloured copies of the DJ, each with its own dance; all synced to the DJ.
- **Wand journey:** title screen → DJ calls → wand → trigger flight on a baked 214 m path (≥3 m above ground) → landing on the plaza. Spatial PA audio (custom distance curve to 260 m + low-pass filter); soundtrack swell during flight; comfort vignette.
- **First Quest 2 run:** installed with no errors. **Frame rate 10–24 FPS** (benchmark: about 22 in flight, about 10 on the plaza, worst frame 56–111 ms). With the splat off: **44–50 FPS**.
- v2 build: start screen ("press A"), volume on the right stick, new route, FPS readout hidden by default.
- **Incident:** an automated benchmark ran (head tracking off, 8–24 FPS) while the headset was worn, and caused eye strain. **New rule:** benchmarks run only with the headset on the desk.
- Disk full (117 MB) blocked the build. Builds now go to the external drive; **18 GB** freed (copy → verify → delete).
- Headset recording `VRproject.mp4` (111 s).

### 8 Dec (today)
- **Keyboard/desktop mode:** `DesktopWalk.cs`. WASD/mouse in Play mode with no headset; hands over to the wand flight (Space/W fly, L land, G grab, Enter start). Tested: 4 m walked, stays on the ground; the full journey plays by keyboard.
- **DJ set copied into the playground scene** (same coordinates); flight path re-fitted to that hill (max change 0.37 m); 0 broken links.
- **Scene comparison (Editor stats, one eye):**

| | Playground (`Temple`) | DJ set (`TempleV4_DJSet`) |
|---|---|---|
| Splat | v3, 231k, 54 MB | v4, 294k, 27 MB |
| Draw calls (batches), meadow / plaza | 608 / 340 | **389 / 257** |
| Triangles, meadow / plaza | 1.59M / 1.24M | **1.04M / 1.06M** |
| Shadow casters in view | 14 / 64 | 14 / 59 |

- **Recording diagnosis** (`VRproject.mp4`): about 21 FPS average, **12–15 FPS** on the plaza facing the temple. Found: sitting NPCs sunk into the steps, standing NPCs floating, a pink glow blob in flight, smearing up close.
- **Fixes, verified with renders in both scenes:**
  - Sit animation folded the legs backwards. **Cause:** on this rig a *negative* Upper-Leg Front-Back moves the thigh forward, and "muscle 0" is a bent leg, not standing. Measured with a test rig, then fixed in the animation files and in `NPCBuilder.cs`.
  - Dancers floated: their leg animation now starts from the standing pose (Front-Back 0.60, knee 1.00), plus foot planting in `NPCDancer.cs`.
  - Seat height was set once, while the NPC was still culled 200 m away. It now corrects itself every frame.
  - Placement against the floor in the playground: dancers +0.15 m, bar NPC +0.47 m, bar tent +0.42 m, food truck +0.2 m, corner PA/lights +0.29 m, LED wall +0.11 m. All snapped to the visible floor.
  - Wand glow 0.2 → 0.1 m, alpha 0.55 → 0.3.
- **AI error caught:** the AI first called the stair side wall a "0.6 m ledge". A walking test disproved it. Logged for the AI section.
- **Optimisation pass 1 (evening), DJ set scene:**
  - **Where the triangles are** (whole scene, all LODs counted):
    - rocks 464k (522 renderers, out to 368 m);
    - hill 242k;
    - planting beds 114k (no LOD);
    - trees 99k;
    - festoon lights 48k.
    The rocks already use 2 LODs and the far-cull layer (50–150 m by preset).
  - Shadow casting **off** on 808 renderers: vegetation, hill, far mountains, festoon, path dressing. Shadow casters in view on the plaza: **59 → 46**; meadow: **14 → 0**.
  - New **LITE preset** (`QuestPerf.cs`, B button / P key): 150k splat file, SH0, render scale 0.7, foveation high, no sun shadows, rocks to 50 m. **The chosen preset is saved** and reused at the next launch, so no rebuild after picking.
    Editor, plaza: **257 → 195 draw calls, 1.06M → 580k triangles** (now under Meta's Quest 2 range of about 750k–1M).
  - **Cost benchmark** (`JourneyBench.cs`, flag file `cost`): at 3 spots it switches one thing off at a time and logs FPS: splat / shadows / vegetation / grass / hill / characters / foveation / all-but-splat. **Proved in the Editor** (on the Mac the splat alone costs about 1.1 ms of 2.5 ms at the approach spot). The Quest numbers come tomorrow.
  - Found in the splat plugin source: the splats are **sorted every frame, for each eye** (Multi-Pass), and there is no "sort every Nth frame" option. This matches the research (sorting is the main mobile cost). Stochastic mode skips the sort; it is in the A/B list.
  - APK v3 built (0.3.0), then replaced by v4 below.

### 9 Dec (after midnight): wand steering (to-do #5)
- **You now steer the wand** (`WandJourney.cs`): you fly inside a **corridor** around the baked path (12 m each side, 2 m below, 9 m above).
  - Input: **point the wand hand** (the hand on the trigger), or the **left thumbstick**; keyboard A/D or arrows.
  - Movement eases in and out (no jerks). Let go and you drift back to the path.
  - The corridor opens after take-off and **closes before the landing**, so the start and the landing spot stay exact.
  - A sphere-cast stops you flying into walls; a ground check keeps you ≥2.2 m above the ground.
  - **Comfort:** the view never rolls; only the wand banks and pitches with your steering.
- **5 golden rings** along the route, placed off to the side and lifted clear of the ground, always inside the corridor. Fly through one for a chime that rises in pitch; missed rings fade away. The landing logs `rings n/5`.
- **Tested in the Editor with a scripted pilot steering every frame: 5/5 rings, landing exactly on the plaza mark (0, −0.5, 17.5).**
  - The first attempts scored 0/5 and 3/5. The bug was in the *test*, not the game: the pilot read the spinning ring's local axes, then polled too slowly. Kept as a testing lesson for the report.
- Picture: `Logs/evidence/2026-12-09_wand_steering_rings.png`.
- **APK v4** (`Builds/Android/TempleV4_DJSet_v4.apk`, 0.4.0, 343 MB, 0 errors): NPC and wand fixes + LITE preset + cost benchmark + steering and rings.

### 9 Dec: making the flight feel real (`WandFlightFeel.cs`)
- **Method:** asked Gemini for ideas with a strict brief (Quest 2 budget, comfort rules, our code). Then **checked every idea against the project** before building any.
- **AI-use evidence (for the report). What the AI got wrong:**
  - Its haptics code needed `HapticImpulsePlayer` components that our rig doesn't have, so it would have done nothing. Replaced with Input System rumble on the Quest controller class (`OculusTouchController : XRControllerWithRumble`, checked in the OpenXR source).
  - It invented a splat cost of "11.5–12.5 ms". Our measurements are 40–100 ms frames.
  - Its report paragraph claims "a locked 72 FPS", which is not true (yet).
  - It suggested a music swell that already exists (the PA distance curve).
  - It suggested a brake made by pitching the wand up, which clashes with point-to-steer (pointing up = climb).
  - It suggested a speed surge at rings: forced acceleration, bad for comfort.
  - Its citations look real but need checking by hand before use: Reason & Brand 1975; LaViola 2000; Prothero et al. 1999; Fernandes & Feiner 2016 (that last one is about narrowing the field of view, i.e. our vignette, not optic flow).
- **Built** (comfort rule: nothing moves the head camera; everything physical goes on the hands, the wand, sound and the world):
  - **Haptics:** rumble that grows with speed² in the throttle hand; a lift-off thump; a ring pulse; ticks at the corridor wall; a landing thud.
  - **The wand leads the steering:** it banks and pitches from your input straight away, and the body follows more slowly. Wand bank: 24° from input + path curve.
  - **A living wand:** it dips 6 cm at lift-off and springs back; it vibrates up to 3 mm at speed; the sparkle trail stretches with speed (0.7 → 1.8 s); the glow swells a little.
    - First version: the glow swelled 1.45× and brought back the pink blob from 8 Dec. Reduced to ≤1.3×. Caught by a render check.
  - **Pass-by whooshes:** trees, lamps and rings within 8 m of you whoosh in 3D (Doppler on). The whoosh sound is **generated in code** (filtered noise), so there is no audio asset to license.
  - **Air motes:** ≤80 small world-fixed specks spawn ahead, off-centre. You fly past them, so what you see matches how you move (true optic flow). Camera-velocity stretching turns them into streaks.
- **Test (Editor, scripted pilot):** 60–64 motes live, whooshes fire (lift-off, rings, lamps), the wand stays within ±3 mm of its pose (no drift), 0 errors. Haptics can only be checked on the headset.
- Cost: under 0.1 ms CPU, 1 particle draw per eye, 3 audio voices.
- Picture: `Logs/evidence/2026-12-09_flight_feel.png`. **APK v5** (`TempleV4_DJSet_v5.apk`, 0.5.0, 0 errors).

### 9 Dec: first-person hands + an ornate wand (from a Gemini concept image)
- **Concept → model:** a Gemini concept image (gloved hands, a gyroscope-headed wand) used as the art reference. Everything was **modelled in Blender** by a script that builds the .blend: `pipeline/props/blender/wand_hands.py` → `wand_hands.blend` → `Assets/Models/Wand/wand_hands.fbx`.
  - **Wand:** shaft made with the Screw modifier from a profile; gold bands; two cyan glowing veins (helix curves with a bevel); a head with a gold sight ring, two gyroscope rings, 8 gold star spikes + 8 purple gems (Array modifier round an empty), and a faceted cyan crystal. **7.0k triangles**.
  - **Gloves:** fingerless leather with skin fingertips; a bracer with gold rims and studs and a cyan line. One closed round the shaft (right hand, **5.0k tris**), plus a relaxed open pair.
  - Split by material (7 URP materials, `Assets/Materials/Wand/`), no shadows. On screen at once: wand + grip glove + left glove ≈ 13 draws per eye.
- **Checks along the way:**
  - Three axis markers showed Blender→Unity arrives turned 180° about Y (a rotation, not a mirror), fixed with a holder.
  - Grip v1: a block hid the fingers. v2: the back of the hand became a ball. v3: slab with rounded edges. Root cause: the bevel ran before the scale was applied, so it was only millimetres wide.
- **Behaviour** (`WandJourney.cs`):
  - **VR:** the glove models ride the controller anchors (grip pose, now position *and* rotation). When you grab, **the wand flies into your right hand** and stays exactly on the controller (no lag), so pointing the wand is literally how you steer. The right open glove swaps for the gripping glove.
  - **Keyboard mode:** the wand hand and the open left hand sit in front of you (offsets tunable in the Inspector).
  - The old primitive wand is hidden; the glow is now cyan to match the crystal.
- **Grip-pose check (OpenXR spec):** +X right (for both hands), +Y up, −Z forward through the fist (+Z in Unity). That matches the glove frame. **Still to confirm on the headset.**
- Pictures: `Logs/evidence/2026-12-09_hands_wand_pov.png`, `…_glove_grip.png`, `…_blender_preview.png`.
- Applied to both scenes. **APK v6** (`TempleV4_DJSet_v6.apk`, 0.6.1, 0 errors; `vrHoldEuler` in the Inspector rotates the gloves and the held wand if they sit wrong). v5 is kept as a fallback (old wand, same flight feel).

### 9 Dec: the guide becomes you + the forest opening (to-do #1 lite, #3, flight realism)
Request: the guide is the main character; first- and third-person views; both hands and your own body visible while flying; fetch the wand from a forest first.
- **Story opening (lite version of #1, changed to a forest):** after the title card the DJ calls you (new line, same `say -v Daniel` voice and PA echo, `tools/make_forest_lines.py`): *"…nobody walks to the temple. Turn around. The old forest behind you keeps a magic wand. Follow the fireflies…"*.
  You **walk** about 30 m along a firefly trail into a clearing (`06_WandForest`: 42 trees + 22 bushes re-placed from the scene's own meshes, seeded and re-runnable via **Tools ▸ Journey ▸ Build wand forest + player body**). The wand floats over a mossy rock; near it the DJ says *"There it is! Reach out, and take the wand!"*. Grab range is 3.5 m.
- **Take-off:** a snap turn (as in XRI snap turn, no smooth rotation) faces you down the flight path. The take-off point blends into the baked path over the first 35 m (`startBlend`), so you lift off from the clearing instead of being teleported.
- **The guide is your body** (`Assets/Characters/Player/PlayerAvatar.cs`, `AvatarHandIK.cs`):
  - The guide stands under your head, scaled to your real eye height (0.85–1.25×). Its head is hidden in first person.
  - Animator IK pulls its arms to the Blender gloves; the guide's own hand bones are hidden while the gloves show, so the bracer covers the wrist.
  - Walk/run animation comes from your real movement. In flight, a new procedural **Fly** clip (`Guide_Fly.anim`: legs trailing, toes back, chest up, slow sway; built by **Tools ▸ Characters ▸ Build player body**) plays. The body leans 12° + 1.2°/(m/s) into the wind, banks with your steering (0.6× the wand's bank) and bobs gently. The lean pivots at the shoulders, so they stay behind your eyes (first try pivoted at the feet: the arms filled the view when you looked down; fixed).
  - Foot IK is off in the air. Your shadow is drawn only in third person.
- **First / third person** (left stick click or V): in third person **the camera does not move** (no extra vection, comfort rule). Instead your whole body, gloves and wand are shown 2.6 m ahead of you (3.4 m ahead and 0.8 m lower in flight) and copy your movements. On the desktop it looks like a chase camera.
- **Found and fixed:**
  - My autopilot test values (throttle 0.7, steer −0.8) had been saved into the DJ scene, so **APKs v5/v6 would fly and steer on their own**. Cleared; don't use v5/v6.
  - The DJ scene had **no keyboard walking** (`DesktopWalk` was only in the playground); added. The desktop camera height is now 1.6 m (it was 1.12 m from the XR Origin default).
- Evidence: `Logs/evidence/2026-12-09_forest_from_spawn.png`, `_wand_on_rock`, `_body_look_down`, `_flight_fpv_body`, `_flight_arms`, `_flight_third_person`.
- **APK v7** (`TempleV4_DJSet_v7.apk`, 0.7.0). Needs a headset check of the IK arm reach, the third-person distance and the body scale for a real user.
- Not done yet: the playground (`Temple.unity`) still has the old guide companion.
- **Camera alignment + smooth camera (follow-up):**
  - "Camera not aligned at Play": the Scene view was **maximized**, so Play showed the editor's Scene camera, not the player's eyes. Restored the layout; the Game view now takes focus on Play.
  - Measured: the eye sits 0.14 m above and 0.19 m in front of the guide's head bone, same heading.
  - Keyboard: the body faces exactly where the camera looks. Third person keeps the body centred in front of the camera (0.0° off after a 75° turn); only the view switch is eased.
  - Walk animation speed now comes from your head's movement, so the third-person slide and turning no longer trigger walking.
  - `DesktopWalk`: eased mouse look (`lookSmoothing` 18) and eased walking start/stop (`acceleration` 9 m/s²). APK v7 rebuilt as 0.7.1.

### 9 Dec: the Oia village from real map data (to-do #2, first pass)
- **Source:** the real street plan of **Oia, Santorini** from OpenStreetMap (data © OpenStreetMap contributors, ODbL). 170 buildings and 131 streets downloaded around the church of Panagia Akathistou Ymnou; the dense core next to the main street Nikolaou Nomikou is used (**34 buildings**, 130 × 100 m). Google Street View is used **only as a visual reference** for the Cycladic style; no Google data is copied.
- **Pipeline:**
  1. `pipeline/village/osm_to_local.py`: map data → local metres + `osm/oia_map.png`.
  2. `pipeline/village/blender/oia_village.py`: run **inside Blender**. It extrudes every real footprint into a house (1–2 floors), adds a roof terrace with a parapet or a cave-house barrel vault (Blender's Bisect), blue doors and shutters, white, ochre and rose plaster, and a church with a drum, blue dome, cross and bell wall. The real footpaths are laid as paving. Output: `oia_village.blend` → `Assets/Models/Village/oia_village.fbx`.
  3. **Tools ▸ Village ▸ Build Oia village** (`OiaVillageBuilder.cs`): places it on the hill between the meadow and the temple. Oia's caldera side (south) faces down the slope. Each house is dropped onto the hill (12 are dug in on the uphill side), the paths are laid onto the ground, and 13 trees and rocks in the way are hidden (`VillageClearance`, undone on rebuild).
- **Budget:** 15.8k triangles (target ≤ 60k), 8 materials, static-batched.
- **Fix found:** the hill's baked light probes sit inside the slope there and turned one house near-black. The village now uses sky ambient (light probes off).
- **Evidence status:** footprints and path lines are **OBSERVED** (survey data). Heights, roofs, colours, doors and windows are **DESIGNED**.
- Renders: `Logs/evidence/2026-12-09_village_from_meadow.png`, `_from_flight.png`, `_street.png`.
- **Beauty pass (v2), same day.** The Blender file is now a real editable kit, with live modifiers:
  - Collection **"Kit (edit me)"**: arched doors (blue or wood), windows with shutters and a sill, bougainvillea, terracotta pots, a chimney, a stair step. Every window, door and plant in the village is a **linked duplicate**, so editing one updates all of them.
  - Every house has a live **Bevel** modifier for soft plaster edges (bevel weights on the walls and parapet only).
  - Outdoor staircases: one step plus a live **Array** modifier (12 steps) up to an arched first-floor door.
  - **Windmill**: tower = a profile + live **Screw** (lathe); sails = one sail + **Solidify** + **Array** with a 45° offset empty (8 sails). It's placed on free ground at the uphill edge, off the flight line, and nudged off the hill footpath by the builder.
  - The church's bell wall is back (two bells, cross).
  - **Ground_paving**: whitewashed courtyards within 3 m of a house or 2.2 m of a path, with the outline smoothed by Blender's Smooth Vertex.
  - Unity: a new **`FoliageClearMask`** (8,048 m² kept free) stops grass growing through the paving; `FoliageField` checks it.
  - **Fix:** the kit boxes had faces pointing inward, so Unity skipped them (the stairs looked like slats). Normals are now recalculated per kit piece, sheets face up, and the windmill lathe is flipped.
  - **Budget:** 47.2k triangles, 467 objects (static-batched). That's still under 60k.
  - Renders: `Logs/evidence/2026-12-09_village_{from_flight,from_meadow,windmill,stairs,church,lane}.png`.
- **Road kept clear + colours matched to the temple (your request), same day:**
  - **The hill road is never built on.** The builder reads the road from the hill's own ground weights (path dirt + cobbles) and widens it by 2 m. A search over the village's position and turn (dx −80…50 m, dz −40…35 m, ±30°) found a spot with **no conflicts that's still on the slope**: the hill's west flank, 76 m west and turned 12°, with the village climbing 31 m. In that spot the builder leaves out 1 house that still touched the road, hides any stair, pot or flower that reaches onto it, and cuts the paving off at the road edge. Check: 1,062 road points sampled, **0 under a building or detail**. All other houses keep their real OSM positions relative to each other.
  - **Palette from the temple.** Measured from a render of the splat: lit stone ~(0.67, 0.61, 0.53), olive-grey shade, plaza (0.61, 0.59, 0.56). Walls are now limestone cream (most), temple sandstone (20%) and honey stone (14%); the pink is gone. Paving matches the temple plaza. The blue is muted to a weathered Aegean slate so it complements the stone. Leaves are olive, like the cypresses. Same palette in the Blender file.
- **v3: a town on both sides of the road, cinematic (your request), same day:**
  - **Layout** (`pipeline/village/avenue_layout.py`): Oia's real main street is laid along our hill road. Its 17 street-side buildings keep their real order and distance from the street. 56 more real Oia footprints (OSM) are lined up along the rest of both sides, long side parallel to the road, mostly two storeys at the front so the road reads as a street with walls on both sides. Doors face the road, and front doors get more bougainvillea. The last stretch below the temple stays open for the reveal, and the town stops short of the spawn.
  - **Rules checked twice** (layout + Unity builder): nothing within 2.5 m of the road or on its walls, fences or lamps; no roof inside the wand-flight corridor. Unity export `pipeline/village/site_mask.json` holds road, dressing, heights and flight path for Blender. Final check: 70 buildings standing, **0 on the road, 0 details on the road**, lowest roof 2.3 m below the corridor floor. Left out: 3 for the road, 1 for the flight corridor, 3 at layout time for the corridor.
  - **Lanes and courtyards use the main road's own surface:** the hill's terrain material, painted with the dirt/cobble mix measured on the road (g 0.71, a 0.26). Paving runs from the house fronts to the road's core, with no grass gap, and fades to grass on its outer edge like the road does.
  - **Cost:** 92.6k triangles, 1,027 objects (static-batched). This is double v2, so the Quest FPS check is now a must.
  - Renders: `Logs/evidence/2026-12-09_avenue_{aerial,street_lower,street_mid,street_upper,street_bend,from_temple,from_flight}.png`.
- **v4: the high street to the temple (your request), same day:**
  - **A paved high street:** cobbled carriageway (4.4 m) with sandstone kerbs, from the new gate all the way to the temple stairs (`HighStreet_paving`, `HighStreet_kerbs`). It uses the hill's terrain material, so it is the same stone as the rest of the ground.
  - **Lined up:** every house stands on one building line, behind the road, a 2.5 m kept-clear band and a 3.2 m pavement for furniture. Front-row facades run parallel to the road (no gable-ends onto the street), and the real Oia street buildings are squared to the road too. Nothing is built outside the gate.
  - **Entrance gate** at the foot of the street: a whitewashed segmental arch (4.6 m clear at the springing), sandstone plinths, a bell gable, blue domes, two pennants, bunting on both faces, bougainvillea, pots, and four wall lanterns. Two of the lanterns are real point lights; everything else glows by emission (Quest budget).
  - **Props and lights:** 85 street props (lamp posts in facing pairs every 12 m, cafe tables with parasols, olive-tree and flower planters, benches, amphorae, market stalls). 12 string-light spans hang between the lamp masts, the lowest bulb 4.5 m above the road; a mast is extended on the low side where the road slopes across. Every front house is a shop: striped awning, hanging sign, wall lantern. All are Blender kit pieces (linked duplicates).
  - **Checks:** buildings + gate piers on the road 0, details 0, props 0; string lights at least 4.5 m above the road; lowest object 1.2 m below the flight corridor floor. The gate arch and the string lights are the only things over the road, overhead.
  - **Cost:** 103k triangles, 942 objects. The Quest FPS check is still needed.
  - Renders: `Logs/evidence/2026-12-09_highstreet_{gate,inside_gate,street_a,street_b,street_c,to_temple,aerial}.png`.
- **Headset check, 15:00 (headset 1WMHHA68432102 on the desk, not worn; hands-free JourneyBench):**
  - The Quest connects over USB adb after the OS update and Developer Mode. A Guardian setup dialog blocked the app at first, so `debug.oculus.guardian_pause` was set to 1 for the run and reset to 0 afterwards.
  - **APK v8** (`TempleV4_DJSet_v8.apk`, 0.8.0, 0 errors, village + high street): flight ~6.6 fps, plaza ~6.4 fps. GPU 100%, CPU ~12%.
  - **APK v7** on the same headset (no village): flight ~7.4 fps, plaza ~6.7 fps.
  - **So the town costs ~0.5-1 fps (~10%). The real limit is the GPU (temple splat), and the whole app runs ~7 fps on this headset**, far below the 72 Hz target. Logs: `Logs/evidence/2026-12-09_bench_v8_village.log`, `..._bench_v7_baseline_same_headset.log`.
  - Note: v7 uses the package `com.DefaultCompany.QuestSplatFoundation` and v8 uses `...djset`, so both are installed side by side.
- **Flicker report (user wore v8, 15:2x):** headset stats while playing: FPS 7/72, Stale ~60/s (each frame shown ~10 times), Tear ~15/s, GPU 100%. Cause = frame rate, not a strobe effect (no light/flash scripts in the scene; splat temporal mode is off, SortedBlended). At 7 fps the Quest only corrects head *rotation*, so movement (flight, dancers, DJ) jumps 7 times a second and reads as flicker. Runtime preset = MEDIUM (300k splat, SH1, scale 0.9; truck splat already off). Next: cost test + LITE test on the desk.
- **Flicker root cause found:** a stray `shotcam` (my screenshot camera, saved into the scene) rendered the whole scene a second time. Switched off and tagged EditorOnly. **APK v8.1** (0.8.1): flight 6.6 → 16.5 fps, plaza 6.4 → 16.4. Cost test: splat ≈ 80% of the frame (plaza 10 → 67 fps without it); SH order costs nothing; 150k + stochastic is best at 22–31 fps. Write-up: `Logs/evidence/2026-12-09_flicker_incident.md`.
- **APK v8.2** (0.8.2): LITE is now the default (`QuestPerf.cs`: 150k splat, SH0, splats 0.8x, render scale 0.7, foveation 1, no sun shadows; new save key `QuestPerf.preset.v2`). On the desk: **flight 29.7 fps, plaza 32.0** (v8.1: 16.5 / 16.4), tearing 1.4/s. Splat still ~60% of the frame (plaza 23.9 → 71.8 without it). Pre-build check added: exactly one camera.
- **Walking fix (APK v8.3, 0.8.3):** the player's steps did not match its speed. Thumbstick walking is 1.4 m/s but the walk clip is 0.9 m/s and was never sped up, and 1.4 m/s also blended in 22% of the run clip. `PlayerAvatar.cs` now: walk playback = speed / 0.9 (run only above 2.6 m/s); speed from the thumbstick (or the head averaged over 0.3 s for real steps, 0.25 m/s deadband); body moved by the final head pose in `Application.onBeforeRender` so it does not trail the view.
  - Measured with the new `WalkSlipTest` (Play mode, planted-foot slide): **1.4 m/s: 1.34 → 0.44 m/s**; 2.2 m/s (keyboard): 2.39 → 0.68; 0.9 m/s (clip's own speed) 0.27 = the floor of the method. Running is not judged (the test can't, both feet leave the ground) so the run is unchanged.
  - Not verifiable on the Mac (need a person in the headset): the thumbstick speed source and the before-render placement.
  - Slip: a test object was created in edit mode by my script once and doubled the walker; found, removed before any build (pre-build check now also refuses a WalkSlipTest in the scene).
- **Gameplay loop "Wake the festival" + subtitles + 75k splat (APK v8.4, 0.8.4):**
  - `Subtitles.cs`: a caption for every DJ line (texts = the lines the clips were made from), split into parts of <= 80 characters timed to the clip, 1.6 m ahead and below the view centre, lazy follow (catches up past 18 degrees), white with a black outline. Ring messages too.
  - `FestivalLights.cs`: the town starts dark (67 glowing parts on village_lamp_glow + 13 lamp point lights, 5 sections along the road). Ring i lights section i (`WandJourney.onRing`); missed sections stay dark.
  - `BeatDrop.cs`: after landing the DJ greets you with your score (new lines `dj_score_all` / `dj_score_some`, `tools/make_finale_lines.py`), a pedestal with a glowing button stands at (0, -0.5, 12.8) in front of the stage. Press it (glove touch + trigger/grip, or trigger within 2.2 m, G on keyboard): DJ count-in (`dj_drop`), all lights on, confetti, music swell, end card (rings, share of town lit by you, time). Button pulses with the beat in size only (no flashing).
  - Editor run-through of the whole loop: OK (pictures `Logs/evidence/2026-12-09_game_*.png`). Fixed during the test: the "hit the button" prompt cut off the DJ's score line (you land 4.7 m from it), so it now waits until the DJ has finished.
  - **75k splat** (`pipeline/temple/scripts/quest_decimate.py`, top 75k of the 300k by opacity x area; keeps 80.5% of it). LITE now loads 75k, LOW loads 150k. Side-by-side renders: `Logs/evidence/2026-12-09_splat_compare_{plaza,approach}.png` (near-identical from afar, the dome slightly softer close up). Quest FPS not measured yet.
- **Preset trap found (v8.4 measured 13 fps):** a quality preset picked with B while playing an older build was saved and reused by the benchmark. Fix in `QuestPerf.cs`: the saved choice is per app version (every new build starts on LITE) and the preset is logged at start (`[QuestPerf] preset LITE ...`). **APK v8.5: flight 38.3 fps, plaza 43.0** (v8.2: 29.7 / 32.0), tearing 0.3/s; approach and plaza reach 72 fps without the splat (splat now ~45-55% of the frame).
- **Flight freedom + wand weight (APK v8.6, 0.8.6; flight 38.5 / plaza 43.4 fps, unchanged):**
  - Main flight: corridor 30 m each side, 24 m up, 4 m down (was 12 / 9 / 2); steering 7 m/s, climb 4.5 m/s, scaled by speed (0.6 + 0.6 x speed/cruise); pull back to the path 0.12/s (was 0.35). Hitting a wall or roof slides along the free axis with a soft bounce (was a dead stop), with a haptic tick.
  - **Free flight** (new stage `Free`) after the finale: A (F on the keyboard) takes the wand again; point and hold the trigger to fly anywhere (9 m/s, diving 35% faster), 0.45 m body sphere slides along walls/roofs, 1.2 m above the ground, 40 m ceiling, bounded to the island; A again glides you down and gives walking back.
  - **Wand weight:** the wand's visual parts follow a damped spring around the grip (stiffness 350, damping 24, at most 9 degrees behind); the glove and the steering stay on the controller. VR only, so it needs a headset check.
  - Editor test: corridor reached 30 / 24 m, free flight climbed to the ceiling and landed on the ground with walking restored, no errors. Pictures `Logs/evidence/2026-12-09_fly_*.png`.
- **Name (10 Dec):** the game is now **Wake the Temple** (title screen, Quest app name). The venue in the story stays "the Temple of Music" (the DJ voice lines and signposts say it). App id unchanged (`...djset`), so it installs over v8.6.
- **Not done yet:** the story beat in the village square; GPU cost: the splat must come down before the demo.

---

## PART B: to-do (proposals for your 7 points)

Priority = what earns marks before Friday. **P0 = must, P1 = should, P2 = if time.**
Time is tight (about 2.5 days, one of them with the headset), so each idea has a **"lite" version** that still shows up in the video and the report.

### 6 + 7: reach VR frame rate (P0, the biggest risk for marks)

**Why games are smooth and we aren't.** Studios work to a fixed budget per frame and build every asset to fit it. We built for looks first. Meta's guidance for Quest 2: about **750k–1M triangles**, and **<100–200 draw calls** per frame ([Meta Unity perf](https://developers.meta.com/horizon/documentation/unity/unity-perf/), [device comparison](https://developers.meta.com/vr/resources/device-optimization-comparison/)).

| What studios do | Us today | Fix |
|---|---|---|
| Strict budget: <100–200 draw calls, about 750k–1M triangles | **257–389 draw calls per eye** (×2 with Multi-Pass), **1.05M triangles per eye** | Merge static meshes, atlas materials, LODs |
| Few materials (switching materials between draws costs about 64% more per draw, per Meta's draw-call analysis) | 78 materials | Texture atlas, one material per kit |
| Baked lighting, few realtime shadows | Realtime sun shadows, about 870 casters | Bake or cut casters (only big ones), short shadow distance, or blob shadows |
| LOD + culling (far = cheap) | Few LODs, no occlusion bake | LOD groups on trees/props; occlusion culling bake |
| Opaque geometry (cheap, no sorting) | **294k transparent splats**, sorted each frame, drawn twice (Multi-Pass) | Splat budget + simpler colour (SH0) + mesh where you stand (already hybrid) |
| Fixed foveated rendering, lower render scale, Application SpaceWarp | Foveation and scale only in presets | Lock FFR high, render scale 0.8, test AppSW |
| Profile on device (OVR Metrics Tool / GPU timings) | Benchmark log (FPS per position) | Also log the GPU level and frame time |

Research context (for the report's Future section): sorting is the main cost of splats on mobile, and VR needs it twice per frame. Papers propose sharing the sort between eyes, reusing it across frames, or dropping it altogether ([multi-layer GS for VR](https://arxiv.org/pdf/2410.16978), [Lumina](https://arxiv.org/html/2506.05682v1), [VRSplat](https://r4dl.github.io/data/vrsplat_authorversion.pdf), [Therrien, SIGGRAPH: optimising splats for standalone VR](https://history.siggraph.org/?p=217777)).

**Tonight (Mac):**
- ☑ (done 8 Dec: LITE preset, shadow cut, cost benchmark, APK v3; see Part A) Build a **"VR-LITE" path**:
  - shadows only from big objects, 25 m distance;
  - merge the static props and the DJ set into a few meshes (static batching);
  - trees/grass: GPU instancing + LOD/cull distance;
  - splat 150k SH0 on LITE;
  - render scale 0.8, FFR high.
- ☐ Benchmark presets: FULL / LITE / LITE+150k, each logged at 4 positions (meadow, mid-flight, plaza, under the arch).
- ☐ Editor numbers before → after (draw calls, triangles, casters) for the report.

**Tomorrow (headset on the desk):**
- ☐ Run the benchmark → pick the preset that gets closest to 72 (target: ≥60 everywhere, 72 on the plaza) → lock it → rebuild.

### 1: story opening, in more depth (P1): ☑ lite version DONE 9 Dec (forest walk + wand on a rock; village version still open)
Right now: you appear on a meadow, and a wand flies to you by itself.
**Proposal "The Call of the Temple":**
1. **Village square at dusk** (ties in with point 2). Title card over the square, the temple glowing on the hill, faint music.
2. **Walk 10–15 s through the village street**, which teaches movement on a safe flat path. A street musician NPC (or a poster or radio) says the temple's DJ is looking for "the one who hears the music".
3. **The wand rests on the fountain**, glowing; a 3D chime leads you to it by sound (spatial audio). You pick it up yourself.
4. **Short tutorial:** "hold the trigger to rise", hover 2 m above the square, fly through 1–2 rings.
5. **Flight up the hill** (with steering, see 5), the music swelling → landing on the plaza → the party.

*Lite version:* start at the village edge, wand on a stand (grab it yourself), DJ voice line, then flight. About 2–3 h.

### 2: village / small town on the hillside (P1, matches your reference image): ◐ DONE 9 Dec (Oia from OSM, 34 houses + church + windmill, Blender kit with live modifiers, 47k tris); story beat + FPS still open
- A **village below the plaza stairs**: about 12–16 Mediterranean houses (white walls, terracotta roofs), market awnings, a fountain square, a winding path up to the stairs, fences, lamps.
- **Built the studio way:** a **modular kit in Blender** (wall, window, door, roof, balcony, awning), 4–5 house variants, **one shared atlas material**, a LOD1 per house, no realtime shadows (baked/blob), static-batched.
  Budget: whole village ≤ **60k triangles, ≤ 10 draw calls**.
- Mark it **"designed"** (not observed) in the evidence system: honest, and it fits your observed/inferred/verified principle.

*Lite version:* 8 houses from 3 variants, one material. About 3 h.

### 3: VR first person + third person (P2): ☑ DONE 9 Dec (body shown ahead in VR, camera never moves)
- **VR stays first person.** A third-person camera in a headset (the camera moving while your head doesn't) is a known cause of motion sickness.
- **Third person where it helps:**
  - (a) Desktop/keyboard mode: a follow camera (it exists in `GuideControl`; extend it to the player).
  - (b) VR "spectator view": a fixed camera that renders the player avatar, for recording or a mirror.
  - (c) Optional VR toggle: a fade to a fixed third-person viewpoint (no moving camera) and back.
- **For the report:** a UX trade-off discussion (comfort vs. overview), with a reference.

### 4: smoother, more professional movement (P1, small)
- Most "jerkiness" is the **frame rate** (6+7 fixes it).
- Plus:
  - acceleration/deceleration on continuous move (no instant start or stop);
  - **tunnelling vignette while moving** (XRI comfort vignette);
  - choice of snap or smooth turn;
  - head- vs. hand-directed movement;
  - ramp colliders on all steps (done on the main stairs);
  - stop the camera dipping on steps (step smoothing).

### 5: control the wand (P0/P1, a core interaction for marks): ☑ DONE 9 Dec (steering + rings; still needs a feel test on the headset)
Right now: the path is fixed; the trigger only sets speed.
**Proposal "steer within a corridor":**
- **Point the wand to steer:** the hand direction bends the flight left/right/up/down.
- The trigger is the throttle; the grip is a brake/hover.
- Stay inside a soft corridor around the path (about ±15 m). Drift too far and it gently pulls you back. You can't get lost, and the temple stays framed.
- **Comfort:** no camera roll, speed limit, vignette scaled to turning speed, horizon always level.
- **Optional:** 5–6 glowing rings along the route (score / chime): an interaction + audio + UI element in the video.

*Lite version:* lateral and vertical steering + rings. About 2–3 h.

### Headset day runbook (Wed 9 Dec): headset ON THE DESK for every benchmark
1. `adb install -r Builds/Android/TempleV4_DJSet_v7.apk` (v5/v6 have the autopilot bug: don't use them)
2. Keep the display on without wearing it: `adb shell am broadcast -a com.oculus.vrpowermanager.prox_close`
3. **Cost run** (what costs what):
   `adb shell 'echo cost > /sdcard/Android/data/com.DefaultCompany.QuestSplatFoundation/files/bench'`, start the app, then
   `adb logcat -s Unity | grep -E "\[COST\]|\[Bench\]" | tee bench_cost.txt` (about 2 min).
4. **Splat A/B run** (300k/150k, SH0/1, stochastic, scale):
   `adb shell 'echo ab > …/files/bench'`, same logcat → `bench_ab.txt` (about 3 min).
5. **Journey run** (normal flight at full throttle): `adb shell 'touch …/files/bench'` → `bench_flight.txt`.
6. Pick the preset with B in the headset (it is saved: no rebuild needed) → one normal play-through, worn by you (short): test the wand steering by pointing, then by the left stick. Is it comfortable? Are the rings too hard?
   Hands check: do the gloves sit in your real hands, the right way round? Does the wand point where your fist points? If it's rotated, note which way (one Inspector value fixes it).
   Flight-feel check: rumble too strong or weak (`rumbleMax` 0.22)? Motes visible, or too busy (`motesPerSecond` 26, size 7–12 cm)? Whooshes too loud (`whooshVolume` 0.7)? Any queasiness → lower `cruiseSpeed` to 5.5 first.
7. Copy the three txt files into `Logs/bench/` (evidence for the report).
After each run: `adb shell am broadcast -a com.oculus.vrpowermanager.automation_disable` to restore the proximity sensor.

### Suggested order (with the headset tomorrow)
| When | Do |
|---|---|
| Tonight | 6/7 LITE prep + benchmark; log numbers; rebuild APK |
| Tomorrow morning (headset) | Benchmark → lock preset; test today's NPC fixes; feel-test the movement |
| Tomorrow midday | 5 wand steering + rings; 4 move smoothing → headset test |
| Tomorrow afternoon | 2 village (lite) + 1 story opening (lite) → headset test |
| Tomorrow evening | **Final recording** (shot list in `REPORT_PLAN.md`), 2–3 takes |
| Thursday | Write the report (this log = sections 2, 4, 5, 6); finish log 4 |
| Fri morning | Proofread, PDF, submit (done by 2 pm, not 3:59) |
| Skip if late | 3 (third person in VR); only mention it as future work |

---

## PART C: evidence to collect as we go
- Before/after screenshots with the same camera position (Editor) for every visual fix.
- Benchmark CSV for each preset (FPS + worst ms at each position).
- Editor stats before/after (draw calls, triangles, shadow casters).
- Headset video timestamps for every claimed feature.
- An AI-use line for each task: what the AI did, what was wrong, how it was checked.
