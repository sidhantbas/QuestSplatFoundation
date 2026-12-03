# Character movement pipeline: status and roadmap (2026-12-03)

Legend: ✅ working · 🟡 works, basic · ❌ missing

| # | Stage | Now | Missing / next |
|---|---|---|---|
| 1 | **Intake** (Tripo → Unity) | ✅ bridge import, humanoid avatar, 1.8 m scale, arm→holster weight fix, prefab | ❌ one-click **Tools ▸ Characters ▸ Import character**: move out of TripoModels, detect height + pivot offset, Humanoid, weight fix, prefab, report. Today these are separate scripts |
| 2 | **Animation set** | 🟡 5 procedural clips (idle, walk, **run**, point, beckon) | ❌ real motion: run, turn-in-place (90/180), start / stop, stairs up / down, talk gestures, idle variants. Source: Mixamo (same `mixamorig` skeleton, drop-in) or Tripo animate (exported FBX must contain the clips; check `AnimationStack` > 0) |
| 3 | **Locomotion** (how it moves) | 🟡 idle→walk→run blend (run at 3.2 m/s), CharacterController + gravity, steps up 30 cm, capsule bottom at the soles · `FootIK`: standing feet planted on the tread under each foot, hips drop (stair edge test: lower foot 20 → 14 cm above its tread, upper foot 4 cm) | ❌ foot IK while walking (needs clips with foot-contact data, i.e. mocap), turn-in-place, stride matched to speed (foot sliding), body lean on turns |
| 4 | **Navigation** (where it goes) | 🟡 hand-placed 20-stop route, straight lines, sidestep when blocked (sim: full loop, 0 skips) | ❌ NavMesh baked from the Walkable colliders (AI Navigation package) for real path-finding; stairs and ramps as nav links; tour stops edited in the Playground planner instead of in code |
| 5 | **Player interaction** | 🟡 guide mode (leads, waits, beckons, points, head tracks you) · control mode (**C**: WASD / stick, Shift run, Space point, B beckon, mouse-orbit camera) | ❌ VR: controller button to summon / toggle, guide reacts to where you look, subtitles or voice lines at each stop, comfort speed caps; first-person "possess" mode for VR |
| 6 | **Quest performance** | ✅ 22k tris, 65 bones, 1 material | ❌ ASTC texture compression at 2K, GPU skinning check, animator culling when off-screen, frame-time test on device together with the 850k-splat temple |
| 7 | **Validation** | 🟡 ad-hoc tour simulation (stops reached, heights, waits) | ❌ **Tools ▸ Characters ▸ Simulate tour** with a saved report: stops reached, stuck events, foot-to-floor error, time per loop; run after every route / collider change |

## Order (biggest gain first)
1. Real clips (2) + run blend (3): one Mixamo download session; biggest visual gain.
2. NavMesh (4) + walking foot IK (3, after mocap clips): movement that looks right everywhere, not only on the route.
3. One-click intake (1) + tour test (7): every new Tripo character goes in the same way.
4. VR interaction (5) and Quest profiling (6): once the bandmaster is final.

## Temple top edges (related visual item)
- Done: `scripts/top_edge_clean.py` on `temple_core_deblob.ply` → `temple_core_deblob_top4.ply` (in the scene):
  white sky-wisps removed along the attic top (5,590) and the wing balustrades (4,771), dark smear on the top line
  removed (2,186), the attic parapet strip repainted in the measured stone colour (1,008).
- Left: the parapet top line is slightly wavy from the terrace (the parapet was only ever photographed against the
  sky). Tried and rejected: removing large splats on the strip (exposes dark spots), shrinking splats that poke
  above the top plane (`temple_core_deblob_top6_REJECTED.ply`: barely changes the line, damages the floodlight). Remaining options: (a) fine-tune training on the top frames with the sky as transparent
  (alpha) so edge splats stop learning sky colour (the proper fix); (b) new footage of the top from higher up
  (pole / drone).

## Testing notes
- Editor Play mode with no headset: stopping Play mode crashed Unity once inside OpenXR's display shutdown
  (`XRDisplaySubsystem::Shutdown`). For desktop tests, untick *XR Plug-in Management ▸ Standalone ▸ Initialize XR on
  Startup* (re-tick before VR tests / builds). With it off, Play mode starts and stops cleanly.
