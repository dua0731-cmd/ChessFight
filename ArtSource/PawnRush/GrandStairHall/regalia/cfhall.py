"""The hall picture file (.cfhall, JY's look 3): read and written as look3/e_pack.py writes it and HallPictureImporter.cs reads it.

A file is b'CFH1', the length of its head, the head (JSON) and the blocks. Every chunk becomes one mesh; per corner: place, normal
(w: the piece's own number), colour (open, worn edge, spare, 255 when it has a place in the light picture), uv, place in the light
picture, light (rgb what comes from around, a the sun's share).
"""
import json
import struct
import zlib

import numpy as np


def read(path):
    with open(path, 'rb') as f:
        data = f.read()
    assert data[:4] == b'CFH1', path + ' is no hall picture (an LFS pointer? run: git lfs pull)'
    start = 8 + struct.unpack('<i', data[4:8])[0]
    head = json.loads(data[8:start])

    def block(b, kind, width):
        raw = zlib.decompress(data[start + b[0]:start + b[0] + b[1]], -15)
        assert len(raw) == b[2]
        planes = np.frombuffer(raw, np.uint8)
        if b[3] > 1:
            planes = planes.reshape(b[3], -1).T.copy().reshape(-1)
        return np.frombuffer(planes.tobytes(), kind).reshape(-1, width)

    chunks = []
    for c in head['chunks']:
        normal = block(c['nor'], '<i2', 4)
        index = np.cumsum(block(c['index'], '<i4', 1).ravel().astype(np.int64)).reshape(-1, 3)
        material = np.zeros(len(index), int)
        for k, s in enumerate(c['subs']):
            material[s['start'] // 3:(s['start'] + s['count']) // 3] = k
        chunks.append(dict(
            name=c['name'], materials=[s['mat'] for s in c['subs']], material=material, index=index,
            P=np.array(c['origin']) + block(c['pos'], '<i4', 3) * c['step'], N=normal[:, :3] / 32767., piece=normal[:, 3] / 32767.,
            colour=block(c['col'], 'u1', 4), uv=block(c['uv'], '<f2', 2).astype('f4'), place=block(c['luv'], '<u2', 2) / 65535.,
            light=block(c['light'], '<f2', 4).astype('f4')))
    return chunks


def write(path, chunks):
    """chunks: name, materials (names), material (per triangle), index (n, 3), P, N, piece (0..1), open, worn, light (n, 4), and for corners that have
    their light in the picture: pictured (1), place (n, 2) on it."""
    blocks, at = [], 0

    def put(a):
        nonlocal at
        b = np.ascontiguousarray(a)
        width = b.dtype.itemsize
        raw = b.reshape(-1).view(np.uint8).reshape(-1, width).T.tobytes()
        packed = zlib.compress(raw, 9)[2:-4]
        blocks.append(packed)
        place = [at, len(packed), len(raw), width]
        at += len(packed)
        return place

    short = lambda a: np.round(np.clip(a, -1, 1) * 32767).astype('<i2')
    byte = lambda a: np.round(np.clip(a, 0, 1) * 255).astype('u1')
    cells = []
    for c in chunks:
        order = np.argsort(c['material'], kind='stable')
        index, material = c['index'][order], c['material'][order]
        used, first = np.unique(index.ravel(), return_index=True)            # corners in the order the triangles ask for them
        used = used[np.argsort(first)]
        place = np.full(len(c['P']), -1)
        place[used] = np.arange(len(used))
        index = place[index].ravel()
        P, N = c['P'][used], c['N'][used]
        subs, start = [], 0
        for k in np.unique(material):
            n = int((material == k).sum()) * 3
            subs.append(dict(mat=c['materials'][k], start=start, count=n))
            start += n
        low = P.min(0)
        step = max(float(np.ptp(P, axis=0).max()), 1e-3) / 4194303
        n = len(used)
        cells.append(dict(
            name=c['name'], verts=n, tris=len(index) // 3, subs=subs, origin=[float(x) for x in low], step=step,
            min=[float(x) for x in P.min(0)], max=[float(x) for x in P.max(0)],
            pos=put(np.round((P - low) / step).astype('<i4')),
            nor=put(np.concatenate([short(N), short(c['piece'][used] * 2 - 1)[:, None]], 1)),
            col=put(np.stack([byte(c['open'][used]), byte(c['worn'][used]), np.zeros(n, 'u1'), byte(c['pictured'][used])], 1)),
            uv=put(np.zeros((n, 2), '<f2')), luv=put(np.round(np.clip(c['place'][used], 0, 1) * 65535).astype('<u2')),
            light=put(c['light'][used].astype('<f2')), index=put(np.diff(index, prepend=0).astype('<i4'))))
    head = json.dumps(dict(version=1, chunks=cells)).encode()
    with open(path, 'wb') as f:
        f.write(b'CFH1' + struct.pack('<i', len(head)) + head + b''.join(blocks))
    return at + len(head) + 8


def stood_in(material, T):
    """Which triangles (n, 3, 3) of a material of JY's hall the reception stands in for: the landing's plain wall and podium, the
    bare face of the dais's drum, and the landing's bare side to the round hall with the foot of the curving stair. The same rule as
    HallPictureImporter.StoodIn: keep them in step."""
    low, high = T.min(1), T.max(1)

    def inside(x0, x1, y0, y1, z0, z1):
        return ((low > [x0, y0, z0]) & (high < [x1, y1, z1])).all(1)

    if material in ('M3_Stone', 'M3_Gold', 'M3_GoldThin'):
        wall = inside(-6.9, 8.9, 7.98, 10.6, 56.8, 57.9)
        # the grand stair's newel stands in the podium's corner, and stays
        podium = inside(7.9, 14.15, 7.98, 9.8, 51.1, 57.9) & ((high[:, 0] > 8.62) | (high[:, 2] > 51.95))
        # the band under the edge of the landing's north side and of the stair's foot
        band = inside(-14.2, 14.2, 7.4, 8, 65.98, 66.2) | inside(3.8, 12.7, 7.5, 7.9, 65.7, 68.56)
        return wall | podium | band
    if material == 'M3_Under':
        from_hub = np.hypot(T[..., 0], T[..., 2] - 92)
        drum = (np.abs(from_hub - 8) < .06).all(1) & (high[:, 1] - low[:, 1] > .05) & (low[:, 1] > -5.1) & (high[:, 1] < 16)
        return drum | inside(-14.1, 14.1, -5.1, 8.05, 65.95, 66.05)
    if material == 'M3_StepMarble':
        return inside(3.95, 4.05, -5.1, 8.05, 63.4, 68.45) | inside(3.95, 15.6, -5.1, 8.05, 68.35, 68.43)
    return np.zeros(len(T), bool)
