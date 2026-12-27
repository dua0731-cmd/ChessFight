"""Royal ice pond wall module (R1120, 2026-12-21): the one source of the pond's stone - the entry's walls and piers now,
the bank walls, the bridge and the ice house's ribs later - so every wall reads as the same rose ashlar of sheet IP_A01.
Zone scripts import it and ask the base chat for changes.

    import sys; sys.path.insert(0, r"<this folder>"); import ip_walls as w

Why (the user 12-21, the entry in Unity: "좋긴 한데 약간 텍스쳐 같은 느낌이 나 / 약간 텍스쳐만 붙여 놓은 느낌"): a flat face
with the IP_Stone tile on it reads as a picture of stones. Here every stone is its own rounded block (the clock tower's
ct_walls way): standing STAND proud of a dark joint bed (IP | mortar), its own small turn and depth, its front UV'd onto
one whole stone of the tile (stone_windows), so the tile's joints never cross a modelled stone and every joint is a real
groove with its own shadow.

A face is built in its own frame: x along the wall from p0 to p1, z up (Blender z), y = 0 the collider's face, the viewer
at -y (Frame). Stones stand at most 6 cm in front of the collider's face (PLAN.md).
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ip_kit as k   # noqa: E402
import bpy, bmesh   # noqa: E402
from mathutils import Matrix, Vector   # noqa: E402

COURSE = .75        # the IP_Stone tile's course (its joints at rows 0, 254, 508, 766 of 1024): one modelled course each
JOINT = .008        # the gap between two stones (A01: hairlines, the stones nearly touching)
STAND = .05         # how far a stone's face stands in front of the joint bed
BED = .0            # the joint bed's face (the collider's face)
BEV = .03           # the stones' round (12-21: .065 left a wide dark channel round every stone - "AI 티")
RECESS = .015       # the joint bed this far behind the stones' faces: a shallow lime joint, not a trench
# (12-21, the user: "처음 벽에서 아주 약간의 그 미세한 입체감을 원해 … 그 돌과돌 사이의 이음이 처음 벽이 나아") The
# first wall's joints were the ones painted in the IP_Stone tile. Tiled faces (tiled_face, tiled_pier) keep them: every
# stone is cut exactly at a painted joint, its faces take the wall's continuous metre UVs (so the painted joint and its
# shading stay as they were), they nearly touch (TJOINT) and only a small round (TBEV), a few mm of push and a tenth of a
# degree of turn give the faint relief.
TJOINT = .005       # (12-21 "여기서 아주 살짝만 입체감 넣고": 3 mm -> 5 mm, the round 1.2 -> 1.8 cm, push 3 -> 5 mm)
TBEV = .018
ROWS = (0.0, 254 * 3.0 / 1024, 508 * 3.0 / 1024, 766 * 3.0 / 1024, 3.0)   # the tile's course joints (v, metres)
_TJ = {}

SLOTS = ("stone", "mortar")
STONE, MORTAR = 0, 1

_WINDOWS = []


def stone_windows(margin=.08, least=.55):
    """The stones of the baked IP_Stone tile, as UV windows (u0, u1, v0, v1 in metres) inside their joints: each course
    (0.75 m) is read across for its dark vertical joints."""
    if _WINDOWS:
        return _WINDOWS
    import numpy as np
    im = bpy.data.images.load(os.path.join(k.LIB, "IP_Stone_Albedo.png"))
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    lum = a.reshape(h, w, 4)[..., :3].mean(2)
    px = 3.0 / w
    for c in range(4):
        r0, r1 = int((c * COURSE + .14) / px), int(((c + 1) * COURSE - .14) / px)
        col = lum[r0:r1].mean(0)
        sm = np.convolve(np.r_[col[-4:], col, col[:4]], np.ones(9) / 9, "valid")
        dark = sm < sm.mean() - 1.0 * sm.std()
        joints, run = [], []
        for x in range(w):
            if dark[x]:
                run.append(x)
            elif run:
                joints.append(run[int(np.argmin(sm[run]))])
                run = []
        if run:
            joints.append(run[int(np.argmin(sm[run]))])
        for j0, j1 in zip(joints, joints[1:]):
            if (j1 - j0) * px >= least + 2 * margin:
                _WINDOWS.append((j0 * px + margin, j1 * px - margin, c * COURSE + margin, (c + 1) * COURSE - margin))
    if not _WINDOWS:
        _WINDOWS.append((.2, .7, .1, .65))
    print("IP_STONES", len(_WINDOWS), [round(o[1] - o[0], 2) for o in _WINDOWS])
    return _WINDOWS


def frame(p0, p1, z=0.0):
    """Local x along p0 -> p1 (Blender xy, at height z), z up, +y into the wall (to the run's left): the viewer stands
    on the run's right-hand side (local -y)."""
    p0, p1 = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    d = (p1 - p0).normalized()
    into = Vector((-d.y, d.x, 0.0))          # local +y: to the run's left (into the wall)
    m = Matrix.Identity(4)
    m.col[0][:3] = d
    m.col[1][:3] = into
    m.col[2][:3] = (0.0, 0.0, 1.0)
    m.col[3][:3] = p0
    return m


class Stones:
    """Rounded stone blocks gathered into one mesh (one object a face or a part); a bevel modifier rounds them."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def block(self, m, x0, x1, z0, z1, yf, yb, rng, win=None, tilt=.35, push=.008, mat=STONE, back=True, uvw=None):
        """A block in frame m: x0..x1 along, z0..z1 up, yf (front, toward the viewer) .. yb (back). Its front shows the
        tile's stone `win` (a random one when None); a small turn (degrees) and a push in depth set it by hand."""
        bm, uv = self.bm, self.uv
        if win is None:
            win = rng.choice(stone_windows())
        flip = rng.random() < .5
        c = Vector(((x0 + x1) * .5, (yf + yb) * .5, (z0 + z1) * .5))
        r = (Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "X") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "Y") @
             Matrix.Rotation(math.radians(rng.uniform(-tilt, tilt)), 3, "Z"))
        dy = rng.uniform(-push, push)
        corner = {}
        for i, x in enumerate((x0, x1)):
            for j, y in enumerate((yf, yb)):
                for l, z in enumerate((z0, z1)):
                    p = c + r @ (Vector((x, y, z)) - c) + Vector((0, dy, 0))
                    corner[i, j, l] = bm.verts.new(m @ p)
        u0, u1, v0, v1 = win
        if flip:
            u0, u1 = u1, u0
        du, dv = (u1 - u0), (v1 - v0)
        deep = min(.12, (yb - yf))

        def uvs(f, pts):
            for lp, (s, t) in zip(f.loops, pts):
                lp[uv].uv = (u0 + s * du, v0 + t * dv)
        quads = [
            # front (-y): s along x, t up
            (((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), [(0, 0), (1, 0), (1, 1), (0, 1)]),
            # top (+z): s along x, t a thin strip at the stone's top edge
            (((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)), [(0, 1), (1, 1), (1, 1 - deep / COURSE), (0, 1 - deep / COURSE)]),
            # bottom (-z)
            (((0, 1, 0), (1, 1, 0), (1, 0, 0), (0, 0, 0)), [(0, deep / COURSE), (1, deep / COURSE), (1, 0), (0, 0)]),
            # ends (-x, +x)
            (((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), [(deep / 1.2, 0), (0, 0), (0, 1), (deep / 1.2, 1)]),
            (((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)), [(1, 0), (1 - deep / 1.2, 0), (1 - deep / 1.2, 1), (1, 1)]),
        ]
        if not back:
            quads.append((((1, 1, 0), (0, 1, 0), (0, 1, 1), (1, 1, 1)), [(1, 0), (0, 0), (0, 1), (1, 1)]))
        for q, st in quads:
            f = bm.faces.new([corner[c_] for c_ in q])
            f.material_index = mat
            if uvw is None:
                uvs(f, st)
                continue
            for lp, c_ in zip(f.loops, q):             # (12-21) the wall's continuous UVs: the painted joints stay
                x, y, z = (x0, x1)[c_[0]], (yf, yb)[c_[1]], (z0, z1)[c_[2]]
                if q[0][0] == q[1][0] == q[2][0]:       # an end: across the depth
                    lp[uv].uv = (x + uvw[0] + (y - yf) * (1 if c_[0] else -1), z + uvw[1])
                elif q[0][2] == q[1][2] == q[2][2]:     # a top or bottom: the depth upward
                    lp[uv].uv = (x + uvw[0], z + uvw[1] + (y - yf) * (1 if c_[2] else -1))
                else:
                    lp[uv].uv = (x + uvw[0], z + uvw[1])

    def course_run(self, m, x0, x1, z0, z1, rng, lo=.85, hi=1.5, start=None, yf=None, yb=None, ends=(True, True),
                   back=True):
        """One course x0..x1 of stones lo..hi long, the first joint at `start` (random when None); returns the joints."""
        yf = BED - STAND if yf is None else yf
        yb = BED + .1 if yb is None else yb
        g = JOINT * .5
        joints = []
        x = x0
        first = start if start is not None else x0 + rng.uniform(lo * .4, hi)
        while x < x1 - 1e-6:
            nx = min(first, x1) if x == x0 else x + rng.uniform(lo, hi)
            if x1 - nx < lo * .55:
                nx = x1                                 # no sliver at the end
            a = x + (g if (x > x0 or not ends[0]) else 0.0)
            b = nx - (g if (nx < x1 or not ends[1]) else 0.0)
            self.block(m, a, b, z0 + g, z1 - g, yf, yb, rng, back=back)
            if nx < x1:
                joints.append(nx)
            x = nx
        return joints

    def slab(self, m, x0, x1, z0, z1, yf, yb, mat=MORTAR):
        """A plain box (the joint bed; metre UVs on its front)."""
        bm, uv = self.bm, self.uv
        vs = {(i, j, l): bm.verts.new(m @ Vector((x, y, z))) for i, x in enumerate((x0, x1)) for j, y in enumerate((yf, yb))
              for l, z in enumerate((z0, z1))}
        for q in (((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)),
                  ((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1)), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))):
            f = bm.faces.new([vs[c] for c in q])
            f.material_index = mat
            for lp, c in zip(f.loops, q):
                lp[uv].uv = ((x0, x1)[c[0]] + (yf, yb)[c[1]], (z0, z1)[c[2]])

    def obj(self, name, col, bev=BEV, seg=2):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        ob = k.new_object(name, self.bm, col, slots=SLOTS)
        self.bm = None
        if bev:
            k.bevel(ob, bev, seg, angle=40)
        return ob


