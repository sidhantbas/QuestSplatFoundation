# Walkable: the invisible collision structure of the temple

Everything here is invisible in the game. It's what the guide character and the XR player physically walk on and
bump into. The splat is only the picture.

| Object | Layer | What it is | Built by |
|---|---|---|---|
| `Walkable/WalkSurface` | WalkSurface (22) | **What the characters walk on.** The floor below, smoothed: splat bumps averaged out, every step or tier up to 0.6 m turned into a ramp (about 29° for a 0.3 m step), taller walls kept | **Tools ▸ Walkable ▸ Build walk surface** (`Assets/Editor/Walkable/WalkSurfaceBuilder.cs`) |
| `Walkable/Floors` | FloorDetail (21) | The original floor height field measured from the splat (0.1 m cells, vertical risers). Collides with nothing; only raycasts hit it, so FootIK plants the feet on the real treads | **Tools ▸ Walkable ▸ Build colliders** (`WalkableBuilder.cs`, from `walkable_geometry.json`) |
| `Walkable/Columns` | Default | 24 capsules at the colonnade columns | same |
| `Walkable/Walls` | Default | 256 boxes: piers, wall faces, railings, the niche back wall (3 switched off for the stage door) | same |

**Order after any rebuild:**
1. Build colliders.
2. Build walk surface.
3. Backstage ▸ Build room.

**Undo:** Tools ▸ Walkable ▸ Remove walk surface puts `Floors` back on the Default layer and re-enables the stage-aisle
half steps.

## Measured (2026-12-03, guide CharacterController, 3.2 m/s)
| Test | Original floor | Walk surface + ground snap |
|---|---|---|
| 40 key routes (stage tiers up and down at 5 positions, both colonnade stairs at 8 positions, terrace ↔ front edge at 5 positions, plaza ↔ terrace, stage end ramps) | 36 / 40 | **38 / 40** |
| Frames off the ground on those routes (hopping) | 4.7 % | **1.0 %** |

The two routes that still fail hit real obstacles that a person walks round: a 0.7 m block on the stage at x ≈ −2,
and the 4 m pier at the left end of the terrace.
