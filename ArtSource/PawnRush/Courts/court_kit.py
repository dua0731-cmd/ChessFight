# R1178: the builder of the section courts (Docs/PawnRush/SECTION_COURTS.md): masonry, roofs, mouldings, windows, doors,
# railings and planting as plain arrays of faces, written to FBX by background Blender (bpy).
#
#   python c11_garden.py            (any Python with numpy and bpy 5.x; or blender -b --python c11_garden.py)
#
# Frame: the court's own, as in Unity. x across the way (the walls of the mini-games stand at |x| 22), y up (0 = the entry
# floor), z the way (0 = the section's exit, the teams' gates in the wall at z 24..30, the way out at z 36). A face's front
# is found from its normal, so nobody has to think about winding. Written as Blender x, z, y (Unity hangs every FBX of this
# game under a pivot turned 180 degrees about y, SectionCourtKit.Hang).
#
# A Kit builds one model in one level of detail: the same design code runs with lod 0 and lod 1 and every part becomes a
# node <part>_LOD0 / <part>_LOD1. Stone faces are laid block by block, each a block of its own with worn edges; at lod 1 a
# course is one strip.
#
# Vertex colours (attribute "HM") are what the garden's weathered stone reads (RoyalWaterGardenBuilder.Concept.cs, R480):
# R the piece's own shade (.5 none), G grime, B moss, A water streaks. Other materials ignore them.
import contextlib
import hashlib
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = "Assets/Resources/PawnRushCourts"
FBX_META = os.path.join(ROOT, "ArtSource/Common/ModelImportTemplate.fbx.meta")


def norm(v):
    v = np.asarray(v, float)
    n = np.linalg.norm(v, axis=-1, keepdims=True)
    return v / np.where(n < 1e-9, 1, n)


class Frame:
    """A plane to build on: o its origin, u to the right, v up, w out of it."""

    def __init__(self, o, u, v, w):
        self.o, self.u, self.v, self.w = (np.asarray(a, float) for a in (o, u, v, w))

    def at(self, u, v, w=0.):
        u, v, w = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float), np.asarray(w, float))
        return self.o + u[..., None] * self.u + v[..., None] * self.v + w[..., None] * self.w

    def moved(self, u=0., v=0., w=0.):
        return Frame(self.at(u, v, w), self.u, self.v, self.w)


def facing(way, at=0.):
    """The frame of a wall whose face looks -z ('s', as a player coming sees it), +z ('n'), +x ('e') or -x ('w'), at z or x = at."""
    return {"s": Frame((0, 0, at), (1, 0, 0), (0, 1, 0), (0, 0, -1)),
            "n": Frame((0, 0, at), (1, 0, 0), (0, 1, 0), (0, 0, 1)),
            "e": Frame((at, 0, 0), (0, 0, 1), (0, 1, 0), (1, 0, 0)),
            "w": Frame((at, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)),
            "up": Frame((0, at, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)),
            "down": Frame((0, at, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0))}[way]


class Hole:
    """An opening in a wall face: straight sides from v0 to the springing, then a curve (round, pointed, flat ellipse)."""

    def __init__(self, u, half, v0, spring, rise=None, shape="round", pad=0.):
        self.u, self.half, self.v0, self.spring, self.pad = u, half, v0, spring, pad
        self.rise = half if rise is None else rise
        self.shape = shape if self.rise > 1e-6 else "square"

    def grown(self, by):
        h = Hole(self.u, self.half + by, self.v0, self.spring, self.rise + by if self.shape != "square" else 0., self.shape)
        if self.shape == "square":
            h.spring += by
        return h

    @property
    def crown(self):
        return self.spring + (0. if self.shape == "square" else self.rise)

    def width(self, v):
        """Half the opening at height v, or None above it / under it."""
        if v < self.v0 - 1e-6 or v > self.crown + 1e-6:
            return None
        if v <= self.spring or self.shape == "square":
            return self.half
        t = min(1., (v - self.spring) / self.rise)
        if self.shape == "pointed":
            # two arcs through the springing and the point
            h, r = self.half, self.rise
            rad = (h * h + r * r) / (2 * h)
            return max(0., math.sqrt(max(0., rad * rad - (t * r) ** 2)) - (rad - h))
        return self.half * math.sqrt(max(0., 1 - t * t))

    def curve(self, n):
        """n + 1 points (u, v) of the arch from the left springing over the crown to the right one."""
        pts = []
        for i in range(n + 1):
            t = i / n
            if self.shape == "square":
                pts.append((self.u - self.half + 2 * self.half * t, self.spring))
            elif self.shape == "pointed":
                h, r = self.half, self.rise
                rad = (h * h + r * r) / (2 * h)
                top = math.asin(min(1., r / rad))
                a = top * (1 - abs(2 * t - 1))
                x = rad * math.cos(a) - (rad - h)
                pts.append((self.u + (-x if t < .5 else x), self.spring + rad * math.sin(a)))
            else:
                a = math.pi * (1 - t)
                pts.append((self.u + self.half * math.cos(a), self.spring + self.rise * math.sin(a)))
        return np.array(pts)


class Side:
    """Boxes of what stands along one side of a court by their depth behind its front (at |x| = face): near is the court's side."""

    def __init__(self, q, side, face):
        self.q, self.side, self.face = q, side, face
        self.F = facing("w" if side > 0 else "e", side * face)
        self.near, self.far = ("l", "r") if side > 0 else ("r", "l")

    def x(self, d):
        return self.side * (self.face + d)

    def box(self, d0, d1, y0, y1, z0, z1, mat, r=.03, skip="", **k):
        """skip: n (near) and o (far) beside a box's own letters."""
        a, b = sorted((self.x(d0), self.x(d1)))
        self.q.box(a, b, y0, y1, z0, z1, mat, r, skip.replace("n", self.near).replace("o", self.far), **k)

    def foot(self, mat, rim=22., z0=4.1, z1=23.95, y0=-1.8, y1=.36, course=.42, block=1.3):
        """The wall under the front at the mini-game's side (rim): what a drawbridge court's moat ends against."""
        self.q.ashlar(self.F.moved(w=self.face - rim - .08), z0, z1, y0, y1, mat, course=course, block=block, depth=.05, r=.04, jitter=0.)


class Part:
    def __init__(self):
        self.p, self.n, self.uv, self.c, self.k, self.m = [], [], [], [], [], []


