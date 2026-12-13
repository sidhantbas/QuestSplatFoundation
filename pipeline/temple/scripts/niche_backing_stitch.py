import numpy as np, sys
from PIL import Image
from scipy import ndimage
S = sys.argv[1]; out = sys.argv[2]
R, cx, cz, yc = 8.19, 0.05, 6.5, 3.9
vfov, hhalf, N = 38.0, 1.5, 90
TW, TH = 4096, 1024
th = np.radians(np.linspace(-90, 90, TW, endpoint=False) + 180 / TW / 2)
ys = np.linspace(6.6, 1.2, TH)                          # row 0 = top
strips = [np.asarray(Image.open(f'{S}/strip_{k:02d}.png').convert('RGB')).astype(np.float32) for k in range(N)]
Hs, Ws = strips[0].shape[:2]
tanV = np.tan(np.radians(vfov / 2)); tanH = tanV * Ws / Hs
tex = np.zeros((TH, TW, 3), np.float32)
TH_, YY = np.meshgrid(th, ys)
px = cx + R * np.sin(TH_); pz = cz - R * np.cos(TH_)
k = np.clip(((np.degrees(TH_) + 90) // (180 / N)).astype(int), 0, N - 1)
for kk in range(N):
    m = k == kk
    phi = np.radians(-90 + 180 / N * (kk + 0.5))
    f = np.array([np.sin(phi), 0, -np.cos(phi)]); r = np.array([f[2], 0, -f[0]])   # Unity right = (f.z, 0, -f.x)
    dx, dy, dz = px[m] - cx, YY[m] - yc, pz[m] - cz
    zc = dx * f[0] + dz * f[2]; xc = dx * r[0] + dz * r[2]
    u = 0.5 + xc / (zc * 2 * tanH); v = 0.5 + dy / (zc * 2 * tanV)
    col = np.clip(u * Ws - 0.5, 0, Ws - 1); row = np.clip((1 - v) * Hs - 0.5, 0, Hs - 1)
    img = strips[kk]
    c0, r0 = np.floor(col).astype(int), np.floor(row).astype(int); c1, r1 = np.minimum(c0 + 1, Ws - 1), np.minimum(r0 + 1, Hs - 1)
    fc, fr = (col - c0)[:, None], (row - r0)[:, None]
    tex[m] = (img[r0, c0] * (1 - fc) * (1 - fr) + img[r0, c1] * fc * (1 - fr) + img[r1, c0] * (1 - fc) * fr + img[r1, c1] * fc * fr)
# holes: magenta-ish background
hole = (tex[..., 0] > 200) & (tex[..., 1] < 80) & (tex[..., 2] > 200)
hole = ndimage.binary_dilation(hole, iterations=2)
print('hole fraction %.4f' % hole.mean())
idx = ndimage.distance_transform_edt(hole, return_distances=False, return_indices=True)
tex = tex[tuple(idx)]
Image.fromarray(np.clip(tex, 0, 255).astype(np.uint8)).save(out)
Image.fromarray(np.clip(tex, 0, 255).astype(np.uint8)).resize((2048, 512)).save(S + '/../backing_preview.jpg')
