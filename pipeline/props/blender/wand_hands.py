"""Run:  /Applications/Blender.app/Contents/MacOS/Blender -b --python pipeline/props/blender/wand_hands.py
Builds the magic wand and the first-person gloved hands in wand_hands.blend and exports
Assets/Models/Wand/wand_hands.fbx for Unity.

Frame ("grip frame", metres): the wand grip is the origin, the shaft runs along Unity +Z (the tip is forward),
Unity +Y is up (thumb side), +X is right. Helper U(x, y, z) takes Unity coordinates and places them in Blender
(Blender X right, Y forward, Z up). Three marker cubes (mX, mY, mZ) are exported so Unity can check the axes.

Objects are split by material and named <Root>_<material>: wood, gold, cyan (glowing), gem, crystal, leather, skin.
Roots: WandModel, Hand_R_grip (holding the wand), Hand_R_open, Hand_L_open (relaxed, for the free hand).
Style: stylised low-poly, about 6-8k triangles in total, to sit next to the rest of the scene."""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Euler

PROJ = '/Users/sid/UnityProjects/QuestSplatFoundation'
BLEND = f'{PROJ}/pipeline/props/blender/wand_hands.blend'
FBX = f'{PROJ}/Assets/Models/Wand/wand_hands.fbx'
os.makedirs(os.path.dirname(FBX), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1.0

def U(x, y, z): return Vector((x, z, y))          # Unity (x right, y up, z forward) -> Blender (x right, y fwd, z up)

MATS = {}
def mat(name, rgb):
    if name not in MATS:
        m = bpy.data.materials.new(name); m.diffuse_color = (*rgb, 1); MATS[name] = m
    return MATS[name]
COL = dict(wood=(0.10, 0.06, 0.05), gold=(0.85, 0.62, 0.25), cyan=(0.2, 0.95, 1.0), gem=(0.65, 0.35, 0.95),
           crystal=(0.55, 0.95, 0.95), leather=(0.20, 0.12, 0.08), skin=(0.85, 0.62, 0.50))

def parts_collection(root):
    c = bpy.data.collections.get(root) or bpy.data.collections.new(root)
    if c.name not in sc.collection.children: sc.collection.children.link(c)
    return c

def link(ob, root, material):
    ob.name = f'{root}_{material}_part'
    for c in ob.users_collection: c.objects.unlink(ob)
    parts_collection(root).objects.link(ob)
    ob.data.materials.clear(); ob.data.materials.append(mat(material, COL[material]))
    return ob

def apply_all(ob):
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects: o.select_set(False)
    ob.select_set(True)
    for m in list(ob.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def orient(ob, a, b):
    """place an object built along Blender +Z (unit length 1, base at origin) from Unity point a to Unity point b"""
    pa, pb = U(*a), U(*b); d = pb - pa
    ob.rotation_mode = 'QUATERNION'; ob.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    ob.location = pa; ob.scale = (ob.scale.x, ob.scale.y, d.length)

def capsule(a, b, r, root, material, seg=10):
    """a rounded finger segment from a to b (Unity coords)"""
    bpy.ops.mesh.primitive_cylinder_add(vertices=seg, radius=r, depth=1, location=(0, 0, 0.5))
    ob = bpy.context.object; bpy.ops.object.transform_apply(location=True)
    for v in ob.data.vertices: v.co.z = v.co.z            # base at 0, top at 1
    orient(ob, a, b); apply_all(ob)
    for p in (a, b):                                        # round the ends
        bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=6, radius=r, location=U(*p))
        s = bpy.context.object; apply_all(s); join(ob, s)
    return link(ob, root, material)

def join(target, other):
    for o in bpy.context.selected_objects: o.select_set(False)
    other.select_set(True); target.select_set(True); bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()

def merge_root(root):
    """join every part of one material into a single object  <root>_<material>"""
    groups = {}
    for ob in list(parts_collection(root).objects):
        if ob.type != 'MESH': continue
        groups.setdefault(ob.data.materials[0].name, []).append(ob)
    for m, obs in groups.items():
        for o in bpy.context.selected_objects: o.select_set(False)
        for o in obs: o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        if len(obs) > 1: bpy.ops.object.join()
        obs[0].name = obs[0].data.name = f'{root}_{m}'
        bpy.ops.object.shade_smooth()

# =============================================================== the wand (shaft along Unity +Z)
W = 'WandModel'
# shaft: Screw modifier on a profile (radius along the length): pommel at -0.42, grip, neck, collar under the head
prof = [(0.000, -0.445), (0.016, -0.44), (0.022, -0.42), (0.019, -0.40), (0.0175, -0.08), (0.0185, 0.0), (0.0175, 0.08),
        (0.0155, 0.55), (0.017, 0.66), (0.0, 0.68)]
me = bpy.data.meshes.new('shaft_prof'); bm = bmesh.new()
vs = [bm.verts.new(U(r, 0, z) * 1.0) for r, z in prof]       # profile in the X/forward plane
for i in range(len(vs) - 1): bm.edges.new((vs[i], vs[i + 1]))
bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new('shaft', me); sc.collection.objects.link(ob)
scr = ob.modifiers.new('screw', 'SCREW'); scr.axis = 'Y'; scr.steps = 16; scr.render_steps = 16; scr.use_merge_vertices = True
apply_all(ob); link(ob, W, 'wood')

# gold bands (tori) along the shaft and a pommel knob
def torus(center_z, R, r, root, material, rot=(0, 0, 0), maj=32, mn=8, center=(0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=maj, minor_segments=mn)
    t = bpy.context.object
    t.rotation_euler = Euler((math.radians(90), 0, 0))            # ring around Blender Y = Unity Z (the shaft)
    t.rotation_euler.rotate(Euler(tuple(math.radians(a) for a in rot)))
    t.location = U(center[0], center[1], center_z); apply_all(t); return link(t, root, material)
for z, R in [(-0.40, 0.022), (-0.09, 0.0195), (0.09, 0.0195), (0.50, 0.0175), (0.57, 0.018), (0.64, 0.0185)]:
    torus(z, R, 0.005, W, 'gold')
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.026, location=U(0, 0, -0.45)); apply_all(bpy.context.object); link(bpy.context.object, W, 'gold')

# glowing cyan veins: two helix curves with a round bevel winding up the upper shaft
for phase in (0.0, math.pi):
    cu = bpy.data.curves.new('vein', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 0.0022; cu.bevel_resolution = 1
    sp = cu.splines.new('POLY'); n = 48; sp.points.add(n - 1)
    for i in range(n):
        t = i / (n - 1); z = 0.12 + t * 0.36; a = phase + t * math.pi * 3.0; r = 0.0172 - t * 0.0016
        p = U(r * math.cos(a), r * math.sin(a), z); sp.points[i].co = (p.x, p.y, p.z, 1)
    co = bpy.data.objects.new('vein', cu); sc.collection.objects.link(co)
    bpy.context.view_layer.objects.active = co
    for o in bpy.context.selected_objects: o.select_set(False)
    co.select_set(True); bpy.ops.object.convert(target='MESH'); link(bpy.context.object, W, 'cyan')

# the head: a gyroscope of gold rings round a cyan crystal, with 8 star spikes (Array round an empty) and gems
HZ = 0.86
torus(HZ, 0.105, 0.0075, W, 'gold', maj=40)                                   # main ring, facing you (a sight ring)
torus(HZ, 0.085, 0.0055, W, 'gold', rot=(0, 62, 0), maj=36)                   # gyroscope ring 1
torus(HZ, 0.085, 0.0055, W, 'gold', rot=(0, -62, 30), maj=36)                 # gyroscope ring 2
for s in (-1, 1):                                                             # struts from the collar to the ring
    capsule((0, 0, 0.68), (s * 0.03, -0.098, HZ - 0.02), 0.006, W, 'gold', seg=8)
capsule((0, 0, 0.68), (0, -0.104, HZ), 0.007, W, 'gold', seg=8)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.044, location=U(0, 0, HZ)); c = bpy.context.object
c.scale = (1, 1.25, 1); apply_all(c); link(c, W, 'crystal')                   # faceted crystal, a little long

def spike(material, length, width, start, root):
    """one diamond spike lying in the ring plane, pointing up (+Unity Y) from radius `start`"""
    me = bpy.data.meshes.new('spike'); bm = bmesh.new()
    pts = [U(0, start, 0), U(width, start + length * 0.35, 0), U(0, start + length, 0), U(-width, start + length * 0.35, 0)]
    f = U(0, start + length * 0.35, 0.012); b = U(0, start + length * 0.35, -0.012)
    v = [bm.verts.new(p) for p in pts]; vf = bm.verts.new(f); vb = bm.verts.new(b)
    for i in range(4): bm.faces.new((v[i], v[(i + 1) % 4], vf)); bm.faces.new((v[(i + 1) % 4], v[i], vb))
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('spike', me); sc.collection.objects.link(o); return o
pivot = bpy.data.objects.new('spike pivot', None); sc.collection.objects.link(pivot)
for material, length, width, start, off in (('gold', 0.085, 0.016, 0.108, 0.0), ('gem', 0.034, 0.010, 0.112, 22.5)):
    o = spike(material, length, width, start, W)                   # built round the origin, in the ring plane
    o.location = U(0, 0, HZ); o.rotation_euler = Euler((0, math.radians(off), 0))
    pivot.location = o.location; pivot.rotation_euler = Euler((0, math.radians(off + 45), 0))   # +45 deg about the shaft
    arr = o.modifiers.new('ring of spikes', 'ARRAY'); arr.count = 8; arr.use_relative_offset = False
    arr.use_object_offset = True; arr.offset_object = pivot
    apply_all(o); link(o, W, material)
bpy.data.objects.remove(pivot)

# =============================================================== hands
SH = 0.0185           # shaft radius at the grip

def bracer(root, side, wrist, axis):
    """leather forearm guard from the wrist backwards along `axis`, gold rims and studs, a cyan line on top"""
    ax = Vector(axis).normalized(); a = Vector(wrist); b = a + ax * 0.17
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=0.036, radius2=0.042, depth=1, location=(0, 0, 0.5))
    o = bpy.context.object; bpy.ops.object.transform_apply(location=True); orient(o, a, b); apply_all(o); link(o, root, 'leather')
    for t, r in ((0.01, 0.037), (0.16, 0.043)):
        p = a + ax * t
        bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=0.004, major_segments=20, minor_segments=6)
        g = bpy.context.object; g.rotation_mode = 'QUATERNION'
        g.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(U(*ax).normalized()); g.location = U(*p)
        apply_all(g); link(g, root, 'gold')
    up = Vector((0, 1, 0)); side_v = ax.cross(up).normalized() if abs(ax.dot(up)) < 0.95 else Vector((1, 0, 0))
    top = ax.cross(side_v).normalized() * (-1 if ax.cross(side_v).y < 0 else 1)       # the bracer's upper surface
    capsule(a + ax * 0.03 + top * 0.039, a + ax * 0.14 + top * 0.044, 0.003, root, 'cyan', seg=6)
    for t in (0.05, 0.11):                                                         # gold studs on the outer side
        p = a + ax * t + side_v * side * 0.04
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.009, depth=0.006)
        g = bpy.context.object; g.rotation_mode = 'QUATERNION'
        g.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(U(*(side_v * side)).normalized()); g.location = U(*p)
        apply_all(g); link(g, root, 'gold')

