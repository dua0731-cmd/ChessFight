"""rm_orang_rig.py - the orangutan's skeleton in numpy: poses solved from where its feet, fists and body are to be (R1121, 12-22,
the user: "평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 ... 자연스럽게 연출 해").

No Blender here: the moves (rm_orang_moves.py) are made of tracks (where each foot and fist is planted, where the body goes) and
this solves the 47 bones for every frame - legs and arms by two-bone IK, so a planted foot does not slip by construction -
and measures them (reach, floor, speeds). rm_bake_orangutan_moves.py turns the frames into the FBX's takes.

Places are (r, f, u): metres to its right, ahead and up, from where the move starts. The rig faces -Y, its left is +X, up +Z.
A bone's pose is G (its turn from rest, armature space) and p (its head).
"""
import math

import numpy as np

FINGERS = ("thumb", "index", "middle", "ring")
SIDES = ("l", "r")
SX = {"l": 1.0, "r": -1.0}          # +X is its left


def B(r, f, u):
    """(right, ahead, up) -> the rig's axes."""
    return np.array((-r, -f, u), float)


def rfu(v):
    return np.array((-v[0], -v[1], v[2]), float)


def rot(axis, deg):
    x, y, z = float(axis[0]), float(axis[1]), float(axis[2])
    n = math.sqrt(x * x + y * y + z * z)
    if n < 1e-9 or abs(deg) < 1e-9:
        return np.eye(3)
    x, y, z = x / n, y / n, z / n
    t = math.radians(deg)
    c, s = math.cos(t), math.sin(t)
    C = 1 - c
    return np.array(((c + x * x * C, x * y * C - z * s, x * z * C + y * s),
                     (y * x * C + z * s, c + y * y * C, y * z * C - x * s),
                     (z * x * C - y * s, z * y * C + x * s, c + z * z * C)))


def pitch(d):
    """Bowing forward by d degrees."""
    return rot((1, 0, 0), d)


def roll(d):
    """Leaning to its right."""
    return rot((0, 1, 0), -d)


def yaw(d):
    """Turning to its right (seen from above: clockwise, as Unity's yaw)."""
    return rot((0, 0, 1), -d)


def euler(p, r, y):
    """Turned y to its right, then leant r to its right, then bowed p."""
    return yaw(y) @ roll(r) @ pitch(p)


def unit(v):
    v = np.asarray(v, float)
    n = math.sqrt(v.dot(v))
    return v / n if n > 1e-12 else v


def cross(a, b):
    return np.array((a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]))


def basis(a, b):
    """An orthonormal frame (columns): a, b made square to it, a x b."""
    a = unit(a)
    b = np.asarray(b, float)
    b = unit(b - a * a.dot(b))
    return np.array((a, b, cross(a, b))).T


def slerp3(A, B_, k):
    """Between two turns (3x3), k 0 .. 1."""
    if k <= 0:
        return A
    if k >= 1:
        return B_
    D = B_ @ A.T
    c = np.clip((np.trace(D) - 1) / 2, -1, 1)
    ang = math.degrees(math.acos(c))
    if ang < 1e-4:
        return A
    ax = np.array((D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1]))
    if np.linalg.norm(ax) < 1e-9:
        w, v = np.linalg.eigh((D + D.T) / 2)
        ax = v[:, -1]
    return rot(ax, ang * k) @ A


