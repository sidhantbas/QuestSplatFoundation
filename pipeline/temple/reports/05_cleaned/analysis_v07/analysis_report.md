# Splat analysis: 05_cleaned/temple_v07a_croptop.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **668780**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.175 | 0.976 | 0.999 |
| largest scale (units) | 0.0129 | 0.1191 | 0.2977 |
| aspect ratio | 31.88 | 15543.2 | 87225.1 |
| distance from centre (units) | 2.290 | 4.93 | 5.10 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 74616 | 11.16% |
| max scale > p99 (0.1191 units) | 6688 | 1.00% |
| max scale > p99.9 (0.2977 units) | 669 | 0.10% |
| aspect ratio > 10 | 515059 | 77.01% |
| aspect ratio > 20 | 407327 | 60.91% |
| distance > p95 (4.604 units) | 33439 | 5.00% |
| distance > p99 (4.925 units) | 6688 | 1.00% |

Extra (not requested): 36.4% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 177873 | 26.60% |
| elongation (largest/middle) > 20 | 71873 | 10.75% |

Median elongation 4.93, p99 66.7, p99.9 94.9.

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
| colonnade region | 260661 | 0.00% | 12.69% | 0.52% | 0.02% | 76.41% | 60.43% | 0.00% | 0.00% | 25.16% | 10.09% | 0.160 | 0.01035 | 31.63 |
| rest of scene (all non-colonnade) | 408119 | 0.00% | 10.18% | 1.31% | 0.15% | 77.40% | 61.21% | 8.19% | 1.64% | 27.52% | 11.17% | 0.185 | 0.0146 | 32.06 |
| of which building core (inside camera footprint) | 408100 | 0.00% | 10.18% | 1.31% | 0.15% | 77.40% | 61.21% | 8.19% | 1.63% | 27.52% | 11.17% | 0.185 | 0.01459 | 32.06 |
| of which outside core (far field: trees, sky, background) | 19 | 0.00% | 10.53% | 15.79% | 5.26% | 63.16% | 47.37% | 89.47% | 89.47% | 5.26% | 5.26% | 0.419 | 0.03396 | 14.21 |
