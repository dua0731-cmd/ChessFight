"""rm_orang_skin.py - the orangutan's skin and its bones made ready for its moves (R1121, 12-22).

    python rm_orang_skin.py --bones               first: the right arm's joints and every weight (then solve the moves on them:
                                                  rm_bake_orangutan_moves.py --no-bake)
    python rm_orang_skin.py [--look] [--lod]      then: the seams cut open too, by what those moves do to them
                                                  (--look: only work it out and say what it would do)

What the model came with, and what is done about it (its points, pictures and the number of its triangles stay):

    the right arm    is not the left one's mirror: it hangs .2 to .35 m further ahead, while its bones were the left ones' mirror image. They
                     lay at the back of its flesh and the trunk's bones, nearer to its front, had got hold of it: lifted, the arm left half
                     its skin at the flank. Its shoulder and its elbow are put in the middle of its flesh (JOINTS), and its skin takes the
                     left arm's weights (AHEAD lays one over the other);
    the fingers      had parted with the skin farther than .42 m from their bones (the backs, the web by the thumb): it stayed with the palm
                     when they closed. It is theirs, past their knuckles;
    the seams        the fur of the upper arms was grown onto the flanks, the ends of the thumbs onto the palms, a tuft of the right thigh onto
                     the foot: a sheet of skin drawn out up to 2.6 m, a wing. It is cut open:
        rim          the ring of triangles between a part and the rest; each edge across it is measured in every move (orangutan_moves.npz),
                     and the piece of the ring farther from the part's joint than it grows on (PARTS), where they are pulled out past LONG,
                     is taken away;
        caps         the opening is closed on the part's own side and on the other's, each over its own points only (the least skin that spans
                     them), and the two join in one fold at the end of the cut: an armpit;
        weights      beside the cut a point stops following the other side;
    what is left     that is still drawn out: the weights there are eased along the skin.

A cap takes its picture (UV) from the triangle beside it. The rig file and the FBX the takes go into (rm_bake_orangutan_moves.py) are
written again in the work folder; that script then puts both the moves and this skin into Unity's file, and --lod the light mesh. It
begins from the model as it came (commit ee07377a) and will not be done twice.
"""
import collections
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_bake_orangutan_moves as K                               # noqa: E402

bpy = K.bpy
import numpy as np                                                # noqa: E402

LONG, WORTH = .50, 1.0                 # an edge pulled out this far is cut (m), if its rim has one pulled past WORTH
SKIN, CUT = (os.path.join(K.WORK, n) for n in ("orangutan_skin.npz", "orangutan_cut.npz"))
WHOLE = os.path.join(K.WORK, "RM_A_Orangutan_whole.fbx")          # the file as it was before
LOD = os.path.join(os.path.dirname(K.UNITY), "LOD", "RM_A_Orangutan_LOD1.fbx")
ARM = ("upperarm", "lowerarm", "hand", "thumb", "index", "middle", "ring")
# what, side, its bones, its joint, and how far from that joint its skin belongs to both (m)
PARTS = [("the right arm", "r", ARM, "upperarm", .74), ("the left arm", "l", ARM, "upperarm", .74),
         ("the right thumb", "r", ("thumb",), "thumb_01", 1.10), ("the left thumb", "l", ("thumb",), "thumb_01", 1.05),
         ("the right shin", "r", ("calf", "foot", "ball"), "calf", .52)]
# the right arm's joints in the middle of its own flesh (m; the wrist stays, its hand is built round it)
JOINTS = {"upperarm_r": (-1.05, .16, 3.86), "lowerarm_r": (-1.94, .06, 2.85)}
# its skin against the left one's mirror image: at the shoulder, elbow and wrist (m; the left side's axes: out, behind, up)
AHEAD = np.array(((-.09, -.35, -.04), (-.145, -.26, .0), (-.03, -.18, .0)))
REACH = .80                            # skin this near a finger's bones, past its knuckle and nearest to them, is that finger's (m)


# ------------------------------------------------------------------------------------------------ in Python