def quat(M):
    """A turn (3x3) as (w, x, y, z)."""
    t = np.trace(M)
    if t > 0:
        s = math.sqrt(t + 1) * 2
        q = (.25 * s, (M[2, 1] - M[1, 2]) / s, (M[0, 2] - M[2, 0]) / s, (M[1, 0] - M[0, 1]) / s)
    elif M[0, 0] > M[1, 1] and M[0, 0] > M[2, 2]:
        s = math.sqrt(1 + M[0, 0] - M[1, 1] - M[2, 2]) * 2
        q = ((M[2, 1] - M[1, 2]) / s, .25 * s, (M[0, 1] + M[1, 0]) / s, (M[0, 2] + M[2, 0]) / s)
    elif M[1, 1] > M[2, 2]:
        s = math.sqrt(1 + M[1, 1] - M[0, 0] - M[2, 2]) * 2
        q = ((M[0, 2] - M[2, 0]) / s, (M[0, 1] + M[1, 0]) / s, .25 * s, (M[1, 2] + M[2, 1]) / s)
    else:
        s = math.sqrt(1 + M[2, 2] - M[0, 0] - M[1, 1]) * 2
        q = ((M[1, 0] - M[0, 1]) / s, (M[0, 2] + M[2, 0]) / s, (M[1, 2] + M[2, 1]) / s, .25 * s)
    return np.array(q)


