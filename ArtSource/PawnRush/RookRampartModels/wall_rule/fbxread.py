"""Binary FBX -> numpy (geometry, per-corner normals and UVs, material names, node transforms). Only what these files use."""

import math
import struct
import zlib

import numpy as np


def _read(path):
    b = open(path, "rb").read()
    ver = struct.unpack_from("<I", b, 23)[0]
    wide = ver >= 7500

    def node(o):
        if wide:
            end, n, _ = struct.unpack_from("<QQQ", b, o)
            o += 24
        else:
            end, n, _ = struct.unpack_from("<III", b, o)
            o += 12
        ln = b[o]
        name = b[o + 1 : o + 1 + ln].decode("ascii", "replace")
        o += 1 + ln
        if end == 0:
            return None, o
        props = []
        for _ in range(n):
            t = chr(b[o])
            o += 1
            if t == "Y":
                props.append(struct.unpack_from("<h", b, o)[0])
                o += 2
            elif t == "C":
                props.append(bool(b[o]))
                o += 1
            elif t == "I":
                props.append(struct.unpack_from("<i", b, o)[0])
                o += 4
            elif t == "F":
                props.append(struct.unpack_from("<f", b, o)[0])
                o += 4
            elif t == "D":
                props.append(struct.unpack_from("<d", b, o)[0])
                o += 8
            elif t == "L":
                props.append(struct.unpack_from("<q", b, o)[0])
                o += 8
            elif t in "fdlib":
                cnt, enc, clen = struct.unpack_from("<III", b, o)
                o += 12
                raw = b[o : o + clen]
                o += clen
                if enc:
                    raw = zlib.decompress(raw)
                props.append(np.frombuffer(raw, dtype={"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "i1"}[t], count=cnt))
            elif t in "SR":
                l = struct.unpack_from("<I", b, o)[0]
                o += 4
                s = b[o : o + l]
                o += l
                props.append(s.decode("utf8", "replace") if t == "S" else s)
            else:
                raise ValueError(t)
        kids = []
        while o < end:
            k, o = node(o)
            if k is None:
                break
            kids.append(k)
        return (name, props, kids), end

    out, o = [], 27
    while o < len(b) - 200:
        k, o = node(o)
        if k is None:
            break
        out.append(k)
    return out


def kid(n, name):
    for k in n[2]:
        if k[0] == name:
            return k
    return None


def _euler(r):
    x, y, z = (math.radians(v) for v in r)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    X = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Y = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Z = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return Z @ Y @ X


def load(path):
    """-> list of dicts(name, P (n,3) world, tri (m,3) into corners, cp (corner -> vertex), N (corner normals), UV (corner uv), mat (m,) , mats [names])"""
    top = {n[0]: n for n in _read(path)}
    objs = top["Objects"][2]
    geos, models, mats = {}, {}, {}
    for o in objs:
        if o[0] == "Geometry" and kid(o, "Vertices"):
            geos[o[1][0]] = o
        elif o[0] == "Model":
            models[o[1][0]] = o
        elif o[0] == "Material":
            mats[o[1][0]] = o[1][1].split("\x00")[0]
    links = [c[1] for c in top["Connections"][2] if c[1][0] == "OO"]
    parent = {}
    matof = {}
    for l in links:
        if l[1] in geos and l[2] in models:
            parent[l[1]] = l[2]
        elif l[1] in models:
            parent[l[1]] = l[2]
        elif l[1] in mats:
            matof.setdefault(l[2], []).append(mats[l[1]])

    def local(m):
        t, r, s, pre = (0, 0, 0), (0, 0, 0), (1, 1, 1), (0, 0, 0)
        p70 = kid(m, "Properties70")
        for p in (p70[2] if p70 else []):
            if p[1][0] == "Lcl Translation":
                t = p[1][4:7]
            elif p[1][0] == "Lcl Rotation":
                r = p[1][4:7]
            elif p[1][0] == "Lcl Scaling":
                s = p[1][4:7]
            elif p[1][0] == "PreRotation":
                pre = p[1][4:7]
        M = np.eye(4)
        M[:3, :3] = _euler(pre) @ _euler(r) @ np.diag(s)
        M[:3, 3] = t
        return M

    def world(i):
        M = np.eye(4)
        while i in models:
            M = local(models[i]) @ M
            i = parent.get(i, 0)
        return M

    res = []
    for gid, g in geos.items():
        V = np.array(kid(g, "Vertices")[1][0], float).reshape(-1, 3)
        idx = np.array(kid(g, "PolygonVertexIndex")[1][0])
        ends = np.nonzero(idx < 0)[0]
        cp = np.where(idx < 0, -idx - 1, idx)
        starts = np.concatenate([[0], ends[:-1] + 1])
        tri, tp = [], []
        for pi, (a, e) in enumerate(zip(starts, ends)):
            for k in range(a + 1, e):
                tri.append((a, k, k + 1))
                tp.append(pi)
        tri, tp = np.array(tri), np.array(tp)

        def layer(name, vals, ind, w):
            L = kid(g, name)
            if L is None:
                return None
            mapping, ref = kid(L, "MappingInformationType")[1][0], kid(L, "ReferenceInformationType")[1][0]
            v = np.array(kid(L, vals)[1][0], float).reshape(-1, w)
            ii = kid(L, ind)
            if ref == "IndexToDirect" and ii is not None:
                v = v[np.array(ii[1][0])]
            if mapping == "ByPolygonVertex":
                return v
            if mapping in ("ByVertice", "ByVertex"):
                return v[cp]
            return None

        N = layer("LayerElementNormal", "Normals", "NormalsIndex", 3)
        UV = layer("LayerElementUV", "UV", "UVIndex", 2)
        LM = kid(g, "LayerElementMaterial")
        mi = np.zeros(len(ends), int)
        if LM is not None:
            m = np.array(kid(LM, "Materials")[1][0])
            mi = m if len(m) == len(ends) else np.full(len(ends), m[0])
        M = world(parent.get(gid, 0))
        P = V @ M[:3, :3].T + M[:3, 3]
        if N is not None:
            N = N @ np.linalg.inv(M[:3, :3])
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        res.append(
            dict(
                name=models[parent[gid]][1][1].split("\x00")[0] if gid in parent else str(gid),
                P=P,
                tri=tri,
                cp=cp,
                N=N,
                UV=UV,
                mat=mi[tp],
                mats=matof.get(parent.get(gid), []),
            )
        )
    return res


if __name__ == "__main__":
    import sys

    for f in sys.argv[1:]:
        for o in load(f):
            print(
                f.split("/")[-1],
                o["name"],
                "verts",
                len(o["P"]),
                "tris",
                len(o["tri"]),
                "mats",
                o["mats"],
                "lo",
                o["P"].min(0).round(2),
                "hi",
                o["P"].max(0).round(2),
            )