def smooth01(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def normals(v, tri):
    F = np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]])
    n = np.zeros_like(v)
    for c in range(3):
        np.add.at(n, tri[:, c], F)
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]


def edges_of(tri):
    return np.unique(np.sort(np.concatenate((tri[:, :2], tri[:, 1:], tri[:, [0, 2]])), 1), axis=0)


def spread(x, E, rounds, hold=None, k=.5):
    """Values at the points eased along the skin; where `hold` they stay."""
    deg = np.maximum(np.bincount(E.ravel(), minlength=len(x)), 1).astype(float)
    deg = deg if x.ndim == 1 else deg[:, None]
    for _ in range(rounds):
        s = np.zeros_like(x)
        np.add.at(s, E[:, 0], x[E[:, 1]])
        np.add.at(s, E[:, 1], x[E[:, 0]])
        y = x + k * (s / deg - x)
        x = y if hold is None else np.where(hold if x.ndim == 1 else hold[:, None], x, y)
    return x


def four(W):
    """The four heaviest bones of each point, together 1."""
    W = W.copy()
    np.put_along_axis(W, np.argsort(-W, axis=1)[:, 4:], 0.0, axis=1)
    W[W < .01] = 0
    return W / np.maximum(W.sum(1, keepdims=True), 1e-12)


class Arm:
    """The left arm's line: 0 at the shoulder, 1 at the elbow, 2 at the wrist."""

    def __init__(self, d):
        self.names = [str(n) for n in d["names"]]
        i = {n: k for k, n in enumerate(self.names)}
        h = d["rest"][:, :3, 3]
        self.S, self.E, self.K = (h[i[n + "_l"]] for n in ("upperarm", "lowerarm", "hand"))
        self.arm = np.array([n[-2:] == "_l" and n.split("_")[0] in ARM for n in self.names])
        self.clav = i["clavicle_l"]
        swap = {"_l": "_r", "_r": "_l"}
        self.other = np.array([i[n[:-2] + swap[n[-2:]]] if n[-2:] in swap else k for k, n in enumerate(self.names)])

    def u(self, P):
        S, E, K = self.S, self.E, self.K
        a, b = ((P - S) @ (E - S)) / ((E - S) @ (E - S)), ((P - E) @ (K - E)) / ((K - E) @ (K - E))
        return np.where(b > 0, 1 + np.minimum(b, 1.2), np.clip(a, -.3, 1))


def ahead(u, o):
    return np.column_stack([np.interp(u, (0, 1, 2), o[:, c]) for c in range(3)])


MIRROR = np.array((-1.0, 1, 1))


