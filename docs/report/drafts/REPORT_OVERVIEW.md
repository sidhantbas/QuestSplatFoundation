# Wake the Temple: application overview (fact sheet for the report)

**Game name: Wake the Temple** (chosen 10 Dec). In the story, the venue is still called "the Temple of Music": the DJ voice lines and signposts use it.

State on **10 Dec 2026**; the submission build is **APK v8.6** (`Builds/Android/TempleV4_DJSet_v8_6.apk`, version 0.8.6).
These are facts and numbers, written as bullets. The report itself must be in your own words.
Anything marked ⚠ needs your check in the headset or in the video before you claim it.

---

## 1. One-line summary
A standalone **Meta Quest 2** VR experience:
- You fly a magic wand over a hillside town to a **real temple, scanned from a phone video as a Gaussian splat**.
- You light up the town on the way, then start a DJ festival on the temple plaza.

## 2. Platform and stack
- **Device:** Meta Quest 2, standalone (no PC). 72 Hz, so the frame budget is 13.9 ms.
- **Engine:** Unity 6000.3.28f1 (6.3 LTS), URP 17.3 (mobile asset: MSAA off, HDR off), Vulkan, IL2CPP, ARM64.
- **XR:** OpenXR 1.19 + Unity OpenXR: Meta 2.7, XR Interaction Toolkit 3.7.
  - Stereo is **Multi-Pass**, because the splat plugin does not support Single Pass Instanced.
- **Splats:** `org.nesnausk.gaussian-splatting` 2.0.0 (aras-p).
  - The `.ply` is loaded at runtime from StreamingAssets.
  - Sorted on the GPU, drawn into an off-screen image, then composited.
- **Tools:**
  - Blender (wand, gloves, village kit, DJ rig).
  - COLMAP and Brush (splat training), ffmpeg.
  - Own Python tools (cleaning, levelling, decimation).
  - Tripo (DJ model).
  - macOS `say` (DJ voice lines).
  - OpenStreetMap (village layout).

## 3. Player journey (what happens, in order)

| # | Stage | What the player does / sees | Main script |
|---|---|---|---|
| 1 | Title | "WAKE THE TEMPLE": press A. Meadow, temple on the hill. | `JourneyStartScreen.cs` |
| 2 | Call | The DJ calls over the PA (with a subtitle). The music is faint and far away. | `WandJourney.cs`, `Subtitles.cs` |
| 3 | Forest | Follow the fireflies to the wand on a rock. Grab it with grip or trigger. | `WandJourney.cs` |
| 4 | Flight | The trigger is the throttle; point the wand to steer. Corridor 30 m to each side and 24 m up around a 214 m path. 5 golden rings. | `WandJourney.cs`, `WandFlightFeel.cs` |
| 5 | Town lights | Each ring lights one of 5 sections of the town (67 glowing parts, 13 lamps). Missed sections stay dark. | `FestivalLights.cs` |
| 6 | Landing | Automatic soft landing on the plaza. Walking returns. The DJ greets you with your score. | `WandJourney.cs`, `BeatDrop.cs` |
| 7 | Finale | Press the glowing "DROP THE BEAT" button: count-in, the whole town lights up, confetti, music swell, end card (rings, % of town lit, time). | `BeatDrop.cs` |
| 8 | Free flight | After the finale, press A to fly anywhere over the town and the temple. Press A again to glide down. | `WandJourney.cs` (stage `Free`) |
| 9 | Explore | Walk the plaza (continuous move, snap turn), watch the DJ and 8 dancers on the beat. Third-person view of your own avatar (left stick click). | `PlayerAvatar.cs`, `MusicClock.cs` |

Controls:
- A: start / free flight.
- Trigger: fly. Grip/trigger: grab.
- Left stick: move or steer. Right stick: volume.
- Y: FPS readout. B: quality preset. Left stick click: third person.

## 4. Scene architecture (`Assets/Scenes/TempleV4_DJSet.unity`)

| Root object | What it holds | Size |
|---|---|---|
| `00_Environment_Splats` | Temple splat (75k on Quest, 300k in the editor), playground truck splat | 14 renderers |
| `01_Watertight_Visual_Meshes` | Hybrid temple: 28 measured Ionic columns, stage, steps, kerbs, backing wall, terrain | 1,047 renderers, 1.38M tris |
| `02_VR_Physics_Colliders` | Proxy colliders fitted to the scan (76 primitives) and walkable surfaces | |
| `03_Lighting_And_Sky` | Sun, sky, light probes | |
| `04_XR_Rig` | XR Origin, camera, controllers, locomotion (XRI) | |
| `05_Characters` | Player avatar (IK arms), DJ, 8 dancers | 10 animators |
| `06_DJ_Set` | Booth, LED wall, PA speakers, lights, bar, food truck | 56k tris |
| `06_WandForest` | Forest opening, firefly trail, wand rock | 34k tris |
| `07_Music + Journey` | MusicClock, journey path, rings, audio sources | 6 audio sources |
| `08_Village (Oia, OSM)` | Town built from real OpenStreetMap data: 34 houses, church, windmill, high street | 102k tris |
| `Game (festival)` | FestivalLights + BeatDrop (game logic) | |

