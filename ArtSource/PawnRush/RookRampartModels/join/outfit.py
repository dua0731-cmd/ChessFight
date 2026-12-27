"""The generated pieces as the grey box's devices wear them: each in the frame of the object it hangs on (RookRampartBuilder.Devices.cs), on that object's
own measures. Only whole pieces are turned, cut at their seams, stretched evenly and laid side by side.

Frame: x east, y up, z south (metres) from the object's origin.
"""

import devices as D
import light
import net
import numpy as np
import parts as K
import soup as S
import tower as T
from build import LIP, MERLON, capped, core, joined, moved, plain

BAND = (0.21, 0.335)  # the planks' iron bands lie at these x, both ways
FLOORS = [6.0, 9.0333, 12.0667, 15.1]  # the siege tower's floors
LONG = (1.01823, 1.47304, 3)  # the long ladder (prepare.ladder): where the middle of the generated one begins, how long it is, how many times it stands there
STOUT, BROAD, RAIL = 1.5, 1.0, 0.21  # a ladder's logs beside the long one's: the concept's are thick; how wide it is; where the long one's rails begin
HATCH = [-1.5, 1.5, -1.5]  # x of the ladders up to floors 2, 3, 4; each through a hatch 1.3 m wide, 1.0 .. 2.6 m south of the middle
ROOF = dict(x=9.75, y=33.45, z=105.0, pole=2.9, top=44.2)  # the gatehouse's two blue roofs; the pennants' poles on them end at `top` (RookRampartFlags.cs)
CRANE = dict(crown=3.75, floor=0.95, merlon=1.2, body=2.15, foot=2.6, low=-7.0)  # the ridden rook: its floor lies at y 0
# an iron ring on the knight's collar, in the knight's frame
RING = dict(at=(-0.8812, 2.6949, -0.0601), out=(-0.9844, 0.1758, 0.0033), round=0.3233, bar=0.1117)
OAK = 3.0  # metres: how large the ordered picture of oak lies on the wood (wood.py); it repeats
LINK = dict(long=0.8, wide=0.54, eye=(1.4, 0.25), first=0.884, pitch=0.525, over=2.9)  # the cranes' chains, as RookRampartChains.cs lays them


def flipped(s, axis):
    k = np.ones(3, np.float32)
    k[axis] = -1
    return S.Soup((s.P * k)[:, ::-1], (s.N * k)[:, ::-1], s.UV[:, ::-1])


def facing(s, *ways, least=0.4):
    """what of a soup looks one of these ways"""
    n = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    n = n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
    return s.pick(np.any([n @ np.float32(w) > least for w in ways], 0))


def reversible(planks, under=None):
    """the set of boards with its upper side below as well: the generated underside is smeared with the iron of the bands. under: a lighter copy for that"""
    k = np.float32([1, -1, -1])
    up, low = (p.cut(1, -0.028, 1) for p in (planks, under or planks))  # a little over the middle: their outlines are not quite the same
    return joined([up, S.Soup(low.P * k - np.float32([0, 0.05, 0]), low.N * k, low.UV)])


def boards(planks, x0, x1, z0, z1, top=0.0, thick=0.2, sets=1, turned=False, lift=0.018, band=0.16):
    """a floor of planks from x0 to x1 and z0 to z1 (z south): sets of six boards side by side, every other set turned over end for end; the boards run
    along x (turned: along z), their two iron bands keep their width"""
    s = planks if not turned else D.turned(planks, 90)
    a, b = (0, 2) if not turned else (2, 0)
    lo, hi = ((x0, x1), (z0, z1)) if not turned else ((z0, z1), (x0, x1))
    w = lo[1] - lo[0]
    e = min(0.2 * w, 0.45)
    c = min(band, 0.14 * w)
    s = K.spread(s, 1, [-0.07, -0.05, 0.0, 0.02], [top - thick - lift, top - thick, top, top + lift])
    out = []
    for i in range(sets):
        t = flipped(s, b) if i % 2 else s
        t = K.spread(t, a, [-0.5, -BAND[1], -BAND[0], BAND[0], BAND[1], 0.5], [lo[0], lo[0] + e, lo[0] + e + c, lo[1] - e - c, lo[1] - e, lo[1]])
        d = (hi[1] - hi[0]) / sets
        out.append(K.spread(t, b, [-0.5, 0.5], [hi[0] + i * d, hi[0] + (i + 1) * d]))
    out = joined(out)
    far = light.is_far(out)  # its corners' normals were made for another thickness; there is no normal picture that they belong to, so they are made anew
    if far.any():
        out.N[far] = S.smooth_normals(out.P[far], 32)
    return out


