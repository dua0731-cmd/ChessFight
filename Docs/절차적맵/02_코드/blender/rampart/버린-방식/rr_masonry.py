"""Masonry by rule: a castle wall laid stone by stone from the stones of one generated wall piece (2026-12-03).

Why this exists. The first walls repeated one generated 4 m bay (whole, then course by course). JY: "성벽이 여전히 너무
부자연스럽잖아... 끊겨 보이는것만 대충 홈을 맞춰서 지운다고 해결되는게 아니야. 니가 지금 적용하고 있는, 성벽을 만들기 위해
사용한 절차적 방식에 문제가 있다고", with five pictures: the Theodosian walls, a Korean fortress wall close up, the
Aurelian walls, a stylized wall section, Carcassonne. Repeating a module can only give a brick pattern, however well
its seams are hidden. What those walls have, and what the rules here must make:
  1. Every stone is its own: lengths and heights differ, courses differ in height (thicker low, thinner high), now
     and then one big stone takes two courses, and no joint stands over a joint.
  2. The wall is built in parts: a base of big stones standing proud, the face, a projecting band, then the parapet
     with its merlons.
  3. A long wall is broken by towers and buttresses (the level's towers do that here; buttresses are not built yet).
The UNIT is therefore the single stone. The stones are not modelled by code: they are cut out of the generated bay
along its own joints (face, bevels and half of each groove), so their forms and paint are the generator's. Rules decide
only which stone goes where and how big.

Frame of a wall face: s along the wall, z up, y depth (0 = the face plane, negative = proud of it, positive = inward).
"""
import math
import random

import bmesh
import bpy
import numpy as np
from mathutils import Vector


def say(*a):
    print('MASON', *a, flush=True)


def _peaks(vals, weights, lo, hi, step=0.01, floor=0.25, sep=0.3):
    if len(vals) == 0 or hi <= lo:
        return []
    hist, _ = np.histogram(vals, bins=np.arange(lo, hi + step, step), weights=weights)
    h = np.convolve(hist, np.ones(5) / 5.0, mode='same')
    top = float(h.max()) if len(h) else 0.0
    if top <= 0.0:
        return []
    idx = [i for i in range(1, len(h) - 1) if h[i] >= h[i - 1] and h[i] > h[i + 1] and h[i] > floor * top]
    idx.sort(key=lambda i: -h[i])
    kept = []
    for i in idx:
        if all(abs(i - j) * step >= sep for j in kept):
            kept.append(i)
    return sorted(lo + (i + 0.5) * step for i in kept)


def _cut(bm, co, no, keep_positive):
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    return bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=not keep_positive, clear_inner=keep_positive)


def _piece(src_me, xa, xb, z0, z1, y_ref, ymax=None, name='stone', cap_top=False):
    """The part of the bay inside a box, moved so that the box's lower left corner on the face plane is the origin."""
    bm = bmesh.new()
    bm.from_mesh(src_me)
    _cut(bm, (xa, 0, 0), (1, 0, 0), True)
    _cut(bm, (xb, 0, 0), (1, 0, 0), False)
    _cut(bm, (0, 0, z0), (0, 0, 1), True)
    r = _cut(bm, (0, 0, z1), (0, 0, 1), False)
    if cap_top:
        edges = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        if edges:
            bmesh.ops.edgeloop_fill(bm, edges=edges, mat_nr=1, use_smooth=False)
    if ymax is not None:
        _cut(bm, (0, ymax, 0), (0, 1, 0), False)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(-xa, -y_ref, -z0))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    n = len(bm.faces)
    bm.free()
    for m in src_me.materials:
        me.materials.append(m)
    return me, n