def rounded_box(center, size, rot_deg, root, material):
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*center)); o = bpy.context.object
    o.scale = (size[0], size[2], size[1])                                          # Unity (x,y,z) sizes -> Blender (x,z,y)
    o.rotation_euler = Euler(tuple(math.radians(a) for a in (rot_deg[0], rot_deg[2], rot_deg[1])))
    apply_all(o)                                                                   # scale first, so the bevel is in metres
    bv = o.modifiers.new('bevel', 'BEVEL'); bv.width = min(size) * 0.4; bv.segments = 3; bv.limit_method = 'NONE'
    ss = o.modifiers.new('round', 'SUBSURF'); ss.levels = 1
    apply_all(o); return link(o, root, material)

def finger_chain(root, base, dirs, lengths, radius, gloved_segments=1):
    """phalanges from `base` along successive directions; the first `gloved_segments` are leather"""
    p = Vector(base)
    for i, (d, L) in enumerate(zip(dirs, lengths)):
        q = p + Vector(d).normalized() * L
        capsule(p, q, radius * (1 - 0.08 * i), root, 'leather' if i < gloved_segments else 'skin', seg=8)
        p = q
    return p

def plate(a, b, width, thick, out_hint, root, material):
    """a rounded slab from Unity point a to b; its flat face looks along out_hint (Unity direction)"""
    pa, pb = U(*a), U(*b); z = (pb - pa).normalized(); o_ = U(*out_hint).normalized()
    y = (o_ - z * o_.dot(z)).normalized(); x = y.cross(z)
    bpy.ops.mesh.primitive_cube_add(size=1); ob = bpy.context.object
    ob.scale = (width, thick, (pb - pa).length)
    ob.matrix_world = Matrix.Translation((pa + pb) / 2) @ Matrix((x, y, z)).transposed().to_4x4() @ Matrix.Diagonal((width, thick, (pb - pa).length, 1))
    apply_all(ob)                                                                  # scale first, so the bevel is in metres
    bv = ob.modifiers.new('bevel', 'BEVEL'); bv.width = thick * 0.4; bv.segments = 3; bv.limit_method = 'NONE'
    ss = ob.modifiers.new('round', 'SUBSURF'); ss.levels = 1; ss.render_levels = 1      # padded leather, still slab-shaped
    apply_all(ob); return link(ob, root, material)

