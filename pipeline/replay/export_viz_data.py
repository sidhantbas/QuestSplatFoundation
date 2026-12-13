#!/usr/bin/env python3 -I
"""Export the real pipeline data as compact JS data files for the film's Three.js scenes.

Reproducible: deterministic sampling (seeded), inputs are the stored COLMAP model and the
cleaning-stage PLYs. Output: <out>/colmap.js, <out>/cleaning.js, <out>/training.js, <out>/stats.json

usage: python3 -I export_viz_data.py <out_dir>
"""
import base64, glob, json, os, re, sys
import numpy as np

HOME = os.path.expanduser("~")
T = os.environ.get("SPLAT_DATA", f"{HOME}/SplatData/temple")
W = os.environ.get("REPLAY_DIR", f"{HOME}/SplatData/temple_replay")
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(42)
stats = {}

def b64(a): return base64.b64encode(np.ascontiguousarray(a).tobytes()).decode()

def qvec2rot(q):
    w, x, y, z = q
    return np.array([[1-2*y*y-2*z*z, 2*x*y-2*w*z, 2*x*z+2*w*y],
                     [2*x*y+2*w*z, 1-2*x*x-2*z*z, 2*y*z-2*w*x],
                     [2*x*z-2*w*y, 2*y*z+2*w*x, 1-2*x*x-2*y*y]])

# ---------------------------------------------------------------- COLMAP model
M = f"{T}/03_colmap/sparse_with_colonnade_txt/0"
cams = []  # (name, id, centre, forward, up)
lines = [l for l in open(f"{M}/images.txt") if not l.startswith("#")]
for i in range(0, len(lines), 2):
    p = lines[i].split()
    if len(p) < 10: continue
    iid = int(p[0]); q = np.array(list(map(float, p[1:5]))); t = np.array(list(map(float, p[5:8])))
    R = qvec2rot(q); C = -R.T @ t
    cams.append((p[9], iid, C, R.T @ np.array([0, 0, 1.0]), R.T @ np.array([0, -1.0, 0])))
# capture order = frame name order (raw_NNNN = time in the walk, col_NNNN = the colonnade pass at 3:00)
def order_key(n):
    m = re.match(r"(raw|col)_(\d+)", n); k = int(m.group(2))
    return k * 0.6 if m.group(1) == "raw" else k * 0.1  # both to seconds into the video
cams.sort(key=lambda c: order_key(c[0]))
rank = {c[1]: i for i, c in enumerate(cams)}
C = np.array([c[2] for c in cams]); F = np.array([c[3] for c in cams]); U = np.array([c[4] for c in cams])

pts, cols, first, errs = [], [], [], []
for l in open(f"{M}/points3D.txt"):
    if l.startswith("#"): continue
    p = l.split()
    xyz = list(map(float, p[1:4])); rgb = list(map(int, p[4:7])); err = float(p[7])
    track = list(map(int, p[8::2]))
    if not track: continue
    pts.append(xyz); cols.append(rgb); errs.append(err)
    first.append(min(rank.get(i, 10**6) for i in track))
pts = np.array(pts); cols = np.array(cols, np.uint8); first = np.array(first); errs = np.array(errs)
stats["colmap"] = {"images": len(cams), "points": int(len(pts)), "mean_reproj_px": round(float(errs.mean()), 3)}

# frame: up = average camera "up" (handheld video is mostly upright); centre = median point
up0 = U.mean(0); up0 /= np.linalg.norm(up0)
# the walk is at roughly constant height, so the camera centres lie near a horizontal plane:
# its normal (smallest principal axis) is "up"; the cameras' mean up vector picks the sign
_, _, Vt = np.linalg.svd(C - C.mean(0)); up = Vt[2] * np.sign(Vt[2] @ up0)
print("up tilt vs camera-up mean: %.1f deg" % np.degrees(np.arccos(np.clip(up @ up0, -1, 1))))
centre = np.median(pts, axis=0)
fwd0 = np.cross(up, [1, 0, 0]); fwd0 /= np.linalg.norm(fwd0); right0 = np.cross(fwd0, up)
Rw = np.stack([right0, up, fwd0])               # world -> film axes (x right, y up, z)
def tf(v): return (Rw @ (v - centre).T).T
P = tf(pts); Cc = tf(C); Fc = (Rw @ F.T).T; Uc = (Rw @ U.T).T
r = np.linalg.norm(P, axis=1); keep = r < np.percentile(r, 97)
P, cols, first = P[keep], cols[keep], first[keep]
s = 1.0 / np.percentile(np.linalg.norm(P, axis=1), 90) * 6.0   # scene radius ~6 units
P *= s; Cc *= s
n = min(len(P), 70000); idx = rng.choice(len(P), n, replace=False); idx.sort()
P, cols, first = P[idx], cols[idx], first[idx]
open(f"{OUT}/colmap.js", "w").write(
    "window.COLMAP=" + json.dumps({
        "nCams": len(cams), "nPts": int(n), "totalPts": stats["colmap"]["points"],
        "cams": b64(np.hstack([Cc, Fc, Uc]).astype(np.float32)),
        "names": [c[0] for c in cams],
        "pts": b64(P.astype(np.float32)), "cols": b64(cols), "first": b64(first.astype(np.uint16)),
        "reproj": stats["colmap"]["mean_reproj_px"]}) + ";")
