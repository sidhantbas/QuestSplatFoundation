"""Avenue layout: Oia's real main street (Nikolaou Nomikou, OSM) laid along OUR hill road.

Each OSM building keeps its real position *relative to the street*: how far along it is (s) and how far to the
left/right of it (d). We slide that frame along the hill road instead of Oia's street, so the real street-side
buildings end up lining both sides of the road, in their real order and at their real distances.

Hard rules (checked against site_mask.json, exported from Unity: the hill's own road weights, the path walls/fences,
ground heights and the baked flight path):
  - nothing within ROAD_CLEAR m of the road, or on a wall / fence / lamp / sign;
  - nothing on the temple plateau or around the spawn point;
  - every roof stays below the flight corridor (flight height - corridorDown - margin);
  - buildings may touch (Oia's houses share walls) but not overlap by more than OVERLAP of their area.
A building that fails is slid outward (away from the road) up to MAX_PUSH m, then made single-storey (flight), then
dropped. Everything that happened is counted in the report.

Pure Python: imported by blender/oia_village.py, or run alone to print stats and draw avenue_plan.png.
"""
import json, math, os, random

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.abspath(os.path.join(HERE, '..', '..'))
OSM = os.path.join(HERE, 'osm', 'oia_local.json')
SITE = os.path.join(HERE, 'site_mask.json')
DESIGN = os.path.join(PROJ, 'Assets', 'Landscape', 'hill_design.json')

ROAD_CLEAR = 2.5          # m kept free beside the road (the user's rule: nothing on the road; 2 m + half a cell)
DRESS_CLEAR = 1.0         # m around walls / fences / lamps / signposts
MAX_D = 26.0              # only buildings within this distance of Oia's main street (a tight street, not a sprawl)
MAX_PUSH = 9.0            # m a building may slide outward to reach the building line
MAST_TOP = 5.5             # m: where the string lights hang on a lamp post
FURN = 3.2                # m of pavement between the kept-clear band and the house fronts: lamps, cafes, planters
OVERLAP = 0.2
TEMPLE_Z = 50.0           # keep the last stretch below the temple open: the reveal
SPAWN = (2.0, 214.0, 16.0)
FLOOR = 3.0
FLIGHT_MARGIN = 1.5


# ---------- geometry ---------------------------------------------------------------------------------------------
def catmull_resample(xs, zs, step=0.5):                  # same curve as HillBuilder.Path()
    w = list(zip(xs, zs)); dense = []
    for i in range(len(w) - 1):
        p0, p1, p2, p3 = w[max(i - 1, 0)], w[i], w[i + 1], w[min(i + 2, len(w) - 1)]
        for s in range(40):
            t = s / 40; t2 = t * t; t3 = t2 * t
            dense.append(tuple(0.5 * (2 * p1[k] + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t2
                                      + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t3) for k in range(2)))
    dense.append(w[-1])
    return resample(dense, step)


def resample(pts, step):
    out = [pts[0]]; acc = 0.0
    for a, b in zip(pts, pts[1:]):
        seg = math.dist(a, b); pos = 0.0
        while acc + seg - pos >= step:
            pos += step - acc; acc = 0.0; t = pos / seg
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        acc += seg - pos
    return out


class Line:
    """Polyline sampled every `step` m: point, tangent and left normal by arc length; projection of a point."""
    def __init__(self, pts, step=0.5):
        self.p = resample(pts, step); self.step = step; self.L = (len(self.p) - 1) * step

    def at(self, s):
        s = min(max(s, 0.0), self.L); i = min(int(s / self.step), len(self.p) - 2); t = s / self.step - i
        a, b = self.p[i], self.p[i + 1]
        tx, tz = b[0] - a[0], b[1] - a[1]; n = math.hypot(tx, tz) or 1.0
        return (a[0] + tx * t, a[1] + tz * t), (tx / n, tz / n)

    def project(self, q):                                # -> (s, signed d: + = left of travel)
        best = None
        for i in range(len(self.p) - 1):
            a, b = self.p[i], self.p[i + 1]
            ab = (b[0] - a[0], b[1] - a[1]); l2 = ab[0] ** 2 + ab[1] ** 2 or 1e-9
            t = max(0.0, min(1.0, ((q[0] - a[0]) * ab[0] + (q[1] - a[1]) * ab[1]) / l2))
            c = (a[0] + ab[0] * t, a[1] + ab[1] * t); dd = math.dist(q, c)
            if best is None or dd < best[0]:
                side = 1 if ab[0] * (q[1] - a[1]) - ab[1] * (q[0] - a[0]) > 0 else -1
                best = (dd, (i + t) * self.step, side * dd)
        return best[1], best[2]