def take_after_left(d, say=print):
    """The right arm's weights: those of the left one's skin where, moved by AHEAD, it lies on it."""
    v, W, tri = d["v"], d["W"], d["tri"]
    A, E, nn = Arm(d), edges_of(tri), normals(v, tri)
    # the left side's skin, seven spots to a triangle
    t = tri[(v[tri][:, :, 0].min(1) > .02) & (v[tri][:, :, 2].min(1) > 1.2)]
    spots = np.array(((1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4), (1, 1, 0), (0, 1, 1), (1, 0, 1)), float)
    spots /= spots.sum(1, keepdims=True)
    at, w = np.einsum("sc,tcx->tsx", spots, v[t]).reshape(-1, 3), np.einsum("sc,tcb->tsb", spots, W[t]).reshape(-1, W.shape[1])
    no = np.repeat(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), len(spots), 0)
    no /= np.maximum(np.linalg.norm(no, axis=1), 1e-12)[:, None]

    def like(Q, n):
        out = np.zeros((len(Q), W.shape[1]))
        for k in range(0, len(Q), 300):
            m = np.linalg.norm(Q[k:k + 300, None] - at[None], axis=2) + .35 * (1 - n[k:k + 300] @ no.T)
            near = np.argpartition(m, 12, axis=1)[:, :12]
            g = np.take_along_axis(m, near, 1)
            g = np.exp(-(g - g.min(1, keepdims=True)) / .04)
            out[k:k + 300] = np.einsum("qk,qkb->qb", g / g.sum(1, keepdims=True), w[near])
        return out
    zone = np.nonzero((v[:, 0] < -.30) & (v[:, 2] > 1.45))[0]
    P, n = v[zone] * MIRROR, nn[zone] * MIRROR
    u, o = A.u(P), ahead(A.u(P), AHEAD)
    # to begin with: what lies round the arm's own middle line and faces away from it
    line = np.array((A.S, A.E, A.K)) + AHEAD
    foot = np.column_stack([np.interp(u, (0, 1, 2), line[:, c]) for c in range(3)])
    a = ((np.linalg.norm(P - foot, axis=1) < .8) & (((P - foot) * n).sum(1) > 0) & (u > .15)).astype(float)
    for _ in range(5):
        new = like(P - a[:, None] * o, n)
        a = new[:, A.arm].sum(1)
    full = np.zeros((len(v), W.shape[1]))
    full[zone] = new[:, A.other]
    limb = A.arm[A.other]
    had = W[:, limb].sum(1) + W[:, A.other[A.clav]]
    got = full[:, limb].sum(1) + full[:, A.other[A.clav]]
    B = smooth01((spread(np.maximum(had, got), E, 3) - .02) / .15)
    uu = np.zeros(len(v))
    uu[zone] = u
    B *= 1 - smooth01((uu - 1.55) / .30)                                  # the cuff and the hand are its own
    B[np.setdiff1d(np.arange(len(v)), zone)] = 0
    out = W * (1 - B)[:, None] + full * B[:, None]
    out = four(out)
    ch = np.abs(out - W).sum(1) / 2
    say("[orangutan] the right arm takes the left one's weights: %d points changed by more than a tenth, %d by more than half" % ((ch > .1).sum(), (ch > .5).sum()))
    return dict(d, W=out)


def joined(d):
    """The rest with the right arm's joints in the middle of its flesh."""
    rest = d["rest"].copy()
    for n, at in JOINTS.items():
        rest[[str(x) for x in d["names"]].index(n), :3, 3] = at
    return dict(d, rest=rest)


def fingers(d, say=print):
    """The skin past a finger's knuckle, nearest to that finger, goes with it."""
    names = [str(n) for n in d["names"]]
    i = {n: k for k, n in enumerate(names)}
    v, W, E = d["v"], d["W"].copy(), edges_of(d["tri"])
    h, ax, L = d["rest"][:, :3, 3], d["rest"][:, :3, 1], d["length"]
    first = W.copy()

    def far(b):
        t = np.clip((v - h[b]) @ ax[b], 0, L[b])
        return np.linalg.norm(v - h[b] - t[:, None] * ax[b], axis=1)
    for s in "lr":
        chains = [[i["%s_0%d_%s" % (f, k, s)] for k in (1, 2, 3)] for f in ("thumb", "index", "middle", "ring")]
        own = [i["hand_" + s]] + sum(chains, [])
        hand = W[:, own].sum(1) > .3
        D = np.array([[far(b) for b in c] for c in chains])               # finger, bone, point
        near = D.min(1)
        who = near.argmin(0)
        for f, c in enumerate(chains):
            along = (v - h[c[0]]) @ ax[c[0]]
            g = smooth01((along + .05) / .30) * smooth01((REACH - near[f]) / .15) * (hand & (who == f))
            sel = np.nonzero(g > 0)[0]
            cur = W[sel][:, c].sum(1)
            T = np.maximum(cur, g[sel])
            inv = 1 / np.maximum(D[f][:, sel], 1e-3) ** 4
            q = W[sel] * ((1 - T) / np.maximum(1 - cur, 1e-9))[:, None]
            q[:, c] = T[:, None] * (inv / inv.sum(0)).T
            W[sel] = q
    ch = np.abs(W - first).sum(1) / 2
    soft = spread((ch > .15).astype(float), E, 2) > .05
    W = four(spread(W, E, 3, hold=~soft))
    say("[orangutan] the fingers' skin: %d points changed by more than a tenth, %d by more than half" % ((ch > .1).sum(), (ch > .5).sum()))
    return dict(d, W=W)


