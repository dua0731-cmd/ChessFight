"""A generated model as a soup of triangles: load it, turn it, cut it at a plane, look at it from the front.

Frame of a piece: x to the viewer's right, y up, z toward the viewer (glTF's own; the game's z is the other way round).
"""

import numpy as np


class Soup:
    """P (n,3,3) corners, N (n,3,3) their normals, UV (n,3,2), v up"""

    def __init__(self, P, N, UV):
        self.P, self.N, self.UV = P, N, UV

    def __len__(self):
        return len(self.P)

    def pick(self, k):
        return Soup(self.P[k], self.N[k], self.UV[k])

    def box(self):
        return self.P.reshape(-1, 3).min(0), self.P.reshape(-1, 3).max(0)

    def moved(self, f):
        """f(points (m,3)) -> points (m,3); the normals follow the change of shape"""
        p = self.P.reshape(-1, 3).astype(np.float64)
        n = self.N.reshape(-1, 3).astype(np.float64)
        a = np.where(np.abs(n[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]])
        u = np.cross(n, a)
        u /= np.linalg.norm(u, axis=1, keepdims=True)
        w = np.cross(n, u)
        e = 2e-3 * float(np.ptp(p, axis=0).max())
        q = f(p)
        m = np.cross(f(p + e * u) - f(p - e * u), f(p + e * w) - f(p - e * w))
        m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-20)
        return Soup(q.reshape(-1, 3, 3).astype(np.float32), m.reshape(-1, 3, 3).astype(np.float32), self.UV)

    def mirrored(self):
        """left for right"""
        k = np.array([-1.0, 1, 1], np.float32)
        return Soup((self.P * k)[:, ::-1], (self.N * k)[:, ::-1], self.UV[:, ::-1])

    def cut(self, axis, at, side):
        """what lies above (side 1) or below (side -1) the plane axis = at; the cut stays open"""
        return self.clip((self.P[:, :, axis] - at) * side)

    def clip(self, d):
        """what lies where d (n,3), given at the corners and even between them, is not below 0; the cut stays open"""
        n = (d >= 0).sum(1)
        A = np.concatenate([self.P, self.N, self.UV], 2)
        out = [A[n == 3]]
        for count in (1, 2):
            k = np.where(n == count)[0]
            if not len(k):
                continue
            first = ((d[k] >= 0) == (count == 1)).argmax(1)  # the corner that is alone on its side
            r = (first[:, None] + np.arange(3)) % 3
            a, e = np.take_along_axis(A[k], r[:, :, None], 1), np.take_along_axis(d[k], r, 1)
            t1, t2 = e[:, 0] / (e[:, 0] - e[:, 1]), e[:, 0] / (e[:, 0] - e[:, 2])
            p1, p2 = a[:, 0] + (a[:, 1] - a[:, 0]) * t1[:, None], a[:, 0] + (a[:, 2] - a[:, 0]) * t2[:, None]
            if count == 1:
                out.append(np.stack([a[:, 0], p1, p2], 1))
            else:
                out += [np.stack([p1, a[:, 1], a[:, 2]], 1), np.stack([p1, a[:, 2], p2], 1)]
        A = np.concatenate(out)
        return Soup(A[:, :, :3].copy(), A[:, :, 3:6].copy(), A[:, :, 6:].copy())

    def slab(self, axis, lo, hi):
        return self.cut(axis, lo, 1).cut(axis, hi, -1)

    def __add__(self, o):
        return Soup(np.concatenate([self.P, o.P]), np.concatenate([self.N, o.N]), np.concatenate([self.UV, o.UV]))


def smooth_normals(P, crease=50.0):
    """a normal for every corner: the area-weighted mean of the faces round its point that turn away less than `crease` degrees"""
    key = np.round(P.reshape(-1, 3) / (np.ptp(P.reshape(-1, 3), axis=0).max() * 2e-6)).astype(np.int64)
    _, idx = np.unique(key, axis=0, return_inverse=True)
    idx = idx.reshape(-1)
    f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]).astype(np.float64)
    fn = f / np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-20)
    F = np.repeat(f, 3, 0)
    s = np.stack([np.bincount(idx, F[:, k]) for k in range(3)], 1)
    n = s / np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-20)
    n = n[idx].reshape(-1, 3, 3)
    sharp = (n * fn[:, None]).sum(2) < np.cos(np.radians(crease))
    n[sharp] = np.repeat(fn[:, None], 3, 1)[sharp]
    return n.astype(np.float32)