def point_in_poly(x, z, poly):
    c = False
    for i in range(len(poly)):
        (ax, az), (bx, bz) = poly[i - 1], poly[i]
        if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax: c = not c
    return c


# ---------- site ---------------------------------------------------------------------------------------------------
class Site:
    def __init__(self, path=SITE):
        d = json.load(open(path))
        self.x0, self.z0, self.w, self.h = d['x0'], d['z0'], d['w'], d['h']
        self.code = d['code']; self.y = d['y']; self.flight = d['flight']; self.corr = d['corridor']
        self.road_mix = d['road_mix']
        dense = []                                        # the export keeps every 4th flight point: densify to ~0.5 m
        for a, c in zip(self.flight, self.flight[1:]):
            n = max(1, int(math.dist(a, c) / 0.5))
            dense += [[a[k] + (c[k] - a[k]) * t / n for k in range(3)] for t in range(n)]
        self.flight = dense + [self.flight[-1]]
        W, H = self.w, self.h
        self.block = bytearray(W * H)                    # 1 road+clearance, 2 dressing+clearance, 3 off the hill
        def dilate(src_code, r, val):
            R = int(math.ceil(r))
            for k in range(H):
                for i in range(W):
                    if self.code[k * W + i] != src_code: continue
                    for b in range(-R, R + 1):
                        for a in range(-R, R + 1):
                            if a * a + b * b <= r * r + 0.5 and 0 <= i + a < W and 0 <= k + b < H and not self.block[(k + b) * W + i + a]:
                                self.block[(k + b) * W + i + a] = val
        dilate('1', ROAD_CLEAR, 1); dilate('3', DRESS_CLEAR, 2)
        for j, c in enumerate(self.code):
            if c == '4': self.block[j] = 3
        props_block = self.block
        self.block = bytearray(W * H)                    # the building line: road + clear band + pavement
        dilate('1', ROAD_CLEAR + FURN, 1); dilate('3', DRESS_CLEAR, 2)
        for j, c in enumerate(self.code):
            if c == '4': self.block[j] = 3
        self.hblock, self.block = self.block, props_block

    def cell(self, x, z):
        i, k = int(math.floor(x - self.x0)), int(math.floor(z - self.z0))
        return k * self.w + i if 0 <= i < self.w and 0 <= k < self.h else None

    def blocked(self, x, z):                             # props, gate piers: road + 2.5 m, walls, off-hill
        j = self.cell(x, z); return 3 if j is None else self.block[j]

    def hblocked(self, x, z):                            # houses: behind the building line
        j = self.cell(x, z); return 3 if j is None else self.hblock[j]

    def ground(self, x, z):
        j = self.cell(x, z); return None if j is None or self.code[j] == '4' else self.y[j]

    def flight_ceiling(self, x, z):                      # lowest flight height whose corridor covers (x, z)
        side, down = self.corr[0] + 2.0, self.corr[1]
        ys = [p[1] for p in self.flight if math.hypot(p[0] - x, p[2] - z) <= side]
        return min(ys) - down - FLIGHT_MARGIN if ys else None


def cells_of(poly):
    xs = [p[0] for p in poly]; zs = [p[1] for p in poly]; out = []
    for x in range(int(math.floor(min(xs))), int(math.ceil(max(xs))) + 1):
        for z in range(int(math.floor(min(zs))), int(math.ceil(max(zs))) + 1):
            if point_in_poly(x + 0.5, z + 0.5, poly): out.append((x, z))
    return out


