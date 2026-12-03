# Splat analysis: 05_cleaned/temple_v07b_repaired.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **684102**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.174 | 0.975 | 0.999 |
| largest scale (units) | 0.01312 | 0.1245 | 0.3329 |
| aspect ratio | 31.94 | 15599.2 | 88169.5 |
| distance from centre (units) | 2.306 | 4.94 | 5.19 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 76457 | 11.18% |
| max scale > p99 (0.1245 units) | 6842 | 1.00% |
| max scale > p99.9 (0.3329 units) | 685 | 0.10% |
| aspect ratio > 10 | 527358 | 77.09% |
| aspect ratio > 20 | 417043 | 60.96% |
| distance > p95 (4.621 units) | 34206 | 5.00% |
| distance > p99 (4.943 units) | 6842 | 1.00% |

Extra (not requested): 36.3% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 182865 | 26.73% |
| elongation (largest/middle) > 20 | 74050 | 10.82% |

Median elongation 4.95, p99 66.9, p99.9 95.1.

## Scene frame and size (aligned frame, scene units)

Up = camera-path plane normal (2.7 deg from mean camera up). Centre = median COLMAP point [0.41, -0.643, 0.992] (COLMAP coords).

| | axis1 | axis2 | up |
|---|---|---|---|
| camera min | -4.88 | -3.71 | -0.89 |
| camera max | 5.97 | 5.14 | -0.62 |
| camera extent | 10.84 | 8.85 | 0.27 |

Ground level: -0.91. Arch top: 1.89. **Arch height: 2.80 units.** Median camera height above ground: 0.15 units.

## Colonnade vs rest

Colonnade region: axis1 -3.11..-0.41, axis2 -1.72..0.89, height -0.3..2.0 above ground (colonnade camera box +- 1.0).

| region | splats | opacity<0.02 | opacity<0.05 | scale>p99 | scale>p99.9 | aspect>10 | aspect>20 | dist>p95 | dist>p99 | elong>10 (extra) | elong>20 (extra) | median opacity | median scale | median aspect |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| colonnade region | 260661 | 0.00% | 12.69% | 0.46% | 0.01% | 76.41% | 60.43% | 0.00% | 0.00% | 25.16% | 10.09% | 0.160 | 0.01035 | 31.63 |
| rest of scene (all non-colonnade) | 423441 | 0.00% | 10.24% | 1.33% | 0.15% | 77.50% | 61.29% | 8.08% | 1.62% | 27.70% | 11.28% | 0.184 | 0.01491 | 32.13 |
| of which building core (inside camera footprint) | 423422 | 0.00% | 10.24% | 1.33% | 0.15% | 77.51% | 61.29% | 8.07% | 1.61% | 27.70% | 11.28% | 0.184 | 0.01491 | 32.14 |
| of which outside core (far field: trees, sky, background) | 19 | 0.00% | 10.53% | 15.79% | 0.00% | 63.16% | 47.37% | 89.47% | 89.47% | 5.26% | 5.26% | 0.419 | 0.03396 | 14.21 |