class Rig:
    def __init__(self, path):
        d = np.load(path)
        self.path = path
        self.names = [str(n) for n in d["names"]]
        self.i = {n: k for k, n in enumerate(self.names)}
        self.parent = d["parent"]
        self.R0 = d["rest"][:, :3, :3]
        self.h = d["rest"][:, :3, 3]
        self.length = d["length"]
        self.v, self.W, self.tri = d["v"], d["W"], d["tri"]
        self.n = len(self.names)
        i, h = self.i, self.h
        self.len_ = {}
        for s in SIDES:
            self.len_["arm_" + s] = (np.linalg.norm(h[i["lowerarm_" + s]] - h[i["upperarm_" + s]]),
                                     np.linalg.norm(h[i["hand_" + s]] - h[i["lowerarm_" + s]]))
            self.len_["leg_" + s] = (np.linalg.norm(h[i["calf_" + s]] - h[i["thigh_" + s]]),
                                     np.linalg.norm(h[i["foot_" + s]] - h[i["calf_" + s]]))
        # the hand at rest: down its fingers (wrist to the middle knuckle), across the knuckles, out of the palm
        self.hand_k, self.hand_m, self.palm_c, self.palm_t = {}, {}, {}, {}
        for s in SIDES:
            w = h[i["hand_" + s]]
            row = h[i["index_01_" + s]] - h[i["ring_01_" + s]]
            tip = h[i["middle_03_" + s]] + self.R0[i["middle_03_" + s]][:, 1] * self.length[i["middle_03_" + s]]
            down = unit(tip - h[i["middle_01_" + s]])
            m = unit(np.cross(down, row)) if s == "l" else unit(np.cross(row, down))
            k = unit(h[i["middle_01_" + s]] - w)
            self.hand_k[s], self.hand_m[s] = k, unit(m - k * np.dot(m, k))
        self.dom = np.argmax(self.W, 1)
        self.part = {}
        for s in SIDES:
            hand = [i["hand_" + s]] + [i["%s_0%d_%s" % (f, k, s)] for f in FINGERS for k in (1, 2, 3)]
            self.part["hand_" + s] = np.isin(self.dom, hand)
            self.part["fingers_" + s] = np.isin(self.dom, hand[1:])
            self.part["foot_" + s] = np.isin(self.dom, [i["foot_" + s], i["ball_" + s]])
            self.part["arm_" + s] = np.isin(self.dom, [i["upperarm_" + s], i["lowerarm_" + s]])
            self.part["leg_" + s] = np.isin(self.dom, [i["thigh_" + s], i["calf_" + s]])
        self.part["head"] = np.isin(self.dom, [i["head"], i["neck_01"]])
        self.part["trunk"] = np.isin(self.dom, [i[n] for n in ("hips", "spine_01", "spine_02", "spine_03", "clavicle_l", "clavicle_r")])
        # each finger joint's own fold axis at rest (toward the palm; the thumb across it to the middle finger's second joint)
        self.fold = {}
        for s in SIDES:
            m = self.hand_m[s]
            for f in FINGERS:
                for k in ("01", "02", "03"):
                    n = "%s_%s_%s" % (f, k, s)
                    d_ = self.R0[i[n]][:, 1]
                    if f == "thumb":
                        ax = np.cross(d_, unit(h[i["middle_02_" + s]] - h[i[n]]))
                    else:
                        ax = np.cross(d_, m)
                    self.fold[n] = unit(ax)
        # the thumb's other hinge: up and back, out of the palm's side
        self.thumb_up = {s: unit(np.cross(self.R0[i["thumb_01_" + s]][:, 1], -self.hand_m[s])) for s in SIDES}
        # the palm's face: the palm skin's middle, its height out along the palm's normal (from the wrist, at rest)
        for s in SIDES:
            q = self.dom == i["hand_" + s]
            P = self.v[q] - h[i["hand_" + s]]
            along, out = P @ self.hand_k[s], P @ self.hand_m[s]
            ok = (along > .5) & (along < 1.35)
            c = P[ok].mean(0)
            face, back = np.percentile(out[ok], 97), np.percentile(out[ok], 3)
            self.palm_c[s] = c + self.hand_m[s] * (face - np.dot(c, self.hand_m[s]))
            self.palm_t[s] = face - back

    # ------------------------------------------------------------------ solving one frame

    def solve(self, c):
        """c: one frame's wants. root (r, f, yaw); pelvis (r, f, u) and prot, spine, head (bow, lean, turn) in the root's frame
        (spine: on top of the pelvis, shared by its three bones); clav_ (up, forward); foot_ (ankle, turn 3x3, toe up);
        knee_, elbow_ (which way the joint points, rig axes); hand_ (wrist, turn 3x3); curl_ (thumb, index, middle, ring, spread).
        Returns (G, p, notes)."""
        i, h = self.i, self.h
        G = np.tile(np.eye(3), (self.n, 1, 1))
        p = np.zeros((self.n, 3))
        notes = {}
        rr, rf, ry = c["root"]
        Groot = yaw(ry)
        proot = B(rr, rf, 0)
        G[i["root"]], p[i["root"]] = Groot, proot

        def child(n):
            q = self.parent[i[n]]
            p[i[n]] = p[q] + G[q] @ (h[i[n]] - h[q])

        self.trunk(c, G, p)
        for s in SIDES:
            child("thigh_" + s)
            child("upperarm_" + s)
        for s in SIDES:
            T, Gf, toe = c["foot_" + s]
            notes["leg_" + s] = self.limb(G, p, "thigh_" + s, "calf_" + s, "foot_" + s, T, c["knee_" + s],
                                          np.array((0., 1, 0)), self.len_["leg_" + s])
            G[i["foot_" + s]] = Gf
            child("foot_" + s)
            child("ball_" + s)
            G[i["ball_" + s]] = Gf @ pitch(-toe)
        for s in SIDES:
            at, Gh = c["hand_" + s]
            notes["arm_" + s] = self.limb(G, p, "upperarm_" + s, "lowerarm_" + s, "hand_" + s, at, c["elbow_" + s],
                                          np.array((0., -1, 0)), self.len_["arm_" + s])
            # half the hand's twist about the forearm taken by the forearm
            lo = i["lowerarm_" + s]
            ax = G[lo] @ unit(h[i["hand_" + s]] - h[lo])
            tw = twist_about(Gh @ G[lo].T, ax)
            tw = (tw - SX[s] * THUMB + 180) % 360 - 180 + SX[s] * THUMB
            notes["twist_" + s] = tw
            G[lo] = rot(ax, tw * .5) @ G[lo]
            G[i["hand_" + s]] = Gh
            child("hand_" + s)
            self.curl(G, p, s, c["curl_" + s])
        return G, p, notes

    def curl(self, G, p, s, cu):
        """One hand's fingers: 4 x 3 joint angles (thumb, index, middle, ring), then the thumb up, the spreads."""
        i, h = self.i, self.h
        for a, f in enumerate(FINGERS):
            q = i["hand_" + s]
            for j, k3 in enumerate(("01", "02", "03")):
                n = "%s_%s_%s" % (f, k3, s)
                b = i[n]
                p[b] = p[q] + G[q] @ (h[b] - h[q])
                L = rot(self.fold[n], cu[a * 3 + j])
                if j == 0:
                    if f == "thumb":
                        L = rot(self.thumb_up[s], cu[12]) @ L
                    elif cu[12 + a]:
                        L = rot(self.hand_m[s], SX[s] * cu[12 + a] * {"index": 1, "middle": 0, "ring": -1}[f]) @ L
                G[b] = G[q] @ L
                q = b

    def trunk(self, c, G, p):
        """The root, pelvis, spine, neck, head and collar bones (all that hands and gestures are placed against)."""
        i, h = self.i, self.h
        Groot, proot = G[i["root"]], p[i["root"]]

        def child(n):
            q = self.parent[i[n]]
            p[i[n]] = p[q] + G[q] @ (h[i[n]] - h[q])

        G[i["hips"]] = Groot @ euler(*c["prot"])
        p[i["hips"]] = proot + Groot @ B(*c["pelvis"])
        sp = c["spine"]
        for n, k in (("spine_01", .3), ("spine_02", .35), ("spine_03", .35)):
            child(n)
            G[i[n]] = G[self.parent[i[n]]] @ euler(sp[0] * k, sp[1] * k, sp[2] * k)
        chest = i["spine_03"]
        child("neck_01")
        want = c["headG"] if c.get("headG") is not None else Groot @ euler(*c["head"])
        G[i["neck_01"]] = slerp3(G[chest], want, .45)
        child("head")
        G[i["head"]] = want
        for s in SIDES:
            child("clavicle_" + s)
            up, fw = c["clav_" + s]
            G[i["clavicle_" + s]] = G[chest] @ rot((0, 0, 1), -SX[s] * fw) @ rot((0, 1, 0), -SX[s] * up)

    def limb(self, G, p, up, lo, end, T, pole, away, lens):
        """Two-bone IK: `end`'s head to T, the middle joint out toward `pole`. `away`: at rest, the way the lower bone folds.
        Returns how far short it falls (m)."""
        i, h = self.i, self.h
        a, b = lens
        S = p[i[up]]
        d = T - S
        L = np.linalg.norm(d)
        most = (a + b) * .9985
        short = max(0.0, L - most)
        L2 = min(max(L, abs(a - b) + .05), most)
        u = d / max(L, 1e-9)
        along = (a * a - b * b + L2 * L2) / (2 * L2)
        side = math.sqrt(max(a * a - along * along, 0.0))
        pp = pole - u * np.dot(pole, u)
        if np.linalg.norm(pp) < 1e-6:
            pp = np.array((0, 0, 1.0)) - u * u[2]
        pp = unit(pp)
        E = S + u * along + pp * side
        W = S + u * L2
        d1, d2 = unit(E - S), unit(W - E)
        n = unit(cross(u, -pp))
        u0, l0 = unit(h[i[lo]] - h[i[up]]), unit(h[i[end]] - h[i[lo]])
        n0 = cross(u0, away)
        G[i[up]] = basis(d1, n) @ basis(u0, n0).T
        p[i[lo]] = E
        G[i[lo]] = basis(d2, n) @ basis(l0, n0).T
        return short

    # ------------------------------------------------------------------ what a pose gives

    def skin(self, G, p, mask=None):
        v = self.v if mask is None else self.v[mask]          # mask: true or false for each point, or the points themselves
        W = self.W if mask is None else self.W[mask]
        # all bones at once: v' = sum w (p + G (v - h))
        off = p - np.einsum("bij,bj->bi", G, self.h)
        M = np.einsum("vb,bij->vij", W, G)
        return np.einsum("vij,vj->vi", M, v) + W @ off

    def basis_of(self, G, p):
        """Each bone's own turn (w, x, y, z) and shift (its rest frame) - pose_bone.matrix_basis."""
        Q, L = np.zeros((self.n, 4)), np.zeros((self.n, 3))
        for b in range(self.n):
            q = self.parent[b]
            Gp = G[q] if q >= 0 else np.eye(3)
            pp = p[q] + G[q] @ (self.h[b] - self.h[q]) if q >= 0 else self.h[b]
            R = self.R0[b]
            Q[b] = quat(R.T @ (Gp.T @ G[b]) @ R)
            L[b] = R.T @ (Gp.T @ (p[b] - pp))
        return Q, L

    def hand_turn(self, s, k, m):
        """The hand turned so its fingers point along k and its palm faces m (rig axes)."""
        return basis(k, m) @ basis(self.hand_k[s], self.hand_m[s]).T


