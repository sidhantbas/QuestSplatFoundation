"""Run:  python3 -I pipeline/village/osm_to_local.py
Turns the raw OpenStreetMap download (osm/oia_raw.json, Overpass JSON, data (c) OpenStreetMap contributors, ODbL)
into local metres around the church of Panagia Akathistou Ymnou, Oia, Santorini, and draws osm/oia_map.png.

Local frame: x = east (m), y = north (m), origin = the church's centroid. Output osm/oia_local.json:
  buildings: [{id, kind, name, levels, pts:[[x,y],...] (counter-clockwise, not closed), area, cx, cy}]
  ways:      [{id, kind, name, pts:[[x,y],...]}]   (footway, steps, pedestrian, service, ...)
Evidence status for the report: footprints and street lines = OBSERVED (survey data); heights, roofs, colours = DESIGNED."""
import json, math, os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
RAW, OUT, PNG = (os.path.join(HERE, 'osm', f) for f in ('oia_raw.json', 'oia_local.json', 'oia_map.png'))
CHURCH = 'Ιερός Ναός Παναγίας του Ακάθιστου Ύμνου'

d = json.load(open(RAW))
E = d['elements']
N = {e['id']: (e['lat'], e['lon']) for e in E if e['type'] == 'node' and 'lat' in e}
ways = [e for e in E if e['type'] == 'way' and 'tags' in e]

church = next(e for e in ways if e['tags'].get('name') == CHURCH)
lat0 = sum(N[n][0] for n in church['nodes'][:-1]) / (len(church['nodes']) - 1)
lon0 = sum(N[n][1] for n in church['nodes'][:-1]) / (len(church['nodes']) - 1)
KX, KY = 111320 * math.cos(math.radians(lat0)), 110574


def xy(n):
    la, lo = N[n]
    return [round((lo - lon0) * KX, 3), round((la - lat0) * KY, 3)]


def signed_area(p):
    return sum(p[i - 1][0] * p[i][1] - p[i][0] * p[i - 1][1] for i in range(len(p))) / 2


out = dict(origin=dict(lat=lat0, lon=lon0, name=CHURCH), source='OpenStreetMap contributors (ODbL)',
           osm_timestamp=d.get('osm3s', {}).get('timestamp_osm_base'), buildings=[], ways=[])
for e in ways:
    t = e['tags']
    pts = [xy(n) for n in e['nodes'] if n in N]
    if 'building' in t:
        if pts[0] == pts[-1]:
            pts = pts[:-1]
        a = signed_area(pts)
        if a < 0:
            pts.reverse()
        if abs(a) < 6:
            continue
        cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
        out['buildings'].append(dict(id=e['id'], kind=t['building'], name=t.get('name'),
                                     amenity=t.get('amenity'), levels=t.get('building:levels'),
                                     pts=pts, area=round(abs(a), 1), cx=round(cx, 2), cy=round(cy, 2)))
    elif 'highway' in t:
        out['ways'].append(dict(id=e['id'], kind=t['highway'], name=t.get('name'), pts=pts))
json.dump(out, open(OUT, 'w'), ensure_ascii=False, indent=0)

# ---- map picture: 1 px = 0.5 m, north up, 20 m grid, church in blue
xs = [p[0] for b in out['buildings'] for p in b['pts']]; ys = [p[1] for b in out['buildings'] for p in b['pts']]
x0, x1, y0, y1 = min(xs) - 10, max(xs) + 10, min(ys) - 10, max(ys) + 10
S = 2.0
W, H = int((x1 - x0) * S), int((y1 - y0) * S)
img = Image.new('RGB', (W, H), (238, 232, 220)); g = ImageDraw.Draw(img)
P = lambda p: ((p[0] - x0) * S, (y1 - p[1]) * S)
for gx in range(int(x0 // 20) * 20, int(x1) + 20, 20):
    g.line([P((gx, y0)), P((gx, y1))], fill=(225, 218, 205)); g.text(P((gx + 1, y1 - 2)), f'{gx}', fill=(150, 140, 120))
for gy in range(int(y0 // 20) * 20, int(y1) + 20, 20):
    g.line([P((x0, gy)), P((x1, gy))], fill=(225, 218, 205)); g.text(P((x0 + 1, gy + 4)), f'{gy}', fill=(150, 140, 120))
COLW = dict(footway=(200, 120, 60), steps=(170, 60, 40), pedestrian=(220, 90, 40), service=(160, 160, 160),
            residential=(130, 130, 130), tertiary=(100, 100, 100))
for w in out['ways']:
    g.line([P(p) for p in w['pts']], fill=COLW.get(w['kind'], (180, 180, 180)), width=3 if w['kind'] == 'pedestrian' else 2)
for b in out['buildings']:
    church_b = b['kind'] in ('church', 'chapel') or b['amenity'] == 'place_of_worship'
    g.polygon([P(p) for p in b['pts']], fill=(70, 120, 200) if church_b else (255, 255, 255), outline=(90, 80, 70))
g.text(P((2, -4)), 'church (origin)', fill=(30, 60, 140))
g.text((6, H - 16), 'Oia, Santorini | data (c) OpenStreetMap contributors | 1 px = 0.5 m, grid 20 m, north up', fill=(60, 50, 40))
img.save(PNG)
print(f"{len(out['buildings'])} buildings, {len(out['ways'])} ways -> {OUT}\nmap {W}x{H} px -> {PNG}  extent x {x0:.0f}..{x1:.0f} y {y0:.0f}..{y1:.0f}")
