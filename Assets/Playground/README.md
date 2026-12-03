# Playground around the temple

**Plan → copy → build.**

1. **Plan** on the planner page (claude.ai artifact "Temple Playground Planner"): a site plan of the temple in Unity
   metres. Add assets from the palette, drag them, rotate with Q / E, set the VR start. Items that overlap the temple
   are outlined red.
2. **Copy layout** on the page.
3. In Unity, with `Assets/Scenes/Temple.unity` open: **Tools ▸ Playground ▸ Build from clipboard**.
   It saves `layout.json` here and rebuilds the `Playground` object. **Build from layout** rebuilds from the saved file.

| File | What it is |
|---|---|
| `layout.json` | the plan: `xr_start` and `items` (`asset`, `x`, `z` in metres, `yaw_deg`, `scale`) |
| `ground_height.json` | 1 m ground-height grid from the temple capture; every item is set on the ground there |
| `Assets/<name>/` | captured assets: `<name>_quest.ply` (100k splats) + `<name>.asset.json` (upright, base at 0, metres, front +Z) |
| `Materials/` | placeholder materials for planned assets |

**Captured** assets come from the object pipeline (`/Users/sid/SplatData/objects`, `objcap.py`, then
`normalize_asset.py --length-m <real length>`); copy the asset folder here. **Planned** assets (bench, tree, lamp,
kiosk, sculpture, sign, viewpoint) are placeholder boxes with real footprints until they are captured.

Frame: X right, Z towards the plaza (the arch opening faces +Z), Y up, y = 0 = the upper plaza terrace. Yaw 0 = the
asset's front faces +Z; +90° turns it to face +X.

## Clean ground (rebuilt with every build)

- The temple splat in the scene is `Assets/Splats/Temple/temple_core_deblob.ply` (858,210 splats: `temple_core.ply` with
  sky haze and attic-top blobs removed and a flat stone cap on the attic, `scripts/deblob.py`). `temple_core.ply`
  (855,494 splats) is the handoff file trimmed to
  the building (+2 m), the planters, hedges and rear wall (+0.5 m), and the terrace inside the curved kerb. The
  scattered plaza wisps beyond are gone. `temple_refined_cut.ply` (the untrimmed handoff) is kept beside it.
- `Ground (clean paving)` under `Playground`: a mesh on `ground_height.json` → `mesh_heights` (the local lowest ground
  within 3 m, smoothed, 5 cm down, so it never covers the splat floor), with a flat skirt out to 250 m. Under the temple
  it is lifted to 5 cm below the walkable floors (`scripts/ground_follow_walkable.py`, reads
  `Assets/Walkable/walkable_geometry.json`; re-run it after rebuilding the walkable geometry), so the paving no longer
  shows through gaps in the colonnade and stage floors far below them. It carries a
  MeshCollider for walking and physics.
- Paving: `Textures/paving_raw0616.png`, a seamless 2 m tile made from the real plaza paving in frame `raw_0616`;
  material `Materials/Paving.mat`, tint (0.97, 0.95, 0.91) warmed to sit with the sandstone under the blue sky.
- Items stand on the ground mesh. The old ProBuilder test plane is disabled.
