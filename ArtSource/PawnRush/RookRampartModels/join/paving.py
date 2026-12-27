"""The castle's floors, laid of single stones as its walls are.

One picture of slabs that repeats every 4 m shows: the same five rows over and over, painted edges that no light changes, stones cut off wherever a floor
ends. Here a slab is a block of the generated wall seen from the front and laid on its back. bake() puts the wall's 24 blocks side by side into one picture:
their own colour, with the soft clouds of the ordered picture of slabs, and their own shape as a normal picture. The rules only lay them: rows along a floor,
one a little wider than the next, whole stones up to every edge, no joint beside one of the row before. Two triangles a stone, the same near and far.

    python3 paving.py <folder of the pickles, with slabs.png> <the generated wall's .glb>          writes floor.pkl there
"""

import numpy as np
import soup as S

COURSE = 1.28  # how high a block of the wall is
JOINTS = (  # where the generated wall's four courses have their joints (prepare.wall), the outermost at real grooves (wall.between_grooves)
    (-6.197, -4.599, -1.999, -0.169, 2.691, 4.261, 6.253),
    (-6.196, -4.018, -2.458, 0.172, 1.670, 3.632, 6.254),
    (-6.196, -4.589, -1.999, -0.169, 2.691, 4.261, 6.254),
    (-6.188, -4.019, -2.459, 0.171, 1.661, 3.631, 6.252),
)
SHELVES = ((0, 2, 3, 5), (7, 8, 11, 21), (12, 14, 15, 17), (9, 19, 20, 23), (6, 13, 16, 22), (1, 4, 10, 18))  # which blocks lie side by side in it
PX, SIZE, RIM = 238, 2048, 8  # the picture: points to a metre of the wall, its size, how far a block's edge goes on beyond its joints
WIDE = 0.94  # about how wide a row of slabs is: the blocks lie a quarter smaller in a floor than they stand in the wall
APART = 0.24  # no joint nearer than this to one of the row before
WORN = 0.75  # how much of the blocks' roundness is left where people walk
SPAN = 7.2  # metres: how large the picture of rammed stone lies (rammed.py)
ASLANT = np.array([0.5, 0.62]) / np.hypot(0.5, 0.62)  # which way up it lies: east and north, aslant to every wall
SQUARE = 3.6  # how wide a square of the drill square is: one slab
GROOVE = 0.017  # a slab's edge begins this far beside the joint, where the groove is darkest: its bottom would be a light line along every seam
CLOUDS = [(0.152, 0.722, 0.003, 0.192), (0.309, 0.783, 0.201, 0.392), (0.121, 0.576, 0.401, 0.592), (0.294, 0.724, 0.601, 0.793), (0.501, 0.905, 0.802, 0.993)]

LONG = np.array([b - a for row in JOINTS for a, b in zip(row, row[1:])])


def _places():
    """every block's place in the picture: (u0, v0, u1, v1), v up"""
    out = np.zeros((len(LONG), 4))
    high = int(round(COURSE * PX))
    for k, shelf in enumerate(SHELVES):
        x, y = RIM, RIM + k * (high + 2 * RIM)
        for i in shelf:
            w = int(round(LONG[i] * PX))
            out[i] = x, SIZE - y - high, x + w, SIZE - y
            x += w + 2 * RIM
        assert x - RIM <= SIZE and y + high <= SIZE
    return out / SIZE


PLACES = _places()
PLAIN = (PLACES[3, :2] + PLACES[3, 2:]) / 2  # a point in the middle of a block


def _row(length, large, before, rng, tries=48):
    """blocks side by side over `length` -> (which, the lines between them). large: their size against the wall's; before: (which, lines) of the row before"""
    best = None
    for _ in range(tries):
        on, x = [], 0.0
        while x < length:
            i = int(rng.integers(len(LONG)))
            if i in on[-5:] or (i in before[0] and rng.random() < 0.85):
                continue
            on.append(i)
            x += LONG[i] * large
        if len(on) > 1 and x - length > LONG[on[-1]] * large / 2:
            x -= LONG[on.pop()] * large
        at = np.r_[0, np.cumsum(LONG[on])] * large * (length / x)
        near = np.abs(at[1:-1, None] - before[1][None]).min() if len(on) > 1 and len(before[1]) else 9.0
        bad = 12 * max(abs(np.log(length / x)) - 0.04, 0) + 5 * max(APART - near, 0) + 0.02 * rng.random()
        if best is None or bad < best[0]:
            best = (bad, on, at)
    return best[1:]


