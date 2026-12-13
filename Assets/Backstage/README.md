# Backstage: the bandmaster's dressing room behind the stage door

**Rebuild:** run **Tools ▸ Backstage ▸ Build room** (`Assets/Editor/Backstage/BackstageBuilder.cs`). It deletes and
recreates the `Backstage` root.
- If you rebuild the Walkable colliders, run it again afterwards: it switches off the 3 Walkable wall boxes that close
  the doorway.
- If you re-run *Place guide in scene*, run it again afterwards too: it adds the guide as a door visitor.

## What is where (Unity metres; the arch faces +Z)
- **Door opening.** Measured in the splat from an orthographic render of the niche back wall:
  - x −0.59..0.75 (1.34 m wide);
  - threshold on the top stage step, y 1.72;
  - head y 3.75 (2.0 m tall).
- **Room.** x −3.6..3.6, z −8.2..−1.96, floor y 1.72, ceiling 3.2 m higher. The front wall is 0.22 m thick, behind
  the splat wall face at z ≈ −1.66.
- **StageDoor** (`StageDoor.cs`). Swings 100° into the room when the player's head or the guide comes within 2.3 m,
  and closes 2.5 s after everyone has left. The leaf has its own collider.
- **NicheBacking.** An opaque curved helper wall just behind the splat niche wall, textured with a capture of that wall
  (`Textures/niche_backing.png`). Without it the wall is see-through and fogs the doorway. How it's made:
  `pipeline/temple/scripts/niche_backing_capture.md` (originals in `~/SplatData/temple/scripts`).
- **StageAisle.** Invisible half steps on the 0.27–0.35 m stage tiers along the centre aisle (x −0.35..1.05). Both
  character controllers step at most 0.30 m. You get onto the stage by the ramps at its ends (x ≈ ±7).
- **Landing.** A collider in front of the door, where the walkable floor had a hole.
- **Props.** Placeholder geometry in `PropSlot_*` groups:
  - Vanity with a bulb mirror and the bandmaster's cap, plus a Stool
  - CostumeRack (band uniforms)
  - Trunk
  - Chaise
  - InstrumentCases
  - MusicStand
  - Rug
  - Posters

  Each slot's BoxCollider stays when its children are replaced by a splat prop from the objects pipeline. Drop the
  splat under the slot and delete the primitives.
- **Lighting.** Three warm point lights without shadows, plus emissive bulbs. The room is on layer 20, which the
  outdoor sun ("Sun (overcast)") no longer lights. The door, aisle, landing and backing stay on the default layer.

## Splat
The Temple renderer now loads `Assets/Splats/Temple/temple_core_deblob_top4_backstage.ply`, made from
`temple_core_deblob_top4.ply` (still in the folder, unchanged) by:
1. `door_cut.py`: door panel, room volume and veils removed.
2. `backing_cull.py --front-sheets 9`: fill behind the backing removed, and the large sheets near the door.
3. `room_clear.py --sigma 3`: Gaussians that still reach into the room, doorway or approach are shrunk.

To go back, set the renderer's source path to `temple_core_deblob_top4.ply` and disable `Backstage`.

## Guide
The tour (`GuideBuilder.Route`) now has 28 stops. After *The bandstand stage*, the guide:
1. goes up the right stage ramp and the centre aisle;
2. presents **The stage door**;
3. walks in to **Backstage: the bandmaster's dressing room**, pointing at the vanity;
4. comes back out and down.

The editor tour simulation (door held open) completed the loop in 178 s with no skipped stops.