print("colmap", stats["colmap"], "exported", n)

# ---------------------------------------------------------------- PLY reader
def read_ply(path, fields=("x", "y", "z", "f_dc_0", "f_dc_1", "f_dc_2", "opacity", "scale_0", "scale_1", "scale_2")):
    with open(path, "rb") as f:
        head = b""
        while not head.endswith(b"end_header\n"):
            head += f.readline()
        h = head.decode("latin1").splitlines()
        nv = int(next(l.split()[2] for l in h if l.startswith("element vertex")))
        props = [l.split()[2] for l in h if l.startswith("property float")]
        dt = np.dtype([(p, "<f4") for p in props])
        arr = np.fromfile(f, dtype=dt, count=nv)
    return {k: arr[k] for k in fields if k in arr.dtype.names}, nv, [l for l in h if l.startswith("comment")]

SH0 = 0.28209479177387814
def colour(d): return np.clip(0.5 + SH0 * np.stack([d["f_dc_0"], d["f_dc_1"], d["f_dc_2"]], 1), 0, 1)
def alpha(d): return 1 / (1 + np.exp(-d["opacity"]))

# ---------------------------------------------------------------- cleaning stages
stages = [("v01_crop", "Crop to the site"), ("v02_opacity", "Drop near-invisible splats"),
          ("v04_needles", "Remove needle artefacts"), ("v06_croptop", "Trim the sky"),
          ("v08b_region", "Cut to the building + ground")]
data = {}
for key, label in stages:
    d, nv, com = read_ply(f"{T}/05_cleaned/temple_{key}.ply")
    data[key] = (d, nv)
    print(key, nv, com[:1])
base, nbase = data["v01_crop"]
xyz0 = np.stack([base["x"], base["y"], base["z"]], 1)
# membership of every base splat in each later stage (positions are copied bit-for-bit by the cleaning scripts)
def keyset(d): return set(np.stack([d["x"], d["y"], d["z"]], 1).view("V12").ravel().tolist())
k0 = xyz0.view("V12").ravel()
alive = np.zeros((nbase, len(stages)), bool)
for j, (key, _) in enumerate(stages):
    ks = keyset(data[key][0]); alive[:, j] = np.fromiter((k in ks for k in k0.tolist()), bool, nbase)
# sample: prefer visible splats so the picture reads, but keep the junk that gets cleaned
a0 = alpha(base); wts = 0.25 + a0; wts /= wts.sum()
n = min(nbase, 160000); idx = rng.choice(nbase, n, replace=False, p=wts); idx.sort()
# frame: same up axis as COLMAP (the splat lives in COLMAP's world frame)
Pc = tf(xyz0[idx]) * s
death = np.full(n, len(stages), np.uint8)               # first stage index where the splat is gone
for j in range(len(stages)):
    gone = ~alive[idx, j] & (death == len(stages)); death[gone] = j
col = (colour(base)[idx] * 255).astype(np.uint8)
sc = np.exp(np.stack([base["scale_0"], base["scale_1"], base["scale_2"]], 1)[idx]).max(1) * s
open(f"{OUT}/cleaning.js", "w").write("window.CLEAN=" + json.dumps({
    "n": int(n), "stages": [{"key": k, "label": l, "count": int(data[k][1])} for k, l in stages],
    "pts": b64(Pc.astype(np.float32)), "cols": b64(col), "death": b64(death),
    "size": b64((np.clip(sc, 0, 0.2) / 0.2 * 255).astype(np.uint8)), "sizeMax": 0.2, "alpha": b64((a0[idx] * 255).astype(np.uint8))}) + ";")
stats["cleaning"] = {k: int(data[k][1]) for k, _ in stages}
print("cleaning", stats["cleaning"])

# ---------------------------------------------------------------- training replay (Brush exports)
ex = sorted(glob.glob(f"{W}/brush_exports/step_*.ply"), key=lambda p: int(re.findall(r"\d+", os.path.basename(p))[0]))
steps = []
for pth in ex:
    it = int(re.findall(r"\d+", os.path.basename(pth))[0])
    d, nv, _ = read_ply(pth)
    xyz = np.stack([d["x"], d["y"], d["z"]], 1)
    a = alpha(d); w = (0.15 + a) * (np.linalg.norm(tf(xyz) * s, axis=1) < 9.0); w /= w.sum()
    m = min(int((w > 0).sum()), 60000); ii = rng.choice(nv, m, replace=False, p=w)
    steps.append({"step": it, "count": int(nv), "pts": b64((tf(xyz[ii]) * s).astype(np.float32)),
                  "cols": b64((colour(d)[ii] * 255).astype(np.uint8)),
                  "size": b64((np.clip(np.exp(np.stack([d["scale_0"], d["scale_1"], d["scale_2"]], 1)[ii]).max(1) * s, 0, 0.3) / 0.3 * 255).astype(np.uint8)), "alpha": b64((alpha(d)[ii] * 255).astype(np.uint8))})
if steps:
    open(f"{OUT}/training.js", "w").write("window.TRAIN=" + json.dumps({"steps": steps}) + ";")
    stats["training"] = [(st["step"], st["count"]) for st in steps]
    print("training", stats["training"])
json.dump(stats, open(f"{OUT}/stats.json", "w"), indent=1)
