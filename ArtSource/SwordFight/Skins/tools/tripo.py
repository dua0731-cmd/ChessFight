# Sword skins Set1: depth pictures of the Tripo models (<Piece>/<piece>_skin_tripo.glb), for shapes the sheets cannot give
# (the knight's horse head). numpy only. depth(P, S, r0, r1, c0, c1): distance of the front-most and back-most surface from
# the middle plane, in sheet pixels, on the front sheet's pixels.
import json, os, struct
import numpy as np
from sheet import HERE, FILES
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
def read(path):
    """triangles of every mesh node in Blender's axes"""
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); data = b[20 + n + 8:]; out = []
    def acc(i): a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; t = CT[a["componentType"]]; c = {"SCALAR": 1, "VEC3": 3}[a["type"]]; return np.frombuffer(data, t, a["count"] * c, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, c)
    def local(nd):
        if "matrix" in nd: return np.array(nd["matrix"], float).reshape(4, 4).T
        M = np.diag([*nd.get("scale", (1, 1, 1)), 1.0]); x, y, z, w = nd.get("rotation", (0, 0, 0, 1)); R = np.eye(4); R[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]; T = np.eye(4); T[:3, 3] = nd.get("translation", (0, 0, 0)); return T @ R @ M
    def walk(i, P):
        nd = j["nodes"][i]; M = P @ local(nd)
        if "mesh" in nd:
            for p in j["meshes"][nd["mesh"]]["primitives"]: v = acc(p["attributes"]["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; out.append((np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1), acc(p["indices"]).reshape(-1, 3).astype(np.int64)))
        for c in nd.get("children", []): walk(c, M)
    for r in j["scenes"][j.get("scene", 0)]["nodes"]: walk(r, np.eye(4))
    return out
def depth(P, S, r0, r1, c0, c1, fx=(1.0, 0.0), fr=(1.0, 0.0), n=7):
    """fx, fr: column = fx0 * x + fx1 (x in sheet pixels off the axis), row = fr0 * row + fr1"""
    f = np.full((r1 - r0, c1 - c0), np.inf); b = np.full_like(f, -np.inf); g = [(i / n, k / n) for i in range(n + 1) for k in range(n + 1 - i)]
    for V, T in read(os.path.join(HERE, P, FILES[P].replace("%s", "").rstrip("_") + "_tripo.glb")):
        X = fx[0] * V[:, 0] * S.sc + S.axis + fx[1]; R = fr[0] * (S.foot - V[:, 2] * S.sc) + fr[1]; Y = V[:, 1] * S.sc; t = T[(R[T].max(1) > r0) & (R[T].min(1) < r1)]
        for u, v in g:
            w = 1 - u - v; q = lambda a: a[t[:, 0]] * u + a[t[:, 1]] * v + a[t[:, 2]] * w; i, k, y = np.floor(q(R)).astype(int) - r0, np.floor(q(X)).astype(int) - c0, q(Y); o = (i >= 0) & (i < r1 - r0) & (k >= 0) & (k < c1 - c0); np.minimum.at(f, (i[o], k[o]), y[o]); np.maximum.at(b, (i[o], k[o]), y[o])
    return f, b