def edged(q, bend=25.0):
    """a quarter of a post (x and z from -0.5 to 0) with a clean edge: its round corner is as narrow as two dots of the normal picture, and where one side is
    in the sun and the other in the sky's light, it drew a black line with steps. Each half of the corner now belongs to its own side: it bends away from it by
    no more than `bend` degrees. The shape stays"""
    out = []
    for near, along in ((0, 2), (2, 0)):  # the side at near = -0.5, which runs along the other axis
        h = q.clip(q.P[:, :, along] - q.P[:, :, near])
        flat = np.cross(h.P[:, 1] - h.P[:, 0], h.P[:, 2] - h.P[:, 0])
        flat = -flat[:, near] / np.maximum(np.linalg.norm(flat, axis=1), 1e-12) > 0.985
        a, b = (np.maximum(0.5 + h.P[:, :, i].astype(np.float64), 0) for i in (near, along))
        t = np.radians(bend) * np.clip(2 * a / np.maximum(a + b, 1e-9), 0, 1) ** 1.5
        n = h.N.astype(np.float64)
        level = np.hypot(n[:, :, 0], n[:, :, 2])
        m = n.copy()
        m[:, :, near], m[:, :, along] = -np.cos(t) * level, -np.sin(t) * level
        c = ~flat & (np.abs(h.N[:, :, 1]).max(1) < 0.98)
        out.append(S.Soup(h.P, np.where(c[:, None, None], m, n).astype(np.float32), h.UV))
    return joined(out)


def leg(siege):
    """a piece of the siege tower's free-standing post, 1.05 m of it, its middle at x = z = 0, 1 x 1 across: what every beam is made of. The generated post is
    painted dark towards the tower's inside, which drew a black line with a step along one edge of every beam: it is its outer quarter, four times"""
    s = siege.cut(0, -2.55, -1).cut(2, -2.6, -1).cut(1, 1.05, -1)
    lo, hi = s.box()
    P = (s.P - np.array([(lo[0] + hi[0]) / 2, 0, (lo[2] + hi[2]) / 2], np.float32)) / np.array([hi[0] - lo[0], 1, hi[2] - lo[2]], np.float32)
    s = edged(S.Soup(P, s.N, s.UV).cut(0, 0.0, -1).cut(2, 0.0, -1))
    s = joined([s, flipped(s, 0)])
    return joined([s, flipped(s, 2)])


def timber(leg, length, w, d, piece=1.5, own=0):
    """a beam along y from 0 to length: the post's foot at both ends, its middle again and again between them, mirrored at every joint. own: beams of
    different numbers lie elsewhere on the oak"""
    n = 2 * max(1, int(round(length / piece / 2)))  # an odd number would end on the wrong side of a joint: a step with the sky in it
    foot, mid = 1.05, 0.75  # how much of the post an end and a middle piece use
    k = length / (2 * foot + (n - 2) * mid)
    size = np.array([w, k, d], np.float32)
    body = leg.cut(1, 0.3, 1)
    body = S.Soup(body.P - np.array([0, 0.3, 0], np.float32), body.N, body.UV)
    out = [S.Soup(leg.P * size, leg.N, leg.UV)]
    for i in range(n - 2):
        t = flipped(body, 1) if i % 2 == 0 else body
        at = foot + (i + (i % 2 == 0)) * mid
        out.append(S.Soup((t.P + np.array([0, at, 0], np.float32)) * size, t.N, t.UV))
    t = flipped(leg, 1)
    out.append(S.Soup((t.P + np.array([0, length / k, 0], np.float32)) * size, t.N, t.UV))
    return grained(joined(out), w, d, own)


def grained(s, w, d, own):
    """a beam along y, w x d across, in the ordered oak (wood.py) at its true size: its streaks run up the beam, and the picture lies round it from side to
    side. The post's own picture, drawn out over fifteen metres, had two dots to a hand's breadth"""
    n = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    x, y, z = np.moveaxis(s.P.astype(np.float64), 2, 0)
    east = np.abs(n[:, 0]) >= np.abs(n[:, 2])
    side = np.where(east, np.where(n[:, 0] > 0, 0, 2), np.where(n[:, 2] > 0, 1, 3))[:, None]
    round_ = np.choose(side, [z, (d + w) / 2 - x, d + w - z, 1.5 * (d + w) + x])
    round_ = round_ + (0.06 if own % 2 else -0.06) * y  # a little askew, so that a knot does not come again right above itself
    end = (np.abs(n[:, 1]) > 0.7 * np.linalg.norm(n, axis=1))[:, None]
    round_, up = np.where(end, x, round_), np.where(end, z, y)
    at = np.stack([round_ / OAK + own * 0.618 % 1, up / OAK + own * 0.414 % 1], -1)
    return S.Soup(s.P, s.N, at.astype(np.float32))