class Kit:
    """The stones of one generated wall bay: face stones (the body's), base stones (the plinth's), band stones (the
    parapet's band, whole in depth) and the merlon block."""

    def __init__(self, src, dims):
        me = src.data
        n = len(me.polygons)
        cen = np.empty(n * 3, dtype=np.float32)
        me.polygons.foreach_get('center', cen)
        cen = cen.reshape(-1, 3)
        nor = np.empty(n * 3, dtype=np.float32)
        me.polygons.foreach_get('normal', nor)
        nor = nor.reshape(-1, 3)
        area = np.empty(n, dtype=np.float32)
        me.polygons.foreach_get('area', area)
        co = np.empty(len(me.vertices) * 3, dtype=np.float32)
        me.vertices.foreach_get('co', co)
        co = co.reshape(-1, 3)
        w, dep, H = float(dims[0]), float(dims[1]), float(dims[2])
        front = -dep / 2
        zs = 0.02
        nb = int(H / zs) + 1
        zi = np.clip((co[:, 2] / zs).astype(int), 0, nb - 1)
        prof = np.full(nb, np.inf)
        np.minimum.at(prof, zi, co[:, 1])
        body_y = float(np.median(prof[int(0.3 * nb):int(0.6 * nb)]))
        thr = (front + body_y) / 2
        near = cen[:, 1] < body_y + 0.25
        bev = near & (np.abs(nor[:, 1]) > 0.2)
        proud = body_y - front > 0.03
        low = [i for i in range(int(0.3 * nb)) if prof[i] < thr] if proud else []
        high = [i for i in range(int(0.6 * nb), nb) if prof[i] < thr] if proud else []
        z_pl = (max(low) + 1) * zs if low else 0.1 * H
        z_par = min(high) * zs if high else 0.78 * H
        m = bev & (np.abs(nor[:, 2]) > 0.25)
        zj = _peaks(cen[m, 2], (area * np.abs(nor[:, 2]))[m], z_pl + 0.2, z_par - 0.2, sep=0.35)
        cuts = [z_pl] + zj + [z_par]
        med = float(np.median(np.diff(cuts)))
        fixed = [cuts[0]]
        for a, b in zip(cuts[:-1], cuts[1:]):
            k = max(1, int(round((b - a) / med)))
            fixed += [a + (b - a) * (i + 1) / k for i in range(k)]
        cuts = fixed
        up = (nor[:, 2] > 0.9) & (cen[:, 2] > z_par + 0.2) & (cen[:, 2] < H - 0.3)
        zw = _peaks(cen[up, 2], area[up], z_par + 0.2, H - 0.3, step=0.02, floor=0.99, sep=0.1)
        z_walk = zw[0] if zw else z_par + 0.5 * (H - z_par)

        def vj(z0, z1):
            mm = bev & (np.abs(nor[:, 0]) > 0.25) & (cen[:, 2] > z0 + 0.1) & (cen[:, 2] < z1 - 0.1)
            js = _peaks(cen[mm, 0], (area * np.abs(nor[:, 0]))[mm], -w / 2 + 0.15, w / 2 - 0.15, sep=0.3)
            return [-w / 2] + js + [w / 2]
        self.depth, self.body_in = dep, body_y - front           # body_in: how far the base and the band stand proud
        self.face, self.base, self.band, self.merlon = [], [], [], None
        for i, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):
            xs = vj(a, b)
            for k, (xa, xb) in enumerate(zip(xs[:-1], xs[1:])):
                if xb - xa < 0.35:
                    continue
                me_, nf = _piece(me, xa, xb, a, b, body_y, body_y + 0.10, 'ST_face_%d_%d' % (i, k))
                self.face.append(dict(mesh=me_, lx=xb - xa, lz=b - a, tris=nf))
        xs = vj(0.05, z_pl)
        for k, (xa, xb) in enumerate(zip(xs[:-1], xs[1:])):
            if xb - xa < 0.35:
                continue
            me_, nf = _piece(me, xa, xb, 0.0, z_pl, body_y, body_y + 0.10, 'ST_base_%d' % k)
            self.base.append(dict(mesh=me_, lx=xb - xa, lz=z_pl, tris=nf))
        xs = vj(z_par, z_walk)
        for k, (xa, xb) in enumerate(zip(xs[:-1], xs[1:])):
            if xb - xa < 0.35:
                continue
            me_, nf = _piece(me, xa, xb, z_par, z_walk - 0.012, body_y, body_y + 0.16, 'ST_band_%d' % k)
            self.band.append(dict(mesh=me_, lx=xb - xa, lz=z_walk - 0.012 - z_par, tris=nf))
        # The merlon: the tallest block on the band.
        tall = co[co[:, 2] > z_walk + 0.6 * (H - z_walk)]
        if len(tall):
            # Only the block itself: cut a little above the walk (the walk's surface is uneven and would leave flakes)
            # and inside the block's own depth.
            xa, xb = float(tall[:, 0].min()) - 0.02, float(tall[:, 0].max()) + 0.02
            ya, yb = float(tall[:, 1].min()) - 0.03, float(tall[:, 1].max()) + 0.03
            bm = bmesh.new()
            bm.from_mesh(me)
            _cut(bm, (xa, 0, 0), (1, 0, 0), True)
            _cut(bm, (xb, 0, 0), (1, 0, 0), False)
            _cut(bm, (0, ya, 0), (0, 1, 0), True)
            _cut(bm, (0, yb, 0), (0, 1, 0), False)
            _cut(bm, (0, 0, z_walk + 0.035), (0, 0, 1), True)
            bmesh.ops.translate(bm, verts=bm.verts, vec=(-xa, -body_y, -(z_walk + 0.035)))
            me_ = bpy.data.meshes.new('ST_merlon')
            bm.to_mesh(me_)
            nf = len(bm.faces)
            bm.free()
            for m_ in me.materials:
                me_.materials.append(m_)
            c2 = np.empty(len(me_.vertices) * 3, dtype=np.float32)
            me_.vertices.foreach_get('co', c2)
            c2 = c2.reshape(-1, 3)
            self.merlon = dict(mesh=me_, lx=xb - xa, lz=float(c2[:, 2].max()), y0=float(c2[:, 1].min()), y1=float(c2[:, 1].max()), tris=nf)
            say('merlon block: %.2f long, %.2f high, depth %.2f .. %.2f' % (xb - xa, self.merlon['lz'], self.merlon['y0'], self.merlon['y1']))
        self.mats = list(me.materials)
        say('kit: %d face stones (%s m long, %.2f m high), %d base stones (%.2f m high), %d band stones (%.2f m high), merlon %s' % (
            len(self.face), ' '.join('%.1f' % s['lx'] for s in self.face), med, len(self.base), z_pl, len(self.band), z_walk - z_par,
            ('%.2f x %.2f' % (self.merlon['lx'], self.merlon['lz'])) if self.merlon else 'none'))


