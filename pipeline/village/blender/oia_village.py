"""Run:  /Applications/Blender.app/Contents/MacOS/Blender -b --python pipeline/village/blender/oia_village.py
Builds the Oia (Santorini) village in oia_village.blend and exports Assets/Models/Village/oia_village.fbx for Unity.
v2 (beauty pass): a proper Blender kit with live modifiers. Open the .blend to edit:
  - collection "Kit (edit me)": KIT_window_blue/_wood, KIT_door_blue/_wood (arched), KIT_bougainvillea, KIT_pot,
    KIT_chimney, KIT_stair_step. Every window/door/plant in the village is a LINKED DUPLICATE of these: edit one, all change.
  - every house has a live BEVEL modifier (soft, hand-plastered Cycladic edges; only the walls/parapet are weighted)
  - outdoor staircases: KIT_stair_step + a live ARRAY modifier (count = number of steps)
  - the windmill: tower = profile + live SCREW modifier (lathe); sails = one sail + live SOLIDIFY + ARRAY with an
    offset empty rotated 45 deg (8 sails)
  - Ground_paving: whitewashed courtyards around the houses (2 m grid kept within 3 m of a house / 2 m of a path)
The kit collection is excluded from the export; the FBX takes the evaluated modifiers.

Input: pipeline/village/osm/oia_local.json (python3 -I pipeline/village/osm_to_local.py): real OpenStreetMap footprints
and footpaths in metres around the church of Panagia Akathistou Ymnou (data (c) OpenStreetMap contributors, ODbL).
Evidence: OBSERVED = footprints, church footprint, footpath lines. DESIGNED = heights, roofs, colours, doors, windows,
dome, bell wall, plants, stairs, windmill (Cycladic style from Street View photos of Oia; nothing copied).

v3 (avenue): the town lines BOTH sides of the hill road. pipeline/village/avenue_layout.py lays Oia's main street
(Nikolaou Nomikou) along our road: its street-side buildings keep their real order and distance from the street; more
real Oia footprints fill the rest of both sides. Nothing within 2.5 m of the road or on its walls/fences, no roof in the
wand-flight corridor (checked against pipeline/village/site_mask.json, exported from Unity). Unity re-checks both.

Frame: Blender X = world X (east), Y = world Z, Z = up, metres (scene coordinates, not Oia's). Each house is ONE parent object (origin = footprint centre on the
ground, walls 4 m below ground as a plinth) with its kit instances as children, so Unity can drop it onto the slope."""
import bpy, bmesh, json, math, os, random, sys
from mathutils import Vector, Matrix

PROJ = '/Users/sid/UnityProjects/QuestSplatFoundation'
SRC = f'{PROJ}/pipeline/village/osm/oia_local.json'
BLEND = f'{PROJ}/pipeline/village/blender/oia_village.blend'
FBX = f'{PROJ}/Assets/Models/Village/oia_village.fbx'
os.makedirs(os.path.dirname(FBX), exist_ok=True)

sys.path.insert(0, f'{PROJ}/pipeline/village')
import avenue_layout                 # Oia's main street laid along our hill road (see that file); Blender x,y = Unity world x,z
LAY = avenue_layout.layout()
SITE = LAY['site']
def gz(x, y, default=0.0):                                     # ground height (Unity re-drapes; this is for the .blend)
    g = SITE.ground(x, y); return default if g is None else g
_xs = [q[0] for h in LAY['houses'] for q in h['pts']]; _ys = [q[1] for h in LAY['houses'] for q in h['pts']]
PATCH = (min(_xs) - 6, max(_xs) + 6, min(_ys) - 6, max(_ys) + 6)   # extent of the town (world metres)
FLOOR, PLINTH = 3.0, 4.0
UP = Vector((0, 0, 1))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1.0
data = json.load(open(SRC))

MATS = ['plaster_white', 'plaster_ochre', 'plaster_rose', 'blue', 'glass', 'wood', 'paving', 'bell',
        'flower', 'leaf', 'terracotta', 'canvas', 'ground', 'iron', 'lamp_glow', 'kerb']
COL = dict(  # palette matched to the temple (measured from a render: lit stone ~(0.67,0.61,0.53), plaza (0.61,0.59,0.56))
    plaster_white=(0.87, 0.82, 0.73),   # limestone cream
    plaster_ochre=(0.74, 0.66, 0.55),   # temple sandstone
    plaster_rose=(0.80, 0.70, 0.55),    # honey stone
    blue=(0.19, 0.31, 0.44),            # weathered Aegean blue, muted
    glass=(0.06, 0.06, 0.07), wood=(0.38, 0.27, 0.18), paving=(0.62, 0.60, 0.56), bell=(0.60, 0.47, 0.27),
    flower=(0.70, 0.22, 0.42), leaf=(0.24, 0.34, 0.18), terracotta=(0.62, 0.38, 0.24), canvas=(0.85, 0.81, 0.71),
    ground=(0.74, 0.71, 0.65), iron=(0.07, 0.07, 0.08), lamp_glow=(1.0, 0.82, 0.55), kerb=(0.66, 0.60, 0.52))
MAT = {}
for n in MATS:
    m = bpy.data.materials.new(n); m.diffuse_color = (*COL[n], 1); MAT[n] = m
MI = {n: i for i, n in enumerate(MATS)}


def collection(name, parent=None):
    c = bpy.data.collections.new(name); (parent or sc.collection).children.link(c); return c


def new_object(name, bm, coll, solid=True):
    if solid:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])          # every face points out (Unity draws front faces only)
    else:
        for f in bm.faces:
            f.normal_update()
            if f.normal.z < 0: f.normal_flip()                         # flat sheets (paths, courtyards) face up
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for n in MATS: me.materials.append(MAT[n])
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    return ob


def instance(kit, coll, parent, pos, xd, nd):
    """Linked duplicate of a kit object: kit local X along the wall (-xd), +Y outward (nd), Z up, at pos (parent-local)."""
    o = bpy.data.objects.new(kit.name.replace('KIT_', '') , kit.data); coll.objects.link(o)
    X = Vector((-xd.x, -xd.y, 0)).normalized(); Y = Vector((nd.x, nd.y, 0)).normalized()
    o.matrix_basis = Matrix(((X.x, Y.x, 0, pos.x), (X.y, Y.y, 0, pos.y), (0, 0, 1, pos.z), (0, 0, 0, 1)))
    o.parent = parent
    return o


