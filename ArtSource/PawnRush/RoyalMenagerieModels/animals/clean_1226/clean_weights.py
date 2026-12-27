"""Four bones a point that move the skin as all of its bones would (R1121, 2026-12-26): cut off after the fourth, a finer skin
folds where one bone gives way to another. Every take is sampled; of a point's bones the four, and their shares, that keep it
nearest to where all of them put it are taken."""
import itertools
import bpy
import numpy as np


def smooth(M, co, ed, rounds, still):
    """Along the skin, a short edge weighing more (its triangles are uneven)."""
    L = np.linalg.norm(co[ed[:, 0]] - co[ed[:, 1]], axis=1)
    w = 1 / np.maximum(L, .3 * np.median(L))
    I, J, w = np.concatenate([ed[:, 0], ed[:, 1]]), np.concatenate([ed[:, 1], ed[:, 0]]), np.concatenate([w, w])
    d = np.maximum(np.bincount(I, w, minlength=len(M)), 1e-9)[:, None]
    for _ in range(rounds):
        G = np.stack([np.bincount(I, w * M[J, k], minlength=len(M)) for k in range(M.shape[1])], 1) / d
        M = np.where(still[:, None], M, .5 * M + .5 * G)
    return M


def clip_matrices(arm, actions, names, per):
    """(samples, bones, 4, 4): from the rest place to the posed one, in the world, over all the takes."""
    out, W = [], np.array(arm.matrix_world)
    ad = arm.animation_data or arm.animation_data_create()
    R = {n: np.linalg.inv(np.array(arm.data.bones[n].matrix_local)) for n in names if n in arm.data.bones}
    for a in actions:
        ad.action = a
        if a.slots:
            ad.action_slot = a.slots[0]
        for f in np.linspace(*a.frame_range, per):
            bpy.context.scene.frame_set(int(f))
            out.append([W @ np.array(arm.pose.bones[n].matrix) @ R[n] @ np.linalg.inv(W) if n in R else np.eye(4) for n in names])
    return np.array(out)


def fit4(W, co, M, ed, rounds=6, pull=.85, floor=.004):
    """W (points, bones, sums 1) with at most four bones a point. What is left over after four is made to run on from point to
    point (each is fitted again to its place plus most of its neighbours' error): a shared error does not show, a step does."""
    W = np.where(W < floor, 0, W)
    W /= W.sum(1, keepdims=True)
    out, many = W.copy(), np.nonzero((W > 0).sum(1) > 4)[0]
    at = {int(i): k for k, i in enumerate(many)}
    near = [[] for _ in many]
    for a, b in ed:
        if int(a) in at: near[at[int(a)]].append(at.get(int(b), -1))
        if int(b) in at: near[at[int(b)]].append(at.get(int(a), -1))
    data = []
    for i in many:
        b = np.argsort(-W[i])[:7]
        b = b[W[i, b] > 0]
        P = np.einsum("sbij,j->sbi", M[:, b, :3], np.append(co[i], 1.0)).transpose(1, 0, 2).reshape(len(b), -1)
        data.append((b, P, W[i, b] / W[i, b].sum() @ P, np.array(list(itertools.combinations(range(len(b)), 4)))))
    err = np.zeros((len(many) + 1, M.shape[0] * 3))             # the last row: a neighbour with four or fewer, no error
    for r in range(rounds):
        new = err.copy()
        for k, i in enumerate(many):
            b, P, t, C = data[k]
            goal = t + (pull * err[near[k]].mean(0) if r else 0)
            D = P - goal
            A = D @ D.T
            G = A[C[:, :, None], C[:, None, :]] + np.eye(4) * (np.trace(A) / len(b) * 1e-4 + 1e-9)
            x = np.linalg.solve(G, np.ones((len(C), 4, 1)))[..., 0]
            x /= x.sum(1, keepdims=True)
            for _ in range(3):                                  # none under 0: the most negative goes, the rest again
                bad = x.min(1) < -1e-9
                if not bad.any():
                    break
                q = np.nonzero(bad)[0]
                G[q, x[q].argmin(1), x[q].argmin(1)] += 1e9
                x[q] = np.linalg.solve(G[q], np.ones((len(q), 4, 1)))[..., 0]
                x[q] /= x[q].sum(1, keepdims=True)
            x = np.maximum(x, 0)
            x /= x.sum(1, keepdims=True)
            c = int(np.einsum("ci,cij,cj->c", x, A[C[:, :, None], C[:, None, :]], x).argmin())
            out[i] = 0
            out[i, b[C[c]]] = x[c]
            new[k] = x[c] @ P[C[c]] - t
        err = new
        step = [np.linalg.norm((err[k] - err[near[k]].mean(0)).reshape(-1, 3), axis=1).max() for k in range(len(many))]
        print("[clean] four bones, round %d: %d points, off by at most %.4f m, step to the neighbours 99%% %.4f, at most %.4f" % (
            r, len(many), np.linalg.norm(err.reshape(-1, 3), axis=1).max(), np.percentile(step, 99), max(step)))
    return out
