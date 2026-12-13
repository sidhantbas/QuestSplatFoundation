# Landscape: the hill around the temple (blockout)

**Build:** Tools ▸ Landscape ▸ Build hill blockout (`Assets/Editor/Landscape/HillBuilder.cs`). It reads
`hill_design.json` and rebuilds the `Landscape` root. Change numbers in the JSON and build again.

## What it makes (Unity metres, y = 0 the upper terrace, the arch faces +Z)
- **Terrace (inside the wall)**
  - Under the temple splat and within 1 m of it, the captured ground is kept exactly, vertex for vertex.
  - Elsewhere it is a smooth, level surface (a weighted mean of the captured heights at the splat's edge), blended in
    over 4 m. The terrace is all paving.
  - The splat footprint comes from a top-down render of the splat alone. The last good render is cached in
    `Generated/temple_footprint.png`.
- **Terrace wall:** a rounded rectangle at x ±41.5, z −26..34 (corner radius 8). It clears the splat by more than 4 m
  everywhere; the build reports the number of cells that are too close, which should be 0.
  - Wall face: 2.1–3.6 m above the lawn.
  - Stone parapet: 0.75 m, with a 0.45 m coping.
  - Planting bed: 3 m wide and 0.3 m high along the inside of the parapet. It hides where the ground steps down to the
    lawn.
  - The top runs level: the terrace height is smoothed along the outline, never dropping below the terrace.
  - Materials: WallStone, Coping, PlantingBed.
- **Grand staircase** at the front centre:
  - 12 m wide, about 16 steps of 15.5 × 36 cm (23°), from a 1.8 m landing down to the lawn at z ≈ 40.
  - Cheek walls on both sides.
  - The terrace in front of the landing is flattened to the landing height.
  - The step mesh is on the FloorDetail layer (raycasts only), so FootIK plants the feet on the real steps. Characters
    walk on an invisible ramp on the WalkSurface layer.
- **Plateau (lawn)** at y −3 (`plateau_y`), a rounded rectangle with a slightly wobbly edge: front z 48, back −60,
  sides ±66.
- **Slopes** by direction:
  - front: a gentle meadow, 30 m drop over about 130 m
  - sides: steep and rocky, about 40 m drop
  - back: an 18 m cliff, then a talus slope
  - beyond: a valley, then a ring of far hills rising about 120 m from 320 to 1,100 m out
- **Path:** starts at the foot of the staircase (the build overrides the first waypoint) and winds through the JSON
  waypoints down the front meadow to (0, 208).
  - About 267 m long, 30 m drop, at most 14% grade.
  - 3.4 m wide, cut into the slope with 7 m soft shoulders.
  - The steep banks at its bends are marked as rock. That's where the dry-stone walls will go.
- **Mesh:** one height grid with no cracks, in 56 tiles.
  - Cells are 1 m near the temple and the path, growing to about 100 m at the 1.5 km edge.
  - 215k vertices in total, with MeshColliders.
  - Two materials: the real plaza `Paving` inside the terrace wall, and `Terrain` everywhere else.
- **Ground materials** (`Terrain.mat`, shader `Shaders/TerrainBlend.shader`):
  - Four CC0 textures blended per vertex: grass, path dirt, rock and cobble (sources in `Textures/CREDITS.md`).
  - The builder writes the blend weights into the vertex colours (r grass, g dirt, b rock, a cobble):
    - **rock** on slopes over about 30°, with a noisy threshold;
    - **path** along the path, with a noisy edge, so the 1 m grid no longer shows as steps;
    - **cobble** on the first and last ~20 m of the path, plus a round apron at the foot of the stairs;
    - **worn dirt patches** scattered in the grass.
  - The shader blends by height: each texture's own brightness sharpens the edges, so stones poke through the
    grass instead of smearing.
  - Rock is mapped triplanar, so cliffs don't stretch. A large-scale brightness variation breaks up repeats.
  - Cost: 6 texture samples, main light, shadows and fog only. Cheap enough for Quest.
- **Stone:** wall face `large_sandstone_blocks_01`; coping, stairs and cheeks `white_sandstone_blocks_02`; bed soil
  `brown_mud_leaves_01`. All URP/Lit with normal maps, world-metre UVs.
  - Tints in `HillBuilder.cs` (`WallTint`, `GrassTint` and so on) were calibrated so the wall matches the grey of the
    splat's limestone and the grass is a natural mid green.
- **Path dressing** (`Path dressing` in the scene; built along the finished path, 0.5 m samples):
  - Each side of the path is classified by the ground 6 m from the centre. The path mostly runs on a raised ridge,
    so most edges fall away.
    - **Dry-stone parapet** where the drop is over 2 m: on the edge, 0.5 m above the path, 0.45 m thick, footing down
      to the falling ground. It sits on top of the rocky embankments. 3 runs.
    - **Wooden post-and-rail fence** where the drop is 0.8–2 m: posts every 2.5 m, rails at 0.5 and 0.95 m. 6 runs,
      130 m in all.
    - **Dry-stone retaining wall** where the ground rises over 1 m: at the foot of the bank, with stepped-down ends.
      1 run.
    - The classifier fills gaps under 3 m and drops runs under 4 m.
  - **Lamps:** 12 iron lamps with warm lanterns: every 30 m (alternating sides, never in a wall), two flanking the
    stair foot, one at the bottom.
    - Each has a point light set to **Baked**, so it costs nothing at runtime; it lights up after the step 7 bake.
  - **Signposts:** at the stair foot, "TEMPLE OF MUSIC" on one face and "MEADOW PATH 270 m" on the other. At the
    bottom, "TEMPLE OF MUSIC" / "UP 270 m". The lettering uses `Shaders/SignText.shader`, because the built-in text
    shader draws through the board in URP.
  - **Colliders:** the walls use their own mesh. The fence uses an invisible 1.2 m slab (`Fence collider
    (invisible)`), too high to step over. Lamps get capsules, signs boxes.
  - Thresholds are constants at the top of `BuildPathDressing` in `HillBuilder.cs`: `WallRise`, `FenceDrop`,
    `ParapetDrop`, `LampEvery`.
- **Rocks and plants** (`Vegetation` in the scene; `HillBuilder.Vegetation.cs`; deterministic from the seed):
  - **Rocks:** 261 rocks from 8 Poly Haven CC0 scans (sources in `Textures/CREDITS.md`).
    - They sit on the rocky slopes (the terrain's rock weight) plus a few clusters in the meadow, never within 1.8 m
      of the path. Big ones get small companions.
    - Each is partly sunk and tilted to the slope.
    - LODs: the full scan (1.1–1.8k tris) up close, ~300 tris in the distance, culled below 1.2% of screen height.
      Convex collider.
    - The Namaqualand granite is tinted towards the temple's grey limestone.
  - **Trees** (procedural, `Editor/Landscape/FoliageMeshes.cs`):
    - 4 formal **Italian cypresses** flanking the stair foot.
    - About 110 more in groves round the hill, denser on its own flanks. They avoid the path (at least 6.7 m away),
      the terrace (7 m), slopes over 24° and rock.
    - Mix: cypresses (~300 tris) and round broadleaf trees (~700 tris), with understory bushes.
    - Trunk capsule colliders. Culled when under 0.6% of screen height.
  - **Planting bed:** a hedge of 260 bushes (every 4th flowering, pink or white) along the parapet, and drifts of
    yellow, white, lavender and red flowers along the inner edge.
    - Combined into 12 meshes.
    - An invisible 1.8 m barrier on the bed's inner kerb keeps people out of the plants. It's open at the stairs.
  - **Meadow grass and wildflowers:** a runtime `FoliageField` (`Runtime/FoliageField.cs`).
    - GPU-instanced in 12 m chunks, generated the first time a camera comes near.
    - Density follows the terrain's grass weight (read from the terrain mesh by `Runtime/TerrainSampler.cs`), so
      nothing grows on the path, rock or paving.
    - Grass is clumped by noise; flowers grow in drifts.
    - Grass draws to 24 m and flowers to 34 m. Both shrink to nothing near those distances, so nothing pops in.
    - No colliders: you walk through the grass.
  - **Shader** `Shaders/Foliage.shader`:
    - solid low-poly geometry (no alpha cut-outs, which are slow on Quest);
    - vertex colours (sRGB) for colour, vertex alpha for wind bend;
    - wind sway, light through the leaves, shadows, fog.
  - **Triangle budget for the vegetation** (estimated with LODs, 90° view):

    | View | Objects | Grass and flowers |
    |---|---|---|
    | Stair foot, looking at the temple (worst) | 145k tris | 82k tris |
    | On the terrace | 62k tris | 44k tris |
    | Mid path | 23k tris | 72k tris |

    These counts don't include the splat or the terrain. Check them on the headset in step 9.
- **Sky, far mountains and haze** (`Editor/Landscape/SkyBuilder.cs`; Tools > Landscape > Bake sky and far mountains;
  also run at the end of the hill build):
  - **Sky:** `Shaders/SkyBake.shader` paints a 4096×2048 panorama once in the editor: a gradient from the horizon
    haze to a clear blue zenith, a soft glow round the sun, and light fair-weather clouds that thin towards the horizon.
    - Saved as `Sky/sky_panorama.png`, used through `Sky/SkyPanorama.mat` (Skybox/Panoramic). On Quest it costs no
      more than any image skybox. Ambient light and reflections come from it.
    - The old `TempleOvercastSky` material is untouched: set it back in Lighting > Environment to undo.
  - **Far mountains:** four rings of ridge silhouettes 1.65–1.95 km out (`Backdrop (far mountains)` under
    `Landscape`).
    - Each range is taller, paler and bluer than the one in front, and fades to the haze colour at its foot, so the
      valleys read as mist.
    - Unlit vertex colours (`Shaders/Backdrop.shader`), 32k tris in total, 4 draw calls, no shadows.
  - **Haze:** the fog colour equals the sky's horizon colour (checked at bake time), so the hills fade into the
    mountains and sky with no seam.
  - Camera far planes are 2600 m so the far ranges aren't clipped.
- **Baked lighting** (`Editor/Landscape/LightingBuilder.cs`; Tools > Landscape > Prepare lighting, which the hill build
  also runs, then **Tools > Landscape > Bake lighting**, about 20 s on the GPU lightmapper):
  - **Mode: Distance Shadowmask.**
    - Within the URP shadow distance (50 m) the sun's shadows stay realtime, so the guide, the playground props and
      the grass are shadowed properly.
    - Beyond that they come from the baked shadowmask.
    - Bounce light, sky light and contact AO are baked everywhere.
    - Settings asset: `Lighting/TempleLighting.lighting`.
  - **Lightmapped** (one 2048 map + shadowmask, about 1.4M texels):
    - the terrain tiles, with planar lightmap UVs; density is 4 texels/m round the terrace, falling to 1 near the hill,
      0.8 farther out and a few cm⁻¹ at the horizon;
    - the terrace wall and stairs;
    - the path walls, fences and lamps (lightmap UVs unwrapped automatically).
  - **Light probes** (1886, generated):
    - Placement: a grid over the hill (8 m near the top and the path, 16 m out to 260 m), a 4 m grid on the terrace and
      temple floor, and two in every tree.
    - They light the rocks, trees, bushes, the planting bed, the guide, the playground props and the meadow grass.
  - **The temple's shadow.** A splat has no surface, so it casts no shadow. A stand-in mesh is voxelised from the
    splat itself.
    - Script: `pipeline/landscape/temple_shadow_proxy.py`, using the same matrix as the Temple GameObject.
    - It keeps only solid splats, uses 0.4 m voxels, drops floaters and merges faces: 18.8k tris.
    - It's Shadows Only, so it's never seen. It casts the temple's shadow on the terrace, baked, and on anyone walking
      behind or under the colonnade, in realtime.
    - It becomes a normal caster only while baking, because the GPU lightmapper skips Shadows Only renderers.
  - **Sun:** Mixed, baked shadow angle 2.5° (soft edges). Shadow strength raised from 0.3 to 0.65: the baked sky light
    keeps the shade soft, and shadows now ground the trees, walls and temple.
  - **Lamps:** the 12 lamp lights are baked, without shadows (the light sits inside the lantern).
  - **Shaders:**
    - `TerrainBlend` now samples the lightmap and shadowmask, and has a Meta pass so the lightmapper sees the real
      ground colours.
    - `Foliage` uses probe occlusion and has a Meta pass, so leaves bounce green.
  - **Gotchas found:**
    - The lightmapper silently ignores meshes with **no UV channel**: they cast no baked shadow. The procedural trees
      and the proxy get a planar UV0 for that.
    - **Re-bake after every hill rebuild**: the build replaces the meshes, so it clears the old bake.
- **Soft light:**
  - The sun is high and comes from the front (rotation 52°, 160°), lighting what a visitor looks at, as in the splat.
  - Linear fog from 120 to 1,600 m.
  - Camera far planes are 2,000 m.
- **Temple splat cleanup (step 8):**
  - The Temple now loads `Assets/Splats/Temple/temple_core_deblob_top4_backstage_vrclean.ply` (840,228 splats). The
    previous file is untouched; set `m_SourcePath` back to `..._backstage.ply` to undo.
  - It was made by `~/SplatData/temple/scripts/vr_floaters.py`, which judges splats from 795 visitor viewpoints
    (terrace, stage, colonnade, lawn ring, path top) instead of the photo cameras.
  - Splats that the real photos clearly rely on are protected. Only the rest are touched:
    - 997 deleted (floaters, sky blobs, veils);
    - 4,946 roof and cornice spikes trimmed back to the building;
    - 18,731 pure-black splats recoloured from their neighbours.
  - Held-out photo score is unchanged: edge F1 0.8006 vs 0.8002, building PSNR −0.001 dB.
  - The change is subtle. An aggressive variant (try6, 6k deleted, 39k recoloured) looks cleaner from behind but
    costs 1 dB against the photos. It is kept in `~/SplatData/temple/05_cleaned/vr_floaters/try6.ply`.
  - Previews: `pipeline/landscape/previews/step8_*` (before | shipped | aggressive).
- **Playground items** are re-seated on the new ground. `Playground/Ground (clean paving)` is switched off, and a
  Playground rebuild leaves it off while `Landscape` exists.

## Walk test (guide CharacterController, 3.2 m/s, 2026-12-03, with rocks and plants)
| Walk | Result |
|---|---|
| Terrace (XR start) → stairs → down the whole path, following its curves | reached the bottom, 90 s, y 0.3 → −33.5, 0.1% airborne |
| Bottom → up the path → up the stairs → terrace | reached, 90 s |
| Straight down and up the staircase | reached, 16 s |
| Walking off the path through the fence at (−28, 79) | blocked 1.8 m from the centre |
| Walking off the path through the parapets at (−27, 86) and (32, 118) | blocked 1.7 m from the centre |
| Walking from the terrace into the planting bed (side, front) | stopped at the bed barrier (x −38.2, z 30.7) |
| Loop on the lawn round the wall | reached, 97 s |
| Guide tour (28 stops, incl. backstage) | loop complete, 176 s |

## Next (from the concept image)
2. ~~Terrace retaining wall and central staircase~~ (done).
3. ~~Ground materials~~ (done) (grass, dirt, cobble).
4. ~~Path dressing~~ (done): dry-stone parapets and walls, rail fences, lamps, signposts.
5. ~~Rocks and plants~~ (done).
6. ~~Far mountains, sky and haze~~ (done).
7. ~~Baked lighting~~ (done).
8. ~~Floater cleanup on the temple splat~~ (done, photo-safe; the remaining roof wisps and the dark patch at the back base are protected because the real photos rely on them; fixing those needs retraining with views from behind).
9. Quest frame-rate check.
