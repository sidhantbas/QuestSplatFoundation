# Image → 3D pipeline (copied from the working data folder)

Scripts and reports only; the source video, frames, COLMAP models, training runs and big splat files stay in the
local data folder (`~/SplatData`, tens of GB). The splats the Unity scene uses are in `Assets/Splats/` (Git LFS).

| Folder | What |
|---|---|
| `temple/scripts/` | temple capture → splat: frames, COLMAP, RGBA stencils, exposure normalisation, region cut, gates, edge score, deblob, top-edge clean, walkable geometry, Unity transform, ground grid, site map |
| `temple/README.md` | stage-by-stage log of the temple work (gates, decisions, numbers) |
| `temple/reports/` | gate results, analysis reports, before/after sheets (from `05_cleaned/`, `04_training/`) |
| `objects/` | object capture pipeline (`objcap.py`: frames → cameras → Vision masks → RGBA dataset → splat → mesh → Quest splat → realism report), Truck test results |
| `playground/` | site plan + the playground planner page (`planner/index.html`) |

Unity-side tools: `Assets/Editor/Playground`, `Assets/Editor/Walkable`, `Assets/Editor/Characters`;
character roadmap: `Assets/Characters/ROADMAP.md`.
