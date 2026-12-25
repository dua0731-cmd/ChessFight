"""The same pictures as look.py in a few seconds instead of minutes, by a small rasteriser of its own (numba): colours, soft light without shadows, a little shade in
the corners. For finding holes, wrong places and wrong sizes; how the room looks is judged by look.py and in the game.

    python quicklook.py VIEW[,VIEW...] [bare] [far] [back]      <work>/game/look/q_<view>.jpg
    bare: without the grey box; far: the far copies everywhere; back: what is seen from behind in magenta
"""

import math
import sys
import time

import atlas as A
import course as R
import hall as H
import look as L
import numpy as np
import place as P
import tiles
from grey import Grey
from numba import njit, prange
from PIL import Image
from where import out

import soup as S

BANDS = 32


@njit(fastmath=True, cache=True)
def _fill(px, pb, i, t, W, H, y0_, y1_, fx, fy, cx, cy, cull, depth, tid, b0, b1, flip):
    aw, bw, cw = 1.0 / px[0, 2], 1.0 / px[i, 2], 1.0 / px[i + 1, 2]
    ax, ay, bx, by = cx + fx * px[0, 0] * aw, cy - fy * px[0, 1] * aw, cx + fx * px[i, 0] * bw, cy - fy * px[i, 1] * bw
    ex, ey = cx + fx * px[i + 1, 0] * cw, cy - fy * px[i + 1, 1] * cw
    area = (bx - ax) * (ey - ay) - (ex - ax) * (by - ay)
    if area == 0.0 or (area > 0 and cull):
        return
    x0, x1 = max(int(math.floor(min(ax, bx, ex) - 0.5)), 0), min(int(math.ceil(max(ax, bx, ex) + 0.5)), W - 1)
    y0, y1 = max(int(math.floor(min(ay, by, ey) - 0.5)), y0_), min(int(math.ceil(max(ay, by, ey) + 0.5)), y1_ - 1)
    ia = 1.0 / area
    for y in range(y0, y1 + 1):
        qy = y + 0.5
        for x in range(x0, x1 + 1):
            qx = x + 0.5
            l0 = ((bx - qx) * (ey - qy) - (ex - qx) * (by - qy)) * ia
            l1 = ((ex - qx) * (ay - qy) - (ax - qx) * (ey - qy)) * ia
            l2 = 1.0 - l0 - l1
            if l0 < 0 or l1 < 0 or l2 < 0:
                continue
            w = l0 * aw + l1 * bw + l2 * cw
            if w > depth[y, x]:
                depth[y, x], tid[y, x], flip[y, x] = w, t, area > 0
                b0[y, x] = (l0 * aw * pb[0, 0] + l1 * bw * pb[i, 0] + l2 * cw * pb[i + 1, 0]) / w
                b1[y, x] = (l0 * aw * pb[0, 1] + l1 * bw * pb[i, 1] + l2 * cw * pb[i + 1, 1]) / w