def lying(s, along):
    """a beam that stood along y laid along x or z (its start at 0, going up x or north)"""
    M = {"x": [[0, 1, 0], [-1, 0, 0], [0, 0, 1]], "z": [[1, 0, 0], [0, 0, 1], [0, -1, 0]]}[along]
    return D.axes(s, M)


def spoke(s, side=0.0):
    """the wheel on a siege tower: 1.8 m across, 0.5 m wide, its axle along the cylinder's own y"""
    s = S.Soup(s.P * np.array([0.5 / 0.95, 0.45, 0.45], np.float32), s.N, s.UV)
    return D.axes(s, [[0, -1, 0], [1, 0, 0], [0, 0, 1]])


def merlons(crown, n=720):
    """(from, to), radians, of the merlons round a crown"""
    p = crown.P[crown.P[:, :, 1].max(1) > crown.box()[1][1] - 0.4]
    mid = np.arctan2(*p.mean(1)[:, [0, 2]].T)
    a = np.angle(np.exp(1j * (np.arctan2(p[:, :, 0], p[:, :, 2]) - mid[:, None])))
    on = np.zeros(n, bool)
    for t in np.linspace(0, 1, 40):  # every direction that one of its triangles covers
        on[np.floor((mid + a.min(1) * (1 - t) + a.max(1) * t + np.pi) / (2 * np.pi) * n).astype(int) % n] = True
    return net.arcs(on)


def around(s, frm, to):
    """angles about the axis: the directions `frm` (growing, one whole turn) go to `to`"""
    frm, to = np.asarray(frm, float), np.asarray(to, float)

    def f(p):
        a = frm[0] + np.mod(np.arctan2(p[:, 0], p[:, 2]) - frm[0], 2 * np.pi)
        r = np.hypot(p[:, 0], p[:, 2])
        b = np.interp(a, frm, to)
        q = p.copy()
        q[:, 0], q[:, 2] = np.sin(b) * r, np.cos(b) * r
        return q

    return s.moved(f)


def rook(t, radius, height, seed=3):
    """a chess rook out of the tower's foot, courses and crown, `radius` its foot's"""
    k = radius / 6.7
    s, _ = T.stack(t["foot"], t["courses"], t["crown"], height / k, seed=seed)
    return S.Soup(s.P * np.float32(k), s.N, s.UV)


def crane_rook(t, seed=8):
    """the rook that hangs from the crane: six merlons where the grey box's stand, gaps to the north and the south, its floor at y 0"""
    c = CRANE
    crown = t["crown"]
    m = merlons(crown)
    assert len(m) == 6, m
    half = np.arcsin(0.75 / 3.35)
    frm, to = [], []
    for i, (a, b) in enumerate(m):
        mid = np.radians(30 + 60 * i)
        frm += [a, b]
        to += [mid - half, mid + half]
    frm, to = frm + [frm[0] + 2 * np.pi], to + [to[0] + 2 * np.pi]
    crown = around(crown.cut(1, 0.02, 1), frm, to)
    top = crown.box()[1][1]
    k = c["crown"] / 5.79
    crown = S.Soup(crown.P * np.array([k, 1, k], np.float32), crown.N, crown.UV)
    crown = K.spread(crown, 1, [0, 2.25, top], [-c["floor"], 0.0, c["merlon"]])
    kf, kb = c["foot"] / 6.7, c["body"] / 5.1
    foot = S.Soup(t["foot"].P * np.float32(kf / kb), t["foot"].N, t["foot"].UV)
    foot = T.trued(foot, foot.box()[1][1], False, 0.5)  # a slim foot: its upper edge out to where the body's first course begins
    y1 = -c["floor"] + 0.08
    body, _ = T.stack(foot, t["courses"], None, (y1 - c["low"]) / kb, seed=seed)
    flare = 0.9  # the body widens under the crown

    def f(p):
        q = p.copy()
        w = np.clip((p[:, 1] - (y1 - flare)) / flare, 0, 1)
        g = 1 + (5.41 * k / (5.1 * kb) - 1) * w * w * (3 - 2 * w)
        q[:, 0] *= g
        q[:, 2] *= g
        return q

    body = S.Soup(body.P * np.float32(kb) + np.array([0, c["low"], 0], np.float32), body.N, body.UV)
    # the plain drum inside is one long piece: it has to be cut to be bent like the stones before it
    at = [c["low"] - 1, *np.linspace(y1 - flare, y1, 6), y1 + 1]
    body = joined([body.slab(1, *e) for e in zip(at, at[1:])]).moved(f)
    return joined([body, crown])