# ---------- bmesh building blocks ----------------------------------------------------------------------------------
def box(bm, centre, xdir, w, h, d, mat):
    xdir = Vector((xdir.x, xdir.y, 0)).normalized(); ndir = Vector((xdir.y, -xdir.x, 0)).normalized()
    centre = Vector((centre.x, centre.y, centre.z)); vs = []
    for sx in (-1, 1):
        for sn in (-1, 1):
            for sz in (-1, 1):
                vs.append(bm.verts.new(centre + xdir * sx * w / 2 + ndir * sn * d / 2 + UP * sz * h / 2))
    for f in [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]:
        try:
            bm.faces.new([vs[i] for i in f]).material_index = MI[mat]
        except ValueError:
            pass


def merge(bm, tmp, mat, xf=lambda p: p):
    m = {v: bm.verts.new(xf(v.co.copy())) for v in tmp.verts}
    for f in tmp.faces:
        try:
            bm.faces.new([m[v] for v in f.verts]).material_index = MI[mat]
        except ValueError:
            pass
    tmp.free()


def half_disc_y(bm, centre, radius, depth, mat, segments=12):
    """Arch top: a cylinder along Y (create_cone), cut in half with Bisect, flat side down."""
    tmp = bmesh.new()
    bmesh.ops.create_cone(tmp, cap_ends=True, cap_tris=False, segments=segments * 2, radius1=radius, radius2=radius, depth=depth)
    bmesh.ops.rotate(tmp, verts=tmp.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'))
    bmesh.ops.bisect_plane(tmp, geom=tmp.verts[:] + tmp.edges[:] + tmp.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, 1), clear_inner=True)
    bmesh.ops.holes_fill(tmp, edges=[e for e in tmp.edges if e.is_boundary])
    merge(bm, tmp, mat, lambda p: p + centre)


def half_shell(bm, centre, axis, length, radius, rise, mat, segments=10):
    """Barrel vault: cylinder (create_cone) cut in half with Bisect, flattened to `rise`, lying along `axis`."""
    tmp = bmesh.new()
    bmesh.ops.create_cone(tmp, cap_ends=True, cap_tris=False, segments=segments * 2, radius1=radius, radius2=radius, depth=length)
    bmesh.ops.bisect_plane(tmp, geom=tmp.verts[:] + tmp.edges[:] + tmp.faces[:], plane_co=(0, 0, 0), plane_no=(0, 1, 0), clear_inner=True)
    bmesh.ops.holes_fill(tmp, edges=[e for e in tmp.edges if e.is_boundary])
    yaw = math.atan2(axis.y, axis.x)

    def xf(p):
        q = Vector((p.z, p.x, p.y * rise / radius))
        return Vector((q.x * math.cos(yaw) - q.y * math.sin(yaw), q.x * math.sin(yaw) + q.y * math.cos(yaw), q.z)) + centre
    merge(bm, tmp, mat, xf)


def dome(bm, centre, radius, rise, mat, segments=16):
    tmp = bmesh.new()
    bmesh.ops.create_uvsphere(tmp, u_segments=segments, v_segments=8, radius=radius)
    bmesh.ops.bisect_plane(tmp, geom=tmp.verts[:] + tmp.edges[:] + tmp.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, 1), clear_inner=True)
    merge(bm, tmp, mat, lambda p: Vector((p.x, p.y, p.z * rise / radius)) + centre)


def cylinder(bm, centre, r1, height, mat, segments=14, r2=None):
    tmp = bmesh.new()
    bmesh.ops.create_cone(tmp, cap_ends=True, cap_tris=False, segments=segments, radius1=r1, radius2=r1 if r2 is None else r2, depth=height)
    merge(bm, tmp, mat, lambda p: p + centre + Vector((0, 0, height / 2)))


def blob(bm, centre, radius, mat, squash=0.8):
    tmp = bmesh.new()
    bmesh.ops.create_icosphere(tmp, subdivisions=1, radius=radius)
    merge(bm, tmp, mat, lambda p: Vector((p.x, p.y, p.z * squash)) + centre)


# ---------- the kit (edit these in Blender: every copy in the village follows) -------------------------------------
coll_kit = collection('Kit (edit me)')
KIT = {}


def kit(name, build):
    bm = bmesh.new(); build(bm); o = new_object(name, bm, coll_kit); KIT[name] = o; return o


X1 = Vector((1, 0, 0))                     # in kit space: X along the wall, +Y outward, Z up (origin on the wall face)
def window(shutter):
    def b(bm):
        box(bm, Vector((0, 0.03, 0)), X1, 0.75, 1.0, 0.06, 'glass')
        for s in (-0.6, 0.6): box(bm, Vector((s, 0.08, 0)), X1, 0.42, 1.05, 0.05, shutter)
        box(bm, Vector((0, 0.10, -0.56)), X1, 1.0, 0.08, 0.2, 'plaster_white')            # sill
    return b
kit('KIT_window_blue', window('blue')); kit('KIT_window_wood', window('wood'))


def door(colour):
    def b(bm):
        box(bm, Vector((0, 0.06, 0.95)), X1, 1.0, 1.9, 0.1, colour)
        half_disc_y(bm, Vector((0, 0.06, 1.9)), 0.5, 0.1, colour)                          # arched top
        for s in (-0.6, 0.6): box(bm, Vector((s, 0.05, 1.0)), X1, 0.16, 2.0, 0.12, 'plaster_white')   # jambs
        half_disc_y(bm, Vector((0, 0.03, 1.95)), 0.68, 0.08, 'plaster_white')            # arch band behind
        box(bm, Vector((0, 0.25, 0.05)), X1, 1.4, 0.1, 0.5, 'plaster_white')             # door step
    return b
kit('KIT_door_blue', door('blue')); kit('KIT_door_wood', door('wood'))


def bougainvillea(bm):
    r = random.Random(7)
    for k in range(7):
        x = r.uniform(-1.1, 1.1); z = r.uniform(2.0, 3.3); rad = r.uniform(0.28, 0.45)
        blob(bm, Vector((x, 0.32 + rad * 0.4, z)), rad, 'flower' if k % 3 else 'leaf', 0.75)
    for k in range(3):                                                                   # a stem down the wall
        box(bm, Vector((1.05, 0.08, 0.7 + k * 0.6)), X1, 0.08, 0.6, 0.08, 'wood')