def edge_samples(poly, step=0.7):
    out = []
    for i in range(len(poly)):
        (ax, az), (bx, bz) = poly[i - 1], poly[i]; n = max(1, int(math.dist((ax, az), (bx, bz)) / step))
        out += [(ax + (bx - ax) * t / n, az + (bz - az) * t / n) for t in range(n)]
    return out


# ---------- layout ---------------------------------------------------------------------------------------------------
def main_street(osm):
    ws = [w for w in osm['ways'] if w.get('name') == 'Νικολάου Νομικού']
    ws.sort(key=lambda w: -w['pts'][0][0])               # east end first
    pts = [tuple(q) for q in ws[0]['pts']]
    for w in ws[1:]: pts += [tuple(q) for q in w['pts'][1:]]
    return pts


def layout(site=None, verbose=False):
    site = site or Site(); osm = json.load(open(OSM)); design = json.load(open(DESIGN))
    road = Line(catmull_resample(design['path_x'], design['path_z']))   # temple (z 38) -> meadow (z 208)
    street = Line(main_street(osm))
    # usable stretch of road: off the temple plateau, short of the spawn
    s_vals = [k * road.step for k in range(len(road.p))]
    usable = [s for s in s_vals if TEMPLE_Z <= road.at(s)[0][1] <= SPAWN[1] - SPAWN[2]]
    s_lo, s_hi = min(usable), max(usable)
    gate = gate_spot(site, road, s_hi)
    RESERVED.clear(); RESERVED.update(gate['cells']); GATE_S[0] = gate['s']
    s_hi = gate['s'] - 5.0                                             # the town starts just inside the gate

    cand = []
    for b in osm['buildings']:
        s, d = street.project((b['cx'], b['cy']))
        if abs(d) <= MAX_D: cand.append((b, s, d))

    best = None
    for flip in (False, True):                           # which end of Oia's street goes up to the temple
        for mirror in (False, True):                     # which side of the road gets the caldera side
            for off in range(0, int(max(1, street.L - (s_hi - s_lo))) + 1, 6):
                res = place(site, road, street, cand, s_lo, s_hi, off, flip, mirror)
                score = len(res['houses']) * 10 + res['street_wall']
                if best is None or score > best[0]: best = (score, res, (off, flip, mirror))
    res = best[1]; res['mapping'] = dict(street_offset_m=best[2][0], flip=best[2][1], mirror=best[2][2],
                                         road_len=round(road.L, 1), usable=(round(s_lo, 1), round(s_hi, 1)),
                                         oia_street_len=round(street.L, 1), candidates=len(cand))
    res['ways'] = map_ways(site, road, street, osm, s_lo, s_hi, *best[2])
    res['real_street'] = len(res['houses'])
    fill(site, road, osm, s_lo, s_hi, res, {h['id'] for h in res['houses']})
    res['road'] = road.p
    res['gate'] = gate
    res['high_street'] = [road.at(k * 1.0)[0] for k in range(int(gate['s'] + 3) + 1)]   # temple stairs -> through the gate
    res['props'] = street_props(site, road, res, s_lo, gate['s'] - 3)
    res['festoons'] = festoons(site, road, res, s_lo, gate['s'] - 4)
    res['windmill'] = windmill_spot(site, road, res)
    res['road_mix'] = site.road_mix
    res['site'] = site
    if verbose:
        print('mapping', res['mapping']); print('report', res['report'])
    return res


def to_road(road, street, s_o, d, s_lo, off, flip):
    s_r = s_lo + ((street.L - s_o) if flip else s_o) - off
    return s_r