def lines(marks, rng, wide=WIDE):
    """the lines between a floor's rows, from the first mark to the last; at every mark a row ends"""
    out = [marks[0]]
    for a, b in zip(marks, marks[1:]):
        w = rng.uniform(0.84, 1.16, max(1, int(round((b - a) / wide))))
        out += (a + (b - a) * np.cumsum(w) / w.sum()).tolist()
    return np.array(out)


def quads(X, Z, U, V, y):
    """flat pieces between X (n, 2), Z (n, 2: north) and their places in the picture -> soup that looks up"""
    q = [(0, 0), (1, 0), (1, 1), (0, 1)]
    P = np.stack([np.stack([X[:, i], np.full(len(X), y), -Z[:, j]], 1) for i, j in q], 1).astype(np.float32)
    uv = np.stack([np.stack([U[:, i], V[:, j]], 1) for i, j in q], 1).astype(np.float32)
    t = np.array([(0, 1, 2), (0, 2, 3)])
    up = np.broadcast_to(np.array([0, 1, 0], np.float32), (2 * len(X), 3, 3)).copy()
    return S.Soup(P[:, t].reshape(-1, 3, 3), up, uv[:, t].reshape(-1, 3, 2))


def edged(p, q, deep=0.14):
    """the side of a floor from p to q (the floor lies to the left), so that nobody sees under it through the joints of the stones before it"""
    d = np.array([0, deep, 0], np.float32)
    n = np.cross(q - p, d)
    P = np.stack([p, q, q - d, p - d])[np.array([(0, 2, 1), (0, 3, 2)])]
    s = S.Soup(P, np.broadcast_to((n / np.linalg.norm(n)).astype(np.float32), (2, 3, 3)).copy(), np.broadcast_to(PLAIN.astype(np.float32), (2, 3, 2)).copy())
    return s if np.dot(np.cross(P[0, 1] - P[0, 0], P[0, 2] - P[0, 0]), n) > 0 else S.Soup(P[:, ::-1], s.N, s.UV)


def floor(x0, x1, z0, z1, y, seed=0, marks=(), north=False, wide=WIDE):
    """a floor at height y, in game coordinates (z north). Its rows run along x, or north; marks: where else a row ends, across them"""
    rng = np.random.default_rng([seed, int(abs(x0) * 97 + abs(z0) * 89 + abs(x1) * 83 + abs(z1) * 79)])
    (a, b), (c, d) = ((z0, z1), (x0, x1)) if north else ((x0, x1), (z0, z1))
    L = lines([c, *marks, d], rng, wide)
    before, along, across, which = ((), np.zeros(0)), [], [], []
    for p, q in zip(L, L[1:]):
        on, at = before = _row(b - a, (q - p) / COURSE, before, rng)
        which += on
        along.append(a + np.stack([at[:-1], at[1:]], 1))
        across.append(np.broadcast_to([p, q], (len(on), 2)))
    P = np.array([(x0, y, -z0), (x1, y, -z0), (x1, y, -z1), (x0, y, -z1)], np.float32)
    out = [laid(which, np.concatenate(along), np.concatenate(across), y, rng, north), *(edged(P[i], P[(i + 1) % 4]) for i in range(4))]
    # a finger under them one plain sheet: two stones beside three of the next row leave a hair between them here and there
    one = np.ones((1, 2))
    out.append(quads(np.array([[x0, x1]]), np.array([[z0, z1]]), one * PLAIN[0], one * PLAIN[1], y - 0.02))
    s = out[0]
    for o in out[1:]:
        s = s + o
    return s


def top(x0, x1, z0, z1, y):
    """a floor of rammed stone at height y, in game coordinates (z north): one sheet with its sides. rammed() lays its picture once it stands in its place"""
    one = np.ones((1, 2))
    P = np.array([(x0, y, -z0), (x1, y, -z0), (x1, y, -z1), (x0, y, -z1)], np.float32)
    s = quads(np.array([[x0, x1]]), np.array([[z0, z1]]), one * PLAIN[0], one * PLAIN[1], y)
    for i in range(4):
        s = s + edged(P[i], P[(i + 1) % 4])
    return s


