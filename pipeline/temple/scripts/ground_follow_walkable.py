#!/usr/bin/env python3
"""Lift the playground ground mesh up to just under the walkable floors, so the paving no longer shows through gaps in
the temple's splat floor (inside the building it used to sit up to ~0.8 m below the colonnade / stage floors).

  python ground_follow_walkable.py --ground Assets/Playground/ground_height.json --walkable Assets/Walkable/walkable_geometry.json

For every 1 m ground vertex: the lowest walkable-floor height in the 2 x 2 m square around it (every ground triangle
lies inside that square of each of its corners, so the interpolated mesh never rises above the floor), minus 5 cm.
The vertex is only ever raised, and only where the floor covers >= 50 % of the square. The previous values are kept
in the json as `mesh_heights_before_walkable` (re-running starts from those, so it is repeatable).
"""
import argparse
import json

import numpy as np

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--ground", required=True)
ap.add_argument("--walkable", required=True)
ap.add_argument("--below", type=float, default=0.05)
ap.add_argument("--min-cover", type=float, default=0.5)
a = ap.parse_args()
g = json.load(open(a.ground))
w = json.load(open(a.walkable))
base = np.array(g.get("mesh_heights_before_walkable", g["mesh_heights"]), float)
v = np.array(w["floor_vertices"], float).reshape(-1, 3)
c = w["cell_m"]
ix = np.round(v[:, 0] / c).astype(int)
iz = np.round(v[:, 2] / c).astype(int)
x0, z0 = ix.min(), iz.min()
F = np.full((iz.max() - z0 + 1, ix.max() - x0 + 1), np.inf)
np.minimum.at(F, (iz - z0, ix - x0), v[:, 1])
new = base.copy()
raised = []
r = int(round(g["step"] / c))
for row in range(g["rows"]):
    for col in range(g["cols"]):
        X, Z = g["x0"] + col * g["step"], g["z0"] + row * g["step"]
        cx, cz = int(round(X / c)) - x0, int(round(Z / c)) - z0
        win = F[max(0, cz - r):max(0, cz + r + 1), max(0, cx - r):max(0, cx + r + 1)]
        if np.isfinite(win).sum() < a.min_cover * (2 * r + 1) ** 2:
            continue
        h = win[np.isfinite(win)].min() - a.below
        if h > new[row, col]:
            raised.append(h - new[row, col])
            new[row, col] = h
g["mesh_heights_before_walkable"] = np.round(base, 3).tolist()
g["mesh_heights"] = np.round(new, 3).tolist()
g["mesh_note"] = "mesh_heights lifted to 5 cm under the walkable floors (scripts/ground_follow_walkable.py)"
json.dump(g, open(a.ground, "w"))
raised = np.array(raised)
print("raised %d of %d vertices; lift median %.2f m, max %.2f m" % (len(raised), base.size, np.median(raised) if len(raised) else 0, raised.max() if len(raised) else 0))
