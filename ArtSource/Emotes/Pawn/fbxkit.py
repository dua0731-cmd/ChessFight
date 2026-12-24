"""Reads a baked emote FBX, hands out its animated local transforms, writes changed ones back. Everything else in the
file (meshes, skin, bind pose, other curves) is written back as it was."""
import sys, collections
import numpy as np
import bpy
import addon_utils
for p in bpy.utils.script_paths():
    for d in ("addons_core", "addons"):
        if p + "/" + d not in sys.path:
            sys.path.append(p + "/" + d)
from io_scene_fbx import parse_fbx, encode_bin

ADD = {'B': 'add_bool', 'C': 'add_char', 'Z': 'add_int8', 'Y': 'add_int16', 'I': 'add_int32', 'L': 'add_int64',
       'F': 'add_float32', 'D': 'add_float64', 'R': 'add_bytes', 'S': 'add_string', 'i': 'add_int32_array',
       'l': 'add_int64_array', 'f': 'add_float32_array', 'd': 'add_float64_array', 'b': 'add_bool_array',
       'c': 'add_byte_array'}


def euler_to_mat(deg):
    """FBX XYZ order: Rz * Ry * Rx. deg (n, 3) -> (n, 3, 3)."""
    x, y, z = np.radians(deg).T
    cx, sx, cy, sy, cz, sz = np.cos(x), np.sin(x), np.cos(y), np.sin(y), np.cos(z), np.sin(z)
    return np.stack([np.stack([cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz], -1),
                     np.stack([cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz], -1),
                     np.stack([-sy, sx * cy, cx * cy], -1)], -2)


def mat_to_euler(m):
    """Inverse of euler_to_mat, each frame's angles the nearest ones to the frame before (no flips between keys)."""
    out = np.zeros((len(m), 3))
    prev = None
    for i, r in enumerate(m):
        cy = np.hypot(r[0, 0], r[1, 0])
        if cy > 1e-6:
            a = np.array([np.arctan2(r[2, 1], r[2, 2]), np.arctan2(-r[2, 0], cy), np.arctan2(r[1, 0], r[0, 0])])
        else:
            a = np.array([np.arctan2(-r[1, 2], r[1, 1]), np.arctan2(-r[2, 0], cy), 0.0])
        a = np.degrees(a)
        b = np.array([a[0] + 180, 180 - a[1], a[2] + 180])
        if prev is not None:
            a = a - 360 * np.round((a - prev) / 360)
            b = b - 360 * np.round((b - prev) / 360)
            if np.abs(b - prev).sum() < np.abs(a - prev).sum():
                a = b
        out[i] = prev = a
    return out


class Emote:
    def __init__(self, path):
        self.root, self.version = parse_fbx.parse(path)
        top = {x.id: x for x in self.root.elems if x}
        self.ids = ids = {o.props[0]: o for o in top[b'Objects'].elems if o}
        con = [c.props for c in top[b'Connections'].elems if c]
        self.name = {i: o.props[1].split(b'\0')[0].decode() for i, o in ids.items() if o.id == b'Model'}
        self.id = {n: i for i, n in self.name.items()}
        self.parent = {self.name[c[1]]: self.name.get(c[2]) for c in con if c[0] == b'OO' and c[1] in self.name
                       and (c[2] in self.name or c[2] == 0)}
        nodes = {c[1]: (c[2], c[3]) for c in con if c[0] == b'OP' and ids[c[1]].id == b'AnimationCurveNode'}
        self.curve = {}
        for c in con:
            if c[0] == b'OP' and ids[c[1]].id == b'AnimationCurve':
                m, prop = nodes[c[2]]
                self.curve[self.name[m], prop[4:5].decode(), "XYZ".index(c[3][-1:].decode())] = ids[c[1]]
        self.frames = len(self.values(next(iter(self.curve.values()))).props[0])
        self.local = {}
        for n in self.id:
            trs = []
            for kind, prop, base in (("T", b'Lcl Translation', 0.0), ("R", b'Lcl Rotation', 0.0), ("S", b'Lcl Scaling', 1.0)):
                still = [base] * 3
                for x in ids[self.id[n]].elems:
                    if x and x.id == b'Properties70':
                        for p in x.elems:
                            if p and p.props[0] == prop:
                                still = p.props[4:7]
                a = np.tile(np.array(still, float), (self.frames, 1))
                for k in range(3):
                    if (n, kind, k) in self.curve:
                        v = np.asarray(self.values(self.curve[n, kind, k]).props[0], float)
                        a[:, k] = v if len(v) == self.frames else v[0]
                trs.append(a)
            self.local[n] = trs

    @staticmethod
    def values(curve):
        return next(x for x in curve.elems if x and x.id == b'KeyValueFloat')

    def local_mat(self, n):
        t, r, s = self.local[n]
        m = np.tile(np.eye(4), (self.frames, 1, 1))
        m[:, :3, :3] = euler_to_mat(r) * s[:, None, :]
        m[:, :3, 3] = t
        return m

    def mat(self, n, below=None):
        """World matrices of node n (or in the space of its ancestor `below`)."""
        m = self.local_mat(n)
        p = self.parent.get(n)
        while p is not None and p != below:
            m = self.local_mat(p) @ m
            p = self.parent.get(p)
        return m

    def set_local(self, n, m):
        s = np.linalg.norm(m[:, :3, :3], axis=1)
        s = np.maximum(s, 1e-6)
        for kind, a in (("T", m[:, :3, 3]), ("R", mat_to_euler(m[:, :3, :3] / s[:, None, :])), ("S", s)):
            self.local[n]["TRS".index(kind)][:] = a
            for k in range(3):
                kv = self.values(self.curve[n, kind, k])
                kv.props[0] = a[:, k].astype(np.float32)

    def save(self, path):
        def conv(e):
            out = encode_bin.FBXElem(e.id)
            for t, d in zip(e.props_type, e.props):
                t = chr(t)
                if t in 'fdi' and isinstance(d, np.ndarray):
                    d = d.astype({'f': np.float32, 'd': np.float64, 'i': np.int32}[t])
                getattr(out, ADD[t])(d)
            out.elems = [conv(c) for c in e.elems if c]
            return out
        encode_bin.write(path, conv(self.root), self.version)
