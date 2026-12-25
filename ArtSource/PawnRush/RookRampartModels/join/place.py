"""The rampart walk out of the generated pieces, on the grey box's own numbers, drawn in the round's light.

    python3 place.py <folder> <view>[=<picture name>] [...] [draft]

folder: wall.pkl, tower.pkl, gate.pkl, ladder.pkl (prepare.py's), floor.pkl (paving.py's), rammed.pkl (rammed.py's) and grass.png, earth.png, slabs.png,
oak.png. castle.pkl, the assembled map, is made on first use and again after every change of build.py. What has no generated piece yet is drawn in the grey
box's plain colours.
As in Unity a face that looks away from the eye is not drawn: a piece that stands inside out shows here too (PITFALLS 213).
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
import grain as GR  # noqa: E402
import ground as G  # noqa: E402
import light as L  # noqa: E402
import outfit as O  # noqa: E402
import paving as V  # noqa: E402
import soup as S  # noqa: E402
import wood as WD  # noqa: E402

MOUND = (-30.0, -2.0, 7.5, 16.5, 1.5)  # x0, x1, z0, z1, top; its ramp starts 5 m farther out
GROUND = dict(  # picture: its mean colour in the game (linear), how strong its light and dark, metres across, how far a look at it turns (radians)
    grass=((0.168, 0.283, 0.065), 1.1, 2.8, 0.35),  # the concept's fresh lawn once it went through the game's grade, its blades upright
    earth=((0.370, 0.205, 0.110), 0.7, 5.0, np.pi),
    ditch=((0.270, 0.215, 0.165), 0.8, 7.0, np.pi),  # the same earth, greyed to rock
)
# a lawn: how much taller its tufts are than in the picture, as a runner sees them at a slant; its soft light and dark: how strong, how many metres across;
# how far red, green and blue go along with light and dark (the concept's lawn: its light turns a little to yellow); how much of the tufts' light and dark
# is gone where a pixel is a third of a metre across: from afar a lawn is calm
TALL, SOFT, SWING, FADE = 1.8, (1.8, 5.0), np.array([1.3, 0.88, 1.2], np.float32), 0.7
EYE = np.array([0.3, 0.6, 0.1], np.float32)  # how light a colour is to the eye, roughly
SLOW = (1.0, 38.0)  # the slow light and dark over a wide lawn: the earth picture's own mottling, so many metres across
BLADES = (0.45, 0.12)  # how far the grass's light tips reach over the earth (metres for a tip twice as light as the mean), how soft that edge is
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
    *("knight landing mark", "siege rut", "portcullis bar", "forked pole", "ladder crew"),
)


def soft(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def ground_height(x, z):
    """the meadow and the bank of earth: the grey box's top and ramp, and steep sides a metre wide whose middle keeps to the grey box's edge, a hand to
    either side of it: heaped earth has no ruled edge"""
    x0, x1, z0, z1, top = MOUND
    ramp = np.clip((z - (z0 - 5)) / 5, 0, 1)
    ramp = ramp - 0.05 * np.sin(ramp * 2 * np.pi)  # rounded foot and shoulder, never more than 8 cm off the ramp
    stray = lambda k: 0.08 * np.sin(z * 0.8 + k) + 0.05 * np.sin(z * 2.1 + 2 * k)  # noqa: E731
    side = soft(x - x0 - stray(0.4) + 0.5) * soft(x1 - x - stray(2.1) + 0.5)
    wave = 0.035 * np.sin(x * 0.9 + 1.7 * np.sin(z * 0.6)) + 0.03 * np.sin(z * 1.3 + x * 0.35)
    return top * ramp * side + wave * ramp * side


def rolled(x, z):
    """the same for the ruts of the siege towers' wheels, from the outer wall to the middle one"""
    (xa, za), (xb, zb) = B.MIDDLE["middle E"][:2]
    d = np.full(np.broadcast(x, z).shape, np.inf)
    for tower, _ in O.SIEGE:
        end = za + (zb - za) * (tower - xa) / (xb - xa) - 3.0 + 2.6  # the wheels stand 2 m before and behind the tower's middle
        for e in (-3.2, 3.2):
            stray = 0.07 * np.sin(z * 1.3 + tower + e) + 0.05 * np.sin(z * 3.1 + 2 * e)
            broad = 0.3 + 0.05 * np.sin(z * 2.3 + e * tower)
            d = np.minimum(d, np.hypot(x - tower - e - stray, z - np.clip(z, 27.7, end)) - broad)
    return d


