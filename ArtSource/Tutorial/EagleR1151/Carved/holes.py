"""Where the game would show a hole in the bird: a triangle seen from behind, in front of everything and with nothing drawn close behind
it. python holes.py [pose/face:view ...] counts them (pixels of 960 x 700) and draws the four worst into <work>/holes.png."""

import sys

import numba
import numpy as np
from PIL import Image
from scipy import ndimage as nd

import work


@numba.njit(cache=True)
def draw(P, F, w, h, Z, T):
    for i in range(len(F)):
        a, b, c = P[F[i, 0]], P[F[i, 1]], P[F[i, 2]]
        if a[2] < 0.05 or b[2] < 0.05 or c[2] < 0.05:
            continue
        x0, x1 = max(0, int(np.ceil(min(a[0], b[0], c[0])))), min(w - 1, int(np.floor(max(a[0], b[0], c[0]))))
        y0, y1 = max(0, int(np.ceil(min(a[1], b[1], c[1])))), min(h - 1, int(np.floor(max(a[1], b[1], c[1]))))
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9:
            continue
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d
                v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d
                q = 1 - u - v
                if u < 0 or v < 0 or q < 0:
                    continue
                z = u / a[2] + v / b[2] + q / c[2]
                if z > Z[y, x]:
                    Z[y, x] = z
                    T[y, x] = i if d < 0 else -2 - i


@numba.njit(cache=True)
def front(P, F, w, h, Z):
    """The nearest thing the game does draw there (1 / its distance)."""
    for i in range(len(F)):
        a, b, c = P[F[i, 0]], P[F[i, 1]], P[F[i, 2]]
        if a[2] < 0.05 or b[2] < 0.05 or c[2] < 0.05:
            continue
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if d >= -1e-9:
            continue
        x0, x1 = max(0, int(np.ceil(min(a[0], b[0], c[0])))), min(w - 1, int(np.floor(max(a[0], b[0], c[0]))))
        y0, y1 = max(0, int(np.ceil(min(a[1], b[1], c[1])))), min(h - 1, int(np.floor(max(a[1], b[1], c[1]))))
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d
                v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d
                q = 1 - u - v
                if u < 0 or v < 0 or q < 0:
                    continue
                z = u / a[2] + v / b[2] + q / c[2]
                if z > Z[y, x]:
                    Z[y, x] = z


def view(v, f, eye, at, lens, w=960, h=700, close=0.02):
    eye, at = np.array(eye, float), np.array(at, float)
    fw = at - eye
    fw /= np.linalg.norm(fw)
    rt = np.cross(fw, [0, 0, 1.0])
    rt /= np.linalg.norm(rt)
    up = np.cross(rt, fw)
    q = v - eye
    k = lens / 36.0 * w
    z = q @ fw
    P = np.stack([w / 2 + k * (q @ rt) / np.maximum(z, 1e-6), h / 2 - k * (q @ up) / np.maximum(z, 1e-6), z], 1)
    Z = np.zeros((h, w))
    T = np.full((h, w), -1, np.int64)
    draw(P, f, w, h, Z, T)
    if (T <= -2).any():
        Y = np.zeros((h, w))
        front(P, f, w, h, Y)
        near = (T <= -2) & (Y > 0) & (1 / np.maximum(Y, 1e-9) - 1 / np.maximum(Z, 1e-9) < close)
        T = np.where(near, -2 - T, T)
    return T, Z


POSES = (
    "glide",
    "beat0.1",
    "beat0.3",
    "beat0.6",
    "beat0.8",
    "perch",
    "fold0.5",
    "glide/angry",
    "glide/happy",
    "glide/displeased",
    "glide/neckYaw=40",
    "glide/headPitch=20",
)
AROUND = ("hero", "heroR", "low", "q", "top", "bot", "side", "back")


def main():
    import pictures as P

    v, f, _, nn, kind, tag, W = P.load()
    items = sys.argv[1:] or [f"{p}:{c}" for p in POSES for c in AROUND]
    last, found = None, []
    for it in items:
        pose, c = it.split(":")
        if pose != last:
            v2, last = P.bend(v, f, nn, W, *P.posed(pose))[0], pose
        T, _ = view(v2, f, *P.VIEWS[c])
        bad = -2 - T[T <= -2]
        found.append((len(bad), it, T))
        if len(bad) > 12:
            which, n = np.unique(np.stack([kind[bad], tag[bad]], 1), axis=0, return_counts=True)
            print(it, len(bad), {f"kind {k} piece {t}": int(m) for (k, t), m in sorted(zip(which, n), key=lambda x: -x[1])[:4]})
    print("all", sum(n for n, _, _ in found), "in", len(found), "pictures")
    found.sort(key=lambda x: -x[0])
    I = Image.new("RGB", (1920, 1400))
    for j, (_, _, T) in enumerate(found[:4]):
        a = np.full(T.shape + (3,), (220, 228, 238), np.uint8)
        a[T >= 0] = (150 + 60 * (T[T >= 0] % 7) // 7)[:, None]
        a[nd.binary_dilation(T <= -2, iterations=2)] = (255, 0, 200)
        I.paste(Image.fromarray(a), ((j % 2) * 960, j // 2 * 700))
    I.save(work.at("holes.png"), compress_level=1)


if __name__ == "__main__":
    main()