# ------------------------------------------------------------------ the rules
def course_heights(total, mean, rng, low=1.22, high=0.80):
    """Heights of the courses of a wall face: thicker at the foot, thinner at the top, never two alike."""
    n = max(1, int(round(total / mean)))
    hs = [(low + (high - low) * (k / max(1, n - 1))) * rng.uniform(0.9, 1.1) for k in range(n)]
    f = total / sum(hs)
    return [h * f for h in hs]


def lay_course(stones, s_from, s_to, h, rng, below, reserved, tall_p=0.0, h_next=None, long_bias=1.0, min_bond=0.24):
    """One course from s_from to s_to. Returns (slots, joints, reserved for the course above).
    below: joints of the course below that this course must not repeat. reserved: [(a, b)] already taken by tall stones
    that started in the course below. A slot is (s0, s1, dz, stone index, mirror, flip) with dz = the slot's height."""
    slots, joints, up = [], [], []
    s = s_from - rng.uniform(0.1, 1.3)
    reserved = sorted(reserved)
    last = [-1, -1]
    below = np.array(sorted(below)) if len(below) else np.zeros(0)

    def clash(e):
        return len(below) > 0 and float(np.min(np.abs(below - e))) < min_bond
    mn = max(0.55, 0.85 * h)                                         # no stone narrower than this
    while s < s_to:
        inside = [r for r in reserved if r[0] - 1e-6 <= s < r[1] - 1e-6]
        if inside:
            s = inside[0][1]
            joints.append(s)
            continue
        nxt = min([r[0] for r in reserved if r[0] > s], default=None)
        if nxt is not None and nxt - s < mn and slots and abs(slots[-1][1] - s) < 1e-6:
            a, _, dz, k_, mi, fl = slots[-1]                         # too little room before the tall stone: the last stone grows
            slots[-1] = (a, nxt, dz, k_, mi, fl)
            joints[-1] = nxt
            s = nxt
            continue
        tall = tall_p > 0 and h_next is not None and rng.random() < tall_p
        best = None
        for _ in range(24):
            k = rng.randrange(len(stones))
            if k in last and len(stones) > 3:
                continue
            st = stones[k]
            hh = h + h_next if tall else h
            fz = hh / st['lz']
            if tall:
                length = hh * rng.uniform(0.72, 1.05)                # one big squarish stone
            else:
                length = max(mn, st['lx'] * fz * rng.uniform(0.80, 1.30) * long_bias)
            e = s + length
            if nxt is not None and e > nxt - mn:
                if tall:
                    continue
                e = nxt                                              # must end where the tall stone begins
            elif clash(e):
                moved = [e + d for d in (0.12, -0.12, 0.24, -0.24, 0.36, -0.36, 0.48) if not clash(e + d) and e + d - s >= mn
                         and (nxt is None or e + d <= nxt - mn)]
                if not moved:
                    continue
                e = moved[0]
            if tall and any(r[0] < e + 0.5 and s - 0.5 < r[1] for r in up):
                continue
            stretch = ((e - s) / st['lx']) / fz                      # how far the stone leaves its own proportions
            score = abs(math.log(max(stretch, 1e-3)))
            if best is None or score < best[0]:
                best = (score, e, k, tall, hh)
            if score < 0.25:
                break
        if best is None:                                             # nothing fits: a plain stone to the next joint
            e = min(nxt if nxt is not None else s + h * 1.5, s + h * 1.5)
            best = (9.9, e, rng.randrange(len(stones)), False, h)
        _, e, k, tall, hh = best
        slots.append((s, e, hh, k, rng.random() < 0.5, rng.random() < 0.5))
        if tall:
            up.append((s, e))
        joints.append(e)
        last = [last[1], k]
        s = e
    return slots, joints, up