def ease(d, moves, rounds=14, say=print):
    """Where the skin is still drawn out, its weights eased into one another."""
    W, E = d["W"].copy(), edges_of(d["tri"])
    v = d["v"]
    r = np.linalg.norm(v[E[:, 0]] - v[E[:, 1]], axis=1)
    G, o = pulls(d, moves)
    best = None
    for k in range(rounds + 1):
        m = sum_far(v, W, G, o, *E.T)
        bad = (m > .5) & (m > 2 * r)
        say("[orangutan] eased %2d times: %d edges past .5 m and twice their length, %d past .8 m, the longest %.2f m" % (k, bad.sum(), (bad & (m > .8)).sum(), m.max())) if k % 3 == 0 or k == rounds else None
        cost = np.maximum(m[bad] - .5, 0).sum()
        if best is None or cost < best[0]:
            best = (cost, W.copy())
        if k == rounds or not bad.any():
            break
        x = np.zeros(len(v))
        x[E[bad].ravel()] = 1
        x = np.maximum(x, spread(x, E, 1))
        W = four(W + (spread(W, E, 1, k=.8) - W) * np.minimum(x, 1)[:, None])
    return dict(d, W=best[1])


def ring(tri, a):
    """The rims between the points of `a` and the others: for each the triangles in order and the edges across it (its point of `a`
    first): triangle k lies between the edges k and k + 1. True: it closes on itself."""
    of = collections.defaultdict(list)
    for k in np.nonzero(np.ptp(a[tri].astype(int), axis=1))[0]:
        t = tri[k]
        for x, y in ((0, 1), (1, 2), (2, 0)):
            if a[t[x]] != a[t[y]]:
                of[(t[x], t[y]) if a[t[x]] else (t[y], t[x])].append(k)
    two = collections.defaultdict(list)
    for e, ks in of.items():
        for k in ks:
            two[k].append(e)
    seen, out = set(), []

    def walk(k, e):
        ks, es = [], []
        while True:
            seen.add(k)
            ks.append(k)
            e = two[k][1] if two[k][0] == e else two[k][0]
            es.append(e)
            nxt = [q for q in of[e] if q != k]
            if len(of[e]) != 2 or nxt[0] in seen:
                return ks, es
            k = nxt[0]
    for k0 in two:
        if k0 in seen:
            continue
        e0 = two[k0][0]
        ks, es = walk(k0, e0)
        if es[-1] == e0:                                    # round and back to where it began: edge k before triangle k
            out.append((ks, [e0] + es[:-1], True))
            continue
        back = [q for q in of[e0] if q != k0]
        if len(of[e0]) == 2 and back[0] not in seen:
            kb, eb = walk(back[0], e0)
            ks, es = kb[::-1] + ks, eb[::-1] + [e0] + es
        else:
            es = [e0] + es
        out.append((ks, es, False))
    return out


def least(line, v, edges):
    """The triangles of the least skin over a closed line of points (places in the line, turning as it does); an edge the skin has
    already is no way across."""
    n, P = len(line), v[line]
    no = np.array([[(x, y) in edges or (y, x) in edges for y in line] for x in line])
    best, how = np.zeros((n, n)), np.zeros((n, n), int)
    for w in range(2, n):
        for i in range(n - w):
            j = i + w
            m = np.arange(i + 1, j)
            area = .5 * np.linalg.norm(np.cross(P[m] - P[i], P[j] - P[i]), axis=1)
            c = best[i, m] + best[m, j] + area + (9.0 if no[i, j] and w < n - 1 else 0.0)
            q = int(c.argmin())
            best[i, j], how[i, j] = c[q], m[q]
    out, todo = [], [(0, n - 1)]
    while todo:
        i, j = todo.pop()
        if j - i > 1:
            m = how[i, j]
            out.append((i, m, j))
            todo += [(i, m), (m, j)]
    return out


