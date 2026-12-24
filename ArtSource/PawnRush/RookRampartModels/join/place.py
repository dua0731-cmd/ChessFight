"""The rampart walk out of the generated pieces, on the grey box's own numbers, drawn in the round's light.

    python3 place.py <folder> <view>[=<picture name>] [...] [draft]

folder: wall.pkl, tower.pkl, gate.pkl, ladder.pkl (prepare.py's) and grass.png, earth.png, slabs.png. castle.pkl, the assembled map, is made on first use
and again after every change of build.py. What has no generated piece yet is drawn in the grey box's plain colours.
As in Unity a face that looks away from the eye is not drawn: a piece that stands inside out shows here too (PITFALLS 198).
"""

import os
import pickle
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "preview")]
sys.dont_write_bytecode = True
import build as B  # noqa: E402
import colour as C  # noqa: E402
import ground as G  # noqa: E402
import light as L  # noqa: E402
import outfit as O  # noqa: E402

MOUND = (-30.0, -2.0, 7.5, 16.5, 1.5)  # x0, x1, z0, z1, top; its ramp starts 5 m farther out
GROUND = {"grass.png": (0.135, 0.230, 0.043), "earth.png": (0.350, 0.225, 0.140)}  # mean colour, linear: the concept's fresh lawn and its earth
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
COVERED = (  # the grey box's own names, without their "RR "
    *("outer wall", "outer gate", "middle wall", "inner wall", "round tower", "great tower", "inner gatehouse", "gatehouse", "keep", "board square"),
    *("siege ladder", "siege mound", "siege tower", "trapdoor", "drill rook", "gantry", "rook crane", "knight crane", "knight base", "knight body"),
    *("knight neck", "knight head", "knight ear", "knight mane", "treadwheel", "banner ledge", "rook defender", "murder holes"),
)
SEEN = ("siege tower A crew", "siege tower B crew", "treadwheel worker", "rook crane chain", "knight crane cable")  # under a covered name, but still drawn


def ground_height(x, z):
    """the meadow and the bank of earth: soft shoulders, the grey box's top and ramp"""
    x0, x1, z0, z1, top = MOUND
    ramp = np.clip((z - (z0 - 5)) / 5, 0, 1)
    ramp = ramp - 0.05 * np.sin(ramp * 2 * np.pi)  # rounded foot and shoulder, never more than 8 cm off the ramp
    s = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))  # noqa: E731
    side = s((x - x0 + 0.45) / 0.6) * s((x1 + 0.45 - x) / 0.6)  # the bank's steep sides, just outside the grey box's edge
    wave = 0.035 * np.sin(x * 0.9 + 1.7 * np.sin(z * 0.6)) + 0.03 * np.sin(z * 1.3 + x * 0.35)
    return top * ramp * side + wave * ramp * side


def earth(x, z):
    """1 on the bank and on the way from the entry to it, 0 on the lawn; ragged at its edge"""
    x0, x1, z0, z1, _ = MOUND
    d = np.maximum(np.maximum(x0 - x, x - x1) - 1.0, np.maximum(z0 - 5.2 - z, z - z1 - 2))  # the bank's steep sides are earth down to their foot
    d = d + 0.25 * np.sin(x * 1.7 + 0.6 * np.sin(z * 2.1)) + 0.18 * np.sin(z * 2.6 + x)
    return np.clip(0.5 - d / 0.8, 0, 1)


def put(st, q, m):
    """m: the material, or (near, far)"""
    if isinstance(m, tuple):
        k = L.is_far(q)
        return sum(put(st, q.pick(i), n) for i, n in ((~k, m[0]), (k, m[1])) if i.any())
    st.S.add(q.P.reshape(-1, 3), np.arange(len(q) * 3).reshape(-1, 3), m, N=S.settled(q.P, q.N), UV=q.UV)
    return len(q)


def meadow_picture(folder, x0, x1, z0, z1, w, h, bare=False):
    """lawn and bank of earth out of the two ordered pictures, without a repeat to be seen, as bright as the game's own ground (GROUND); north is up.
    bare: earth alone, greyed to rock (the ditch)"""

    from PIL import Image

    def pic(n, mean):
        c = G.linear(Image.open(os.path.join(folder, n)).convert("RGB"))
        return c * (np.array(mean) / c.reshape(-1, 3).mean(0)).astype(np.float32)

    X, Z = np.meshgrid(x0 + (np.arange(w, dtype=np.float32) + 0.5) * (x1 - x0) / w, z1 - (np.arange(h, dtype=np.float32) + 0.5) * (z1 - z0) / h)
    if bare:
        return G.srgb8(G.scattered(pic("earth.png", (0.27, 0.215, 0.165)), X, Z, 7.0, seed=5))
    c = G.scattered(pic("grass.png", GROUND["grass.png"]), X, Z, 5.0)
    k = earth(X, Z)
    r = np.where(k.max(1) > 0)[0]
    q = np.where(k.max(0) > 0)[0]
    if len(r):
        a = (slice(r[0], r[-1] + 1), slice(q[0], q[-1] + 1))
        e = G.scattered(pic("earth.png", GROUND["earth.png"]), X[a], Z[a], 5.0, seed=2)
        lum = c[a].mean(-1)
        m = np.clip((k[a] + (lum / lum.mean() - 1) * 0.3 - 0.5) / 0.2 + 0.5, 0, 1)[..., None]
        c[a] = c[a] * (1 - m) + e * m
    return G.srgb8(c)