def layout_face(kit, length, z0, total, rng, mean=None, tall_p=0.07, below=()):
    """All the slots of a wall face between z0 and z0 + total: [(s0, s1, z, dz, stone, mirror, flip)]."""
    mean = mean or float(np.mean([s['lz'] for s in kit.face]))
    hs = course_heights(total, mean, rng)
    out, below, reserved, z = [], list(below), [], z0
    for i, h in enumerate(hs):
        h_next = hs[i + 1] if i + 1 < len(hs) else None
        bias = 1.12 - 0.2 * i / max(1, len(hs) - 1)                  # longer stones low in the wall
        slots, joints, up = lay_course(kit.face, 0.0, length, h, rng, below, reserved, tall_p if h_next else 0.0, h_next, bias)
        out += [(a, b, z, dz, k, mi, fl) for (a, b, dz, k, mi, fl) in slots]
        sides = set()
        for a, b in up:
            sides.update((round(a, 4), round(b, 4)))
        below = [j for j in joints if round(j, 4) not in sides]      # a tall stone's own sides are not joints to avoid
        reserved = up
        z += h
    return out, hs


class Layer:
    """Collects placed stones into one mesh, each with its own tone."""

    def __init__(self, mats):
        self.bm = bmesh.new()
        self.tint = self.bm.loops.layers.float_color.new('tint')
        self.mats = mats
        self.count = 0

    def add(self, st, s0, y0, z0, lx, lz, mirror=False, flip=False, fy=1.0, tone=(1.0, 1.0, 1.0), turn=False):
        bm = self.bm
        nv, nf = len(bm.verts), len(bm.faces)
        bm.from_mesh(st['mesh'])
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        fx, fz = lx / st['lx'], lz / st['lz']
        ysum = st.get('y0', 0.0) + st.get('y1', 0.0)
        for v in bm.verts[nv:]:
            x = (st['lx'] - v.co.x) if mirror != turn else v.co.x
            z = (st['lz'] - v.co.z) if flip else v.co.z
            y = (ysum - v.co.y) if turn else v.co.y
            v.co = (s0 + x * fx, y0 + y * fy, z0 + z * fz)
        faces = bm.faces[nf:]
        if (int(mirror != turn) + int(flip) + int(turn)) % 2:        # an odd number of mirrorings turns the faces inside out
            bmesh.ops.reverse_faces(bm, faces=faces)
        col = (tone[0], tone[1], tone[2], 1.0)
        for f in faces:
            for loop in f.loops:
                loop[self.tint] = col
        self.count += 1

    def finish(self, name, col, length):
        bm = self.bm
        for x, positive in ((0.0, True), (length, False)):
            _cut(bm, (x, 0, 0), (1, 0, 0), positive)
        me = bpy.data.meshes.new(name)
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        for p in me.polygons:
            p.use_smooth = True
        ob = bpy.data.objects.new(name, me)
        col.objects.link(ob)
        return ob