def cap(line, v, edges):
    """Triangles over a closed line of points that may pass one point twice."""
    out = []
    line = list(line)
    while True:                                             # there and back along one edge: nothing to close
        n = len(line)
        hit = next((k for k in range(n) if n > 2 and line[k - 1] == line[(k + 1) % n]), None)
        if hit is None:
            break
        for k in sorted({hit, (hit + 1) % n}, reverse=True):
            line.pop(k)
    for i in range(len(line)):                              # it passes a point twice: two lines
        for j in range(i + 1, len(line)):
            if line[i] == line[j]:
                return cap(line[i:j], v, edges) + cap(line[j:] + line[:i], v, edges)
    if len(line) < 3:
        return out
    return [tuple(line[q] for q in t) for t in least(line, v, edges)]


def turn(chain):
    """The line through the points of the edges across the rim, on one side of it."""
    return [p for k, p in enumerate(chain) if k == 0 or p != chain[k - 1]]


def cut(d, moves, say=print):
    names = [str(n) for n in d["names"]]
    v, W, tri, uv, nor = d["v"], d["W"].copy(), d["tri"].copy(), d["uv"].copy(), d["nor"].copy()
    G, p = pulls(d, moves)

    def far(es):
        i, j = np.array(es).T
        return sum_far(v, W, G, p, i, j)
    for what, s, bones, joint, grown in PARTS:
        mine = [k for k, n in enumerate(names) if n[-2:] == "_" + s and n.split("_")[0] in bones]
        at = d["rest"][names.index(joint + "_" + s), :3, 3]
        for ks, es, closed in ring(tri, W[:, mine].sum(1) > .5):
            m = far(es)
            e = np.array(es)
            bad = (m > LONG) & (np.linalg.norm(v[e].mean(1) - at, axis=1) > grown)
            if not bad.any() or m[bad].max() < WORTH:
                continue
            n = len(es)
            k0 = int(np.where(bad, m, 0).argmax())
            get = (lambda q: q % n) if closed else (lambda q: min(max(q, 0), n - 1))

            def reach(way):                                 # on while one of the next ten edges is a bad one
                k = 0
                while k < n - 1 and any(bad[get(k0 + way * (k + q))] and get(k0 + way * (k + q)) != get(k0 + way * k) for q in range(1, 11)):
                    k += 1
                return k
            hi, lo = reach(1), -reach(-1)
            whole = closed and hi - lo >= n - 1
            if whole:
                lo, hi = 0, n
            else:
                lo, hi = lo - 1, hi + 1                     # the edges that stay, one at either end
                if not closed and (k0 + lo < 0 or k0 + hi > n - 1):
                    raise SystemExit("the cut of %s runs into the end of its rim" % what)
            gone = [ks[(k0 + q) % n] for q in range(lo, hi)]
            A = turn([es[(k0 + q) % n][0] for q in range(lo, hi + (not whole))])
            B = turn([es[(k0 + q) % n][1] for q in range(lo, hi + (not whole))])
            if whole:
                A, B = (x[:-1] if len(x) > 1 and x[0] == x[-1] else x for x in (A, B))
            say("[orangutan] %s: %d of the %d triangles round it cut, pulled to %.2f m%s; %d and %d points round the opening, %.2f..%.2f m high" % (
                what, len(gone), len(ks), m.max(), " (all of them)" if whole else ", %.2f beside the cut" % max(m[(k0 + lo) % n], m[(k0 + hi) % n]),
                len(A), len(B), v[A + B, 2].min(), v[A + B, 2].max()))
            # which way round: the triangles taken away held A's line forward or backward
            have = {(tri[k][x], tri[k][y]) for k in gone for x, y in ((0, 1), (1, 2), (2, 0))}
            votes = sum(((x, y) in have) - ((y, x) in have) for x, y in zip(A, A[1:])) - sum(((x, y) in have) - ((y, x) in have) for x, y in zip(B, B[1:]))
            if votes < 0:
                A, B = A[::-1], B[::-1]
            stay = np.ones(len(tri), bool)
            stay[gone] = False
            edges = {(t[x], t[y]) for t in tri[stay].tolist() for x, y in ((0, 1), (1, 2), (2, 0))}
            new = [(t, 0) for t in cap(A, v, edges)] + [(t, 1) for t in cap(B[::-1], v, edges)]       # A runs on, B comes back
            if not whole:
                new += [(t, 2) for t in ((A[0], A[-1], B[-1]), (A[0], B[-1], B[0])) if len(set(t)) == 3]
            tri, uv, nor = lay(v, tri, uv, nor, gone, new)
            W = apart(v, W, mine, tri, A, B, whole)
            break
    return dict(d, W=W, tri=tri, uv=uv, nor=nor)


