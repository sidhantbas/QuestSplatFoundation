# Blender headless: import Poly Haven rock glTFs, split sets into single rocks, decimate for Quest, export FBX
# (one per rock + a ~300-tri _lod1, origin at the bottom centre, Y up). Usage: blender -b -P decimate_rocks.py -- <src_dir> <out_dir>
import bpy, sys, os, bmesh, mathutils
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(out, exist_ok=True)
report = []
for name in sorted(os.listdir(src)):
    g = os.path.join(src, name, name + ".gltf")
    if not os.path.isfile(g): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=g)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # glTF import splits vertices at UV seams; weld them (UVs live per face corner, so they survive) before splitting
    # a set into single rocks
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.remove_doubles(threshold=0.0005)
    bpy.ops.mesh.separate(type="LOOSE"); bpy.ops.object.mode_set(mode="OBJECT")
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    size = {o.name: max(o.dimensions) for o in parts}
    big = max(size.values())
    keep = sorted([o for o in parts if size[o.name] > 0.25 * big], key=lambda o: -size[o.name])[:4]
    for i, o in enumerate(keep):
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
        # origin to the bottom centre
        bb = [o.matrix_world @ mathutils.Vector(c) for c in o.bound_box]; zmin = min(v.z for v in bb)
        cur = bpy.context.scene.cursor; cur.location = (o.location.x, o.location.y, zmin)
        bpy.ops.object.origin_set(type="ORIGIN_CURSOR"); o.location = (0, 0, 0)
        tris0 = sum(len(p.vertices) - 2 for p in o.data.polygons)
        target = 1800 if max(o.dimensions) > 1.5 else 1100
        m = o.modifiers.new("dec", "DECIMATE"); m.ratio = min(1.0, target / max(tris0, 1)); m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="dec")
        bpy.ops.object.shade_smooth()
        tris1 = sum(len(p.vertices) - 2 for p in o.data.polygons)
        rn = name if len(keep) == 1 else f"{name}_{chr(97 + i)}"
        o.name = rn
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, rn + ".fbx"), use_selection=True, object_types={"MESH"},
                                 axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                                 mesh_smooth_type="FACE", use_mesh_modifiers=True, embed_textures=False, path_mode="STRIP")
        # LOD1 for distance: ~300 tris
        m = o.modifiers.new("dec1", "DECIMATE"); m.ratio = min(1.0, 300 / max(tris1, 1)); m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="dec1")
        tris2 = sum(len(p.vertices) - 2 for p in o.data.polygons)
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, rn + "_lod1.fbx"), use_selection=True, object_types={"MESH"},
                                 axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                                 mesh_smooth_type="FACE", use_mesh_modifiers=True, embed_textures=False, path_mode="STRIP")
        d = o.dimensions
        report.append(f"{rn}: {tris0} -> {tris1} tris (LOD1 {tris2}), size {d.x:.2f} x {d.z:.2f} x {d.y:.2f} m (w x h x d)")
print("\nREPORT\n" + "\n".join(report))
