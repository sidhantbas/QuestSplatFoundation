"""Quest copy of a splat: keep the top N splats by opacity x area (the same rule v4_finalize.py used for 300k/150k).

    python3 quest_decimate.py <in.ply> <out.ply> <N>

Reads and writes the plain 3DGS binary PLY (float properties). Opacity is stored as a logit and scales as logs, so
importance = sigmoid(opacity) * exp(s_a) * exp(s_b), with s_a, s_b the two largest log scales (the visible ellipse).
"""
import sys
import numpy as np


def read_ply(path):
    with open(path, "rb") as f:
        header = []
        while True:
            line = f.readline().decode("ascii")
            header.append(line)
            if line.strip() == "end_header":
                break
        n = next(int(l.split()[2]) for l in header if l.startswith("element vertex"))
        props = [l.split()[2] for l in header if l.startswith("property float")]
        data = np.fromfile(f, dtype="<f4", count=n * len(props)).reshape(n, len(props))
    return header, props, data


def main():
    src, dst, keep = sys.argv[1], sys.argv[2], int(sys.argv[3])
    header, props, d = read_ply(src)
    i = {p: k for k, p in enumerate(props)}
    alpha = 1.0 / (1.0 + np.exp(-d[:, i["opacity"]]))
    s = np.sort(d[:, [i["scale_0"], i["scale_1"], i["scale_2"]]], axis=1)
    importance = alpha * np.exp(s[:, 1] + s[:, 2])
    keep = min(keep, len(d))
    idx = np.sort(np.argpartition(-importance, keep - 1)[:keep])
    out = d[idx]
    new_header = []
    for line in header:
        if line.startswith("element vertex"):
            line = f"element vertex {keep}\n"
        new_header.append(line)
        if line.startswith("format"):
            new_header.append(f"comment quest_decimate.py from {src.split('/')[-1]}: top {keep} by opacity x area\n")
    with open(dst, "wb") as f:
        f.write("".join(new_header).encode("ascii"))
        out.astype("<f4").tofile(f)
    kept_share = importance[idx].sum() / importance.sum()
    print(f"{len(d)} -> {keep} splats; they carry {100 * kept_share:.1f}% of the total opacity x area")


if __name__ == "__main__":
    main()