def grip_hand(root, side=1):
    """right hand (side=1) closed round the shaft, thumb on top, the back of the hand facing out (+X)"""
    zs = (0.030, 0.010, -0.010, -0.030)                                            # index .. pinky along the shaft
    knuck = []
    for k, z in enumerate(zs):
        r = 0.0105 - 0.0005 * k; R = SH + r + 0.001
        aK = math.radians(70); arcs = (1.25, 0.95, 0.75)                          # knuckle, then three phalanges
        RK = R + 0.008
        pts = [(side * RK * math.cos(aK), RK * math.sin(aK), z)]
        a = aK - 0.25
        for i, da in enumerate(arcs):
            a -= da; pts.append((side * R * math.cos(a), R * math.sin(a), z + 0.002 * i))
        for i in range(3):
            capsule(pts[i], pts[i + 1], r * (1 - 0.07 * i), root, 'leather' if i == 0 else 'skin', seg=8)
        knuck.append(Vector(pts[0]))
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.0055, depth=0.005)   # knuckle stud
        g = bpy.context.object; g.rotation_mode = 'QUATERNION'
        outv = Vector((side * math.cos(aK), math.sin(aK), 0))
        g.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(U(*outv).normalized())
        g.location = U(*(Vector(pts[0]) + outv * 0.009)); apply_all(g); link(g, root, 'gold')
    # back of the hand: from the knuckle row back to the wrist, facing outwards and a little up
    kc = sum(knuck, Vector()) / 4; wrist = Vector((side * 0.030, -0.006, -0.075))
    kb = kc + Vector((side * 0.006, 0.002, -0.012))                                 # stop just behind the knuckles
    plate(tuple(wrist), tuple(kb), 0.070, 0.024, (side * 0.85, 0.5, 0), root, 'leather')
    # palm heel under the shaft, so the fist is closed from below
    plate((side * 0.006, -0.026, -0.070), (side * -0.004, -0.030, -0.005), 0.05, 0.024, (0, -1, 0), root, 'leather')
    # thumb: from the base of the hand over the top of the shaft, pointing forward
    finger_chain(root, (side * 0.016, 0.026, -0.050), [(-side * 0.30, 0.15, 1), (-side * 0.10, -0.12, 1)], [0.042, 0.032], 0.0105)
    bracer(root, side, tuple(wrist + Vector((0, -0.004, -0.004))), (side * 0.10, -0.42, -0.90))

