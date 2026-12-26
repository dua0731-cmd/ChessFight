"""Whether what a pawn touches is what one sees. The colliders are the grey box's own and the models only lie over them: so rays go out from thousands of places where a pawn can
stand, against the solid grey box and against the models.

    python touch.py feet            where feet would sink into the floor that is drawn (+) or float over it (-)
    python touch.py sides           where the body would sink into a drawn wall (it stands before the solid one) or stop short of it (behind it)
    python touch.py backs           where the follow camera sees into something: the first face on a ray is turned away, the game does not draw it

A table each, the worst first, by model, material and grey object; half a minute. What moves stands where the grey box starts it.
"""

import sys

import numpy as np
import quicklook as Q
from embreex import rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh
from grey import Grey

PLACES = {"feet": 120000, "sides": 60000, "backs": 40000}
BODY = (0.35, 0.75)  # the heights at which a wall is felt
REACH = 1.5
NORTH = np.array([1, 1, -1])  # what is printed counts z north, as the builder does


class Heap:
    """triangles with a name each, and what a ray meets first among them"""

    def __init__(self, parts):
        self.names = list(dict.fromkeys(n for n, _ in parts))
        number = {n: i for i, n in enumerate(self.names)}
        self.P = np.concatenate([p for _, p in parts]).astype(np.float32)
        self.name = np.concatenate([np.full(len(p), number[n], np.int32) for n, p in parts])
        n = np.cross(self.P[:, 1] - self.P[:, 0], self.P[:, 2] - self.P[:, 0])
        self.area = np.linalg.norm(n, axis=1) / 2
        self.N = n / np.maximum(2 * self.area, 1e-12)[:, None]
        self.tree = rtcs.EmbreeScene()
        self.mesh = TriangleMesh(self.tree, self.P)

    def meet(self, at, way):
        """(the triangle's number, -1: none; how far away; whether its front looks at whoever sends the ray)"""
        at, way = at.astype(np.float32), way.astype(np.float32)
        t = self.tree.run(at, way, query="INTERSECT").astype(np.int64)
        far = np.where(t < 0, 99.0, self.tree.run(at, way, query="DISTANCE"))
        return t, far, (t >= 0) & (np.einsum("ij,ij->i", self.N[t], way) < 0)


def drawn(g):
    parts = []
    for name, book, turn, at in Q.rows(g):
        for m, s in Q.copy(book, name, "near"):
            p = s.P @ turn.T.astype(np.float32) + at.astype(np.float32)
            parts.append((name + "|" + m, p[:, ::-1] if np.linalg.det(turn) < 0 else p))
    return Heap(parts + [("grey|" + m, s.P) for m, s in Q.left(g).items()])


def solid(g):
    """turned into the pieces' frame (z = - north), so that its faces must be turned round, too"""
    return Heap([(o["name"], (g.triangles(o)[0] * NORTH)[:, ::-1]) for o in g.objects if o["mesh"] >= 0 and o["solid"]])


def standing(hard, seen, count, rng):
    """places on the way where a pawn can stand: a solid top with air over it and something drawn about there"""
    mid, low = hard.P.mean(1), hard.N[:, 1] > 0.7
    way = low & (mid[:, 1] > 3) & (mid[:, 1] < 22) & (mid[:, 2] < -1) & (mid[:, 2] > -186) & (np.abs(mid[:, 0]) < np.where(mid[:, 2] < -120, 14, 10.8)) & (np.abs(hard.P[..., 0]).max(1) < 25)
    w = np.minimum(hard.area * way, 12)
    t = rng.choice(len(w), count, p=w / w.sum())
    foot = np.einsum("nc,ncd->nd", rng.dirichlet((1, 1, 1), count), hard.P[t])
    down, over = np.tile([0, -1.0, 0], (count, 1)), foot + (0, 0.6, 0)
    a, b, c = hard.meet(over, down), seen.meet(over, down), hard.meet(over, -down)
    fine = a[2] & (np.abs(a[1] - 0.6) < 0.02) & (c[1] > 0.6)
    for way in ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0.7, 0.5, 0.5), (-0.7, 0.5, -0.5), (0, 1, 0)):  # not one inside a piece or under a floor
        t_, _, front = seen.meet(over, np.tile(np.array(way) / np.linalg.norm(way), (count, 1)))
        fine &= (t_ < 0) | front
    return foot[fine], t[fine], np.where(b[2], 0.6 - b[1], np.nan)[fine]


