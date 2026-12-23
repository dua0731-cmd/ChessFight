"""The front of the rampart (its first four walls) out of the generated pieces, on the grey box's own numbers, drawn in the round's light.

    python3 place.py <folder> <picture name> <view> [draft]

folder: wall.pkl, tower.pkl, gate.pkl, ladder.pkl (prepare.py's) and grass.png, earth.png, slabs.png; what is missing is left out.
Positions and sizes are RookRampartBuilder's; nothing here moves a surface that is walked on. Game frame: x east, y up, z north.
"""

import os
import pickle
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "preview")]
sys.dont_write_bytecode = True
import ground as G  # noqa: E402
import soup as S  # noqa: E402
import tower as T  # noqa: E402
import wall as W  # noqa: E402

MOUND = (-30.0, -2.0, 7.5, 16.5, 1.5)  # x0, x1, z0, z1, top; its ramp starts 5 m farther out
LADDERS = [-26.0, -22.0, -18.0, -14.0, -10.0, -6.0]
SEAMS = (0.0, 1.08, 2.36, 3.64, 4.92, 6.2, 7.1, 8.4)  # foot, four courses, collar, merlons
WALLS = {  # name: (outer face from, to, x of the first merlon along it, its last)
    "W": ((-36.0, 16.5), (0.0, 16.5), 0.0),
    "E": ((15.0, 16.5), (36.0, 16.5), 1.0),
    "W wing": ((-66.0, 37.5), (-36.0, 16.5), 2.0),
    "E wing": ((36.0, 16.5), (66.0, 37.5), 2.0),
}
TOWERS = [(-36.0, 21.75, 6.3, 11.0), (36.0, 21.75, 6.3, 11.0), (-66.0, 42.0, 7.5, 12.0), (66.0, 42.0, 7.5, 12.0)]
GATE = (0.0, 15.0, 4.5, 16.5, 8.4)


GROUND = {"grass.png": (0.125, 0.182, 0.038), "earth.png": (0.375, 0.215, 0.115)}  # mean colour, linear: the game's grass, the concept's earth
VIEWS = {  # eye, what it looks at, field of view, width : height
    "concept": ((-38.5, 2.7, -13.5), (-17.0, 5.6, 17.0), 57, 1.5),  # the picked concept's own place
    "runner": ((-15.0, 2.4, 1.0), (-14.0, 4.4, 17.0), 62, 1.78),  # as a runner sees it
    "over": ((-62.0, 26.0, -36.0), (-6.0, 1.0, 22.0), 44, 1.5),
    "join": ((-52.0, 5.5, 9.0), (-47.0, 4.2, 26.0), 50, 1.5),  # a long wall and the tower where it bends
}


def ground_height(x, z):
    """the meadow and the bank of earth: soft shoulders, the grey box's top and ramp"""
    x0, x1, z0, z1, top = MOUND
    ramp = np.clip((z - (z0 - 5)) / 5, 0, 1)
    ramp = ramp - 0.05 * np.sin(ramp * 2 * np.pi)  # rounded foot and shoulder, never more than 8 cm off the ramp
    s = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))  # noqa: E731
    side = s((x - x0 + 0.1) / 0.9) * s((x1 + 0.1 - x) / 0.9)
    wave = 0.035 * np.sin(x * 0.9 + 1.7 * np.sin(z * 0.6)) + 0.03 * np.sin(z * 1.3 + x * 0.35)
    return top * ramp * side + wave * ramp * side


def earth(x, z):
    """1 on the bank and on the way from the entry to it, 0 on the lawn; ragged at its edge"""
    x0, x1, z0, z1, _ = MOUND
    d = np.maximum(np.maximum(x0 - x, x - x1), np.maximum(z0 - 5.2 - z, z - z1 - 2))
    d = d + 0.25 * np.sin(x * 1.7 + 0.6 * np.sin(z * 2.1)) + 0.18 * np.sin(z * 2.6 + x)
    return np.clip(0.5 - d / 0.8, 0, 1)


def at(q, x, y, z, yaw=0.0):
    """a piece to its place in the game, facing south at yaw 0; yaw in degrees, clockwise from above as in Unity"""
    M = S.turn(-yaw).astype(np.float32)
    return S.Soup(q.P @ M.T + np.array([x, y, -z], np.float32), q.N @ M.T, q.UV)


