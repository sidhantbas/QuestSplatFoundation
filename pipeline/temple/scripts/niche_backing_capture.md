# Niche backing: how `Assets/Backstage/Textures/niche_backing.png` is made

The niche back wall of the temple splat is not a solid surface. It's a stack of large, faint, flat splats, about 1 cm
thick and 1–8 m wide. Behind it, the never-filmed stage house is filled with more of them. Two problems follow once a
room is built behind the stage door:

- Close up, the renderer's per-splat projection blows these sheets up into a grey veil across the doorway.
- Deleting them makes the wall see-through and blotchy from the stage.

The fix is an opaque curved helper mesh just behind the wall (a cylinder of radius 8.19 m about the niche axis
x 0.05, z 6.5, from y 1.2 to 6.6 in Unity metres), textured with a capture of the splat wall itself. Splats still draw
in front of it. The sheets around the door can then go.

1. **Capture subset.** Take the splats of `temple_core_deblob_top4.ply` whose distance from the niche axis is
   greater than 7.6 m. That is the wall and everything behind it, without the stage tiers, rails or bag. Point the
   Temple renderer's `m_SourcePath` at the subset.
2. **Strips.** Run `Assets/Backstage/Tools/capture_niche_strips.eval.txt` through `unity command script eval`, after
   replacing `OUTDIR` with a folder.
   - It renders 90 strips of 2° each, 78×1024 px, from the axis at y 3.9 with a 38° vertical field of view, on a
     magenta background.
   - Narrow strips matter: the large sheets' projection drifts with viewing angle. With 7.5° strips, the seams showed
     as bands.
3. **Stitch.** Run `python niche_backing_stitch.py STRIPS_DIR OUT.png`. It maps each texel (angle −90..90°,
   y 6.6..1.2) through its strip's camera into a 4096×1024 texture, and fills any magenta holes from the nearest
   texel.
4. **Splat side** (run in this order, each step writing a new file):
   1. `door_cut.py`: removes the door panel, the volume behind the wall, and veils.
   2. `backing_cull.py --front-sheets 9`: drops 5,463 fill splats hidden behind the backing, plus 602 large sheets
      within 9 m of the door.
   3. `room_clear.py --sigma 3`, with the room, doorway and approach boxes: shrinks the 304 splats whose Gaussian
      still reaches in.
   - The result is `temple_core_deblob_top4_backstage.ply`, with 841,215 splats.
