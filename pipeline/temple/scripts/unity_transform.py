#!/usr/bin/env python3
"""Stage C3: the Temple GameObject transform (nothing is baked into the .ply).

  python unity_transform.py --ply HANDOFF.ply --metres-per-unit 8.23 --out temple_transform.json

Unity world (left-handed, Y up, metres) from a COLMAP point p:
  level frame   a = A (p - c)                      (analysis_report.json: rows axis1, axis2, up)
  building      u = (a - o) . u_l, f = (a - o) . f_l, h = a_z - y0   (building_frame.npz; o = arch centre)
  Unity         X = k u, Y = k h, Z = k f           (arch opening faces +Z, right-hand side of a viewer facing +Z is +X)
y0 = the plaza surface (v06 ground map) around the XR origin spot, so the plaza there is Y = 0.
(u, f, up) is right-handed and Unity is left-handed, so the linear map has det < 0: it is written as a rotation and
a scale of (k, k, -k). Unity applies M = T R S, so R = L diag(1, 1, -1) / k.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import floor_masks as fm  # noqa: E402
import repair_merge as rm  # noqa: E402
import temple_frame as tf  # noqa: E402
from plyfile import PlyData  # noqa: E402


def quat_from_matrix(R):
    w = np.sqrt(max(0.0, 1 + R[0, 0] + R[1, 1] + R[2, 2])) / 2
    x = np.sqrt(max(0.0, 1 + R[0, 0] - R[1, 1] - R[2, 2])) / 2
    y = np.sqrt(max(0.0, 1 - R[0, 0] + R[1, 1] - R[2, 2])) / 2
    z = np.sqrt(max(0.0, 1 - R[0, 0] - R[1, 1] + R[2, 2])) / 2
    x = np.copysign(x, R[2, 1] - R[1, 2])
    y = np.copysign(y, R[0, 2] - R[2, 0])
    z = np.copysign(z, R[1, 0] - R[0, 1])
    return np.array([x, y, z, w])


def unity_euler(R):
    """Unity applies Z, then X, then Y (R = Ry Rx Rz). Returns degrees (x, y, z)."""
    x = np.degrees(np.arcsin(-np.clip(R[1, 2], -1, 1)))
    y = np.degrees(np.arctan2(R[0, 2], R[2, 2]))
    z = np.degrees(np.arctan2(R[1, 0], R[1, 1]))
    return np.array([x, y, z])


def euler_to_matrix(e):
    x, y, z = np.radians(e)
    Rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    Ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    Rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return Ry @ Rx @ Rz


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--ply", required=True)
    ap.add_argument("--metres-per-unit", type=float, required=True)
    ap.add_argument("--origin-f", type=float, default=None, help="XR origin f (units); default 8 m in front of the steps foot")
    ap.add_argument("--steps-foot-f", type=float, default=1.40)
    ap.add_argument("--kerb-f", type=float, default=2.55, help="curved kerb / step down to the lower plaza bowl")
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    k = a.metres_per_unit
    c, A, ground = tf.level_frame()
    bf = np.load(tf.ROOT / "05_cleaned/diagnostic/building_frame.npz")
    o, ul, fl = bf["origin"], bf["u"], bf["f"]
    xr_f = a.origin_f if a.origin_f is not None else a.steps_foot_f + 8.0 / k
    surf = fm.load_surface(tf.ROOT / "05_cleaned/region_v08b/ground_surface_v06.npz")
    # y0: the upper plaza terrace in front of the stage steps (between the steps foot and the curved kerb at f ~2.55,
    # |u| <= 0.9), median height of the handoff's floor-layer splats there. The XR origin stands on this terrace.
    s = rm.splats_from_raw(PlyData.read(a.ply)["vertex"].data)
    al = tf.to_aligned(s["xyz"])
    b = tf.to_building(al, o, ul, fl)
    floor_layer = fm.surface_layer(surf, al, (0.05, 0.06)) & (s["opacity"] > 0.3) & (s["scale"].max(1) < 0.05)
    terrace = floor_layer & (np.abs(b[:, 0]) <= 0.9) & (b[:, 1] > a.steps_foot_f + 0.05) & (b[:, 1] < a.kerb_f - 0.05)
    y0 = float(np.median(al[terrace, 2]))
    # linear map COLMAP -> Unity and translation
    L = k * np.stack([ul @ A, A[2], fl @ A])          # rows: X, Y, Z
    off = np.array([o @ ul, y0, o @ fl])               # building offsets in aligned coords
    t = -L @ c - k * off
    R = L @ np.diag([1, 1, -1]) / k
    assert abs(np.linalg.det(R) - 1) < 1e-6
    eul = unity_euler(R)
    assert np.allclose(euler_to_matrix(eul), R, atol=1e-6)
    q = quat_from_matrix(R)
    # verification on the handoff splats
    U = s["xyz"] @ L.T + t
    yt = U[terrace, 1]
    near = floor_layer & (np.abs(b[:, 0]) < 0.25) & (np.abs(b[:, 1] - xr_f) < 0.25) & (s["opacity"] > 0.3)
    yn = U[near, 1]
    # tilt: plane fits (in Unity metres) of the colonnade floor (built level) and the plaza around the origin
    col = floor_layer & (np.abs(b[:, 0]) > 1.7) & (np.abs(b[:, 0]) < 3.7) & (b[:, 1] > -0.35) & (b[:, 1] < 0.45) & \
        (s["opacity"] > 0.3)
    def tilt(m):
        P = U[m]
        X = np.c_[P[:, 0], P[:, 2], np.ones(m.sum())]
        coef, *_ = np.linalg.lstsq(X, P[:, 1], rcond=None)
        n = np.array([-coef[0], 1, -coef[1]]); n /= np.linalg.norm(n)
        return float(np.degrees(np.arccos(n[1]))), coef.tolist()
    t_col, c_col = tilt(col)
    plaza = floor_layer & (np.abs(b[:, 0]) < 1.5) & (b[:, 1] > xr_f - 0.6) & (b[:, 1] < xr_f + 0.6) & (s["opacity"] > 0.3)
    t_pl, c_pl = tilt(plaza)
    arch_base = U[(np.abs(b[:, 0]) < 0.05) & (np.abs(b[:, 1]) < 0.05)]
    # plaza surface (v06 ground map cells, lower envelope) in Unity metres: around the origin and the whole front plaza
    S_ = surf["S"]
    ii, jj = np.nonzero(~np.isnan(S_))
    cal = np.c_[surf["x0"] + (ii + 0.5) * surf["cell"], surf["y0"] + (jj + 0.5) * surf["cell"], S_[ii, jj]]
    cb = tf.to_building(cal, o, ul, fl)
    cu = np.c_[k * cb[:, 0], k * cb[:, 2] - k * y0 + k * 0, k * cb[:, 1]]  # Unity X, Y (= k (h - y0)), Z
    cu[:, 1] = k * (cal[:, 2] - y0)
    near_c = np.hypot(cu[:, 0], cu[:, 2] - k * xr_f) <= 1.5
    yc = cu[near_c, 1]
    reg_c = (np.abs(cb[:, 0]) < 4.0) & (cb[:, 1] > a.steps_foot_f) & (cb[:, 1] < 4.0)
    P = cu[reg_c]
    keep = np.ones(len(P), bool)
    for _ in range(3):
        X = np.c_[P[keep, 0], P[keep, 2], np.ones(keep.sum())]
        coef, *_ = np.linalg.lstsq(X, P[keep, 1], rcond=None)
        res = P[:, 1] - (coef[0] * P[:, 0] + coef[1] * P[:, 2] + coef[2])
        keep = np.abs(res) < 0.15
    n = np.array([-coef[0], 1.0, -coef[1]]); n /= np.linalg.norm(n)
    plane_tilt = float(np.degrees(np.arccos(n[1])))
    # rotation taking Unity up to n (pitch about X then roll about Z), Unity euler (x, y, z)
    pitch = float(np.degrees(np.arctan2(-coef[1], 1.0)))  # rotation about X: +Z end goes down when dy/dz < 0
    roll = float(np.degrees(np.arctan2(coef[0], 1.0)))
    out = {"description": __doc__.strip().splitlines()[0], "metres_per_unit": k,
           "unity_position": t.tolist(), "unity_rotation_euler_deg": eul.tolist(), "unity_rotation_quaternion_xyzw": q.tolist(),
           "unity_scale": [k, k, -k],
           "matrix_colmap_to_unity": np.c_[L, t].tolist(),
           "level_frame": {"centre_colmap": c.tolist(), "axes_rows_axis1_axis2_up": A.tolist(), "ground_aligned": ground},
           "building_frame": {"origin_level": o.tolist(), "u_level": ul.tolist(), "f_level": fl.tolist(),
                              "yaw_corrected_deg": float(np.degrees(np.arctan2(ul[1], ul[0])))},
           "y0_plaza_level_aligned": y0, "y0_minus_ground_plane_units": y0 - ground,
           "xr_origin_unity": [0.0, 0.0, float(k * xr_f)], "xr_origin_f_units": xr_f,
           "mesh_plane": {"centre": [0.0, -0.03, float(k * (a.steps_foot_f + a.kerb_f) / 2)],
                          "size_x_z": [float(2 * 0.9 * k), float(k * (a.kerb_f - a.steps_foot_f))],
                          "rule": "level plane 3 cm under the upper plaza terrace (y = 0), covering the terrace only "
                                  "(|u| <= 0.9, f from the steps foot to the curved kerb), so it never sits above the "
                                  "lower plaza bowl"},
           "checks": {"terrace_floor_splats": int(terrace.sum()),
                      "terrace_floor_y_median_m": float(np.median(yt)), "terrace_floor_y_p10_p90_m": np.percentile(yt, [10, 90]).tolist(),
                      "terrace_floor_abs_y_le_0.05m_pct": float(100 * (np.abs(yt) <= 0.05).mean()),
                      "plaza_floor_splats_near_origin": int(near.sum()),
                      "plaza_floor_y_median_m": float(np.median(yn)), "plaza_floor_y_p10_p90_m": np.percentile(yn, [10, 90]).tolist(),
                      "plaza_floor_abs_y_le_0.05m_pct": float(100 * (np.abs(yn) <= 0.05).mean()),
                      "colonnade_floor_tilt_deg": t_col, "colonnade_floor_height_m": float(np.median(U[col, 1])),
                      "plaza_tilt_deg": t_pl, "plaza_plane_dy_per_m_x_z": c_pl[:2],
                      "plaza_ground_map_cells_within_1.5m_of_origin": int(near_c.sum()),
                      "plaza_ground_map_y_median_m": float(np.median(yc)), "plaza_ground_map_y_p10_p90_m": np.percentile(yc, [10, 90]).tolist(),
                      "plaza_ground_map_abs_y_le_0.05m_pct": float(100 * (np.abs(yc) <= 0.05).mean()),
                      "arch_centre_x_z_m": [float(np.median(arch_base[:, 0])) if len(arch_base) else None,
                                            float(np.median(arch_base[:, 2])) if len(arch_base) else None]}}
    out["plaza_plane"] = {"rule": "least-squares plane (3 passes, residual < 0.15 m) through v06 ground-map cells, "
                                  "front plaza |u| < 4, f from the steps foot to 4.0 units",
                          "y_eq_a_x_plus_b_z_plus_c": coef.tolist(), "tilt_deg": plane_tilt,
                          "unity_euler_deg_for_mesh": [pitch, 0.0, roll], "inliers": int(keep.sum()),
                          "y_at_origin_m": float(coef[0] * 0 + coef[1] * k * xr_f + coef[2])}
    out["mesh_plane_centre"] = out["mesh_plane"]["centre"]      # flat copies for Unity's JsonUtility
    out["mesh_plane_size_x_z"] = out["mesh_plane"]["size_x_z"]
    Path(a.out).write_text(json.dumps(out, indent=2))
    print(json.dumps({k_: v for k_, v in out.items() if k_ not in ("matrix_colmap_to_unity", "level_frame")}, indent=1))


if __name__ == "__main__":
    main()
