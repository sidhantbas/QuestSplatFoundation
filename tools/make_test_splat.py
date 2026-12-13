#!/usr/bin/env python3
"""Generate a small synthetic Gaussian splat .ply for pipeline testing.

Writes the standard binary little-endian 3DGS PLY layout (the format the original
paper's training code emits and aras-p/UnityGaussianSplatting reads):
x y z nx ny nz f_dc_0..2 f_rest_0..44 opacity scale_0..2 rot_0..3

Content: a rainbow sphere shell (radius 0.5 m) plus red/green/blue axis bars
(+X/+Y/+Z) and a grey ground ring, so orientation and stereo depth are easy to
judge. 60,000 splats total. Deterministic (fixed seed). No external data, so no
licensing questions.

Usage: python3 make_test_splat.py <output.ply>
"""
import colorsys
import math
import random
import struct
import sys

SH_C0 = 0.28209479177387814
N_REST = 45


def logit(p):
    return math.log(p / (1.0 - p))


def splats():
    rng = random.Random(1234)
    # Sphere shell: 40,000 splats, hue by longitude, lighter toward +Y.
    for i in range(40000):
        # Fibonacci sphere for even coverage.
        y = 1.0 - 2.0 * (i + 0.5) / 40000
        r = math.sqrt(max(0.0, 1.0 - y * y))
        phi = i * math.pi * (3.0 - math.sqrt(5.0))
        x, z = math.cos(phi) * r, math.sin(phi) * r
        hue = (math.atan2(z, x) / (2 * math.pi)) % 1.0
        rgb = colorsys.hsv_to_rgb(hue, 0.85, 0.55 + 0.4 * (y * 0.5 + 0.5))
        yield (x * 0.5, y * 0.5 + 1.0, z * 0.5), rgb, 0.012, 0.95
    # Axis bars from the sphere centre: 4,000 splats each.
    for axis, rgb in ((0, (1, 0.1, 0.1)), (1, (0.1, 1, 0.1)), (2, (0.2, 0.3, 1))):
        for _ in range(4000):
            p = [rng.gauss(0, 0.01), rng.gauss(0, 0.01) + 1.0, rng.gauss(0, 0.01)]
            p[axis] += 0.55 + rng.random() * 0.35
            yield tuple(p), rgb, 0.008, 0.95
    # Ground ring at y=0: 8,000 splats.
    for _ in range(8000):
        a = rng.random() * 2 * math.pi
        rad = 0.7 + rng.gauss(0, 0.03)
        yield (math.cos(a) * rad, 0.0, math.sin(a) * rad), (0.6, 0.6, 0.6), 0.015, 0.9


def main(out):
    data = list(splats())
    props = ["x", "y", "z", "nx", "ny", "nz", "f_dc_0", "f_dc_1", "f_dc_2"]
    props += ["f_rest_%d" % i for i in range(N_REST)]
    props += ["opacity", "scale_0", "scale_1", "scale_2", "rot_0", "rot_1", "rot_2", "rot_3"]
    header = "ply\nformat binary_little_endian 1.0\nelement vertex %d\n" % len(data)
    header += "".join("property float %s\n" % p for p in props) + "end_header\n"
    rec = struct.Struct("<%df" % len(props))
    rest = [0.0] * N_REST
    with open(out, "wb") as f:
        f.write(header.encode("ascii"))
        for (x, y, z), (r, g, b), size, alpha in data:
            dc = [(c - 0.5) / SH_C0 for c in (r, g, b)]
            s = math.log(size)
            f.write(rec.pack(x, y, z, 0, 0, 0, *dc, *rest, logit(alpha), s, s, s, 1, 0, 0, 0))
    print("wrote %s: %d splats" % (out, len(data)))


if __name__ == "__main__":
    main(sys.argv[1])