kit('KIT_bougainvillea', bougainvillea)


def pot(bm):
    cylinder(bm, Vector((0, 0.35, 0)), 0.16, 0.42, 'terracotta', 10, 0.24)
    blob(bm, Vector((0, 0.35, 0.68)), 0.3, 'leaf', 0.9)
    blob(bm, Vector((0.12, 0.45, 0.82)), 0.12, 'flower'); blob(bm, Vector((-0.1, 0.3, 0.86)), 0.1, 'flower')
kit('KIT_pot', pot)


def chimney(bm):
    box(bm, Vector((0, 0, 0.45)), X1, 0.5, 0.9, 0.5, 'plaster_white')
    box(bm, Vector((0, 0, 0.95)), X1, 0.7, 0.1, 0.7, 'plaster_white')
    box(bm, Vector((0, 0, 1.1)), X1, 0.3, 0.2, 0.3, 'plaster_white')
kit('KIT_chimney', chimney)

STEP_RUN, STEP_RISE, STAIR_W = 0.3, 0.25, 0.95
def stair_step(bm):                        # one tall masonry step + its parapet slice; the ARRAY modifier stacks them
    box(bm, Vector((STEP_RUN / 2, STAIR_W / 2, (STEP_RISE - PLINTH) / 2)), X1, STEP_RUN, PLINTH + STEP_RISE, STAIR_W, 'plaster_white')
    box(bm, Vector((STEP_RUN / 2, STAIR_W + 0.08, (STEP_RISE + 0.8 - PLINTH) / 2)), X1, STEP_RUN, PLINTH + STEP_RISE + 0.8, 0.16, 'plaster_white')
kit('KIT_stair_step', stair_step)


# ---------- high-street kit: shopfronts, lights, street furniture (edit these; every copy follows) ---------------------
def slab(bm, quad, thick, mat):
    """A thin plate from 4 corners (any slope): the quad, pushed down by `thick`."""
    top = [bm.verts.new(Vector(q)) for q in quad]; bot = [bm.verts.new(Vector(q) - UP * thick) for q in quad]
    sides = [[top[i], bot[i], bot[(i + 1) % 4], top[(i + 1) % 4]] for i in range(4)]
    for f in [top, list(reversed(bot))] + sides:
        try: bm.faces.new(f).material_index = MI[mat]
        except ValueError: pass


def awning(bm):                            # striped canvas over a shop door; X along the wall, +Y out
    n = 8; w = 2.2
    for i in range(n):
        x0, x1 = -w / 2 + i * w / n, -w / 2 + (i + 1) * w / n; m = 'blue' if i % 2 == 0 else 'canvas'
        slab(bm, [(x0, 0.0, 0.4), (x1, 0.0, 0.4), (x1, 1.1, 0.0), (x0, 1.1, 0.0)], 0.03, m)
        box(bm, Vector(((x0 + x1) / 2, 1.1, -0.1)), X1, w / n, 0.2, 0.02, m)                  # valance
    for sx in (-1.0, 1.0): box(bm, Vector((sx, 0.55, 0.15)), X1, 0.04, 0.04, 1.15, 'iron')   # brackets
kit('KIT_awning', awning)


def shop_sign(bm):                         # hanging board at right angles to the wall
    box(bm, Vector((0, 0.38, 0.32)), X1, 0.05, 0.05, 0.76, 'iron')
    box(bm, Vector((0, 0.42, 0.0)), X1, 0.05, 0.5, 0.62, 'blue')
    box(bm, Vector((0, 0.42, 0.0)), X1, 0.08, 0.36, 0.48, 'canvas')
kit('KIT_shop_sign', shop_sign)


def wall_lantern(bm):
    box(bm, Vector((0, 0.13, 0.42)), X1, 0.05, 0.05, 0.26, 'iron')
    box(bm, Vector((0, 0.26, 0.2)), X1, 0.2, 0.3, 0.2, 'lamp_glow')
    cylinder(bm, Vector((0, 0.26, 0.35)), 0.17, 0.12, 'iron', 8, 0.03)
kit('KIT_wall_lantern', wall_lantern)


def lamp_post(bm):                         # freestanding (origin on the ground, +Y = the road); the mast carries string lights
    cylinder(bm, Vector((0, 0, 0)), 0.2, 0.45, 'iron', 10, 0.13)
    cylinder(bm, Vector((0, 0, 0.45)), 0.055, avenue_layout.MAST_TOP - 0.35, 'iron', 8)
    box(bm, Vector((0, 0.33, 3.62)), X1, 0.05, 0.05, 0.7, 'iron')                            # arm out over the pavement
    box(bm, Vector((0, 0.66, 3.3)), X1, 0.3, 0.42, 0.3, 'lamp_glow')
    cylinder(bm, Vector((0, 0.66, 3.5)), 0.24, 0.18, 'iron', 8, 0.03)
    box(bm, Vector((0, 0, avenue_layout.MAST_TOP)), X1, 0.5, 0.05, 0.05, 'iron')            # hook bar for the cable
    blob(bm, Vector((0, 0, avenue_layout.MAST_TOP + 0.16)), 0.09, 'iron', 1.0)
kit('KIT_lamp_post', lamp_post)


def cafe_set(bm):
    cylinder(bm, Vector((0, 0, 0)), 0.24, 0.05, 'iron', 10); cylinder(bm, Vector((0, 0, 0.05)), 0.035, 0.68, 'iron', 6)
    cylinder(bm, Vector((0, 0, 0.72)), 0.42, 0.04, 'wood', 14)
    for sx in (-0.72, 0.72):
        box(bm, Vector((sx, 0, 0.45)), X1, 0.42, 0.05, 0.42, 'blue')
        box(bm, Vector((sx + 0.21 * (1 if sx > 0 else -1), 0, 0.72)), X1, 0.04, 0.5, 0.42, 'blue')
        for lx in (-0.18, 0.18): box(bm, Vector((sx + lx, 0, 0.21)), X1, 0.04, 0.42, 0.38, 'wood')
    cylinder(bm, Vector((0, 0, 0.76)), 0.025, 1.5, 'wood', 6)
    cylinder(bm, Vector((0, 0, 2.05)), 1.15, 0.42, 'canvas', 12, 0.05)
