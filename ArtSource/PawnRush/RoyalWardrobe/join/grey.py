"""The wardrobe's grey box as the game's own builder makes it (dumped by the stand-in engine): objects, meshes, places.

Frame of what comes out: x east, y up, z = -north (toward whoever looks north), the pieces' own frame.
"""

import json
import struct

import numpy as np
from where import GREY

import soup as S


class Grey:
    def __init__(self, folder=GREY):
        self.objects = [json.loads(line) for line in open(folder + "/objects.jsonl", encoding="utf-8")]
        b = open(folder + "/meshes.bin", "rb").read()
        at = 0

        def take(fmt):
            nonlocal at
            v = struct.unpack_from("<" + fmt, b, at)
            at += struct.calcsize("<" + fmt)
            return v[0]

        def array(n, kind):
            nonlocal at
            a = np.frombuffer(b, kind, n, at)
            at += 4 * n
            return a

        self.meshes = []
        for _ in range(take("i")):
            n = take("i")
            name = b[at : at + n].decode()
            at += n
            V = array(3 * take("i"), "<f4").reshape(-1, 3)
            N = array(3 * take("i"), "<f4").reshape(-1, 3)
            T = [array(take("i"), "<i4").reshape(-1, 3) for _ in range(take("i"))]
            self.meshes.append((name, V, N, T))
        for o in self.objects:
            o["m"] = np.array(o["world"], float).reshape(3, 4)

    def triangles(self, o):
        """(P, N) of an object in the section's own frame (x east, y up, z north), and which of its triangles are of the second material"""
        name, V, N, T = self.meshes[o["mesh"]]
        m = o["m"]
        t = np.concatenate(T) if T else np.zeros((0, 3), int)
        deep = np.concatenate([np.full(len(x), i) for i, x in enumerate(T)]) if T else np.zeros(0, int)
        P = V[t] @ m[:, :3].T + m[:, 3]
        a = m[:, :3]
        n = N[t] @ np.linalg.inv(a + 1e-12 * np.eye(3))
        return P, n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-12), deep

    def soup(self, keep):
        """one soup of every object that keep(o) takes, and each triangle's grey: 0 the neutral one, 1 the deep one, 2 a cue"""
        P, N, K = [], [], []
        for o in self.objects:
            if o["mesh"] < 0 or not keep(o):
                continue
            p, n, deep = self.triangles(o)
            P.append(p)
            N.append(n)
            kind = 2 if "Cue" in o["mats"] else 1 if o["mats"] == "M_WardrobeDeep" else 0
            K.append(np.where(deep > 0, 1, kind))
        P, N = np.concatenate(P), np.concatenate(N)
        flip = np.array([1, 1, -1.0])
        return S.Soup((P * flip)[:, ::-1].astype("f4"), (N * flip)[:, ::-1].astype("f4"), np.zeros((len(P), 3, 2), "f4")), np.concatenate(K)


if __name__ == "__main__":
    import collections

    g = Grey()
    shown = [o for o in g.objects if o["mesh"] >= 0 and o["shown"]]
    n = sum(sum(len(t) for t in g.meshes[o["mesh"]][3]) for o in shown)
    print("objects", len(g.objects), "drawn", len(shown), "triangles", n, "solid", sum(o["solid"] for o in g.objects))
    c = collections.Counter()
    for o in shown:
        import re

        c[re.sub(r"[ -]*[0-9]+(-[0-9]+)?|\b[WESN]\b", "", o["path"].split("/")[0])] += 1
    print(c.most_common(80))