def tile_joints():
    """The tile's painted vertical joints, per course 0..3 (u in metres, 0..3): the columns darker than both their
    neighbours 4..13 px away (read 12-21: [.753, 2.244], [1.441], [.861, 2.355], [1.421, 2.921])."""
    if _TJ:
        return _TJ
    import numpy as np
    im = bpy.data.images.load(os.path.join(k.LIB, "IP_Stone_Albedo.png"))
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    lum = a.reshape(h, w, 4)[..., :3].mean(2)
    for c in range(4):
        r0, r1 = int(ROWS[c] / 3.0 * h) + 30, int(ROWS[c + 1] / 3.0 * h) - 30
        col = lum[r0:r1].mean(0)
        ext = np.r_[col[-16:], col, col[:16]]
        loc = np.array([ext[i + 16] - .5 * (ext[i + 4:i + 10].mean() + ext[i + 23:i + 29].mean()) for i in range(w)])
        picks = []
        for i in np.argsort(loc):
            if loc[i] > -.02:
                break
            if all(min(abs(i - q), w - abs(i - q)) > 60 for q in picks):
                picks.append(int(i))
        _TJ[c] = sorted(q * 3.0 / w for q in picks)
    print("IP_TILE_JOINTS", {c: [round(u, 3) for u in v] for c, v in _TJ.items()})
    return _TJ