class Kit:
    def __init__(self, lod=0, seed=1178, uv=1.):
        self.lod = lod
        self.rng = np.random.default_rng(seed)
        self.parts, self.mats, self.name = {}, [], "Part"
        self.ledges = [0.]                  # heights grime gathers on, for the vertex colours
        self.offset = np.zeros(3)
        self.turn = None
        self.own = set()                    # materials of which every stone takes a patch of the picture of its own
        self.grained = set()                # woods whose picture has its grain along u: every beam's runs along the beam

    # ------------------------------------------------------------------------------------------------------ parts
    def part(self, name):
        self.name = name
        return self

    @contextlib.contextmanager
    def apart(self, name):
        """What stands free of the wall it is built with, a part of its own: the follow camera stops at a wall's model
        (CameraShells), but goes by a part whose name says light or curtain."""
        last, self.name = self.name, name
        try:
            yield self
        finally:
            self.name = last

    @property
    def low(self):
        return self.lod > 0

    @contextlib.contextmanager
    def aside(self, seed=1):
        """What is built in here draws its chances from a row of its own: everything after it comes out as it did before."""
        rng, self.rng = self.rng, np.random.default_rng(seed)
        try:
            yield self
        finally:
            self.rng = rng

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def patch(self, mat, n=None):
        """Where in the picture a stone (or each of n) lies, for faces(shift=): nowhere else for a picture without joints."""
        if not (any(m in self.own for m in mat) if isinstance(mat, tuple) else mat in self.own):
            return None
        return self.rng.random((1 if n is None else n, 2)) * 8.

    def faces(self, P, mat, N=None, out=None, uv=None, tint=.5, moss=0., grime=None, shift=None, along=None):
        """P (n, k, 3): n faces of k corners. N: their normals (n, k, 3) or (n, 3); out: roughly which way they look.
        along: the way the picture's u runs (a wood's grain)."""
        P = np.asarray(P, float)
        if P.ndim == 2:
            P = P[None]
        n, k = P.shape[:2]
        if n == 0:
            return
        flat = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        if k == 4:
            flat = np.cross(P[:, 2] - P[:, 0], P[:, 3] - P[:, 1])
        good = np.linalg.norm(flat, axis=1) > 1e-9
        if not good.all():
            P = P[good]
            flat = flat[good]
            if N is not None:
                N = np.asarray(N, float) if np.asarray(N).ndim == 1 else np.asarray(N, float)[good]
            if out is not None and np.asarray(out).ndim == 2:
                out = np.asarray(out)[good]
            if uv is not None:
                uv = np.asarray(uv)[good]
            if np.ndim(tint):
                tint = np.asarray(tint)[good]
            if shift is not None and len(shift) > 1:
                shift = shift[good]
            n = len(P)
            if n == 0:
                return
        flat = norm(flat)
        if N is not None:
            N = np.asarray(N, float)
            if N.ndim == 1:
                N = np.broadcast_to(N, (n, k, 3))
            elif N.ndim == 2:
                N = np.broadcast_to(N[:, None], (n, k, 3))
            N = norm(N)
            ref = N.mean(axis=1)
        else:
            ref = np.broadcast_to(np.asarray(out, float), (n, 3)) if out is not None else flat
        turn = np.einsum("ij,ij->i", flat, ref) < 0
        P = P.copy()
        P[turn] = P[turn][:, ::-1]
        if N is None:
            f = flat.copy()
            f[turn] *= -1
            N = np.broadcast_to(f[:, None], (n, k, 3)).copy()
        else:
            N = N.copy()
            N[turn] = N[turn][:, ::-1]
        if uv is not None:
            uv = np.asarray(uv, float).copy()
            uv[turn] = uv[turn][:, ::-1]
        if self.turn is not None:
            P = P @ self.turn.T
            N = N @ self.turn.T
        P = P + self.offset
        if uv is None:
            f = np.abs(np.where(turn[:, None], -flat, flat))
            if self.turn is not None:
                f = np.abs(f @ self.turn.T)
            a = f.argmax(axis=1)
            uv = np.empty((n, k, 2))
            for axis, (i, j) in ((0, (2, 1)), (1, (0, 2)), (2, (0, 1))):
                s = a == axis
                uv[s] = P[s][:, :, (i, j)]
            if along is not None:
                t, face = np.asarray(along, float), np.where(turn[:, None], -flat, flat)
                if self.turn is not None:
                    t, face = t @ self.turn.T, face @ self.turn.T
                t = norm(t)
                b = np.cross(face, t)
                size = np.linalg.norm(b, axis=1)
                s = size > .3
                uv[s] = np.stack([P[s] @ t, np.einsum("nkj,nj->nk", P[s], b[s] / size[s][:, None])], -1)
            if shift is not None:
                uv = uv + np.asarray(shift)[:, None]
        col = np.zeros((n, k, 4))
        col[:, :, 0] = np.asarray(tint)[:, None] if np.ndim(tint) else tint
        y = P[:, :, 1]
        near = np.full(y.shape, 99.)
        for ledge in self.ledges:
            h = y - ledge
            near = np.where((h >= -.02) & (h < near), h, near)
        g = np.clip(1 - near / 1.4, 0, 1) ** 1.5 * .55
        g = np.where(N[:, :, 1] < -.5, np.maximum(g, .35), np.where(N[:, :, 1] > .7, np.maximum(g, .14), g))
        col[:, :, 1] = g if grime is None else grime
        col[:, :, 2] = moss
        q = self.parts.setdefault(self.name, Part())
        q.p.append(P.reshape(-1, 3)); q.n.append(N.reshape(-1, 3)); q.uv.append(uv.reshape(-1, 2)); q.c.append(col.reshape(-1, 4))
        q.k.append(np.full(n, k))
        if isinstance(mat, tuple):
            # a mix of stones: which one, by the stone's own tint (one for all its faces)
            of = np.array([self.mat(m) for m in mat])
            q.m.append(of[np.minimum((np.broadcast_to(tint, (n,)) * len(of)).astype(int), len(of) - 1)])
        else:
            q.m.append(np.full(n, self.mat(mat)))

    def grid(self, G, mat, N=None, out=None, uv=None, closed=False, tint=.5, moss=0.):
        """A (rows, columns, 3) grid of points as quads; N its points' normals (smooth), or flat ones looking to `out`."""
        G = np.asarray(G, float)
        r, c = G.shape[:2]
        j = np.arange(c if closed else c - 1)
        k = (j + 1) % c
        P = np.stack([G[:-1][:, j], G[1:][:, j], G[1:][:, k], G[:-1][:, k]], axis=2).reshape(-1, 4, 3)
        M = None
        if N is not None:
            N = np.asarray(N, float)
            M = np.stack([N[:-1][:, j], N[1:][:, j], N[1:][:, k], N[:-1][:, k]], axis=2).reshape(-1, 4, 3)
        T = None
        if uv is not None:
            uv = np.asarray(uv, float)
            kk = k if not closed else np.where(k == 0, c, k)
            T = np.stack([uv[:-1][:, j], uv[1:][:, j], uv[1:][:, kk], uv[:-1][:, kk]], axis=2).reshape(-1, 4, 2)
        self.faces(P, mat, N=M, out=out, uv=T, tint=tint, moss=moss)

    # ------------------------------------------------------------------------------------------------------ masonry
    def blocks(self, F, R, mat, depth=.05, r=.045, jitter=.012, puff=.22, tint=None, moss=0.):
        """Blocks of stone on the face F: R (n, 4) their u0, u1, v0, v1. Each stands `depth` out of the joints' plane, its
        edges worn over `r`; the joints are the grooves between them, so nothing has to lie behind."""
        R = np.asarray(R, float).reshape(-1, 4)
        n = len(R)
        if n == 0:
            return
        u0, u1, v0, v1 = R.T
        ru = np.minimum(r, (u1 - u0) * .3)
        rv = np.minimum(r, (v1 - v0) * .3)
        out = depth + (self.rng.random(n) - .5) * 2 * jitter
        tilt = (self.rng.random((n, 4)) - .5) * jitter
        A = np.stack([F.at(u0, v0), F.at(u1, v0), F.at(u1, v1), F.at(u0, v1)], axis=1)
        B = np.stack([F.at(u0 + ru, v0 + rv, out + tilt[:, 0]), F.at(u1 - ru, v0 + rv, out + tilt[:, 1]),
                      F.at(u1 - ru, v1 - rv, out + tilt[:, 2]), F.at(u0 + ru, v1 - rv, out + tilt[:, 3])], axis=1)
        signs = np.array([(-1, -1), (1, -1), (1, 1), (-1, 1)], float)
        NB = norm(F.w + puff * (signs[:, :1] * F.u + signs[:, 1:] * F.v))
        tint = self.rng.random(n) if tint is None else np.full(n, tint)
        shift = self.patch(mat, n)
        self.faces(B, mat, N=np.broadcast_to(NB, (n, 4, 3)), tint=tint, moss=moss, shift=shift)
        for i in range(4):
            j = (i + 1) % 4
            edge = [-F.v, F.u, F.v, -F.u][i]
            low = norm(F.w * .45 + edge)
            q = np.stack([A[:, i], A[:, j], B[:, j], B[:, i]], axis=1)
            nn = np.stack([low, low, NB[j], NB[i]])
            self.faces(q, mat, N=np.broadcast_to(nn, (n, 4, 3)), tint=tint, moss=moss, grime=.4, shift=shift)

    def cut_block(self, F, poly, worn, apex, mat, depth=.05, r=.045, puff=.22, tint=.5, moss=0.):
        """One block of any outline (u, v; counter-clockwise from in front), only its `worn` edges bevelled; its front is
        a fan from the corner `apex` (a block beside an arch is hollow on that side)."""
        poly = np.asarray(poly, float)
        n = len(poly)
        prev, nxt = np.roll(poly, 1, 0), np.roll(poly, -1, 0)
        d1, d2 = norm(poly - prev), norm(nxt - poly)
        n1, n2 = np.stack([-d1[:, 1], d1[:, 0]], 1), np.stack([-d2[:, 1], d2[:, 0]], 1)     # inward
        worn = np.asarray(worn, float)
        a, b = np.roll(worn, 1) * r, worn * r                                               # of the edge before and after
        inner = np.empty_like(poly)
        for i in range(n):
            M = np.stack([n1[i], n2[i]])
            if abs(np.linalg.det(M)) < .02:
                inner[i] = poly[i] + n2[i] * max(a[i], b[i])
            else:
                inner[i] = poly[i] + np.linalg.solve(M, [a[i], b[i]])
        T = F.at(inner[:, 0], inner[:, 1], depth)
        B = F.at(poly[:, 0], poly[:, 1])
        order = [(apex + i) % n for i in range(n)]
        tri = np.array([[T[order[0]], T[order[i]], T[order[i + 1]]] for i in range(1, n - 1)])
        shift = self.patch(mat)
        self.faces(tri, mat, N=F.w, tint=tint, moss=moss, shift=shift)
        for i in range(n):
            j = (i + 1) % n
            if not worn[i]:
                continue
            edge = -(n2[i][0] * F.u + n2[i][1] * F.v)
            self.faces([[B[i], B[j], T[j], T[i]]], mat, N=np.stack([norm(F.w * .45 + edge)] * 2 + [F.w] * 2)[None], tint=tint, moss=moss, grime=.4, shift=shift)

    def ashlar(self, F, u0, u1, v0, v1, mat, course=.65, block=1.25, depth=.05, r=.045, jitter=.012, holes=(), puff=.22, moss=0., spread=.35, pad=.12):
        """A wall face of blocks in courses, no joint over a joint, round the openings (whose rims are for `arch` to cover)."""
        rows = max(1, int(round((v1 - v0) / course)))
        h = (v1 - v0) / rows
        R, last = [], []
        holes = [q.grown(pad) if pad else q for q in holes]
        for k in range(rows):
            a, b = v0 + k * h, v0 + (k + 1) * h
            cuts = []
            for q in holes:
                lo, hi = max(a, q.v0), min(b, q.crown)
                if hi - lo < .02:
                    continue
                cuts.append((q.u, q))
            cuts.sort(key=lambda c: c[0])
            spans, start, open_left = [], u0, None
            for centre, q in cuts:
                wide = max(w for w in (q.width(max(a, q.v0)), q.width(min(b, q.crown)), q.width(min(max(q.spring, a), b))) if w is not None)
                spans.append((start, centre, open_left, q))
                start, open_left = centre, q
            spans.append((start, u1, open_left, None))
            joints = []
            for s, e, lq, rq in spans:
                # the straight part of the span, then the two pieces at the openings
                def edge(q, v):
                    w = q.width(min(max(v, q.v0), q.crown))
                    return 0. if v > q.crown or w is None else w
                def reach(q):
                    return max(edge(q, a + 1e-4), edge(q, b - 1e-4), edge(q, min(max(q.spring, a), b)))
                left = s + (reach(lq) if lq else 0.)
                right = e - (reach(rq) if rq else 0.)
                if right - left < .05 and (lq or rq) and not (lq and rq):
                    pass
                least = block * .42
                inner0, inner1 = left, right
                if lq and right - left > least * 1.6:
                    inner0 = left + block * (.35 + .4 * self.rng.random())
                if rq and right - inner0 > least * 1.6:
                    inner1 = right - block * (.35 + .4 * self.rng.random())
                if inner1 < inner0:
                    inner0 = inner1 = (left + right) / 2
                if lq:
                    self._beside(F, lq, inner0, a, b, 1, mat, depth, r, puff, moss)
                    joints.append(inner0)
                if rq:
                    self._beside(F, rq, inner1, a, b, -1, mat, depth, r, puff, moss)
                    joints.append(inner1)
                x = inner0
                if self.low:
                    if inner1 - inner0 > .02:
                        R.append((inner0, inner1, a, b))
                    continue
                n = max(1, int(round((inner1 - inner0) / block)))
                if inner1 - inner0 < .02:
                    continue
                w = 1 + (self.rng.random(n) - .5) * 2 * spread
                if (k & 1) and n > 1:
                    w[0] *= .55
                e_ = inner0 + np.concatenate([[0], np.cumsum(w / w.sum())]) * (inner1 - inner0)
                # no joint within 12 cm of one in the course below
                for i in range(1, len(e_) - 1):
                    for j in last:
                        if abs(e_[i] - j) < .12:
                            e_[i] += .16 if e_[i] >= j else -.16
                e_ = np.maximum.accumulate(np.clip(e_, inner0, inner1))
                for i in range(len(e_) - 1):
                    if e_[i + 1] - e_[i] > .05:
                        R.append((e_[i], e_[i + 1], a, b))
                    else:
                        e_[i + 1] = e_[i]
                joints.extend(e_[1:-1])
            last = joints
        self.blocks(F, R, mat, depth, r, jitter, puff, moss=moss)

    def _beside(self, F, q, far, a, b, side, mat, depth, r, puff, moss):
        """The block between an opening's edge and `far` (side 1: right of the opening, -1: left)."""
        vs = [a] + [v for v in (q.v0, q.spring, q.crown) if a + .02 < v < b - .02] + [b]
        fine = []
        for i in range(len(vs) - 1):
            m = 3 if vs[i + 1] > q.spring + .01 and q.shape != "square" else 1
            if m > 1 and q.shape == "round" and q.rise < q.half * .6:
                # a wide flat arch: even steps round it (even ones in height leave a long straight edge hanging in at its crown)
                t0, t1 = (math.asin(min(1., max(0., (v - q.spring) / q.rise))) for v in vs[i:i + 2])
                m = max(m, math.ceil((t1 - t0) / (.2 if not self.low else .35)))
                fine += [vs[i]] + [q.spring + q.rise * math.sin(t0 + (t1 - t0) * t / m) for t in range(1, m)]
                continue
            fine += [vs[i] + (vs[i + 1] - vs[i]) * t / m for t in range(m)]
        fine.append(b)
        pts = []
        for v in fine:
            w = 0. if v < q.v0 - 1e-6 or v > q.crown + 1e-6 else q.width(v)
            if abs(v - q.v0) < 1e-6 and v > a + .01:
                pts.append((q.u, v))                    # a step in under the sill
            pts.append((q.u + side * w, v))
            if abs(v - q.crown) < 1e-6 and q.shape == "square" and v < b - .01:
                pts.append((q.u, v))                    # and over a flat head
        # a step where the opening starts or ends inside the course
        clean = []
        for i, p in enumerate(pts):
            clean.append(p)
        if side > 0:
            poly = [(far, a), (far, b)] + clean[::-1]
            worn = [1, 1] + [0] * (len(clean) - 1) + [1]
            apex = 0 if b <= q.spring + .01 else 1
        else:
            poly = [(far, b), (far, a)] + clean
            worn = [1, 1] + [0] * (len(clean) - 1) + [1]
            apex = 1 if b <= q.spring + .01 else 0
        area = 0.
        for i in range(len(poly)):
            x0, y0 = poly[i]
            x1, y1 = poly[(i + 1) % len(poly)]
            area += x0 * y1 - x1 * y0
        if abs(area) < .01:
            return
        self.cut_block(F, poly, worn, apex, mat, depth, r, puff, tint=self.rng.random(), moss=moss)

    def drum(self, x, z, radius, y0, y1, mat, course=.65, block=1.1, depth=.05, r=.045, jitter=.012, puff=.12, top=None, arc=(0., 360.), moss=0.):
        """A round tower's face in courses (arc: degrees from +x towards +z), its radius going to `top` where it is given."""
        rows = max(1, int(round((y1 - y0) / course)))
        span = math.radians(arc[1] - arc[0])
        n = max(6, int(round(radius * span / block)))
        if self.low:
            n = max(8, n * 2 // 3)
        full = abs(span) > 6.28
        last = radius if top is None else top
        # the courses' joints are staggered, so their many-sided rings do not meet edge to edge: a core close behind them
        core = math.cos((1. if self.low else 1.3) * abs(span) / (2 * n)) - .02 / radius
        # (the far model's few sides are even and its stones have no beds: there it stands right behind them)
        self.lathe(x, z, [(radius * core, y0), (last * core, y1)], mat, n=(n * 10 + 2) // 3 if self.low else max(8, n * 2 // 3), arc=None if full else arc)
        for k in range(rows):
            a, b = y0 + (y1 - y0) * k / rows, y0 + (y1 - y0) * (k + 1) / rows
            ra, rb = radius + (last - radius) * k / rows, radius + (last - radius) * (k + 1) / rows
            shift = .5 if k & 1 and full else 0.
            e = math.radians(arc[0]) + span * (np.arange(n + 1) + shift) / n
            if not self.low:
                w = (self.rng.random(n + 1) - .5) * .3 * span / n
                w[-1] = w[0]
                e = e + w
                if not full:
                    e[0], e[-1] = math.radians(arc[0]), math.radians(arc[1])
            a0, a1 = e[:-1], e[1:]
            out = depth + (self.rng.random(n) - .5) * 2 * jitter
            g = r / radius
            rv = min(r, (b - a) * .3)
            def P(t, y, R):
                return np.stack([x + np.cos(t) * R, np.broadcast_to(y, t.shape), z + np.sin(t) * R], -1)
            A = np.stack([P(a0, a, ra), P(a1, a, ra), P(a1, b, rb), P(a0, b, rb)], 1)
            B = np.stack([P(a0 + g, a + rv, ra + out), P(a1 - g, a + rv, ra + out), P(a1 - g, b - rv, rb + out), P(a0 + g, b - rv, rb + out)], 1)
            def D(t):
                return np.stack([np.cos(t), np.zeros_like(t), np.sin(t)], -1)
            up = np.array([0, 1., 0])
            na, nb = D(a0 + g), D(a1 - g)
            NB = norm(np.stack([na - puff * up, nb - puff * up, nb + puff * up, na + puff * up], 1))
            tint = self.rng.random(n)
            self.faces(B, mat, N=NB, tint=tint, moss=moss)
            mid = D((a0 + a1) / 2)
            along = np.stack([-np.sin((a0 + a1) / 2), np.zeros(n), np.cos((a0 + a1) / 2)], -1)
            for i, edge in enumerate((np.broadcast_to(-up, mid.shape), along, np.broadcast_to(up, mid.shape), -along)):
                j = (i + 1) % 4
                low = norm(mid * .45 + edge)
                self.faces(np.stack([A[:, i], A[:, j], B[:, j], B[:, i]], 1), mat, N=np.stack([low, low, NB[:, j], NB[:, i]], 1), tint=tint, moss=moss, grime=.4)
            # its stones' beds in to the core: a stone's corner stands out over the course under it, and past the corner one
            # saw through the hollow tower, to the sky
            if not self.low:
                for y, R, way in ((a, ra, -up), (b, rb, up)):
                    self.faces(np.stack([P(a0, y, R), P(a1, y, R), P(a1, y, R * core * .9), P(a0, y, R * core * .9)], 1), mat, out=way, tint=tint, moss=moss, grime=.6)

    def cbox(self, F, u0, u1, v0, v1, w0, w1, mat, r=.03, skip="", puff=.12, tint=None, moss=0., along=None):
        """A block with worn edges all round. skip: the sides nobody sees: l r (u), d t (v), b f (w). along: the grain's way
        (0 u, 1 v, 2 w), its longest side unless said."""
        small = min(u1 - u0, v1 - v0, w1 - w0)
        # the far model's edges come without their corners: on a thing as small as that one saw through it
        r = 0. if self.low and r > small * .25 else min(r, small * .4)
        lo, hi = np.array([u0, v0, w0], float), np.array([u1, v1, w1], float)
        axes = np.stack([F.u, F.v, F.w])
        tint = self.rng.random() if tint is None else tint
        shift = self.patch(mat)
        grain = None
        if not isinstance(mat, tuple) and mat in self.grained:
            grain = axes[int(np.argmax(hi - lo)) if along is None else along]
        gone = {("l", "r")[0]: (0, -1), "r": (0, 1), "d": (1, -1), "t": (1, 1), "b": (2, -1), "f": (2, 1)}
        gone = {gone[c] for c in skip}
        def pt(s, inset):
            """The corner s (signs) moved in along the axes in `inset`."""
            q = np.where(np.array(s) > 0, hi, lo).astype(float)
            for i in range(3):
                q[i] -= s[i] * r * inset[i]
            return F.o + q @ axes
        for ax in range(3):
            i, j = [k for k in range(3) if k != ax]
            for sg in (-1, 1):
                if (ax, sg) in gone:
                    continue
                c = []
                nn = []
                for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    s = [0, 0, 0]
                    s[ax], s[i], s[j] = sg, a, b
                    ins = [1, 1, 1]
                    ins[ax] = 0
                    if (i, a) in gone:
                        ins[i] = 0
                    if (j, b) in gone:
                        ins[j] = 0
                    c.append(pt(s, ins))
                    nn.append(norm(sg * axes[ax] + puff * (a * axes[i] + b * axes[j])))
                self.faces([c], mat, N=np.array(nn)[None], tint=tint, moss=moss, shift=shift, along=grain)
        if self.low or r < .004:
            if r >= .004:
                self._edges(F, lo, hi, r, gone, axes, pt, mat, tint, moss, False, shift, grain)
            return
        self._edges(F, lo, hi, r, gone, axes, pt, mat, tint, moss, True, shift, grain)

    def _edges(self, F, lo, hi, r, gone, axes, pt, mat, tint, moss, corners, shift=None, grain=None):
        for ax in range(3):
            i, j = [k for k in range(3) if k != ax]
            for a in (-1, 1):
                for b in (-1, 1):
                    if (i, a) in gone or (j, b) in gone:
                        continue
                    c = []
                    for e, (x, y) in ((-1, (0, 1)), (1, (0, 1)), (1, (1, 0)), (-1, (1, 0))):
                        s = [0, 0, 0]
                        s[ax], s[i], s[j] = e, a, b
                        ins = [0, 0, 0]
                        ins[ax] = 0 if (ax, e) in gone else 1
                        ins[i], ins[j] = x, y
                        c.append(pt(s, ins))
                    ni, nj = norm(a * axes[i] + .15 * b * axes[j]), norm(b * axes[j] + .15 * a * axes[i])
                    self.faces([c], mat, N=np.array([[ni, ni, nj, nj]]), tint=tint, moss=moss, shift=shift, along=grain)
        if not corners:
            return
        for s in ((x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)):
            if any((k, s[k]) in gone for k in range(3)):
                continue
            c = [pt(s, (0, 1, 1)), pt(s, (1, 0, 1)), pt(s, (1, 1, 0))]
            nn = [norm(s[k] * axes[k] + .15 * sum(s[m] * axes[m] for m in range(3))) for k in range(3)]
            self.faces([c], mat, N=np.array(nn)[None], tint=tint, moss=moss, shift=shift, along=grain)

    def beam(self, a, b, wide, high, mat, r=.025, skip="", up=(0, 1., 0)):
        """A squared timber from a to b (skip: l r its ends, d t under and over, b f its sides)."""
        a, b = np.asarray(a, float), np.asarray(b, float)
        u, v = norm(b - a), np.asarray(up, float)
        if abs(np.dot(u, v)) > .95:
            v = np.array([1., 0, 0])
        v = norm(v - u * np.dot(u, v))
        self.cbox(Frame(a, u, v, np.cross(u, v)), 0., np.linalg.norm(b - a), -high / 2, high / 2, -wide / 2, wide / 2, mat, r, skip)

    def box(self, x0, x1, y0, y1, z0, z1, mat, r=.03, skip="", **k):
        """cbox in the court's own axes: skip l r (x), d t (y), b f (z: near, far)."""
        self.cbox(Frame((0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)), x0, x1, y0, y1, z0, z1, mat, r, skip, **k)

    def panel(self, F, u0, u1, v0, v1, mat, w=0., tint=.5, moss=0., cut=0.):
        """One flat rectangle (cut: into squares of about that size, for its vertex colours and light)."""
        n, m = (max(1, int(round((u1 - u0) / cut))), max(1, int(round((v1 - v0) / cut)))) if cut else (1, 1)
        us, vs = np.linspace(u0, u1, n + 1), np.linspace(v0, v1, m + 1)
        G = F.at(us[None, :], vs[:, None], w)
        self.grid(G, mat, out=F.w, tint=tint, moss=moss)

    # ------------------------------------------------------------------------------------------------------ arches
    def arch(self, F, hole, ring, mat, n=11, front=.12, reveal=1., jamb=True, r=.05, course=.65, key=None, key_mat=None, soffit=None, back=0., tint=None, taper=0.):
        """The rim of an opening: voussoirs over it, the jambs under them in long and short stones, and its inside back to
        `reveal` behind the face. front: how far the rim stands out; back: where its outer sides start."""
        if self.low:
            n = max(5, n * 2 // 3)
        if n % 2 == 0:
            n += 1
        soffit = soffit or mat
        c = hole.curve(n)
        o = self._offset(hole, c, ring)
        ang = r
        for i in range(n):
            mid = i == n // 2 and key is not None
            f = front + (key if mid else 0.)
            m = key_mat if mid and key_mat else mat
            a, b, d, e = c[i], c[i + 1], o[i + 1], o[i]
            if mid:
                grow = norm(np.array([o[i] + o[i + 1] - c[i] - c[i + 1]]))[0] * ring * .28
                d, e = d + grow, e + grow
                a, b = a - grow * .35, b - grow * .35
                # (it hangs under its neighbours: the back of that part, seen on the way out)
                self.faces([[F.at(*p, back) for p in (a, b, c[i + 1], c[i])]], m, out=-F.w, tint=.5)
            self._stone(F, np.array([a, b, d, e]), f, back, m, ang, tint)
        # inside of the arch, from the stones' backs in (over their own undersides it would flicker)
        s = hole.curve(max(4, n))
        G = np.stack([F.at(s[:, 0], s[:, 1], back), F.at(s[:, 0], s[:, 1], -reveal)])
        mid = np.array([hole.u, hole.spring - .01])
        away = norm(s - mid)
        N = -(away[:, :1] * F.u + away[:, 1:] * F.v)
        inside = reveal > .01 - back
        if inside:
            self.grid(G, soffit, N=np.stack([N, N]), uv=self._soffit_uv(s, back, reveal))
        if jamb and hole.spring - hole.v0 > .05:
            k = max(1, int(round((hole.spring - hole.v0) / course)))
            h = (hole.spring - hole.v0) / k
            for side in (-1, 1):
                for i in range(k):
                    wide = ring * (1.0 if i & 1 else 1.28)
                    a, b = hole.v0 + i * h, hole.v0 + (i + 1) * h
                    x0, x1 = hole.u + side * hole.half, hole.u + side * (hole.half + wide)
                    self._stone(F, np.array([(x0, a), (x1, a), (x1, b), (x0, b)]), front, back, mat, ang, tint)
                x = hole.u + side * hole.half
                G = np.stack([F.at(np.array([x, x]), np.array([hole.v0, hole.spring]), back), F.at(np.array([x, x]), np.array([hole.v0, hole.spring]), -reveal)])
                if inside:
                    self.grid(G, soffit, out=-side * F.u)

    @staticmethod
    def _soffit_uv(s, back, reveal):
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(s, axis=0), axis=1))])
        return np.stack([np.stack([run, np.full(len(run), -back)], -1), np.stack([run, np.full(len(run), reveal)], -1)])

    @staticmethod
    def _offset(hole, c, ring):
        """The arch's outer line, `ring` outside its points."""
        out = np.empty_like(c)
        n = len(c)
        for i in range(n):
            a, b = c[max(0, i - 1)], c[min(n - 1, i + 1)]
            d = norm(b - a)
            m = np.array([-d[1], d[0]])
            if hole.shape == "square":
                m = np.array([(-1. if i == 0 else 1. if i == n - 1 else 0.), 1.])
            elif i == 0:
                m = np.array([-1., 0.])
            elif i == n - 1:
                m = np.array([1., 0.])
            elif hole.shape == "pointed" and i == n // 2 and n % 2 == 1:
                m = np.array([0., 1.15])
            if m[1] < -1e-6:
                m = -m
            out[i] = c[i] + m * ring
        return out

    def _stone(self, F, quad, front, back, mat, r, tint=None):
        """A stone with a front of four corners (or more, all turning one way) standing out of the face to `front`, its edges worn."""
        quad = np.asarray(quad, float)
        c = quad.mean(axis=0)
        area = 0.
        k = len(quad)
        for i in range(k):
            x0, y0 = quad[i]
            x1, y1 = quad[(i + 1) % k]
            area += x0 * y1 - x1 * y0
        if area < 0:
            quad = quad[::-1]
        size = np.linalg.norm(quad - np.roll(quad, -1, 0), axis=1).min()
        g = min(r, size * .3)
        d = np.linalg.norm(quad - c, axis=1, keepdims=True)
        inner = quad + (c - quad) * np.minimum(.45, 1.35 * g / d)
        tint = self.rng.random() if tint is None else tint
        T, M, B = F.at(inner[:, 0], inner[:, 1], front), F.at(quad[:, 0], quad[:, 1], front - g), F.at(quad[:, 0], quad[:, 1], back)
        away = norm(quad - c)
        side = away[:, :1] * F.u + away[:, 1:] * F.v
        shift = self.patch(mat)
        self.faces([T], mat, N=norm(F.w + .15 * side)[None], tint=tint, shift=shift)
        for i in range(k):
            j = (i + 1) % k
            e = norm(quad[j] - quad[i])
            face = e[1] * F.u - e[0] * F.v
            self.faces([[M[i], M[j], T[j], T[i]]], mat, N=np.stack([norm(F.w * .5 + face)] * 2 + [norm(F.w + .15 * side[j]), norm(F.w + .15 * side[i])])[None], tint=tint, shift=shift)
            self.faces([[B[i], B[j], M[j], M[i]]], mat, N=face, tint=tint, grime=.3, shift=shift)

    # ------------------------------------------------------------------------------------------------------ mouldings, turned work
    def _profile(self, profile, crease=38.):
        """Splits a profile's points where it turns sharply: (points, normals (out, up)) per smooth run."""
        p = np.asarray(profile, float)
        d = norm(np.diff(p, axis=0))
        n = np.stack([d[:, 1], -d[:, 0]], -1)            # going up, outside is to the right
        runs, start = [], 0
        for i in range(1, len(p)):
            sharp = i == len(p) - 1 or np.dot(d[i - 1], d[i]) < math.cos(math.radians(crease))
            if sharp:
                q = p[start:i + 1]
                m = np.empty_like(q)
                for k in range(len(q)):
                    a = n[start + k - 1] if k > 0 else n[start]
                    b = n[start + k] if k < len(q) - 1 else n[i - 1]
                    m[k] = norm(a + b)
                runs.append((q, m))
                start = i
        return runs

    def mould(self, path, profile, mat, y=0., closed=False, side=1, caps=True, tint=.5, moss=0., cut=0.):
        """A moulding along a line in plan: path [(x, z)], profile [(out, up)] from its foot to its top. side: 1 = outside is
        to the right of the way along the path (seen from above, x right, z up)."""
        path = np.asarray(path, float)
        n = len(path)
        if cut and not closed:
            fine = [path[0]]
            for i in range(n - 1):
                k = max(1, int(round(np.linalg.norm(path[i + 1] - path[i]) / cut)))
                fine += [path[i] + (path[i + 1] - path[i]) * (t + 1) / k for t in range(k)]
            path = np.array(fine)
            n = len(path)
        seg = norm((np.roll(path, -1, 0) if closed else np.vstack([path[1:], 2 * path[-1:] - path[-2:-1]])) - path)
        right = np.stack([seg[:, 1], -seg[:, 0]], -1) * side
        before = np.roll(right, 1, 0)
        if not closed:
            before[0] = right[0]
            right[-1] = before[-1]
        m = norm(before + right)
        grow = 1 / np.maximum(.25, np.einsum("ij,ij->i", m, right))
        sharp = np.einsum("ij,ij->i", before, right) < .86
        idx = list(range(n)) + ([0] if closed else [])
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path[idx], axis=0), axis=1))])
        plen = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(np.asarray(profile, float), axis=0), axis=1))])
        at = 0
        for q, nn in self._profile(profile):
            lens = plen[at:at + len(q)]
            at += len(q) - 1
            for k in range(len(idx) - 1):
                i, j = idx[k], idx[k + 1]
                P = np.empty((len(q), 2, 3))
                N = np.empty((len(q), 2, 3))
                for c, v in enumerate((i, j)):
                    g = m[v] * grow[v]
                    P[:, c, 0], P[:, c, 2] = path[v, 0] + g[0] * q[:, 0], path[v, 1] + g[1] * q[:, 0]
                    P[:, c, 1] = y + q[:, 1]
                    h = right[i] if sharp[v] else m[v]
                    N[:, c, 0], N[:, c, 2], N[:, c, 1] = h[0] * nn[:, 0], h[1] * nn[:, 0], nn[:, 1]
                uv = np.stack([np.stack([np.full(len(q), run[k]), lens], -1), np.stack([np.full(len(q), run[k + 1]), lens], -1)], 1)
                self.grid(P, mat, N=N, uv=uv, tint=tint, moss=moss)
        if caps and not closed:
            q = np.asarray(profile, float)
            for v, way in ((0, -1), (n - 1, 1)):
                g = m[v] * grow[v]
                P = np.stack([path[v, 0] + g[0] * q[:, 0], y + q[:, 1], path[v, 1] + g[1] * q[:, 0]], -1)
                d = seg[0] if v == 0 else seg[n - 2]
                look = way * np.array([d[0], 0, d[1]])
                base = np.array([path[v, 0], y + q[:, 1].mean(), path[v, 1]])
                tri = np.array([[base, P[i], P[i + 1]] for i in range(len(P) - 1)])
                self.faces(tri, mat, out=look, tint=tint)

    def lathe(self, x, z, profile, mat, y=0., n=16, tint=.5, moss=0., arc=None, wave=None, crease=38., tilt=None):
        """Turned work: profile [(radius, up)] from its foot to its top, about an upright line."""
        if self.low:
            n = max(6, n * 3 // 5)
        full = arc is None
        a = np.linspace(*(np.radians(arc) if arc else (0, 2 * math.pi)), n + 1)
        if full:
            a = a[:-1]
        cs, sn = np.cos(a), np.sin(a)
        p = np.asarray(profile, float)
        plen = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        at = 0
        rr = max(p[:, 0].max(), .05)
        for q, nn in self._profile(profile, crease):
            lens = plen[at:at + len(q)]
            at += len(q) - 1
            R = q[:, :1] * (wave(a)[None] if wave else 1.)
            P = np.stack([x + cs[None] * R, np.broadcast_to(y + q[:, 1:], R.shape if R.shape[1] > 1 else (len(q), len(a))), z + sn[None] * R], -1) if R.shape[1] > 1 else \
                np.stack([x + cs[None] * q[:, :1], np.broadcast_to(y + q[:, 1:], (len(q), len(a))), z + sn[None] * q[:, :1]], -1)
            N = np.stack([cs[None] * nn[:, :1], np.broadcast_to(nn[:, 1:], (len(q), len(a))), sn[None] * nn[:, :1]], -1)
            steps = n + 1
            u = np.linspace(0, 1, steps) * 2 * math.pi * rr
            uv = np.stack([np.broadcast_to(u, (len(q), steps)), np.broadcast_to(lens[:, None], (len(q), steps))], -1)
            self.grid(P, mat, N=N, uv=uv, closed=full, tint=tint, moss=moss)

    def ball(self, x, y, z, r, mat, n=12, squash=1., tint=.5):
        a = np.linspace(-90, 90, max(5, n // 2 + 1))
        self.lathe(x, z, [(max(1e-4, r * math.cos(math.radians(t))), r * squash * math.sin(math.radians(t))) for t in a], mat, y=y, n=n, tint=tint, crease=80)

    def tube(self, path, radius, mat, n=8, tint=.5, closed=False):
        """A round bar along points in space. closed: a hoop or a frame, all in one plane."""
        if self.low:
            n = max(4, n // 2)
        p = np.asarray(path, float)
        if closed:
            return self._hoop(p, radius, mat, n, tint)
        t = norm(np.gradient(p, axis=0)) if len(p) > 2 else norm(np.repeat([p[-1] - p[0]], len(p), 0))
        ref = np.array([0, 1., 0]) if abs(t[0][1]) < .9 else np.array([1., 0, 0])
        rows, nn = [], []
        radius = np.broadcast_to(radius, (len(p),))
        for i in range(len(p)):
            u = norm(np.cross(t[i], ref))
            v = np.cross(t[i], u)
            a = np.arange(n) * 2 * math.pi / n
            d = np.cos(a)[:, None] * u + np.sin(a)[:, None] * v
            rows.append(p[i] + d * radius[i])
            nn.append(d)
        self.grid(np.array(rows), mat, N=np.array(nn), closed=True, tint=tint)
        for i, way in ((0, -1), (len(p) - 1, 1)):
            c = np.array(rows[i])
            tri = np.array([[p[i], c[k], c[(k + 1) % n]] for k in range(n)])
            self.faces(tri, mat, out=way * t[i], tint=tint)

    def _hoop(self, p, r, mat, n, tint):
        """The bar along a closed line: from the last point on to the first, mitred at a sharp corner so that it stays as thick."""
        p = p[np.linalg.norm(p - np.roll(p, 1, 0), axis=1) > 1e-6]
        c, after = p.mean(0), np.roll(p, -1, 0)
        up = norm(np.cross(p - c, after - c).sum(0))                    # square to the line's plane
        way = norm(after - p)
        last = np.roll(way, 1, 0)
        own = np.cross(way, up)                                         # a side's own way out, and a corner's
        out = norm(own + np.roll(own, 1, 0))
        wide = 1 / np.maximum(.4, np.einsum("ij,ij->i", out, own))
        a = np.arange(n) * 2 * math.pi / n
        cs, sn = np.cos(a)[None, :, None], np.sin(a)[None, :, None] * up
        A = p[:, None] + r * (cs * (out * wide[:, None])[:, None] + sn)
        soft, hard = cs * out[:, None] + sn, cs * own[:, None] + sn
        sharp = (np.einsum("ij,ij->i", way, last) < .8)[:, None, None]
        N0, N1 = np.where(sharp, hard, soft), np.where(np.roll(sharp, -1, 0), hard, np.roll(soft, -1, 0))
        B, k = np.roll(A, -1, 0), np.roll(np.arange(n), -1)
        self.faces(np.stack([A, B, B[:, k], A[:, k]], 2).reshape(-1, 4, 3), mat, N=np.stack([N0, N1, N1[:, k], N0[:, k]], 2).reshape(-1, 4, 3), tint=tint)

    # ------------------------------------------------------------------------------------------------------ roofs
    def cone(self, x, z, r, y, h, mat, rows=8, n=20, flare=.22, lip=.05, scallop=0., tip=.06):
        """A round roof in courses of tiles, its eave kicked out."""
        rows = max(3, rows // 2) if self.low else rows
        n = max(10, n * 2 // 3) if self.low else n
        def rad(t):
            return tip + (r - tip) * ((1 - t) ** (1 + flare * 1.2)) if t < 1 else tip
        a = np.arange(n) * 2 * math.pi / n
        cs, sn = np.cos(a), np.sin(a)
        for k in range(rows):
            t0, t1 = k / rows, (k + 1) / rows
            r0, r1 = rad(t0) + lip, rad(t1) + lip * .25
            y0, y1 = y + h * t0, y + h * t1
            slope = norm(np.array([y1 - y0, r0 - r1]))
            N = np.stack([cs * slope[0], np.full(n, slope[1]), sn * slope[0]], -1)
            foot = np.stack([x + cs * r0, np.full(n, y0), z + sn * r0], -1)
            head = np.stack([x + cs * r1, np.full(n, y1), z + sn * r1], -1)
            run = np.linspace(0, 1, n + 1) * 2 * math.pi * r
            uv = np.stack([np.stack([run, np.full(n + 1, 0.) + k * h / rows], -1), np.stack([run, np.full(n + 1, h / rows) + k * h / rows], -1)])
            self.grid(np.stack([foot, head]), mat, N=np.stack([N, N]), uv=uv, closed=True, tint=.35 + .3 * (k & 1))
            if k or True:
                inner = np.stack([x + cs * (r0 - lip * 1.1), np.full(n, y0 - .01), z + sn * (r0 - lip * 1.1)], -1)
                self.grid(np.stack([inner, foot]), mat, out=None, N=np.broadcast_to(np.array([0, -1., 0]), (2, n, 3)), closed=True, tint=.2)

    def slope(self, a, b, c, d, mat, rows=8, lip=.05, columns=1, under=None):
        """A roof slope from its eave a-b to its ridge d-c (a triangle where c = d), in courses. under: what its underside is
        of, where one looks up into it."""
        a, b, c, d = (np.asarray(p, float) for p in (a, b, c, d))
        rows = max(2, rows // 2) if self.low else rows
        up = norm(np.cross(b - a, d - a) if np.linalg.norm(np.cross(b - a, d - a)) > 1e-6 else np.cross(b - a, c - a))
        if up[1] < 0:
            up = -up
        run = norm(b - a)
        rise = np.linalg.norm((c + d) / 2 - (a + b) / 2)
        for k in range(rows):
            t0, t1 = k / rows, (k + 1) / rows
            p0, p1, q0, q1 = a + (d - a) * t0, b + (c - b) * t0, a + (d - a) * t1, b + (c - b) * t1
            P = np.array([p0 + up * lip, p1 + up * lip, q1 + up * lip * .2, q0 + up * lip * .2])
            uv = np.array([[(np.dot(p - a, run), (t0 if i < 2 else t1) * rise) for i, p in enumerate((p0, p1, q1, q0))]])
            self.faces([P], mat, out=up, uv=uv, tint=.35 + .3 * (k & 1))
            low = norm(np.cross(run, up))
            if low[1] > 0:
                low = -low
            self.faces([[p0 - up * .01, p1 - up * .01, p1 + up * lip, p0 + up * lip]], mat, out=low, tint=.2)
        if under:
            self.faces([[p - up * .01 for p in (a, b, c, d)]], under, out=-up, tint=.4)

    def ridge(self, a, b, mat, r=.09, n=6):
        self.tube([a, b], r, mat, n=n)

    def hip(self, x0, x1, z0, z1, y, h, mat, inset=None, over=.35, rows=8, ridge=None, lip=.05, flat=0.):
        """A hipped roof on a rectangle (over: its eaves' overhang; inset: how far the ridge ends stand in)."""
        x0, x1, z0, z1 = x0 - over, x1 + over, z0 - over, z1 + over
        wide = x1 - x0 >= z1 - z0
        half = min(x1 - x0, z1 - z0) / 2 - flat
        inset = half * .8 if inset is None else inset
        if wide:
            r0, r1 = (x0 + inset, y + h, (z0 + z1) / 2 - flat), (x1 - inset, y + h, (z0 + z1) / 2 - flat)
            s0, s1 = (x0 + inset, y + h, (z0 + z1) / 2 + flat), (x1 - inset, y + h, (z0 + z1) / 2 + flat)
        else:
            r0, r1 = ((x0 + x1) / 2 - flat, y + h, z0 + inset), ((x0 + x1) / 2 - flat, y + h, z1 - inset)
            s0, s1 = ((x0 + x1) / 2 + flat, y + h, z0 + inset), ((x0 + x1) / 2 + flat, y + h, z1 - inset)
        A, B, C, D = (x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)
        if wide:
            self.slope(A, B, r1, r0, mat, rows, lip)
            self.slope(C, D, s0, s1, mat, rows, lip)
            self.slope(D, A, r0, s0, mat, rows, lip)
            self.slope(B, C, s1, r1, mat, rows, lip)
            tops = [(A, r0), (B, r1), (C, s1), (D, s0), (r0, r1)] + ([(s0, s1), (r0, s0), (r1, s1)] if flat else [])
        else:
            self.slope(D, A, r0, r1, mat, rows, lip)
            self.slope(B, C, s1, s0, mat, rows, lip)
            self.slope(A, B, s0, r0, mat, rows, lip)
            self.slope(C, D, r1, s1, mat, rows, lip)
            tops = [(A, r0), (B, s0), (C, s1), (D, r1), (r0, r1)] + ([(s0, s1), (r0, s0), (r1, s1)] if flat else [])
        if flat:
            self.faces([[r0, r1, s1, s0]], mat, out=(0, 1, 0))
        # the eaves' underside
        self.faces([[A, B, C, D]], mat, out=(0, -1, 0), tint=.2)
        if ridge:
            for p, q in tops:
                self.ridge(np.array(p) + (0, .04, 0), np.array(q) + (0, .04, 0), ridge)

    def finial(self, x, y, z, s, mat, n=10):
        """A turned top for a roof: collar, neck, ball, spike. s: its height."""
        k = s
        self.lathe(x, z, [(.10 * k, 0), (.17 * k, .02 * k), (.17 * k, .07 * k), (.07 * k, .12 * k), (.05 * k, .30 * k), (.09 * k, .34 * k), (.14 * k, .42 * k), (.155 * k, .5 * k),
                          (.14 * k, .58 * k), (.08 * k, .66 * k), (.035 * k, .70 * k), (.025 * k, .86 * k), (.004 * k, 1. * k)], mat, y=y, n=n)

    # ------------------------------------------------------------------------------------------------------ rows of things
    def merlons(self, F, u0, u1, v, mat, wide=1.05, gap=.7, high=1.15, thick=.7, cap=None, r=.05, w1=0.):
        """Merlons along a wall's top: their faces at w1, `thick` back; cap: a coping stone on each."""
        n = max(1, int(round((u1 - u0 + gap) / (wide + gap))))
        step = (u1 - u0 + gap) / n
        w = step - gap
        for i in range(n):
            a = u0 + i * step
            # (with their undersides: they stand out over what is under them, and one looks up at them)
            self.cbox(F, a, a + w, v, v + high, w1 - thick, w1, mat, r)
            if cap:
                self.cbox(F, a - .06, a + w + .06, v + high - .02, v + high + .16, w1 - thick - .06, w1 + .06, cap, .04)

    def round_merlons(self, x, z, r, y, mat, n=10, fill=.6, high=1., thick=.45, cap=None):
        for i in range(n):
            a = 2 * math.pi * i / n
            F = Frame((x + math.cos(a) * r, y, z + math.sin(a) * r), (-math.sin(a), 0, math.cos(a)), (0, 1, 0), (math.cos(a), 0, math.sin(a)))
            w = 2 * math.pi * r / n * fill
            self.cbox(F, -w / 2, w / 2, 0, high, -thick, 0, mat, .045)
            if cap:
                self.cbox(F, -w / 2 - .05, w / 2 + .05, high - .02, high + .13, -thick - .05, .05, cap, .035)

    def corbels(self, F, u0, u1, v, mat, step=.7, wide=.3, high=.55, out=.42, r=.03):
        """A row of brackets under a ledge whose underside is at v."""
        n = max(2, int(round((u1 - u0) / step)))
        for i in range(n):
            u = u0 + (u1 - u0) * (i + .5) / n
            self.corbel(F, u, v, wide, high, out, mat)

    def corbel(self, F, u, v, wide, high, out, mat):
        pts = [(0, -high), (out * .28, -high * .86), (out * .5, -high * .55), (out * .78, -high * .34), (out, -high * .18), (out, 0)]
        if self.low:
            pts = [(0, -high), (out, -high * .2), (out, 0)]
        t = self.rng.random()
        a = [F.at(u - wide / 2, v + q, p) for p, q in pts]
        b = [F.at(u + wide / 2, v + q, p) for p, q in pts]
        for i in range(len(pts) - 1):
            self.faces([[a[i], b[i], b[i + 1], a[i + 1]]], mat, out=F.w - F.v, tint=t, grime=.35)
        for side, q in ((-1, a), (1, b)):
            base = F.at(u + side * wide / 2, v, 0)
            self.faces(np.array([[base, q[i], q[i + 1]] for i in range(len(q) - 1)]), mat, out=side * F.u, tint=t, grime=.35)

    def balustrade(self, a, b, y, mat, high=1.05, step=.42, pier=2.6, ball=None, ends=(True, True), rail=None):
        """A stone railing from a to b in plan: a plinth, turned balusters, a rail, piers (with balls on them)."""
        a, b = np.asarray(a, float), np.asarray(b, float)
        length = np.linalg.norm(b - a)
        d = (b - a) / length
        F = Frame((a[0], y, a[1]), (d[0], 0, d[1]), (0, 1, 0), (d[1], 0, -d[0]))
        rail = rail or mat
        k = max(1, int(round(length / pier)))
        w = .26
        spots = [length * i / k for i in range(k + 1)]
        for i, s in enumerate(spots):
            if (i == 0 and not ends[0]) or (i == k and not ends[1]):
                continue
            self.cbox(F, s - w, s + w, 0, high + .02, -w, w, mat, .035, skip="d")
            self.cbox(F, s - w - .06, s + w + .06, high, high + .14, -w - .06, w + .06, rail, .04)
            self.cbox(F, s - w - .05, s + w + .05, 0, .16, -w - .05, w + .05, mat, .03, skip="d")
            if ball:
                q = F.at(s, high + .13, 0)
                self.lathe(q[0], q[2], [(.13, 0), (.09, .04), (.07, .08)], ball, y=q[1], n=10)
                self.ball(q[0], q[1] + .24, q[2], .18, ball, n=12)
        for i in range(k):
            s, e = spots[i] + (w if ends[0] or i else 0), spots[i + 1] - (w if ends[1] or i < k - 1 else 0)
            hid = ("l" if ends[0] or i else "") + ("r" if ends[1] or i < k - 1 else "")       # hidden by the piers they run into
            self.cbox(F, s, e, 0, .15, -.17, .17, mat, .03, skip="d" + hid)
            self.cbox(F, s, e, high - .14, high, -.18, .18, rail, .04, skip=hid)
            m = max(1, int(round((e - s) / step)))
            for j in range(m):
                q = F.at(s + (e - s) * (j + .5) / m, 0, 0)
                h = high - .29
                prof = [(.085, 0), (.085, .05), (.055, .08), (.075, .14), (.098, .26), (.092, .36), (.06, .5), (.045, .66), (.06, .72), (.05, .76), (.085, .8), (.085, 1.)]
                if self.low:
                    prof = [(.085, 0), (.095, .3), (.05, .66), (.085, 1.)]
                self.lathe(q[0], q[2], [(r, t * h if t < .8 else h - (1 - t) * .25) for r, t in prof], mat, y=y + .15, n=8, crease=60)

    # ------------------------------------------------------------------------------------------------------ joinery
    def doors(self, F, hole, wood, iron, thick=.14, planks=5, straps=3, w=0., ring=None, boss=None, split=True):
        """A pair of leaves of upright planks filling an opening, iron straps across them, ring handles."""
        n = planks * 2
        us = np.linspace(hole.u - hole.half, hole.u + hole.half, n + 1)
        for i in range(n):
            a, b = us[i] + .012, us[i + 1] - .012
            if split and i == n // 2 - 1:
                b -= .02
            if split and i == n // 2:
                a += .02
            m = 1 if hole.shape == "square" else 3
            top = []
            for k in range(m + 1):
                u = a + (b - a) * k / m
                t = min(1., abs(u - hole.u) / hole.half)
                if hole.shape == "square":
                    top.append((u, hole.spring))
                else:
                    lo, hi = hole.spring, hole.crown
                    for _ in range(24):
                        mid = (lo + hi) / 2
                        ww = hole.width(mid)
                        if ww is not None and ww > abs(u - hole.u):
                            lo = mid
                        else:
                            hi = mid
                    top.append((u, lo))
            tint = self.rng.random()
            g = .02
            fr = [(a + g, hole.v0)] + [(b - g, hole.v0)] + [(min(max(u, a + g), b - g), v - g) for u, v in top[::-1]]
            P = F.at(np.array([p[0] for p in fr]), np.array([p[1] for p in fr]), w + thick)
            tri = np.array([[P[0], P[k], P[k + 1]] for k in range(1, len(P) - 1)])
            uv = np.array([[(fr[0][1], fr[0][0]), (fr[k][1], fr[k][0]), (fr[k + 1][1], fr[k + 1][0])] for k in range(1, len(P) - 1)])
            self.faces(tri, wood, out=F.w, uv=uv, tint=tint)
            for u, face in ((a, -1), (b, 1)):
                v1 = top[0][1] if face < 0 else top[-1][1]
                inner = u - face * g
                self.faces([[F.at(u, hole.v0, w + thick - .03), F.at(u, v1, w + thick - .03), F.at(inner, v1 - g, w + thick), F.at(inner, hole.v0, w + thick)]], wood, out=F.w + face * F.u, tint=tint * .5)
        if not self.low or True:
            self.panel(F, hole.u - hole.half, hole.u + hole.half, hole.v0, hole.spring, wood, w=w + thick - .04, tint=.05)
            if hole.shape != "square":           # and behind the planks in the arch
                o = np.array([hole.u, hole.spring])
                c = o + (hole.curve(9) - o) * 1.04      # (into the rim: its chords would leave a hair's breadth open)
                P = F.at(c[:, 0], c[:, 1], w + thick - .04)
                mid = F.at(hole.u, hole.spring, w + thick - .04)
                self.faces(np.array([[mid, P[i], P[i + 1]] for i in range(len(P) - 1)]), wood, out=F.w, tint=.05)
        for i in range(straps):
            v = hole.v0 + (hole.spring - hole.v0) * (i + .6) / straps
            for side in (-1, 1):
                x0, x1 = hole.u + side * .06, hole.u + side * (hole.half - .02)
                self.cbox(F, min(x0, x1), max(x0, x1), v - .09, v + .09, w + thick - .01, w + thick + .045, iron, .02, skip="b")
                if not self.low:
                    for k in range(planks):
                        u = hole.u + side * hole.half * (k + .5) / planks
                        self.stud(F, u, v, w + thick + .045, .045, iron)
        if ring:
            for side in (-1, 1):
                q = F.at(hole.u + side * .34, hole.v0 + min(1.35, (hole.spring - hole.v0) * .45), w + thick + .05)
                a = np.linspace(0, 2 * math.pi, 13 if not self.low else 7)
                self.tube(q + np.cos(a)[:, None] * F.u * .13 + (np.sin(a)[:, None] - 1) * F.v * .13 + F.w * .05, .022, ring, n=6)
                self.stud(F, hole.u + side * .34, hole.v0 + min(1.35, (hole.spring - hole.v0) * .45), w + thick + .04, .07, ring)

    def lantern(self, p, k, iron, pane):
        """A coach lantern standing on p: an iron cage round pale glass (the flame is a lamp of the layout)."""
        x, y, z = p
        self.lathe(x, z, [(.02, 0), (.13 * k, .02), (.15 * k, .06 * k), (.1 * k, .1 * k)], iron, y=y, n=8)
        self.lathe(x, z, [(.1 * k, .1 * k), (.145 * k, .44 * k)], pane, y=y, n=6, crease=10)
        for i in range(6):
            a = 2 * math.pi * i / 6
            self.tube([(x + math.cos(a) * .105 * k, y + .1 * k, z + math.sin(a) * .105 * k), (x + math.cos(a) * .15 * k, y + .45 * k, z + math.sin(a) * .15 * k)], .014 * k, iron, n=4)
        self.lathe(x, z, [(.12 * k, .45 * k), (.2 * k, .44 * k), (.19 * k, .48 * k), (.1 * k, .6 * k), (.04 * k, .64 * k), (.05 * k, .7 * k), (.01, .76 * k)], iron, y=y, n=8, crease=25)

    def stud(self, F, u, v, w, r, mat):
        """A round nail head on a face."""
        n = 6
        a = np.arange(n) * 2 * math.pi / n
        rim = F.at(u + np.cos(a) * r, v + np.sin(a) * r, w)
        top = F.at(u, v, w + r * .6)
        nn = norm(np.cos(a)[:, None] * F.u + np.sin(a)[:, None] * F.v + F.w * .5)
        self.faces(np.array([[rim[i], rim[(i + 1) % n], top] for i in range(n)]), mat, N=np.array([[nn[i], nn[(i + 1) % n], F.w] for i in range(n)]))

    def window(self, F, hole, frame, glass, ring=.2, front=.08, deep=.35, bars=(1, 3), sill=True, bar=None, n=9, hood=None, lead=.045):
        """A window: its rim, the splay back to the glass, mullions and bars, a sill."""
        self.arch(F, hole, ring, frame, n=n, front=front, reveal=deep, r=.03, course=.55)
        bar = bar or frame
        c = hole.curve(9 if not self.low else 5)
        poly = np.vstack([[(hole.u - hole.half, hole.v0)], c, [(hole.u + hole.half, hole.v0)]]) if hole.spring > hole.v0 else c
        P = F.at(poly[:, 0], poly[:, 1], -deep)
        mid = F.at(hole.u, (hole.v0 + hole.spring) / 2, -deep)
        k = len(P)
        self.faces(np.array([[mid, P[i], P[(i + 1) % k]] for i in range(k)]), glass, out=F.w)
        for i in range(bars[0]):
            u = hole.u - hole.half + 2 * hole.half * (i + 1) / (bars[0] + 1)
            top = hole.spring
            if hole.shape != "square":
                lo, hi = hole.spring, hole.crown
                for _ in range(16):
                    m = (lo + hi) / 2
                    ww = hole.width(m)
                    if ww is not None and ww > abs(u - hole.u) + .001:
                        lo = m
                    else:
                        hi = m
                top = lo
            self.cbox(F, u - lead, u + lead, hole.v0, top, -deep, -deep + .09, bar, .015, skip="bdt")
        if not self.low:
            for i in range(bars[1]):
                v = hole.v0 + (hole.spring - hole.v0) * (i + 1) / bars[1]
                self.cbox(F, hole.u - hole.half, hole.u + hole.half, v - lead * .8, v + lead * .8, -deep, -deep + .06, bar, .012, skip="blr")
        if sill:
            self.cbox(F, hole.u - hole.half - ring * 1.2, hole.u + hole.half + ring * 1.2, hole.v0 - .22, hole.v0 + .02, -deep * .6, front + .12, frame, .035, skip="b")

    # ------------------------------------------------------------------------------------------------------ planting
    def shrub(self, x, y, z, rx, ry, rz, mats, seed=0, leaves=1., puff=.18, base=.25):
        """A clipped bush: a lumpy body in two greens under a skin of leaf-like facets."""
        rng = np.random.default_rng(seed)
        n = 10 if self.low else 18
        m = 6 if self.low else 10
        a = np.arange(n) * 2 * math.pi / n
        rows = []
        for i in range(m + 1):
            t = -base * math.pi / 2 + (math.pi / 2 * (1 + base)) * i / m
            k = 1 + (rng.random(n) - .5) * puff
            rows.append(np.stack([x + np.cos(a) * rx * math.cos(t) * k, np.full(n, y + ry * math.sin(t)) + (rng.random(n) - .5) * ry * .08, z + np.sin(a) * rz * math.cos(t) * k], -1))
        G = np.array(rows)
        c = np.array([x, y, z])
        P = np.stack([G[:-1], G[1:], np.roll(G[1:], -1, 1), np.roll(G[:-1], -1, 1)], 2).reshape(-1, 4, 3)
        pick = rng.integers(0, len(mats), len(P))
        for i, mat in enumerate(mats):
            s = pick == i
            if s.any():
                q = P[s]
                f = norm(q.mean(1) - c)
                N = norm(norm((q - c) / np.array([rx, ry, rz])) + (rng.random(q.shape) - .5) * .5)
                self.faces(q, mat, N=N, out=f, tint=rng.random(s.sum()))

    def hedge(self, x0, x1, y0, y1, z0, z1, mats, seed=0, cell=.5, rough=.07):
        """A clipped hedge: a box whose sides are lumpy."""
        rng = np.random.default_rng(seed)
        cell = cell * 2 if self.low else cell
        F = Frame((0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1))
        def side(o, du, dv, nu, nv, out):
            us, vs = np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1)
            G = np.asarray(o, float) + us[None, :, None] * np.asarray(du, float) + vs[:, None, None] * np.asarray(dv, float)
            lump = (rng.random((nv + 1, nu + 1)) - .4) * rough
            lump[0] = lump[-1] = 0
            lump[:, 0] = lump[:, -1] = 0
            G = G + lump[..., None] * np.asarray(out, float)
            P = np.stack([G[:-1, :-1], G[1:, :-1], G[1:, 1:], G[:-1, 1:]], 2).reshape(-1, 4, 3)
            pick = rng.integers(0, len(mats), len(P))
            for i, mat in enumerate(mats):
                s = pick == i
                if s.any():
                    self.faces(P[s], mat, N=norm(np.asarray(out, float) + (rng.random((s.sum(), 4, 3)) - .5) * .7), out=out, tint=rng.random(s.sum()))
        nx, ny, nz = (max(1, int(round(abs(d) / cell))) for d in (x1 - x0, y1 - y0, z1 - z0))
        dx, dy, dz = (x1 - x0, 0, 0), (0, y1 - y0, 0), (0, 0, z1 - z0)
        side((x0, y0, z0), dx, dy, nx, ny, (0, 0, -1))
        side((x0, y0, z1), dx, dy, nx, ny, (0, 0, 1))
        side((x0, y0, z0), dz, dy, nz, ny, (-1, 0, 0))
        side((x1, y0, z0), dz, dy, nz, ny, (1, 0, 0))
        side((x0, y1, z0), dx, dz, nx, nz, (0, 1, 0))

    def cypress(self, x, y, z, h, r, mats, bark, seed=0):
        """A tall narrow tree: a flame of upswept foliage, ragged leaf over leaf."""
        rng = np.random.default_rng(seed)
        self.lathe(x, z, [(r * .2, -.1), (r * .14, h * .1)], bark, y=y, n=7)
        n = 9 if self.low else 15
        m = 7 if self.low else 15
        def rad(t):
            return r * (min(1., (t + .06) / .3) ** .6) * (1 - max(0., t - .22) ** 1.6 * 1.28) + .02
        for i in range(m):
            t0, t1 = i / m, min(1.02, (i + 1.9) / m)
            y0, y1 = y + h * (.05 + .95 * t0), y + h * (.05 + .95 * t1)
            a = np.arange(n) * 2 * math.pi / n + rng.random() * 6
            k = 1 + (rng.random(n) - .5) * .22
            drop = (np.arange(n) % 2) * h / m * .55 + rng.random(n) * h / m * .25
            R = max(.03, rad(t0)) * 1.05
            foot = np.stack([x + np.cos(a) * R * k * .97, y0 - drop, z + np.sin(a) * R * k * .97], -1)
            mid = np.stack([x + np.cos(a) * R * k, y0 - drop + (y1 - y0) * .45, z + np.sin(a) * R * k], -1)
            top = max(.01, rad(t1)) * .72 if i < m - 1 else .01
            head = np.stack([x + np.cos(a) * top, np.full(n, y1), z + np.sin(a) * top], -1)
            d = np.stack([np.cos(a), np.full(n, .12), np.sin(a)], -1)
            j = (rng.random((3,) + d.shape) - .5) * .55
            mat = mats[(i * 2 + int(rng.integers(0, 2))) % len(mats)]
            self.grid(np.stack([foot, mid, head]), mat, N=norm(np.stack([d + j[0] - (0, .25, 0), d + j[1], d + j[2] + (0, .35, 0)])), closed=True, tint=rng.random())

    def leaves(self, P, N, size, mats, seed=0, droop=.35):
        """Leaves on a surface: at each point of P one leaf of two facets, lying roughly along N's surface and hanging down."""
        rng = np.random.default_rng(seed)
        P, N = np.asarray(P, float), norm(N)
        n = len(P)
        if n == 0:
            return
        N = np.broadcast_to(N, P.shape)
        down = np.array([0, -1., 0]) + (rng.random((n, 3)) - .5) * 1.3
        d = norm(down - N * np.einsum("ij,ij->i", down, N)[:, None])
        s = np.cross(N, d)
        k = size * (.7 + .6 * rng.random((n, 1)))
        tip, mid = P + d * k + N * k * .12, P + d * k * .45 + N * k * .3
        a, b = P + d * k * .5 + s * k * .42 + N * k * .06, P + d * k * .5 - s * k * .42 + N * k * .06
        pick = rng.integers(0, len(mats), n)
        for i, mat in enumerate(mats):
            q = pick == i
            if not q.any():
                continue
            nn = norm(N[q] + (rng.random((q.sum(), 3)) - .5) * .6 + (0, .25, 0))
            tint = rng.random(q.sum())
            self.faces(np.stack([P[q], a[q], tip[q], mid[q]], 1), mat, N=nn, tint=tint)
            self.faces(np.stack([P[q], mid[q], tip[q], b[q]], 1), mat, N=nn, tint=tint)

    def vine(self, F, path, width, count, size, mats, flowers=(), heart=None, seed=0, bloom=8, w=0.):
        """A climbing or hanging plant on a face: leaves scattered along a line (u, v), flowers among them."""
        rng = np.random.default_rng(seed)
        path = np.asarray(path, float)
        seg = np.linalg.norm(np.diff(path, axis=0), axis=1)
        run = np.concatenate([[0], np.cumsum(seg)])
        count = count // 3 if self.low else count
        size = size * 1.6 if self.low else size
        def spots(n):
            t = rng.random(n) * run[-1]
            u, v = np.interp(t, run, path[:, 0]), np.interp(t, run, path[:, 1])
            thin = np.interp(t, run, np.linspace(1., .55, len(run)))
            return F.at(u + (rng.random(n) - .5) * width * thin, v + (rng.random(n) - .5) * width * .5, w + .03 + rng.random(n) * .1)
        self.leaves(spots(count), F.w, size, mats, seed=seed + 1)
        if flowers and not self.low:
            for i, p in enumerate(spots(bloom)):
                self.flower(p + F.w * .1, F.w + (rng.random(3) - .5) * .7, .15 + .07 * rng.random(), flowers[i % len(flowers)], heart, seed=seed + i)

    def pole(self, x, z, y0, y1, r, mats, top, turns=1.4, n=12, rings=None):
        """A painted mooring pole: two colours winding up it, a gold ball."""
        rings = rings or max(4, int((y1 - y0) / .28))
        n = 8 if self.low else n
        a = np.arange(n + 1) * 2 * math.pi / n
        for k in range(rings):
            t0, t1 = k / rings, (k + 1) / rings
            for half, mat in enumerate(mats):
                P, N = [], []
                for i in range(n):
                    if ((i + (0 if half == 0 else n // 2)) % n) >= n // 2:
                        continue
                    s0, s1 = 2 * math.pi * turns * t0, 2 * math.pi * turns * t1
                    q, m = [], []
                    for ang, t in ((a[i] + s0, t0), (a[i + 1] + s0, t0), (a[i + 1] + s1, t1), (a[i] + s1, t1)):
                        d = np.array([math.cos(ang), 0, math.sin(ang)])
                        q.append(np.array([x, y0 + (y1 - y0) * t, z]) + d * r)
                        m.append(d)
                    P.append(q)
                    N.append(m)
                self.faces(np.array(P), mat, N=np.array(N))
        self.lathe(x, z, [(r + .01, 0), (r + .05, .03), (r + .05, .12), (r * .6, .2)], top, y=y1 - .02, n=n)
        self.ball(x, y1 + .32, z, r * 1.35, top, n=n)

    def flower(self, p, n, size, mat, heart, seed=0):
        """Five petals and a heart, lying on a surface at p that looks to n."""
        rng = np.random.default_rng(seed)
        n = norm(n)
        ref = np.array([0, 1., 0]) if abs(n[1]) < .9 else np.array([1., 0, 0])
        u = norm(np.cross(ref, n))
        v = np.cross(n, u)
        spin = rng.random() * 6
        q = []
        for i in range(5):
            a = spin + i * 2 * math.pi / 5
            d, s = math.cos(a) * u + math.sin(a) * v, -math.sin(a) * u + math.cos(a) * v
            q.append([p + d * size * .12, p + d * size * .75 + s * size * .42 + n * size * .22, p + d * size + n * size * .16, p + d * size * .75 - s * size * .42 + n * size * .22])
        self.faces(np.array(q), mat, out=n, tint=rng.random())
        a = np.arange(5) * 2 * math.pi / 5
        rim = p + (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v) * size * .24 + n * size * .12
        self.faces(np.array([[rim[i], rim[(i + 1) % 5], p + n * size * .3] for i in range(5)]), heart, out=n)

    # ------------------------------------------------------------------------------------------------------ out
    def triangles(self):
        return {name: int(sum((k - 2).sum() for k in q.k)) for name, q in self.parts.items()}


def tidy(kits):
    return {name: q for kit in kits for name, q in kit.parts.items()}


def guid(rel):
    return hashlib.md5(("chessfight:" + rel).encode()).hexdigest()


def write(rel, text):
    path = os.path.join(ROOT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def folder(rel):
    if os.path.exists(os.path.join(ROOT, rel + ".meta")) or rel == "Assets" or rel.count("/") < 2:
        return
    folder(os.path.dirname(rel))
    os.makedirs(os.path.join(ROOT, rel), exist_ok=True)
    write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(rel))


def save_fbx(rel, kits, colours=True):
    """One FBX of the kits' parts, a node each (<part>_LOD<n> where there is more than one level)."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = {}
    many = len({k.lod for k in kits}) > 1
    count = {}
    for kit in kits:
        for name, q in kit.parts.items():
            p, n, uv, c, k, m = (np.concatenate(a) for a in (q.p, q.n, q.uv, q.c, q.k, q.m))
            p, n = p[:, (0, 2, 1)], n[:, (0, 2, 1)]
            # corners the other way round: the swap of two axes mirrors them
            start = np.concatenate([[0], np.cumsum(k)[:-1]])
            order = np.concatenate([s + np.arange(c_)[::-1] for s, c_ in zip(start, k)]) if len(set(k)) > 1 else (np.arange(len(p)).reshape(-1, k[0])[:, ::-1]).ravel()
            p, n, uv, c = p[order], n[order], uv[order], c[order]
            keys, back = np.unique(np.round(p, 4), axis=0, return_inverse=True)
            back = back.ravel()
            # corners that fell together: a quad becomes a triangle, a triangle goes
            nxt = np.arange(len(back)) + 1
            nxt[start + k - 1] = start
            stay = back != back[nxt]
            p, n, uv, c, back = p[stay], n[stay], uv[stay], c[stay], back[stay]
            k = np.add.reduceat(stay.astype(int), start)
            face = np.repeat(np.arange(len(k)), k)
            fine = k >= 3
            corners = fine[face]
            n, uv, c, back = n[corners], uv[corners], c[corners], back[corners]
            k, m = k[fine], m[fine]
            start = np.concatenate([[0], np.cumsum(k)[:-1]])
            # two faces on the same corners (a sheet seen from both sides): the second gets corners of its own
            seen, extra = set(), []
            for i in range(len(k)):
                f = back[start[i]:start[i] + k[i]].copy()
                key = tuple(sorted(f.tolist()))
                if key in seen:
                    back[start[i]:start[i] + k[i]] = len(keys) + len(extra) + np.arange(k[i])
                    extra.extend(keys[f])
                seen.add(key)
            if extra:
                keys = np.vstack([keys, extra])
            me = bpy.data.meshes.new(name)
            me.vertices.add(len(keys))
            me.vertices.foreach_set("co", keys.astype(np.float32).ravel())
            me.loops.add(len(back))
            me.loops.foreach_set("vertex_index", back.astype(np.int32))
            me.polygons.add(len(k))
            me.polygons.foreach_set("loop_start", start.astype(np.int32))
            used = sorted(set(m.tolist()))
            for i in used:
                label = kit.mats[i]
                if label not in mats:
                    mats[label] = bpy.data.materials.new(label)
                me.materials.append(mats[label])
            me.polygons.foreach_set("material_index", np.searchsorted(used, m).astype(np.int32))
            me.update(calc_edges=True)
            layer = me.uv_layers.new(name="UVMap")
            layer.uv.foreach_set("vector", uv.astype(np.float32).ravel())
            if colours:
                a = me.color_attributes.new("HM", "BYTE_COLOR", "CORNER")
                a.data.foreach_set("color", np.clip(c, 0, 1).astype(np.float32).ravel())
            me.polygons.foreach_set("use_smooth", np.ones(len(k), bool))
            me.validate(verbose=False)
            if len(me.loops) == len(n):
                me.normals_split_custom_set(n.tolist())
            else:
                print("  a face was dropped from", name, len(n) - len(me.loops))
            ob = bpy.data.objects.new(name + ("_LOD%d" % kit.lod if many else ""), me)
            bpy.context.scene.collection.objects.link(ob)
            count[ob.name] = int((k - 2).sum())
    folder(os.path.dirname(rel))
    os.makedirs(os.path.dirname(os.path.join(ROOT, rel)), exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, rel), use_selection=True, object_types={"MESH", "EMPTY"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_anim=False, use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        lines = open(FBX_META, encoding="utf-8").read().split("\n")
        lines[1] = "guid: " + guid(rel)
        write(rel + ".meta", "\n".join(lines))
    by = {}
    for name, t in count.items():
        by[name[-5:] if many else ""] = by.get(name[-5:] if many else "", 0) + t
    print("%s  %.1f MB  %s" % (rel, os.path.getsize(os.path.join(ROOT, rel)) / 1e6, "  ".join("%s %d tris" % i for i in sorted(by.items()))))
    return count


# The mini-game's name board hangs over each station's ramp (SectionCourtDock.Sign puts it there: station x +-12, z 3.4). Its two
# posts stand beside the ramp and not up on the station's floor: in the way along that floor's edge they held J's bots, sent to an
# outer tub, to the end of the match (bots' match 5037).
SIGN_Z = 3.4


def sign_posts(half, top, out=2.9):
    """The bodies of the name boards' posts, `out` to each side of a station's middle."""
    return [{"name": "Sign post", "min": [round(c + s * out - half, 3), 0., round(SIGN_Z - half, 3)], "max": [round(c + s * out + half, 3), top, round(SIGN_Z + half, 3)],
             "unseen": True, "when": 1} for c in (-12, 12) for s in (-1, 1)]


SOLID = ("PF_Gate", "PF_Light", "PF_Slot", "PF_Wall", "PF_Corner", "PF_Gallery", "UG_", "Entry")


def save_layout(court, layout):
    # The passage into the next course (R1192): the court's side of it stands only where a course follows, and there the arms
    # that look at the teams' doors make room for the next course's.
    for p in layout["pieces"]:
        if p.get("part", "").endswith("_WayOn"):
            p["passage"] = 1
            if "Back" not in p["part"]:
                p.pop("still", None)
        if p.get("part", "").endswith("_Arms"):
            p["passage"] = 2
        # The follow camera stops at these as they are drawn (R1127 ⑦, SectionCourtKit.Stone): the front, what frames the way in
        # and the corridor behind the doors. Not cloth, nor the palace far behind.
        if court.startswith("C") and p["name"].startswith(SOLID) and p.get("passage", 0) == 0 and "banner" not in p["name"].lower():
            p["solid"] = True
    rel = "%s/%s/%s_Layout.json" % (OUT, court, court)
    folder(os.path.dirname(rel))
    write(rel, json.dumps(layout, ensure_ascii=False, indent=1) + "\n")
    if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
        write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(rel))
