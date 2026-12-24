"""A generated piece as the 3D kit hands it over (a GLB): its triangles with the file's own normals, its colour picture and its normal picture.

Frame: x to the viewer's right, y up, z toward the viewer (glTF's own).
"""

import io
import json
import struct

import numpy as np
import where  # noqa: F401  (finds soup.py)
from PIL import Image

import soup as S

KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


class Piece:
    """soup: soup.Soup; base, normal: (h, w, 3) bytes (OpenGL, tangent space)"""

    def __init__(self, soup, base, normal):
        self.soup, self.base, self.normal = soup, base, normal

    def with_(self, soup):
        return Piece(soup, self.base, self.normal)

    def __len__(self):
        return len(self.soup)


def load(path):
    b = open(path, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20 : 20 + n])
    body = b[20 + n + 8 :]

    def view(k):
        v = j["bufferViews"][k]
        a = v.get("byteOffset", 0)
        return body[a : a + v["byteLength"]], v.get("byteStride")

    def array(k):
        a = j["accessors"][k]
        raw, stride = view(a["bufferView"])
        t, w = np.dtype(KIND[a["componentType"]]), WIDTH[a["type"]]
        at = a.get("byteOffset", 0)
        if stride and stride != t.itemsize * w:
            rows = np.frombuffer(raw, np.uint8)[at:]
            rows = np.lib.stride_tricks.as_strided(rows, (a["count"], t.itemsize * w), (stride, 1))
            return np.frombuffer(rows.tobytes(), t).reshape(-1, w)
        return np.frombuffer(raw, t, a["count"] * w, at).reshape(-1, w)

    def picture(ref):
        im = j["images"][j["textures"][ref["index"]]["source"]]
        return np.asarray(Image.open(io.BytesIO(view(im["bufferView"])[0])).convert("RGB"))

    P, N, UV = [], [], []
    for node in j["nodes"]:
        if "mesh" not in node:
            continue
        m = np.array(node.get("matrix", np.eye(4).T.ravel()), float).reshape(4, 4).T
        if "matrix" not in node:
            x, y, z, w = node.get("rotation", (0, 0, 0, 1))
            r = np.array(
                [
                    [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                    [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                    [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
                ]
            )
            m[:3, :3] = r * np.array(node.get("scale", (1, 1, 1)))
            m[:3, 3] = node.get("translation", (0, 0, 0))
        for prim in j["meshes"][node["mesh"]]["primitives"]:
            a = prim["attributes"]
            i = array(prim["indices"]).ravel().astype(np.int64)
            p = array(a["POSITION"]) @ m[:3, :3].T + m[:3, 3]
            nn = array(a["NORMAL"]) @ np.linalg.inv(m[:3, :3])
            nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-12)
            uv = array(a["TEXCOORD_0"]).astype(np.float32) * [1, -1] + [0, 1]  # v up
            P.append(p[i].reshape(-1, 3, 3))
            N.append(nn[i].reshape(-1, 3, 3))
            UV.append(uv[i].reshape(-1, 3, 2))
    mat = j["materials"][0]
    soup = S.Soup(np.concatenate(P).astype(np.float32), np.concatenate(N).astype(np.float32), np.concatenate(UV).astype(np.float32))
    return Piece(soup, picture(mat["pbrMetallicRoughness"]["baseColorTexture"]), picture(mat["normalTexture"]) if "normalTexture" in mat else None)
