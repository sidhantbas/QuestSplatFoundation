# Report plan: Wake the Temple (EEEM067 coursework)

The game was renamed from "Temple of Music" on 10 Dec. "Temple of Music" is now the venue inside the story.

**Deadline: Fri 11 Dec 2026, 4:00 pm.** It's about 2.5 days away (written Tue 8 Dec, late evening).
What gets submitted: the **APK/app**, **one headset video (max 2:00)**, a **PDF report (max 10 pages, not counting the title page and references)**, and the **4 dev logs**.

Sources: `~/brain/modules/ar-vr/coursework/Coursework (80%)/EEEM067_coursework_introduction.pdf` (the official brief).
The EcoQuest draft in Downloads is another student's report. **Use it for layout ideas only. Never copy its wording.**
Your report must be in your own words, and the AI section must disclose AI use honestly (the brief says undisclosed AI use can be treated as misconduct).

---

## 1. How you're marked, and where we stand

| Criterion | Weight | What we already have | Gap / risk |
|---|---|---|---|
| Technical implementation | 20% | Working Quest 2 APK: start screen → DJ call → wand grab → guided flight → landing → walking, 9 animated characters, beat-synced music | **Frame rate 10–24 FPS** on the headset (needs 72). This is the biggest risk. |
| Integration & complexity | 20% | 6 lab topics plus a full **video → Gaussian splat → Unity** pipeline (COLMAP, Brush, own cleaning tools), proxy collision, hybrid mesh+splat, a rig built in Blender | Strong. Just explain it clearly. |
| VR design & UX | 20% | Comfort vignette in flight, guided path (no free flying), start screen, volume, quality presets, FPS HUD hidden while recording | Low FPS hurts comfort (eye strain on 7 Dec). Must fix or clearly mitigate. |
| Communication & planning | 20% | Logs 1, 3 and 4 (draft); this plan; timestamped video | **Log 2 was missed** (already admitted in log 3). Log 3 describes a throwing table and targets that are **no longer in the build**: explain the change in direction. |
| Reflection, AI use, problem-solving | 10% | Lots of real, measured problems and fixes (list in §5) | Write the AI section honestly (see §6). |
| VR/AR opportunities | 10% | Topic fits naturally: heritage capture, virtual venues, splats on mobile VR | Needs **academic references** (list in §7). |

---

## 2. Submission scene: `TempleV4_DJSet` (APK "Temple DJ Set")
Reasons: it's the newest and the lightest of the two (v4 splat, 1.05M triangles against 1.56M), it has the full story, and it has the benchmark tool.
The playground (`Temple.unity`) is the desktop/keyboard test scene. Mention it as your "desktop regression loop" (`DesktopWalk.cs`), the same idea EcoQuest uses.

## 3. Lab topics: claim 6, each with evidence

| Lab topic | How Temple of Music uses it | Evidence (file / video time) |
|---|---|---|
| Scripting & procedural content | Editor builders generate the scene (journey path baked over the terrain, NPCs, DJ set), MusicClock beat sync, the splat pipeline tools | `JourneyBuilder.cs`, `NPCBuilder.cs`, `MusicClock.cs`, `pipeline/` |
| UI design | World-space start screen, volume bar (right stick), FPS readout (Y), quality preset (B), hint text | `JourneyStartScreen.cs`, `QuestPerf.cs`; video 0:00, ~1:10 |
| Rendering & materials | Gaussian splat rendering on Quest, URP mobile pipeline, HIGH/MEDIUM/LOW presets, hybrid mesh+splat, camouflage panels, trimmed shadows | splat files, `QuestPerf.cs`, HybridGates sheets, FPS numbers |
| Interaction & physics | XRI wand grab (grip/trigger near the wand), proxy colliders fitted to the scan, ramp colliders on the steps | `WandJourney.cs`, `Walkable/`, proxy overlay figure |
| Locomotion | Continuous move + snap turn on the plaza; **guided wand flight** with trigger throttle, smooth landing and comfort vignette | `WandJourney.cs`; video flight segment |
| Sound & spatial audio | 3D PA speakers with a custom distance curve (to 260 m) and a low-pass filter, so music gets louder and brighter as you approach; 2D soundtrack swell during flight; DJ voice lines; dancers on the beat | `JourneyBuilder.cs` (rolloff/cutoff curves), `MusicClock.cs` |