@njit(fastmath=True, parallel=True, cache=True)
def _draw(V, fx, fy, cx, cy, W, H, near, cull, depth, tid, b0, b1, flip):
    n = len(V)
    lo, hi = np.empty(n, np.float32), np.empty(n, np.float32)
    for t in prange(n):
        a, b, behind, left, right = 1e9, -1e9, 0, 0, 0
        for k in range(3):
            d = V[t, k, 2]
            if d < near:
                behind += 1
            else:
                y = cy - fy * V[t, k, 1] / d
                a, b = min(a, y), max(b, y)
                x = cx + fx * V[t, k, 0] / d
                left += x < 0
                right += x > W
        if behind == 3 or left == 3 or right == 3:
            a, b = 1e9, -1e9
        elif behind:
            a, b = -1e9, 1e9
        lo[t], hi[t] = a, b
    for q in prange(BANDS):
        y0, y1 = q * H // BANDS, (q + 1) * H // BANDS
        px, pb, e = np.empty((4, 3)), np.empty((4, 3)), np.eye(3)
        for t in range(n):
            if hi[t] < y0 - 1 or lo[t] > y1 + 1:
                continue
            m = 0
            for k in range(3):
                j = (k + 1) % 3
                dk, dj = V[t, k, 2], V[t, j, 2]
                if dk >= near:
                    for c in range(3):
                        px[m, c], pb[m, c] = V[t, k, c], e[k, c]
                    m += 1
                if (dk >= near) != (dj >= near):
                    u = (near - dk) / (dj - dk)
                    for c in range(3):
                        px[m, c], pb[m, c] = V[t, k, c] + u * (V[t, j, c] - V[t, k, c]), e[k, c] + u * (e[j, c] - e[k, c])
                    m += 1
            for i in range(1, m - 1):
                _fill(px, pb, i, t, W, H, y0, y1, fx, fy, cx, cy, cull, depth, tid, b0, b1, flip)


@njit(fastmath=True, parallel=True, cache=True)
def _corners(D, Nx, Ny, Nz, X, Y, reach, fy):
    """how open every point is to the room (ambient occlusion from what the picture shows); D: distance forward; X, Y: its place in the eye's frame"""
    H, W = D.shape
    out = np.ones((H, W), np.float32)
    n = 20
    for y in prange(H):
        for x in range(W):
            d = D[y, x]
            if d <= 0:
                continue
            r = min(max(reach * fy / d, 3.0), 90.0)
            a0 = ((x * 73856093) ^ (y * 19349663)) % 628 / 100.0
            s = 0.0
            for i in range(n):
                a, q = a0 + i * 2.39996, r * math.sqrt((i + 0.5) / n)
                u, v = int(x + q * math.cos(a)), int(y + q * math.sin(a))
                if u < 0 or v < 0 or u >= W or v >= H or D[v, u] <= 0:
                    continue
                dx, dy, dz = X[v, u] - X[y, x], Y[v, u] - Y[y, x], D[v, u] - d
                l2 = dx * dx + dy * dy + dz * dz + 1e-6
                c = (dx * Nx[y, x] + dy * Ny[y, x] + dz * Nz[y, x]) / math.sqrt(l2)
                s += max(c - 0.12, 0.0) * max(0.0, 1 - l2 / (reach * reach * 2.2))
            out[y, x] = max(0.0, 1 - 1.9 * s / n)
    return out


@njit(fastmath=True, parallel=True, cache=True)
def _lit(W3, N3, lamps, colour, ambient_up, ambient_down):
    n = len(W3)
    out = np.empty((n, 3), np.float32)
    for i in prange(n):
        u = 0.5 + 0.5 * N3[i, 1]
        r = ambient_down[0] + (ambient_up[0] - ambient_down[0]) * u
        g = ambient_down[1] + (ambient_up[1] - ambient_down[1]) * u
        b = ambient_down[2] + (ambient_up[2] - ambient_down[2]) * u
        for j in range(len(lamps)):
            dx, dy, dz = lamps[j, 0] - W3[i, 0], lamps[j, 1] - W3[i, 1], lamps[j, 2] - W3[i, 2]
            q = dx * dx + dy * dy + dz * dz
            if q > lamps[j, 4] ** 2:
                continue
            c = (dx * N3[i, 0] + dy * N3[i, 1] + dz * N3[i, 2]) / math.sqrt(q)
            c = max(0.0, 0.8 * c + 0.2)
            k = lamps[j, 3] * c / (q + 6.0) * (1 - q / lamps[j, 4] ** 2)
            r += k * colour[0]
            g += k * colour[1]
            b += k * colour[2]
        out[i, 0], out[i, 1], out[i, 2] = r, g, b
    return out


