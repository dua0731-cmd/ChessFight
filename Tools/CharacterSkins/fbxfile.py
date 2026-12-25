"""A binary FBX file as a tree that can be changed in places and written back.

Only what is changed is encoded again: every other property keeps the very bytes it was read with, so an animation curve that
nobody touches comes out as it went in. Reads and writes the 32-bit layout (versions below 7500), which Blender exports.
Needs numpy only, so any Python runs it, Blender's own too.
"""
import struct
import zlib

import numpy as np

HEAD = b"Kaydara FBX Binary\x20\x20\x00\x1a\x00"
FOOT_ID = b"\xfa\xbc\xab\x09\xd0\xc8\xd4\x66\xb1\x76\xfb\x83\x1c\xf7\x26\x7e"
FOOT_MAGIC = b"\xf8\x5a\x8c\x6a\xde\xf5\xd9\x7e\xec\xe9\x0c\xe3\x75\x8f\x29\x0b"
CLOSE = b"\0" * 13
SCALAR = {b"Z": "<b", b"Y": "<h", b"C": "<?", b"B": "<?", b"I": "<i", b"F": "<f", b"D": "<d", b"L": "<q"}
ARRAY = {b"f": "<f4", b"d": "<f8", b"l": "<i8", b"i": "<i4", b"b": "|b1", b"c": "|u1"}


def encode(value):
    """A property's bytes: an array by its dtype, bytes and text as a string, np.int64 (ids, times) in 64 bits, any other whole
    number in 32, a fraction as a double."""
    if isinstance(value, np.ndarray):
        code = next(c for c, kind in ARRAY.items() if np.dtype(kind) == value.dtype)
        data = np.ascontiguousarray(value).tobytes()
        packed = zlib.compress(data, 1)
        small = len(packed) < len(data)
        return code + struct.pack("<III", value.size, small, len(packed if small else data)) + (packed if small else data)
    if isinstance(value, (bytes, str)):
        value = value.encode() if isinstance(value, str) else value
        return b"S" + struct.pack("<I", len(value)) + value
    if isinstance(value, np.int64):
        return b"L" + struct.pack("<q", value)
    if isinstance(value, bool):
        return b"C" + struct.pack("<?", value)
    if isinstance(value, int):
        return b"I" + struct.pack("<i", value)
    return b"D" + struct.pack("<d", value)


def decode(raw):
    code = raw[:1]
    if code in SCALAR:
        return struct.unpack(SCALAR[code], raw[1:])[0]
    if code in (b"S", b"R"):
        return raw[5:]
    count, packed, _ = struct.unpack("<III", raw[1:13])
    return np.frombuffer(zlib.decompress(raw[13:]) if packed else raw[13:], ARRAY[code], count).copy()


class Node:
    """One record: its name, its properties (kept as the raw bytes they are stored in) and its children."""

    def __init__(self, name, *props, children=()):
        self.name = name
        self.raw = [encode(p) for p in props]
        self.children = list(children)
        self.block = bool(self.children)   # closed by an empty record; an animation layer's is, although it has no children

    def __getitem__(self, i):
        return decode(self.raw[i])

    def __setitem__(self, i, value):
        self.raw[i] = encode(value)

    def all(self, name):
        return [c for c in self.children if c.name == name]

    def child(self, name):
        return next((c for c in self.children if c.name == name), None)

    def put(self, name, *values):
        """The child of that name holds just these values; made at the end if it is not there."""
        node = self.child(name)
        if node is None:
            self.children.append(node := Node(name))
            self.block = True
        node.raw = [encode(v) for v in values]
        return node

    def drop(self, name):
        self.children = [c for c in self.children if c.name != name]

    def same(self, other):
        """Byte for byte."""
        return (self.name == other.name and self.raw == other.raw and len(self.children) == len(other.children)
                and all(a.same(b) for a, b in zip(self.children, other.children)))

    def copy(self):
        other = Node(self.name)
        other.raw, other.block, other.children = list(self.raw), self.block, [c.copy() for c in self.children]
        return other

    # What the records of a scene's objects have: an id, a name and a class.
    @property
    def id(self):
        return self[0]

    @property
    def label(self):
        return self[1].split(b"\0")[0].decode()

    @property
    def kind(self):
        return self[2].decode()

    def setting(self, name):
        """The values of a line of its Properties70, None if it has no such line."""
        lines = self.child(b"Properties70")
        line = next((p for p in lines.children if p[0] == name), None) if lines else None
        return [decode(r) for r in line.raw[4:]] if line else None

    def set_setting(self, name, *values):
        """The line of that name holds these values; one is made for a place, a turn or a size that the object has not told."""
        lines = self.child(b"Properties70")
        line = next((p for p in lines.children if p[0] == name), None)
        if line is None:
            lines.children.append(line := Node(b"P", name, name, "", "A"))
        line.raw[4:] = [encode(float(v)) for v in values]