def link(knight):
    """a link of the cranes' chains, standing along y: the quarter of the ring on the knight's collar that lies free of the neck, four times, its two bows
    drawn apart"""
    r = RING
    w = np.array(r["out"]) / np.linalg.norm(r["out"])
    v = np.array([0, 1, 0]) - w * w[1]
    v /= np.linalg.norm(v)
    M = np.stack([np.cross(v, w), v, w]).astype(np.float32)
    s = S.Soup((knight.P - np.float32(r["at"])) @ M.T, knight.N @ M.T, knight.UV).cut(1, 0, -1).cut(2, 0, 1)
    off = np.hypot(np.hypot(s.P[..., 0], s.P[..., 1]) - r["round"], s.P[..., 2]) - r["bar"]
    s = s.pick((np.abs(off) < 0.05).all(1))
    out = r["round"] + r["bar"]
    k = LINK["wide"] / 2 / out
    apart = LINK["long"] / 2 / k - out
    s = K.spread(s, 1, [-1, -0.05, 0], [-1 - apart, -0.05 - apart, 0])
    n = s.N.copy()
    for a in (1, 2):  # where a quarter meets its likeness neither leans over
        n[np.abs(s.P[..., a]) < 1e-4, a] = 0
    s = S.Soup(s.P * np.float32(k), n / np.linalg.norm(n, axis=-1, keepdims=True), s.UV)
    s = joined([s, flipped(s, 2)])
    return joined([s, flipped(s, 1)])


def strand(link, foot, top):
    """the chain that hangs along the grey box's rod from `top` to its load at `foot`, for the look pictures: RookRampartChains.cs"""
    foot, top = np.float64(foot), np.float64(top)
    d = (top - foot) / np.linalg.norm(top - foot)
    size, up = LINK["eye"]
    n = int((np.linalg.norm(top - foot) + LINK["over"] / d[1] - LINK["first"]) / LINK["pitch"]) + 1
    out = [S.Soup(link.P * np.float32(size) + np.float32([0, up, 0]), link.N, link.UV)]
    out += [moved(link if i % 2 else D.turned(link, 90), y=LINK["first"] + i * LINK["pitch"]) for i in range(n)]
    s = D.axes(joined(out), toward(d))
    return moved(s, *foot)


def toward(d):
    """the turn that brings y to the direction d, x as near to x as may be"""
    x = np.array([1.0, 0, 0]) if abs(d[0]) < 0.9 else np.array([0, 0, 1.0])
    u = x - d * d.dot(x)
    u /= np.linalg.norm(u)
    return np.stack([u, d, np.cross(u, d)], 1)


def strut(post, a, b, thick):
    """a square beam from the point a to the point b"""
    a, b = np.float64(a), np.float64(b)
    long = np.linalg.norm(b - a)
    own = int(np.abs(np.rint(10 * (a + 3 * b))).sum())  # the near and the far copy of a beam wear the same
    return moved(D.axes(timber(post, long, thick, thick, own=own), toward((b - a) / long)), *a)


def slotted(shell):
    """the siege tower's outside with a slot in its roof's front edge, where the bridge stands when it is drawn up, and open below, where its crew walks"""
    c, down = shell.P.mean(1), np.cross(shell.P[:, 1] - shell.P[:, 0], shell.P[:, 2] - shell.P[:, 0])
    down = down[:, 1] < -0.7 * np.linalg.norm(down, axis=1)
    shell = shell.pick(~(down & (c[:, 1] > 1.0) & (c[:, 1] < 2.0) & (np.abs(c[:, [0, 2]]).max(1) < 2.9)))
    x, z = 1.79, -3.04
    top, rest = shell.cut(1, 17.0, 1), shell.cut(1, 17.0, -1)
    lid = facing(top, (0, 1, 0), least=0.95)
    uv = lid.UV[np.linalg.norm(np.cross(lid.P[:, 1] - lid.P[:, 0], lid.P[:, 2] - lid.P[:, 0]), axis=1).argmax()].mean(0)
    front = top.cut(2, z, -1)
    ends = [capped(front, -x, 1, uv), capped(front, x, -1, uv), core((-x - 0.01, 17.08, z - 0.02), (x + 0.01, 17.415, z + 0.2), uv)]  # the roof is hollow
    for a, b, c, d in ((x + 0.04, 3.16, -3.27, z + 0.1), (-3.16, -x - 0.04, -3.27, z + 0.1), (-3.16, 3.16, 2.94, 3.285)):  # a lintel under its edges
        ends.append(core((a, 16.99, c), (b, 17.34, d), uv))
    return joined([rest, top.cut(2, z, 1), front.cut(0, -x, -1), front.cut(0, x, 1), *ends])


