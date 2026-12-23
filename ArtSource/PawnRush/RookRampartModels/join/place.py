"""The rampart walk out of the generated pieces, on the grey box's own numbers, drawn in the round's light.

    python3 place.py <folder> <view>[=<picture name>] [...] [draft]

folder: wall.pkl, tower.pkl, gate.pkl, ladder.pkl (prepare.py's) and grass.png, earth.png, slabs.png. castle.pkl, the assembled map, is made on first use
and again after every change of build.py. What has no generated piece yet is drawn in the grey box's plain colours.
"""

import os
import pickle
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "preview")]
sys.dont_write_bytecode = True
import build as B  # noqa: E402
import colour as C  # noqa: E402
import ground as G  # noqa: E402
import soup as S  # noqa: E402

MOUND = (-30.0, -2.0, 7.5, 16.5, 1.5)  # x0, x1, z0, z1, top; its ramp starts 5 m farther out
LADDERS = [-26.0, -22.0, -18.0, -14.0, -10.0, -6.0]
GROUND = {"grass.png": (0.125, 0.182, 0.038), "earth.png": (0.375, 0.215, 0.115)}  # mean colour, linear: the game's grass, the concept's earth
VIEWS = {  # eye, what it looks at, field of view, width : height
    "concept": ((-38.5, 2.7, -13.5), (-17.0, 5.6, 17.0), 57, 1.5),  # the picked concept's own place
    "runner": ((-15.0, 2.4, 1.0), (-14.0, 4.4, 17.0), 62, 1.78),  # as a runner sees it
    "over": ((-62.0, 26.0, -36.0), (-6.0, 1.0, 22.0), 44, 1.5),
    "join": ((-52.0, 5.5, 9.0), (-47.0, 4.2, 26.0), 50, 1.5),  # a long wall and the tower where it bends
    "whole": ((-116.0, 46.0, -50.0), (-15.0, 3.0, 55.0), 40, 1.5),
    "yard": ((8.0, 9.0, 20.0), (24.0, 9.0, 60.0), 60, 1.5),  # from the first wall to the siege towers and the middle wall
    "board": ((-19.0, 17.5, 66.0), (8.0, 14.0, 72.0), 60, 1.5),  # the great tower's roof
    "cranes": ((-30.0, 17.5, 74.0), (-41.0, 18.0, 104.0), 62, 1.5),  # from the middle wall to the inner one
    "house": ((-40.0, 25.5, 109.0), (-13.0, 26.5, 112.0), 60, 1.5),  # from the inner wall to the gatehouse and its banner
    "keep": ((-5.0, 33.0, 112.0), (0.0, 32.0, 147.0), 60, 1.5),  # from the roof to the keep
}
COVERED = (
    "outer wall",
    "outer gate",
    "middle wall",
    "inner wall",
    "round tower",
    "great tower",
    "inner gatehouse",
    "gatehouse",
    "keep",
    "siege ladder",
    "siege mound",
)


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


def coat(st, pics, code=None):
    """a piece's colour and normals as a material"""
    base, normal = pics[:2]
    im = C.toward(base, code) if code else base
    st.keep = getattr(st, "keep", []) + [im, normal]  # the scene knows its pictures by their id
    return st.S.mat(rough=0.85, spec=0.35, plainb=0.7, tex=st.S.tex(im), ntex=st.S.tex(normal, srgb=False))


def put(st, q, m):
    st.S.add(q.P.reshape(-1, 3), np.arange(len(q) * 3).reshape(-1, 3), m, N=q.N, UV=q.UV)
    return len(q)


def meadow(st, folder, x0=-69.0, x1=69.0, z0=-40.0, z1=74.0, px=0.05, step=0.3):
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


def leaning(q, x):
    """a ladder (upright, foot at y 0) against the wall, as the grey box leans it"""
    a = np.arctan2(16.6 - 14.94, 7.68 - 1.5)
    M = np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]], np.float32)
    return S.Soup(q.P @ M.T + np.array([x, 1.5, -14.94], np.float32), q.N @ M.T, q.UV)


def castle(folder, have, light=False):
    """the assembled map, kept until build.py or a piece changes"""
    kept = os.path.join(folder, "castle_far.pkl" if light else "castle.pkl")
    made = [os.path.join(HERE, n) for n in ("build.py", "wall.py", "tower.py")] + [os.path.join(folder, n + ".pkl") for n in ("wall", "tower", "gate")]
    if not os.path.exists(kept) or os.path.getmtime(kept) < max(os.path.getmtime(p) for p in made):
        pickle.dump(B.Castle(have["wall"], have["tower"], have["gate"], light).all(), open(kept, "wb"))
    return pickle.load(open(kept, "rb"))


def scene(st, folder, stone=C.STONE, light=False):
    """-> triangles of every kind of piece"""
    import greybox

    have = {n: pickle.load(open(os.path.join(folder, n + ".pkl"), "rb")) for n in ("wall", "tower", "gate", "ladder")}
    meadow(st, folder)
    greybox.gorges(st)
    greybox.draw(st, lambda s: greybox.place(s) and not s["name"].startswith(COVERED) and "lower ward" not in s["name"])
    slab = C.toward(np.asarray(Image.open(os.path.join(folder, "slabs.png")).convert("RGB")), stone)
    st.keep.append(slab)
    mats = {n: coat(st, have[n]["pics"], stone) for n in ("wall", "tower", "gate")}
    mats["slabs"] = st.S.mat(rough=0.9, spec=0.2, plainb=0.7, tex=st.S.tex(slab))
    count = {}
    for name, (m, s) in castle(folder, have, light).items():
        if m == "dark":
            st.S.add(s.P.reshape(-1, 3), np.arange(len(s) * 3).reshape(-1, 3), st.plain, N=s.N, color=C.of(stone) * 0.35)
        else:
            count[m] = count.get(m, 0) + put(st, s, mats[m])
    m = coat(st, have["ladder"]["pics"], C.WOOD)
    q = have["ladder"]["far" if light else "soup"]
    count["ladders"] = sum(put(st, leaning(q.mirrored() if i % 2 else q, x), m) for i, x in enumerate(LADDERS))
    return count


if __name__ == "__main__":
    from paths import out
    from stage import Stage

    folder, *views = [a for a in sys.argv[1:] if a not in ("draft", "far")]
    wide = 1000 if "draft" in sys.argv else 1600
    st = Stage()
    print(scene(st, folder, light="far" in sys.argv))
    for v in views:
        view, _, name = v.partition("=")
        eye, look, fov, shape = VIEWS[view]
        st.ingame(out(name or view), eye, look, fov, (wide, int(wide / shape)), 8 if "draft" in sys.argv else 24, fill=(0.80, 0.66, 0.50))
