# Splat analysis: 05_cleaned/temple_v03_scale.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **861787**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.175 | 0.980 | 0.999 |
| largest scale (units) | 0.01508 | 0.2011 | 0.5416 |
| aspect ratio | 34.57 | 20348.9 | 128344.4 |
| distance from centre (units) | 2.524 | 7.35 | 8.60 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 99539 | 11.55% |
| max scale > p99 (0.2011 units) | 8618 | 1.00% |
| max scale > p99.9 (0.5416 units) | 862 | 0.10% |
| aspect ratio > 10 | 674578 | 78.28% |
| aspect ratio > 20 | 538911 | 62.53% |
| distance > p95 (5.887 units) | 43090 | 5.00% |
| distance > p99 (7.345 units) | 8618 | 1.00% |

Extra (not requested): 36.3% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 249752 | 28.98% |
| elongation (largest/middle) > 20 | 112877 | 13.10% |

Median elongation 5.21, p99 242.2, p99.9 2531.8.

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
| colonnade region | 277854 | 0.00% | 13.02% | 0.13% | 0.01% | 77.05% | 61.42% | 0.00% | 0.00% | 26.83% | 12.02% | 0.159 | 0.01061 | 33.42 |
| rest of scene (all non-colonnade) | 583933 | 0.00% | 10.85% | 1.42% | 0.15% | 78.86% | 63.06% | 7.38% | 1.48% | 30.00% | 13.61% | 0.183 | 0.01757 | 35.10 |
| of which building core (inside camera footprint) | 530057 | 0.00% | 10.98% | 0.78% | 0.06% | 78.32% | 62.26% | 0.57% | 0.00% | 29.48% | 13.10% | 0.180 | 0.01602 | 33.67 |
| of which outside core (far field: trees, sky, background) | 53876 | 0.00% | 9.60% | 7.63% | 0.94% | 84.22% | 70.98% | 74.40% | 16.00% | 35.13% | 18.62% | 0.218 | 0.05064 | 54.74 |

## Held-out PSNR

Images: 54. Mean 13.98 dB, median 13.55 dB.

Worst 5: raw_0064 9.19 dB, col_1926 9.32 dB, raw_0162 9.48 dB, raw_0354 9.56 dB, raw_0474 10.74 dB