def lining(shell, post):
    """the siege tower's hides seen from within, where one climbs: the outside of each is brought over to the hide opposite it, which looks the same way from
    within, its beams pressed almost flat; and, apart from them, the inner sides of the posts that stand free"""
    at, to = [2.9, 3.07, 3.25, 3.6], [3.02, 3.0, 2.945, 2.92]  # how far out a hide's outside lies -> how far out its copy lies within
    out = []
    side = shell.slab(1, 1.26, 17.07).slab(2, -3.0, 3.0)
    side = K.spread(side, 1, [0, 16.9, 17.07], [0, 16.9, 17.2])  # up into the ceiling
    for k in (1, -1):
        a, b = zip(*sorted((-k * u, k * v) for u, v in zip(at, to)))
        out.append(K.spread(side.cut(0, -2.95 * k, -k), 0, a, b))
    front = D.turned(shell.slab(1, 1.26, FLOORS[-1]).slab(0, -3.0, 3.0).cut(2, -2.95, -1), 180)
    out.append(K.spread(front, 2, at, [-v for v in to]))
    posts = []
    for k in (1, -1):
        for y, z in ((0, 3.03), (FLOORS[-1] - 0.02, -3.03)):  # their outer sides close the corner behind the shell's own
            t = moved(timber(post, 17.1 - y, 0.49, 0.48, own=k + int(z)), 2.975 * k, y, z)
            posts.append(facing(t.cut(0, 3.05 * k, -k), (-k, 0, 0), (0, 0, -1), (0, 0, 1)))
    return joined(out), joined(posts)


def siege(shell, planks, ladder, post):
    """the tower with its floors (their hatches free) and its three ladders -> [(material, soup)]"""
    ceiling = boards(planks, -3.05, 3.05, -3.05, 3.05, 17.22, 0.13, sets=3).cut(1, 17.16, -1)
    floors = [boards(planks, -3, 3, -3, 3, FLOORS[0], sets=3), ceiling]
    for y, x in zip(FLOORS[1:], HATCH):
        floors += [
            boards(planks, -3, 3, -3, 1.0, y, sets=2),
            boards(planks, -3, x - 0.65, 1.0, 2.6, y),
            boards(planks, x + 0.65, 3, 1.0, 2.6, y),
            boards(planks, -3, 3, 2.6, 3.0, y, sets=4, turned=True, band=0.05),
        ]
    ladders = []
    for a, b, x in zip(FLOORS, FLOORS[1:], HATCH):
        rise = b - a + 0.5
        lean = 0.6 * rise / (b - a)
        ladders.append(leaning(stout(ladder, np.hypot(rise, lean), 0), np.arctan2(lean, rise), x, a, 1.8))
    hides, posts = lining(shell, post)
    return [("siege", joined([slotted(shell), hides])), ("timber", posts), ("planks", joined(floors)), ("ladder", joined(ladders))]


def rungs(ladder):
    """from where to where, in y, every rung of a ladder reaches"""
    y = np.sort(ladder.cut(0, -0.05, 1).cut(0, 0.05, -1).P[:, :, 1].ravel())  # between the rails there are only the rungs
    gap = np.flatnonzero(np.diff(y) > 0.05)
    return y[np.r_[0, gap + 1]], y[np.r_[gap, len(y) - 1]]


def stout(ladder, length, middles):
    """a ladder with thick logs, as the concept's: the long one with only so many of its middles (1: the generated ladder itself), drawn to `length` so that
    its logs are STOUT times as thick, its rungs evenly apart, its rails moved together until it is BROAD wide. It stays as deep as it was"""
    a, one, times = LONG
    top = a + one * (times - middles)
    s = joined([ladder.cut(1, a, -1), moved(ladder.cut(1, top if middles else top - 0.01, 1), y=a - top)])  # without a middle its two ends lap over a little
    high, side = float(s.box()[1][1]), float(ladder.box()[1][0])
    lo, hi = rungs(s)
    at = (lo + hi) / 2
    to = np.linspace(at[0] * STOUT, length - (high - at[-1]) * STOUT, len(at))
    half = (hi - lo) / 2 * STOUT
    s = K.spread(s, 1, [0, *np.stack([lo, hi], 1).ravel(), high], [0, *np.stack([to - half, to + half], 1).ravel(), length])
    inner = BROAD / 2 - (side - RAIL) * STOUT
    return K.spread(s, 0, [-side, -RAIL, RAIL, side], [-BROAD / 2, -inner, inner, BROAD / 2])


