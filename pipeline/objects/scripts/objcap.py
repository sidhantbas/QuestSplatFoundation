#!/usr/bin/env python3
"""objcap: images or a phone video of an object -> clean object splat + coloured mesh + Quest-size splat.

  python objcap.py --video clip.mp4 --out runs/NAME [--point 0.5 0.5] [--steps 15000] [--fps 3]
  python objcap.py --images DIR --out runs/NAME [--sparse COLMAP_DIR]

Steps (each skipped if its output already exists, so a run can be resumed or re-run from any step):
  1 frames   video -> frames at --fps, the sharpest frame of every 3 kept (Laplacian variance)
  2 cameras  COLMAP: SIFT features, exhaustive matching (sequential for > 300 frames), mapper, undistorter (PINHOLE);
             skipped with --sparse (camera model already solved)
  3 masks    Apple Vision subject segmentation (tools/subject_masks), the subject under --point (default centre)
  4 dataset  photo + mask -> RGBA PNG (mask eroded 1 px, feathered 1 px) + COLMAP model (scripts/make_rgba_dataset.py)
  5 splat    Brush, transparent mode, --steps, held out every 8th frame -> splat/<name>.ply
  6 mesh     TSDF fusion of splat renders + marching cubes -> mesh/<name>_mesh.ply + .obj (scripts/splat_to_mesh.py)
  7 quest    a second Brush training on the same data capped at --quest-splats splats, so the optimiser picks the
             best splats for that budget (realism-aware, unlike pruning) -> splat/<name>_quest_<steps>.ply
  8 realism  held-out photo comparison of the full and Quest splats (PSNR, SSIM, silhouette IoU) -> realism.json/.jpg
The splat is the visual asset; the mesh is a helper (collision, physics, shadows), never the thing you look at.
"""
import argparse
import shutil
import subprocess
import sys
import time
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
PY = sys.executable
BRUSH = Path("/Users/sid/SplatData/temple/tools/brush-v0.3.0/brush-app-aarch64-apple-darwin/brush_app")
LOG = None


def run(cmd, **kw):
    t = time.time()
    print("  $ " + " ".join(str(c) for c in cmd), file=LOG, flush=True)
    r = subprocess.run([str(c) for c in cmd], stdout=LOG, stderr=subprocess.STDOUT, **kw)
    if r.returncode:
        raise SystemExit("step failed (%s): see %s" % (cmd[0], LOG.name))
    return time.time() - t


def step(name, done, fn, times):
    if done():
        print("[%s] done already, skipping" % name)
        return
    print("[%s] ..." % name, flush=True)
    t = time.time()
    fn()
    times[name] = round(time.time() - t, 1)
    print("[%s] %.0f s" % (name, times[name]), flush=True)


def frames_from_video(video, out, fps):
    tmp = out.parent / "frames_all"
    tmp.mkdir(parents=True, exist_ok=True)
    run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", video, "-an", "-vf",
         "fps=%s,scale='min(1920,iw)':-2:flags=lanczos" % fps, "-q:v", "2", tmp / "f_%05d.jpg"])
    from PIL import Image
    from scipy import ndimage
    files = sorted(tmp.glob("*.jpg"))
    sharp = []
    for f in files:
        g = np.asarray(Image.open(f).convert("L").resize((480, 270)), np.float32)
        sharp.append(ndimage.laplace(g).var())
    out.mkdir(parents=True, exist_ok=True)
    for i in range(0, len(files), 3):
        j = i + int(np.argmax(sharp[i:i + 3]))
        shutil.copy(files[j], out / files[j].name)
    shutil.rmtree(tmp)


def colmap(images, work):
    db, sp = work / "database.db", work / "sparse"
    sp.mkdir(parents=True, exist_ok=True)
    n = len(list(images.iterdir()))
    run(["colmap", "feature_extractor", "--database_path", db, "--image_path", images,
         "--ImageReader.camera_model", "OPENCV", "--ImageReader.single_camera", "1", "--FeatureExtraction.use_gpu", "0"])
    if n <= 300:
        run(["colmap", "exhaustive_matcher", "--database_path", db, "--FeatureMatching.use_gpu", "0"])
    else:
        run(["colmap", "sequential_matcher", "--database_path", db, "--FeatureMatching.use_gpu", "0",
             "--SequentialMatching.overlap", "15"])
    run(["colmap", "mapper", "--database_path", db, "--image_path", images, "--output_path", sp])
    models = sorted(sp.iterdir(), key=lambda p: -len(open(p / "images.bin", "rb").read()))
    run(["colmap", "image_undistorter", "--image_path", images, "--input_path", models[0], "--output_path",
         work / "undist", "--output_type", "COLMAP"])