# A forearm turns some 90 degrees each way from its thumb up (palm up .. palm down). At rest this one's palm is all but up: with its
# thumb up it is turned this much, and there the turn is counted from (half a turn away, where no arm goes, it would jump).
THUMB = 66.0


def twist_about(D, ax):
    """The turn D's twist about the axis ax (degrees, -180 .. 180)."""
    q = quat(D)
    if q[0] < 0:
        q = -q
    s = np.dot(q[1:], unit(ax))
    return math.degrees(2 * math.atan2(s, q[0]))


# ---------------------------------------------------------------------- tracks

def smooth5(k):
    k = min(max(k, 0.0), 1.0)
    return k * k * k * (k * (6 * k - 15) + 10)


def glide(k, a=.36):
    """0 .. 1 as smooth5, at a steadier pace: getting up to speed and slowing down take `a` of the time each, so at its fastest it goes
    1.56 times its middling speed (smooth5: 1.88). For hands that go far: their fingertips are three metres from the wrist."""
    k = min(max(k, 0.0), 1.0)
    x = min(k, 1 - k)
    q = min(x / a, 1.0)
    y = (a * q * q * q * (1 - .5 * q) + max(0.0, x - a)) / (1 - a)
    return y if k <= .5 else 1 - y


class Track:
    """A value over time through keys (t, value): a monotone cubic (no overshoot; still at its peaks), held outside.
    A key's value may be a number or a tuple."""

    def __init__(self, keys):
        ks = sorted(keys, key=lambda q: q[0])
        self.t = [float(k[0]) for k in ks]
        self.scalar = np.ndim(ks[0][1]) == 0
        self.v = np.array([np.atleast_1d(np.asarray(k[1], float)) for k in ks])
        t, v, n = np.array(self.t), self.v, len(ks)
        self.m = np.zeros_like(v)
        if n > 2:
            h = np.diff(t)[:, None]
            d = np.diff(v, axis=0) / np.maximum(h, 1e-9)
            for j in range(1, n - 1):
                a, b = d[j - 1], d[j]
                w1, w2 = 2 * h[j] + h[j - 1], h[j] + 2 * h[j - 1]
                with np.errstate(divide="ignore", invalid="ignore"):
                    m = (w1 + w2) / (w1 / a + w2 / b)
                self.m[j] = np.where(a * b > 0, m, 0.0)

    def __call__(self, x):
        t, v, m = self.t, self.v, self.m
        n = len(t)
        if n == 1 or x <= t[0]:
            y = v[0]
        elif x >= t[-1]:
            y = v[-1]
        else:
            j = 0
            while j < n - 2 and t[j + 1] <= x:
                j += 1
            h = t[j + 1] - t[j]
            s = (x - t[j]) / h
            y = ((1 + 2 * s) * (1 - s) ** 2 * v[j] + s * (1 - s) ** 2 * h * m[j]
                 + s * s * (3 - 2 * s) * v[j + 1] + s * s * (s - 1) * h * m[j + 1])
        return float(y[0]) if self.scalar else y
