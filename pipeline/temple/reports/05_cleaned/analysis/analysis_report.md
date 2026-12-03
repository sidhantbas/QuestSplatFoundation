# Splat analysis: 04_training/temple_master.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **1000000**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.173 | 0.986 | 1.000 |
| largest scale (units) | 0.01775 | 0.4357 | 1.801 |
| aspect ratio | 36.13 | 27072.1 | 298903.7 |
| distance from centre (units) | 2.738 | 18.54 | 22.61 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 27951 | 2.80% |
| opacity < 0.05 | 138753 | 13.88% |
| max scale > p99 (0.4357 units) | 10000 | 1.00% |
| max scale > p99.9 (1.801 units) | 1000 | 0.10% |
| aspect ratio > 10 | 787256 | 78.73% |
| aspect ratio > 20 | 633092 | 63.31% |
| distance > p95 (8.477 units) | 50000 | 5.00% |
| distance > p99 (18.54 units) | 10000 | 1.00% |

Extra (not requested): 36.8% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 297469 | 29.75% |
| elongation (largest/middle) > 20 | 137687 | 13.77% |

Median elongation 5.30, p99 257.8, p99.9 2538.5.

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
| colonnade region | 287096 | 3.04% | 15.69% | 0.01% | 0.00% | 77.38% | 61.94% | 0.00% | 0.00% | 27.12% | 12.25% | 0.152 | 0.0108 | 34.42 |
| rest of scene (all non-colonnade) | 712904 | 2.70% | 13.15% | 1.40% | 0.14% | 79.27% | 63.86% | 7.01% | 1.40% | 30.80% | 14.38% | 0.183 | 0.02169 | 36.83 |
| of which building core (inside camera footprint) | 548287 | 2.57% | 13.38% | 0.15% | 0.00% | 78.45% | 62.49% | 0.00% | 0.00% | 29.70% | 13.28% | 0.174 | 0.01642 | 34.09 |
| of which outside core (far field: trees, sky, background) | 164617 | 3.11% | 12.36% | 5.55% | 0.60% | 81.99% | 68.43% | 30.37% | 6.07% | 34.49% | 18.03% | 0.223 | 0.06819 | 48.90 |

## Held-out PSNR

Images: 54. Mean 22.57 dB, median 22.22 dB.

Worst 5: col_1926 9.73 dB, col_1872 15.18 dB, col_1962 15.81 dB, raw_0090 15.95 dB, raw_0138 16.24 dB
