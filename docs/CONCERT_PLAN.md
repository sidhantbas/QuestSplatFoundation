# Concert at the temple: study + build list

## REVISED SCOPE (2026-12-07): small DJ set, no crowd
The big concert (sections below) is cut down to a **small DJ set with 5–10 people**. Kept for reference only.

| Keep / add | Detail |
|---|---|
| DJ booth | table with a black front panel, 2 decks + mixer (or controller), laptop, small booth light. **Under the arch on the stage deck** (y 1.83, z ≈ 3, facing the plaza): the arch frames it like a shell |
| Sound | 2 speakers on pole stands + 2 subs at the front corners of the deck (x ≈ ±6, z ≈ 4) |
| Lights | 2 light stands (T-bar with 2–4 small moving heads / pars) + a few coloured beams, 1 small haze; optional LED panel wall behind the DJ (≈ 4 × 2 m) |
| People (5–10) | 1 DJ; 4–6 dancing on the stage apron / top of the steps; 1–2 sitting on the steps or colonnade stairs; 1 at the bar / truck |
| Small extras | festoon string lights between the lamps and the rig (cheap, warm), 1 gazebo or bar table with drinks, 1 food truck (optional), a couple of flight cases, cables |
| Mood | late afternoon / golden hour + warm festoon lights |
| Music | needed: a track you have the rights to (DJ set = music is the point); spatial audio from the 2 speakers |

| Cut | Why |
|---|---|
| Crowd system (500–700 people), FOH tent, crowd barriers, big truss, 2 big LED screens, line arrays, toilets, big tents | not needed for a small set; saves the most Quest budget |

**People for 5–10**: they can be normal animated (skinned) characters. Budget ≈ 10 × 10k tris = 100k: fine.
Sources: Mixamo (free; different characters + "DJ", dance, sitting, talking animations), or copies of the Guide (one look only).

**Build order**
1. Greybox: booth, speakers, light stands, LED panel, festoon lines, bar, truck, people markers. Check scale.
2. Real props + materials.
3. People: DJ + dancers + sitters, animated.
4. Show: booth / stage lights, beams, haze, LED visuals, music, golden-hour mood.
5. Quest pass + APK.

---

Reference: `~/Downloads/Gemini_Generated_Image_tvdleutvdleutvdl.jpeg` (AI-generated concept).
Use it for the **event layout and mood only**. The building is our scanned v4 temple: the concept's arch, attic and
column proportions are invented by the image generator, not measured.

Built in a NEW scene, `Assets/Scenes/TempleV4_Concert.unity` (copy of the hybrid). The lab APK scene stays as it is.

---

## 1. What is in the image (zone by zone)

### A. Stage production (the hero)
| Item | What it looks like | Size (estimate, our metres) |
|---|---|---|
| Stage deck | black deck in front of the arch, black skirt on the front face | x ±7.6, top 1.83 (our stage height), front at z ≈ 10 |
| Stage roof | black canopy hung inside the arch, lighting bar under it | y ≈ 9–10, spans the arch opening |
| Ground-support truss | silver box truss: 4 towers + top beams joining them | towers at x ±8.5 and x ±17, height ≈ 10 m |
| LED screens ×2 | hung on the side truss wings, showing the band live | ≈ 5 × 3 m, centre y ≈ 6, x ≈ ±12.5 |
| Line-array speakers ×2 | tall black hung stacks beside the screens; subs on the ground | ≈ 1 × 4 m hung, subs 1 m cubes |
| Lights | par cans + moving heads on the bars, coloured beams through haze | 12–20 fixtures |
| Backline | drum kit on a riser, amps / cabinets, mic stands, wedge monitors | on the deck |
| Performers | 3–4 band members (guitar, bass, drums, vocal) | animated |
| Crowd barrier | black barricade along the stage front, photo pit behind | z ≈ 11, x ±12 |
| Side masking | black mesh fence panels closing the sides / colonnade stairs | 2 m tall |
| Road cases | black flight cases beside the stage | 0.6–1.2 m boxes |
| Haze | smoke drifting through the beams | particles (careful on Quest) |

### B. Crowd
- **Dense pit** in front of the stage, many with arms up: ≈ 500–700 people in x ±18, z 12–24.
- **Sparse people** around the edges, walking; people **sitting on the colonnade stairs**; some on the front balustrade.
- **Security** in hi-vis vests at the barriers.

### C. Front of house (FOH)
- Black pop-up tent in the middle of the crowd with the mixing desk, ringed by metal crowd-control barriers.
- Position ≈ (0, plaza, 21), ring radius ≈ 3 m.

