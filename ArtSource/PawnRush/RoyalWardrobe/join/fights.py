"""Where two faces lie in each other and would flicker in the game: draws a view the way quicklook.py does and marks in magenta what has a second face, turned to the eye as well, less
than 6 mm behind it. Lists the pairs, the biggest first.

    python fights.py VIEW[,VIEW...]      <work>/game/look/z_<view>.jpg
"""

import math
import sys

import numpy as np
import place as P
import quicklook as K
from grey import Grey
from numba import njit, prange
from PIL import Image
from where import out

GAP = 0.006


@njit(fastmath=True, parallel=True, cache=True)
def _second(V, group, W, H, near, d1, t1, d2, t2):
    """two layers: the nearest face of a pixel and the nearest one of another group behind it; only faces turned to the eye. V: x, y on the screen (already divided), 1 / distance"""
    bands = 32
    for q in prange(bands):
        y0_, y1_ = q * H // bands, (q + 1) * H // bands
        for t in range(len(V)):
            ax, ay, aw, bx, by, bw, ex, ey, ew = V[t, 0, 0], V[t, 0, 1], V[t, 0, 2], V[t, 1, 0], V[t, 1, 1], V[t, 1, 2], V[t, 2, 0], V[t, 2, 1], V[t, 2, 2]
            if aw <= 0 or bw <= 0 or ew <= 0 or max(ay, by, ey) < y0_ - 1 or min(ay, by, ey) > y1_ + 1:
                continue
            area = (bx - ax) * (ey - ay) - (ex - ax) * (by - ay)
            if area >= 0.0:
                continue
            x0, x1 = max(int(math.floor(min(ax, bx, ex) - 0.5)), 0), min(int(math.ceil(max(ax, bx, ex) + 0.5)), W - 1)
            y0, y1 = max(int(math.floor(min(ay, by, ey) - 0.5)), y0_), min(int(math.ceil(max(ay, by, ey) + 0.5)), y1_ - 1)
            for y in range(y0, y1 + 1):
                qy = y + 0.5
                for x in range(x0, x1 + 1):
                    qx = x + 0.5
                    l0 = ((bx - qx) * (ey - qy) - (ex - qx) * (by - qy)) / area
                    l1 = ((ex - qx) * (ay - qy) - (ax - qx) * (ey - qy)) / area
                    l2 = 1.0 - l0 - l1
                    if l0 < 0 or l1 < 0 or l2 < 0:
                        continue
                    w = l0 * aw + l1 * bw + l2 * ew
                    if w > d1[y, x]:
                        if t1[y, x] >= 0 and group[t1[y, x]] != group[t]:
                            d2[y, x], t2[y, x] = d1[y, x], t1[y, x]
                        d1[y, x], t1[y, x] = w, t
                    elif w > d2[y, x] and group[t1[y, x]] != group[t]:
                        d2[y, x], t2[y, x] = w, t


def heap(g, eye, reach=45.0):
    """all near copies with a number for every model part and place"""
    P_, G_, names = [], [], []
    for name, book, turn, at in K.rows(g):
        close = np.linalg.norm(at - eye) < reach or name in ("floor", "skin", "roof", "landing", "table") or name.startswith(("cove", "chest_", "terraces", "iron_board", "robe_", "trunk"))
        for m, s in (K.copy(book, name, "near") or []) if close else []:
            q = s.P @ turn.T.astype(np.float32) + at.astype(np.float32)
            P_.append(q[:, ::-1] if np.linalg.det(turn) < 0 else q)
            G_.append(np.full(len(s), len(names), np.int32))
            names.append("%s/%s" % (name, m))
    for m, s in K.left(g).items():
        P_.append(s.P.astype(np.float32))
        G_.append(np.full(len(s), len(names), np.int32))
        names.append(m)
    return np.concatenate(P_), np.concatenate(G_), names


def find(g, view, size=(1600, 900)):
    eye, to, fov, *cut = K.VIEWS[view]
    eye, to = np.array(eye, float), np.array(to, float)
    W, H = size
    f = (to - eye) / np.linalg.norm(to - eye)
    r = np.cross(f, (0, 1.0, 0) if abs(f[1]) < 0.999 else (0, 0, -1.0))
    r /= np.linalg.norm(r)
    u = np.cross(r, f)
    P3, G, names = heap(g, eye)
    V = (P3 - eye.astype(np.float32)) @ np.stack([r, u, f]).astype(np.float32).T
    near = cut[0] if cut else 0.05
    ok = (V[:, :, 2] > near).all(1)
    fx = W / 2 / math.tan(math.radians(fov) / 2)
    S_ = np.zeros_like(V, np.float32)
    w = 1 / np.maximum(V[..., 2], 1e-6)
    S_[..., 0], S_[..., 1], S_[..., 2] = W / 2 + fx * V[..., 0] * w, H / 2 - fx * V[..., 1] * w, np.where(ok[:, None], w, -1)
    d1, d2 = np.zeros((H, W), np.float32), np.zeros((H, W), np.float32)
    t1, t2 = np.full((H, W), -1, np.int32), np.full((H, W), -1, np.int32)
    _second(S_, G, W, H, near, d1, t1, d2, t2)
    n = np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    both = (t1 >= 0) & (t2 >= 0)
    D1, D2 = 1 / np.maximum(d1, 1e-6), 1 / np.maximum(d2, 1e-6)
    slant = np.abs((n[t1] * ((P3[t1, 0] - eye) / np.maximum(np.linalg.norm(P3[t1, 0] - eye, axis=-1, keepdims=True), 1e-6))).sum(-1))
    bad = both & ((D2 - D1) * np.maximum(slant, 0.02) < GAP) & ((n[t1] * n[t2]).sum(-1) > 0.98)
    y, x = np.nonzero(bad)
    pairs = {}
    for a, b, yy, xx in zip(G[t1[y, x]], G[t2[y, x]], y, x):
        k = tuple(sorted((names[a].split("/")[0] + "/" + names[a].split("/")[-1], names[b])))
        e = pairs.setdefault(k, [0, None])
        e[0] += 1
        if e[1] is None:
            e[1] = np.round(P3[t1[yy, xx]].mean(0), 2)
    shade = np.where(t1 >= 0, 70 + 150 * np.clip(np.abs((n[t1] * (0.4, 0.7, 0.59)).sum(-1)), 0, 1), 255)
    img = np.repeat(shade[..., None], 3, -1).astype(np.uint8)
    img[bad] = (255, 0, 255)
    Image.fromarray(img).save(out("look/z_" + view + ".jpg"), quality=88)
    print(view, "%.2f %% of the picture" % (100 * bad.mean()))
    for k, (c, at) in sorted(pairs.items(), key=lambda q: -q[1][0])[:14]:
        if c > 40:
            print("   %6d  %-34s %-34s near %s" % (c, *k, at))


if __name__ == "__main__":
    g = Grey()
    for v in sys.argv[1].split(","):
        find(g, v)
