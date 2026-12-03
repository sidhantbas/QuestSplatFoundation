# Splat analysis: 05_cleaned/temple_v02_opacity.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **862030**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.175 | 0.980 | 0.999 |
| largest scale (units) | 0.01508 | 0.2037 | 0.6054 |
| aspect ratio | 34.58 | 20395.8 | 129336.3 |
| distance from centre (units) | 2.525 | 7.35 | 8.60 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 99629 | 11.56% |
| max scale > p99 (0.2037 units) | 8621 | 1.00% |
| max scale > p99.9 (0.6054 units) | 863 | 0.10% |
| aspect ratio > 10 | 674787 | 78.28% |
| aspect ratio > 20 | 539085 | 62.54% |
| distance > p95 (5.889 units) | 43102 | 5.00% |
| distance > p99 (7.348 units) | 8621 | 1.00% |

Extra (not requested): 36.3% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 249800 | 28.98% |
| elongation (largest/middle) > 20 | 112889 | 13.10% |

Median elongation 5.21, p99 242.1, p99.9 2531.2.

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
| colonnade region | 277856 | 0.00% | 13.02% | 0.12% | 0.00% | 77.05% | 61.42% | 0.00% | 0.00% | 26.83% | 12.02% | 0.159 | 0.01061 | 33.42 |
| rest of scene (all non-colonnade) | 584174 | 0.00% | 10.86% | 1.42% | 0.15% | 78.86% | 63.07% | 7.38% | 1.48% | 30.00% | 13.61% | 0.183 | 0.01758 | 35.10 |
| of which building core (inside camera footprint) | 530129 | 0.00% | 10.98% | 0.77% | 0.06% | 78.32% | 62.26% | 0.57% | 0.00% | 29.48% | 13.10% | 0.180 | 0.01602 | 33.68 |
| of which outside core (far field: trees, sky, background) | 54045 | 0.00% | 9.66% | 7.73% | 1.01% | 84.22% | 70.97% | 74.20% | 15.95% | 35.07% | 18.58% | 0.217 | 0.05085 | 54.77 |

## Held-out PSNR

Images: 54. Mean 15.52 dB, median 14.51 dB.

Worst 5: col_1926 9.54 dB, raw_0162 9.77 dB, raw_0354 9.97 dB, raw_0064 10.80 dB, raw_0040 11.55 dB