### D. Festival facilities
| Item | Where in the image | Where for us |
|---|---|---|
| White marquee tents (pagoda) | left, behind the left colonnade | left plaza end / behind left colonnade |
| White pop-up gazebos | left front, right | edges |
| Food trucks ×3–4 + trailer | right side, serving windows open | right plaza end x 25–35 / lawn |
| Feather flags (orange, green, white) | right side | near trucks |
| Portable toilets (green) | stage right | behind the right barrier |
| Temporary fencing (black mesh) | right edge to the lawn | plaza right edge |
| Bins, generator | scattered | small props |
| Street lamps | already in the scene | keep |

### E. Site + nature (mostly have it)
- Paved plaza: have (plaza slab + paving).
- Front balustrade with a hedge row and wide steps down: we have `Terrace (blockout)` (wall, stairs at z ≈ 32–40); needs a balustrade + hedge dressing.
- Big trees (pines / cypress / oaks), hills behind: have vegetation + backdrop; may add a few big trees.

### F. Light + mood
- **Golden hour**: low warm sun from back-right, long shadows, haze / god rays.
- Problem: **the splat has overcast light baked in**. It cannot get real golden shadows.
  - Option 1: warm colour grade on the whole image (post-processing: affects splat + meshes alike; costs GPU on Quest).
  - Option 2: late-afternoon look without post: warmer sun on meshes, warm fog, golden sky. Cheaper, less dramatic.
- Stage lights are the strongest light source in the frame.

### G. Sound
- Music from the speakers (spatial), crowd noise, cheers. **Needs a track you have the rights to** (or royalty-free).

---

## 2. What we already have
- Temple: v4 splat (300k, stage trimmed) + ProBuilder stage, decks, attic; walk colliders.
- Plaza floor, lamps, benches, vegetation, terrace wall + stairs, hills, sky panorama.
- XR rig (walk / turn), QuestPerf HUD + presets, Guide character (22k tris, 65 bones: fine for 1, too heavy for a crowd).

## 3. What we need to get or make

| Need | How | Source | Effort |
|---|---|---|---|
| Truss, deck, roof, screens, speakers, barriers, fences, road cases | built by script (ProBuilder / meshes), simple hard-surface | me | small |
| Tents, gazebos, toilets, flags, FOH tent | built by script, canvas + metal materials | me | small |
| Food trucks | box body + windows + signage texture; nicer in Blender | me (or Blender) | medium |
| **Crowd people** | low-poly human (≈ 500–1,500 tris), 3–4 animations (cheer, bounce, idle, walk), baked to a vertex-animation texture, GPU-instanced, random clothing colours | **Mixamo** (free Adobe account, you download) **or** stylised people built by me (no download, looks simpler) | **large** |
| Performers | rigged + animated (guitar / drums / singing) | Mixamo animations | medium |
| LED screen content | looping video (or animated shader); a live camera feed is too expensive on Quest | short clip, or generated | small |
| Stage beams | fake volumetric cones (unlit, additive), a few real spotlights | me | small |
| Haze | a few large soft particles | me | small |
| Golden-hour sky | CC0 HDRI | Poly Haven | small |
| Textures (canvas, truss metal, mesh fence, truck paint) | CC0 | ambientCG / Poly Haven | small |
| Music + crowd audio | your track / royalty-free | you | small |

## 4. Quest 2 budget (the real constraint)
- Today at MEDIUM: 300k splats + ≈ 520k tris. The crowd is the risk.
- Crowd plan: ≈ 600 people. Near ones 3D (≈ 600 tris), far ones cheaper (LOD / impostors), one instanced draw per LOD;
  **no skinned meshes in the crowd** (the animation runs in the shader).
- Transparent effects (beams, haze) sit on top of the splat's own transparency: keep them few and small.
- Performers can be skinned (only 3–4).
- QuestPerf presets: crowd density + effects scale with HIGH / MEDIUM / LOW.

## 5. Build order (each step ends with renders to check)
1. **Layout greybox**: stage deck, roof, truss, screens, speakers, barriers, FOH, fences, tents, trucks as blocks. Check scale.
2. **Props**: real meshes + materials for everything in 1.
3. **Crowd**: instanced animated people, density zones, sitting people on the stairs, security.
4. **Show**: performers, LED video, beams, haze, music + crowd audio, golden-hour mood.
5. **Quest pass**: budget audit, presets, APK.

## 6. Decisions for you
1. **Crowd people**: Mixamo (best look; you download 1 character + 4 animations) or my stylised people (no download)?
2. **Golden hour**: colour grade (looks closer to the image, costs FPS) or cheap late-afternoon look?
3. **Music**: do you have a track to use?
4. **Props**: script-built in Unity (fast) or modelled in Blender (nicer, slower)?
