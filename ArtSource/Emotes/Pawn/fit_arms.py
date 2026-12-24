# R1181: gives the pawn's five baked emotes arms of one fixed length, and keeps the mittens out of the body.
#
#   pip install bpy numpy        (Blender's own FBX reader and writer; no Blender window, no Mixamo clips needed)
#   python3 fit_arms.py <folder of exported PawnEmote_*.fbx> <out folder> March FistPump HopDance CoverEyes Tantrum
#
# Input: what export_unity.py wrote (the previews stretch the arms to wherever the clip's hand is, up to five times the
# standing length). The files before this step are in git: Assets/Resources/Emotes/Pawn at commit f34ce7a7. A file that
# went through this once is refused (dome's vertex count).
#
# Every frame: the shoulder slides a little round the collar toward where the hand wants to go, the mitten goes as far
# that way as the arm allows and is pushed out of the head and the body, and the elbow bends to fit. Where a short arm
# cannot do the gesture alone the body helps: the tantrum throws its chest at the floor, the cover-eyes bows its head.
# Only curves of the arms (and those of the spine and head for these two) change, and the shoulder ends of the arm tubes
# are rounded off (they were cut open). Timing, legs, props, eyes and the clip's length are as they were.
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from fbxkit import *
P = 'mixamorig:'
UP, FORE, CUFF = 0.075, 0.080, 0.063       # shoulder-elbow, elbow-wrist, wrist-middle of the mitten
REACH = (UP + FORE + CUFF) * 0.992
MIT, HEAD_R = 0.076, 0.200
AXIS = ['Hips', 'Spine', 'Spine1', 'Spine2', 'Head']
AXIS_Y = np.array([0.256, 0.327, 0.409, 0.503, 0.643])
PROFILE = np.array([[0.10, .270], [0.20, .272], [0.28, .235], [0.33, .200], [0.44, .146], [0.52, .148], [0.62, .150], [0.66, .150]])
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
smooth = lambda x: (lambda c: c * c * (3 - 2 * c))(np.clip(x, 0, 1))


def rot(axis, a):
    axis = unit(np.asarray(axis, float)); K = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def turn_to(a, b):
    """Smallest turn taking direction a onto b."""
    a, b = unit(a), unit(b); v = np.cross(a, b); s = np.linalg.norm(v); c = a @ b
    if s < 1e-8:
        return np.eye(3) if c > 0 else rot(np.cross(a, [0.3, 1, 0.2]), np.pi)
    return rot(v, np.arctan2(s, c))


def ease(x, n):
    """A short running mean, ends held."""
    if n < 1: return x
    k = np.hanning(2 * n + 3)[1:-1]; k /= k.sum()
    p = np.concatenate([np.repeat(x[:1], n, 0), x, np.repeat(x[-1:], n, 0)])
    return np.stack([np.tensordot(k, p[i:i + 2 * n + 1], 1) for i in range(len(x))])


class Body:
    """The posed body for one frame: a bent axis with a radius along it, and the head ball."""
    def __init__(self, mats, f):
        self.pts = np.array([mats[n][f, :3, 3] for n in AXIS])
        self.pts[0] = self.pts[1] - unit(self.pts[1] - self.pts[0]) * (AXIS_Y[1] - AXIS_Y[0])
        h = mats['Head'][f]; self.head = h[:3, :3] @ np.array([0, 0.155, -0.013]) + h[:3, 3]

    def depth(self, p, r):
        """How deep a ball of radius r at p is in the body, and the way out."""
        best = None
        for i in range(4):
            a, b = self.pts[i], self.pts[i + 1]; ab = b - a; L2 = ab @ ab
            u = (p - a) @ ab / L2
            u = np.clip(u, -9 if i == 0 else 0, 1)
            y = AXIS_Y[i] + u * (AXIS_Y[i + 1] - AXIS_Y[i]); q = p - (a + u * ab); d = np.linalg.norm(q)
            if y < 0.09: continue
            pen = np.interp(y, PROFILE[:, 0], PROFILE[:, 1]) + r - d
            if best is None or d < best[2]: best = (pen, unit(q), d)
        out = [best[:2]] if best else []
        q = p - self.head; out.append((HEAD_R + r - np.linalg.norm(q), unit(q)))
        return out


