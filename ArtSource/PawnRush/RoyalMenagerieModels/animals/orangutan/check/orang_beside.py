"""orang_beside.py - two orangutans side by side, each at a move of its own (R1121, 12-23): how deep they get in each other.

    python orang_beside.py [moves.npz] [--low=Up1,Up0] [--high=Down1,Down0] [--step=.2] [--every=3] [--worst=12] [--limit=.10] [--cores=4]

The lower one stands on its step, the higher one a step up on the lower one's right (RoyalMenagerieTimes, LaneB: 4.5 degrees on round the
cage's axis, 1.1 m up). Every pair of moves is tried with the second begun at every `step` seconds before and after the first; `every`:
frames between looks. Skin points of either one's arms and hands, trunk and head against the other's trunk, head and legs (the grids of
rm_orang_body.Body) and against its arms and hands (capsules round their bones). Its hair is up to some .1 m of that skin.
"""
import os
import sys
import tempfile
from multiprocessing import Pool

os.environ.setdefault("OMP_NUM_THREADS", "1")
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import numpy as np                                                # noqa: E402

import rm_orang_move as M                                         # noqa: E402
import rm_orang_rig as R                                          # noqa: E402

OPT = dict(a[2:].partition("=")[::2] for a in sys.argv[1:] if a.startswith("--"))
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_anim")
MOVES = next((a for a in sys.argv[1:] if a.endswith(".npz")), os.path.join(WORK, "orangutan_moves.npz"))
rig = M.prepare(R.Rig(os.path.join(WORK, "orangutan_rig.npz")))
D = dict(np.load(MOVES).items())
FPS = float(D["fps"])
EDGE, UP = np.radians(4.5), 1.1
STEP, EVERY = float(OPT.get("step", .2)), int(OPT.get("every", 3))
CARRY = ["Up1", "Up0", "Down1", "Down0"]

PTS, KIND = [], []
for part, every in (("arm_l", 9), ("arm_r", 9), ("hand_l", 14), ("hand_r", 14), ("trunk", 14), ("head", 14)):
    k = np.nonzero(rig.part[part])[0][::every]
    PTS.append(k), KIND.extend([part] * len(k))
PTS, KIND = np.concatenate(PTS), np.array(KIND)
LIMB = np.array([not k.startswith(("trunk", "head")) for k in KIND])


def bars(G, p):
    """An ape's arms and hands as capsules: ends, radii, names."""
    a, b, r, who = [], [], [], []
    for s in R.SIDES:
        S, E, W = (p[rig.i[n + s]] for n in ("upperarm_", "lowerarm_", "hand_"))
        for q, z, rad, n in ((S + .3 * (E - S), E, .28, "arm_"), (E, W, .25, "arm_")):
            a.append(q), b.append(z), r.append(rad), who.append(n + s)
        for f in R.FINGERS:
            q = [rig.i["%s_0%d_%s" % (f, j, s)] for j in (1, 2, 3)]
            z = [p[q[0]], p[q[1]], p[q[2]], p[q[2]] + G[q[2]] @ (rig.R0[q[2]][:, 1] * (rig.length[q[2]] - .05))]
            for j in range(3):
                a.append(z[j]), b.append(z[j + 1]), r.append(rig.pad[f] - .03 * j), who.append("hand_" + s)
            a.append(W + .25 * (z[0] - W)), b.append(z[0]), r.append(.28), who.append("hand_" + s)
    return np.array(a), np.array(b), np.array(r), who


def poses(move):
    """Every looked at frame of a move: (time, G, p with the cage's axis at 0, skin points, capsules)."""
    G, P = D[move + "/G"], D[move + "/p"]
    r0 = D[move + "/ground"][0]
    r0 = r0 if r0 > 0 else 50.9
    out = []
    for k in range(0, len(G), EVERY):
        p = P[k] + np.array((0, r0, 0))
        out.append((k / FPS, G[k], p, rig.skin(G[k], p, PTS), bars(G[k], p)))
    return out


C, S = np.cos(EDGE), np.sin(EDGE)
TURN = np.array(((C, -S, 0), (S, C, 0), (0, 0, 1)))                # the higher one's places seen from the lower one's lane: round to its right (-X)
SHIFT = np.array((0, 0, UP))