Optional 7th, only if there's time: a small **hands-on interaction on the plaza** (for example, hitting sample pads on the DJ booth that play on the beat). This strengthens Interaction & physics, which currently rests mostly on the wand grab.

---

## 4. Must-do list, in order

| # | Task | Where | Time | Status |
|---|---|---|---|---|
| 1 | Rebuild the APK with today's fixes (dancers, glow) | Mac | 5 min | ☐ |
| 2 | **Prepare the frame-rate fix:** quality presets that switch the splat (300k / 150k), simpler splat colour, fewer shadow casters, render scale; plus a benchmark run that logs FPS for each | Mac | 1–2 h | ☐ |
| 3 | **Headset session:** run the benchmark *with the headset on the desk*, pick the best preset, lock it in, rebuild | Lab | 30 min | ☐ |
| 4 | **Record the final video** (shot list in §5): practise once, record 2–3 takes, keep the best | Lab | 30 min | ☐ |
| 5 | Copy the recording and the benchmark logs to the Mac/drive | Lab | 5 min | ☐ |
| 6 | Finalise and submit dev log 4 (draft exists) | Mac | 20 min | ☐ |
| 7 | Write the report (outline in §8). Figures: pipeline diagram, splat vs hybrid, proxy overlay, FPS chart, video stills | Mac | 6–8 h | ☐ |
| 8 | Export PDF, check ≤10 pages, submit APK + video + PDF | Mac | 30 min | ☐ |

**Open question: when do you next have the lab headset before Fri 4 pm?** Tasks 3–5 depend on it.

**Music warning:** the flight uses "Let It Happen" (copyrighted). It's fine for a private demo, but for a submitted video the safer choice is the original 124 BPM loop we generated. Decide before recording.

---

## 5. Video shot list (max 2:00, recorded on the headset)

| Time | Feature | What must be visible |
|---|---|---|
| 0:00–0:06 | Start screen | "WAKE THE TEMPLE – press A", the meadow, the temple on the hill |
| 0:06–0:18 | Story + spatial audio + **subtitles** | DJ calls over the PA (caption under the view); music faint at 200 m; turn to the forest |
| 0:18–0:30 | Interaction | Follow the fireflies, reach out, grab the wand ("There it is!" caption) |
| 0:30–1:00 | Locomotion + **goal** | Trigger flight, steer through rings: "Ring 2 / 5: the town lights up!", the street lights come on below you; vignette at speed |
| 1:00–1:12 | Landing + **score** | Lands on the plaza; DJ greets you with your score (caption); glowing "DROP THE BEAT" button in front of the stage |
| 1:12–1:30 | **Finale** | Walk up, press it: "Three! Two! One!", the whole town lights up, confetti, music swells, end card (rings, town lit, time) |
| 1:30–1:45 | Characters + spatial audio | Walk toward the stage: music louder; DJ and dancers on the beat; third-person view (left stick click) shows your walking avatar |
| 1:45–2:00 | UI / rendering | Y = FPS, B = quality presets; close-up of the hybrid temple (mesh columns + splat carvings) |

**Record tip:** steer through at least 3 rings, so the lights coming on are visible in the flight shot. Sit down; keep each take short.

Rule from the brief: if a feature isn't clearly shown, it's hard to give it marks. Only claim what's in the video.

---

## 6. Material for sections 5 and 6 (challenges, AI use)
These are real events with measurements. Pick the best 6–8 for the challenges table (problem → cause → fix → how verified).

