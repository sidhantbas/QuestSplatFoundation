# Rig a static Tripo character (A-pose, facing -Y, Z up) as a Unity Humanoid in Blender, headless.
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P tools/rig_tripo_humanoid.py -- in.fbx out.fbx [height_m]
# 1. removes the display base (the thin slab under the shoes) and puts the soles at z = 0
# 2. scales the person to height_m (default 1.78)
# 3. finds the joints from the mesh itself (slices: legs, crotch, arms vs torso, shoulders, neck) and builds a
#    Mixamo-named skeleton (Hips, Spine, Spine1, Spine2, Neck, Head, Left/Right Shoulder, Arm, ForeArm, Hand,
#    UpLeg, Leg, Foot, ToeBase) that Unity's Humanoid auto-mapping recognises
# 4. skins with Blender's automatic (bone heat) weights; any vertex left without weights (tiny loose parts such as
#    glasses or a badge) copies the weights of the nearest weighted vertex
# 5. exports FBX (no leaf bones, -Z forward / Y up for Unity), and prints the joint table
import bpy, bmesh, sys, math
from mathutils import Vector
from mathutils.kdtree import KDTree

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, DST = argv[0], argv[1]
HEIGHT = float(argv[2]) if len(argv) > 2 else 1.78

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
for o in list(bpy.data.objects):
    if o is not ob: bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = ob.data

# ---- 1. remove the base -----------------------------------------------------------------------------------
bm = bmesh.new(); bm.from_mesh(me)
cx = sum(v.co.x for v in bm.verts) / len(bm.verts); cy = sum(v.co.y for v in bm.verts) / len(bm.verts)
z0 = min(v.co.z for v in bm.verts); H0 = max(v.co.z for v in bm.verts) - z0
r = lambda v: math.hypot(v.co.x - cx, v.co.y - cy)
# the base: everything near the bottom that lies outside the shoes. Shoes reach r ~0.16 H at their widest.
rim = [v for v in bm.verts if v.co.z < z0 + 0.06 * H0 and r(v) > 0.22 * H0]
base_top = max(v.co.z for v in rim) if rim else z0
kill = [v for v in bm.verts if v.co.z <= base_top + 0.002 * H0 and (r(v) > 0.17 * H0 or v.co.z < base_top - 0.004 * H0)]
bmesh.ops.delete(bm, geom=kill, context='VERTS')
loose = [v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm, geom=loose, context='VERTS')
sole = min(v.co.z for v in bm.verts)
for v in bm.verts: v.co.z -= sole; v.co.x -= cx; v.co.y -= cy
h = max(v.co.z for v in bm.verts); s = HEIGHT / h
for v in bm.verts: v.co *= s
bm.to_mesh(me); me.update()
print(f'BASE removed: {len(kill)} verts (base top {base_top - z0:.4f} of raw height {H0:.3f}); scale x{s:.3f} -> {HEIGHT} m')

# ---- 3. joints from slices ---------------------------------------------------------------------------------
V = [ob.matrix_world @ v.co for v in me.vertices]; Hh = HEIGHT
def sl(z, tol=0.006): return [p for p in V if abs(p.z - z) < tol * Hh]
def gaps(xs, g):
    xs = sorted(xs); return [(xs[i], xs[i + 1]) for i in range(len(xs) - 1) if xs[i + 1] - xs[i] > g]
# neck: the narrowest slice between 0.70 and 0.92 H
best = None
for i in range(70, 92):
    pts = sl(i / 100 * Hh)
    if len(pts) < 6: continue
    w = max(p.x for p in pts) - min(p.x for p in pts)
    if best is None or w < best[0]: best = (w, i / 100 * Hh)
neck_z = best[1]
# legs first: crotch = highest slice where the central body (|x| < 0.16 H; hands hang further out) splits in two
# walk up from just above the shoes: between the legs no vertex lies on the centre line (|x| < 1.5 cm); the first
# height where the mesh crosses the centre line again is the crotch
crotch = 0.0
for i in range(100, 700):
    z = i / 1000 * Hh
    if any(abs(p.x) < 0.015 * Hh and abs(p.z - z) < 0.01 * Hh for p in V): crotch = z; break