def tube_radius(e, bone):
    con = [c.props for x in e.root.elems if x and x.id == b'Connections' for c in x.elems if c]
    kid = lambda x, k: next((c for c in x.elems if c and c.id == k), None)
    cl = next(c[2] for c in con if c[0] == b'OO' and c[1] == e.id[bone] and e.ids.get(c[2]) and e.ids[c[2]].id == b'Deformer')
    skin = next(c[2] for c in con if c[0] == b'OO' and c[1] == cl); geo = e.ids[next(c[2] for c in con if c[0] == b'OO' and c[1] == skin)]
    V = np.asarray(kid(geo, b'Vertices').props[0], float).reshape(-1, 3)[np.sort(kid(e.ids[cl], b'Indexes').props[0])[:14]]
    return np.linalg.norm(V - V.mean(0), axis=1).max()


def dome(e, bone, sy):
    """Rounds off the shoulder end of an arm tube (it was an open or a flat cut end). sy = the tube's length scale."""
    con = [c.props for x in e.root.elems if x and x.id == b'Connections' for c in x.elems if c]
    kid = lambda x, k: next((c for c in x.elems if c and c.id == k), None)
    cl = next(c[2] for c in con if c[0] == b'OO' and c[1] == e.id[bone] and e.ids.get(c[2]) and e.ids[c[2]].id == b'Deformer')
    skin = next(c[2] for c in con if c[0] == b'OO' and c[1] == cl); geo = e.ids[next(c[2] for c in con if c[0] == b'OO' and c[1] == skin)]
    cl = e.ids[cl]; ix = np.asarray(kid(cl, b'Indexes').props[0]); wt = np.asarray(kid(cl, b'Weights').props[0])
    assert len(ix) == 28, (bone, len(ix))
    vs = kid(geo, b'Vertices'); V = np.asarray(vs.props[0], float).reshape(-1, 3); T = np.asarray(kid(cl, b'Transform').props[0], float).reshape(4, 4)
    ix_ = np.sort(ix); along = (np.c_[V[ix_], np.ones(28)] @ T)[:, 1]; ring = ix_[along < along.mean()]; far = ix_[along >= along.mean()]
    assert len(ring) == 14 and abs(along[along < along.mean()]).max() < 1e-3, along
    q = V[ring] - V[ring].mean(0); u = unit(q[0]); v = np.cross(unit(V[far].mean(0) - V[ring].mean(0)), u)
    ring = ring[np.argsort(np.arctan2(q @ v, q @ u))]
    c0, c1 = V[ring].mean(0), V[far].mean(0); y = unit(c1 - c0); out = V[ring] - c0; rad = np.linalg.norm(out, axis=1).mean()
    pv = kid(geo, b'PolygonVertexIndex'); base = len(V); extra = []; nrm = {}
    rows = [list(ring)]
    for i, v in enumerate(ring): nrm[v] = unit(out[i])
    for ph in np.radians([30, 60]):
        row = []
        for i in range(14):
            nrm[base + len(extra)] = unit(np.cos(ph) * unit(out[i]) - np.sin(ph) * y * sy); row.append(base + len(extra))
            extra.append(c0 + out[i] * np.cos(ph) - y * rad * np.sin(ph) / sy)
        rows.append(row)
    tip = base + len(extra); extra.append(c0 - y * rad / sy); nrm[tip] = -y
    faces = [[a[i], a[(i + 1) % 14], b[(i + 1) % 14], b[i]] for a, b in zip(rows, rows[1:]) for i in range(14)]
    faces += [[rows[-1][i], rows[-1][(i + 1) % 14], tip] for i in range(14)]
    P3 = np.vstack([V, extra]); f0 = faces[0]
    if np.cross(P3[f0[1]] - P3[f0[0]], P3[f0[2]] - P3[f0[0]]) @ nrm[f0[0]] < 0: faces = [f[::-1] for f in faces]
    loops = [v for f in faces for v in f]
    vs.props[0] = P3.reshape(-1)
    pv.props[0] = np.concatenate([np.asarray(pv.props[0], np.int32), np.array([v for f in faces for v in f[:-1] + [-f[-1] - 1]], np.int32)])
    N = kid(geo, b'LayerElementNormal'); assert kid(N, b'MappingInformationType').props[0] == b'ByPolygonVertex'
    add = np.array([nrm[v] for v in loops]); a = kid(N, b'Normals')
    if kid(N, b'NormalsIndex'):
        q = kid(N, b'NormalsIndex'); m = len(a.props[0]) // 3
        q.props[0] = np.concatenate([np.asarray(q.props[0], np.int32), np.arange(m, m + len(add), dtype=np.int32)])
    a.props[0] = np.concatenate([np.asarray(a.props[0], float), add.reshape(-1)])
    if kid(N, b'NormalsW'): q = kid(N, b'NormalsW'); q.props[0] = np.concatenate([np.asarray(q.props[0], float), np.ones(len(add))])
    U = kid(geo, b'LayerElementUV'); q = kid(U, b'UV'); m = len(q.props[0]) // 2
    q.props[0] = np.concatenate([np.asarray(q.props[0], float), [0.0625, 0.5]])
    q = kid(U, b'UVIndex'); q.props[0] = np.concatenate([np.asarray(q.props[0], np.int32), np.full(len(loops), m, np.int32)])
    for lay, arr in ((b'LayerElementSmoothing', b'Smoothing'), (b'LayerElementMaterial', b'Materials')):
        L = kid(geo, lay)
        if L and kid(L, b'MappingInformationType').props[0] == b'ByPolygon':
            q = kid(L, arr); old = np.asarray(q.props[0], np.int32)
            q.props[0] = np.concatenate([old, np.full(len(faces), 1 if arr == b'Smoothing' else 0, np.int32)])
        elif L and arr == b'Smoothing': raise SystemExit('smoothing by edge')
    K = kid(geo, b'LayerElementColor')
    if K:                                       # the same vertex colour as the tube it closes
        old = np.asarray(pv.props[0])[:-len(loops)]; at = int(np.where(np.where(old < 0, -old - 1, old) == ring[0])[0][0])
        assert kid(K, b'MappingInformationType').props[0] == b'ByPolygonVertex' and kid(K, b'ColorIndex')
        q = kid(K, b'ColorIndex'); q.props[0] = np.concatenate([np.asarray(q.props[0], np.int32), np.full(len(loops), q.props[0][at], np.int32)])
    known = {b'LayerElementNormal', b'LayerElementUV', b'LayerElementColor', b'LayerElementSmoothing', b'LayerElementMaterial'}
    assert not [x.id for x in geo.elems if x and x.id.startswith(b'LayerElement') and x.id not in known], [x.id for x in geo.elems if x]
    new = np.arange(base, base + len(extra), dtype=np.int32)
    kid(cl, b'Indexes').props[0] = np.concatenate([np.asarray(ix, np.int32), new]); kid(cl, b'Weights').props[0] = np.concatenate([np.asarray(wt, float), np.ones(len(new))])