def meadow(st, folder, x0=-69.0, x1=69.0, z0=-40.0, z1=74.0, px=0.05, step=0.3):
    im = meadow_picture(folder, x0, x1, z0, z1, int((x1 - x0) / px), int((z1 - z0) / px))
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


def castle(folder, have, light=False):
    """the assembled map, kept until build.py or a piece changes"""
    kept = os.path.join(folder, "castle_far.pkl" if light else "castle.pkl")
    made = [os.path.join(HERE, n) for n in ("build.py", "wall.py", "tower.py")] + [os.path.join(folder, n + ".pkl") for n in ("wall", "tower", "gate")]
    if not os.path.exists(kept) or os.path.getmtime(kept) < max(os.path.getmtime(p) for p in made):
        pickle.dump(B.Castle(have["wall"], have["tower"], have["gate"], light).all(), open(kept, "wb"))
    return pickle.load(open(kept, "rb"))


def pictures(have, folder, stone=C.STONE):
    """material -> (colour picture, normal picture or None), sRGB bytes, as the game gets them: the pieces' without the bake's empty black ground"""
    from PIL import Image

    slab = np.asarray(Image.open(os.path.join(folder, "slabs.png")).convert("RGB"))
    out = {n: (C.toward(have[n]["pics"][0], stone), have[n]["pics"][1]) for n in ("wall", "tower", "gate")}
    out["rook"] = (C.toward(have["tower"]["pics"][0], C.ROOK), have["tower"]["pics"][1])
    for n in ("ladder", "siege", "wheel", "planks"):
        out[n] = (C.timber(have[n]["pics"][0]), have[n]["pics"][1])
    out["knight"] = (C.calmer(have["knight"]["pics"][0], 0.5), have["knight"]["pics"][1])
    out["roof"] = (C.shingles(have["roof"]["pics"][0]), have["roof"]["pics"][1])
    out = {n: L.whole(*p) for n, p in out.items()}
    out["slabs"] = (C.toward(slab, stone), None)
    for n, c in zip(("board light", "board dark"), C.BOARD):
        out[n] = (C.toward(slab, c), None)
    return out


def facing(s, eye):
    """the faces that look at the eye (x east, y up, z north): the game does not draw the others"""
    a, b, c = s.P[:, 0], s.P[:, 1], s.P[:, 2]
    return s.pick(((a - np.array([eye[0], eye[1], -eye[2]], np.float32)) * np.cross(b - a, c - a)).sum(1) < 0)


def scene(st, folder, stone=C.STONE, light=False, eye=None):
    """-> triangles of every material; eye: only the faces that look at it"""
    import greybox

    have = {
        n: pickle.load(open(os.path.join(folder, n + ".pkl"), "rb")) for n in ("wall", "tower", "gate", "ladder", "siege", "knight", "wheel", "planks", "roof")
    }
    meadow(st, folder)
    greybox.gorges(st)
    hidden = lambda n: (n.startswith(COVERED) and not n.startswith(SEEN)) or "lower ward" in n  # noqa: E731
    greybox.draw(st, lambda s: greybox.place(s) and not hidden(s["name"]))
    mats = {}
    for n, (im, normal) in pictures(have, folder, stone).items():
        st.keep = getattr(st, "keep", []) + [im, normal]  # the scene knows its pictures by their id
        t = st.S.tex(im)
        mats[n] = st.S.mat(rough=0.85, spec=0.35, plainb=0.7, tex=t)
        if normal is not None:
            mats[n] = (st.S.mat(rough=0.85, spec=0.35, plainb=0.7, tex=t, ntex=st.S.tex(normal, srgb=False)), mats[n])
    count = {}
    all_ = list(castle(folder, have, light).values()) + list(O.statics(have, light).values()) + O.standing(O.devices(have)[1 if light else 0]) + B.board()
    for m, s in all_:
        s = facing(s, eye) if eye else s
        if not len(s):
            continue
        if m == "dark":
            st.S.add(s.P.reshape(-1, 3), np.arange(len(s) * 3).reshape(-1, 3), st.plain, N=s.N, color=C.of(stone) * 0.35)
        else:
            count[m] = count.get(m, 0) + put(st, s, mats[m])
    return count


if __name__ == "__main__":
    from paths import out
    from stage import Stage

    folder, *views = [a for a in sys.argv[1:] if a not in ("draft", "far")]
    wide = 1000 if "draft" in sys.argv else 1600
    for v in views:
        view, _, name = v.partition("=")
        eye, look, fov, shape = VIEWS[view]
        st = Stage()
        print(view, scene(st, folder, light="far" in sys.argv, eye=eye))
        st.ingame(out(name or view), eye, look, fov, (wide, int(wide / shape)), 8 if "draft" in sys.argv else 24, fill=(0.80, 0.66, 0.50))
