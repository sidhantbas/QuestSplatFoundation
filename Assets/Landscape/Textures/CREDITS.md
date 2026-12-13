# Ground and stone textures

All from Poly Haven (https://polyhaven.com), licence **CC0** (public domain, no attribution required). Downloaded 2026-12-03 at 1K (diffuse + OpenGL normal).

| File prefix | Used for | Real-world size |
|---|---|---|
| `leafy_grass` | lawn and meadow (terrain red channel) | 2 m |
| `grass_path_3` | path dirt and worn patches (green) | 1 m (drawn at 1.2 m) |
| `aerial_rocks_02` | cliffs and slopes over ~30° (blue, triplanar) | 50 m (drawn at 12 m) |
| `cobblestone_05` | path top and bottom, apron at the stair foot (alpha) | 2.4 m |
| `large_sandstone_blocks_01` | terrace wall face | 3 m |
| `white_sandstone_blocks_02` | coping, stairs, cheek walls | 2 m |
| `brown_mud_leaves_01` | planting bed soil | 1.3 m |
| `rustic_stone_wall_02` | dry-stone parapets and retaining walls along the path | 1.5 m |
| `rough_wood` | fence posts and rails, signposts | 0.5 m (drawn at 1 m) |
| `weathered_brown_planks` | sign boards | 1.8 m |

# Rock models (Assets/Landscape/Rocks)

Poly Haven (https://polyhaven.com), licence **CC0**. Downloaded 2026-12-03 (glTF, 1K textures). Simplified headlessly
in Blender with `pipeline/landscape/blender/decimate_rocks.py`: seams welded, the set split into single rocks,
decimated to 1.1–1.8k tris plus a ~300-tri `_lod1`, origin at the bottom centre.

| Model | Rocks | Original tris |
|---|---|---|
| `boulder_01` | 1 | 66k |
| `namaqualand_boulder_02` | 1 | 98k |
| `namaqualand_boulder_03` | 1 | 65k |
| `namaqualand_boulder_05` | 1 | 90k |
| `rock_moss_set_01` | 4 (`_a` to `_d`) | 9–17k each |

The plants and trees are procedural (`Assets/Editor/Landscape/FoliageMeshes.cs`): no third-party assets.