def read(path):
    """The file's top records under one nameless node, and its version."""
    data = open(path, "rb").read()
    if not data.startswith(HEAD):
        raise ValueError(f"{path} is not a binary FBX file")
    version, = struct.unpack_from("<I", data, len(HEAD))
    if version >= 7500:
        raise ValueError(f"{path}: version {version} has 64-bit records, which this does not read")

    def record(at):
        end, count, _, size = struct.unpack_from("<IIIB", data, at)
        if end == 0:
            return None, at + 13
        at += 13
        node = Node(data[at:at + size])
        at += size
        for _ in range(count):
            code = data[at:at + 1]
            if code in SCALAR:
                length = 1 + struct.calcsize(SCALAR[code])
            elif code in (b"S", b"R"):
                length = 5 + struct.unpack_from("<I", data, at + 1)[0]
            else:
                length = 13 + struct.unpack_from("<I", data, at + 9)[0]
            node.raw.append(data[at:at + length])
            at += length
        node.block = at < end
        while at < end:
            child, at = record(at)
            if child is not None:
                node.children.append(child)
        return node, end

    top, at = Node(b""), len(HEAD) + 4
    while True:
        node, at = record(at)
        if node is None:
            return top, version
        top.children.append(node)


def write(path, top, version):
    out = bytearray(HEAD + struct.pack("<I", version))

    def record(node):
        start = len(out)
        props = b"".join(node.raw)
        out.extend(struct.pack("<IIIB", 0, len(node.raw), len(props), len(node.name)) + node.name + props)
        for child in node.children:
            record(child)
        if node.children or node.block:
            out.extend(CLOSE)
        struct.pack_into("<I", out, start, len(out))

    for node in top.children:
        record(node)
    out.extend(CLOSE + FOOT_ID + b"\0" * 4)
    out.extend(b"\0" * (16 - len(out) % 16) + struct.pack("<I", version) + b"\0" * 120 + FOOT_MAGIC)
    with open(path, "wb") as f:
        f.write(out)


class Scene:
    """An FBX file's objects by id and by name, and what hangs on what."""

    def __init__(self, path):
        self.top, self.version = read(path)
        self.objects = self.top.child(b"Objects")
        self.links = self.top.child(b"Connections")
        self.by_id = {o.id: o for o in self.objects.children}
        self.sources, self.targets = {}, {}
        for c in self.links.children:
            self._note(c)

    def _note(self, c):
        part = c[3].decode() if len(c.raw) > 3 else None
        self.sources.setdefault(c[2], []).append((c[1], part))
        self.targets.setdefault(c[1], []).append((c[2], part))

    def write(self, path):
        write(path, self.top, self.version)

    def of(self, name, kind=None):
        return [o for o in self.objects.children if o.name == name and (kind is None or o.kind == kind)]

    def model(self, label):
        return next((o for o in self.of(b"Model") if o.label == label), None)

    def under(self, node, name=None):
        """What is connected to an object (its children), of one record name."""
        return [self.by_id[s] for s, _ in self.sources.get(node.id, []) if s in self.by_id and name in (None, self.by_id[s].name)]

    def over(self, node, name=None):
        """What an object is connected to (its parents)."""
        return [self.by_id[t] for t, _ in self.targets.get(node.id, []) if t in self.by_id and name in (None, self.by_id[t].name)]

    def add(self, node, after=None):
        """A new object, behind the last one of its kind, with an id of its own."""
        spare = max(self.by_id) + 1
        node[0] = np.int64(spare)
        same = [i for i, o in enumerate(self.objects.children) if o.name == node.name]
        self.objects.children.insert(same[-1] + 1 if same else len(self.objects.children), node)
        self.by_id[spare] = node
        self._count(node.name)
        return node

    def link(self, source, target, part=None):
        """Hangs one object on another (target None: on the scene), or on one of its properties."""
        ends = [np.int64(source.id), np.int64(target.id if target is not None else 0)]
        c = Node(b"C", "OP", *ends, part) if part else Node(b"C", "OO", *ends)
        self.links.children.append(c)
        self._note(c)

    def _count(self, name):
        """The header's count of the objects of a kind."""
        listing = self.top.child(b"Definitions")
        for kind in listing.all(b"ObjectType"):
            if kind[0] == name:
                kind.put(b"Count", len(self.of(name)))
        listing.put(b"Count", sum(k.child(b"Count")[0] for k in listing.all(b"ObjectType")))