def rammed(s):
    """lays the picture of rammed stone (rammed.py) over floors that stand in their places. It lies the same way everywhere, aslant to every wall, so that a
    runner does not meet the same stones again after each of its 7.2 m"""
    x, z = s.P[:, :, 0], -s.P[:, :, 2]
    uv = np.stack([x * ASLANT[1] - z * ASLANT[0], x * ASLANT[0] + z * ASLANT[1]], 2) / SPAN
    return S.Soup(s.P, s.N, (uv - np.floor(uv.mean(1, keepdims=True))).astype(np.float32))


def laid(on, A, C, y, rng, north=False):
    """the blocks `on` over the spans A (n, 2: along x, or north) and C (across them), each turned round and over at random"""
    turn = rng.random((2, len(on), 1)) < 0.5
    U, V = (np.where(turn[i], p[:, ::-1], p) for i, p in enumerate((PLACES[on][:, [0, 2]], PLACES[on][:, [1, 3]])))
    if not north:
        return quads(A, C, U, V, y)
    s = quads(C, A, np.zeros_like(C), np.zeros_like(C), y)  # a stone's length, its u, goes north
    k = np.repeat(np.arange(len(on)), 2)
    share = lambda v, a: (v - a[k, :1]) / (a[k, 1:] - a[k, :1])  # noqa: E731
    u, v = share(-s.P[:, :, 2], A), 1 - share(s.P[:, :, 0], C)
    s.UV = np.stack([U[k, :1] + (U[k, 1:] - U[k, :1]) * u, V[k, :1] + (V[k, 1:] - V[k, :1]) * v], 2).astype(np.float32)
    return s


