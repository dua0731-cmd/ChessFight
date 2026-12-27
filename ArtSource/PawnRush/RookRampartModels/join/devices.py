"""The second order's five models (siege tower, knight, wheel, planks, roof) made light and put into the frame of the grey-box object each one rides.

    python3 devices.py <siege | knight | wheel | planks | roof> <its .glb> <where it goes (.pkl)>

Frame: x east, y up, z south, metres, from the host's origin (RookRampartBuilder.Devices.cs). Nothing here is drawn by hand: parts are turned, levelled,
cut and stretched evenly.
"""

import pickle
import sys

import light
import numpy as np
import parts as K
import soup as S

HALF, HIDE, TOP, FLOOR, ROOF = 3.0, 3.16, 15.1, 1.2, 17.2  # the siege tower: half its floor, the outside of its hides, its top floor, the hides' foot, the roof
KNIGHT = (6.0, 3.3)  # height, across the base


def turned(s, deg):
    M = S.turn(deg).astype(np.float32)
    return S.Soup(s.P @ M.T, s.N @ M.T, s.UV)


def axes(s, M):
    """a turn that swaps axes: M (3, 3)"""
    M = np.asarray(M, np.float32)
    assert np.linalg.det(M) > 0
    return S.Soup(s.P @ M.T, s.N @ M.T, s.UV)


def pack(s, pic, tris, size=1024, far=0.3, reach=0.03, round_=None, again=None):
    """round_: light.half's: False for what is made of flat boards; again: light.lighten's"""
    l, *pics = light.lighten(s, pic["base"], tris, size, reach=reach, again=again)
    return dict(soup=l, far=light.half(l, far, round_=round_, relief=light.whole(*pics)[1]), pics=pics, tris=len(l))


def straight(d):
    """a piece of flat boards, which is pressed or stretched to other shapes later: its faces look straight ahead (light.straightened). The far copy has no
    normal picture to agree with: its own shape is enough"""
    s, n = light.straightened(d["soup"], light.whole(*d["pics"])[1])
    f = d["far"]
    return dict(d, soup=s, far=S.Soup(f.P, S.smooth_normals(f.P, 32), f.UV), pics=[d["pics"][0], n], straight=True)


def siege(path):
    """four walls and a roof round the grey box's hides: open behind, open in front over the top floor, its posts slim enough to leave the way in free"""
    s, pic = S.load(path)
    s = turned(s, -S.yaw_of(s))
    lo, hi = s.box()
    h = hi[1]
    p = s.P.reshape(-1, 3)
    top = p[s.N.reshape(-1, 3)[:, 1] > 0.95]
    top = top[top[:, 1] > 0.93 * h]
    a = np.linalg.lstsq(np.stack([top[:, 0], top[:, 2], np.ones(len(top))], 1), top[:, 1], rcond=None)[0]
    print("roof tilted by", np.round(a[:2], 3))

    def level(q):
        q = q.copy()
        w = np.clip((q[:, 1] / h - 0.80) / 0.12, 0, 1)
        q[:, 1] -= (a[0] * q[:, 0] + a[1] * q[:, 2]) * w
        return q

    s = s.moved(level)
    # where its walls' posts end, measured under the roof
    b = s.slab(1, 0.30 * h, 0.85 * h).box()
    under = 0.945 * h  # the roof slab's underside
    P = HIDE + 0.12  # the posts' outside
    X = [lo[0], b[0][0], b[0][0] + 0.17 * (b[1][0] - b[0][0]), b[1][0] - 0.17 * (b[1][0] - b[0][0]), b[1][0], hi[0]]
    Z = [lo[2], b[0][2], b[0][2] + 0.17 * (b[1][2] - b[0][2]), b[1][2] - 0.17 * (b[1][2] - b[0][2]), b[1][2], hi[2]]
    to = [-P - 0.3, -P, -P + 0.55, P - 0.55, P, P + 0.3]
    s = K.spread(K.spread(s, 0, X, to), 2, Z, to)
    s = K.spread(s, 1, [0, 0.145 * h, under, h], [0, FLOOR + 0.1, ROOF - 0.12, ROOF + 0.35])
    d = pack(s, pic, 9000, 2048, far=0.3, reach=0.06)

    def shell(l):
        roof, body = l.cut(1, ROOF - 0.2, 1), l.cut(1, ROOF - 0.2, -1)
        c = body.P.mean(1)
        south, north = c[:, 2] > HALF - 0.35, c[:, 2] < -HALF + 0.35
        back = body.pick(south)
        front = body.pick(north & ~south)
        rest = body.pick(~south & ~north)
        keep = P - 0.56
        out = [roof, rest] + [back.cut(0, k * keep, k) for k in (-1, 1)] + [front.cut(1, TOP, -1)] + [front.cut(1, TOP, 1).cut(0, k * keep, k) for k in (-1, 1)]
        return S.Soup(np.concatenate([o.P for o in out]), np.concatenate([o.N for o in out]), np.concatenate([o.UV for o in out]))

    d["soup"], d["far"] = shell(d["soup"]), shell(d["far"])
    return straight(d)


