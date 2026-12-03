# Splat analysis: 05_cleaned/temple_v06_croptop.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **828138**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.175 | 0.980 | 0.999 |
| largest scale (units) | 0.01471 | 0.1911 | 0.5021 |
| aspect ratio | 32.55 | 18383.2 | 124519.4 |
| distance from centre (units) | 2.506 | 7.03 | 8.57 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 95167 | 11.49% |
| max scale > p99 (0.1911 units) | 8282 | 1.00% |
| max scale > p99.9 (0.5021 units) | 829 | 0.10% |
| aspect ratio > 10 | 643338 | 77.68% |
| aspect ratio > 20 | 509452 | 61.52% |
| distance > p95 (5.256 units) | 41407 | 5.00% |
| distance > p99 (7.035 units) | 8282 | 1.00% |

Extra (not requested): 36.4% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 227012 | 27.41% |
| elongation (largest/middle) > 20 | 92329 | 11.15% |

Median elongation 5.05, p99 67.1, p99.9 95.2.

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
| colonnade region | 271859 | 0.00% | 12.92% | 0.15% | 0.01% | 76.54% | 60.57% | 0.00% | 0.00% | 25.22% | 10.08% | 0.160 | 0.01057 | 31.77 |
| rest of scene (all non-colonnade) | 556279 | 0.00% | 10.79% | 1.41% | 0.15% | 78.24% | 61.98% | 7.44% | 1.49% | 28.48% | 11.67% | 0.184 | 0.01703 | 32.92 |
| of which building core (inside camera footprint) | 519690 | 0.00% | 10.91% | 0.91% | 0.10% | 77.88% | 61.50% | 1.42% | 0.00% | 28.06% | 11.36% | 0.182 | 0.01589 | 32.23 |
| of which outside core (far field: trees, sky, background) | 36589 | 0.00% | 9.19% | 8.62% | 0.86% | 83.37% | 68.77% | 92.94% | 22.61% | 34.44% | 16.17% | 0.225 | 0.05342 | 44.84 |

## Held-out PSNR

Images: 54. Mean 12.64 dB, median 12.26 dB.

Worst 5: raw_0474 7.10 dB, raw_0354 8.02 dB, raw_0498 8.48 dB, raw_0064 8.93 dB, col_1926 9.52 dB