def square(x0, z0, size, y, look, rng=None):
    """a square of the drill square: one slab, in one of the four looks of slabs(); rng: turned and mirrored at random"""
    lo, hi = RIM / SIZE, 0.5 - RIM / SIZE
    s = quads(np.array([[x0, x0 + size]]), np.array([[z0, z0 + size]]), np.array([[lo, hi]]), np.array([[lo, hi]]), y)
    if rng is not None:
        s.UV = s.UV[..., ::-1] if rng.random() < 0.5 else s.UV
        s.UV = np.where(rng.random(2) < 0.5, 0.5 - s.UV, s.UV)
    s.UV = (s.UV + np.array([look % 2, look // 2]) / 2).astype(np.float32)
    return s


# ---------------------------------------------------------------- the picture


def flat_view(high, base, x0, x1):
    """a row of the dense wall seen from the front: (colour, shape as a normal picture), PX points to a metre. Needs bpy"""
    import bpy
    import light as L

    w, h = int(round((x1 - x0) * PX)), int(round(COURSE * PX))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine, sc.cycles.device, sc.cycles.samples, sc.cycles.use_denoising = "CYCLES", "CPU", 4, False
    sc.view_settings.view_transform = "Standard"
    hi = L._mesh("high", high)
    P = np.array([(x0, 0, -0.18), (x1, 0, -0.18), (x1, COURSE, -0.18), (x0, COURSE, -0.18)], np.float32)
    U, t = np.array([(0, 0), (1, 0), (1, 1), (0, 1)], np.float32), np.array([(0, 1, 2), (0, 2, 3)])
    lo = L._mesh("low", S.Soup(P[t], np.broadcast_to(np.array([0, 0, 1], np.float32), (2, 3, 3)).copy(), U[t]))
    L._smooth(hi, 180)
    im = bpy.data.images.new("base", base.width, base.height)
    im.pixels.foreach_set((np.asarray(base.convert("RGBA"), np.float32)[::-1] / 255).ravel())
    im.pack()
    mh, ml = bpy.data.materials.new("high"), bpy.data.materials.new("low")
    mh.use_nodes = ml.use_nodes = True
    nt = mh.node_tree
    nt.nodes.clear()
    tex, shine, out = (nt.nodes.new("ShaderNode" + n) for n in ("TexImage", "Emission", "OutputMaterial"))
    tex.image = im
    nt.links.new(tex.outputs[0], shine.inputs[0])
    nt.links.new(shine.outputs[0], out.inputs[0])
    hi.data.materials.append(mh)
    lo.data.materials.append(ml)
    node = ml.node_tree.nodes.new("ShaderNodeTexImage")
    ml.node_tree.nodes.active = node
    L._only(hi, lo)
    pics = []
    for kind in ("EMIT", "NORMAL"):
        if kind == "NORMAL":  # the dense wall's shape, not its flat emission
            nt.links.new(nt.nodes.new("ShaderNodeBsdfDiffuse").outputs[0], out.inputs[0])
        node.image = bpy.data.images.new(kind, w, h, alpha=False)
        node.image.colorspace_settings.name = "sRGB" if kind == "EMIT" else "Non-Color"
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=0.02, max_ray_distance=0.7, margin=0)
        pics.append(L._pixels(node.image))
    return L.whole(*pics)


def cornered(q, sign, wide=0.3):
    """a block's picture whose left end becomes its right one the other way round, over `wide` metres"""
    w = int(wide * PX)
    t = ((w - np.arange(w)) / (0.4 * w)).clip(0, 1)[None, :, None]
    q = q.copy()
    q[:, :w] = q[:, :w] * (1 - t) + q[:, ::-1][:, :w] * sign * t
    return q


def _at(pic, u, v):
    """a picture (its first row the top) read smoothly at the places u (right) and v (up), 0 to 1"""
    h, w = pic.shape[:2]
    x, y = u * w - 0.5, (1 - v) * h - 0.5
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f, g = (x - i)[..., None], (y - j)[..., None]
    p = lambda a, b: pic[b.clip(0, h - 1), a.clip(0, w - 1)]  # noqa: E731
    return (p(i, j) * (1 - f) + p(i + 1, j) * f) * (1 - g) + (p(i, j + 1) * (1 - f) + p(i + 1, j + 1) * f) * g


def slabs(colour, shape):
    """the drill square's slabs (dy, 12-25: no square of several stones), four looks in one picture: no block of the wall is as large as a square, so a slab
    has the long edges of four of them, each a quarter larger and drawn out between its two corners, and a face as plain as theirs in the middle.
    colour, shape: bake()'s -> the same for the slabs"""
    from ground import linear, srgb8

    rng = np.random.default_rng(3)
    c, n = linear(colour), shape.astype(np.float32) / 127.5 - 1
    lum = c @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    faces, edges = {}, []
    for i in rng.permutation(np.flatnonzero(LONG > 2.5)):
        u0, v0, u1, v1 = np.round(PLACES[i] * SIZE).astype(int)
        box = np.s_[SIZE - v1 : SIZE - v0, u0:u1]
        faces[i] = np.median(c[box][40:-40, 40:-40].reshape(-1, 3), 0)
        m = lum[box][:, (u1 - u0) // 4 : -(u1 - u0) // 4]
        edges += [(i, top) for top in (True, False) if (m if top else m[::-1])[:6].mean(1).min() < 0.7 * np.median(m)]  # where a real groove runs
    plain = np.median(list(faces.values()), 0)
    k = SIZE // 2 - 2 * RIM
    t = (np.arange(k) + 0.5) / k * SQUARE
    X, Y = np.meshgrid(t, SQUARE - t)
    out = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
    for q in range(4):
        sides = ((SQUARE - Y, X, (1, 0), (0, 1)), (SQUARE - X, Y, (0, 1), (1, 0)), (Y, X, (1, 0), (0, -1)), (X, Y, (0, 1), (-1, 0)))
        near = np.min([d for d, *_ in sides], 0)
        look, bent, sum_ = np.zeros((k, k, 3)), np.zeros((k, k, 3)), 0
        for j, (d, on, along, off) in enumerate(sides):  # d: how deep in the slab from this side; on: how far along it
            i, top = edges[(4 * q + j) % len(edges)]
            long, turned = LONG[i] * 1.25, rng.random() < 0.5
            u = np.where(on < 0.45, on, np.where(SQUARE - on < 0.45, long - SQUARE + on, 0.45 + (on - 0.45) * (long - 0.9) / (SQUARE - 0.9))) / long
            v = np.abs((d / (COURSE * 1.25) + 0.5) % 1 - 0.5)  # up to the block's middle, and back
            u0, v0, u1, v1 = PLACES[i] + np.array([1, 1, -1, -1]) * GROOVE * PX / SIZE
            at = u0 + (u1 - u0) * (1 - u if turned else u), v1 - (v1 - v0) * v if top else v0 + (v1 - v0) * v
            w = np.exp((near - d) / 0.07)[..., None]
            m = _at(n, *at)
            a, b = m[..., :1] * (-1 if turned else 1), m[..., 1:2] * (1 if top else -1)
            look += w * (1 + (_at(c, *at) / faces[i] - 1) * np.exp(-np.maximum(d - 0.25, 0) / 0.2)[..., None])
            flat = np.exp(-np.maximum(d - 0.35, 0) / 0.5)[..., None]
            bent += w * np.concatenate([(a * along + b * off) * flat, m[..., 2:]], 2)
            sum_ = sum_ + w
        bent /= np.linalg.norm(bent, axis=-1, keepdims=True)
        box = np.s_[SIZE // 2 * (1 - q // 2) : SIZE // 2 * (2 - q // 2), SIZE // 2 * (q % 2) : SIZE // 2 * (q % 2 + 1)]
        out[0][box], out[1][box] = _rimmed(plain * look / sum_, bent)
    return srgb8(out[0]), ((out[1] + 1) * 127.5 + 0.5).clip(0, 255).astype(np.uint8)


def _rimmed(k, m):
    """a stone's colour and shape with a rim: beyond its joints its own edge follows once more, the other way round, as another stone's would"""
    pad = ((RIM, RIM), (RIM, RIM), (0, 0))
    k, m = np.pad(k, pad, "reflect"), np.pad(m, pad, "reflect")
    m[:, :RIM, 0], m[:, -RIM:, 0], m[:RIM, :, 1], m[-RIM:, :, 1] = -m[:, :RIM, 0], -m[:, -RIM:, 0], -m[:RIM, :, 1], -m[-RIM:, :, 1]
    return k, m


def bake(courses, base, slabs):
    """courses: the generated wall's four rows of blocks, dense; base: its colour picture; slabs: the ordered picture of slabs -> (colour, normal)"""
    import wall as W
    from ground import linear, srgb8
    from PIL import Image

    rng = np.random.default_rng(7)
    colour, shape = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
    shape[..., 2] = 1
    i = 0
    for r, joints in zip(courses, JOINTS):
        assert np.abs(np.array(W.between_grooves(r, False)[0]) - joints).max() < 0.01, "another wall than the one that JOINTS were measured on"
        x0 = joints[0] - 0.1
        c, n = flat_view(r.s, base, x0, joints[-1] + 0.1)
        c, n = linear(c), n.astype(np.float32) / 127.5 - 1
        for j, a in enumerate(joints[:-1]):
            u0, v0, u1, v1 = np.round(PLACES[i] * SIZE).astype(int)
            at, w, h = int(round((a - x0) * PX)), u1 - u0, v1 - v0
            # the clouds of a slab: how a spot of it differs from that slab's mean
            p, q, s, t = (np.array(CLOUDS[rng.integers(len(CLOUDS))]) * len(slabs) + (16, -16, 16, -16)).astype(int)
            wide = min(int((t - s) * w / h), q - p)
            p += int(rng.integers(q - p - wide + 1))
            soft = linear(np.asarray(Image.fromarray(slabs[s:t, p : p + wide]).resize((w, h), Image.BICUBIC)))
            tone = (soft / soft.mean((0, 1))).clip(0.85, 1.15)
            k = c[:, at : at + w] * tone * (1 + 0.07 * np.sin(2.4 * i))  # no two stones of a quarry have quite the same tone
            m = n[:, at : at + w].copy()
            if j in (0, len(joints) - 2):  # there the generated wall ends in a corner, without a joint: the stone's other end the other way round
                k, m = (cornered(q[:, :: -1 if j else 1], s)[:, :: -1 if j else 1] for q, s in ((k, 1), (m, (-1, 1, 1))))
            colour[SIZE - v1 - RIM : SIZE - v0 + RIM, u0 - RIM : u1 + RIM], shape[SIZE - v1 - RIM : SIZE - v0 + RIM, u0 - RIM : u1 + RIM] = _rimmed(k, m)
            i += 1
    colour[colour.max(-1) == 0] = np.median(colour[colour.max(-1) > 0], 0)
    shape[..., :2] *= WORN
    shape /= np.maximum(np.linalg.norm(shape, axis=-1, keepdims=True), 1e-6)
    return srgb8(colour), ((shape + 1) * 127.5 + 0.5).clip(0, 255).astype(np.uint8)


if __name__ == "__main__":
    import os
    import pickle
    import sys

    import prepare as M
    from PIL import Image

    folder, path = sys.argv[1:]
    slabs = np.asarray(Image.open(os.path.join(folder, "slabs.png")).convert("RGB"))
    pics = bake(M.wall(path, tris=None, **M.MODELS["wall"])["courses"], S.load(path)[1]["base"], slabs)
    with open(os.path.join(folder, "floor.pkl"), "wb") as f:
        pickle.dump(dict(pics=pics), f)
    print("floor:", len(LONG), "stones,", pics[0].shape, pics[1].shape)