def walk(st, m, name, tile=4.0):
    """the slabs of the wall walk and the wall's inner face, plain planes with the slab picture on them"""
    p, q, _ = WALLS[name]
    length, yaw = along(p, q)
    P = np.array([(x, 6.01, -z) for z in (1.35, 10.5) for x in (0, length)] + [(x, y, -10.5) for y in (6.01, -0.5) for x in (0, length)], np.float32)
    T = np.array([(0, 1, 3), (0, 3, 2), (5, 4, 6), (5, 6, 7)])
    uv = np.concatenate([np.stack([P[:4, 0], P[:4, 2]], 1), np.stack([P[4:, 0], P[4:, 1]], 1)]) / tile
    st.S.add(P @ S.turn(-yaw).astype(np.float32).T + np.array([p[0], 0, -p[1]], np.float32), T, m, UV=uv)


def along(p, q):
    """length and yaw of a wall whose outer face runs from p to q (seen from outside: left to right)"""
    d = np.array(q) - np.array(p)
    return float(np.hypot(*d)), float(np.degrees(np.arctan2(-d[1], d[0])))


def curtain(parts, name, seed, mound=True):
    """the outside of one curtain wall in its place: foot roll, four courses, collar, merlons"""
    p, q, first = WALLS[name]
    length, yaw = along(p, q)
    rng = np.random.default_rng(seed)
    both = lambda a: a + [r.turned() for r in a]  # noqa: E731
    rows, used, below = [], [], ()
    x0, x1 = -0.3, length + 0.3  # the ends lie inside the towers and the gate
    foot = both(parts["foot"])
    on_bank = name == "W" and mound
    laid, below, _ = W.lay(foot, x0, x1, (), (), rng)
    rows.append((laid, SEAMS[2] - SEAMS[1] if on_bank else 0.0))  # on the bank the foot roll takes the lowest course's place, a hand deep in the earth
    for i in range(1 if on_bank else 0, 4):
        laid, below, mine = W.lay(both(parts["courses"]), x0, x1, below, used, rng)
        used = (used + mine)[-60:]
        rows.append((laid, SEAMS[1 + i]))
    laid, _, _ = W.lay(both(parts["collar"]), x0, x1, below, (), rng)
    rows.append((laid, SEAMS[5]))
    s = W.build(rows, x0, x1)
    last = -1
    for x in np.arange(first, length + 0.01, 4.0):
        k = int(rng.choice([j for j in range(2 * len(parts["merlons"])) if j != last]))
        m, last = parts["merlons"][k // 2], k
        m = m.mirrored() if k % 2 else m
        s = s + S.Soup(m.P + np.array([x, SEAMS[6], 0], np.float32), m.N, m.UV)
    # x along the wall from p, z = 0 its outer face
    c = at(s, 0, 0, 0, yaw)
    c.P = c.P + np.array([p[0], 0, -p[1]], np.float32)
    return c


def coat(st, pics, gain=(1, 1, 1)):
    """a piece's colour and normals as a material"""
    base, normal = pics[:2]
    im = base if tuple(gain) == (1, 1, 1) else G.srgb8(G.linear(base) * np.array(gain, np.float32))
    st.keep = getattr(st, "keep", []) + [im, normal]  # the scene knows its pictures by their id
    return st.S.mat(rough=0.85, spec=0.35, plainb=0.7, tex=st.S.tex(im), ntex=st.S.tex(normal, srgb=False))


def put(st, q, m):
    st.S.add(q.P.reshape(-1, 3), np.arange(len(q) * 3).reshape(-1, 3), m, N=q.N, UV=q.UV)
    return len(q)


def meadow(st, folder, x0=-90.0, x1=90.0, z0=-40.0, z1=62.0, px=0.05, step=0.3):
    """lawn and bank of earth out of the two ordered pictures, without a repeat to be seen, as bright as the game's own ground (GROUND)"""

    def pic(n):
        c = G.linear(Image.open(os.path.join(folder, n)).convert("RGB"))
        return c * (np.array(GROUND[n]) / c.reshape(-1, 3).mean(0)).astype(np.float32)

    w, h = int((x1 - x0) / px), int((z1 - z0) / px)
    X, Z = np.meshgrid(x0 + (np.arange(w, dtype=np.float32) + 0.5) * px, z1 - (np.arange(h, dtype=np.float32) + 0.5) * px)
    c = G.scattered(pic("grass.png"), X, Z, 5.0)
    k = earth(X, Z)
    r = np.where(k.max(1) > 0)[0]
    q = np.where(k.max(0) > 0)[0]
    a = (slice(r[0], r[-1] + 1), slice(q[0], q[-1] + 1))
    e = G.scattered(pic("earth.png"), X[a], Z[a], 5.0, seed=2)
    lum = c[a].mean(-1)
    m = np.clip((k[a] + (lum / lum.mean() - 1) * 0.3 - 0.5) / 0.2 + 0.5, 0, 1)[..., None]
    c[a] = c[a] * (1 - m) + e * m
    im = G.srgb8(c)
    st.keep = getattr(st, "keep", []) + [im]
    nx, nz = int((x1 - x0) / step) + 1, int((z1 - z0) / step) + 1
    X, Z = np.meshgrid(np.linspace(x0, x1, nx), np.linspace(z0, z1, nz))
    d = 0.05
    N = np.stack(
        [(ground_height(X - d, Z) - ground_height(X + d, Z)) / (2 * d), np.ones_like(X), (ground_height(X, Z + d) - ground_height(X, Z - d)) / (2 * d)], -1
    )
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    P = np.stack([X, ground_height(X, Z), -Z], -1)
    i = (np.arange(nz - 1)[:, None] * nx + np.arange(nx - 1)).ravel()
    tri = np.concatenate([np.stack([i, i + 1, i + nx + 1], 1), np.stack([i, i + nx + 1, i + nx], 1)])
    uv = np.stack([(X - x0) / (x1 - x0), (Z - z0) / (z1 - z0)], -1)
    st.S.add(P.reshape(-1, 3), tri, st.S.mat(rough=0.95, spec=0.1, plainb=0.8, tex=st.S.tex(im)), N=N.reshape(-1, 3), UV=uv.reshape(-1, 2))
    far = st.S.mat(rough=0.95, spec=0.1, plainb=0.8)
    st.S.add(
        [(-900, -0.06, -900), (900, -0.06, -900), (900, -0.06, 900), (-900, -0.06, 900)], [(0, 2, 1), (0, 3, 2)], far, color=c[:200].reshape(-1, 3).mean(0)
    )


def leaning(q, x):
    """a ladder (upright, foot at y 0) against the wall, as the grey box leans it"""
    a = np.arctan2(16.6 - 14.94, 7.68 - 1.5)
    M = np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]], np.float32)
    return S.Soup(q.P @ M.T + np.array([x, 1.5, -14.94], np.float32), q.N @ M.T, q.UV)


