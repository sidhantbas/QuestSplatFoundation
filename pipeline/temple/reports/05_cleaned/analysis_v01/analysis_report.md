# Splat analysis: 05_cleaned/temple_v01_crop.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **886147**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.169 | 0.978 | 0.999 |
| largest scale (units) | 0.0153 | 0.2129 | 0.6291 |
| aspect ratio | 35.28 | 21399.6 | 135568.6 |
| distance from centre (units) | 2.530 | 7.36 | 8.60 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 24117 | 2.72% |
| opacity < 0.05 | 123746 | 13.96% |
| max scale > p99 (0.2129 units) | 8862 | 1.00% |
| max scale > p99.9 (0.6291 units) | 887 | 0.10% |
| aspect ratio > 10 | 695738 | 78.51% |
| aspect ratio > 20 | 557524 | 62.92% |
| distance > p95 (5.892 units) | 44308 | 5.00% |
| distance > p99 (7.356 units) | 8862 | 1.00% |

Extra (not requested): 36.6% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 259327 | 29.26% |
| elongation (largest/middle) > 20 | 118281 | 13.35% |

Median elongation 5.24, p99 248.5, p99.9 2553.9.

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
| colonnade region | 286525 | 3.03% | 15.65% | 0.12% | 0.00% | 77.38% | 61.95% | 0.00% | 0.00% | 27.13% | 12.26% | 0.152 | 0.01078 | 34.44 |
| rest of scene (all non-colonnade) | 599622 | 2.58% | 13.16% | 1.42% | 0.15% | 79.05% | 63.38% | 7.39% | 1.48% | 30.29% | 13.87% | 0.177 | 0.01786 | 35.71 |
| of which building core (inside camera footprint) | 543867 | 2.53% | 13.23% | 0.79% | 0.06% | 78.50% | 62.56% | 0.56% | 0.00% | 29.74% | 13.32% | 0.174 | 0.01628 | 34.21 |
| of which outside core (far field: trees, sky, background) | 55755 | 3.07% | 12.43% | 7.60% | 0.97% | 84.41% | 71.33% | 73.96% | 15.89% | 35.65% | 19.21% | 0.207 | 0.05178 | 56.37 |

## Held-out PSNR

Images: 54. Mean 15.57 dB, median 14.58 dB.

Worst 5: col_1926 9.58 dB, raw_0162 9.83 dB, raw_0354 9.98 dB, raw_0064 10.76 dB, raw_0040 11.60 dB