def earth(x, z):
    """metres to the edge of the bare earth, less than nothing on it: the bank, what slid off it, and the strip between it and the gatehouse; the ruts"""
    x0, x1, z0, z1, _ = MOUND
    corners = [(x0 - 0.4, z0 - 5), (x1 + 0.2, z0 - 5), (0.9, z0 - 3.1), (2.0, z1 + 2), (x0 - 0.4, z1 + 2)]  # behind the bank it ends under the wall
    inside, near = -np.inf, np.inf
    for (a, b), (c, d) in zip(corners, corners[1:] + corners[:1]):
        u, v = c - a, d - b
        long = np.hypot(u, v)
        inside = np.maximum(inside, ((x - a) * v - (z - b) * u) / long)  # to the right of a side is outside
        t = np.clip(((x - a) * u + (z - b) * v) / long**2, 0, 1)
        near = np.minimum(near, np.hypot(x - a - t * u, z - b - t * v))
    d = np.where(inside > 0, near, inside)
    d = d - 0.5 - 0.2 * np.sin(x * 0.55 + 0.8 * np.sin(z * 0.5)) - 0.14 * np.sin(z * 0.9 + x * 0.3) - 0.06 * np.sin(x * 1.9 - z * 1.4)
    return np.minimum(d, rolled(x, z))


def put(st, q, m):
    """m: the material, or (near, far)"""
    if isinstance(m, tuple):
        k = L.is_far(q)
        return sum(put(st, q.pick(i), n) for i, n in ((~k, m[0]), (k, m[1])) if i.any())
    st.S.add(q.P.reshape(-1, 3), np.arange(len(q) * 3).reshape(-1, 3), m, N=S.settled(q.P, q.N), UV=q.UV)
    return len(q)


def ground_picture(folder, name):
    """one of the two ordered pictures (linear), and what GROUND says of it"""
    from PIL import Image

    pic = G.linear(Image.open(os.path.join(folder, ("grass" if name == "grass" else "earth") + ".png")).convert("RGB"))
    return pic, pic.reshape(-1, 3).mean(0), GROUND[name]


def calm(px):
    """what is left of the tufts' light and dark where a pixel is px metres across: all of it up to 2 cm, 1 - FADE from 32 cm on"""
    return 1 - FADE * np.clip(np.log2(np.maximum(px, 1e-4) * 50) / 4, 0, 1)