def lay(v, tri, uv, nor, gone, new):
    """The triangles `gone` out, the `new` ones in: each with the picture of the one beside it, shaded as one skin with its cap."""
    keep = np.ones(len(tri), bool)
    keep[gone] = False
    old_t, old_u, old_n = tri[keep], uv[keep], nor[keep]
    edge = {}
    for k, t in enumerate(old_t):
        for x, y in ((0, 1), (1, 2), (2, 0)):
            edge[(t[x], t[y])] = k
    T = np.array([t for t, _ in new])
    side = np.array([s for _, s in new])
    F = np.cross(v[T[:, 1]] - v[T[:, 0]], v[T[:, 2]] - v[T[:, 0]])
    give = [next((edge[(t[y], t[x])] for x, y in ((0, 1), (1, 2), (2, 0)) if (t[y], t[x]) in edge), None) for t in T]
    mid = v[T].mean(1)
    has = [k for k, g in enumerate(give) if g is not None]
    for k in range(len(T)):
        if give[k] is None:
            give[k] = give[min(has, key=lambda q: (side[q] != side[k], np.linalg.norm(mid[q] - mid[k])))]
    N = np.zeros((len(T), 3, 3))
    for k, t in enumerate(T):
        for c in range(3):
            f = F[(side == side[k]) & (T == t[c]).any(1)].sum(0)
            f = f if np.linalg.norm(f) > 1e-9 else F[k]
            N[k, c] = f / max(np.linalg.norm(f), 1e-12)
    return np.concatenate((old_t, T)), np.concatenate((old_u, old_u[give])), np.concatenate((old_n, N))


def apart(v, W, mine, tri, A, B, whole):
    """Beside the cut (0 .. .35 m along the skin) a point lets go of the other side, less and less toward the fold at its end."""
    W = W.copy()
    ends = [] if whole else [A[0], A[-1], B[0], B[-1]]
    nb = collections.defaultdict(set)
    for t in tri:
        for x, y in ((0, 1), (1, 2), (2, 0)):
            nb[t[x]].add(t[y])
            nb[t[y]].add(t[x])
    limb = np.zeros(W.shape[1], bool)
    limb[mine] = True
    for line, own in ((A, limb), (B, ~limb)):
        dist = {p: 0.0 for p in line}
        todo = sorted(dist)
        while todo:                                        # how far along the skin, on this side only
            p = todo.pop(0)
            for q in nb[p]:
                x = dist[p] + np.linalg.norm(v[p] - v[q])
                if x < .35 and x < dist.get(q, 9) and (W[q, own].sum() > .5):
                    dist[q] = x
                    todo.append(q)
        for p, x in dist.items():
            k = 1 - (x / .35) ** 2 * (3 - 2 * x / .35)
            if ends:
                e = min(np.linalg.norm(v[p] - v[q]) for q in ends) / .30
                k *= min(1.0, e) ** 2 * (3 - 2 * min(1.0, e))
            w = W[p].copy()
            w[~own] *= 1 - k
            if w.sum() > 1e-6:
                W[p] = w / w.sum()
    return W


def pulls(d, moves):
    """Every bone's turn and shift (skin = turn @ point + shift) in every eighth frame of the moves."""
    h = d["rest"][:, :3, 3]
    G = np.concatenate([moves[c + "/G"][::8] for c in map(str, moves["clips"])])
    p = np.concatenate([moves[c + "/p"][::8] for c in map(str, moves["clips"])])
    return G, p - np.einsum("fbxy,by->fbx", G, h)