def open_hand(root, side):
    """relaxed open hand in the controller grip frame: palm facing inwards (-X for the right hand), fingers forward"""
    rounded_box((side * 0.010, 0.0, -0.010), (0.030, 0.080, 0.090), (8, 0, 0), root, 'leather')
    for k, (y, spread) in enumerate(((0.030, 0.06), (0.010, 0.0), (-0.010, -0.05), (-0.028, -0.10))):
        base = (side * 0.010, y, 0.035); r = 0.0085 - 0.0006 * k
        dirs = [(-side * 0.10, spread, 1), (-side * 0.40, spread * 0.5, 1), (-side * 0.75, 0, 1)]   # curl gently towards the palm
        finger_chain(root, base, dirs, [0.044 - 0.004 * k, 0.027, 0.021], r)
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.006, depth=0.005)
        g = bpy.context.object; g.rotation_mode = 'QUATERNION'
        g.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(U(side, 0, 0).normalized())
        g.location = U(side * 0.027, y, 0.028); apply_all(g); link(g, root, 'gold')
    finger_chain(root, (-side * 0.004, 0.034, -0.030), [(-side * 0.45, 0.35, 0.7), (-side * 0.2, 0.15, 1)], [0.040, 0.030], 0.010)
    bracer(root, side, (side * 0.006, -0.010, -0.058), (side * 0.06, -0.30, -0.95))

grip_hand('Hand_R_grip', 1)
open_hand('Hand_R_open', 1)
open_hand('Hand_L_open', -1)

# axis markers (Unity checks them, then deletes them)
for n, p in (('mX', (0.3, 0, 0)), ('mY', (0, 0.3, 0)), ('mZ', (0, 0, 0.3))):
    bpy.ops.mesh.primitive_cube_add(size=0.01, location=U(*p)); o = bpy.context.object; o.name = n; o.data.name = n

for root in ('WandModel', 'Hand_R_grip', 'Hand_R_open', 'Hand_L_open'):
    merge_root(root)

tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in sc.objects if o.type == 'MESH')
print(f'[wand_hands] objects={len([o for o in sc.objects if o.type == "MESH"])} triangles={tris}')
for o in sorted(sc.objects, key=lambda o: o.name):
    if o.type == 'MESH': print('   ', o.name, len(o.data.polygons))

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=False, object_types={'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False)
print('[wand_hands] wrote', FBX)