def meadow_picture(folder, x0, x1, z0, z1, w, h, bare=False):
    """the lawn and the bank of earth as the game's shader draws them (RR_Ground.shader), in one picture seen from above, north up. bare: the ditch's floor"""
    X, Z = np.meshgrid(x0 + (np.arange(w, dtype=np.float32) + 0.5) * (x1 - x0) / w, z1 - (np.arange(h, dtype=np.float32) + 0.5) * (z1 - z0) / h)
    px = (x1 - x0) / w

    def look(name, X, Z, seed):
        pic, mean, (colour, strong, size, turn) = ground_picture(folder, name)
        c = G.scattered(pic, X, Z, size, turn, px, seed=seed)
        return (mean + (c - mean) * strong) * (np.array(colour, np.float32) / mean)

    if bare:
        return G.srgb8(look("ditch", X, Z, 2))
    light = lambda c, mean: (c @ EYE / (mean @ EYE) - 1)[..., None]  # noqa: E731
    pic, mean, (colour, strong, size, turn) = ground_picture(folder, "grass")
    high = light(G.scattered(pic, X, Z / TALL, size, turn, px, seed=1), mean)
    c = np.array(colour, np.float32) * np.maximum(1 + high * strong * calm(px) * SWING, 0)
    pic, mean, _ = ground_picture(folder, "earth")
    c = c * (1 + light(G.scattered(pic, X, Z, SOFT[1], np.pi, max(px, SOFT[1] / 32), seed=5), mean) * SOFT[0] * SWING)
    wide = G.shrunk(pic, 32)
    u, v = X / SLOW[1], Z / SLOW[1]
    at = lambda u, v: wide[((1 - v % 1) * 32).astype(int).clip(0, 31), (u % 1 * 32).astype(int).clip(0, 31)] @ EYE  # noqa: E731
    c = c * (1 + ((at(u, v) + at(v * 2.7 + 0.37, u * 2.7 + 0.37)) / (mean @ EYE) - 2) * SLOW[0])[..., None]
    k = np.clip((-earth(X, Z) - high[..., 0] * BLADES[0]) / BLADES[1] + 0.5, 0, 1)
    r, q = np.where(k.max(1) > 0)[0], np.where(k.max(0) > 0)[0]
    if len(r):
        a = (slice(r[0], r[-1] + 1), slice(q[0], q[-1] + 1))
        m = k[a][..., None]
        c[a] = c[a] * (1 - m) + look("earth", X[a], Z[a], 2) * m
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
    made = [os.path.join(HERE, n) for n in ("build.py", "wall.py", "tower.py", "paving.py")] + [
        os.path.join(folder, n + ".pkl") for n in ("wall", "tower", "gate")
    ]
    if not os.path.exists(kept) or os.path.getmtime(kept) < max(os.path.getmtime(p) for p in made):
        pickle.dump(B.Castle(have["wall"], have["tower"], have["gate"], light).all(), open(kept, "wb"))
    return pickle.load(open(kept, "rb"))


def soups(x):
    """every soup in a prepared piece, near and far"""
    if isinstance(x, S.Soup):
        yield x
    elif isinstance(x, (dict, list, tuple)):
        for v in x.values() if isinstance(x, dict) else x:
            yield from soups(v)
    elif hasattr(x, "s"):  # wall.Run
        yield x.s


def pictures(have, folder, stone=C.STONE):
    """material -> (colour picture, normal picture or None), sRGB bytes, as the game gets them: the pieces' without the bake's empty black ground,
    the stones' with their grain"""
    from PIL import Image

    floor, normal = pickle.load(open(os.path.join(folder, "floor.pkl"), "rb"))["pics"]
    seam = lambda n: dict(seams=C.SEAMS, brown=True, iron=C.IRON if n == "gate" else None)  # noqa: E731
    out = {n: (C.toward(have[n]["pics"][0], stone, **seam(n)), have[n]["pics"][1]) for n in ("wall", "tower", "gate")}
    out["rook"] = (C.toward(have["tower"]["pics"][0], C.ROOK, seams=C.SEAMS), have["tower"]["pics"][1])
    for n in ("ladder", "siege", "wheel", "planks"):
        out[n] = (C.timber(have[n]["pics"][0]), have[n]["pics"][1])
    out["knight"] = (C.carved(have["knight"]["pics"][0]), have["knight"]["pics"][1])
    out["roof"] = (C.shingles(have["roof"]["pics"][0]), C.eaves(*have["roof"]["pics"]))
    out.update({n: (C.toward(have[n]["pics"][0], code), have[n]["pics"][1]) for n, code in (("rock", C.ROCK), ("bush", C.LEAF)) if n in have})
    out = {n: L.whole(*p, B.joined(list(soups(have["tower" if n == "rook" else n])))) for n, p in out.items()}
    out["floor"] = (C.toward(floor, C.FLOOR), normal)
    out["rammed"] = pickle.load(open(os.path.join(folder, "rammed.pkl"), "rb"))[:2]  # its third picture is the game's (export.py)
    slab, edge = V.slabs(floor, normal)
    out.update({n: (C.toward(slab, c), edge) for n, c in zip(("board light", "board dark"), C.BOARD)})
    ordered = lambda n: np.asarray(Image.open(os.path.join(folder, n + ".png")).convert("RGB"))  # noqa: E731
    return WD.over(GR.over(out, have, ordered("slabs")), have, ordered("oak"))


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
    hidden = lambda n: n.startswith(COVERED) or "lower ward" in n  # noqa: E731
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