def leaning(s, a, x, y, z):
    """an upright ladder, foot at y 0, leaning north by the angle a, its foot at (x, y, z)"""
    M = np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]], np.float32)
    return S.Soup(s.P @ M.T + np.array([x, y, z], np.float32), s.N @ M.T, s.UV)


def ledge(merlons, x0, x1, y0, y1, z0, z1):
    """the banner's ledge along z (z south): merlons laid on their backs side by side, their round tops at x0, their feet in the wall at x1, pressed
    between y0 and y1"""
    n = int(round((z1 - z0) / MERLON))
    d = (z1 - z0) / n
    out = []
    for i in range(n):
        m = merlons[i % len(merlons)].cut(1, LIP + 0.1, 1)
        lo, hi = m.box()
        if i // len(merlons) % 2:
            m = flipped(m, 0)
        m = K.spread(m, 0, [-MERLON / 2, MERLON / 2], [-d / 2 - 0.02, d / 2 + 0.02])
        m = K.spread(m, 1, [lo[1], hi[1] - 0.45, hi[1]], [-x1, -x0 - 0.45, -x0])  # its round top keeps its shape
        m = K.spread(m, 2, [lo[2], hi[2]], [y0, y1])
        m = D.axes(m, [[0, -1, 0], [0, 0, 1], [-1, 0, 0]])  # a turn: its top to -x, its face up
        out.append(moved(m, z=z0 + (i + 0.5) * d))
    a, b = (y0 + y1) / 2, (y1 - y0) / 6
    return joined(out + [core((x0 + 0.5, a - b, z0 + 0.3), (x1, a + b, z1 - 0.3), plain(merlons[0]))])  # and stone in the grooves between them


def rail(ladder, length, thick):
    """one rail of the ladder alone, a round pole along y from 0 to length, `thick` of its own thickness: its outer half, where no rungs sit, twice"""
    at = 0.322  # where the rail is widest
    s = ladder.cut(0, at, 1)
    lo, hi = s.box()
    s = S.Soup(s.P - np.float32([at, 0, (lo[2] + hi[2]) / 2]), s.N, s.UV)
    s = joined([s, flipped(s, 0)])
    return S.Soup(s.P * np.float32([thick, length / hi[1], thick]), s.N, s.UV)


def forked(ladder, length=4.6):
    """a rook defender's pole, its middle at the origin: a round pole whose lower end parts in two (what stands off from a ladder's rail)"""
    s = [moved(rail(ladder, length, 0.8), y=-length / 2)]
    for k in (-1, 1):
        s.append(moved(D.axes(rail(ladder, 0.75, 0.62), toward(np.array([np.sin(np.radians(30)) * k, -np.cos(np.radians(30)), 0]))), y=0.12 - length / 2))
    return joined(s)


def cart(planks, wheel, ladder, floor=1.7):
    """what runs on a gantry's two beams and lets the chains down between them: a floor of boards on four wheels, on it two drums on one axle. y 0 is the grey
    box's trolley, 0.7 m under the beams' lower side; floor: the beams' upper side from there"""
    k = lambda wide, across: np.array([wide / 0.95, across / 4, across / 4])  # noqa: E731
    small, drum = (wheel.moved(lambda p, k=k(*size): p * k) for size in ((0.42, 1.0), (0.62, 1.7)))
    wheels = [moved(small, x, floor + 0.5, z) for x in (-2.2, 2.2) for z in (-1.0, 1.0)]
    top = floor + 1.25
    wheels += [moved(D.axes(drum, toward(np.array([0, np.cos(a), np.sin(a)]))), x, top + 0.55, 0) for x, a in ((-0.85, 0.0), (0.85, 0.4))]
    axle = moved(D.axes(rail(ladder, 3.2, 1.2), toward(np.array([1.0, 0, 0]))), -1.6, top + 0.55, 0)
    return [("planks", boards(planks, -2.75, 2.75, -1.55, 1.55, top, 0.3, sets=2)), ("wheel", joined(wheels)), ("ladder", axle)]


def lighter(have):
    """still lighter copies of some pieces, for what hangs or stands in great numbers. pieces.npz brings them along: making them needs more than Blender"""
    return dict(
        ladder=light.half(have["ladder"]["far"], 0.4),
        post=light.half(leg(have["siege"]["soup"]), 0.45, round_=False),
        link=light.half(link(have["knight"]["soup"]), 0.35),
    )


