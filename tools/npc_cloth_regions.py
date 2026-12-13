# Blender, headless: label every triangle of the rigged DJ body (T-pose rest, soles z=0, faces -Y) as shirt / pants /
# other by its position, and write their UV triangles to an .npz for tools/npc_recolor.py.
#   Blender -b --factory-startup -P tools/npc_cloth_regions.py -- DJ_rigged.fbx out.npz
import bpy, sys, numpy as np
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=a[0])
ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]; me = ob.data; me.calc_loop_triangles()
uv = me.uv_layers.active.data; M = ob.matrix_world
zs = [(M @ v.co).z for v in me.vertices]; H = max(zs) - min(zs); z0 = min(zs)
WAIST, NECK, ANKLE = 0.76 / 1.78, 1.45 / 1.78, 0.09 / 1.78          # fractions of height (measured on this figure)
tris, lab = [], []
for t in me.loop_triangles:
    c = M @ sum((me.vertices[i].co for i in t.vertices), me.vertices[t.vertices[0]].co * 0) / 3
    f = (c.z - z0) / H
    l = 1 if WAIST <= f <= NECK else 2 if ANKLE <= f < WAIST else 0      # 1 shirt, 2 pants, 0 other
    tris.append([tuple(uv[li].uv) for li in t.loops]); lab.append(l)
np.savez(a[1], tris=np.array(tris, np.float32), lab=np.array(lab, np.int8))
print('REGIONS', len(lab), 'shirt', lab.count(1), 'pants', lab.count(2))
