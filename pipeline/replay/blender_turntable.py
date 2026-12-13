"""Headless Blender turntable renders for the build film.
Usage: Blender -b <file.blend> -P blender_turntable.py -- <mode: wand|village> <style: shaded|wire> <out_dir> <frames>
Reproducible: fixed camera path, fixed seed-free engines (EEVEE / Workbench), 1920x1080, 30 fps."""
import bpy, sys, math, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
mode, style, out_dir, frames = argv[0], argv[1], argv[2], int(argv[3])
os.makedirs(out_dir, exist_ok=True)
scn = bpy.context.scene

# --- choose the subject ---------------------------------------------------------------
if mode == "wand":
    keep = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("WandModel")]
else:
    keep = [o for o in bpy.data.objects if o.type == "MESH"]
for o in bpy.data.objects:
    if o.type == "MESH":
        o.hide_render = o not in keep

# bounds of the subject (evaluated, so modifiers count)
dg = bpy.context.evaluated_depsgraph_get()
pts = []
for o in keep:
    for c in o.bound_box:
        pts.append(o.matrix_world @ Vector(c))
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
centre = (mn + mx) / 2
size = (mx - mn).length

# --- camera ------------------------------------------------------------------------------
for o in [o for o in bpy.data.objects if o.type == "CAMERA"]:
    bpy.data.objects.remove(o)
cam_data = bpy.data.cameras.new("TurnCam"); cam_data.lens = 50 if mode == "wand" else 35
cam = bpy.data.objects.new("TurnCam", cam_data); scn.collection.objects.link(cam); scn.camera = cam
target = bpy.data.objects.new("TurnTarget", None); scn.collection.objects.link(target); target.location = centre
con = cam.constraints.new("TRACK_TO"); con.target = target; con.track_axis = "TRACK_NEGATIVE_Z"; con.up_axis = "UP_Y"
if mode == "wand":
    # stand the wand up (its length runs along Y) on a pivot and spin the pivot; the camera stays still
    pivot = bpy.data.objects.new("WandPivot", None); scn.collection.objects.link(pivot); pivot.location = centre
    for o in keep:
        mw = o.matrix_world.copy(); o.parent = pivot; o.matrix_world = mw
    L = (mx - mn).length
    dist = (L * 0.62) / math.tan(math.atan(10.125 / cam_data.lens))
    cam.location = centre + Vector((0, -dist, L * 0.05))
    pivot.rotation_euler = (math.radians(90), math.radians(-14), 0); bpy.context.view_layer.update()
    q = [o.matrix_world @ Vector(c) for o in keep for c in o.bound_box]
    c2 = Vector((sum(v.x for v in q), sum(v.y for v in q), sum(v.z for v in q))) / len(q)
    h2 = max(v.z for v in q) - min(v.z for v in q)
    cam_data.lens = 70
    dist = (h2 * 0.58) / (10.125 / cam_data.lens)
    aim = c2 + Vector((0, 0, h2 * 0.22)); dist *= 0.8
    target.location = aim; cam.location = aim + Vector((0, -dist, -h2 * 0.08))
    for f in range(frames):
        pivot.rotation_euler = (math.radians(90), math.radians(-14), 2 * math.pi * f / frames)
        pivot.keyframe_insert("rotation_euler", frame=f + 1)
else:
    radius = size * 0.62; height = size * 0.42
    for f in range(frames):
        a = 2 * math.pi * f / frames + 0.6
        cam.location = centre + Vector((math.cos(a) * radius, math.sin(a) * radius, height))
        cam.keyframe_insert("location", frame=f + 1)
# --- materials: Base Color from the stored palette -----------------------------------------
for m in bpy.data.materials:
    if m.node_tree:
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                n.inputs["Base Color"].default_value = m.diffuse_color
                if m.name in ("gold", "bell", "iron"): n.inputs["Metallic"].default_value = 0.85; n.inputs["Roughness"].default_value = 0.3
                if m.name in ("cyan", "crystal", "gem", "lamp_glow"):
                    n.inputs["Emission Color"].default_value = m.diffuse_color; n.inputs["Emission Strength"].default_value = 2.0
# --- look ---------------------------------------------------------------------------------
world = scn.world or bpy.data.worlds.new("W"); scn.world = world; world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
if style == "wire":
    scn.render.engine = "BLENDER_WORKBENCH"
    sh = scn.display.shading
    sh.light = "FLAT"; sh.color_type = "SINGLE"; sh.single_color = (0.08, 0.07, 0.06)
    sh.show_object_outline = False; sh.show_cavity = False
    scn.display.shading.background_type = "VIEWPORT" if hasattr(sh, "background_type") else None
    for o in keep:  # wireframe as geometry: overlay a thin wireframe modifier coloured sandstone
        m = o.modifiers.new("film_wire", "WIREFRAME"); m.thickness = 0.0012 if mode == "wand" else 0.03; m.use_replace = True
    sh.single_color = (0.91, 0.84, 0.69)
    world.color = (0.03, 0.027, 0.024)
    if bg: bg.inputs[0].default_value = (0.03, 0.027, 0.024, 1)
else:
    scn.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    if bg:
        bg.inputs[0].default_value = (0.55, 0.68, 0.85, 1) if mode == "village" else (0.04, 0.035, 0.03, 1)
        bg.inputs[1].default_value = 0.55 if mode == "village" else 0.35
    sun = bpy.data.lights.new("FilmSun", "SUN"); sun.energy = 2.6; sun.angle = math.radians(8)
    so = bpy.data.objects.new("FilmSun", sun); scn.collection.objects.link(so)
    so.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    if mode == "wand":
        rim = bpy.data.lights.new("FilmRim", "AREA"); rim.energy = 60; rim.size = 0.6
        ro = bpy.data.objects.new("FilmRim", rim); scn.collection.objects.link(ro)
        ro.location = centre + Vector((-0.5, 0.6, 0.4)); ro.rotation_euler = (math.radians(-60), 0, math.radians(-140))

try:
    scn.view_settings.view_transform = "AgX"; scn.view_settings.look = "AgX - Medium High Contrast"
    scn.view_settings.exposure = -0.4 if mode == "village" else 0.0
except Exception:
    pass
scn.render.resolution_x, scn.render.resolution_y, scn.render.resolution_percentage = 1920, 1080, 100
scn.render.fps = 30
scn.frame_start, scn.frame_end = 1, frames
scn.render.image_settings.file_format = "JPEG"; scn.render.image_settings.quality = 92
scn.render.filepath = os.path.join(out_dir, "f_")
try:
    scn.eevee.taa_render_samples = 24
except Exception:
    pass
bpy.ops.render.render(animation=True)
print("RENDERED", mode, style, frames, "->", out_dir)
