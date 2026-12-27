# a small reader of scan line .exr pictures (none, zips, zip; half or float) -> {channel: array (h, w)}
import struct, zlib, numpy as np
def read(path):
    d = open(path, 'rb').read(); assert struct.unpack('<I', d[:4])[0] == 20000630; at = 8; head = {}
    def text(at):
        e = d.index(b'\0', at); return d[at:e].decode(), e + 1
    while d[at] != 0:
        name, at = text(at); kind, at = text(at); n = struct.unpack('<i', d[at:at + 4])[0]; at += 4; head[name] = (kind, d[at:at + n]); at += n
    at += 1; ch = []; b = head['channels'][1]; k = 0
    while b[k] != 0:
        e = b.index(b'\0', k); nm = b[k:e].decode(); k = e + 1; t = struct.unpack('<i', b[k:k + 4])[0]; k += 16; ch.append((nm, t))
    x0, y0, x1, y1 = struct.unpack('<4i', head['dataWindow'][1]); w, h = x1 - x0 + 1, y1 - y0 + 1; comp = head['compression'][1][0]
    rows = {0: 1, 2: 1, 3: 16}.get(comp); 
    if rows is None: raise SystemExit('%s: packing %d is not read here' % (path, comp))
    n = (h + rows - 1) // rows; off = struct.unpack('<%dQ' % n, d[at:at + 8 * n]); size = {1: 2, 2: 4, 0: 4}; line = sum(size[t] for _, t in ch) * w
    out = {nm: np.zeros((h, w), 'f4') for nm, _ in ch}
    for o in off:
        y, m = struct.unpack('<2i', d[o:o + 8]); y -= y0; r = min(rows, h - y); raw = d[o + 8:o + 8 + m]
        if comp and m < line * r:
            q = np.frombuffer(zlib.decompress(raw), 'u1').astype('i4'); q = q.copy(); q[1:] -= 128; q = (np.cumsum(q) & 255).astype('u1'); half = (len(q) + 1) // 2; z = np.empty(len(q), 'u1'); z[0::2] = q[:half]; z[1::2] = q[half:]; raw = z.tobytes()
        p = 0
        for j in range(r):
            for nm, t in ch:
                out[nm][y + j] = np.frombuffer(raw, '<f2' if t == 1 else '<f4' if t == 2 else '<u4', w, p); p += w * size[t]
    return out
if __name__ == '__main__':
    import sys
    a = read(sys.argv[1]); print({k: (v.shape, float(v.mean()), float(v.max())) for k, v in a.items()})