def into(X, kind, other):
    """How deep places X (names kind) are in another ape: (m, which place, in what)."""
    _t, G, p, _v, (a, b, r, who) = other
    lo, hi = p.min(0) - 1.2, p.max(0) + 1.2
    near = np.nonzero(((X > lo) & (X < hi)).all(1))[0]
    if not len(near):
        return -9.0, "", "", None
    x = X[near]
    far, _w = rig.body.far(G, p, x)
    k = int(far.argmin())
    best = (-float(far[k]), kind[near[k]], "body", x[k])
    u = b - a
    s = np.clip(np.einsum("nbj,bj->nb", x[:, None] - a[None], u) / np.maximum((u * u).sum(1), 1e-9), 0, 1)
    d = r[None] - np.linalg.norm(x[:, None] - a[None] - s[..., None] * u[None], axis=2)
    d[~LIMB[near]] = np.where(d[~LIMB[near]] > 0, d[~LIMB[near]], -9)
    n, m = np.unravel_index(int(d.argmax()), d.shape)
    if d[n, m] > best[0]:
        best = (float(d[n, m]), kind[near[n]], who[m], x[n])
    return best


def pair(job):
    low, high = job
    A, B = poses(low), poses(high)
    n = max(1, int(round(STEP * FPS / EVERY)))
    rows = []
    for off in range(-((len(B) - 1) // n) * n, len(A), n):         # the higher one begins this many looks after the lower one
        deep = []
        for i in range(max(0, off), min(len(A), len(B) + off)):
            a, b = A[i], B[i - off]
            Xb = b[3] @ TURN.T + SHIFT                                # the higher one's skin in the lower one's frame
            Xa = (a[3] - SHIFT) @ TURN                                # and the other way round
            # (first whether they are near at all)
            if np.linalg.norm(a[2][rig.i["spine_02"]] - TURN @ b[2][rig.i["spine_02"]] - SHIFT) > 6.5:
                continue
            x, y = into(Xb, KIND, a), into(Xa, KIND, b)
            d = max((x[0], "higher " + x[1], "lower " + x[2]), (y[0], "lower " + y[1], "higher " + y[2]), key=lambda q: q[0])
            deep.append((d[0], a[0], b[0], d[1], d[2]))
        if deep:
            m = max(deep, key=lambda q: q[0])
            rows.append((m[0], low, high, off * EVERY / FPS, m[1], m[2], m[3], m[4], sum(q[0] > .2 for q in deep) * EVERY / FPS))
    return rows


def main():
    lows, highs = OPT.get("low", ",".join(CARRY)).split(","), OPT.get("high", ",".join(CARRY)).split(",")
    jobs = [(a, b) for a in lows for b in highs]
    limit = float(OPT.get("limit", .10))
    rows, by = [], {}
    with Pool(min(int(OPT.get("cores", 4)), len(jobs))) as pool:
        for r in pool.imap(pair, jobs, chunksize=1):
            rows += r
            if r:
                m = max(r, key=lambda q: q[0])
                by[m[1:3]] = m
                print("%-9s %-9s at most %.2f m, begun %+.1f s, over the limit in %d of %d, longest over .2 m %.1f s"
                      % (m[1], m[2], m[0], m[3], sum(q[0] > limit for q in r), len(r), max(q[8] for q in r)), flush=True)
    rows.sort(key=lambda q: -q[0])
    print("lower, higher: m, the higher one begun s after, each one's own clock, what in what")
    for q in rows[:int(OPT.get("worst", 12))]:
        print("  %s, %s: %.2f m  %+.1f s  (%.2f s, %.2f s)  %s in %s" % (q[1], q[2], q[0], q[3], q[4], q[5], q[6], q[7]))
    seen = {}
    for q in rows:
        if q[0] > limit:
            seen.setdefault((q[1], q[2], q[6], q[7]), []).append((q[0], q[4], q[5]))
    print("over %.2f m by what meets what (the lower one's move, the higher one's; each one's own clock):" % limit)
    for k, v in sorted(seen.items(), key=lambda z: -max(z[1])[0]):
        print("  %-6s %-6s %-14s in %-14s: %3d times, at most %.2f m, own clocks %.1f-%.1f s, %.1f-%.1f s" % (*k, len(v), max(v)[0],
              min(q[1] for q in v), max(q[1] for q in v), min(q[2] for q in v), max(q[2] for q in v)))


if __name__ == "__main__":
    main()