def devices(have):
    """every outfit that hangs on a moving object: file name -> [(material, soup)], and the far copies. have: the pickles by name"""

    less = have.get("lighter") or lighter(have)

    def made(far):
        g = lambda n: have[n]["far" if far else "soup"]  # noqa: E731
        t = T.evened(have["tower"]["far" if far else "parts"])
        planks, ladder = reversible(g("planks")), g("ladder")
        floor = reversible(g("planks"), have["planks"]["far"])  # one walks on them and seldom sees them from below
        post = leg(g("siege")) if not far else less["post"]
        out = {
            "ladder_a": [("ladder", stout(ladder, 6.45, 1))],
            "ladder_b": [("ladder", stout(ladder, 6.45, 1).mirrored())],
            "siege_tower": siege(g("siege"), floor, ladder if not far else less["ladder"], post),
            "siege_wheel": [("wheel", spoke(g("wheel")))],
            "siege_bridge": [("planks", boards(planks, -1.7, 1.7, -3.6, 0.0, sets=2))],
            "trapdoor": [("planks", boards(planks, -1.46, 1.46, -2.94, -0.02, 0.025, 0.07))],
            "drill_rook": [("rook", rook(t, 1.42, 4.2))],
            "defender_rook": [("rook", rook(t, 0.86, 2.81, seed=5))],
            "crane_rook": [("rook", crane_rook(t))],
            "knight": [("knight", g("knight"))],
            "treadwheel": [("wheel", g("wheel"))],
            "trolley": cart(planks, have["wheel"]["far"], ladder),  # high up and small: light wheels will do
            "forked_pole": [("ladder", forked(less["ladder"]))],
            # the king's banner hangs from a pole along z, where its rungs sat turned to the wall; the pennants' poles stand
            "banner_rod": [("ladder", moved(D.axes(rail(ladder, 5.8, 0.8), [[-1, 0, 0], [0, 0, 1], [0, 1, 0]]), z=-2.9))],
            "pennant_pole": [("ladder", moved(D.axes(rail(ladder, 3.6, 0.6), [[-1, 0, 0], [0, 1, 0], [0, 0, -1]]), y=-1.8))],
        }
        return out

    near, far = made(False), made(True)
    near["chain"] = far["chain"] = [("knight", less["link"])]  # one link
    return near, far


# ---------------------------------------------------------------- where the grey box puts them (RookRampartBuilder), x east, y up, z north
FACE1, WALL, FLOOR1, FLOOR2, FLOOR3 = 16.5, 10.5, 6.0, 14.0, 22.0
LADDERS = [-26.0, -22.0, -18.0, -14.0, -10.0, -6.0]
SIEGE = [(21.0, 30.0), (28.5, 30.0)]
CRANES = (-45.0, -36.75)
BEAM = 30.5


def on(p, q, x):
    return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])


def wall2_inner(x):
    return on((-66.0, 76.5), (-17.4, 69.0), x) + WALL


def wall3_face(x):
    return on((-63.0, 96.0), (-15.0, 105.0), x)


def gantry(post, x):
    """a crane's frame: four legs, a tie on every two of them, two beams over the yard on the ties, and knees that keep it upright"""
    zs, zn = wall2_inner(x) - 7.5, wall3_face(x) + 9.4
    beam = lambda length, w, d: timber(post, length, w, d, 1.5 * max(w, d) / 0.6, own=len(s))  # noqa: E731
    s = []
    for e in (-2.2, 2.2):
        for z, y, way in ((zs, FLOOR2, 1), (zn, FLOOR3, -1)):
            s.append(moved(beam(BEAM - 0.7 - y, 0.7, 0.7), x + e, y - 0.05, -z))
            s.append(strut(post, (x + e, BEAM - 2.7, -z), (x + e, BEAM + 0.25, -(z + way * 2.8)), 0.42))
            s.append(strut(post, (x + e, BEAM - 2.5, -z), (x + e * 0.12, BEAM - 0.45, -z), 0.4))
        s.append(moved(lying(beam(zn - zs + 2.6, 0.74, 1.0), "z"), x + e, BEAM + 0.5, -(zs - 1.3)))
    for z in (zs, zn):
        s.append(moved(lying(beam(6.2, 0.74, 0.74), "x"), x - 3.1, BEAM - 0.37, -z))
    return joined(s)


