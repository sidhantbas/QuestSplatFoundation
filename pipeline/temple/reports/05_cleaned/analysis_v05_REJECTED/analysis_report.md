# Splat analysis: 05_cleaned/temple_v05_isolated.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **832477**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.177 | 0.980 | 0.999 |
| largest scale (units) | 0.01472 | 0.1621 | 0.3489 |
| aspect ratio | 32.79 | 17738.1 | 110273.3 |
| distance from centre (units) | 2.518 | 7.20 | 8.58 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 93570 | 11.24% |
| max scale > p99 (0.1621 units) | 8325 | 1.00% |
| max scale > p99.9 (0.3489 units) | 833 | 0.10% |
| aspect ratio > 10 | 647460 | 77.78% |
| aspect ratio > 20 | 513280 | 61.66% |
| distance > p95 (5.629 units) | 41624 | 5.00% |
| distance > p99 (7.201 units) | 8325 | 1.00% |

Extra (not requested): 36.6% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 228686 | 27.47% |
| elongation (largest/middle) > 20 | 93185 | 11.19% |

Median elongation 5.06, p99 67.4, p99.9 95.2.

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
| colonnade region | 271687 | 0.00% | 12.90% | 0.25% | 0.02% | 76.54% | 60.57% | 0.00% | 0.00% | 25.23% | 10.08% | 0.160 | 0.01056 | 31.76 |
| rest of scene (all non-colonnade) | 560790 | 0.00% | 10.44% | 1.36% | 0.14% | 78.37% | 62.18% | 7.42% | 1.48% | 28.56% | 11.73% | 0.186 | 0.01701 | 33.29 |
| of which building core (inside camera footprint) | 514883 | 0.00% | 10.64% | 0.86% | 0.08% | 77.88% | 61.46% | 0.70% | 0.00% | 28.18% | 11.41% | 0.183 | 0.01571 | 32.14 |
| of which outside core (far field: trees, sky, background) | 45907 | 0.00% | 8.14% | 7.02% | 0.78% | 83.91% | 70.28% | 82.80% | 18.13% | 32.74% | 15.30% | 0.234 | 0.04525 | 50.89 |

## Held-out PSNR

Images: 54. Mean 8.43 dB, median 8.04 dB.

Worst 5: raw_0258 3.50 dB, raw_0474 4.38 dB, raw_0064 4.45 dB, raw_0498 4.80 dB, raw_0400 4.82 dB
