# Option 2 of the "less AI look" test: flattens a Codex icon into a few flat colours and removes speckle.
# k-means to K colours (in a perceptual-ish space), then a few passes of a majority filter on the colour labels, so
# glows become flat bands and stray sparks / debris disappear.
# Usage: <blender python> -I flatten.py <in.png> <out.png> [K]
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'Tools', 'SkillIcons'))
import pngio  # noqa: E402


def box(a, r):
    # Sum over a (2r+1)^2 window, edges clamped, via cumulative sums.
    p = np.pad(a, ((r + 1, r), (r + 1, r)), mode='edge').cumsum(0).cumsum(1)
    k = 2 * r + 1
    return p[k:, k:] - p[:-k, k:] - p[k:, :-k] + p[:-k, :-k]


def main(src, dst, K=12):
    w, h, rows = pngio.read(src)
    img = np.frombuffer(b''.join(bytes(r) for r in rows), np.uint8).reshape(h, w, 4).astype(np.float32)
    rgb = img[..., :3] / 255.0
    # Weight brightness more than hue so the ink, steel and gold steps stay apart.
    lum = rgb @ np.array([0.3, 0.59, 0.11], np.float32)
    feat = np.concatenate([rgb, lum[..., None] * 1.5], -1).reshape(-1, 4)
    rng = np.random.default_rng(3)
    sample = feat[rng.choice(len(feat), 40000, replace=False)]
    cent = sample[rng.choice(len(sample), K, replace=False)]
    for _ in range(30):
        lab = np.argmin(((sample[:, None] - cent[None]) ** 2).sum(-1), 1)
        for k in range(K):
            if np.any(lab == k):
                cent[k] = sample[lab == k].mean(0)
    lab = np.empty(len(feat), np.int32)
    for i in range(0, len(feat), 200000):
        lab[i:i + 200000] = np.argmin(((feat[i:i + 200000, None] - cent[None]) ** 2).sum(-1), 1)
    lab = lab.reshape(h, w)
    # Majority filter: each pixel takes the most common label around it.
    for r in (3, 3, 2):
        counts = np.stack([box((lab == k).astype(np.float32), r) for k in range(K)])
        lab = counts.argmax(0)
    pal = np.clip(cent[:, :3] * 255, 0, 255).astype(np.uint8)
    out = np.concatenate([pal[lab], img[..., 3:4].astype(np.uint8)], -1)
    pngio.write(dst, w, h, [bytearray(out[y].tobytes()) for y in range(h)])


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 12)
