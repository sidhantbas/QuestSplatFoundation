# Splat analysis: 05_cleaned/temple_v04_needles.ply

COLMAP model: `03_colmap/sparse_with_colonnade_txt/0`. Splats: **843168**.

## Distributions

| | median | p99 | p99.9 |
|---|---|---|---|
| opacity | 0.176 | 0.980 | 0.999 |
| largest scale (units) | 0.01497 | 0.2047 | 0.61 |
| aspect ratio | 32.87 | 18784.4 | 127622.4 |
| distance from centre (units) | 2.532 | 7.33 | 8.60 |

## Candidate cut-offs (splats beyond each)

| cut-off | count | % |
|---|---|---|
| opacity < 0.02 | 0 | 0.00% |
| opacity < 0.05 | 96537 | 11.45% |
| max scale > p99 (0.2047 units) | 8432 | 1.00% |
| max scale > p99.9 (0.61 units) | 844 | 0.10% |
| aspect ratio > 10 | 655925 | 77.79% |
| aspect ratio > 20 | 520223 | 61.70% |
| distance > p95 (5.85 units) | 42159 | 5.00% |
| distance > p99 (7.335 units) | 8432 | 1.00% |

Extra (not requested): 36.7% of splats are flat discs (smallest axis < 0.1 x middle axis), which is why largest/smallest aspect is huge. Elongation = largest / middle axis separates needles from discs:

| extra cut-off | count | % |
|---|---|---|
| elongation (largest/middle) > 10 | 230938 | 27.39% |
| elongation (largest/middle) > 20 | 94027 | 11.15% |

Median elongation 5.05, p99 67.2, p99.9 95.2.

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
| colonnade region | 271859 | 0.00% | 12.92% | 0.12% | 0.00% | 76.54% | 60.57% | 0.00% | 0.00% | 25.22% | 10.08% | 0.160 | 0.01057 | 31.77 |
| rest of scene (all non-colonnade) | 571309 | 0.00% | 10.75% | 1.42% | 0.15% | 78.39% | 62.23% | 7.38% | 1.48% | 28.42% | 11.66% | 0.185 | 0.01742 | 33.39 |
| of which building core (inside camera footprint) | 519690 | 0.00% | 10.91% | 0.78% | 0.06% | 77.88% | 61.50% | 0.61% | 0.00% | 28.06% | 11.36% | 0.182 | 0.01589 | 32.23 |
| of which outside core (far field: trees, sky, background) | 51619 | 0.00% | 9.17% | 7.85% | 1.03% | 83.48% | 69.61% | 75.57% | 16.34% | 32.02% | 14.75% | 0.224 | 0.05074 | 49.06 |

## Held-out PSNR

Images: 54. Mean 15.49 dB, median 14.51 dB.

Worst 5: col_1926 9.54 dB, raw_0162 9.77 dB, raw_0354 9.97 dB, raw_0064 10.79 dB, raw_0040 11.55 dB
