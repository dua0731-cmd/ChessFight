"""The shapes of all prepared pieces in one small file (pieces.npz), without their pictures: enough to lay the whole castle again (export.py ... models)
on a computer that has nothing but Blender.

    python3 pieces.py <folder of the pickles (prepare.py, devices.py, cliff.py)>          writes pieces.npz beside this file
"""

import json
import os
import pickle
import sys

import numpy as np
import soup as S
import wall as W

NAMES = ("wall", "tower", "gate", "ladder", "siege", "knight", "wheel", "planks", "roof", "rock", "bush")


def pack(have, path):
    points, order = [], []

    def soup(s):
        a = np.concatenate([s.P, s.N, s.UV], 2).reshape(-1, 8).astype(np.float32)
        v, i = np.unique(a, axis=0, return_inverse=True)
        points.append(v)
        order.append(i.reshape(-1).astype(np.uint16 if len(v) < 65536 else np.uint32))
        return {"soup": len(points) - 1}

    def told(x):
        if isinstance(x, S.Soup):
            return soup(x)
        if isinstance(x, W.Run):
            return {"run": [soup(x.s), [float(j) for j in x.joints], x.name, x.many]}
        if isinstance(x, dict):
            return {"dict": {k: told(v) for k, v in x.items() if k != "pics"}}
        if isinstance(x, (list, tuple)):
            return {"list" if isinstance(x, list) else "tuple": [told(v) for v in x]}
        if isinstance(x, np.ndarray):
            return {"array": x.tolist()}
        return float(x) if isinstance(x, (float, np.floating)) else int(x)

    text = json.dumps(told(have))
    np.savez_compressed(
        path, told=np.frombuffer(text.encode(), np.uint8), **{"p%d" % i: v for i, v in enumerate(points)}, **{"i%d" % i: v for i, v in enumerate(order)}
    )


def unpack(path):
    f = np.load(path)

    def soup(k):
        a = f["p%d" % k][f["i%d" % k].astype(np.int64)].reshape(-1, 3, 8)
        return S.Soup(a[:, :, :3].copy(), a[:, :, 3:6].copy(), a[:, :, 6:].copy())

    def made(x):
        if not isinstance(x, dict):
            return x
        ((kind, v),) = x.items()
        if kind == "soup":
            return soup(v)
        if kind == "run":
            return W.Run(soup(v[0]["soup"]), *v[1:])
        if kind == "dict":
            return {k: made(q) for k, q in v.items()}
        if kind == "array":
            return np.array(v, float)
        return [made(q) for q in v] if kind == "list" else tuple(made(q) for q in v)

    return made(json.loads(f["told"].tobytes().decode()))


if __name__ == "__main__":
    pieces = {n: pickle.load(open(os.path.join(sys.argv[1], n + ".pkl"), "rb")) for n in NAMES}
    import outfit

    pieces["lighter"] = outfit.lighter(pieces)
    pieces["wall"]["dark"] = W.shade(pieces["wall"]["pics"])
    to = os.path.join(os.path.dirname(os.path.abspath(__file__)), "pieces.npz")
    pack(pieces, to)
    print(round(os.path.getsize(to) / 1e6, 2), "MB")
