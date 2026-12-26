"""rm_crab_fbx.py - read the crab's FBX and swap clips (or, since 12-26, the skin) in it, leaving every other byte of data
as it is (R1121, 12-22).

The crab's rig file (rm_anim_crab.blend) is not on every PC, and a file imported into Blender and exported again comes
back with its normals and weights a little moved. Nothing but the animation has to change when a clip is added or taken
out, so this works on the file's own tree: the clips are read from their curves, new ones are written beside them as
copies of an old clip's nodes with their own keys, and the rest (mesh, skin, bind pose, the other clips) is passed
through as it was read. It uses the reader and writer of Blender's own FBX add-on (pure Python, no Blender running):
their folder is found under Program Files, or given by the environment variable BLENDER_FBX_IO.

Plain Python with numpy. Frames are 30 to the second; a bone's matrix is in the rig's frame (front -Y, left +X, up +Z).
"""
import array
import glob
import importlib
import math
import os
import sys
import types

import numpy as np

FPS = 30
TICKS = 46186158000            # FBX time units to the second
FRAME = TICKS // FPS


def _addon():
    """The FBX add-on's own modules (parse_fbx, encode_bin), as a package of our own so nothing asks for bpy."""
    if "fbxio" in sys.modules: return
    spots = [os.environ.get("BLENDER_FBX_IO", "")]
    spots += sorted(glob.glob(r"C:\Program Files\Blender Foundation\Blender *\*\scripts\addons_core\io_scene_fbx"), reverse=True)
    for d in spots:
        if d and os.path.exists(os.path.join(d, "parse_fbx.py")):
            pkg = types.ModuleType("fbxio")
            pkg.__path__ = [d]
            sys.modules["fbxio"] = pkg
            return
    raise SystemExit("Blender's FBX add-on not found: set BLENDER_FBX_IO to its io_scene_fbx folder")


def name_of(elem):
    return elem.props[1].split(b"\x00")[0].decode()


# ------------------------------------------------------------------------------------------------- turns

def euler_matrix(r):
    """FBX's eulerXYZ (degrees) as a 3x3: x first, then y, then z."""
    x, y, z = np.radians(r)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    return np.array([[cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz],
                     [cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz],
                     [-sy, sx * cy, cx * cy]])


def matrix_euler(m, near):
    """The eulerXYZ (degrees) of a 3x3 nearest `near` (both ways of writing it, every whole turn)."""
    sy = max(-1.0, min(1.0, -m[2, 0]))
    y = math.asin(sy)
    if abs(sy) < 0.9999999:
        a = (math.atan2(m[2, 1], m[2, 2]), y, math.atan2(m[1, 0], m[0, 0]))
        b = (a[0] + math.pi, math.pi - y, a[2] + math.pi)
        ways = (a, b)
    else:                                                       # looking straight along y: only x and z together count
        ways = ((math.atan2(-m[1, 2], m[1, 1]), y, 0.0),)
    best = None
    for w in ways:
        d = np.degrees(w)
        d = d + 360.0 * np.round((np.asarray(near) - d) / 360.0)
        far = float(np.abs(d - near).sum())
        if best is None or far < best[0]: best = (far, d)
    return best[1]


# ------------------------------------------------------------------------------------------------- the file