- **A splat has no surface.** Colliders were fitted to the scan: overlap with the stone rose from 9% to 74%; 76 proxy primitives replaced about 105k collider triangles.
- **Fast throws passed through walls** (3 of 17 at 25 m/s). Continuous collision detection fixed it (0 of 17).
- **The scan leans about 7°** (depth bias from filming upwards). Each column row's lean was measured and matched.
- **Faint splats aren't always haze.** Removing them by brightness made walls see-through, so removal switched to being based on location.
- **Stage smear.** 5,591 splats were removed within 0.8 m of the stage surface (`v4_stage_trim.py`).
- **Frame rate on the Quest 2: 10–24 FPS.** Benchmark: about 22 FPS in flight, 10 FPS on the plaza; 44–50 FPS with the splat switched off. That proves the splat is the bottleneck (see-through layers, sorting, drawing twice). Fix: (result of task 3).
- **Flicker and eye strain in the village build (9 Dec).** The tester saw the plaza and the start point flicker. Two causes: a stray debug camera left in the scene (made by the AI for screenshots) rendered the whole scene a second time, and the splat is fill-rate bound. Removing the camera: 6.6 → 16.5 FPS, tearing roughly halved; then a lighter splat preset: 29.7 FPS in flight, 32 FPS on the plaza, tearing 1.4/s. The cost test shows the splat is ~80% of the frame near the temple (10 → 67 FPS without it). Full write-up: `Logs/evidence/2026-12-09_flicker_incident.md`.
- **Feet skating on the player avatar (9 Dec).** The walk clip covers 0.9 m/s but thumbstick walking is 1.4 m/s, and the clip was never sped up, so the planted foot slid at 1.34 m/s. Fix: playback rate = speed / clip speed, speed from the thumbstick instead of the bobbing head, body placed with the final head pose. Measured with a planted-foot slip test: 1.34 → 0.44 m/s (0.44 is the method's floor: the same as the clip at its own speed).
- **Eye strain in testing (7 Dec).** An automated benchmark ran with head tracking off while the headset was worn. Lesson: benchmarks run only with the headset on the desk; normal launches always keep head tracking on.
- **Sitting dancers sunk into the steps (seen in the video).** The leg muscle direction on the custom rig was the opposite of what the code assumed, and "muscle 0" on this rig is a bent leg, not standing. Measured, fixed, and verified with renders.
- **Disk full mid-build** (117 MB free). Builds now go to the external drive; 18 GB freed safely (copy → verify → delete).
- **Tripo → Unity.** Chrome blocked the local bridge (local network access). The DJ came without a skeleton, so it was rigged with a Blender script (22 humanoid bones recognised).
- **A copied scene element floated in the other scene** (the floor shapes differ). Each object is now snapped to the floor that's actually visible beneath it.

**AI section (be specific and honest):**
- Claude Code: pipeline and Unity code, builder scripts, debugging, diagnosis, help with this plan.
- Tripo: the DJ 3D model.
- Generated audio: DJ voice lines, wind, chime, placeholder music loop (state which tool).
- Gemini: concept image for the event layout. It's AI-generated, so it was used for mood only; the building stayed the scanned temple.
- **Where AI was wrong, and how you caught it** (marks come from this):
  - It claimed a stair "ledge" that turned out to be the side wall (disproved by a walking test).
  - It assumed the opposite leg-muscle sign (disproved by measuring bone positions).
  - It ran a headset test while you were wearing the headset (process changed afterwards).
  - Its early ball-throw tests were aimed through a gap (fixed by tracing each throw).
  - It left a screenshot camera in the scene, which doubled the GPU load and caused flicker (found from the tester's description, fixed, and verified with an A/B benchmark).

## 7. Future directions (10%), with references to cite
- **Open challenge:** rendering Gaussian splats on standalone mobile VR (the per-frame sort, see-through overdraw, drawing for two eyes), and splats having no physical surface. Cite Kerbl et al. 2023 (3D Gaussian Splatting, SIGGRAPH) and work on compressed or level-of-detail splats.
- **Real-world opportunity:** digital heritage and tourism (capture a real site with a phone, explore it on a headset), virtual concert venues, event previews. Your "observed / inferred / verified" labelling matters here, because heritage needs honesty about what was reconstructed.
- **Research direction:** hybrid mesh+splat scenes chosen automatically; eye-tracked foveated splat rendering; streaming splat detail by distance. Evaluate them with comfort and presence questionnaires.
- **Also cite:** Boletsis 2019 (locomotion), a cybersickness reference (for example LaViola 2000, or Stanney et al.), Meta's performance guideline (72 Hz on Quest 2), a spatial audio / distance attenuation source.

## 8. Report outline (about 10 pages)
1. Overview (0.75 p): the story, Quest 2, what's original (a real temple scanned from a phone video).
2. Design & implementation (3 p): pipeline diagram → scene architecture → journey → audio → characters → the 6-topic table.
3. Video evidence (0.75 p): timestamp table matching §5.
4. Design decisions & UX (1.5 p): guided flight vs free flight, vignette, start screen, volume, presets, why the splat is kept for carvings and meshes for what you touch.
5. Challenges (1.5 p): table from §6 plus one paragraph on the frame-rate investigation.
6. AI use (1 p): table plus a reflection on what it got wrong and how you checked.
7. Future (1 p): §7.
8. Conclusion (0.5 p).
References (not counted).
