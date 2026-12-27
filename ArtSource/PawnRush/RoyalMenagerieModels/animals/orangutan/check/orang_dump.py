"""orang_dump.py <orang_dump.bin> [--who=0] [--from=s] [--to=s] [--top=6] - what Unity really drew of the orangutans (R1121, 12-22).

The Play check writes every drawn frame's bones and the real pawns' capsules (Tools/Run-RoyalMenagerie.ps1 with RM_ORANG_DUMP=1:
RoyalMenagerieOrangutanCheck.cs). Read here, what a move was let go of in and all:
  - the drawn pose against the solved one (orangutan_moves.npz), where a move plays alone
  - the fastest moments of each kind of bone, and the hardest changes of speed: which move, how far into it
  - the hands in each other (capsules)
  - the pawns against the skin: how deep a pawn's capsule has skin in it, and the air under its feet while it is carried
Needs orangutan_rig.npz and orangutan_moves.npz in %TEMP%/ChessFight_RM_anim (rm_bake_orangutan_moves.py --no-bake makes them).
"""
import os
import struct
import sys
from multiprocessing import Pool

import numpy as np

sys.dont_write_bytecode = True
os.environ.setdefault("OMP_NUM_THREADS", "1")
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import rm_orang_move as M
import rm_orang_rig as R

WORK = os.path.join(os.environ.get("TEMP", "/tmp"), "ChessFight_RM_anim")
MOVES = ("Rest Drum Disco Hula Nose Peek Scratch Hey Sit Roll Bum Come1 Come0 Fwd Dip Up1 Up0 Down1 Down0 Flat1 Flat0 Miss1 Miss0 "
         "BackWave BackMoon BackTurn BackLaugh").split()
S = np.array(((-1.0, 0, 0), (0, 0, -1.0), (0, 1.0, 0)))     # the zoo's frame (Unity: right, up, ahead) -> the rig's axes
OUT = {"Up": 2.68, "Down": 3.08, "Flat": 2.78}                 # when the hand begins to leave them (RoyalMenagerieTimes.HandOut)
OVER = ("", "come", "swap", "rise", "late")                    # how a move goes over from one left off (OrangutanBody.Over)
LEGS = {}                                                      # filled by read: orangutan -> (number, move, over, since, seen, from, pace, at)


def read(path):
    b = open(path, "rb").read()
    n = struct.unpack_from("<i", b, 0)[0]
    at, names = 4, []
    for _ in range(n):
        ln = b[at]
        names.append(b[at + 1:at + 1 + ln].decode())
        at += 1 + ln
    apes, pawns = {}, []
    LEGS.clear()
    size = 7 * n
    while at < len(b):
        kind = b[at]
        if kind == 0:
            who, clock, move, into, doing, hand = struct.unpack_from("<BdBfBf", b, at + 1)
            f = np.frombuffer(b, "<f4", size, at + 20).reshape(n, 7)
            apes.setdefault(who, []).append((clock, move, into, doing, hand, f))
            at += 20 + 4 * size
        elif kind == 2:
            who, number, move, over, since, seen, frm, pace, home = struct.unpack_from("<BiBBddffB", b, at + 1)
            LEGS.setdefault(who, []).append((number, MOVES[move], OVER[over], since, seen, frm, pace, home))
            at += 1 + struct.calcsize("<BiBBddffB")
        else:
            clock, count = struct.unpack_from("<dB", b, at + 1)
            at += 10
            row = []
            for _ in range(count):
                k = b[at]
                row.append(np.frombuffer(b, "<f4", 7 * k, at + 1).reshape(k, 7))
                at += 1 + 28 * k
            pawns.append((clock, row))
    return names, apes, pawns


def matrices(q):
    x, y, z, w = (q[..., k].astype(float) for k in range(4))
    return np.stack((np.stack((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)), -1),
                     np.stack((2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)), -1),
                     np.stack((2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)), -1)), -2)


