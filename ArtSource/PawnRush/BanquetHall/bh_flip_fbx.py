"""Turns inside-out meshes of an FBX the right way out, in place (R1176).

The dishes turned with bh_kit.lathe from a profile that runs over the top first and back under the foot (the plates, the
trays, the platter) were written with their faces wound inward: Unity culls back faces, so a plate showed the inside of
its own underside, and the tablecloth's runner through its well. bh_kit.lathe turns such a mesh over itself now; this
mends the files already exported without running the whole export again (nothing else in them changes).

    python3 bh_flip_fbx.py <file.fbx> <model name start> [<name start> ...]

Every mesh whose model's name starts with one of the names: each polygon's corners in reverse order, with everything
kept per corner (normals, UVs, colours) in the same order, and the normals negated. Plain Python, no Blender.
"""
import struct
import sys
import zlib


def read(data):
    version = struct.unpack_from('<I', data, 23)[0]
    head, size = ('<QQQB', 25) if version >= 7500 else ('<IIIB', 13)

    def node(at):
        end, count, _, name_len = struct.unpack_from(head, data, at)
        if end == 0:
            return None, at + size
        at += size
        name = data[at:at + name_len]
        at += name_len
        props = []
        for _ in range(count):
            kind = data[at:at + 1]
            at += 1
            if kind in b'YCIFDL':
                fmt = {b'Y': '<h', b'C': '<B', b'I': '<i', b'F': '<f', b'D': '<d', b'L': '<q'}[kind]
                props.append((kind, struct.unpack_from(fmt, data, at)[0]))
                at += struct.calcsize(fmt)
            elif kind in b'fdlibc':
                n, packed, length = struct.unpack_from('<III', data, at)
                raw = data[at + 12:at + 12 + length]
                at += 12 + length
                raw = zlib.decompress(raw) if packed else raw
                fmt = {b'f': 'f', b'd': 'd', b'l': 'q', b'i': 'i', b'b': 'B', b'c': 'B'}[kind]
                props.append((kind, list(struct.unpack('<%d%s' % (n, fmt), raw)), packed))
            else:   # S, R
                n = struct.unpack_from('<I', data, at)[0]
                props.append((kind, data[at + 4:at + 4 + n]))
                at += 4 + n
        kids, closed = [], False
        while at < end:
            kid, at = node(at)
            if kid is None:
                closed = True
                break
            kids.append(kid)
        return [name, props, kids, closed], end

    at, nodes = 27, []
    while True:
        n, at = node(at)
        if n is None:
            break
        nodes.append(n)
    return version, nodes, data[at:]


def write(version, nodes, old_tail):
    head, size = ('<QQQB', 25) if version >= 7500 else ('<IIIB', 13)
    out = bytearray(b'Kaydara FBX Binary  \x00\x1a\x00' + struct.pack('<I', version))

    def node(n):
        name, props, kids, closed = n
        start = len(out)
        out.extend(b'\0' * size)
        out.extend(name)
        first = len(out)
        for p in props:
            kind = p[0]
            out.extend(kind)
            if kind in b'YCIFDL':
                out.extend(struct.pack({b'Y': '<h', b'C': '<B', b'I': '<i', b'F': '<f', b'D': '<d', b'L': '<q'}[kind], p[1]))
            elif kind in b'fdlibc':
                fmt = {b'f': 'f', b'd': 'd', b'l': 'q', b'i': 'i', b'b': 'B', b'c': 'B'}[kind]
                raw = struct.pack('<%d%s' % (len(p[1]), fmt), *p[1])
                raw = zlib.compress(raw, 1) if p[2] else raw
                out.extend(struct.pack('<III', len(p[1]), p[2], len(raw)))
                out.extend(raw)
            else:
                out.extend(struct.pack('<I', len(p[1])))
                out.extend(p[1])
        length = len(out) - first
        for k in kids:
            node(k)
        if closed:
            out.extend(b'\0' * size)
        struct.pack_into(head, out, start, len(out), len(props), length, len(name))

    for n in nodes:
        node(n)
    out.extend(b'\0' * size)
    # the footer: its id, padding to 16 bytes, the version, 120 zeroes, the end mark
    out.extend(old_tail[:16])
    out.extend(b'\0' * 4)
    pad = ((len(out) + 15) & ~15) - len(out)
    out.extend(b'\0' * (pad or 16))
    out.extend(struct.pack('<I', version))
    out.extend(b'\0' * 120)
    out.extend(old_tail[-16:])
    return bytes(out)


def child(n, name):
    return next((k for k in n[2] if k[0] == name), None)


def flip(geometry):
    index = child(geometry, b'PolygonVertexIndex')[1][0][1]
    order, start = [], 0        # order[new corner] = old corner
    for i, v in enumerate(index):
        if v < 0:
            order.extend(range(i, start - 1, -1))
            start = i + 1
    where = {old: new for new, old in enumerate(order)}
    ends = [i for i, v in enumerate(index) if v < 0]
    plain = [v if v >= 0 else ~v for v in index]
    turned = [plain[o] for o in order]
    first = 0
    nexts = {}
    for e in ends:
        for i in range(first, e + 1):
            nexts[i] = i + 1 if i < e else first
        turned[e] = ~turned[e]
        first = e + 1
    index[:] = turned
    edges = child(geometry, b'Edges')
    if edges is not None:       # an edge is named by the corner it starts at: now the one it ended at
        edges[1][0][1][:] = [where[nexts[c]] for c in edges[1][0][1]]
    for layer in geometry[2]:
        if not layer[0].startswith(b'LayerElement'):
            continue
        mapping = child(layer, b'MappingInformationType')
        per_corner = mapping is not None and mapping[1][0][1] == b'ByPolygonVertex'
        for k in layer[2]:
            if not k[1] or k[1][0][0] not in (b'd', b'i', b'f'):
                continue
            values = k[1][0][1]
            direct = child(layer, k[0] + b'Index') is None and child(layer, b'UVIndex') is None and child(layer, b'NormalsIndex') is None \
                and child(layer, b'ColorIndex') is None
            if per_corner and (k[0].endswith(b'Index') or direct) and len(values) % len(order) == 0:
                w = len(values) // len(order)
                values[:] = [values[o * w + j] for o in order for j in range(w)]
            if k[0] == b'Normals':
                values[:] = [-v for v in values]


def main(path, starts):
    data = open(path, 'rb').read()
    version, nodes, tail = read(data)
    objects = next(n for n in nodes if n[0] == b'Objects')
    links = next(n for n in nodes if n[0] == b'Connections')
    models = {n[1][0][1]: n[1][1][1].split(b'\0')[0].decode() for n in objects[2] if n[0] == b'Model'}
    shapes = {n[1][0][1]: n for n in objects[2] if n[0] == b'Geometry'}
    done = {}
    for c in links[2]:
        child_id, parent = c[1][1][1], c[1][2][1]
        if child_id in shapes and parent in models and any(models[parent].startswith(s) for s in starts):
            if child_id not in done:
                flip(shapes[child_id])
            done.setdefault(child_id, []).append(models[parent])
    open(path, 'wb').write(write(version, nodes, tail))
    print(path, 'turned over:', sorted(m for l in done.values() for m in l))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