def main():
    global LOG
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    src = ap.add_mutually_exclusive_group(required=True)
    src.add_argument("--video")
    src.add_argument("--images")
    ap.add_argument("--sparse", help="existing COLMAP sparse model for --images (skips step 2)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--point", type=float, nargs=2, default=[0.5, 0.5])
    ap.add_argument("--fps", type=float, default=3.0)
    ap.add_argument("--steps", type=int, default=15000)
    ap.add_argument("--max-splats", type=int, default=1000000)
    ap.add_argument("--quest-splats", type=int, default=100000)
    ap.add_argument("--mesh-res", type=int, default=320)
    a = ap.parse_args()
    out = Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    name = out.name
    LOG = open(out / "objcap_log.txt", "a")
    times = {}
    if a.video:
        step("frames", lambda: (out / "frames").exists(), lambda: frames_from_video(Path(a.video).resolve(), out / "frames", a.fps), times)
        images = out / "frames"
    else:
        images = Path(a.images).resolve()
    if a.sparse:
        sparse, img_used = Path(a.sparse).resolve(), images
    else:
        step("cameras", lambda: (out / "colmap/undist/sparse").exists(), lambda: colmap(images, out / "colmap"), times)
        sparse, img_used = out / "colmap/undist/sparse", out / "colmap/undist/images"
    tool = ROOT / "tools/subject_masks"
    if not tool.exists():
        run(["swiftc", "-O", HERE / "subject_masks.swift", "-o", tool])
    step("masks", lambda: (out / "masks").exists(), lambda: run([tool, img_used, out / "masks", *a.point]), times)
    step("dataset", lambda: (out / "dataset_rgba/sparse/0/images.bin").exists(),
         lambda: run([PY, HERE / "make_rgba_dataset.py", "--images", img_used, "--masks", out / "masks",
                      "--sparse", sparse, "--out", out / "dataset_rgba"]), times)
    final = out / "splat" / ("%s_%d.ply" % (name, a.steps))
    (out / "splat").mkdir(exist_ok=True)
    step("splat", final.exists,
         lambda: run([BRUSH, out / "dataset_rgba", "--total-steps", a.steps, "--max-splats", a.max_splats,
                      "--eval-split-every", 8, "--eval-every", a.steps, "--eval-save-to-disk", "--export-every", a.steps,
                      "--export-path", out / "splat", "--export-name", name + "_{iter}.ply", "--seed", 42]), times)
    txt = out / "sparse_txt"
    if not txt.exists():
        txt.mkdir()
        run(["colmap", "model_converter", "--input_path", sparse, "--output_path", txt, "--output_type", "TXT"])
    (out / "mesh").mkdir(exist_ok=True)
    mesh = out / "mesh" / (name + "_mesh.ply")
    step("mesh", mesh.exists, lambda: run([PY, HERE / "splat_to_mesh.py", "--ply", final, "--sparse-txt", txt,
                                           "--images", img_used, "--masks", out / "masks", "--out", mesh,
                                           "--res", a.mesh_res]), times)
    q = out / "splat" / ("%s_quest_%d.ply" % (name, a.steps))
    # Brush starts from every COLMAP point and only caps growth, so thin the start points to ~30% of the budget
    npts = sum(1 for l in open(txt / "points3D.txt") if l.strip() and not l.startswith("#"))
    sub = max(1, int(np.ceil(npts / (0.3 * a.quest_splats))))
    step("quest", q.exists,
         lambda: run([BRUSH, out / "dataset_rgba", "--total-steps", a.steps, "--max-splats", a.quest_splats,
                      "--subsample-points", sub,
                      "--eval-split-every", 8, "--eval-every", a.steps, "--export-every", a.steps,
                      "--export-path", out / "splat", "--export-name", name + "_quest_{iter}.ply", "--seed", 42]), times)
    rep = out / "realism.json"
    step("realism", rep.exists, lambda: run([PY, HERE / "realism_report.py", "--dataset", out / "dataset_rgba",
                                             "--sparse-txt", txt, "--splat", final, "--splat", q, "--out", rep]), times)
    print("outputs: splat %s | quest %s | mesh (helper) %s | realism %s | step times %s" % (final, q, mesh, rep, times))


if __name__ == "__main__":
    main()