## 5. Content pipeline (phone video → VR)
1. Phone video → ffmpeg frames.
2. COLMAP camera poses: 583 frames, all placed (first try: 285/292, 0.61 px error).
3. Brush training (30k steps) → 2.14M splats.
4. Own Python cleaning: crop, level the ~7° lean, scale to metres, trim the stage smear (5,591 splats removed).
5. Quest versions by importance (opacity × area): 300k → 150k → **75k** (`quest_decimate.py`; keeps 80.5% of the importance).
6. Splat → structure: columns, stage and steps measured from the splat and rebuilt as clean meshes.
   - Every element is labelled **observed / inferred / verified**.
   - Meshes are used for what you touch, the splat for carvings and surroundings.
7. Colliders fitted to the scan: stone/collider overlap 9% → 74%.

Evidence: `pipeline/temple/scripts/`, `DEV_LOG.md` 12 Nov–7 Dec.

## 6. Lab topics → features

| Topic | Feature in this app |
|---|---|
| Scripting / procedural | Editor builders for the journey path, NPCs, village and DJ set; beat clock; splat pipeline scripts |
| UI | World-space start screen, subtitles that follow the view, ring messages, end card, FPS HUD, presets, volume |
| Rendering / materials | Splats on mobile VR, hybrid mesh + splat, quality presets (splat size, SH band, render scale, foveation), festival lights (emission on/off) |
| Interaction / physics | Wand grab, physical button press (glove touch + trigger), sphere-cast flight that slides along walls and roofs, wand with spring "weight", haptics |
| Locomotion | Continuous move + snap turn; guided wand flight in a corridor; free flight; comfort vignette; no camera roll |
| Spatial audio | 3D PA speakers with a custom distance curve to 260 m + low-pass filter; Doppler pass-by whooshes; DJ voice lines; music swell |

## 7. Performance (Quest 2, headset on the desk, hands-free benchmark)

| Build | Change | Flight FPS | Plaza FPS |
|---|---|---|---|
| v8 | (stray debug camera rendering the scene twice) | 6.6 | 6.4 |
| v8.1 | Camera removed | 16.5 | 16.4 |
| v8.2 | LITE preset, 150k splat | 29.7 | 32.0 |
| v8.5 / v8.6 | 75k splat, per-version preset key | **38.5** | **43.4** |

- **GPU time (VrApi `App=`) in v8.6:** 24.3 ms in flight, 22.0 ms on the plaza, GPU 98% busy. Budget: 13.9 ms.
- **Profiler (9 Dec):** the CPU waits on the GPU, so the app is GPU-bound. Light probe interpolation wastes 2.8 ms of CPU per frame.
- **Without the splat**, the approach and plaza reach 72 FPS, so the splat is about half of the GPU frame.
- Evidence: `Logs/evidence/2026-12-09_*` (bench logs, flicker incident, top-10 bottlenecks, profiler write-up).

## 8. Comfort design decisions (for the UX section)
- Nothing moves or rolls the head camera except your own movement. Banking and "weight" go on the wand, the hands, sound and haptics.
- A vignette at flight speed.
- Snap turn at take-off, not smooth rotation.
- The third-person view moves your body ahead of you, not the camera.
- Guided corridor during the story; full freedom only after the finale.
- Automatic soft landing.
- A minimum height above the ground (2.2 m in the corridor, 1.2 m in free flight).

## 9. What changed vs. REPORT_PLAN.md (update these claims)
- FPS is now 38–43, not "10–24".
- Free flight exists now (after the finale). The plan said "guided path, no free flying".
- New since the plan:
  - Subtitles, rings → town lights, the DROP THE BEAT finale, the end card, free flight, wand physics.
  - The Oia village (OSM) and the forest opening.
- The playground scene `Temple.unity` is the old desktop test scene. It is not the submission.

## 10. Open items before submission
- ⚠ Headset feel test: wand weight, free flight, button press with a real hand.
- ⚠ Record the 2-minute video (shot list: REPORT_PLAN §5). Copy it off the headset: USB debugging needs "Allow" again, or sync through the phone app.
- Music: "Let It Happen" is copyrighted. Use the original 124 BPM loop for the submitted video.
- Dev log 4: finalise.