def sum_far(v, W, G, o, i, j):
    """How far apart the points i and j get, at most, over those frames."""
    q, back = np.unique(np.concatenate((i, j)), return_inverse=True)
    w, x, n, out = W[q], v[q], len(i), np.zeros(len(i))
    for g, s in zip(G, o):
        m = (w @ g.reshape(len(g), 9)).reshape(-1, 3, 3)
        at = (m @ x[:, :, None])[:, :, 0] + w @ s
        out = np.maximum(out, np.linalg.norm(at[back[:n]] - at[back[n:]], axis=1))
    return out


def worst(d, moves, say=print):
    G, o = pulls(d, moves)
    E = edges_of(d["tri"])
    m, r = sum_far(d["v"], d["W"], G, o, *E.T), np.linalg.norm(d["v"][E[:, 0]] - d["v"][E[:, 1]], axis=1)
    say("[orangutan] edges pulled out past .55 m: %d, past .8 m: %d, past 1.2 m: %d; the longest %.2f m" % (*(int(((m > x) & (m > 2 * r)).sum()) for x in (.55, .8, 1.2)), m.max()))
    return E, m, r


def sound(tri, say=print):
    n = collections.Counter((t[x], t[y]) for t in tri for x, y in ((0, 1), (1, 2), (2, 0)))
    say("[orangutan] %d triangles; edges with one side only: %d, used twice the same way: %d" % (len(tri), sum((y, x) not in n for x, y in n), sum(c > 1 for c in n.values())))


def main():
    look = "--look" in sys.argv
    if not os.path.exists(WHOLE):
        import shutil
        shutil.copyfile(K.SRC, WHOLE)
    K_run("skin", WHOLE, SKIN)
    d = dict(np.load(SKIN))
    names = [str(n) for n in d["names"]]
    i = {n: k for k, n in enumerate(names)}
    h = d["rest"][:, :3, 3]
    if np.linalg.norm(h[i["upperarm_r"]] * MIRROR - h[i["upperarm_l"]]) > .01:
        raise SystemExit("%s has its joints moved already: begin from the model of commit ee07377a" % WHOLE)
    d = fingers(take_after_left(joined(d)))
    if "--bones" not in sys.argv:
        moves = np.load(K.MOVES)
        c = str(moves["clips"][0])
        arm = np.linalg.norm(moves[c + "/p"][0, i["lowerarm_r"]] - moves[c + "/p"][0, i["upperarm_r"]])
        if abs(arm - np.linalg.norm(np.subtract(*JOINTS.values()))) > 1e-3:
            raise SystemExit("the moves are solved on other bones (the right upper arm %.3f m long): --bones first" % arm)
        worst(d, moves)
        sound(d["tri"])
        d = cut(d, moves)
        worst(d, moves)
        sound(d["tri"])
        d = ease(d, moves)
        worst(d, moves)
    np.savez(CUT, **d)
    if look:
        return
    K_run("sew", WHOLE, CUT, K.SRC)
    K.in_blender("dump", K.SRC, K.RIG)
    if "--lod" in sys.argv:
        K_run("light", K.SRC, LOD)


def K_run(*args):
    import subprocess
    r = subprocess.run([K.blender(), "-b", "--factory-startup", "--python", os.path.abspath(__file__), "--", *args], capture_output=True, text=True,
                       encoding="utf-8", errors="replace")
    print("\n".join(q for q in (r.stdout + r.stderr).splitlines() if "[orangutan]" in q or "Error" in q or "Traceback" in q or q.startswith("  File")))


# ------------------------------------------------------------------------------------------------ in Blender