kit('KIT_cafe_set', cafe_set)


def planter_tree(bm):
    box(bm, Vector((0, 0, 0.3)), X1, 0.9, 0.6, 0.9, 'kerb')
    cylinder(bm, Vector((0, 0, 0.6)), 0.07, 1.15, 'wood', 6)
    blob(bm, Vector((0, 0, 2.0)), 0.65, 'leaf', 0.85); blob(bm, Vector((0.3, 0.1, 1.75)), 0.4, 'leaf', 0.85)
    blob(bm, Vector((-0.25, -0.2, 2.25)), 0.38, 'leaf', 0.85)
kit('KIT_planter_tree', planter_tree)


def planter_flowers(bm):
    box(bm, Vector((0, 0, 0.25)), X1, 1.2, 0.5, 0.6, 'kerb')
    r = random.Random(3)
    for k in range(3): blob(bm, Vector((-0.38 + k * 0.38, 0, 0.62)), 0.28, 'leaf', 0.8)
    for k in range(5): blob(bm, Vector((r.uniform(-0.5, 0.5), r.uniform(-0.18, 0.18), 0.82)), 0.13, 'flower')
kit('KIT_planter_flowers', planter_flowers)


def bench(bm):
    box(bm, Vector((0, 0, 0.45)), X1, 1.6, 0.06, 0.45, 'wood')
    box(bm, Vector((0, -0.22, 0.75)), X1, 1.6, 0.4, 0.05, 'wood')
    for sx in (-0.7, 0.7): box(bm, Vector((sx, -0.02, 0.22)), X1, 0.06, 0.45, 0.46, 'iron')
kit('KIT_bench', bench)


def amphora(bm):
    cylinder(bm, Vector((0, 0, 0)), 0.12, 0.1, 'terracotta', 10)
    cylinder(bm, Vector((0, 0, 0.1)), 0.14, 0.35, 'terracotta', 10, 0.3)
    cylinder(bm, Vector((0, 0, 0.45)), 0.3, 0.35, 'terracotta', 10, 0.11)
    cylinder(bm, Vector((0, 0, 0.8)), 0.1, 0.15, 'terracotta', 10, 0.13)
kit('KIT_amphora', amphora)


def stall(bm):                             # market stall: table of goods under a striped awning
    for sx in (-1.0, 1.0):
        for sy in (-0.55, 0.55): box(bm, Vector((sx, sy, 1.15)), X1, 0.07, 2.3, 0.07, 'wood')
    box(bm, Vector((0, 0.05, 0.85)), X1, 2.05, 0.07, 1.0, 'wood'); box(bm, Vector((0, 0.5, 0.42)), X1, 2.0, 0.8, 0.04, 'wood')
    r = random.Random(5)
    for k in range(9):
        blob(bm, Vector((-0.8 + k * 0.2, r.uniform(-0.25, 0.35), 0.98)), r.uniform(0.08, 0.13), r.choice(('flower', 'terracotta', 'leaf', 'bell')))
    for k in range(2): box(bm, Vector((-0.55 + k * 1.1, -0.25, 1.02)), X1, 0.45, 0.25, 0.35, 'wood')
    n = 8
    for i in range(n):
        x0, x1 = -1.1 + i * 2.2 / n, -1.1 + (i + 1) * 2.2 / n
        slab(bm, [(x0, -0.7, 2.45), (x1, -0.7, 2.45), (x1, 0.8, 2.05), (x0, 0.8, 2.05)], 0.03, 'terracotta' if i % 2 == 0 else 'canvas')
kit('KIT_stall', stall)


def flag(bm):                              # pennant on a pole (gate)
    cylinder(bm, Vector((0, 0, 0)), 0.035, 2.2, 'iron', 6)
    box(bm, Vector((0, 0.46, 1.86)), X1, 0.03, 0.6, 0.9, 'blue')
    box(bm, Vector((0, 0.46, 1.86)), X1, 0.04, 0.14, 0.92, 'canvas')
kit('KIT_flag', flag)

for i, o in enumerate(coll_kit.objects): o.location = (200 + i * 4, 200, 0)   # kit lined up off to the side


# ---------- footprint helpers ------------------------------------------------------------------------------------
def simplify(pts, min_edge=0.6, min_turn=8.0):
    p = [Vector(q) for q in pts]; changed = True
    while changed and len(p) > 4:
        changed = False
        for i in range(len(p)):
            a, b, c = p[i - 1], p[i], p[(i + 1) % len(p)]
            if (b - a).length < min_edge or ((c - b).length > 1e-6 and abs(math.degrees((b - a).angle_signed(c - b, 0))) < min_turn):
                p.pop(i); changed = True; break
    return p


def hull(pts):
    s = sorted(set((round(q.x, 3), round(q.y, 3)) for q in pts))
    cross = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, up = [], []
    for q in s:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], q) <= 0: lo.pop()
        lo.append(q)
    for q in reversed(s):
        while len(up) >= 2 and cross(up[-2], up[-1], q) <= 0: up.pop()
        up.append(q)
    return [Vector(q) for q in lo[:-1] + up[:-1]]


def min_rect(pts):
    best = None; h = hull(pts)
    for i in range(len(h)):
        e = (h[(i + 1) % len(h)] - h[i]).normalized(); n = Vector((-e.y, e.x))
        us = [q.dot(e) for q in h]; vs = [q.dot(n) for q in h]
        L, S = max(us) - min(us), max(vs) - min(vs)
        if best is None or L * S < best[0]:
            best = (L * S, e * (max(us) + min(us)) / 2 + n * (max(vs) + min(vs)) / 2, e, n, L, S)
    a, c, e, n, L, S = best
    return (c, e, L, S, a) if L >= S else (c, n, S, L, a)


def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


def inside(p, poly):
    c = False
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]
        if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x: c = not c
    return c


def prism(bm, poly, z0, z1, mat):
    vs = [bm.verts.new((q.x, q.y, z0)) for q in poly]
    base = bm.faces.new(vs); base.material_index = MI[mat]
    r = bmesh.ops.extrude_face_region(bm, geom=[base])
    bmesh.ops.translate(bm, verts=[g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)], vec=(0, 0, z1 - z0))
    top = None
    for f in [g for g in r['geom'] if isinstance(g, bmesh.types.BMFace)]:
        f.material_index = MI[mat]
        if len(f.verts) == len(poly) and all(abs(v.co.z - z1) < 1e-4 for v in f.verts): top = f
    bmesh.ops.reverse_faces(bm, faces=[base])
    return top