def fit(a, b):
    """The turn and shift that lay points a on b."""
    ca, cb = a.mean(0), b.mean(0)
    u, _s, vt = np.linalg.svd((a - ca).T @ (b - cb))
    d = np.diag((1, 1, np.sign(np.linalg.det(vt.T @ u.T))))
    q = vt.T @ d @ u.T
    return q, cb - q @ ca


class Drawn:
    """One orangutan's frames in the rig's axes: p (heads), G (turns from rest, the zoo's frame)."""

    def __init__(self, rig, names, rows, legs=()):
        order = [names.index(n) for n in rig.names]
        self.t = np.array([r[0] for r in rows])
        self.move = np.array([r[1] for r in rows])
        self.into = np.array([r[2] for r in rows])
        self.doing = np.array([r[3] for r in rows])
        self.hand = np.array([r[4] for r in rows])
        f = np.stack([r[5] for r in rows])[:, order]
        self.p = f[..., :3] @ S.T
        self.R = S @ matrices(f[..., 3:]) @ S.T
        self.rig = rig
        # how it went over to the move it is in, while what it was let go of in may still show (OrangutanOver.Gone: under a second)
        seen = np.array([q[4] for q in legs])
        at = np.searchsorted(seen, self.t + 1e-6) - 1 if len(legs) else np.full(len(self.t), -1)
        self.over = [legs[j][2] if j >= 0 and self.t[k] - seen[j] < .95 else "" for k, j in enumerate(at)]
        self.known = len(legs) > 0

    def settle(self, D, fps):
        """Each bone's own axes (the FBX's against the rig's): from the frames where a move plays alone."""
        rig, best = self.rig, []
        for k in range(len(self.t)):
            c = MOVES[self.move[k]]
            if self.over[k] or self.into[k] < (0 if self.known else .95) or c + "/G" not in D:
                continue
            T = float(D[c + "/T"]) if c + "/T" in D else (len(D[c + "/p"]) - 1) / fps
            if self.into[k] > T - .02:
                continue
            best.append(k)
        self.alone = np.array(best)
        C = None
        off = []
        for k in self.alone[:: max(1, len(self.alone) // 400)]:
            G, p = solved(D, fps, MOVES[self.move[k]], self.into[k])
            q, s = fit(p, self.p[k])
            off.append((float(np.linalg.norm(p @ q.T + s - self.p[k], axis=1).max()), k))
            if C is None and off[-1][0] < .03:
                C = np.einsum("nji,njk->nik", self.R[k], q @ G)
        self.C = C
        self.G = self.R @ C
        turn = []
        for k in self.alone[:: max(1, len(self.alone) // 400)]:
            G, p = solved(D, fps, MOVES[self.move[k]], self.into[k])
            q, s = fit(p, self.p[k])
            m = np.einsum("nji,njk->nik", q @ G, self.G[k])
            a = np.degrees(np.arccos(np.clip((np.trace(m, axis1=1, axis2=2) - 1) / 2, -1, 1)))
            turn.append((float(a.max()), rig.names[int(a.argmax())], k))
        return off, turn


def solved(D, fps, c, t):
    G, p = D[c + "/G"], D[c + "/p"]
    x = min(max(t * fps, 0), len(p) - 1.000001)
    k = int(x)
    a = x - k
    return np.stack([R.slerp3(G[k, b], G[k + 1, b], a) for b in range(G.shape[1])]) if a > 1e-4 else G[k], p[k] * (1 - a) + p[k + 1] * a


def kind(b):
    for k, w in (("thumb index middle ring pinky", "fingers"), ("hand", "hands"), ("lowerarm", "elbows"), ("upperarm clavicle", "shoulders"), ("foot ball", "feet"),
                 ("thigh calf", "legs"), ("head neck jaw", "head")):
        if b.split("_")[0] in k.split():
            return w
    return "body"


def peaks(v, n, gap=10):
    v = v.copy()
    out = []
    for _ in range(n):
        k = int(np.nanargmax(v))
        if not v[k] > 0:
            break
        out.append((k, float(v[k])))
        v[max(0, k - gap):k + gap + 1] = 0
    return out


def segments(rig, G, p, s):
    i = rig.i
    w = p[i["hand_" + s]]
    out = []
    for f in R.FINGERS:
        b = [i["%s_0%d_%s" % (f, j, s)] for j in (1, 2, 3)]
        tip = p[b[2]] + G[b[2]] @ (rig.R0[b[2]][:, 1] * (rig.length[b[2]] - .05))
        q = [p[b[0]], p[b[1]], p[b[2]], tip]
        for j in range(3):
            out.append((f + str(j + 1), q[j], q[j + 1], rig.pad[f] - .03 * j))
        out.append(("palm-" + f, w + .25 * (q[0] - w), q[0], .30))
    return out


def gap(a, b, c, d):
    u, v, w = b - a, d - c, a - c
    A, B_, C, D, E = u @ u, u @ v, v @ v, u @ w, v @ w
    den = A * C - B_ * B_
    s = np.clip((B_ * E - C * D) / den, 0, 1) if den > 1e-9 else 0.0
    t = np.clip((B_ * s + E) / C, 0, 1)
    s = np.clip((B_ * t - D) / A, 0, 1)
    return float(np.linalg.norm(a + s * u - c - t * v))


def hands(a):
    rig, G, p = RIG, *a
    L, Q = segments(rig, G, p, "l"), segments(rig, G, p, "r")
    worst = (0.0, "-")
    for q in L:
        for r in Q:
            if np.linalg.norm(q[1] + q[2] - r[1] - r[2]) > 4.4:
                continue
            d = q[3] + r[3] - gap(q[1], q[2], r[1], r[2])
            if d > worst[0]:
                worst = (d, q[0] + "/" + r[0])
    return worst


def against(a):
    """Pawns against the skin: (deepest skin point in a capsule, its bone, the air under the lowest capsule over the hand)."""
    G, p, pawns = a
    rig = RIG
    V = rig.skin(G, p)
    out = []
    for n, caps in enumerate(pawns):
        caps = caps.astype(float)
        a0, b0, r = caps[:, :3] @ S.T, caps[:, 3:6] @ S.T, caps[:, 6]
        mid = (a0 + b0).mean(0) / 2
        near = V[np.linalg.norm(V - mid, axis=1) < 2.2]
        if len(near) == 0:
            continue
        idx = np.nonzero(np.linalg.norm(V - mid, axis=1) < 2.2)[0]
        deep, who = -9.0, -1
        for j in range(len(caps)):
            u = b0[j] - a0[j]
            s = np.clip(((near - a0[j]) @ u) / max(u @ u, 1e-9), 0, 1)
            d = r[j] - np.linalg.norm(near - a0[j] - s[:, None] * u, axis=1)
            k = int(d.argmax())
            if d[k] > deep:
                deep, who = float(d[k]), int(idx[k])
        foot = min(min(a0[j][2], b0[j][2]) - r[j] for j in range(len(caps)))
        under = near[(np.linalg.norm(near[:, :2] - mid[:2], axis=1) < .22) & (near[:, 2] < foot + .45)]
        air = float(foot - under[:, 2].max()) if len(under) else None
        out.append((n, deep, rig.names[int(rig.W[who].argmax())], air))
    return out


RIG = None


def ready():
    global RIG
    RIG = M.prepare(R.Rig(os.path.join(WORK, "orangutan_rig.npz")))


def option(name, default):
    return next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("--" + name + "=")), default)


def main():
    ready()
    rig = RIG
    names, apes, pawns = read(sys.argv[1])
    D = np.load(os.path.join(WORK, "orangutan_moves.npz"))
    fps = float(D["fps"])
    t0, t1, top = float(option("from", -1e9)), float(option("to", 1e9)), int(option("top", 6))
    who = option("who", None)
    when = np.array([p[0] for p in pawns])
    kinds = {}
    for b, n in enumerate(rig.names):
        kinds.setdefault(kind(n), []).append(b)
    with Pool(6, ready) as pool:
        for o in sorted(apes):
            if who is not None and int(who) != o:
                continue
            d = Drawn(rig, names, [r for r in apes[o] if t0 <= r[0] <= t1], LEGS.get(o, ()))
            off, turn = d.settle(D, fps)
            say = lambda k: "%s +%.2f @%.2f%s" % (MOVES[d.move[k]], d.into[k], d.t[k], " (just gone over: %s)" % d.over[k] if d.over[k] else "")
            w = max(off)
            x = max(turn)
            print("orangutan %d: %d frames, %.1f s; alone the drawn joints are within %.3f m of the solved ones (%s), turns within %.1f deg (%s, %s)"
                  % (o + 1, len(d.t), d.t[-1] - d.t[0], w[0], say(w[1]), x[0], x[1], say(x[2])), flush=True)
            dt = np.diff(d.t)
            v = np.diff(d.p, axis=0) / dt[:, None, None]
            a = np.diff(v, axis=0) / ((dt[1:] + dt[:-1]) / 2)[:, None, None]
            m = np.einsum("tnij,tnkj->tnik", d.G[1:], d.G[:-1])
            ang = np.degrees(np.arccos(np.clip((np.trace(m, axis1=2, axis2=3) - 1) / 2, -1, 1))) / dt[:, None]
            for k in ("fingers", "hands", "elbows", "shoulders", "feet", "legs", "head", "body"):
                b = kinds[k]
                for label, q, unit_ in (("fastest", np.linalg.norm(v[:, b], axis=2), "m/s"), ("turning", ang[:, b], "deg/s"), ("hardest change", np.linalg.norm(a[:, b], axis=2), "m/s2")):
                    print("  %-9s %-14s %s" % (k if label == "fastest" else "", label, "   ".join("%.4g %s %s %s" % (z, unit_, rig.names[b[int(q[j].argmax())]], say(j + 1)) for j, z in peaks(q.max(1), top))))
            pairs = pool.map(hands, [(d.G[k], d.p[k]) for k in range(0, len(d.t), 2)], chunksize=40)
            deep = np.array([z[0] for z in pairs])
            print("  the hands in each other: " + ("   ".join("%.2f m %s %s" % (z, pairs[j][1], say(2 * j)) for j, z in peaks(deep, top, 8) if z > .08) or "never deeper than .08 m"), flush=True)
            jobs, at = [], []
            for k in range(0, len(d.t), 2):
                if d.hand[k] < 0 or len(when) == 0:
                    continue
                j = int(np.abs(when - d.t[k]).argmin())
                jobs.append((d.G[k], d.p[k], pawns[j][1]))
                at.append(k)
            got = pool.map(against, jobs, chunksize=8)
            byway = {}
            for k, r in zip(at, got):
                way = MOVES[d.move[k]]
                for n, dp, bone, air in r:
                    q = byway.setdefault((way, n, round(d.t[k] - d.hand[k], 1)), [])
                    q.append((d.hand[k], dp, bone, air))
            for (way, n, _), q in sorted(byway.items(), key=lambda z: z[0][2]):
                w = max(q, key=lambda z: z[1])
                out = OUT.get(way.rstrip("01"), 9)
                airs = [z for z in q if z[3] is not None and .55 < z[0] < out - .05]
                line = "  %s, pawn %s: skin in it at most %.2f m (%s, %.2f s)" % (way, "ABC"[n], w[1], w[2], w[0])
                if airs:
                    lo, hi = min(airs, key=lambda z: z[3]), max(airs, key=lambda z: z[3])
                    line += "; its feet over the hand while carried %.2f (%.2f s) .. %.2f m (%.2f s)" % (lo[3], lo[0], hi[3], hi[0])
                print(line, flush=True)


if __name__ == "__main__":
    main()
