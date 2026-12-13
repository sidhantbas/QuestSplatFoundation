# Recolour the DJ body's shirt and trousers into NPC variants (keeps skin, face, hair, lanyard, shoes).
#   python tools/npc_recolor.py regions.npz basecolor.jpg outdir
# A pixel is recoloured when it lies in a shirt / pants UV triangle AND is dark, low-saturation fabric. The new colour
# keeps the original shading (fabric folds) by scaling the target colour with the pixel's relative brightness.
import sys, json, numpy as np
from PIL import Image, ImageDraw, ImageFilter
reg = np.load(sys.argv[1]); src = Image.open(sys.argv[2]).convert('RGB'); out = sys.argv[3]
W, H = src.size; img = np.asarray(src).astype(np.float32) / 255
masks = {}
for lab in (1, 2):
    m = Image.new('L', (W, H), 0); d = ImageDraw.Draw(m)
    for tri, l in zip(reg['tris'], reg['lab']):
        if l == lab: d.polygon([(u * W, (1 - v) * H) for u, v in tri], fill=255)
    masks[lab] = np.asarray(m.filter(ImageFilter.MaxFilter(5))) > 0           # grow 2 px over UV seams
mx, mn = img.max(2), img.min(2); sat = (mx - mn) / np.maximum(mx, 1e-4); lum = img @ np.array([0.299, 0.587, 0.114])
fabric = (lum < 0.42) & (sat < 0.28) & (mx > 0.03)                            # dark grey cloth; not black padding
variants = [  # name, shirt, pants (sRGB 0-1)
    ('pink', (1.00, 0.18, 0.55), (0.10, 0.10, 0.12)), ('yellow', (1.00, 0.85, 0.10), (0.22, 0.33, 0.55)),
    ('teal', (0.05, 0.75, 0.72), (0.85, 0.84, 0.80)), ('orange', (1.00, 0.45, 0.08), (0.12, 0.16, 0.30)),
    ('white', (0.93, 0.93, 0.92), (0.10, 0.10, 0.11)), ('purple', (0.55, 0.22, 0.95), (0.62, 0.55, 0.40)),
    ('lime', (0.55, 0.95, 0.15), (0.25, 0.25, 0.27)), ('red', (0.92, 0.10, 0.12), (0.25, 0.38, 0.62))]
rep = {}
for lab in (1, 2):
    sel = masks[lab] & fabric; rep[lab] = float(np.median(lum[sel])); print('region', lab, 'fabric px', int(sel.sum()), 'median lum', round(rep[lab], 3))
for name, shirt, pants in variants:
    o = img.copy()
    for lab, col in ((1, shirt), (2, pants)):
        sel = masks[lab] & fabric
        shade = np.clip(lum[sel] / rep[lab], 0.35, 1.7)[:, None]
        o[sel] = np.clip(np.array(col)[None, :] * (0.25 + 0.75 * shade), 0, 1)
    Image.fromarray((o * 255).astype(np.uint8)).save(f'{out}/npc_{name}_basecolor.jpg', quality=90)
json.dump([v[0] for v in variants], open(f'{out}/variants.json', 'w'))
print('wrote', len(variants), 'variants to', out)