def knight(path):
    """facing north; its mane's back lies where the climb's face is, 1.5 m south of the middle"""
    s, pic = S.load(path)
    lo, hi = s.box()
    k = KNIGHT[0] / hi[1]
    w = KNIGHT[1] / (hi[0] - lo[0])
    p = s.P * np.array([w, k, w], np.float32)
    s = S.Soup(p.astype(np.float32), s.N, s.UV)

    def straight(q):  # the head looked a little aside
        t = np.clip((q[:, 1] / KNIGHT[0] - 0.55) / 0.25, 0, 1)
        a = np.radians(-7.5) * t * t * (3 - 2 * t)
        q = q.copy()
        q[:, 0], q[:, 2] = q[:, 0] * np.cos(a) + q[:, 2] * np.sin(a), -q[:, 0] * np.sin(a) + q[:, 2] * np.cos(a)
        return q

    # with 7,000 the corner of its shut eye was torn; the eye lies deeper than the reach
    return pack(turned(s.moved(straight), 180), pic, 13000, 2048, far=0.2, again=0.1)


def wheel(path):
    """4 m across and 0.95 m wide, its axle along x (the treadwheel's own frame)"""
    s, pic = S.load(path)
    # its axle: the direction in which the rim's side faces look
    n, f = s.N.reshape(-1, 3), np.linalg.norm(np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0]), axis=1).repeat(3)
    a = np.arctan2(n[:, 2], n[:, 0])
    k = np.abs(n[:, 1]) < 0.1
    h, e = np.histogram(np.mod(a[k], np.pi), 360, (0, np.pi), weights=f[k])
    axle = np.degrees(e[np.argmax(h)] + np.pi / 720)
    axle = axle - 180 if axle > 90 else axle
    print("axle turned by", round(axle, 1))
    s = turned(s, axle)
    lo, hi = s.box()
    s = S.Soup(((s.P - (lo + hi) / 2) * np.array([0.95 / (hi[0] - lo[0]), 4 / (hi[1] - lo[1]), 4 / (hi[2] - lo[2])])).astype(np.float32), s.N, s.UV)
    return pack(s, pic, 5000, 1024, far=0.25)


def planks(path):
    """1 x 1 m, its boards' upper side at y 0, 5 cm thick with its iron bands 1.5 cm over it: stretched to every lid's size by the exporter"""
    s, pic = S.load(path)
    lo, hi = s.box()
    p = s.P.reshape(-1, 3)
    up = p[s.N.reshape(-1, 3)[:, 1] > 0.98][:, 1]
    h, e = np.histogram(up[up > 0.5 * hi[1]], 80)
    wood = e[np.argmax(h)] + (e[1] - e[0]) / 2
    print("boards' upper side at", round(float(wood), 3), "of", round(float(hi[1]), 3))
    s = K.spread(s, 1, [lo[1], wood, hi[1]], [-0.05, 0.0, 0.018])
    s = K.spread(K.spread(s, 0, [lo[0], hi[0]], [-0.5, 0.5]), 2, [lo[2], hi[2]], [-0.5, 0.5])
    return straight(pack(s, pic, 1200, 1024, far=0.35, reach=0.015))


def roof(path, across=9.4, cone=6.4):
    """its foot at y 0; across: of its eaves; cone: from the eaves' foot to the tip of the tiles"""
    s, pic = S.load(path)
    lo, hi = s.box()
    k = across / (hi[0] - lo[0])
    tip = 0.735 * hi[1]  # over it the pole with its ball
    s = K.spread(S.Soup((s.P * np.array([k, 1, k])).astype(np.float32), s.N, s.UV), 1, [0, tip, hi[1]], [0, cone, cone + (hi[1] - tip) * k * 0.8])
    return pack(s, pic, 5000, 2048)


if __name__ == "__main__":
    name, path, to = sys.argv[1:4]
    made = globals()[name](path)
    with open(to, "wb") as f:
        pickle.dump(made, f)
    lo, hi = made["soup"].box()
    print(name, len(made["soup"]), "and", len(made["far"]), "triangles, box", lo.round(2).tolist(), hi.round(2).tolist(), "->", to)