def scene(st, folder, gain=(1, 1, 1)):
    """-> triangles of every kind of piece"""

    def have(n):
        p = os.path.join(folder, n + ".pkl")
        return pickle.load(open(p, "rb")) if os.path.exists(p) else None

    count = {}
    if os.path.exists(os.path.join(folder, "grass.png")):
        meadow(st, folder)
    wall, tower, gate, ladder = (have(n) for n in ("wall", "tower", "gate", "ladder"))
    if wall:
        m = coat(st, wall["pics"], gain=gain)
        count["walls"] = sum(put(st, curtain(wall["parts"], n, 11 + i), m) for i, n in enumerate(WALLS))
        if os.path.exists(os.path.join(folder, "slabs.png")):
            slab = np.asarray(Image.open(os.path.join(folder, "slabs.png")).convert("RGB"))
            st.keep.append(slab)
            ms = st.S.mat(rough=0.9, spec=0.2, plainb=0.7, tex=st.S.tex(slab))
            for n in WALLS:
                walk(st, ms, n)
    if tower:
        m = coat(st, tower["pics"], gain=gain)
        count["towers"] = 0
        for i, (x, z, r, top) in enumerate(TOWERS):
            k = r / 6.3
            q, f = T.stack(tower["foot"], tower["courses"], tower["crown"], (top + 1.4) / k, seed=5 + i)
            count["towers"] += put(st, S.Soup(q.P * np.float32(k) + np.array([x, 0, -z], np.float32), q.N, q.UV), m)
    if gate:
        count["gate"] = put(st, at(gate["soup"], GATE[0], 0, GATE[2]), coat(st, gate["pics"], gain=gain))
    if ladder:
        m = coat(st, ladder["pics"])
        count["ladders"] = sum(put(st, leaning(ladder["soup"].mirrored() if i % 2 else ladder["soup"], x), m) for i, x in enumerate(LADDERS))
    return count


if __name__ == "__main__":
    from paths import out
    from stage import Stage

    folder, name, view = sys.argv[1:4]
    eye, look, fov, shape = VIEWS[view]
    wide = 1000 if "draft" in sys.argv else 1600
    st = Stage()
    print(scene(st, folder))
    st.ingame(out(name), eye, look, fov, (wide, int(wide / shape)), 8 if "draft" in sys.argv else 24, fill=(0.80, 0.66, 0.50))