def place(site, road, street, cand, s_lo, s_hi, off, flip, mirror):
    occ = dict(RESERVED); houses = []
    rep = dict(placed=0, pushed=0, lowered=0, out_of_stretch=0, dropped_no_room=0, dropped_flight=0)
    street_wall = 0
    for b, s_o, d in sorted(cand, key=lambda c: -c[0]['area']):   # big buildings claim their spot first
        s_r = to_road(road, street, s_o, d, s_lo, off, flip)
        if not (s_lo <= s_r <= s_hi): rep['out_of_stretch'] += 1; continue
        d_r = -d if mirror else d
        (px, pz), (tx, tz) = road.at(s_r); nx, nz = -tz, tx            # left normal
        (_, _), (ux, uy) = street.at(s_o)
        if flip: ux, uy = -ux, -uy
        ang = math.atan2(tz, tx) - math.atan2(uy, ux)
        ca, sa = math.cos(ang), math.sin(ang)
        local = []
        for qx, qy in b['pts']:
            lx, ly = qx - b['cx'], qy - b['cy']
            if mirror:                                                 # reflect across the street tangent
                t = (ux, uy); dot = lx * t[0] + ly * t[1]
                lx, ly = 2 * dot * t[0] - lx, 2 * dot * t[1] - ly
            local.append((lx * ca - ly * sa, lx * sa + ly * ca))
        if mirror: local.reverse()
        a_l, _, _ = min_rect(local)                                    # square the facade up to the road
        road_a = math.atan2(tz, tx); diff = (road_a - a_l) % (math.pi / 2)
        turn = diff if diff < math.pi / 4 else diff - math.pi / 2
        ct, st = math.cos(turn), math.sin(turn)
        local = [(x * ct - z * st, x * st + z * ct) for x, z in local]
        side = 1 if d_r >= 0 else -1
        ok = None
        for push in [k * 0.25 for k in range(int(MAX_PUSH / 0.25) + 1)]:
            cx, cz = px + nx * (d_r + side * push), pz + nz * (d_r + side * push)
            poly = [(cx + x, cz + z) for x, z in local]
            cells = cells_of(poly)
            if not cells: break
            if any(site.hblocked(x + 0.5, z + 0.5) for x, z in cells) or any(site.hblocked(x, z) for x, z in edge_samples(poly)):
                continue
            over = sum(1 for c in cells if c in occ)
            if over > OVERLAP * len(cells): continue
            ok = (push, cx, cz, poly, cells); break
        if ok is None:
            rep['dropped_no_room'] += 1; continue
        push, cx, cz, poly, cells = ok
        front = min(abs(road.project(q)[1]) for q in poly[:: max(1, len(poly) // 6)] + [(cx, cz)]) < 9.0
        h = finish(site, road, b, cx, cz, poly, cells, occ, rep, front)
        if not h: continue
        h['filled'] = False; houses.append(h)
        if push > 0: rep['pushed'] += 1
        if front: street_wall += 1
    rep['street_wall'] = street_wall
    return dict(houses=houses, report=rep, street_wall=street_wall, occ=occ)


def map_ways(site, road, street, osm, s_lo, s_hi, off, flip, mirror):
    WIDTH = dict(pedestrian=3.6, footway=2.4, steps=2.0, path=1.8)
    out = []
    main_ids = {w['id'] for w in osm['ways'] if w.get('name') == 'Νικολάου Νομικού'}
    for w in osm['ways']:
        if w['kind'] not in WIDTH or w['id'] in main_ids: continue
        pts = resample([tuple(q) for q in w['pts']], 2.0) if len(w['pts']) > 1 else []
        run = []
        for q in pts:
            s_o, d = street.project(q)
            s_r = to_road(road, street, s_o, d, s_lo, off, flip)
            okq = abs(d) <= MAX_D + 4 and s_lo - 4 <= s_r <= s_hi + 4
            if okq:
                d_r = -d if mirror else d
                (px, pz), (tx, tz) = road.at(s_r)
                x, z = px - tz * d_r, pz + tx * d_r
                okq = site.blocked(x, z) in (0, 1)                     # lanes may run INTO the road, not over walls
            if okq: run.append((x, z))
            else:
                if len(run) >= 2: out.append(dict(kind=w['kind'], width=WIDTH[w['kind']], pts=run))
                run = []
        if len(run) >= 2: out.append(dict(kind=w['kind'], width=WIDTH[w['kind']], pts=run))
    return out


def windmill_spot(site, road, res):
    best = None
    for z in range(int(TEMPLE_Z), int(SPAWN[1] - SPAWN[2])):
        for x in range(-100, 90):
            if site.blocked(x, z): continue
            g = site.ground(x, z)
            if g is None: continue
            # clear 3.5 m all round, not in a house
            if any(site.blocked(x + a, z + b) or (int(math.floor(x + a)), int(math.floor(z + b))) in res['occ']
                   for a in (-3.5, 0, 3.5) for b in (-3.5, 0, 3.5)): continue
            c = site.flight_ceiling(x, z)
            if c is not None and g + 10.5 > c: continue
            dr = min(math.dist((x, z), p) for p in road.p[::6])
            if not 9 <= dr <= 22: continue
            score = g                                                  # highest free ground: a silhouette on the sky
            if best is None or score > best[0]: best = (score, (x, z))
    return best[1] if best else None


# ---------- high street: gate, pavement furniture, string lights ------------------------------------------------------
RESERVED = {}
GATE_S = [1e9]


def gate_spot(site, road, s_hi):
    """The entrance gate: as close to the meadow as possible, piers just outside the kept-clear band, roof under the
    flight corridor. Returns centre, direction, half-span and the cells it reserves."""
    best = None
    s = s_hi
    while s > s_hi - 40:
        (px, pz), (tx, tz) = road.at(s); nx, nz = -tz, tx
        for w in [3.0 + 0.25 * k for k in range(17)]:                 # half the clear opening
            piers = [(px + nx * sd * (w + 0.8), pz + nz * sd * (w + 0.8)) for sd in (1, -1)]
            ok = all(site.blocked(x + a, z + b) == 0 for x, z in piers for a in (-1.0, 0, 1.0) for b in (-1.0, 0, 1.0))
            if not ok: continue
            gys = [g for g in (site.ground(x, z) for x, z in piers) if g is not None]
            if len(gys) < 2: break
            base = max(gys) - 0.1 if max(gys) - min(gys) <= 3.9 else min(gys) + 3.9
            ceil = min([c for c in (site.flight_ceiling(x, z) for x, z in piers + [(px, pz)]) if c is not None], default=None)
            if ceil is not None and base + 9.6 > ceil: break
            best = dict(s=s, x=px, z=pz, tx=tx, tz=tz, half=w, base=round(base, 2))
            break
        if best: break
        s -= 0.5
    (px, pz), (tx, tz) = (best['x'], best['z']), (best['tx'], best['tz']); nx, nz = -tz, tx
    W = best['half'] + 1.6; cells = {}
    for a in [x * 0.5 for x in range(int(-W * 2) - 2, int(W * 2) + 3)]:
        for b in (-1.5, -1.0, -0.5, 0, 0.5, 1.0, 1.5):
            cells[(int(math.floor(px + nx * a + tx * b)), int(math.floor(pz + nz * a + tz * b)))] = 'gate'
    best['cells'] = cells
    return best


def street_props(site, road, res, s_lo, s_hi):
    """Pavement furniture on both sides, every 4 m: a lamp every 16 m (alternating sides), and between them cafe
    tables, planters with olive trees, flower planters, benches, amphorae and a few market stalls. Each sits in the
    pavement band (outside the kept-clear band, off the walls, not in a house); no room = nothing."""
    occ = res['occ']; rnd = random.Random(11); out = []
    R = dict(lamp_post=0.35, cafe_set=1.2, planter_tree=0.6, planter_flowers=0.55, bench=0.9, amphora=0.4, stall=1.3)
    def free(x, z, r):
        rr = r + 0.7                                                    # margin over the Unity re-check's grid
        for a, b in [(0, 0)] + [(rr * math.cos(t), rr * math.sin(t)) for t in [k * math.pi / 4 for k in range(8)]]:
            if site.blocked(x + a, z + b) or (int(math.floor(x + a)), int(math.floor(z + b))) in occ: return False
        return True
    s0 = 0.0; k = 0
    s = 4.0
    while s < s_hi:
        (px, pz), (tx, tz) = road.at(s); y = site.ground(px, pz)
        avenue = s < s_lo                                               # the open approach to the temple: formal pairs
        for side in (1, -1):
            nx, nz = -tz * side, tx * side
            if avenue:
                kind = 'lamp_post' if k % 2 == 0 else 'planter_tree'
            elif k % 3 == 0:
                kind = 'lamp_post'                                      # facing pairs: they carry the string lights
            else:
                r0 = rnd.random()
                kind = (None if r0 < 0.22 else 'cafe_set' if r0 < 0.42 else 'planter_tree' if r0 < 0.58 else
                        'planter_flowers' if r0 < 0.72 else 'bench' if r0 < 0.82 else 'amphora' if r0 < 0.9 else 'stall')
            if kind is None: continue
            for kd in ([kind] if kind in ('lamp_post', 'planter_tree') else [kind, 'planter_flowers']):
                r = R[kd]; spot = None
                for d in [1.5 + 0.25 * j for j in range(30)]:
                    x, z = px + nx * d, pz + nz * d
                    if site.blocked(x, z) == 0 and free(x, z, r):
                        spot = (x + nx * 0.15, z + nz * 0.15, d); break
                    if site.blocked(x, z) in (2, 3) or (int(math.floor(x)), int(math.floor(z))) in occ: break
                if spot and spot[2] <= 9.0:
                    ceil = site.flight_ceiling(spot[0], spot[1]); g = site.ground(spot[0], spot[1])
                    if g is None or (ceil is not None and g + 3.6 > ceil): break
                    yaw = math.atan2(-nz, -nx)                          # +Y of the prop faces the road
                    out.append(dict(kind=kd, x=spot[0], z=spot[1], y=g, face=(-nx, -nz), s=s, k=k, side=side, avenue=avenue))
                    for a in range(-1, 2):
                        for b in range(-1, 2): occ[(int(math.floor(spot[0] + a * r)), int(math.floor(spot[1] + b * r)))] = 'prop'
                    break
        k += 1
        s += 6.0 if avenue else 4.0
    return out


def festoons(site, road, res, s_lo, s_hi):
    """String lights across the street between each facing pair of lamp posts (their masts are 5.6 m tall). The
    lowest bulb stays at least 4.6 m above the road; spans in the flight corridor are skipped."""
    props = res['props']; out = []
    pairs = {}
    for i, p in enumerate(props):
        if p['kind'] == 'lamp_post' and not p['avenue']: pairs.setdefault(p['k'], {})[p['side']] = i
    for k, pr in sorted(pairs.items()):
        if 1 not in pr or -1 not in pr: continue
        a, b = props[pr[1]], props[pr[-1]]
        ya, yb = a['y'] + MAST_TOP, b['y'] + MAST_TOP
        mx, mz = (a['x'] + b['x']) / 2, (a['z'] + b['z']) / 2
        sag = 0.45 + 0.02 * math.dist((a['x'], a['z']), (b['x'], b['z']))
        g = max([v for v in (site.ground(a['x'] + (b['x'] - a['x']) * t / 10, a['z'] + (b['z'] - a['z']) * t / 10) for t in range(11)) if v is not None])
        top = max(ya, yb, g + 4.6 + sag)                                # level cable; the low-side mast is extended
        if top - min(ya, yb) > 3.5: continue
        ceil = min([c for c in (site.flight_ceiling(x, z) for x, z in ((a['x'], a['z']), (b['x'], b['z']), (mx, mz))) if c is not None], default=None)
        if ceil is not None and top + 0.3 > ceil: continue
        out.append(dict(a=pr[1], b=pr[-1], pa=(a['x'], a['z'], top), pb=(b['x'], b['z'], top), sag=sag,
                        ext_a=round(top - ya, 2), ext_b=round(top - yb, 2)))
    return out


# ---------- fill: other real Oia footprints, packed along both sides of the road ------------------------------------
def min_rect(pts):
    """(long-axis angle, long side, short side) of the minimum-area rectangle around a footprint."""
    best = None
    for i in range(len(pts)):
        (ax, az), (bx, bz) = pts[i - 1], pts[i]; L = math.dist((ax, az), (bx, bz))
        if L < 1e-6: continue
        ex, ez = (bx - ax) / L, (bz - az) / L
        us = [x * ex + z * ez for x, z in pts]; vs = [-x * ez + z * ex for x, z in pts]
        a, b = max(us) - min(us), max(vs) - min(vs)
        if best is None or a * b < best[0]: best = (a * b, math.atan2(ez, ex), a, b)
    _, ang, a, b = best
    return (ang, a, b) if a >= b else (ang + math.pi / 2, b, a)


def fill(site, road, osm, s_lo, s_hi, res, used):
    """Walk both sides of the road (front row, then a back row); at each step take the next real footprint,
    turn its long side parallel to the road, slide it out until it clears the road / walls / neighbours."""
    occ = res['occ']; rep = res['report']; rnd = random.Random(7)
    cat = [b for b in osm['buildings'] if b['id'] not in used and 22 <= b['area'] <= 190 and not
           (b['kind'] in ('church', 'chapel') or b.get('amenity') == 'place_of_worship')]
    rnd.shuffle(cat); ci = 0; rep['filled'] = 0
    for side in (1, -1):
        for row in (0, 1):
            s = s_lo + rnd.uniform(0, 3)
            while s < s_hi:
                b = cat[ci % len(cat)]; ci += 1
                loc = [(x - b['cx'], y - b['cy']) for x, y in b['pts']]
                ang, L, S = min_rect(loc)
                across = row == 1 and rnd.random() < 0.2                  # front row: long side on the building line
                along, deep = (S, L) if across else (L, S)
                sc = s + along / 2
                if sc > s_hi: break
                (px, pz), (tx, tz) = road.at(sc); nx, nz = -tz * side, tx * side
                rot = math.atan2(tz, tx) - ang + (math.pi / 2 if across else 0)
                ca, sa = math.cos(rot), math.sin(rot)
                shp = [(x * ca - z * sa, x * sa + z * ca) for x, z in loc]
                d0 = 2.0 + deep / 2 + (0 if row == 0 else deep + rnd.uniform(4, 7))
                placed = None
                for push in [k * 0.25 for k in range(int(MAX_PUSH / 0.25) + 1)]:
                    cx, cz = px + nx * (d0 + push), pz + nz * (d0 + push)
                    poly = [(cx + x, cz + z) for x, z in shp]; cells = cells_of(poly)
                    if not cells: break
                    if any(site.hblocked(x + 0.5, z + 0.5) for x, z in cells) or any(site.hblocked(x, z) for x, z in edge_samples(poly)): continue
                    if sum(1 for c in cells if c in occ) > 0.08 * len(cells): continue
                    placed = (cx, cz, poly, cells, push); break
                if placed is None:
                    s += 2.0; continue
                cx, cz, poly, cells, push = placed
                h = finish(site, road, b, cx, cz, poly, cells, occ, rep, front=(row == 0))
                if h: h['filled'] = True; res['houses'].append(h); rep['filled'] += 1
                gap = rnd.choice((0.0, 0.0, 0.4, 0.8, 1.5, 3.2))             # shared walls, slots, the odd alley
                s = sc + along / 2 + gap
    return res


def finish(site, road, b, cx, cz, poly, cells, occ, rep, front):
    church = b['kind'] in ('church', 'chapel') or b.get('amenity') == 'place_of_worship'
    rnd = random.Random(b['id']); area = b['area']
    levels = 1 if church else (1 if area < 45 else (2 if area > 125 else rnd.choice((1, 2))))
    if front and not church and area >= 40: levels = 2              # a continuous street wall along the road
    H = 13.5 if church else levels * FLOOR + 0.35 + (1.4 if levels == 1 else 0)
    gys = [g for g in (site.ground(x, z) for x, z in poly + [(cx, cz)]) if g is not None]
    if not gys or road.project((cx, cz))[0] > GATE_S[0] - 3.0: rep['dropped_no_room'] += 1; return None   # inside the gate only
    gmax, gmin = max(gys), min(gys); base = gmax - 0.1 if gmax - gmin <= 3.9 else gmin + 3.9
    ceil = min([c for c in (site.flight_ceiling(x, z) for x, z in poly + [(cx, cz)]) if c is not None], default=None)
    if ceil is not None and base + H > ceil:
        if levels == 2 and base + FLOOR + 1.75 <= ceil: levels = 1; rep['lowered'] += 1
        else: rep['dropped_flight'] += 1; return None
    for c in cells: occ[c] = b['id']
    rep['placed'] += 1
    (rx, rz), _ = road.at(road.project((cx, cz))[0])
    return dict(id=b['id'], kind=b['kind'], name=b.get('name'), amenity=b.get('amenity'), church=church,
                cx=cx, cz=cz, pts=poly, area=area, levels=levels, front=front, face=(rx - cx, rz - cz), base=round(base, 2))


if __name__ == '__main__':
    import time; t = time.time()
    r = layout(verbose=True)
    print(f"gate={ {k: (round(v, 1) if isinstance(v, float) else v) for k, v in r['gate'].items() if k != 'cells'} } props={len(r['props'])} festoons={len(r['festoons'])}")
    import collections; print(collections.Counter(p['kind'] for p in r['props']))
    print(f"houses={len(r['houses'])} ways={len(r['ways'])} windmill={r['windmill']} ({time.time() - t:.1f}s)")
    try:
        from PIL import Image, ImageDraw
        s = Site(); S = 4; im = Image.new('RGB', (s.w * S, s.h * S), (60, 110, 50)); dr = ImageDraw.Draw(im)
        col = {1: (205, 170, 110), 2: (120, 120, 120), 3: (30, 60, 30)}
        for k in range(s.h):
            for i in range(s.w):
                c = s.code[k * s.w + i]; v = s.block[k * s.w + i]
                if c == '1': dr.rectangle([i * S, (s.h - 1 - k) * S, i * S + S - 1, (s.h - 1 - k) * S + S - 1], fill=(225, 195, 130))
                elif v: dr.rectangle([i * S, (s.h - 1 - k) * S, i * S + S - 1, (s.h - 1 - k) * S + S - 1], fill=col[v])
        P = lambda x, z: ((x - s.x0) * S, (s.h - (z - s.z0)) * S)
        for w in r['ways']: dr.line([P(*q) for q in w['pts']], fill=(240, 240, 240), width=int(w['width'] * S))
        fl = [P(p[0], p[2]) for p in s.flight]; dr.line(fl, fill=(80, 160, 255), width=2)
        for h in r['houses']:
            dr.polygon([P(*q) for q in h['pts']], fill=((250, 245, 230) if h['levels'] == 2 else (220, 210, 190)) if h['filled'] else (240, 120, 90),
                       outline=(40, 40, 40))
        for pr in r['props']:
            x, z = P(pr['x'], pr['z']); c = dict(lamp_post=(250, 220, 60), cafe_set=(200, 60, 160)).get(pr['kind'], (60, 160, 230))
            dr.ellipse([x - 4, z - 4, x + 4, z + 4], fill=c)
        for f in r['festoons']: dr.line([P(*f['pa'][:2]), P(*f['pb'][:2])], fill=(255, 240, 120), width=2)
        g = r['gate']; nx, nz = -g['tz'], g['tx']; W = g['half'] + 1.6
        dr.line([P(g['x'] + nx * W, g['z'] + nz * W), P(g['x'] - nx * W, g['z'] - nz * W)], fill=(255, 40, 40), width=8)
        if r['windmill']: x, z = P(*r['windmill']); dr.ellipse([x - 10, z - 10, x + 10, z + 10], fill=(200, 60, 60))
        im.save(os.path.join(HERE, 'avenue_plan.png')); print('wrote avenue_plan.png')
    except ImportError:
        pass