leg_pts = [p for p in V if 0.12 * Hh < p.z < crotch * 0.9 and 0.01 < p.x < 0.16 * Hh]
leg_x = sum(p.x for p in leg_pts) / len(leg_pts)
# arms: walk DOWN from the neck. Near the shoulder the arm is joined to the torso; the first slice where a clear gap
# separates it is the armpit. Follow that arm down while it stays continuous (its centre moves < 4 cm per 1 cm step);
# where it ends are the fingertips. (Hip / thigh edges below the hands are never reached.)
arm_slices = []; prev = None; misses = 0
for i in range(int((neck_z - 0.03 * Hh) * 1000 / Hh), int(crotch * 1000 / Hh * 0.6), -6):
    z = i / 1000 * Hh; right = [p for p in sl(z) if p.x > 0]
    gg = [g for g in gaps([p.x for p in right], 0.015 * Hh) if g[0] > 0.05 * Hh]
    found = None
    for g in sorted(gg, key=lambda t: t[1] - t[0], reverse=True):
        arm = [p for p in right if p.x >= g[1] - 1e-6]
        if not arm: continue
        c = sum(p.x for p in arm) / len(arm)
        if prev is None or abs(c - prev) < 0.04 * Hh: found = (z, c, sum(p.y for p in arm) / len(arm), g[0]); break
    if found: arm_slices.append(found); prev = found[1]; misses = 0
    elif arm_slices:
        misses += 1
        if misses >= 3: break
hand_z = min(a[0] for a in arm_slices)                       # lowest slice with arm points: fingertips
arm_top = max(arm_slices)                                     # highest separated arm slice: armpit
torso_half = arm_top[3]
sh_z = min(neck_z - 0.025 * Hh, arm_top[0] + 0.06 * Hh)
lo = [a for a in arm_slices if a[0] < hand_z + 0.03 * Hh]
hand_end = Vector((sum(a[1] for a in lo) / len(lo), sum(a[2] for a in lo) / len(lo), hand_z))
shoulder = Vector((torso_half * 0.85, arm_top[2], sh_z))
arm_len = (hand_end - shoulder).length
wrist = shoulder.lerp(hand_end, 0.80); elbow = shoulder.lerp(hand_end, 0.44)
elbow.y += 0.012 * Hh                                          # slight backwards bend: tells Unity which way the elbow hinges
hip = Vector((leg_x * 0.95, 0.0, crotch + 0.04 * Hh)); hips_c = Vector((0.0, 0.0, crotch + 0.045 * Hh))
ankle = Vector((leg_x, 0.0, 0.055 * Hh)); knee = hip.lerp(ankle, 0.5); knee.y -= 0.012 * Hh
foot_pts = [p for p in V if p.z < 0.06 * Hh and 0 < p.x < 0.16 * Hh]
toe_y = min(p.y for p in foot_pts)                            # front of the shoe (character faces -Y)
toe = Vector((leg_x, toe_y + 0.03 * Hh, 0.015 * Hh)); toe_end = Vector((leg_x, toe_y, 0.015 * Hh))
ankle.y = (max(p.y for p in foot_pts) + toe_y) * 0.5 + 0.02 * Hh
head_top = max(p.z for p in V)
def ymid(z):
    pts = [p for p in sl(z, 0.01) if abs(p.x) < torso_half * 0.8]; return (min(p.y for p in pts) + max(p.y for p in pts)) * 0.5 if pts else 0.0
hips_c.y = ymid(hips_c.z); hip.y = knee.y = hips_c.y
spine = [hips_c.z, hips_c.z + (sh_z - hips_c.z) * 0.33, hips_c.z + (sh_z - hips_c.z) * 0.62, sh_z - 0.01 * Hh]
J = {}
J['Hips'] = (hips_c, Vector((0, ymid(spine[1]), spine[1])))
J['Spine'] = (J['Hips'][1], Vector((0, ymid(spine[2]), spine[2])))
J['Spine1'] = (J['Spine'][1], Vector((0, ymid(spine[3]), spine[3])))
J['Spine2'] = (J['Spine1'][1], Vector((0, ymid(neck_z - 0.01 * Hh), neck_z - 0.01 * Hh)))
J['Neck'] = (J['Spine2'][1], Vector((0, ymid(neck_z + 0.03 * Hh), neck_z + 0.03 * Hh)))
J['Head'] = (J['Neck'][1], Vector((0, J['Neck'][1].y, head_top)))
for side, sx in (('Left', 1), ('Right', -1)):
    m = lambda v: Vector((v.x * sx, v.y, v.z))
    J[side + 'Shoulder'] = (m(Vector((0.02 * Hh, shoulder.y, sh_z))), m(shoulder))
    J[side + 'Arm'] = (m(shoulder), m(elbow)); J[side + 'ForeArm'] = (m(elbow), m(wrist)); J[side + 'Hand'] = (m(wrist), m(hand_end))
    J[side + 'UpLeg'] = (m(hip), m(knee)); J[side + 'Leg'] = (m(knee), m(ankle)); J[side + 'Foot'] = (m(ankle), m(toe)); J[side + 'ToeBase'] = (m(toe), m(toe_end))