def skin(src, out):
    arm, low = K.load(src)
    K.drop_actions(arm)
    me = low.data
    f = K.facts(arm, low)
    uv = np.zeros(len(me.loops) * 2)
    me.uv_layers[0].data.foreach_get("uv", uv)
    nor = np.array([tuple(c.vector) for c in me.corner_normals])
    f["tri"] = np.array([tuple(q.vertices) for q in me.polygons])
    np.savez(out, uv=uv.reshape(-1, 3, 2), nor=nor.reshape(-1, 3, 3), **f)
    print("[orangutan] skin read: %d points, %d triangles" % (len(me.vertices), len(me.polygons)))


def write(arm, low, out):
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
                             use_armature_deform_only=True, bake_anim=False, path_mode="STRIP")


def place(arm, names, heads):
    """The joints where they are wanted; a bone keeps its roll and its end, the one before it ends at the joint."""
    from mathutils import Vector
    moved = [(n, Vector(at)) for n, at in zip(names, heads) if (arm.data.bones[n].head_local - Vector(at)).length > 1e-4]
    if not moved:
        return
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for n, at in moved:
        b = arm.data.edit_bones[n]
        up, end = [(q, q.z_axis.copy()) for q in (b, b.parent)], b.tail.copy()
        b.use_connect = False
        b.head, b.tail, b.parent.tail = at, end, at
        for q, z in up:
            q.align_roll(z)
    bpy.ops.object.mode_set(mode="OBJECT")
    print("[orangutan] joints moved: " + ", ".join(n for n, _ in moved))


def sew(src, cut_, out):
    """The mesh of `src` with the triangles, pictures, normals and weights of the cut one, on its joints, written as the file the
    takes go into."""
    arm, low = K.load(src)
    K.drop_actions(arm)
    d = np.load(cut_)
    place(arm, [str(n) for n in d["names"]], d["rest"][:, :3, 3])
    old = low.data
    me = bpy.data.meshes.new(old.name + "_cut")
    me.from_pydata([tuple(q) for q in d["v"]], [], [tuple(int(x) for x in t) for t in d["tri"]])
    for m in old.materials:
        me.materials.append(m)
    me.uv_layers.new(name=old.uv_layers[0].name).data.foreach_set("uv", d["uv"].reshape(-1))
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    me.update()
    me.normals_split_custom_set([tuple(q) for q in d["nor"].reshape(-1, 3)])
    names, name = [str(n) for n in d["names"]], old.name
    low.data = me
    bpy.data.meshes.remove(old)
    me.name = name
    low.vertex_groups.clear()
    for b, n in enumerate(names):
        w = d["W"][:, b]
        at = np.nonzero(w > 1e-4)[0]
        if len(at):
            g = low.vertex_groups.new(name=n)
            for q in at:
                g.add([int(q)], float(w[q]), "REPLACE")
    write(arm, low, out)
    arm, low = K.load(out)
    got = K.facts(arm, low)
    print("[orangutan] skin written: %d points, %d triangles, the farthest point %.6f m, joint %.6f m, weight %.5f off" % (
        len(low.data.vertices), len(low.data.polygons), np.abs(got["v"] - d["v"]).max(),
        np.abs(got["rest"][:, :3, 3] - d["rest"][:, :3, 3]).max(), np.abs(got["W"] - d["W"]).max()))


def light(src, out, ratio=.6):
    """The light mesh as rm_animal_lod.py makes it (its ratio, its names), of this skin."""
    arm, low = K.load(src)
    K.drop_actions(arm)
    full = len(low.data.polygons)
    m = low.modifiers.new("half", "DECIMATE")
    m.decimate_type, m.ratio, m.use_collapse_triangulate = "COLLAPSE", ratio, True
    with bpy.context.temp_override(object=low, active_object=low, selected_objects=[low]):
        bpy.ops.object.modifier_move_to_index(modifier="half", index=0)
        bpy.ops.object.modifier_apply(modifier="half")
    low.name += "_half"
    low.data.name += "_half"
    write(arm, low, out)
    print("[orangutan] light mesh written: %d of %d triangles" % (len(low.data.polygons), full))


if __name__ == "__main__":
    if bpy is not None:
        q = sys.argv[sys.argv.index("--") + 1:]
        {"skin": skin, "sew": sew, "light": light}[q[0]](*q[1:])
    else:
        main()