# ---------- houses --------------------------------------------------------------------------------------------------
x0, x1, y0, y1 = PATCH
houses = LAY['houses']
coll_h = collection('Village_houses'); coll_d = collection('Village_details'); coll_g = collection('Village_ground')
coll_w = collection('Village_windmill'); coll_m = collection('Village_markers')
report, polys_world = [], []
DOORS = []
HOUSE_OB = {}
for b in sorted(houses, key=lambda b: b['id']):
    rnd = random.Random(b['id'])
    church = b['church']
    c = Vector((b['cx'], b['cz']))
    poly = simplify([Vector(q) - c for q in b['pts']])
    if len(poly) < 3: continue
    if sum(poly[i - 1].x * poly[i].y - poly[i].x * poly[i - 1].y for i in range(len(poly))) < 0: poly.reverse()
    polys_world.append([q + c for q in poly])
    area = b['area']
    rc, ax, L, S, rect_area = min_rect(poly)
    boxy = area / max(rect_area, 1e-6) > 0.85
    levels = b['levels']                                   # from the layout (street wall in front, flight ceiling checked)
    H = 6.5 if church else levels * FLOOR + 0.35
    r0 = rnd.random()
    wall = 'plaster_white' if church else ('plaster_ochre' if r0 < 0.20 else ('plaster_rose' if r0 < 0.34 else 'plaster_white'))

    bm = bmesh.new()
    bw = bm.edges.layers.float.get('bevel_weight_edge') or bm.edges.layers.float.new('bevel_weight_edge')
    top = prism(bm, poly, -PLINTH, H, wall)
    vault = (not church) and boxy and S <= 7.5 and rnd.random() < 0.45
    if not vault:                                         # roof terrace: inset + push down = parapet
        bmesh.ops.inset_region(bm, faces=[top], thickness=min(0.28, S * 0.08), depth=0)
        bmesh.ops.translate(bm, verts=list(top.verts), vec=(0, 0, -0.24))
        top.material_index = MI['plaster_white']
    for e in bm.edges:                                    # Bevel modifier rounds only these (walls + parapet)
        e[bw] = 1.0 if min(v.co.z for v in e.verts) > -PLINTH + 0.01 else 0.0
    if vault:
        half_shell(bm, Vector((rc.x, rc.y, H)), ax, L - 0.1, S / 2 - 0.05, min(1.4, S * 0.28), 'plaster_white')
    if church:                                            # drum + blue dome + cross + bell wall
        R = min(S * 0.32, 3.2)
        cylinder(bm, Vector((rc.x, rc.y, H - 0.2)), R, 1.6, 'plaster_white', 16)
        dome(bm, Vector((rc.x, rc.y, H + 1.4)), R * 1.03, R * 0.95, 'blue')
        box(bm, Vector((rc.x, rc.y, H + 1.4 + R * 0.95 + 0.5)), ax, 0.1, 1.0, 0.1, 'bell')
        box(bm, Vector((rc.x, rc.y, H + 1.4 + R * 0.95 + 0.65)), ax, 0.55, 0.1, 0.1, 'bell')
        ed = [(poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly))]
        a, q = max(ed, key=lambda e: (e[1] - e[0]).length)
        xd = Vector((*(q - a).normalized(), 0)); out = Vector((xd.y, -xd.x, 0)); mid = Vector((*(a + q) / 2, 0)) - out * 0.3
        box(bm, mid + Vector((0, 0, H + 1.6)), xd, 3.2, 3.2, 0.5, 'plaster_white')                     # bell wall
        for s_ in (-0.75, 0.75):
            box(bm, mid + xd * s_ + Vector((0, 0, H + 1.45)), xd, 0.6, 1.1, 0.56, 'glass')                # two openings
            cylinder(bm, mid + xd * s_ + Vector((0, 0, H + 1.05)), 0.2, 0.45, 'bell', 8, 0.12)          # bells
        box(bm, mid + Vector((0, 0, H + 3.45)), xd, 0.08, 0.7, 0.08, 'bell'); box(bm, mid + Vector((0, 0, H + 3.55)), xd, 0.4, 0.08, 0.08, 'bell')
    name = ('Church_' if church else 'House_') + str(b['id'])
    ob = new_object(name, bm, coll_h); ob.location = (c.x, c.y, b['base'])
    ob['osm_id'] = b['id']
    ob['evidence'] = ('footprint OBSERVED (OSM); ' + ('position along the street OBSERVED (Oia main street, mapped onto our road)'
                      if not b['filled'] else 'position DESIGNED (packed along the road)') + '; height/roof/colour/details DESIGNED')
    bev = ob.modifiers.new('Bevel (soft plaster)', 'BEVEL')
    bev.limit_method = 'WEIGHT'; bev.width = 0.12; bev.segments = 2; bev.use_clamp_overlap = True

    edges = [(poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly))]
    order = sorted(range(len(edges)), key=lambda i: -(edges[i][1] - edges[i][0]).length)
    face = Vector(b['face']).normalized()                 # front door on the wall that looks at the road
    door_i = max((i for i in range(len(edges)) if (edges[i][1] - edges[i][0]).length >= 2.2),
                 key=lambda i: Vector(((edges[i][1] - edges[i][0]).y, -(edges[i][1] - edges[i][0]).x)).normalized().dot(face), default=order[0])
    stair_i = next((i for i in order[1:] if (edges[i][1] - edges[i][0]).length >= 5.5), None) if levels == 2 and rnd.random() < 0.6 else None
    blue = rnd.random() < 0.8
    win = KIT['KIT_window_blue' if blue else 'KIT_window_wood']; dor = KIT['KIT_door_blue' if blue else 'KIT_door_wood']
    for i, (a, q) in enumerate(edges):
        e = q - a; Lw = e.length
        if Lw < 2.2: continue
        xd = Vector((e.x, e.y, 0)).normalized(); nd = Vector((e.y, -e.x, 0)).normalized()
        A = Vector((a.x, a.y, 0))
        if church:
            if i == door_i: instance(KIT['KIT_door_wood'], coll_d, ob, A + xd * Lw / 2, xd, nd)
            continue
        if i == stair_i:                                  # outdoor stair up to a first-floor door, running along -xd
            steps = int(FLOOR / STEP_RISE)
            st = instance(KIT['KIT_stair_step'], coll_d, ob, A + xd * (Lw - 0.4), xd, nd)
            arr = st.modifiers.new('Array (steps)', 'ARRAY')
            arr.use_relative_offset = False; arr.use_constant_offset = True
            arr.constant_offset_displace = (STEP_RUN, 0, STEP_RISE); arr.count = steps
            instance(dor, coll_d, ob, A + xd * (Lw - 0.4 - steps * STEP_RUN - 0.7) + UP * FLOOR, xd, nd)
            continue
        slots = max(1, int(Lw // 3.0))
        for k in range(slots):
            p = A + xd * (Lw * (k + 0.5) / slots)
            for lv in range(levels):
                if lv == 0 and i == door_i and k == slots // 2:
                    instance(dor, coll_d, ob, p, xd, nd); DOORS.append(Vector((c.x, c.y, b['base'])) + p)
                    if b['front'] and not church:                  # high street: a shopfront
                        instance(KIT['KIT_awning'], coll_d, ob, p + UP * 2.55, xd, nd)
                        if rnd.random() < 0.65: instance(KIT['KIT_shop_sign'], coll_d, ob, p - xd * 1.45 + UP * 3.0, xd, nd)
                        if rnd.random() < 0.85: instance(KIT['KIT_wall_lantern'], coll_d, ob, p + xd * 1.3 + UP * 2.0, xd, nd)
                    elif rnd.random() < 0.4: instance(KIT['KIT_bougainvillea'], coll_d, ob, p, xd, nd)
                    for s in (-1, 1):
                        if rnd.random() < 0.55: instance(KIT['KIT_pot'], coll_d, ob, p + xd * s * 1.05, xd, nd)
                    continue
                if rnd.random() < 0.25: continue
                instance(win, coll_d, ob, p + UP * (lv * FLOOR + 1.55), xd, nd)
    if not vault and not church and rnd.random() < 0.4:   # a chimney on some roof terraces
        cpos = Vector((rc.x, rc.y, 0)) + Vector((ax.x, ax.y, 0)) * (L * 0.3)
        instance(KIT['KIT_chimney'], coll_d, ob, cpos + UP * (H - 0.24), Vector((ax.x, ax.y, 0)), Vector((ax.y, -ax.x, 0)))
    HOUSE_OB[b['id']] = ob
    report.append((name, levels, 'vault' if vault else 'terrace', wall, round(area), 'stair' if stair_i is not None else ''))

# ---------- paths + paved ground ------------------------------------------------------------------------------------
WIDTH = dict(pedestrian=3.6, footway=2.4, steps=2.0, path=1.8)
lines = []
bm = bmesh.new()
for w in LAY['ways']:
    pts = [Vector(q) for q in w['pts']]
    dense = [pts[0]]
    for a, q in zip(pts, pts[1:]):
        n = max(1, int((q - a).length / 2.0)); dense += [a.lerp(q, (k + 1) / n) for k in range(n)]
    lines.append(dense)
    hw = w['width'] / 2; left, right = [], []
    for i, q in enumerate(dense):
        d = (dense[min(i + 1, len(dense) - 1)] - dense[max(i - 1, 0)]).normalized(); nrm = Vector((-d.y, d.x))
        left.append(bm.verts.new((q.x + nrm.x * hw, q.y + nrm.y * hw, gz(q.x, q.y) + 0.09)))
        right.append(bm.verts.new((q.x - nrm.x * hw, q.y - nrm.y * hw, gz(q.x, q.y) + 0.09)))
    for i in range(len(dense) - 1):
        bm.faces.new((right[i], right[i + 1], left[i + 1], left[i])).material_index = MI['paving']
new_object('Paths_paving', bm, coll_g, solid=False)

CELL = 1.5
BB = [(min(q.x for q in pl) - 3, max(q.x for q in pl) + 3, min(q.y for q in pl) - 3, max(q.y for q in pl) + 3, pl) for pl in polys_world]
def near_village(p):
    for bx0, bx1, by0, by1, poly in BB:
        if not (bx0 <= p.x <= bx1 and by0 <= p.y <= by1): continue
        if inside(p, poly) or min(seg_dist(p, poly[i - 1], poly[i]) for i in range(len(poly))) < 3.0: return True
    for ln in lines:
        if min(seg_dist(p, ln[i], ln[i + 1]) for i in range(len(ln) - 1)) < 2.2: return True
    return False

ROAD = [Vector(q) for q in LAY['road'][::2]]                         # 1 m steps along the hill road
def street_apron(p):                                                  # between the road and a house front: pave it
    if min((p - q).length_squared for q in ROAD) > 9.5 ** 2: return False
    for bx0, bx1, by0, by1, poly in BB:
        if bx0 - 5 <= p.x <= bx1 + 5 and by0 - 5 <= p.y <= by1 + 5 and \
           min(seg_dist(p, poly[i - 1], poly[i]) for i in range(len(poly))) < 8.0: return True
    return False

bm = bmesh.new(); vid = {}
def gv(i, j):
    if (i, j) not in vid: vid[(i, j)] = bm.verts.new((x0 + i * CELL, y0 + j * CELL, gz(x0 + i * CELL, y0 + j * CELL) + 0.04))
    return vid[(i, j)]
nx, ny = int((x1 - x0) / CELL), int((y1 - y0) / CELL)
for i in range(nx):
    for j in range(ny):
        q = Vector((x0 + (i + 0.5) * CELL, y0 + (j + 0.5) * CELL))
        if near_village(q) or street_apron(q):
            bm.faces.new((gv(i, j), gv(i + 1, j), gv(i + 1, j + 1), gv(i, j + 1))).material_index = MI['ground']
edge_v = list({v for e in bm.edges if e.is_boundary for v in e.verts})
for _ in range(6):                                                    # round off the 1.5 m staircase outline
    bmesh.ops.smooth_vert(bm, verts=edge_v, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=False)
new_object('Ground_paving', bm, coll_g, solid=False)

# ---------- windmill: Screw (tower) + Array (sails) -----------------------------------------------------------------
wp = Vector(LAY['windmill'])                             # highest free ground near the road (layout)
bm = bmesh.new()                                         # tower profile (radius, height); the SCREW modifier lathes it
prof = [(2.35, -PLINTH), (2.35, 0.0), (2.25, 5.6), (2.05, 6.4), (0.0, 6.4)]
vs = [bm.verts.new((r, 0, z)) for r, z in prof]
for a, q in zip(vs, vs[1:]): bm.edges.new((a, q))
tower = new_object('Windmill', bm, coll_w); tower.location = (wp.x, wp.y, gz(wp.x, wp.y))
for poly in tower.data.polygons: poly.material_index = MI['plaster_white']
scr = tower.modifiers.new('Screw (lathe)', 'SCREW'); scr.angle = 2 * math.pi; scr.steps = 18; scr.render_steps = 18
scr.screw_offset = 0; scr.use_merge_vertices = True; scr.use_normal_flip = True
tower.data.materials.clear()
for n in MATS: tower.data.materials.append(MAT[n])
tower.active_material_index = MI['plaster_white']
tower.modifiers.new('tri', 'TRIANGULATE')
bm = bmesh.new()                                         # thatched cone roof + hub
cylinder(bm, Vector((0, 0, 6.3)), 2.45, 2.2, 'wood', 18, 0.15)
hub = Vector((0, -2.6, 6.9))
tmp = bmesh.new(); bmesh.ops.create_cone(tmp, cap_ends=True, cap_tris=False, segments=10, radius1=0.25, radius2=0.25, depth=1.4)
merge(bm, tmp, 'wood', lambda p: Matrix.Rotation(math.pi / 2, 3, 'X') @ p + Vector((0, -2.0, 6.9)))
roof = new_object('Windmill_roof', bm, coll_w); roof.parent = tower
bm = bmesh.new()                                         # one sail: spar + canvas (SOLIDIFY gives it thickness)
box(bm, Vector((0, 0, 2.8)), X1, 0.12, 5.6, 0.12, 'wood')
cv = [bm.verts.new(p) for p in ((0.06, 0, 1.0), (0.06, 0, 5.4), (1.25, 0, 4.9), (1.0, 0, 1.4))]
bm.faces.new(cv).material_index = MI['canvas']
sail = new_object('Windmill_sails', bm, coll_w); sail.parent = tower; sail.location = hub
sol = sail.modifiers.new('Solidify (canvas)', 'SOLIDIFY'); sol.thickness = 0.04
pivot = bpy.data.objects.new('Sail_pivot (Array offset)', None); coll_w.objects.link(pivot)
pivot.parent = tower; pivot.location = hub; pivot.rotation_euler = (0, math.radians(45), 0)
arr = sail.modifiers.new('Array (8 sails)', 'ARRAY')
arr.use_relative_offset = False; arr.use_object_offset = True; arr.offset_object = pivot; arr.count = 8
instance(KIT['KIT_door_wood'], coll_w, tower, Vector((0, 2.3, 0)) * 0 + Vector((0.0, 2.33, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)))
for z in (2.6, 4.6):
    instance(KIT['KIT_window_wood'], coll_w, tower, Vector((0, -2.28, z)), Vector((1, 0, 0)), Vector((0, -1, 0)))
tower['evidence'] = 'DESIGNED (Oia windmill style; on the highest free ground beside the road)'

# ---------- the high street: cobbled carriageway + sandstone kerbs from the temple stairs, through the gate ---------
coll_s = collection('High_street')
HS = [Vector(q) for q in LAY['high_street']]
for name, bands, lift, mat in (('HighStreet_paving', [(-2.2, 2.2)], 0.10, 'paving'),
                               ('HighStreet_kerbs', [(-2.55, -2.2), (2.2, 2.55)], 0.13, 'kerb')):
    bm = bmesh.new()
    for a0, a1 in bands:
        L, R = [], []
        for i, q in enumerate(HS):
            d = (HS[min(i + 1, len(HS) - 1)] - HS[max(i - 1, 0)]).normalized(); n = Vector((-d.y, d.x)); z = gz(q.x, q.y) + lift
            L.append(bm.verts.new((q.x + n.x * a1, q.y + n.y * a1, z))); R.append(bm.verts.new((q.x + n.x * a0, q.y + n.y * a0, z)))
        for i in range(len(HS) - 1): bm.faces.new((R[i], R[i + 1], L[i + 1], L[i])).material_index = MI[mat]
    new_object(name, bm, coll_s, solid=False)

# ---------- the entrance gate: whitewashed segmental arch, sandstone plinths, bell gable, domes, flags, bunting -----
G = LAY['gate']; hw = G['half']; W = hw + 1.6; SPRING, RISE, TOPZ = 4.6, 1.9, 7.6
bm = bmesh.new()
for sx in (-1, 1):
    box(bm, Vector((sx * (hw + 0.8), 0, (SPRING - PLINTH) / 2)), X1, 1.6, SPRING + PLINTH, 1.8, 'plaster_white')   # piers
    box(bm, Vector((sx * (hw + 0.8), 0, 0.5)), X1, 1.76, 1.0, 1.96, 'kerb')                                     # plinth band
    dome(bm, Vector((sx * (hw + 0.8), 0, TOPZ + 0.18)), 0.62, 0.62, 'blue')
Rr = (hw * hw + RISE * RISE) / (2 * RISE); cz = SPRING + RISE - Rr; t0 = math.asin(hw / Rr)
arc = [(Rr * math.sin(t), cz + Rr * math.cos(t)) for t in [t0 - 2 * t0 * k / 16 for k in range(17)]]
outline = [(-W, SPRING), (-W, TOPZ), (W, TOPZ), (W, SPRING)] + arc                           # U-shaped arch block
tmp = bmesh.new(); vs = [tmp.verts.new((x, z, 0)) for x, z in outline]; f = tmp.faces.new(vs)
ex = bmesh.ops.extrude_face_region(tmp, geom=[f])
bmesh.ops.translate(tmp, verts=[g for g in ex['geom'] if isinstance(g, bmesh.types.BMVert)], vec=(0, 0, 1.8))
merge(bm, tmp, 'plaster_white', lambda p: Vector((p.x, p.z - 0.9, p.y)))
box(bm, Vector((0, 0, TOPZ + 0.09)), X1, 2 * W + 0.4, 0.18, 2.1, 'plaster_white')                    # cornice
box(bm, Vector((0, 0, TOPZ + 1.3)), X1, 3.0, 2.4, 0.5, 'plaster_white')                             # bell gable
box(bm, Vector((0, 0, TOPZ + 1.35)), X1, 0.9, 1.2, 0.56, 'glass')
cylinder(bm, Vector((0, 0, TOPZ + 0.9)), 0.22, 0.5, 'bell', 8, 0.13)
box(bm, Vector((0, 0, TOPZ + 2.85)), X1, 0.08, 0.7, 0.08, 'bell'); box(bm, Vector((0, 0, TOPZ + 2.95)), X1, 0.4, 0.08, 0.08, 'bell')
cols = ['flower', 'blue', 'canvas', 'terracotta']
for face in (1, -1):                                                                                 # bunting both faces
    for k in range(int(2 * hw / 0.45)):
        x = -hw + 0.22 + k * 0.45; zc = SPRING + 0.75 - 0.35 * (1 - (x / hw) ** 2)
        box(bm, Vector((x, face * 0.97, zc - 0.17)), X1, 0.26, 0.3, 0.02, cols[k % 4])
        box(bm, Vector((x, face * 0.96, zc)), X1, 0.45, 0.02, 0.02, 'iron')
gate = new_object('Gate', bm, coll_s)
tx, tz_ = G['tx'], G['tz']
gate.matrix_basis = Matrix(((tz_, tx, 0, G['x']), (-tx, tz_, 0, G['z']), (0, 0, 1, G['base']), (0, 0, 0, 1)))   # X across, Y along
gate['evidence'] = 'DESIGNED: Cycladic entrance arch at the foot of the high street'
XL, YL = Vector((1, 0, 0)), Vector((0, 1, 0))
for sx in (-1, 1):
    px = sx * (hw + 0.8)
    for face in (1, -1):
        instance(KIT['KIT_wall_lantern'], coll_s, gate, Vector((px, face * 0.9, 3.0)), XL * face, YL * face)
        instance(KIT['KIT_pot'], coll_s, gate, Vector((px + 0.55, face * 0.9, 0)), XL * face, YL * face)
        instance(KIT['KIT_pot'], coll_s, gate, Vector((px - 0.55, face * 0.9, 0)), XL * face, YL * face)
    instance(KIT['KIT_bougainvillea'], coll_s, gate, Vector((px, 0.9, 0.6)), XL, YL)
    instance(KIT['KIT_flag'], coll_s, gate, Vector((sx * (W - 0.1), 0, TOPZ + 0.18)), XL, YL)

# ---------- street furniture (kept off the road and clear of doors) + string lights between facing lamp masts ------
coll_p = collection('Street_props')
PROP_OB = {}; skipped_door = 0
for i, pr in enumerate(LAY['props']):
    q = Vector((pr['x'], pr['z'], pr['y']))
    if any((Vector((d.x, d.y)) - q.xy).length < 1.9 for d in DOORS): skipped_door += 1; continue
    nd = Vector((pr['face'][0], pr['face'][1], 0)); xd = Vector((-nd.y, nd.x, 0))
    o = instance(KIT['KIT_' + pr['kind']], coll_p, None, q, xd, nd); o.name = 'Prop_' + pr['kind']
    PROP_OB[i] = o
fest = 0
for f in LAY['festoons']:
    if f['a'] not in PROP_OB or f['b'] not in PROP_OB: continue
    A, B = Vector(f['pa']), Vector(f['pb'])
    A.x, A.y, A.z = f['pa'][0], f['pa'][1], f['pa'][2]; B.x, B.y, B.z = f['pb'][0], f['pb'][1], f['pb'][2]
    cu = bpy.data.curves.new('cable', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 0.014; cu.bevel_resolution = 0
    sp = cu.splines.new('POLY'); N = 24; sp.points.add(N)
    for k in range(N + 1):
        t = k / N; pnt = A.lerp(B, t) - UP * (4 * f['sag'] * t * (1 - t)); sp.points[k].co = (*pnt, 1)
    co = bpy.data.objects.new('cable', cu); sc.collection.objects.link(co)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(co.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(co); bpy.data.curves.remove(cu)
    bm = bmesh.new(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    for fc in bm.faces: fc.material_index = MI['iron']
    L = (B - A).length; nb = int(L / 0.55)
    for k in range(1, nb):
        t = k / nb; pnt = A.lerp(B, t) - UP * (4 * f['sag'] * t * (1 - t))
        box(bm, pnt - UP * 0.1, X1, 0.08, 0.11, 0.08, 'lamp_glow')
    for P, ext in ((A, f['ext_a']), (B, f['ext_b'])):                                   # mast extension on the low side
        if ext > 0.05: cylinder(bm, Vector((P.x, P.y, P.z - ext - 0.05)), 0.045, ext + 0.15, 'iron', 8)
    na, nb_ = PROP_OB[f['a']].name, PROP_OB[f['b']].name
    o = new_object(f'Festoon__{na}__{nb_}', bm, coll_p, solid=False); fest += 1
print(f'[oia_village] high street: gate half-opening {hw:.1f} m, props {len(PROP_OB)} (skipped {skipped_door} at doors), string lights {fest}')

# axis markers so Unity can check east/north after the FBX axis change
for nm, loc in (('Marker_East', (10, 0, 0)), ('Marker_North', (0, 10, 0))):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=0.5); o = new_object(nm, bm, coll_m); o.location = loc

# triangulate last (concave footprints stay correct), count triangles of what is exported
for o in sc.objects:
    if o.type == 'MESH' and not any(m.type == 'TRIANGULATE' for m in o.modifiers): o.modifiers.new('tri', 'TRIANGULATE')
bpy.context.view_layer.layer_collection.children['Kit (edit me)'].exclude = True
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
exp = [o for o in sc.objects if o.type == 'MESH' and o.visible_get()]
tris = sum(len(o.evaluated_get(dg).data.polygons) for o in exp)
print('[oia_village] layout', LAY['mapping'], LAY['report'])
print(f'[oia_village] houses={len(report)} exported objects={len(exp)} triangles={tris} windmill at {tuple(round(v, 1) for v in wp)}')
for r in report: print('   ', *r)

bpy.ops.wm.save_as_mainfile(filepath=BLEND)
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=False, use_visible=True, object_types={'MESH'}, apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                         mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False)
print('[oia_village] wrote', FBX)
