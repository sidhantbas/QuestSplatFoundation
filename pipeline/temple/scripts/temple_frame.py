#!/usr/bin/env python3
"""Shared geometry for the temple: level frame, building footprint, building-aligned axes, regions.

Level frame (from analyse_splat.py's analysis_report.json): aligned = (p - centre) @ A.T, rows axis1, axis2, up.
Building frame (this module): origin = centre of the arch block at ground level; u = along the building's long axis,
f = horizontal direction the arch opening faces (towards the front cameras), h = height above ground.
u, f, h are expressed in the level frame and are right-handed (u x f = up).
"""
import json
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
BUILDING_TOP = 1.95  # aligned height of the dense top of the building (cornice), measured in croptop_check
FRONT_FRAMES = ["raw_0832", "raw_0857", "raw_0880", "raw_0904", "raw_0930", "raw_0952", "raw_0017", "raw_0040"]


def level_frame():
    fr = json.load(open(ROOT / "05_cleaned/analysis/analysis_report.json"))
    return np.array(fr["centre_colmap_coords"]), np.array(fr["aligned_axes_rows_axis1_axis2_up"]), float(fr["ground_height_aligned"])


def footprint():
    fp = json.load(open(ROOT / "05_cleaned/building_footprint.json"))
    return fp["footprint_axis1"], fp["footprint_axis2"]


def to_aligned(xyz):
    c, A, _ = level_frame()
    return (np.asarray(xyz, float) - c) @ A.T


def in_footprint(al):
    f1, f2 = footprint()
    return (al[:, 0] >= f1[0]) & (al[:, 0] <= f1[1]) & (al[:, 1] >= f2[0]) & (al[:, 1] <= f2[1])


def camera_centres(model_txt=ROOT / "03_colmap/sparse_with_colonnade_txt/0"):
    lines = [l for l in open(Path(model_txt) / "images.txt").read().splitlines() if l and not l.startswith("#")]
    out = {}
    for a in lines[0::2]:
        f = a.split()
        w, x, y, z = map(float, f[1:5])
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        t = np.array(list(map(float, f[5:8])))
        out[f[9].rsplit(".", 1)[0]] = {"C": -R.T @ t, "R": R}
    return out


def building_axes(al_solid, cams_al):
    """al_solid: aligned coords of solid building splats (in footprint, below BUILDING_TOP).
    Returns (origin_al, u, f) in the level frame (horizontal unit vectors), right-handed u x f = up."""
    _, _, ground = level_frame()
    xy = al_solid[:, :2]
    cov = np.cov((xy - xy.mean(0)).T)
    w, V = np.linalg.eigh(cov)
    long2 = V[:, -1]
    u = np.array([long2[0], long2[1], 0.0])
    f = np.array([-long2[1], long2[0], 0.0])  # u x f = +z (up) in the level frame
    front_pts = np.array([cams_al[n][:2] for n in FRONT_FRAMES if n in cams_al])
    centre_xy = xy.mean(0)
    if (front_pts - centre_xy).mean(0) @ f[:2] < 0:
        f = -f
        u = -u  # keep right-handed
    # arch block = tall part of the building (above the wings, whose roof is ~0.5 aligned)
    tall = al_solid[:, 2] > 0.95
    pu = al_solid[tall, :2] @ u[:2]
    pf = al_solid[tall, :2] @ f[:2]
    cu = 0.5 * (np.percentile(pu, 1) + np.percentile(pu, 99))
    cf = 0.5 * (np.percentile(pf, 1) + np.percentile(pf, 99))
    origin_xy = cu * u[:2] + cf * f[:2]
    origin = np.array([origin_xy[0], origin_xy[1], ground])
    extents = {"arch_block_u": [float(np.percentile(pu, 1)), float(np.percentile(pu, 99))],
               "arch_block_f": [float(np.percentile(pf, 1)), float(np.percentile(pf, 99))]}
    return origin, u, f, extents


def to_building(al, origin, u, f):
    d = al - origin
    return np.stack([d[:, :2] @ u[:2], d[:, :2] @ f[:2], d[:, 2]], 1)  # (u, f, h)