def fit(src, dst, name):
    e = Emote(src); n = e.frames; top = 'Armature'
    M = lambda b: e.mat(b, top)
    names = {b: P + b for b in AXIS + ['Neck']}
    old = {b: M(P + b) for b in AXIS + ['Neck', 'LeftShoulder', 'RightShoulder']}
    # the elbow balls, handkerchief ... live beside or above the armature: go through world space
    world_of = {b: e.mat(b) for b in e.id if b.startswith(('Elbow', 'Biceps', 'Handkerchief'))}
    AW = e.mat(top); toarm = np.linalg.inv(AW)
    side = {}
    for s, sx in (('Left', 1.0), ('Right', -1.0)):
        tubes = (s + 'TubeUp', s + 'TubeFore') if s + 'TubeUp' in e.id else (P + s + 'Arm', P + s + 'ForeArm')
        d = dict(sx=sx, tubes=tubes, arm=M(P + s + 'Arm'), up=M(tubes[0]), fore=M(tubes[1]), hand=M(P + s + 'Hand'))
        E = (toarm @ world_of['Elbow' + s]); d['E'] = E[:, :3, 3]; bs = np.linalg.norm(world_of['Elbow' + s][:, :3, 0], axis=1)
        d['ball'] = np.median(bs[bs > 0.8 * bs.max()]); d['w'] = np.clip(bs / d['ball'], 0, 1)
        full = d['w'] > 0.98
        sc = np.concatenate([np.linalg.norm(d[k][full, :3, 1], axis=1) for k in ('up', 'fore')])
        H = d['hand'][:, :3, 3]; S = d['arm'][:, :3, 3]
        ln = np.concatenate([np.linalg.norm(d['E'] - S, axis=1)[full], np.linalg.norm(H - d['E'], axis=1)[full]])
        d['tube'] = np.polyfit(ln, sc, 1)           # tube scale for a length
        d['rad'] = np.median(np.linalg.norm(d['up'][full, :3, 0], axis=1))
        d['S'] = S; d['H'] = H; d['C'] = H + unit(d['hand'][:, :3, 1]) * CUFF
        d['w'] = np.ones(n)                          # the same arm from first frame to last: nothing grows or folds away
        if d['tubes'][0] != P + s + 'Arm':           # (the flat stub this one wore while standing stays hidden)
            m = e.local_mat(P + s + 'Arm'); m[:, :3, :3] = euler_to_mat(e.local[P + s + 'Arm'][1]) * 1e-4; e.set_local(P + s + 'Arm', m)
        d['tube_r'] = tube_radius(e, tubes[0]) * d['rad']
        side[s] = d
    # ---- what the body does to help the short arms
    lean = np.zeros(n); roll = np.zeros(n); nod = np.zeros(n)
    hips = old['Spine'][:, :3, 3]
    target = {s: side[s]['C'].copy() for s in side}
    if name == 'Tantrum':
        # fists that go for the floor: the pawn throws its chest down with them
        for f in range(62, 146):
            low = [(s, side[s]) for s in side if target[s][f, 1] < 0.33]
            if not low: continue
            for a in np.radians(np.arange(0, 56, 1.0)):
                R = rot([1, 0, 0], a)
                if all(np.linalg.norm(R @ (d['S'][f] - hips[f]) + hips[f] - np.array([target[s][f, 0], target[s][f, 1], hips[f, 2] + 0.33])) < REACH + 0.045 for s, d in low): break
            lean[f] = a
            if len(low) == 1: roll[f] = np.radians(9) * -low[0][1]['sx']
        lean = ease(lean, 2); roll = ease(roll, 2)
    cover = {s: np.zeros(n) for s in side}
    if name == 'CoverEyes':
        for s, d in side.items():
            h = old['Head']; loc = np.einsum('nji,nj->ni', h[:, :3, :3], d['C'] - h[:, :3, 3])
            eye = np.array([d['sx'] * 0.07, 0.10, 0.25])
            cover[s] = ease(smooth((0.24 - np.linalg.norm(loc - eye, axis=1)) / 0.09), 1)
        nod = np.radians(29) * np.maximum(cover['Left'], cover['Right'])
    if np.any(lean) or np.any(roll) or np.any(nod):
        half = {'Spine': 0.4, 'Spine1': 0.75, 'Spine2': 1.0}     # shared out up the back, so no one ring of it folds over the next
        was = {b: M(P + b)[:, :3, :3] for b in ('Spine', 'Spine1', 'Spine2', 'Head')}
        for b in ('Spine', 'Spine1', 'Spine2', 'Head'):
            par = np.linalg.inv(M(e.parent[P + b])); out = M(P + b)
            for f in range(n):
                if b == 'Head': R = rot([1, 0, 0], 0.1 * lean[f] + nod[f])
                else: R = rot([0, 0, 1], half[b] * roll[f]) @ rot([1, 0, 0], half[b] * lean[f])
                out[f, :3, :3] = R @ was[b][f]
            e.set_local(P + b, par @ out)
    new = {b: M(P + b) for b in AXIS + ['Neck', 'LeftShoulder', 'RightShoulder']}
    rep = {}
    for s, d in side.items():
        print(name, s, 'tube radius %.3f ball was %.3f' % (d['tube_r'], d['ball']))
        sx = d['sx']; carry = new['Spine2'] @ np.linalg.inv(old['Spine2'])
        S0 = np.einsum('nij,nj->ni', carry[:, :3, :3], d['S']) + carry[:, :3, 3]
        C = target[s].copy()
        if name != 'Tantrum': C = np.einsum('nij,nj->ni', carry[:, :3, :3], C) + carry[:, :3, 3]
        eye = np.array([sx * 0.074, 0.105, 0.262]); hd = new['Head']
        onface = np.einsum('nij,j->ni', hd[:, :3, :3], eye) + hd[:, :3, 3]
        C = C + (onface - C) * cover[s][:, None]
        if name == 'March':
            # marching, the old mittens were inside the skirt: the same swing, carried outside it
            cb = new['Spine2']; loc = np.einsum('nji,nj->ni', cb[:, :3, :3], C - S0)
            deep = np.array([max(p for p, _ in Body(new, f).depth(C[f], MIT)) for f in range(n)])
            on = ease(smooth((deep - 0.02) / 0.05), 2)
            z = loc[:, 2]; mid = (z[34:80].max() + z[34:80].min()) / 2; amp = max((z[34:80].max() - z[34:80].min()) / 2, 0.02)
            sw = np.clip((z - mid) / amp, -1, 1); march = smooth((np.arange(n) - 26) / 4) * (1 - smooth((np.arange(n) - 78) / 6))
            sw = ease(sw, 1) * march
            own = np.stack([np.full(n, sx * 0.13), -0.155 + 0.10 * sw ** 2 * (1 + 0.3 * (sw > 0)), 0.02 + 0.17 * sw], -1)
            C = C + (S0 + np.einsum('nij,nj->ni', cb[:, :3, :3], own) - C) * on[:, None]
        S = S0.copy(); ax = unit(new['Neck'][:, :3, 3] - new['Spine2'][:, :3, 3])
        fwd = new['Spine2'][:, :3, 2]; 
        amt = np.zeros(n); up = np.zeros(n)
        for f in range(n):
            c0 = new['Spine2'][f, :3, 3]; flat = lambda v: v - ax[f] * (v @ ax[f])
            a, b = flat(S0[f] - c0), flat(C[f] - c0)
            ang = np.arctan2(np.cross(a, b) @ ax[f], a @ b) * -sx      # + = toward the front
            far = np.clip((np.linalg.norm(C[f] - S0[f]) - 0.14) / 0.1, 0, 1)
            amt[f] = np.clip(ang * 0.65, np.radians(-15), np.radians(50 + 15 * cover[s][f])) * far
            up[f] = (0.02 + 0.03 * cover[s][f]) * np.clip(((C[f] - S0[f]) @ ax[f]) / 0.2, -0.4, 1) * far
        amt, up = ease(amt, 1), ease(up, 1)
        E = np.zeros((n, 3)); depth = np.zeros(n)
        raw = C.copy()
        for f in range(n):
            c0 = new['Spine2'][f, :3, 3]
            S[f] = rot(ax[f], -sx * amt[f]) @ (S0[f] - c0) + c0 + ax[f] * up[f]
            body = Body(new, f); c = C[f].copy()
            for it in range(60):
                v = c - S[f]; L = np.linalg.norm(v)
                if L > REACH: c = S[f] + v * REACH / L
                for pen, way in body.depth(c, MIT):
                    if pen > 0: c = c + way * pen * 0.8
                c[1] = max(c[1], 0.074)
            C[f] = c
        if name != 'Tantrum':        # eased in the chest's own space, so a spin does not drag the hands through the body
            cb = new['Spine2']; q = ease(np.einsum('nji,nj->ni', cb[:, :3, :3], C - cb[:, :3, 3]), 1)
            C = np.einsum('nij,nj->ni', cb[:, :3, :3], q) + cb[:, :3, 3]
        for f in range(n):
            body = Body(new, f); v = C[f] - S[f]; L = np.linalg.norm(v); C[f] = S[f] + v * min(1, REACH / L); L = min(L, REACH)
            depth[f] = max(p for p, _ in body.depth(C[f], MIT))
            b = FORE + CUFF; L = max(L, b - UP + 0.004); u = unit(v)
            x = (UP ** 2 - b ** 2 + L * L) / (2 * L); h = np.sqrt(max(UP ** 2 - x * x, 0))
            B = new['Spine2'][f, :3, :3]; pole = B @ np.array([sx, -0.45, -0.25]); pole = unit(pole - u * (pole @ u))
            E[f] = S[f] + u * x + pole * h; C[f] = S[f] + u * L
        fd = unit(C - E); H = E + fd * FORE
        w = d['w']
        rest = {k: np.linalg.inv(old['Spine2'][0]) @ d[k][0] for k in ('up', 'fore', 'hand')}
        def seg(kind, p0, dirn, scale):
            out = np.tile(np.eye(4), (n, 1, 1))
            for f in range(n):
                was = d[kind][f, :3, :3]; was = was / np.linalg.norm(was, axis=0)
                R = turn_to(was[:, 1], dirn[f]) @ was; pos = p0[f]; sc = np.array(scale)
                if w[f] < 1:
                    r = new['Spine2'][f] @ rest[kind]; rs = np.linalg.norm(r[:3, :3], axis=0); rr = r[:3, :3] / rs
                    T = R @ rr.T; ang = np.arccos(np.clip((np.trace(T) - 1) / 2, -1, 1))
                    axis = np.array([T[2, 1] - T[1, 2], T[0, 2] - T[2, 0], T[1, 0] - T[0, 1]])
                    R = (rot(axis, ang * w[f]) if ang > 1e-5 and np.linalg.norm(axis) > 1e-8 else np.eye(3)) @ rr
                    pos = r[:3, 3] + (pos - r[:3, 3]) * w[f]; sc = rs + (sc - rs) * w[f]
                out[f, :3, :3] = R * sc; out[f, :3, 3] = pos
            return out
        k, c = d['tube']; r = d['rad']
        res = {d['tubes'][0]: seg('up', S, unit(E - S), (r, k * UP, r)),
               d['tubes'][1]: seg('fore', E, fd, (r, k * FORE + c, r)),
               P + s + 'Hand': seg('hand', H, fd, (1, 1, 1))}
        inv = np.linalg.inv(new[s + 'Shoulder'])
        for b, m in res.items():
            assert e.parent[b] == P + s + 'Shoulder', (b, e.parent[b])
            e.set_local(b, inv @ m)
        def place(o, at, size):
            m = e.local_mat(o); par = e.parent[o]; pw = e.mat(par) if par else np.tile(np.eye(4), (n, 1, 1))
            q = np.einsum('nij,nj->ni', AW[:, :3, :3], at) + AW[:, :3, 3]
            m[:, :3, 3] = np.einsum('nij,nj->ni', np.linalg.inv(pw)[:, :3, :3], q - pw[:, :3, 3])
            m[:, :3, :3] = euler_to_mat(e.local[o][1]) * size[:, None, None]
            e.set_local(o, m)
        restE = res[d['tubes'][1]][:, :3, 3]
        place('Elbow' + s, restE, np.full(n, d['tube_r'] * 1.07))
        if 'Biceps' + s in e.id:
            bi = world_of['Biceps' + s]; size = np.linalg.norm(bi[:, :3, 0], axis=1)
            mid = S + (E - S) * 0.55; lift = unit(np.cross(np.cross(E - S, fd), E - S)); 
            place('Biceps' + s, mid + lift * (d['tube_r'] * 0.55), np.maximum(size * 0.9, 1e-4))
        if s == 'Right' and 'Handkerchief' in e.id:
            m = e.local_mat('Handkerchief')
            oldw = np.einsum('nij,nj->ni', AW[:, :3, :3], d['H']); neww = np.einsum('nij,nj->ni', AW[:, :3, :3], res[P + 'RightHand'][:, :3, 3])
            m[:, :3, 3] += neww - oldw; e.set_local('Handkerchief', m)
        full = w == 1
        a0 = np.linalg.norm(d['H'] - d['S'], axis=1); a1 = np.linalg.norm(res[P + s + 'Hand'][:, :3, 3] - res[d['tubes'][0]][:, :3, 3], axis=1)
        d0 = np.array([max(p for p, _ in Body(old, f).depth(d['C'][f], MIT)) for f in range(n)])
        rep[s] = (a0[0], a0.max(), a1.max(), d0.max(), depth[full].max() if full.any() else 0, (d0 > .02).sum(), (depth > .02).sum())
        step = np.linalg.norm(np.diff(res[P + s + 'Hand'][:, :3, 3], axis=0), axis=1); so = np.linalg.norm(np.diff(d['H'], axis=0), axis=1)
        print(f"{name} {s}: shoulder-wrist rest {a0[0]:.3f}  max {a0.max():.3f} -> {a1.max():.3f}; mitten deepest in body {d0.max():.3f} -> {depth.max():.3f} m, frames >2cm {(d0>.02).sum()} -> {(depth>.02).sum()}; biggest step {so.max():.3f}@{so.argmax()+1} -> {step.max():.3f}@{step.argmax()+1}")
    for s, d in side.items():
        dome(e, d['tubes'][0], d['tube'][0] * UP)
    e.save(dst)
    return rep


if __name__ == '__main__':
    src, dst = sys.argv[1:3]
    for nme in sys.argv[3:]:
        fit(f'{src}/PawnEmote_{nme}.fbx', f'{dst}/PawnEmote_{nme}.fbx', nme)