def statics(have, far=False):
    """what stands still beside the castle, in the section's frame (z south): name -> (material, soup)"""
    g = lambda n: have[n]["far" if far else "soup"]  # noqa: E731
    out = {}
    for i, x in enumerate((-ROOF["x"], ROOF["x"])):
        r = D.turned(g("roof"), 40.0 * i)
        out["gatehouse roof %d" % (i + 1)] = ("roof", moved(r, x, ROOF["y"], -ROOF["z"]))
        out["roof pole %d" % (i + 1)] = ("ladder", moved(rail(g("ladder"), ROOF["pole"], 0.75), x, ROOF["top"] - ROOF["pole"], -ROOF["z"]))
    post = leg(have["siege"]["soup"])
    if far:
        post = (have.get("lighter") or lighter(have))["post"]
    planks, ladder = reversible(g("planks")), g("ladder")
    for n, x, wheel in zip(("rook", "knight"), CRANES, (CRANES[0] - 5, CRANES[1] + 5)):
        out["gantry " + n] = ("timber", gantry(post, x))
        y, z = FLOOR3 + 2.1, wall3_face(wheel) + 6.5  # the treadwheel turns on an axle between two trestles
        feet = [strut(post, (wheel + e, FLOOR3 - 0.05, -(z + f * 1.35)), (wheel + e, y + 0.25, -(z + f * 0.08)), 0.3) for e in (-0.82, 0.82) for f in (-1, 1)]
        out["wheel trestles " + n] = ("timber", joined(feet))
        out["wheel axle " + n] = ("ladder", moved(D.axes(rail(ladder, 2.1, 1.3), toward(np.array([1.0, 0, 0]))), wheel - 1.05, y, -z))
    # what the knight is set down on
    out["landing"] = ("planks", moved(boards(planks, -2.2, 2.2, -2.2, 2.2, 0.05, 0.1, sets=2), CRANES[1], FLOOR3, -(wall3_face(CRANES[1]) + 3.5)))
    out["banner ledge"] = ("wall", ledge(have["wall"]["far" if far else "parts"]["merlons"], -16.2, -14.55, 25.35, 26.0, -122.5, -108.0))
    return out


def standing(outfits):
    """the outfits where the grey box shows its devices at rest: [(material, soup)] in the section's frame, for the look pictures"""
    out = []

    def put(name, x, y, z, f=lambda s: s):
        for m, s in outfits[name]:
            out.append((m, moved(f(s), x, y, -z)))

    a = np.arctan2(16.6 - 14.94, 7.68 - 1.5)
    for i, x in enumerate(LADDERS):
        put("ladder_b" if i % 2 else "ladder_a", 0, 0, 0, lambda s: leaning(s, a, x, 1.5, -14.94))  # noqa: B023
    for x, z in SIEGE:
        put("siege_tower", x, 0, z)
        for sx in (-3.2, 3.2):
            for sz in (-2.0, 2.0):
                put("siege_wheel", x + sx, 0.9, z + sz, lambda s: D.axes(s, [[0, 1, 0], [-1, 0, 0], [0, 0, 1]]))
        put("siege_bridge", x, FLOORS[-1], z + 3.08, lambda s: D.axes(s, [[1, 0, 0], [0, 0, -1], [0, 1, 0]]))  # drawn up
    for i in range(5):
        for j in range(3):
            put("trapdoor", 1.5 + 3 * i, FLOOR1 - 0.02, 18.02 + 3 * j)
    mid = lambda i: (i + 0.5) * 3.6  # noqa: E731
    for x, z in ((mid(2), mid(0)), (mid(0), mid(3)), (mid(6), mid(0)), (mid(0), mid(6))):
        put("drill_rook", x - 16.2, FLOOR2, z + 54.3)
    for x in (LADDERS[0], LADDERS[3]):
        put("defender_rook", x, FLOOR1, FACE1 + 3.0)
    rc, kn = CRANES
    zr, zk = wall2_inner(rc) + 3.9, wall2_inner(kn) + 2.4
    put("crane_rook", rc, FLOOR2, zr)
    put("knight", kn, FLOOR2 - 2.4, zk)
    put("trolley", rc, BEAM - 0.7, zr)
    put("trolley", kn, BEAM - 0.7, zk)
    chain, top = outfits["chain"][0][1], BEAM - 0.8
    # the rook's from the middles of its merlons, not from the grey box's, which stand 3.35 m from its axis: RookRampartChains.Inward
    rods = [((rc + e * 2.82, FLOOR2 + 1.15, -zr), (rc + e * 1.34, top, -zr)) for e in (-1, 1)] + [((kn, FLOOR2 - 2.4 + 5.95, -zk), (kn, top, -zk))]
    out += [("knight", strand(chain, *rod)) for rod in rods]
    for x in (rc - 5, kn + 5):
        put("treadwheel", x, FLOOR3 + 2.1, wall3_face(x) + 6.5)
    return out