class CrabFile:
    def __init__(self, path):
        _addon()
        self.parse = importlib.import_module("fbxio.parse_fbx")
        self.path = path
        self.root, self.version = self.parse.parse(path)
        self.top = {e.id: e for e in self.root.elems}
        self.objects = self.top[b"Objects"].elems
        self.links = self.top[b"Connections"].elems
        self.by_id = {e.props[0]: e for e in self.objects}
        self.down = {}                                          # parent id -> [(kind, child id, property)]
        for c in self.links:
            self.down.setdefault(c.props[2], []).append((c.props[0], c.props[1], c.props[3] if len(c.props) > 3 else None))
        self.models = {name_of(e): e for e in self.objects if e.id == b"Model"}
        self.model_name = {e.props[0]: n for n, e in self.models.items()}
        for n, e in self.models.items():
            for p in self._props(e):
                if p.props[0] in (b"PreRotation", b"PostRotation", b"RotationPivot", b"ScalingPivot", b"RotationOrder"):
                    raise SystemExit("%s carries %s: not read here" % (n, p.props[0]))
        self.parent = {}
        for n, e in self.models.items():
            for kind, child, _ in self.down.get(e.props[0], ()):
                if kind == b"OO" and child in self.model_name: self.parent[self.model_name[child]] = n
        self.bones = []                                         # parents before children
        todo = ["root"]
        while todo:
            b = todo.pop(0)
            self.bones.append(b)
            todo += sorted(k for k, p in self.parent.items() if p == b)
        pose = [e for e in self.objects if e.id == b"Pose"][0]
        self.bind = {}
        for node in pose.elems:
            if node.id != b"PoseNode": continue
            d = {c.id: c.props[0] for c in node.elems}
            if d[b"Node"] in self.model_name:
                self.bind[self.model_name[d[b"Node"]]] = np.array(d[b"Matrix"], dtype=float).reshape(4, 4).T
        rig = np.linalg.inv(self.bind["Crab_Rig"])
        self.rest = {b: rig @ self.bind[b] for b in self.bones}
        self.stacks = [e for e in self.objects if e.id == b"AnimationStack"]
        self.clips = [name_of(e) for e in self.stacks]
        self._curves = {}

    @staticmethod
    def _props(e):
        for c in e.elems:
            if c.id == b"Properties70": return c.elems
        return []

    def parts(self, clip):
        """The clip's own objects: (stack, layer, [curve node, ...])."""
        stack = self.stacks[self.clips.index(clip)]
        layer = self.by_id[self.down[stack.props[0]][0][1]]
        return stack, layer, [self.by_id[nid] for _, nid, _ in self.down[layer.props[0]]]

    def _targets(self):
        """curve node id -> (bone, 'T' or 'R')."""
        if not hasattr(self, "_node_at"):
            self._node_at = {}
            for c in self.links:
                if c.props[0] == b"OP" and c.props[2] in self.model_name and c.props[1] in self.by_id \
                        and self.by_id[c.props[1]].id == b"AnimationCurveNode":
                    self._node_at[c.props[1]] = (self.model_name[c.props[2]], "T" if c.props[3] == b"Lcl Translation" else "R")
        return self._node_at

    def curves(self, clip):
        """{bone: (T (n, 3) metres, R (n, 3) degrees)} of a clip, Crab_Rig's own left in under its name."""
        if clip in self._curves: return self._curves[clip]
        at = self._targets()
        out = {}
        for node in self.parts(clip)[2]:
            bone, what = at[node.props[0]]
            xyz = {}
            for _, cid, prop in self.down[node.props[0]]:
                e = {c.id: c for c in self.by_id[cid].elems}
                t = np.array(e[b"KeyTime"].props[0], dtype=np.int64)
                n = len(t)
                if not np.array_equal(t, np.arange(n) * np.int64(FRAME)) and np.abs(t - np.arange(n) * np.int64(FRAME)).max() > 2:
                    raise SystemExit("%s %s: keys off the frames" % (clip, bone))
                xyz[prop[-1:]] = np.array(e[b"KeyValueFloat"].props[0], dtype=float)
            out.setdefault(bone, {})[what] = np.stack([xyz[b"X"], xyz[b"Y"], xyz[b"Z"]], axis=1)
        self._curves[clip] = {b: (v["T"], v["R"]) for b, v in out.items()}
        return self._curves[clip]

    def frames(self, clip):
        return len(self.curves(clip)["root"][0])

    def local(self, clip, frame):
        """{bone: 4x4 in its parent} at a frame of a clip."""
        c, out = self.curves(clip), {}
        for b in self.bones:
            m = np.eye(4)
            m[:3, :3] = euler_matrix(c[b][1][frame])
            m[:3, 3] = c[b][0][frame]
            out[b] = m
        return out

    def world(self, local):
        """{bone: 4x4 in the rig's frame} from the local ones."""
        out = {}
        for b in self.bones:
            out[b] = local[b] if b == "root" else out[self.parent[b]] @ local[b]
        return out

    def skin(self, bone, least=0.6):
        """The mesh's vertices that hang on `bone` by at least `least` of their weight, (n, 3) in the bone's own frame."""
        mesh = [e for e in self.objects if e.id == b"Geometry"][0]
        v = np.array([c for c in mesh.elems if c.id == b"Vertices"][0].props[0], dtype=float).reshape(-1, 3)
        for e in self.objects:
            if e.id != b"Deformer" or e.props[2] != b"Cluster": continue
            if self.models[bone].props[0] not in [child for _, child, _ in self.down.get(e.props[0], ())]: continue
            c = {x.id: x.props[0] for x in e.elems if x.props}
            if b"Indexes" not in c: continue
            on = np.array(c[b"Indexes"])[np.array(c[b"Weights"], dtype=float) >= least]
            to = np.array(c[b"Transform"], dtype=float).reshape(4, 4).T
            return (np.c_[v[on], np.ones(len(on))] @ to.T)[:, :3]
        return np.zeros((0, 3))

    def rest_local(self):
        return {b: self.rest[b] if b == "root" else np.linalg.inv(self.rest[self.parent[b]]) @ self.rest[b] for b in self.bones}

    # --------------------------------------------------------------------------------------------- writing

    def _encoder(self):
        enc = importlib.import_module("fbxio.encode_bin")
        T = importlib.import_module("fbxio.data_types")
        add = {T.BOOL: "add_bool", T.CHAR: "add_char", T.INT8: "add_int8", T.INT16: "add_int16", T.INT32: "add_int32",
               T.INT64: "add_int64", T.FLOAT32: "add_float32", T.FLOAT64: "add_float64", T.BYTES: "add_bytes",
               T.STRING: "add_string", T.INT32_ARRAY: "add_int32_array", T.INT64_ARRAY: "add_int64_array",
               T.FLOAT32_ARRAY: "add_float32_array", T.FLOAT64_ARRAY: "add_float64_array", T.BOOL_ARRAY: "add_bool_array",
               T.BYTE_ARRAY: "add_byte_array"}

        def turn(e):
            out = enc.FBXElem(e.id)
            for p, t in zip(e.props, e.props_type):
                if isinstance(p, array.array):                  # the reader's type codes differ between systems
                    p = np.frombuffer(p.tobytes(), dtype={T.INT32_ARRAY: np.int32, T.INT64_ARRAY: np.int64, T.FLOAT32_ARRAY: np.float32,
                                                          T.FLOAT64_ARRAY: np.float64, T.BOOL_ARRAY: bool, T.BYTE_ARRAY: np.byte}[t])
                getattr(out, add[t])(p)
            for c in e.elems: out.elems.append(turn(c))
            return out
        return enc, turn

    def swap(self, path, drop, new, like):
        """Write the file at `path` without the clips in `drop` and with those of `new` ({name: {bone: (T, R)}}, one row a
        frame; a bone left out keeps `like`'s first frame), each built on the nodes of the clip `like`."""
        E = self.parse.FBXElem
        gone = set()
        for clip in drop:
            stack, layer, nodes = self.parts(clip)
            gone |= {stack.props[0], layer.props[0]}
            for n in nodes:
                gone.add(n.props[0])
                gone |= {c for _, c, _ in self.down[n.props[0]]}
        objects = [e for e in self.objects if e.props[0] not in gone]
        links = [c for c in self.links if c.props[1] not in gone and c.props[2] not in gone]
        takes = [e for e in self.top[b"Takes"].elems if not (e.id == b"Take" and e.props[0].decode() in drop)]
        used = {e.props[0] for e in objects}
        # ids: fixed by the clip's name, so a second run writes the same file
        import hashlib

        def fresh(text):
            k = 0
            while True:
                i = int.from_bytes(hashlib.sha256(("%s|%d" % (text, k)).encode()).digest()[:4], "little") & 0x3fffffff
                if i > 1000 and i not in used:
                    used.add(i)
                    return i
                k += 1

        def again(e, eid, name=None, elems=None):
            props = list(e.props)
            props[0] = eid
            if name is not None: props[1] = name.encode() + b"\x00\x01" + e.props[1].split(b"\x00\x01")[1]
            return E(e.id, props, e.props_type, e.elems if elems is None else elems)

        at = self._targets()
        stack0, layer0, nodes0 = self.parts(like)
        old = self.curves(like)
        for clip, tracks in new.items():
            n = len(next(iter(tracks.values()))[0])
            stop = (n - 1) * TICKS // FPS
            sid, lid = fresh(clip + "|stack"), fresh(clip + "|layer")
            props70 = [E(c.id, list(c.props), c.props_type,
                         [E(p.id, list(p.props[:-1]) + [stop], p.props_type, p.elems) for p in c.elems]) for c in stack0.elems]
            objects.append(again(stack0, sid, clip, props70))
            objects.append(again(layer0, lid, clip))
            links.append(E(b"C", [b"OO", lid, sid], bytearray(b"SLL"), []))
            times = array.array("q", [(k * TICKS) // FPS for k in range(n)])
            for node in nodes0:
                bone, what = at[node.props[0]]
                nid = fresh("%s|%s|%s" % (clip, bone, what))
                objects.append(again(node, nid))
                links.append(E(b"C", [b"OO", nid, lid], bytearray(b"SLL"), []))
                links.append(E(b"C", [b"OP", nid, self.models[bone].props[0], b"Lcl Translation" if what == "T" else b"Lcl Rotation"],
                               bytearray(b"SLLS"), []))
                got = tracks.get(bone)
                for _, cid, prop in self.down[node.props[0]]:
                    axis = b"XYZ".index(prop[-1:])
                    if got is None: v = np.full(n, old[bone][0 if what == "T" else 1][0, axis])
                    else: v = np.asarray(got[0 if what == "T" else 1])[:, axis]
                    curve = self.by_id[cid]
                    elems = []
                    for c in curve.elems:
                        if c.id == b"KeyTime": elems.append(E(c.id, [times], c.props_type, []))
                        elif c.id == b"KeyValueFloat": elems.append(E(c.id, [array.array("f", v.astype(np.float32).tolist())], c.props_type, []))
                        elif c.id == b"KeyAttrRefCount": elems.append(E(c.id, [array.array(c.props[0].typecode, [n])], c.props_type, []))
                        else: elems.append(c)
                    kid = fresh("%s|%s|%s|%d" % (clip, bone, what, axis))
                    objects.append(again(curve, kid, None, elems))
                    links.append(E(b"C", [b"OP", kid, nid, prop], bytearray(b"SLLS"), []))
            take0 = [e for e in self.top[b"Takes"].elems if e.id == b"Take" and e.props[0].decode() == like][0]
            takes.append(E(b"Take", [clip.encode()], take0.props_type,
                           [E(c.id, [(clip + ".tak").encode()] if c.id == b"FileName" else [0, stop], c.props_type, []) for c in take0.elems]))
        count = {}
        for e in objects: count[e.id] = count.get(e.id, 0) + 1
        rows = []
        for e in self.top[b"Definitions"].elems:
            if e.id == b"Count": rows.append(E(e.id, [len(objects) + 1], e.props_type, []))
            elif e.id == b"ObjectType" and e.props[0] in count:
                rows.append(E(e.id, e.props, e.props_type,
                              [E(c.id, [count[e.props[0]]], c.props_type, []) if c.id == b"Count" else c for c in e.elems]))
            else: rows.append(e)
        put = {b"Objects": objects, b"Connections": links, b"Takes": takes, b"Definitions": rows}
        tree = [E(e.id, e.props, e.props_type, put.get(e.id, e.elems)) for e in self.root.elems]
        enc, turn = self._encoder()
        out = enc.FBXElem(b"")
        for e in tree: out.elems.append(turn(e))
        enc.write(path, out, self.version)


    def reskin(self, path, v, f, m, w, n):
        """Write the file at `path` with another skin on the same bones: vertices v (rig's frame, metres), triangles f, a
        material slot for each (the file's own order), weights w ({bone: share} a vertex, 4 at most), a normal n for each
        vertex. Names, slots, bones, bind pose and clips stay as they are; a bone left without a vertex is refused, for
        Unity would drop it from the skin and the clips would miss it."""
        E = self.parse.FBXElem
        v, f, n = np.asarray(v, dtype=float), np.asarray(f, dtype=np.int32), np.asarray(n, dtype=float)
        shares = {}
        for i, x in enumerate(w):
            x = sorted(((k, b) for b, k in x.items() if k > 1e-4), reverse=True)[:4]
            total = sum(k for k, _ in x)
            for k, b in x: shares.setdefault(b, []).append((i, k / total))
        poly = f.copy()
        poly[:, 2] = ~poly[:, 2]
        flat, seen, edges = f.ravel(), set(), []
        for i in range(len(flat)):
            j = i + 1 if i % 3 < 2 else i - 2
            e = (min(flat[i], flat[j]), max(flat[i], flat[j]))
            if e not in seen:
                seen.add(e)
                edges.append(i)
        code = array.array("i").typecode
        put = {b"Vertices": array.array("d", v.ravel().tolist()), b"PolygonVertexIndex": array.array(code, poly.ravel().tolist()),
               b"Edges": array.array(code, edges), b"Normals": array.array("d", n.ravel().tolist()), b"NormalsIndex": array.array(code, flat.tolist()),
               b"Materials": array.array(code, np.asarray(m, dtype=np.int32).tolist()), b"Smoothing": array.array(code, [1] * len(f))}

        def changed(e):
            if e.id in put and len(e.props) == 1 and isinstance(e.props[0], array.array): return E(e.id, [put[e.id]], e.props_type, [])
            return E(e.id, e.props, e.props_type, [changed(c) for c in e.elems])
        bone_of = {}
        for e in self.objects:
            if e.id == b"Deformer" and e.props[2] == b"Cluster":
                bone_of[e.props[0]] = [self.model_name[c] for _, c, _ in self.down.get(e.props[0], ()) if c in self.model_name][0]
        lost = [b for e, b in bone_of.items() if b not in shares and any(c.id == b"Indexes" for c in self.by_id[e].elems)]
        if lost or set(shares) - set(bone_of.values()): raise SystemExit("bones and skin do not match: %s %s" % (lost, set(shares) - set(bone_of.values())))
        objects = []
        for e in self.objects:
            if e.id == b"Geometry": e = changed(e)
            elif e.props[0] in bone_of and bone_of[e.props[0]] in shares:
                s = shares[bone_of[e.props[0]]]
                new = {b"Indexes": array.array(code, [i for i, _ in s]), b"Weights": array.array("d", [k for _, k in s])}
                e = E(e.id, e.props, e.props_type, [E(c.id, [new[c.id]], c.props_type, []) if c.id in new else c for c in e.elems])
            objects.append(e)
        enc, turn = self._encoder()
        out = enc.FBXElem(b"")
        for e in self.root.elems: out.elems.append(turn(E(e.id, e.props, e.props_type, objects if e.id == b"Objects" else e.elems)))
        enc.write(path, out, self.version)


def same_data(a, b):
    """Whether two elements (as read) hold the same thing, the ids of the objects aside from the first property."""
    if a.id != b.id or bytes(a.props_type) != bytes(b.props_type) or len(a.elems) != len(b.elems): return False
    for x, y in zip(a.props, b.props):
        if isinstance(x, array.array):
            if x.tobytes() != y.tobytes(): return False
        elif x != y: return False
    return all(same_data(x, y) for x, y in zip(a.elems, b.elems))