def tile_courses(z0, z1):
    """The tile's courses from z0 (v 0 there) up to z1: [(za, zb, course 0..3)], a last sliver under 0.15 m merged."""
    out = []
    k_ = 0
    while True:
        za = z0 + 3.0 * (k_ // 4) + ROWS[k_ % 4]
        zb = z0 + 3.0 * (k_ // 4) + ROWS[k_ % 4 + 1]
        if za >= z1 - 1e-6:
            break
        out.append([za, min(zb, z1), k_ % 4])
        k_ += 1
    if len(out) > 1 and out[-1][1] - out[-1][0] < .15:
        out[-2][1] = out.pop()[1]
    return [tuple(o) for o in out]


def tile_cuts(x0, x1, u0, c, least=.25):
    """The stone breaks between x0 and x1 where the tile (shifted by u0) has a painted joint in course c; pieces under
    `least` at the ends are merged into their neighbour."""
    js = tile_joints()[c]
    cuts = []
    n0 = int(math.floor((x0 + u0) / 3.0)) - 1
    for n in range(n0, n0 + int((x1 - x0) / 3.0) + 3):
        for j in js:
            x = n * 3.0 + j - u0
            if x0 + least < x < x1 - least:
                cuts.append(x)
    return [x0] + sorted(cuts) + [x1]


def tiled_run(st, m, x0, x1, za, zb, c, rng, u0, v0, yf=None, yb=None, back=True):
    """One course of stones cut at the painted joints, continuous UVs u = x + u0, v = z - v0."""
    yf = BED - STAND if yf is None else yf
    yb = BED + .1 if yb is None else yb
    g = TJOINT * .5
    xs = tile_cuts(x0, x1, u0, c)
    for a, b in zip(xs, xs[1:]):
        st.block(m, a + g, b - g, za + g, zb - g, yf, yb, rng, tilt=.15, push=.005, back=back, uvw=(u0, -v0))


def tiled_face(st, p0, p1, z0, z1, rng, u0=0.0, v0=None, bed=True):
    """A wall face from p0 to p1 (the viewer on the run's right) in the tile's own courses and joints."""
    m = frame(p0, p1)
    length = (Vector(p1) - Vector(p0)).length
    v0 = z0 if v0 is None else v0
    for za, zb, c in tile_courses(v0 - 3.0 * math.ceil(max(0.0, v0 - z0) / 3.0), z1):
        if zb <= z0 + 1e-6:
            continue
        tiled_run(st, m, 0.0, length, max(za, z0), zb, c, rng, u0, v0)
    if bed:
        st.slab(m, 0.0, length, z0, z1, -STAND + RECESS, BED + .1, MORTAR)


def tiled_pier(st, x0, x1, y0, y1, z0, z1, rng, v0=None):
    """A square pier's four faces in the tile's courses and joints, the corners interlocked course by course."""
    faces = [((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))]
    v0 = z0 if v0 is None else v0
    u = 0.0
    for i, (a, b) in enumerate(faces):
        m = frame(a, b)
        length = (Vector(b) - Vector(a)).length
        for n, (za, zb, c) in enumerate(tile_courses(v0 - 3.0 * math.ceil(max(0.0, v0 - z0) / 3.0), z1)):
            if zb <= z0 + 1e-6:
                continue
            over = (i % 2) == (n % 2)
            ua, ub = (-STAND, length + STAND) if over else (STAND + TJOINT, length - STAND - TJOINT)
            tiled_run(st, m, ua, ub, max(za, z0), zb, c, rng, u, v0)
        u += length + 1.1


def courses(z0, z1, course=COURSE):
    """z0..z1 split into equal courses near `course` high."""
    n = max(1, int(round((z1 - z0) / course)))
    return [(z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + 1) / n) for i in range(n)]


def face(st, p0, p1, z0, z1, rng, lo=.85, hi=1.5, z=0.0, bed=True, ends=(True, True), course=COURSE):
    """A wall face from p0 to p1 (Blender xy; the viewer on the run's right), z0..z1 in courses, joints staggered."""
    m = frame(p0, p1, z)
    length = (Vector(p1) - Vector(p0)).length
    last = []
    for za, zb in courses(z0, z1, course):
        for _ in range(8):                           # stagger: no joint within 0.3 m of one in the course below
            start = rng.uniform(lo * .35, hi)
            if all(abs(start - j) > .3 for j in last):
                break
        last = st.course_run(m, 0.0, length, za, zb, rng, lo, hi, start, ends=ends)
    if bed:
        st.slab(m, 0.0, length, z0, z1, -STAND + RECESS, BED + .1, MORTAR)


def pier(st, x0, x1, y0, y1, z0, z1, rng, course=COURSE):
    """A square pier's four faces of stones (Blender box x0..x1, y0..y1, z0..z1), the corners interlocked: on even
    courses the front and back stones run over the corners, on odd ones the sides'."""
    faces = [((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))]
    for n, (za, zb) in enumerate(courses(z0, z1, course)):
        for i, (a, b) in enumerate(faces):
            m = frame(a, b)
            length = (Vector(b) - Vector(a)).length
            over = (i % 2) == (n % 2)
            lo = max(.5, min(1.0, length * .45))
            u0, u1 = (-STAND, length + STAND) if over else (STAND + JOINT, length - STAND - JOINT)
            st.course_run(m, u0, u1, za, zb, rng, lo=lo, hi=max(lo + .1, min(1.6, length + .1)))