def toned(mat):
    """A copy of the stones' material that multiplies its colour by each stone's own tone (the 'tint' attribute)."""
    m = mat.copy()
    m.name = mat.name + '_toned'
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bsdf or not bsdf.inputs['Base Color'].is_linked:
        return m
    src = bsdf.inputs['Base Color'].links[0].from_socket
    att = nt.nodes.new('ShaderNodeAttribute')
    att.attribute_name = 'tint'
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    nt.links.new(src, mix.inputs['A'])
    nt.links.new(att.outputs['Color'], mix.inputs['B'])
    nt.links.new(mix.outputs['Result'], bsdf.inputs['Base Color'])
    return m


def stone_tone(rng, spread=0.085, warm=0.03):
    """One stone's own tone: a step in value, a small lean warm or cool (JY's sheets: every block its own tone)."""
    v = 1.0 + rng.uniform(-spread, spread) + (rng.random() < 0.12) * rng.uniform(-0.07, 0.05)
    w_ = rng.uniform(-warm, warm)
    return (v * (1.0 + w_), v, v * (1.0 - 1.4 * w_))


def build_wall(kit, p, q, walk, col, name, seed=1, mortar=None, sill=0.9, merlon_h=1.0, merlon_l=2.4, pitch=4.0, par_t=1.5,
               base_h=0.95, thick=10.5, first=0.0, open_at=()):
    """A wall from p to q (its outer face line, x and y on the ground; the wall lies to the left of p -> q).
    walk: height of the wall walk. The parts, from the ground: base stones standing proud, the face in courses, the
    band (the parapet's sill, from the walk up), merlons every pitch."""
    rng = random.Random(seed)
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    mats = [toned(kit.mats[0])] + kit.mats[1:]
    L = Layer(mats)
    # 1. the base: one course of the bay's plinth stones, a little taller than they came
    s = -rng.uniform(0.1, 1.0)
    base_joints = []
    while s < length:
        st = rng.choice(kit.base)
        lx = st['lx'] * (base_h / st['lz']) * rng.uniform(0.95, 1.4)
        L.add(st, s, rng.uniform(-0.01, 0.01), 0.0, lx + 0.004, base_h, mirror=rng.random() < 0.5, tone=stone_tone(rng, 0.06))
        s += lx
        base_joints.append(s)
    # 2. the face, up to the band
    band_h = kit.band[0]['lz'] if kit.band else 0.0
    slots, hs = layout_face(kit, length, base_h, walk - band_h - base_h, rng, below=base_joints)
    for (a, b, z, dz, k, mi, fl) in slots:
        L.add(kit.face[k], a - 0.002, rng.uniform(-0.018, 0.012), z - 0.002, (b - a) + 0.004, dz + 0.004, mi, fl, tone=stone_tone(rng))
    # 3. the band: a course standing proud right under the walk (only its nose is kept: the wall's mass is behind it)
    s = -rng.uniform(0.1, 1.0)
    while s < length and kit.band:
        st = rng.choice(kit.band)
        lx = st['lx'] * rng.uniform(0.9, 1.35)
        L.add(st, s, 0.0, walk - band_h, lx + 0.004, band_h + 0.004, mirror=rng.random() < 0.5, tone=stone_tone(rng, 0.05))
        s += lx
    # 4. the parapet, from whole blocks (the bay's merlon block, each turned, stretched and toned its own way):
    #    a sill course that runs on, and on it two blocks side by side for every merlon. None where something arrives.
    n_merlon = 0
    if kit.merlon:
        st = kit.merlon
        fy = par_t / (st['y1'] - st['y0'])
        y_at = -(kit.body_in - 0.03) - st['y0'] * fy                 # the blocks' front, a hair behind the band's nose
        s = -rng.uniform(0.1, 1.0)
        while s < length:
            lx = st['lx'] * rng.uniform(0.85, 1.4)
            L.add(st, s - 0.03, y_at, walk - 0.035, lx + 0.06, sill + 0.035, mirror=rng.random() < 0.5, fy=fy, tone=stone_tone(rng, 0.06),
                  turn=rng.random() < 0.5)
            s += lx
        c = first
        while c < length + merlon_l:
            if not any(abs(c - o) < merlon_l * 0.5 + 0.4 for o in open_at):
                cut = rng.uniform(-0.18, 0.18)                       # where the merlon's two blocks meet
                for x0, lx in ((c - merlon_l / 2, merlon_l / 2 + cut), (c + cut, merlon_l / 2 - cut)):
                    L.add(st, x0 - 0.02, y_at, walk + sill - 0.03, lx + 0.04, merlon_h * rng.uniform(0.97, 1.03), mirror=rng.random() < 0.5, fy=fy,
                          tone=stone_tone(rng, 0.06), turn=rng.random() < 0.5)
                n_merlon += 1
            c += pitch
    ob = L.finish(name, col, length)
    ob.location = (p[0], p[1], 0.0)
    ob.rotation_euler = (0.0, 0.0, math.atan2(d.y, d.x))
    # 5. behind the stones: the wall's own mass. Its front shows in the joints as mortar, its top is the walk (plain for now).
    if mortar is not None:
        cb = bmesh.new()
        ys, y1 = 0.055, thick
        vs = [cb.verts.new((x, y, z)) for z in (walk, -0.5) for (x, y) in ((0.3, ys), (length - 0.3, ys), (length - 0.3, y1), (0.3, y1))]
        for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            cb.faces.new([vs[i] for i in f])
        cme = bpy.data.meshes.new(name + '_mass')
        cb.normal_update()
        cb.to_mesh(cme)
        cb.free()
        cme.materials.append(mortar)
        cob = bpy.data.objects.new(name + '_mass', cme)
        col.objects.link(cob)
        cob.location = ob.location
        cob.rotation_euler = ob.rotation_euler
    tris = sum(len(pl.vertices) - 2 for pl in ob.data.polygons)
    say('%-9s %5.1f m: %d courses (%s), %d stones, %d merlons, %d triangles' % (
        name, length, len(hs), ' '.join('%.2f' % h for h in hs), L.count, n_merlon, tris))
    return ob