def table(rows, title, most=40):
    """rows: [(what, amounts, places)]"""
    print(title)
    for what, v, at in sorted(rows, key=lambda r: -len(r[1]))[:most]:
        print("  %-62s x%5d   %+.2f / %+.2f / %+.2f   e.g. %s" % (what, len(v), *np.percentile(v, (10, 50, 90)), np.round(np.median(at * NORTH, 0), 1).tolist()))


def grouped(keys, v, at):
    keys = np.array(keys)
    return [(k, v[keys == k], at[keys == k]) for k in np.unique(keys)]


def feet(hard, seen, rng):
    foot, t, high = standing(hard, seen, PLACES["feet"], rng)
    print("%d places, nothing drawn within reach at %d" % (len(foot), np.isnan(high).sum()))
    off = np.abs(high) > 0.05
    table(grouped([hard.names[hard.name[k]] for k in t[off]], high[off], foot[off]), "the floor that is drawn lies more than 5 cm higher (+) or lower (-):")


def sides(hard, seen, rng):
    foot, _, high = standing(hard, seen, PLACES["sides"], rng)
    foot = foot[np.abs(high) < 0.15]
    print("%d places" % len(foot))
    keys, gaps, at = [], [], []
    for tall in BODY:
        for q in range(8):
            way = np.tile([np.cos(q * np.pi / 4), 0, np.sin(q * np.pi / 4)], (len(foot), 1))
            a, b = hard.meet(foot + (0, tall, 0), way), seen.meet(foot + (0, tall, 0), way)
            square = np.abs(np.einsum("ij,ij->i", hard.N[a[0]], way))
            gap = (a[1] - b[1]) * square
            k = a[2] & (a[1] < REACH) & (b[1] < REACH) & (square > 0.5) & (np.abs(gap) > 0.1)
            keys += ["%s before %s" % (seen.names[seen.name[i]], hard.names[hard.name[j]]) for i, j in zip(b[0][k], a[0][k])]
            gaps.append(gap[k])
            at.append(foot[k])
    keys, gaps, at = np.array(keys), np.concatenate(gaps), np.concatenate(at)
    for sign, title in ((1, "drawn before the solid wall by more than 10 cm, the body sinks in:"), (-1, "drawn behind it, the body stops short:")):
        k = gaps * sign > 0
        table(grouped(keys[k], gaps[k], at[k]), title, 30)


def backs(hard, seen, rng, rays=300):
    foot, _, _ = standing(hard, seen, PLACES["backs"], rng)
    n, head = len(foot), foot + (0, 0.7, 0)
    yaw, pitch, far = rng.uniform(0, 2 * np.pi, n), np.radians(rng.uniform(-5, 55, n)), rng.uniform(2, 6, n)
    away = np.stack([np.sin(yaw) * np.cos(pitch), np.sin(pitch), np.cos(yaw) * np.cos(pitch)], 1)
    stop = np.minimum(hard.meet(head, away)[1], seen.meet(head, away)[1])
    eye = head + away * np.clip(np.minimum(stop - 0.25, far), 0.1, None)[:, None]
    u = np.cross(-away, [0, 1, 0])
    u /= np.linalg.norm(u, axis=1, keepdims=True)
    v = np.cross(u, -away)
    a, b = rng.uniform(-1, 1, (n, rays, 1)), rng.uniform(-0.56, 0.56, (n, rays, 1))
    way = (-away[:, None] + a * u[:, None] + b * v[:, None]).reshape(-1, 3)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    at = np.repeat(eye, rays, 0)
    t, r, front = seen.meet(at, way)
    k = (t >= 0) & ~front
    inside = np.bincount(np.repeat(np.arange(n), rays)[k & (r < 0.4)], minlength=n) > rays // 10  # the camera itself stands in a model: PawnRushCameraClip.cs counts those
    k &= (r > 0.8) & ~np.repeat(inside, rays)
    print("%d cameras, %.2f %% of what they see is a back" % (n - inside.sum(), 100 * k.mean()))
    hit = (at + way * r[:, None])[k]
    table(grouped([seen.names[seen.name[i]] for i in t[k]], r[k], hit), "seen from behind, and how far away:")


if __name__ == "__main__":
    grey = Grey()
    {"feet": feet, "sides": sides, "backs": backs}[sys.argv[1]](solid(grey), drawn(grey), np.random.default_rng(1))