def mips(im):
    a = (np.asarray(im)[..., :3].astype(np.float32) / 255) ** 2.2
    levels = [a]
    while min(levels[-1].shape[:2]) > 8:
        a = levels[-1]
        levels.append((a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4)
    return levels


_pictures = {}


def picture(name):
    """(levels of its colour or a plain colour, how much it shines, how much light it gives by itself)"""
    if name not in _pictures:
        if name in L.PLAIN:
            c, _, metal, glow = L.PLAIN[name]
            _pictures[name] = (np.float32(c), metal, glow)
        elif name.startswith("grey"):
            _pictures[name] = (np.float32(L.GREY[int(name[4:])]), 0, 0)
        else:
            base = A.book(name)[0] if name in A.GROUPS or name in ("far", "robe") else tiles.load(name)[0]
            _pictures[name] = (mips(base), 0, 0)
    return _pictures[name]


def taken(levels, uv, lev):
    out_ = np.empty((len(uv), 3), np.float32)
    lev = np.clip(np.floor(lev + 0.35), 0, len(levels) - 1).astype(int)
    for q in np.unique(lev):
        m, a = lev == q, levels[q]
        h, w = a.shape[:2]
        out_[m] = a[np.floor(((1 - uv[m, 1]) % 1.0) * h).astype(int) % h, np.floor((uv[m, 0] % 1.0) * w).astype(int) % w]
    return out_


_soups = {}


def copy(book, name, which):
    if (name, which) not in _soups:
        _soups[name, which] = book.made(name, which) if name in book.MODELS else []
    return _soups[name, which]


def rows(g):
    """[(model, its book, turn, place)] of the whole section"""
    r = [(name, H, P.turned(yaw, flip), np.asarray(at, float)) for name, at, yaw, flip in P.hall(g)]
    return r + [(name, R, *P.world(o, turn, at)) for name, o, turn, at in P.course(g)]


def left(g):
    """what of the grey box no model stands for"""
    gone = P.hidden(g, lambda m: bool(copy(R, m, "far")))
    have = {}
    for i, o in enumerate(g.objects):
        if o["mesh"] < 0 or not o["shown"] or i in gone or "perfume mist" in o["name"]:
            continue
        s, kind = g.soup(lambda q, o=o: q is o)
        for k in np.unique(kind):
            have.setdefault("grey%d" % k, []).append(s.pick(kind == k))
    return {k: H.joined(v) for k, v in have.items()}


def close(book, name, at, eye, near=30.0):
    """whether a model shows its near copy: near by, big ones from farther away, as in the game on a PC (RoyalWardrobeDressing.cs)"""
    away = np.linalg.norm(at - eye)
    if away < near:
        return True
    boxes_ = [s.box() for _, s in copy(book, name, "far") if len(s)]
    return bool(boxes_) and away < 10 * (float((np.max([b for _, b in boxes_], 0) - np.min([a for a, _ in boxes_], 0)).max()) - 4)


def scene(g, eye, near=30.0, grey=True, far=False, keep=None):
    """everything as one heap of triangles: P, N, UV, the material's number of each, the materials"""
    P_, N_, U_, M_, names, lacking, count = [], [], [], [], [], {}, [0, 0]
    for name, book, turn, at in rows(g):
        if keep and not keep(name, at):
            continue
        parts = copy(book, name, "near" if close(book, name, at, eye, near) and not far else "far")
        if not parts:
            lacking[name] = lacking.get(name, 0) + 1
            continue
        count[0] += 1
        for m, s in parts:
            if m not in names:
                names.append(m)
            count[1] += len(s)
            k = names.index(m)
            flip = np.linalg.det(turn) < 0
            q, n = s.P @ turn.T.astype(np.float32) + at.astype(np.float32), s.N @ turn.T.astype(np.float32)
            P_.append(q[:, ::-1] if flip else q)
            N_.append(n[:, ::-1] if flip else n)
            U_.append(s.UV[:, ::-1] if flip else s.UV)
            M_.append(np.full(len(s), k, np.int32))
    if grey:
        for m, s in left(g).items():
            names.append(m)
            P_, N_, U_ = P_ + [s.P], N_ + [s.N], U_ + [s.UV]
            M_.append(np.full(len(s), len(names) - 1, np.int32))
    print("%d models placed, %d triangles" % tuple(count), "| no model:" if lacking else "", ", ".join("%s x%d" % kv for kv in sorted(lacking.items())))
    return [np.concatenate(a).astype(np.float32) for a in (P_, N_, U_)] + [np.concatenate(M_), names]


def lamps():
    out_ = []
    for k in range(18):
        z = 13.34 + 9.314 * k
        for x in (-9.0, 9.0) if z > 121 else (0.0,):
            out_.append((x, 23.0, -z, 70.0, 34.0))
    for z in range(6, 186, 12):
        out_.append((0, 15.0, -z, 26.0, 26.0))
    return np.float32(out_)


def shoot(sc, path, eye, to, fov, near=0.05, size=(1280, 720), ss=2, back=False, exposure=1.0, ao=2.4):
    P3, N3, UV, M, names = sc
    W, H_ = size[0] * ss, size[1] * ss
    eye, to = np.array(eye, float), np.array(to, float)
    f = (to - eye) / np.linalg.norm(to - eye)
    r = np.cross(f, (0, 1.0, 0) if abs(f[1]) < 0.999 else (0, 0, -1.0))
    r /= np.linalg.norm(r)
    u = np.cross(r, f)
    B = np.stack([r, u, f]).astype(np.float32)
    V = (P3 - eye.astype(np.float32)) @ B.T
    fx = W / 2 / math.tan(math.radians(fov) / 2)
    depth, tid = np.zeros((H_, W), np.float32), np.full((H_, W), -1, np.int32)
    b0, b1, flip = np.zeros((H_, W), np.float32), np.zeros((H_, W), np.float32), np.zeros((H_, W), np.bool_)
    _draw(V, fx, fx, W / 2, H_ / 2, W, H_, near, not back, depth, tid, b0, b1, flip)
    t = tid.ravel()
    seen = np.flatnonzero(t >= 0)
    t = t[seen]
    b = np.stack([b0.ravel()[seen], b1.ravel()[seen]], 1)
    b = np.concatenate([b, 1 - b.sum(1, keepdims=True)], 1).astype(np.float32)
    mix = lambda a: np.einsum("nk,nkc->nc", b, a[t])  # noqa: E731
    W3, nn, uv = mix(P3), mix(N3), mix(UV)
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
    # how many texels a pixel covers: from the triangle's areas on the skin and in the picture, its distance and its slant
    e1, e2, h1, h2 = P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0], UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]
    per = np.sqrt(np.abs(h1[:, 0] * h2[:, 1] - h1[:, 1] * h2[:, 0]) / np.maximum(np.linalg.norm(np.cross(e1, e2), axis=1), 1e-12))  # share of the picture per metre
    dist = 1 / depth.ravel()[seen]
    col, glow, m = np.empty((len(t), 3), np.float32), np.zeros(len(t), np.float32), M[t]
    for k in np.unique(m):
        i = np.flatnonzero(m == k)
        pic, _, g = picture(names[k])
        glow[i] = g
        if isinstance(pic, list):
            col[i] = taken(pic, uv[i], np.log2(np.maximum(per[t[i]] * pic[0].shape[0] * dist[i] / fx, 1e-3)))
        else:
            col[i] = pic
    full = lambda a, fill=0.0: _put(np.full(W * H_, fill, np.float32), seen, a).reshape(H_, W)  # noqa: E731
    D = full(dist)
    C = nn @ B.T
    ys, xs = np.mgrid[0:H_, 0:W].astype(np.float32)
    X, Y = (xs + 0.5 - W / 2) / fx * D, -(ys + 0.5 - H_ / 2) / fx * D
    k = ss  # the corners' shade at the picture's own size
    c_ = lambda a: np.ascontiguousarray(a[::k, ::k])  # noqa: E731
    o = _corners(c_(D), c_(full(C[:, 0])), c_(full(C[:, 1])), c_(full(C[:, 2])), c_(X), c_(Y), ao, fx / k)
    o = np.asarray(Image.fromarray((o * 255).astype(np.uint8)).resize((W, H_), Image.BILINEAR)).ravel()[seen] / 255.0
    li = _lit(W3.astype(np.float32), nn.astype(np.float32), lamps(), np.float32([1.0, 0.86, 0.70]), np.float32([0.30, 0.29, 0.33]), np.float32([0.20, 0.17, 0.16]))
    rgb = col * li * (0.25 + 0.75 * o)[:, None] + col * glow[:, None]
    if back:
        rgb[flip.ravel()[seen]] = (1, 0, 1)
    img = np.zeros((W * H_, 3), np.float32)
    img[:] = (0.9, 0.0, 0.9)  # nothing at all: a hole
    x = rgb * exposure * 1.5
    img[seen] = np.clip((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0, 1)
    img = img.reshape(size[1], ss, size[0], ss, 3).mean((1, 3)) ** (1 / 2.2)
    Image.fromarray((img * 255 + 0.5).astype(np.uint8)).save(path, quality=90)


def _put(a, i, v):
    a[i] = v
    return a


VIEWS = dict(L.VIEWS)
VIEWS.update(  # a fourth number: what stands nearer to the eye than that is left out
    w1=((0, 3.0, -0.4), (0, 4.9, -14), 96),
    w2=((0, 13.4, -9.5), (0, 6.6, -27), 82),
    w5=((11.0, 18.6, -134.6), (-3.0, 11.6, -152.0), 74),
    terraces=((0, 9.0, 4.5), (0, 7.0, -14), 84),
    closet=((7.6, 3.2, -2.2), (4.6, 2.6, -8.6), 70),
    west=((-12.5, 12.4, -19.0), (-6.0, 8.2, -33), 74),
    east=((3.0, 12.6, -18.5), (7.6, 8.4, -30), 74),
    chest2=((-1.5, 13.0, -42.0), (-7.5, 7.0, -55), 74),
    earrings=((2.0, 12.6, -44.0), (7.5, 9.6, -55), 74),
    crown=((-1.0, 13.6, -60.0), (-7.0, 8.6, -72), 74),
    trunk=((1.6, 13.0, -60.0), (7.5, 8.0, -72), 74),
    landing=((-13.0, 14.0, -76.5), (2.0, 7.0, -88), 74),
    shears=((11.0, 16.0, -84.0), (0, 6.6, -102), 74),
    table=((-9.0, 14.5, -112.0), (0, 8.4, -124), 74),
    rail1=((0.0, 13.0, -119.5), (0, 11.2, -133), 82),
    board=((0.0, 18.5, -138.6), (0, 11.0, -153), 80),
    rail2=((0.0, 17.0, -161.5), (0, 16.4, -176), 82),
    under=((9.0, 3.0, -56.0), (-2, 5.0, -84), 74),
    under2=((16.0, 3.0, -134.0), (-4, 9.0, -160), 78),
    top=((0.0, 40.0, -60.0), (0, 0, -61), 90),
)


def main(args):
    g = Grey()
    for v in args[0].split(","):
        t = time.time()
        eye, to, fov, *cut = VIEWS[v]
        sc = scene(g, np.array(eye, float), grey="bare" not in args, far="far" in args)
        shoot(sc, out("look/q_" + v + ".jpg"), eye, to, fov, *cut, back="back" in args)
        print("q_%s: %.0f s" % (v, time.time() - t), flush=True)
    print("pieces not made yet:", *sorted(H.lacking))


if __name__ == "__main__":
    main(sys.argv[1:])