def settled(P, N, least=0.3, high=0.01):
    """the corners' normals as the game gets them: one that looks more than 72 degrees away from its own face (a flat piece stretched to a thick one, a light
    copy's odd corner) lays a smear of shade over it, so it takes the face's own. A strip with one normal on purpose keeps it"""
    f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    a = np.linalg.norm(f, axis=1)
    f = f / np.maximum(a, 1e-12)[:, None]
    n = N / np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
    long = np.stack([np.linalg.norm(P[:, i] - P[:, (i + 1) % 3], axis=1) for i in range(3)]).max(0)
    odd = ((n * f[:, None]).sum(2) < least) & (a / np.maximum(long, 1e-9) > high)[:, None] & (np.linalg.norm(n.mean(1), axis=1) < 0.98)[:, None]
    return np.where(odd[..., None], f[:, None], n).astype(np.float32)


def load(path):
    """(soup, {base, normal, orm}: pictures or None) of a GLB; one material"""
    import trimesh  # only here: whoever lays the prepared pieces (export.py under Blender) can do without

    sc = trimesh.load(path, process=False, force="scene")
    P, UV, mat = [], [], None
    for node in sc.graph.nodes_geometry:
        T, g = sc.graph[node]
        m = sc.geometry[g]
        v = trimesh.transform_points(m.vertices, T)
        P.append(v[m.faces])
        UV.append(m.visual.uv[m.faces])
        mat = mat or m.visual.material
    P, UV = np.concatenate(P).astype(np.float32), np.concatenate(UV).astype(np.float32)
    pic = {"base": mat.baseColorTexture, "normal": mat.normalTexture, "orm": mat.metallicRoughnessTexture}
    return Soup(P, smooth_normals(P), UV), pic


def turn(deg):
    a = np.radians(deg)
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def yaw_of(s):
    """how far (degrees, -45 .. 45) a box-like piece is turned out of its walls' directions"""
    f = np.cross(s.P[:, 1] - s.P[:, 0], s.P[:, 2] - s.P[:, 0])
    a = np.linalg.norm(f, axis=1)
    k = np.abs(f[:, 1]) < 0.15 * a
    z = np.sum(a[k] ** 0 * np.hypot(f[k, 0], f[k, 2]) * np.exp(4j * np.arctan2(f[k, 0], f[k, 2])))
    return np.degrees(np.angle(z)) / 4


def front(s, px, box=None):
    """the piece seen from the front: (depth (rows from the top, columns), x of the columns, y of the rows); -inf where there is nothing.
    Every triangle is sprinkled with points no farther apart than px."""
    lo, hi = box or s.box()
    w, h = int(np.ceil((hi[0] - lo[0]) / px)), int(np.ceil((hi[1] - lo[1]) / px))
    D = np.full(w * h, -np.inf)
    e = np.max(np.linalg.norm((s.P - s.P[:, [1, 2, 0]])[:, :, :2], axis=2), 1) / px
    level = np.ceil(np.log2(np.maximum(e, 1) * 1.3)).astype(int)
    for q in np.unique(level):
        n, P = 2 ** int(q), s.P[level == q]
        i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1))
        k = i + j <= n
        B = np.stack([1 - (i[k] + j[k]) / n, i[k] / n, j[k] / n], 1)
        step = max(1, 3_000_000 // len(P))
        for b in range(0, len(B), step):
            v = np.einsum("bk,tkc->btc", B[b : b + step], P).reshape(-1, 3)
            i_, j_ = ((v[:, 0] - lo[0]) / px).astype(int), ((hi[1] - v[:, 1]) / px).astype(int)
            t = (i_ >= 0) & (i_ < w) & (j_ >= 0) & (j_ < h)
            c, z = j_[t] * w + i_[t], v[t, 2]
            o = np.argsort(z, kind="stable")  # the nearest is written last
            E = np.full(w * h, -np.inf)
            E[c[o]] = z[o]
            np.maximum(D, E, out=D)
    return D.reshape(h, w), lo[0] + (np.arange(w) + 0.5) * px, hi[1] - (np.arange(h) + 0.5) * px