parent = {'Spine': 'Hips', 'Spine1': 'Spine', 'Spine2': 'Spine1', 'Neck': 'Spine2', 'Head': 'Neck'}
for side in ('Left', 'Right'):
    parent.update({side + 'Shoulder': 'Spine2', side + 'Arm': side + 'Shoulder', side + 'ForeArm': side + 'Arm', side + 'Hand': side + 'ForeArm',
                   side + 'UpLeg': 'Hips', side + 'Leg': side + 'UpLeg', side + 'Foot': side + 'Leg', side + 'ToeBase': side + 'Foot'})
print(f'JOINTS (m): neck {neck_z:.3f} shoulders {sh_z:.3f} hands end {hand_z:.3f} crotch {crotch:.3f} arm length {arm_len:.3f} torso half-width {torso_half:.3f} leg x {leg_x:.3f}')
for k, (a, b) in J.items(): print(f'  {k:14s} {tuple(round(c, 3) for c in a)} -> {tuple(round(c, 3) for c in b)}')

# ---- armature ----------------------------------------------------------------------------------------------
arm_data = bpy.data.armatures.new('DJ_Armature'); arm = bpy.data.objects.new('DJ_Armature', arm_data)
bpy.context.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = {}
for k, (a, b) in J.items():
    e = arm_data.edit_bones.new(k); e.head, e.tail = a, b; e.roll = 0.0; eb[k] = e
for k, p in parent.items(): eb[k].parent = eb[p]; eb[k].use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# ---- 4. skin -----------------------------------------------------------------------------------------------
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
groups = {g.index for g in ob.vertex_groups}
weighted = [v.index for v in me.vertices if any(g.weight > 1e-4 for g in v.groups)]
missing = [v.index for v in me.vertices if not any(g.weight > 1e-4 for g in v.groups)]
if missing:
    kd = KDTree(len(weighted))
    for i, vi in enumerate(weighted): kd.insert(me.vertices[vi].co, i)
    kd.balance()
    for vi in missing:
        _, j, _ = kd.find(me.vertices[vi].co); src = me.vertices[weighted[j]]
        for g in src.groups: ob.vertex_groups[g.group].add([vi], g.weight, 'REPLACE')
print(f'SKIN: {len(me.vertices)} verts, {len(missing)} had no bone-heat weight -> copied from nearest')

# ---- 4b. T-pose: Unity's Humanoid treats the rest pose as its T-pose reference. Rotate each arm chain so it points
#          straight out sideways (+-X), bake that shape into the mesh, and make it the new rest pose.
from mathutils import Matrix
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='POSE')
for side, sx in (('Left', 1), ('Right', -1)):
    for bn in (side + 'Arm', side + 'ForeArm', side + 'Hand'):
        bpy.context.view_layer.update()
        pb = arm.pose.bones[bn]; head = pb.head.copy(); cur = (pb.tail - pb.head).normalized()
        delta = cur.rotation_difference(Vector((sx, 0.0, 0.0))).to_matrix().to_4x4()
        pb.matrix = Matrix.Translation(head) @ delta @ Matrix.Translation(-head) @ pb.matrix
bpy.context.view_layer.update(); bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.objects.active = ob
mod = next(m for m in ob.modifiers if m.type == 'ARMATURE'); bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
bpy.ops.pose.armature_apply(selected=False); bpy.ops.object.mode_set(mode='OBJECT')
m2 = ob.modifiers.new('Armature', 'ARMATURE'); m2.object = arm
lh = arm.data.bones['LeftHand'].tail_local
print(f'T-POSE: arms out to +-X; left fingertips now at {tuple(round(c, 3) for c in lh)}')

# quick deformation test: raise the left arm 70 deg, measure how far non-arm vertices move (should be ~0)
pb = arm.pose.bones['LeftArm']; pb.rotation_mode = 'XYZ'
rest = [v.co.copy() for v in ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices]
pb.rotation_euler = (0, 0, math.radians(-60)); bpy.context.view_layer.update()   # lower the T-pose arm 60 deg
dg = bpy.context.evaluated_depsgraph_get(); moved = [v.co for v in ob.evaluated_get(dg).data.vertices]
leak = sum(1 for a, b, v in zip(rest, moved, me.vertices) if (a - b).length > 0.01 and v.co.x < torso_half * 0.6)
pb.rotation_euler = (0, 0, 0); bpy.context.view_layer.update()
print(f'TEST lower left arm: {leak} vertices left of x={torso_half * 0.6:.3f} moved > 1 cm (want ~0)')

# ---- 5. export ---------------------------------------------------------------------------------------------
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=DST, use_selection=True, add_leaf_bones=False, axis_forward='-Z', axis_up='Y',
                         apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False,
                         primary_bone_axis='Y', secondary_bone_axis='X', object_types={'ARMATURE', 'MESH'})
print('EXPORTED', DST)
