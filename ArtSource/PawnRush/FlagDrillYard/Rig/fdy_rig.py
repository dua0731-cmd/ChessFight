"""fdy_rig.py - rig a one-piece 3D toy figure (a TRELLIS kit FBX) and give it named action clips (CPU only).

    blender -b --factory-startup --python fdy_rig.py -- <model folder> [--clips <set>] [--frames 6] [--res 256]
            [--samples 8] [--debug 1] [--stress 0] [--strip 1] [--no-preview 1] [--weights v2]

<model folder> is Models/<zone>/<asset>/ holding <asset>.fbx (the kit's: real size, foot at z 0, front at Blender -Y,
up +Z). Not on every PC (gitignored): Models/Z2/z2_source_from_rigged.py gets it back from the game's rigged copy.
Writes in that folder:
    <asset>_rigged.fbx      the mesh skinned to a 21-bone armature + one take per clip (Unity: Legacy, see
                            Editor/FlagDrillYardModelImport; takes come in as 'rig|<clip>'). Kit FBX axes. In Unity the
                            figure faces its own +Z: FlagDrillYardDressing.Place's half turn then puts its front on the
                            host's -z (yaw 0) - a Hang that wants the host's +z gives yaw 180.
    <asset>_motion.jpg      each clip as a row of frames (the motion preview), in the clips' order; then
                            python fdy_motion_sheet.py <model folder> writes its labelled copy <asset>_motion_sheet.jpg
    <asset>_strip.jpg       (--strip 1, clips with 'travel' or 'turn') the clip in the world: one row a frame, the camera
                            still, the figure carried as C# carries it over a striped ground - a planted foot stays on its
                            stripe
    <asset>_rig_debug.jpg   (--debug 1) straight front and side at rest, every vertex coloured by the bone that moves it,
                            the joints as dots
    <asset>_stress.jpg      (--stress 1) the skin in hard poses (arms up / out / forward, elbows and knees bent, a squat,
                            a twist) - where weights stretch
    <asset>_rig.json        what was made: height, joints (m), clips (name, seconds, frames, loop, foot slip), bones

The skeleton (L = the figure's own left = +X; the figure looks at -Y):
    root - hips - spine - chest - neck - head
    chest - shoulder.L/R - upper_arm.L/R - forearm.L/R - hand.L/R
    hips - thigh.L/R - shin.L/R - foot.L/R
    root - prop (takes only what a model's regions give it)

Joints default to toy-soldier proportions (a big head, short limbs) as fractions of the model's height H, measured off
the flag yard's royal guard.

Weights (R1080 12-13, "v2"; --weights v1 is the old one): each vertex first goes to the bone it lies in (its distance
from each bone in that bone's own thickness, a capsule fit; boxes can force a part onto one bone), stray specks join
their surroundings, then across each real joint (parent and child) the skin blends over a band as wide as the child's
thickness (the plane halfway between the two bones), and a few passes over the mesh smooth the borders between joined
bones only. Parts that touch without a joint between them - a fist on the chest, an arm along the side, the legs - stay
hard; with "rip": true (the rig key) the mesh is cut there and each side's hole closed, so a hand leaves the chest
without dragging skin (the old capsule blend smeared such seams: the user's "팔이 늘어나면서 이상해지고", 12-13).

Per model, the "rig" key of <asset>.json (all optional; positions as fractions of H: x its left, y back, z up; a sided
joint named without .L/.R is the left one, mirrored):
    "clips": "guard"                                the clip set (CLIP_SETS) - or --clips
    "joints": {"hip": [0.07, 0, 0.24], "wrist.R": [-0.1, -0.12, 0.4], ...}
    "radius": {"upper_arm": 0.045, ...}             bone thickness, fraction of H
    "regions": [{"box": [x0, x1, y0, y1, z0, z1], "bone": "chest"}, ...]   first match wins; "rigid": true
                                                    keeps the part on that bone alone (no blend: a pole in a fist)
    "frozen": ["thigh", "shin", "foot"]             bones that take no vertices (they go to the parent)
    "centre": [x, y]                                the body's middle when a prop makes the box lopsided
    "blend": 0.8                                    joint blend band, in the child bone's thickness
    "smooth": 3                                     smoothing passes over the mesh
    "rip": true                                     cut the mesh where parts touch without a joint
    "rip_pairs": [["thigh", "thigh"], ...]          (with "rip") cut only between these bones (base names, either
                                                    side) - every other cut leaves a seam (R1080 12-13, Z3)
    "joined": [["upper_arm", "chest"], ...]         bones with no joint that still share skin: never cut, and the
                                                    smoothing blends across them (a fused arm's side on the jacket)
    "lod": [0.3, 0.1]                               also export lighter copies (<asset>_LOD1, _LOD2 ...: the
                                                    weighted mesh collapsed to these shares of its triangles, same
                                                    bones and clips); Unity makes an LODGroup of _LOD0.. children
                                                    (FlagDrillYardModelImport sets the switch sizes)
    "islands": true                                 an arm that is a part of its own (Models/Z1/z1_sleeves.py cuts a
                                                    fused arm free and gives it a new sleeve) keeps to its own bones,
                                                    and no other part takes that arm's bones (a flank by the sleeve)

A clip is {'seconds', 'loop', 'keys': [(t, pose), ...]} (keyed: Blender eases between keys) or {'seconds', 'loop',
'sample': f(t) -> pose} (worked out at every frame, linear between: the realistic clips). Optional 'travel' (m/s the
object carries the figure forward, -Y) and 'turn' (f(t) -> degrees the object has turned it, + to its right, as Unity's
yaw) say how C# moves it, for the foot-slip measure and the strip. A pose:
    "<bone>": [x, y, z]     rotation in degrees about the figure's axes (x its left, y back, z up), applied at the bone as
                            its parent stood at rest - "upper_arm.L": [-90, 0, 0] lifts the left arm straight forward
    "root_loc": [x, y, z]   the root's offset (m)
    "aim": {"arm.L": {"upper": [x, y, z], "lower": [x, y, z], "ref": "chest"}, "leg.R": {...}}
                            a limb's two bones pointed along these directions as seen in the ref bone (default: chest for
                            arms, hips for legs), the elbow / knee turning on its own hinge (no twist)
    "ik": {"leg.L": {"at": [x, y, z], "yaw": 0, "pitch": 0, "pole": [x, y, z]}, "arm.R": {"at": [...], "pole": [...]}}
                            the ankle / wrist put at "at" (m, the figure's frame, ground z 0) by two-bone IK, the knee or
                            elbow bending toward "pole"; a foot is laid "pitch" degrees toe-up from flat (its sole on the
                            ground at 0) and turned "yaw" degrees to the figure's left
    "look": [pitch, yaw]    the head's own direction in the figure's frame (degrees: + down, + to its left)
    "hold": {"hand.L": [x, y, z]}
                            a bone's whole turn from rest in the figure's frame, whatever its parents do (a pole kept
                            upright in a fist while the arm swings: [0, 0, 0])
Clip sets get the rig's measures when they take an argument (RigInfo: H, J joints in m, feet: heel / toe / ankle / sole).
30 frames a second. A pose leaves every bone it does not name at rest.
"""
import bpy
import inspect
import json
import math
import os
import sys
from collections import Counter, deque
from mathutils import Matrix, Quaternion, Vector

FPS = 30

# ---------------------------------------------------------------- the skeleton
# (name, parent, head joint, tail joint, thickness key)
BONES = [
    ('root', None, 'root', 'root_tip', 'root'),
    ('hips', 'root', 'pelvis', 'waist', 'hips'),
    ('spine', 'hips', 'waist', 'chest', 'spine'),
    ('chest', 'spine', 'chest', 'neck', 'chest'),
    ('neck', 'chest', 'neck', 'head', 'neck'),
    ('head', 'neck', 'head', 'head_top', 'head'),
    ('shoulder.L', 'chest', 'clavicle.L', 'shoulder.L', 'shoulder'),
    ('upper_arm.L', 'shoulder.L', 'shoulder.L', 'elbow.L', 'upper_arm'),
    ('forearm.L', 'upper_arm.L', 'elbow.L', 'wrist.L', 'forearm'),
    ('hand.L', 'forearm.L', 'wrist.L', 'hand_tip.L', 'hand'),
    ('thigh.L', 'hips', 'hip.L', 'knee.L', 'thigh'),
    ('shin.L', 'thigh.L', 'knee.L', 'ankle.L', 'shin'),
    ('foot.L', 'shin.L', 'ankle.L', 'toe.L', 'foot'),
    ('prop', 'root', 'prop', 'prop_tip', 'prop'),
]
BONES += [tuple(s.replace('.L', '.R') if isinstance(s, str) else s for s in b) for b in BONES if b[0].endswith('.L')]
PARENT = {b[0]: b[1] for b in BONES}
HEAD = {b[0]: b[2] for b in BONES}
TAIL = {b[0]: b[3] for b in BONES}
CHILDREN = {b[0]: [c[0] for c in BONES if c[1] == b[0]] for b in BONES}
LIMBS = {}
for _s in ('.L', '.R'):
    LIMBS['leg' + _s] = ('thigh' + _s, 'shin' + _s, 'foot' + _s, 'hips')
    LIMBS['arm' + _s] = ('upper_arm' + _s, 'forearm' + _s, 'hand' + _s, 'chest')

JOINTS = {
    'root': (0, 0, 0), 'root_tip': (0, 0.10, 0),
    'pelvis': (0, 0, 0.25), 'waist': (0, 0, 0.36), 'chest': (0, 0, 0.45), 'neck': (0, 0, 0.53),
    'head': (0, 0, 0.56), 'head_top': (0, 0, 1.0),
    'clavicle.L': (0.03, 0, 0.51), 'shoulder.L': (0.115, 0, 0.515), 'elbow.L': (0.145, 0, 0.42),
    'wrist.L': (0.16, 0, 0.335), 'hand_tip.L': (0.165, 0, 0.29),
    'hip.L': (0.065, 0, 0.24), 'knee.L': (0.065, 0, 0.13), 'ankle.L': (0.065, 0, 0.045), 'toe.L': (0.065, -0.09, 0.02),
    'prop': (0, -0.15, 0.40), 'prop_tip': (0, -0.15, 0.48),
}
RADIUS = {'root': 0.0, 'hips': 0.11, 'spine': 0.11, 'chest': 0.12, 'neck': 0.06, 'head': 0.14, 'shoulder': 0.05,
          'upper_arm': 0.045, 'forearm': 0.042, 'hand': 0.04, 'thigh': 0.05, 'shin': 0.045, 'foot': 0.05, 'prop': 0.0}
SHARP = 14.0         # v1: how fast a bone's pull falls off past the nearest bone's (in thicknesses)

# ---------------------------------------------------------------- the clips
# One module per zone (R1080, 12-13), so each zone's session edits only its own: fdy_clips_z1.py (recruit, hoister,
# instructor), fdy_clips_z2.py (bearer, climber), fdy_clips_z3.py (guard, officer, seated, drummer, trumpeter).
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from fdy_clip_util import foot_turn  # noqa: E402
from fdy_clips_z1 import instructor_clips, hoister_clips, recruit_clips  # noqa: E402
from fdy_clips_z2 import bearer_clips, climber_clips  # noqa: E402
from fdy_clips_z3 import drummer_clips, guard_clips, officer_clips, seated_clips, trumpeter_clips  # noqa: E402

CLIP_SETS = {'guard': guard_clips, 'officer': officer_clips, 'seated': seated_clips, 'drummer': drummer_clips,
             'trumpeter': trumpeter_clips, 'bearer': bearer_clips, 'climber': climber_clips,
             'recruit': recruit_clips, 'hoister': hoister_clips, 'instructor': instructor_clips}

# ---------------------------------------------------------------- building


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'folder': a[0] if a else '', 'clips': '', 'frames': '6', 'res': '256', 'samples': '8', 'debug': '1',
         'stress': '0', 'strip': '1', 'no-preview': '0', 'weights': 'v2'}
    for i in range(1, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def import_model(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    parts = [o for o in new if o.type == 'MESH']
    for o in new:
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name = 'body'
    return ob


def joints_for(H, cfg):
    j = {k: Vector(v) for k, v in JOINTS.items()}
    given = {}
    for k, v in cfg.get('joints', {}).items():
        if k in j or k.endswith('.L') or k.endswith('.R'):
            given[k] = Vector(v)
        else:
            given[k + '.L'] = Vector(v)
    j.update(given)
    for k in list(j):                       # the right side mirrors the left unless given
        if k.endswith('.L') and k[:-2] + '.R' not in given:
            v = j[k]
            j[k[:-2] + '.R'] = Vector((-v.x, v.y, v.z))
    return {k: v * H for k, v in j.items()}


def build_armature(J, centre):
    arm = bpy.data.armatures.new('rig')
    ob = bpy.data.objects.new('rig', arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for name, parent, a, b, _ in BONES:
        e = arm.edit_bones.new(name)
        e.head = J[a] + centre
        e.tail = J[b] + centre
        if (e.tail - e.head).length < 1e-3:
            e.tail = e.head + Vector((0, 0, 0.05))
        e.roll = 0.0
        if parent:
            e.parent = eb[parent]
        eb[name] = e
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob


def seg_dist(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


class Weigher:
    """What the weights need: each bone's segment and thickness, which bones are frozen (their skin goes to the parent)."""

    def __init__(self, J, H, cfg, centre):
        self.J, self.H, self.cfg, self.centre = J, H, cfg, centre
        self.radius = dict(RADIUS)
        self.radius.update(cfg.get('radius', {}))
        self.frozen = set(cfg.get('frozen', []))
        self.segs = [(name, J[a] + centre, J[b] + centre, self.r(name)) for name, _, a, b, _ in BONES if self.r(name) > 0]
        self.regions = cfg.get('regions', [])

    def r(self, bone):
        rk = next(b[4] for b in BONES if b[0] == bone)
        return self.radius.get(rk, 0.0) * self.H

    def is_frozen(self, n):
        return n in self.frozen or n.split('.')[0] in self.frozen

    def keeper(self, n):                    # a frozen bone's vertices go to its nearest moving parent (root at last)
        while n and self.is_frozen(n):
            n = PARENT[n]
        return n or 'root'

    def region(self, p):
        q = (p - self.centre) / self.H
        return next((r for r in self.regions
                     if r['box'][0] <= q.x <= r['box'][1] and r['box'][2] <= q.y <= r['box'][3]
                     and r['box'][4] <= q.z <= r['box'][5]), None)

    def forced(self, p):
        r = self.region(p)
        return r['bone'] if r else None

    def rigid(self, p):
        """A region marked "rigid": its vertices move with their bone alone (a pole in a fist: no blend bends it)."""
        r = self.region(p)
        return bool(r and r.get('rigid'))

    def nearest(self, p, normal=None, allow=None):
        """The bone whose capsule holds p best - of those the surface faces away from (an arm hanging against the side:
        the sleeve's inner face looks at the body, the body's flank looks at the sleeve, so each keeps its own).
        allow: only these bones (a set of names)."""
        ranked = sorted((seg_dist(p, a, b) / r, n, a, b) for n, a, b, r in self.segs if allow is None or n in allow)
        if normal is None:
            return ranked[0][1]
        best = ranked[0][0]
        for sc, n, a, b in ranked:
            if sc > best * 2.2 + 0.5:
                break
            ab = b - a
            t = 0.0 if ab.length_squared < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
            radial = p - (a + ab * t)
            if radial.length < 1e-6 or radial.normalized().dot(normal) > -0.15:
                return n
        return ranked[0][1]

    def head(self, bone):
        return self.J[HEAD[bone]] + self.centre

    def dir(self, bone):
        d = self.J[TAIL[bone]] - self.J[HEAD[bone]]
        return d.normalized() if d.length > 1e-6 else Vector((0, 0, 1))

    def moving_parent(self, b):
        p = PARENT.get(b)
        while p and (self.is_frozen(p) or self.r(p) <= 0):
            p = PARENT.get(p)
        return p

    def linked(self, a, b):
        if a == b or self.moving_parent(a) == b or self.moving_parent(b) == a:
            return True
        return self.paired(a, b, 'joined')

    def paired(self, a, b, key):
        """Whether bones a and b make one of the rig key's pairs (base names, either side: ["thigh", "thigh"] is the
        two legs, ["thigh", "shin"] a thigh on either shin)."""
        pair = {a.split('.')[0], b.split('.')[0]}
        return any(pair == {p, q} for p, q in self.cfg.get(key, []))

    def path_joints(self, a, b):
        """The joints on the tree path between two bones (heads of every bone on it but the topmost)."""
        up_a, x = [], a
        while x:
            up_a.append(x)
            x = PARENT.get(x)
        up_b, x = [], b
        while x not in up_a:
            up_b.append(x)
            x = PARENT.get(x)
        top = x
        path = up_a[:up_a.index(top)] + up_b
        return path, [self.head(n) for n in path]


def weigh_v1(mesh_ob, rig, J, H, cfg, centre):
    """The 12-12 weights: each vertex shared by its three nearest capsules (kept for comparison: --weights v1)."""
    w = Weigher(J, H, cfg, centre)
    groups = {b[0]: mesh_ob.vertex_groups.new(name=b[0]) for b in BONES}
    for v in mesh_ob.data.vertices:
        p = v.co
        f = w.forced(p)
        if f:
            groups[w.keeper(f)].add([v.index], 1.0, 'REPLACE')
            continue
        scores = sorted((seg_dist(p, a, b) / r, n) for n, a, b, r in w.segs)
        best = scores[0][0]
        pulls = {}
        for sc, n in scores[:3]:
            k = w.keeper(n)
            pulls[k] = pulls.get(k, 0.0) + math.exp(-SHARP * (sc - best))
        tot = sum(pulls.values())
        for n, x in pulls.items():
            if x / tot > 0.02:
                groups[n].add([v.index], x / tot, 'REPLACE')
    attach(mesh_ob, rig)
    return {}


def attach(mesh_ob, rig):
    mod = mesh_ob.modifiers.new('rig', 'ARMATURE')
    mod.object = rig
    mesh_ob.parent = rig


def neighbours(me):
    nb = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        nb[a].append(b)
        nb[b].append(a)
    return nb


def labels_for(me, w):
    """Each vertex's bone (forced box, else the nearest capsule), then specks smaller than a quarter of their bone's main
    patch join the bone around them."""
    lab, forced = [], []
    for v in me.vertices:
        f = w.forced(v.co)
        forced.append(bool(f))
        lab.append(w.keeper(f) if f else w.keeper(w.nearest(v.co, v.normal if w.cfg.get('facing', True) else None)))
    nb = neighbours(me)
    for _ in range(4):
        seen = [False] * len(lab)
        comps = {}
        for i in range(len(lab)):
            if seen[i]:
                continue
            comp, dq = [], deque([i])
            seen[i] = True
            while dq:
                k = dq.popleft()
                comp.append(k)
                for m in nb[k]:
                    if not seen[m] and lab[m] == lab[i]:
                        seen[m] = True
                        dq.append(m)
            comps.setdefault(lab[i], []).append(comp)
        changed = 0
        for name, cs in comps.items():
            big = max(len(c) for c in cs)
            for c in cs:
                if len(c) == big or len(c) >= 0.25 * big or all(forced[k] for k in c):
                    continue
                inside = set(c)
                around = Counter(lab[m] for k in c for m in nb[k] if m not in inside)
                if around:
                    new = around.most_common(1)[0][0]
                    for k in c:
                        lab[k] = new
                    changed += 1
        if not changed:
            break
    if w.cfg.get('islands'):
        lab = island_labels(me, lab, w, nb, forced)
    return lab


ARM_PARTS = ('shoulder', 'upper_arm', 'forearm', 'hand')


def island_labels(me, lab, w, nb, forced):
    """"islands": each loose part whose most vertices lie in an arm (a sleeve, a fist) keeps to that arm's bones; every
    other part gives up that arm's upper_arm / forearm / hand (the flank under a sleeve stays on the body). A part with
    vertices a region box forces goes by those (a fist at the hip lies nearer the hips' capsule than its own)."""
    seen = [False] * len(lab)
    parts = []
    for i in range(len(lab)):
        if seen[i]:
            continue
        comp, dq = [], deque([i])
        seen[i] = True
        while dq:
            k = dq.popleft()
            comp.append(k)
            for m in nb[k]:
                if not seen[m]:
                    seen[m] = True
                    dq.append(m)
        parts.append(comp)
    vs = me.vertices
    facing = w.cfg.get('facing', True)
    limb, freed = [], set()
    for comp in parts:
        pinned = [lab[k] for k in comp if forced[k]]
        if len(pinned) * 2 < len(comp):     # a box catching a corner of a part does not decide it
            pinned = []
        top = Counter(pinned or [lab[k] for k in comp]).most_common(1)[0][0]
        if not pinned and len(comp) < 0.1 * len(lab):     # a small loose part sitting in a hand (a fist cut off at
            mid = sum((vs[k].co for k in comp), Vector()) / len(comp)   # the hip: the hip's capsule is the nearer)
            fit = sorted((seg_dist(mid, a, b) / r, n) for n, a, b, r in w.segs if n.split('.')[0] == 'hand')
            if fit and fit[0][0] < 1.2:
                top = fit[0][1]
        if top.split('.')[0] in ('upper_arm', 'forearm', 'hand') and top[-2:] in ('.L', '.R'):
            limb.append((comp, {b + top[-2:] for b in ARM_PARTS}))
            freed |= {b + top[-2:] for b in ARM_PARTS[1:]}
    rest = {n for n, *_ in w.segs} - freed
    mine = set()
    for comp, chain in limb:
        mine |= set(comp)
        for k in comp:
            if lab[k] not in chain:
                lab[k] = w.keeper(w.nearest(vs[k].co, vs[k].normal if facing else None, chain))
    for k in range(len(lab)):
        if k not in mine and lab[k] in freed:
            lab[k] = w.keeper(w.nearest(vs[k].co, vs[k].normal if facing else None, rest))
    return lab


def rip(mesh_ob, lab, w):
    """Cut the mesh along borders between bones with no joint between them (beyond a thickness from any joint on the
    path between them), and close each side's hole. Returns the new labels (per vertex) and the count of cuts."""
    import bmesh
    me = mesh_ob.data
    names = sorted(set(lab))
    index = {n: i for i, n in enumerate(names)}
    bm = bmesh.new()
    bm.from_mesh(me)
    layer = bm.verts.layers.int.new('fdy_bone')
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        v[layer] = index[lab[v.index]]
    flab = {}
    for f in bm.faces:
        flab[f] = names[Counter(v[layer] for v in f.verts).most_common(1)[0][0]]
    cut = []
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        a, b = flab[e.link_faces[0]], flab[e.link_faces[1]]
        if a == b or w.linked(a, b) or 'prop' in (a, b) or 'root' in (a, b):
            continue
        if w.cfg.get('rip_pairs') and not w.paired(a, b, 'rip_pairs'):
            continue
        path, joints = w.path_joints(a, b)
        mid = (e.verts[0].co + e.verts[1].co) / 2
        reach = 1.6 * max(w.r(a), w.r(b))
        if len(path) <= 2 and min((mid - j).length for j in joints) < reach:
            continue                        # an armpit or a crotch: real skin
        cut.append(e)
    if not cut:
        bm.free()
        return lab, 0
    # the cut verts take their side's label from the faces they keep
    res = bmesh.ops.split_edges(bm, edges=cut)
    for v in bm.verts:
        fs = v.link_faces
        if fs:
            v[layer] = index[Counter(flab.get(f, names[v[layer]]) for f in fs).most_common(1)[0][0]]
    split = set(res['edges']) | set(cut)
    rim = [e for e in bm.edges if e.is_boundary and e in split]
    # close every loop that stays on one side (a slit with both sides on it is left open: filling would weld them again)
    filled = []
    seen = set()
    for e in rim:
        if e in seen:
            continue
        loop, dq = [], deque([e])
        seen.add(e)
        while dq:
            x = dq.popleft()
            loop.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y not in seen and y.is_boundary and y in split:
                        seen.add(y)
                        dq.append(y)
        sides = {v[layer] for x in loop for v in x.verts}
        if len(sides) == 1 or all(w.linked(names[s], names[t]) for s in sides for t in sides):
            got = bmesh.ops.holes_fill(bm, edges=loop, sides=0)
            filled += got['faces']
    if filled:
        tri = bmesh.ops.triangulate(bm, faces=filled)
        filled = tri['faces']
        uv = bm.loops.layers.uv.active
        fset = set(filled)
        if uv is not None:
            for f in filled:
                for lp in f.loops:
                    own = [o[uv].uv for o in lp.vert.link_loops if o.face not in fset]
                    if own:
                        lp[uv].uv = sum(own, Vector((0, 0))) / len(own)
        bmesh.ops.recalc_face_normals(bm, faces=filled)
    bm.verts.ensure_lookup_table()
    new = [names[v[layer]] for v in bm.verts]
    bm.to_mesh(me)
    bm.free()
    me.update()
    return new, len(cut)


def smoothstep(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def weigh_v2(mesh_ob, rig, J, H, cfg, centre):
    w = Weigher(J, H, cfg, centre)
    me = mesh_ob.data
    lab = labels_for(me, w)
    cuts = 0
    if cfg.get('rip'):
        lab, cuts = rip(mesh_ob, lab, w)
    blend = cfg.get('blend', 0.8)
    moving = [b[0] for b in BONES if w.r(b[0]) > 0 and not w.is_frozen(b[0])]
    kids = {b: [c for c in moving if w.moving_parent(c) == b] for b in moving}

    def plane(child, parent):
        d = w.dir(child) + w.dir(parent)
        n = d.normalized() if d.length > 0.5 else w.dir(child)
        return w.head(child), n, max(blend * w.r(child), 0.012 * H)

    weights = []
    hard = [w.rigid(v.co) for v in me.vertices]
    for v in me.vertices:
        p, b = v.co, lab[v.index]
        wt = {b: 1.0}
        if hard[v.index]:
            weights.append(wt)
            continue
        par = w.moving_parent(b) if b in moving else None
        if par and par in moving:
            j, n, width = plane(b, par)
            t = smoothstep(((p - j).dot(n) + width) / (2 * width))
            wt = {b: t, par: 1.0 - t}
        for c in kids.get(b, []):
            j, n, width = plane(c, b)
            if (p - j).length > 2.5 * (w.r(c) + width):
                continue
            t = smoothstep(((p - j).dot(n) + width) / (2 * width))
            if t > 0:
                wt = {k: x * (1.0 - t) for k, x in wt.items()}
                wt[c] = wt.get(c, 0.0) + t
        weights.append(wt)
    nb = neighbours(me)
    for _ in range(int(cfg.get('smooth', 3))):
        nxt = []
        for i, wt in enumerate(weights):
            ok = [weights[m] for m in nb[i] if w.linked(lab[m], lab[i]) or lab[m] == lab[i]]
            if not ok or hard[i]:
                nxt.append(wt)
                continue
            acc = {k: 0.5 * x for k, x in wt.items()}
            for o in ok:
                for k, x in o.items():
                    acc[k] = acc.get(k, 0.0) + 0.5 * x / len(ok)
            nxt.append(acc)
        weights = nxt
    groups = {b[0]: mesh_ob.vertex_groups.new(name=b[0]) for b in BONES}
    for i, wt in enumerate(weights):
        top = sorted(((x, k) for k, x in wt.items() if x > 0.01), reverse=True)[:4]
        tot = sum(x for x, _ in top) or 1.0
        for x, k in top:
            groups[k].add([i], x / tot, 'REPLACE')
    attach(mesh_ob, rig)
    return {'cuts': cuts, 'labels': lab}


# ---------------------------------------------------------------- the rig's measures for the clips

class RigInfo:
    """Handed to clip sets that take an argument: H (m), J (joints, m, the figure's frame: x left, y back, z up, ground
    z 0, centred), feet['.L' / '.R'] = {'heel', 'toe', 'ankle': Vector at rest, 's0': the rest sole's pitch (deg, toe
    up), 'len': heel to toe (m)} and length(bone)."""

    def __init__(self, H, J, feet):
        self.H, self.J, self.feet = H, J, feet

    def length(self, bone):
        return (self.J[TAIL[bone]] - self.J[HEAD[bone]]).length


def measure_feet(mesh_ob, lab, J, centre, w):
    """Heel and toe ground points of each foot (from the vertices the foot moves), and the rest sole's pitch."""
    feet = {}
    for s in ('.L', '.R'):
        ankle = J['ankle' + s]
        # the whole shoe: everything of this leg below the ankle (the heel behind it often goes with the shin)
        leg = {w.keeper(b + s) for b in ('foot', 'shin')}
        pts = [v.co - centre for v in mesh_ob.data.vertices
               if lab and lab[v.index] in leg and (v.co - centre).z < ankle.z + 0.01]
        fwd = J['toe' + s] - ankle
        fwd = Vector((fwd.x, fwd.y, 0.0))
        fwd = fwd.normalized() if fwd.length > 1e-6 else Vector((0, -1, 0))
        if len(pts) < 8:
            toe = J['toe' + s]
            heel = ankle - fwd * 0.3 * (toe - ankle).length
            heel.z = toe.z = 0.0
        else:
            along = [(p - ankle).dot(fwd) for p in pts]
            lo, hi = min(along), max(along)
            span = hi - lo
            back = [p for p, a in zip(pts, along) if a < lo + 0.3 * span]
            front = [p for p, a in zip(pts, along) if a > hi - 0.3 * span]
            band = lambda ps: [p for p in ps if abs(p.x - ankle.x) < 0.05] or ps
            heel = min(band(back), key=lambda p: p.z).copy()
            toe = min(band(front), key=lambda p: p.z).copy()
            heel.x = toe.x = ankle.x
        run = (toe - heel)
        flat = Vector((run.x, run.y, 0)).length
        s0 = math.degrees(math.atan2(toe.z - heel.z, flat))     # toe up = +
        feet[s] = {'heel': heel, 'toe': toe, 'ankle': ankle.copy(), 's0': s0, 'len': run.length}
    return feet


# ---------------------------------------------------------------- poses

def euler_q(e):
    rx, ry, rz = (math.radians(a) for a in e)
    return Quaternion((0, 0, 1), rz) @ Quaternion((0, 1, 0), ry) @ Quaternion((1, 0, 0), rx)


def ortho(n, u):
    n = n - u * n.dot(u)
    return n.normalized() if n.length > 1e-6 else None


def frame_rot(u0, n0, u1, n1):
    """The rotation taking the orthonormal pair (u0, n0) onto (u1, n1)."""
    b0 = Matrix((u0, n0, u0.cross(n0))).transposed()
    b1 = Matrix((u1, n1, u1.cross(n1))).transposed()
    return (b1 @ b0.transposed()).to_quaternion()


def limb_rest(info, limb):
    """A limb's rest: upper and lower bone directions and the hinge normal (the bend plane's)."""
    up, lo, end, _ = LIMBS[limb]
    J = info.J
    s, m, e = J[HEAD[up]], J[HEAD[lo]], J[HEAD[end]]
    u0, v0 = (m - s).normalized(), (e - m).normalized()
    ax = (e - s).normalized()
    p0 = ortho(m - s, ax)
    if p0 is None or (m - s - ax * (m - s).dot(ax)).length < 0.02 * (m - s).length:
        side = 1.0 if limb.endswith('.L') else -1.0
        p0 = ortho(Vector((0, -1, 0)) if limb.startswith('leg') else Vector((side * 0.2, 1, 0)), ax)
    n0 = ax.cross(p0).normalized()
    return u0, v0, n0


def limb_target(info, limb, s, u, v):
    """Deltas (upper, lower) turning the limb from rest onto directions u, v (the hinge kept)."""
    u0, v0, n0 = limb_rest(info, limb)
    a, b = info.length(LIMBS[limb][0]), info.length(LIMBS[limb][1])
    ax = (u * a + v * b)
    ax = ax.normalized() if ax.length > 1e-6 else u
    p = ortho(u, ax)
    if p is None:                            # straight: keep the rest hinge turned with the limb
        p = ortho(u0.rotation_difference(u) @ (n0.cross(u0)), ax) or ortho(Vector((0, -1, 0)), ax)
    n = ax.cross(p).normalized()
    du = frame_rot(u0, ortho(n0, u0), u, ortho(n, u))
    dv = frame_rot(v0, ortho(n0, v0), v, ortho(n, v))
    return du, dv


def two_bone(info, limb, start, target, pole):
    """Directions (upper, lower) reaching `target` from `start` bending toward `pole`; how far out of reach (m)."""
    a, b = info.length(LIMBS[limb][0]), info.length(LIMBS[limb][1])
    d = target - start
    L = d.length
    miss = max(0.0, L - (a + b) * 0.9995)
    L = min(max(L, abs(a - b) + 1e-4), (a + b) * 0.9995)
    e = d.normalized() if d.length > 1e-9 else Vector((0, 0, -1))
    pp = ortho(Vector(pole), e) or ortho(Vector((0, -1, 0)), e) or ortho(Vector((1, 0, 0)), e)
    cos_a = max(-1.0, min(1.0, (a * a + L * L - b * b) / (2 * a * L)))
    al = math.acos(cos_a)
    knee = start + (e * math.cos(al) + pp * math.sin(al)) * a
    end = start + e * L
    return (knee - start).normalized(), (end - knee).normalized(), miss


def solve(pose, info):
    """The pose's deltas: D[b] the rotation applied at b as its parent stood at rest (what the keys hold), full[b] the
    bone's whole turn from rest in the figure's frame, head[b] where its head is, miss (m an IK target was out of reach)."""
    root_loc = Vector(pose.get('root_loc', (0, 0, 0)))
    D, full, head = {}, {}, {}
    solved = {}
    miss = 0.0
    ik, aim = pose.get('ik', {}), pose.get('aim', {})
    for name, parent, a, _, _ in BONES:
        pf = full[parent] if parent else Quaternion()
        head[name] = (info.J[a] + root_loc) if parent is None else head[parent] + pf @ (info.J[a] - info.J[HEAD[parent]])
        for limb, (up, lo, end, ref) in LIMBS.items():
            if name != up or (limb not in ik and limb not in aim):
                continue
            if limb in ik:
                k = ik[limb]
                leg = limb.startswith('leg')
                side = 1.0 if limb.endswith('.L') else -1.0
                yaw = k.get('yaw', 0.0)
                default_pole = Quaternion((0, 0, 1), math.radians(yaw)) @ Vector((0, -1, 0.1)) if leg \
                    else Vector((side * 0.35, 0.6, -0.4))
                u, v, m = two_bone(info, limb, head[name], Vector(k['at']), k.get('pole', default_pole))
                miss = max(miss, m)
                du, dv = limb_target(info, limb, None, u, v)
                solved[up], solved[lo] = du, dv
                if leg:
                    solved[end] = foot_turn(yaw, k.get('pitch', 0.0), info.feet[limb[-2:]]['s0'])
                elif 'hand' in k:
                    solved[end] = dv @ euler_q(k['hand'])
            else:
                k = aim[limb]
                rq = full.get(k.get('ref', ref), Quaternion())
                du, dv = limb_target(info, limb, None, Vector(k['upper']).normalized(), Vector(k['lower']).normalized())
                solved[up], solved[lo] = rq @ du, rq @ dv
                if 'hand' in k:
                    solved[end] = rq @ dv @ euler_q(k['hand'])
        if name in solved:
            D[name] = pf.inverted() @ solved[name]
        elif name in pose.get('hold', {}):
            D[name] = pf.inverted() @ euler_q(pose['hold'][name])
        elif name == 'head' and 'look' in pose:
            pitch, yaw = pose['look']
            D[name] = pf.inverted() @ (Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((1, 0, 0), math.radians(-pitch)))
        else:
            D[name] = euler_q(pose.get(name, (0, 0, 0)))
        full[name] = pf @ D[name]
    return D, full, head, root_loc, miss


def make_actions(rig, clips, info):
    rest = {pb.name: pb.bone.matrix_local.to_quaternion() for pb in rig.pose.bones}
    made = []
    rig.animation_data_create()
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    for name, clip in clips.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        if 'sample' in clip:
            n = max(1, round(clip['seconds'] * FPS))
            keys = [(clip['seconds'] * i / n, clip['sample'](clip['seconds'] * i / n)) for i in range(n + 1)]
        else:
            keys = clip['keys']
        prev = {}
        worst = 0.0
        for t, pose in keys:
            f = 1 + round(t * FPS)
            D, _, _, root_loc, miss = solve(pose, info)
            worst = max(worst, miss)
            for pb in rig.pose.bones:
                q = rest[pb.name].inverted() @ D[pb.name] @ rest[pb.name]
                if pb.name in prev and prev[pb.name].dot(q) < 0:
                    q.negate()
                prev[pb.name] = q
                pb.rotation_quaternion = q
                pb.keyframe_insert('rotation_quaternion', frame=f)
                if pb.name == 'root':
                    pb.location = root_loc
                    pb.keyframe_insert('location', frame=f)
        if 'sample' in clip:
            for fc in fcurves(act):
                for kp in fc.keyframe_points:
                    kp.interpolation = 'LINEAR'
        made.append({'name': name, 'seconds': clip['seconds'], 'frames': 1 + round(clip['seconds'] * FPS),
                     'loop': clip['loop'], 'ik_out_of_reach_m': round(worst, 4)})
    return made


def fcurves(act):
    """An action's f-curves (Blender 4.4+ keeps them in layers / strips / channelbags)."""
    if hasattr(act, 'fcurves') and len(getattr(act, 'fcurves', [])):
        return list(act.fcurves)
    out = []
    for layer in getattr(act, 'layers', []):
        for strip in layer.strips:
            for bag in getattr(strip, 'channelbags', []):
                out += list(bag.fcurves)
    return out


def slip(clips, info):
    """Per clip: how fast a foot's heel or toe moves while it is on the ground (cm/s, in the world - the object's travel
    and turn added), the deepest it sinks (cm) and how much of the clip a foot is down."""
    out = {}
    for name, clip in clips.items():
        n = max(1, round(clip['seconds'] * FPS))
        travel = clip.get('travel', 0.0)
        turn = clip.get('turn')
        if 'sample' in clip:
            poses = [clip['sample'](clip['seconds'] * i / n) for i in range(n + 1)]
        else:
            continue                         # keyed clips ease between keys in Blender: measured on its own if needed
        last = {}
        worst, sink, down, where = 0.0, 0.0, 0, ''
        for i, pose in enumerate(poses):
            t = clip['seconds'] * i / n
            _, full, head, _, _ = solve(pose, info)
            yaw = math.radians(-(turn(t) if turn else 0.0))
            for s in ('.L', '.R'):
                f = info.feet[s]
                for key in ('heel', 'toe'):
                    p = head['foot' + s] + full['foot' + s] @ (f[key] - f['ankle'])
                    p = Quaternion((0, 0, 1), yaw) @ p + Vector((0, -travel * t, 0))
                    sink = min(sink, p.z)
                    k = s + key
                    if p.z < 0.012:
                        down += 1
                        if k in last and (p.xy - last[k]).length * FPS > worst:
                            worst = (p.xy - last[k]).length * FPS
                            where = '%s %.2f s' % (k, t)
                        last[k] = p.xy.copy()
                    else:
                        last.pop(k, None)
        out[name] = {'foot_slip_cm_s': round(worst * 100, 1), 'slip_at': where, 'sink_cm': round(-sink * 100, 1),
                     'foot_down': round(down / (4.0 * (n + 1)), 2)}
    return out


# ---------------------------------------------------------------- export and pictures

def make_lods(mesh_ob, rig, ratios, asset):
    """Lighter copies of the weighted mesh for the far away (the parade's 189 recruits): each a copy collapsed to a share
    of the triangles (Decimate before the armature, so the weights carry over), named <asset>_LOD1.. beside the full one
    renamed <asset>_LOD0. Returns the copies (the full mesh first) and their triangle counts."""
    def tris(ob):
        return sum(len(p.vertices) - 2 for p in ob.data.polygons)
    mesh_ob.name = asset + '_LOD0'
    out, counts = [mesh_ob], [tris(mesh_ob)]
    for i, r in enumerate(ratios, 1):
        ob = mesh_ob.copy()
        ob.data = mesh_ob.data.copy()
        ob.name = '%s_LOD%d' % (asset, i)
        bpy.context.scene.collection.objects.link(ob)
        dec = ob.modifiers.new('lod', 'DECIMATE')
        dec.decimate_type = 'COLLAPSE'
        dec.ratio = r
        dec.use_collapse_triangulate = True
        while ob.modifiers.find('lod') > 0:
            with bpy.context.temp_override(object=ob):
                bpy.ops.object.modifier_move_up(modifier='lod')
        with bpy.context.temp_override(object=ob):
            bpy.ops.object.modifier_apply(modifier='lod')
        ob.parent = rig
        out.append(ob)
        counts.append(tris(ob))
    return out, counts


def export(rig, mesh_ob, path, extra=()):
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    mesh_ob.select_set(True)
    for ob in extra:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    rig.location = Vector()
    rig.rotation_euler = (0, 0, 0)
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode='RELATIVE', mesh_smooth_type='FACE')


def setup_render(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.image_settings.file_format = 'PNG'
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (0.93, 0.93, 0.95, 1)
    bg.inputs['Strength'].default_value = 0.9
    sc.world = w
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy = 3.0
    so = bpy.data.objects.new('sun', sun)
    so.rotation_euler = (math.radians(50), 0, math.radians(-35))
    sc.collection.objects.link(so)


def camera(H, view, scale=1.08, tgt=None):
    cam = bpy.data.cameras.new('cam')
    cam.type = 'ORTHO'
    cam.ortho_scale = H * scale
    ob = bpy.data.objects.new('cam', cam)
    bpy.context.scene.collection.objects.link(ob)
    d = {'front': Vector((0.55, -1.25, 0.25)), 'side': Vector((1.0, 0, 0.0)), 'straight': Vector((0, -1.0, 0.0)),
         'above': Vector((0.7, -0.9, 0.9)), 'sidehigh': Vector((1.0, 0, 0.2))}[view]
    tgt = tgt if tgt is not None else Vector((0, 0, H * 0.5))
    ob.location = tgt + d.normalized() * H * 3
    ob.rotation_euler = (tgt - ob.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = ob
    bpy.context.view_layer.update()
    return ob


def load_px(p):
    import numpy as np
    im = bpy.data.images.load(p)
    w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return a


def grid(paths, cols, out, arrays=None):
    """Tile PNGs (or arrays) into one JPEG with numpy (Blender's own Python has no PIL)."""
    import numpy as np
    imgs = arrays if arrays is not None else [load_px(p) for p in paths]
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    big = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        big[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = a
    out_im = bpy.data.images.new('grid', cols * w, rows * h, alpha=False)
    out_im.pixels = big.ravel()
    out_im.filepath_raw = out
    out_im.file_format = 'JPEG'
    out_im.save()
    bpy.data.images.remove(out_im)


def hsv(h, s, v):
    i = int(h * 6) % 6
    f = h * 6 - int(h * 6)
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    return [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)][i]


def dots(arr, cam, pts, lines):
    """Joints as dark dots and bones as thin lines over a rendered picture (an orthographic camera's)."""
    from bpy_extras.object_utils import world_to_camera_view
    h, w = arr.shape[:2]
    sc = bpy.context.scene

    def px(p):
        c = world_to_camera_view(sc, cam, p)
        return c.x * w, c.y * h

    for a, b in lines:
        (x0, y0), (x1, y1) = px(a), px(b)
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for k in range(n + 1):
            x, y = int(x0 + (x1 - x0) * k / n), int(y0 + (y1 - y0) * k / n)
            if 0 <= x < w and 0 <= y < h:
                arr[y, x, :3] = (0.15, 0.15, 0.15)
    for p in pts:
        x, y = px(p)
        for dy in range(-3, 4):
            for dx in range(-3, 4):
                if dx * dx + dy * dy <= 9 and 0 <= int(x) + dx < w and 0 <= int(y) + dy < h:
                    arr[int(y) + dy, int(x) + dx, :3] = (0.05, 0.05, 0.05) if dx * dx + dy * dy > 3 else (1, 1, 1)
    return arr


def bone_colours(mesh_ob):
    fixed = {'root': (0.1, 0.1, 0.1), 'hips': (0.2, 0.3, 0.9), 'spine': (0.1, 0.7, 0.9), 'chest': (0.9, 0.3, 0.8),
             'neck': (0.95, 0.95, 0.95), 'head': (0.95, 0.75, 0.45), 'prop': (0.5, 0.5, 0.5)}
    limb = {'shoulder': 0.0, 'upper_arm': 0.08, 'forearm': 0.16, 'hand': 0.5, 'thigh': 0.3, 'shin': 0.38, 'foot': 0.6}
    palette = {}
    for b in BONES:
        n = b[0]
        if n in fixed:
            palette[n] = fixed[n]
        else:
            base, side = n.split('.')
            palette[n] = hsv(limb[base], 0.9, 1.0 if side == 'L' else 0.55)
    me = mesh_ob.data
    attr = me.color_attributes.new('bone', 'FLOAT_COLOR', 'POINT')
    names = {g.index: g.name for g in mesh_ob.vertex_groups}
    for v in me.vertices:          # the weights' mix of colours, so a blend band shows as a gradient
        c = Vector((0, 0, 0))
        tot = 0.0
        for g in v.groups:
            c += Vector(palette[names[g.group]]) * g.weight
            tot += g.weight
        c = c / tot if tot > 0 else Vector((0.1, 0.1, 0.1))
        attr.data[v.index].color = (*c, 1.0)
    mat = bpy.data.materials.new('bone_colours')
    mat.use_nodes = True
    nt = mat.node_tree
    a = nt.nodes.new('ShaderNodeAttribute')
    a.attribute_name = 'bone'
    em = nt.nodes.new('ShaderNodeEmission')
    nt.links.new(a.outputs['Color'], em.inputs['Color'])
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    nt.links.new(em.outputs['Emission'], out.inputs['Surface'])
    saved = [s.material for s in mesh_ob.material_slots]
    me.materials.clear()
    me.materials.append(mat)

    def undo():
        me.materials.clear()
        for m in saved:
            me.materials.append(m)
        me.color_attributes.remove(me.color_attributes['bone'])
        bpy.data.materials.remove(mat)
    return undo


def debug_picture(mesh_ob, rig, H, out, tmp):
    """Every vertex coloured by its bones (blended), straight from the front and from its left side, at rest, the
    joints as dots."""
    undo = bone_colours(mesh_ob)
    sc = bpy.context.scene
    res = sc.render.resolution_x
    sc.render.resolution_x = sc.render.resolution_y = res * 2
    pts = [rig.matrix_world @ b.head_local for b in rig.data.bones if b.name not in ('root', 'prop')]
    lines = [(rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local) for b in rig.data.bones
             if b.name not in ('root', 'prop')]
    arrs = []
    for view in ('straight', 'side'):
        cam = camera(H, view)
        p = os.path.join(tmp, 'debug_%s.png' % view)
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        arrs.append(dots(load_px(p), cam, pts, lines))
        bpy.data.objects.remove(cam)
    grid(None, 2, out, arrs)
    sc.render.resolution_x = sc.render.resolution_y = res
    undo()


def stress_poses(info):
    """Hard poses for the weights (absolute directions, so every model is asked the same)."""
    def arms(ul, ll, mirror=True):
        a = {'arm.L': {'upper': ul, 'lower': ll}}
        if mirror:
            a['arm.R'] = {'upper': (-ul[0], ul[1], ul[2]), 'lower': (-ll[0], ll[1], ll[2])}
        return a

    def legs(ul, ll):
        return {'leg.L': {'upper': ul, 'lower': ll}, 'leg.R': {'upper': (-ul[0], ul[1], ul[2]), 'lower': (-ll[0], ll[1], ll[2])}}
    down = (0.12, 0.0, -1.0)
    return [
        ('arms down', {'aim': dict(arms(down, down), **legs((0, 0, -1), (0, 0, -1)))}),
        ('arms forward', {'aim': dict(arms((0.1, -1, 0), (0.1, -1, 0)), **legs((0, 0, -1), (0, 0, -1)))}),
        ('arms up', {'aim': dict(arms((0.25, -0.15, 1), (0.2, -0.1, 1)), **legs((0, 0, -1), (0, 0, -1)))}),
        ('arms out', {'aim': dict(arms((1, 0, -0.05), (1, 0, 0.1)), **legs((0, 0, -1), (0, 0, -1)))}),
        ('elbows 110', {'aim': dict(arms((0.15, 0.15, -1), (0.1, -1, 0.35)), **legs((0, 0, -1), (0, 0, -1)))}),
        ('run arms', {'aim': {'arm.L': {'upper': (0.12, -0.6, -0.8), 'lower': (0.0, -0.95, 0.3)},
                              'arm.R': {'upper': (-0.12, 0.55, -0.83), 'lower': (-0.05, -0.2, -0.98)},
                              'leg.L': {'upper': (0, -0.8, -0.6), 'lower': (0, 0.3, -0.95)},
                              'leg.R': {'upper': (0, 0.35, -0.94), 'lower': (0, 0.7, -0.7)}}, 'chest': (0, 0, -10),
                      'hips': (0, 0, 8)}),
        ('squat', {'aim': dict(arms((0.1, -1, -0.2), (0.1, -1, 0)), **legs((0.15, -0.95, -0.3), (0, 0.35, -0.94))),
                   'root_loc': (0, 0, -0.12 * info.H)}),
        ('bend + twist', {'aim': dict(arms(down, down), **legs((0, 0, -1), (0, 0, -1))), 'spine': (12, 0, 12),
                          'chest': (12, 0, 15), 'head': (-10, 0, -15)}),
    ]


def stress_picture(rig, H, info, out, tmp):
    rest = {pb.name: pb.bone.matrix_local.to_quaternion() for pb in rig.pose.bones}
    rig.animation_data.action = None
    shots = []
    for i, (label, pose) in enumerate(stress_poses(info)):
        D, _, _, root_loc, _ = solve(pose, info)
        for pb in rig.pose.bones:
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = rest[pb.name].inverted() @ D[pb.name] @ rest[pb.name]
            pb.location = root_loc if pb.name == 'root' else Vector()
        bpy.context.view_layer.update()
        for view in ('front', 'side'):
            cam = camera(H, view)
            p = os.path.join(tmp, 'stress_%02d_%s.png' % (i, view))
            bpy.context.scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            shots.append(p)
            bpy.data.objects.remove(cam)
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    grid(shots, 8, out)


def motion_picture(rig, made, H, frames, out, tmp):
    cam = camera(H, 'front')
    shots = []
    for clip in made:
        rig.animation_data.action = bpy.data.actions[clip['name']]
        n = clip['frames']
        for k in range(frames):
            span = frames if clip['loop'] else max(frames - 1, 1)     # a loop's last frame is its first
            bpy.context.scene.frame_set(1 + round((n - 1) * k / span))
            p = os.path.join(tmp, '%s_%02d.png' % (clip['name'], k))
            bpy.context.scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            shots.append(p)
    grid(shots, frames, out)
    bpy.data.objects.remove(cam)


def ground(size):
    """A striped ground (a stripe every 10 cm across the walk) for the strip."""
    me = bpy.data.meshes.new('ground')
    s = size
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new('ground', me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new('stripes')
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    mul = nt.nodes.new('ShaderNodeMath')
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = 10.0
    fr = nt.nodes.new('ShaderNodeMath')
    fr.operation = 'FRACT'
    lt = nt.nodes.new('ShaderNodeMath')
    lt.operation = 'LESS_THAN'
    lt.inputs[1].default_value = 0.5
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.inputs['A'].default_value = (0.82, 0.78, 0.68, 1)
    mix.inputs['B'].default_value = (0.55, 0.5, 0.42, 1)
    nt.links.new(tc.outputs['Object'], sep.inputs[0])
    nt.links.new(sep.outputs['Y'], mul.inputs[0])
    nt.links.new(mul.outputs[0], fr.inputs[0])
    nt.links.new(fr.outputs[0], lt.inputs[0])
    nt.links.new(lt.outputs[0], mix.inputs['Factor'])
    nt.links.new(mix.outputs['Result'], bsdf.inputs['Base Color'])
    me.materials.append(mat)
    return ob


def strip_picture(rig, clips, made, H, frames, out, tmp, res):
    """Clips C# carries (travel) or turns (turn): each frame a row, the camera still, the figure moved and turned as
    the object would be, over 10 cm stripes. A foot on the ground must keep its stripe."""
    todo = [c for c in made if 'travel' in clips[c['name']] or 'turn' in clips[c['name']]]
    if not todo:
        return
    sc = bpy.context.scene
    g = ground(40.0)
    arrs = []
    old = (sc.render.resolution_x, sc.render.resolution_y)
    for clip in todo:
        c = clips[clip['name']]
        travel = c.get('travel', 0.0)
        turn = c.get('turn')
        dist = travel * c['seconds']
        side = turn is None
        span = max(H * 1.15, dist + H * 0.9)
        sc.render.resolution_x = int(res * 2.6)
        sc.render.resolution_y = int(res * 2.6 * min(1.0, H * 1.2 / span)) if side else int(res * 1.3)
        tgt = Vector((0, -dist / 2, H * 0.52))
        cam = camera(span / 1.0, 'sidehigh' if side else 'above', 1.0, tgt)
        if not side:
            cam.data.ortho_scale = H * 1.4
        rig.animation_data.action = bpy.data.actions[clip['name']]
        n = clip['frames']
        for k in range(frames):
            t = c['seconds'] * k / frames if clip['loop'] else c['seconds'] * k / max(frames - 1, 1)
            sc.frame_set(1 + round(t * FPS))
            rig.location = Vector((0, -travel * t, 0))
            rig.rotation_euler = (0, 0, math.radians(-(turn(t) if turn else 0.0)))
            bpy.context.view_layer.update()
            p = os.path.join(tmp, 'strip_%s_%02d.png' % (clip['name'], k))
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            arrs.append(load_px(p))
        bpy.data.objects.remove(cam)
        rig.location = Vector()
        rig.rotation_euler = (0, 0, 0)
    import numpy as np
    wmax = max(a.shape[1] for a in arrs)
    rows = []
    for a in arrs:                          # pad to one width, a thin line between frames
        pad = np.ones((a.shape[0] + 2, wmax, 4), dtype=np.float32)
        pad[2:, :a.shape[1]] = a
        pad[:2, :, :3] = 0.6
        rows.append(pad)
    big = np.concatenate(rows[::-1], axis=0)
    im = bpy.data.images.new('strip', wmax, big.shape[0], alpha=False)
    im.pixels = big.ravel()
    im.filepath_raw = out
    im.file_format = 'JPEG'
    im.save()
    bpy.data.images.remove(im)
    bpy.data.objects.remove(g)
    sc.render.resolution_x, sc.render.resolution_y = old


def main():
    o = args()
    folder = os.path.abspath(o['folder'])
    asset = os.path.basename(folder.rstrip('\\/'))
    jp = os.path.join(folder, asset + '.json')
    cfg = {}
    if os.path.isfile(jp):
        with open(jp, encoding='utf-8') as f:
            cfg = json.load(f).get('rig', {})
    clip_set = o['clips'] or cfg.get('clips', '')
    if clip_set not in CLIP_SETS:
        raise SystemExit('fdy_rig: no clip set %r (one of %s): give --clips or "rig": {"clips": ...} in %s'
                         % (clip_set, ', '.join(CLIP_SETS), jp))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    src = os.path.join(folder, asset + '.fbx')
    if not os.path.isfile(src):             # Z1 keeps the kit's name (<asset>_trellis.fbx): take the folder's own model
        src = os.path.join(folder, sorted(f for f in os.listdir(folder)
                                          if f.lower().endswith('.fbx') and not f.endswith('_rigged.fbx'))[0])
    mesh_ob = import_model(src)
    # 12-13: the FBX import resets the scene to the file's 24 fps; set 30 again or Unity reads every clip 1.25x long
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0
    vs = [v.co for v in mesh_ob.data.vertices]
    H = max(v.z for v in vs) - min(v.z for v in vs)
    centre = Vector(((max(v.x for v in vs) + min(v.x for v in vs)) / 2, (max(v.y for v in vs) + min(v.y for v in vs)) / 2,
                     min(v.z for v in vs)))
    if 'centre' in cfg:
        centre = Vector((cfg['centre'][0] * H, cfg['centre'][1] * H, centre.z))
    J = joints_for(H, cfg)
    rig = build_armature(J, centre)
    got = (weigh_v1 if o['weights'] == 'v1' else weigh_v2)(mesh_ob, rig, J, H, cfg, centre)
    lab = got.get('labels')
    if lab is None:                          # v1: each vertex's strongest group
        names = {g.index: g.name for g in mesh_ob.vertex_groups}
        lab = [names[max(v.groups, key=lambda g: g.weight).group] if v.groups else 'root' for v in mesh_ob.data.vertices]
    info = RigInfo(H, J, measure_feet(mesh_ob, lab, J, centre, Weigher(J, H, cfg, centre)))
    fn = CLIP_SETS[clip_set]
    clips = fn(info) if len(inspect.signature(fn).parameters) else fn()
    made = make_actions(rig, clips, info)
    slips = slip(clips, info)
    for m in made:
        m.update(slips.get(m['name'], {}))
        for k in ('travel',):
            if k in clips[m['name']]:
                m[k] = clips[m['name']][k]
    tmp = os.path.join(bpy.app.tempdir or folder, 'fdy_rig_' + asset)
    os.makedirs(tmp, exist_ok=True)
    setup_render(int(o['res']), int(o['samples']))
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
    bpy.context.view_layer.update()
    if o['debug'] == '1':
        debug_picture(mesh_ob, rig, H, os.path.join(folder, asset + '_rig_debug.jpg'), tmp)
    if o['stress'] == '1':
        stress_picture(rig, H, info, os.path.join(folder, asset + '_stress.jpg'), tmp)
    if o['no-preview'] != '1':
        motion_picture(rig, made, H, int(o['frames']), os.path.join(folder, asset + '_motion.jpg'), tmp)
        if o['strip'] == '1':
            strip_picture(rig, clips, made, H, 8, os.path.join(folder, asset + '_strip.jpg'), tmp, int(o['res']))
    lods, lod_tris = [], []
    if cfg.get('lod'):
        lods, lod_tris = make_lods(mesh_ob, rig, cfg['lod'], asset)
    export(rig, mesh_ob, os.path.join(folder, asset + '_rigged.fbx'), lods[1:])
    feet = {s: {k: ([round(c, 3) for c in v] if isinstance(v, Vector) else round(v, 3)) for k, v in f.items()}
            for s, f in info.feet.items()}
    report = {'asset': asset, 'height_m': round(H, 3), 'clip_set': clip_set, 'fps': FPS, 'weights': o['weights'],
              'rip_cuts': got.get('cuts', 0), 'vertices': len(mesh_ob.data.vertices), 'clips': made,
              'lod_triangles': lod_tris,
              'bones': [b[0] for b in BONES], 'joints_m': {k: [round(c, 3) for c in v + centre] for k, v in J.items()},
              'feet_m': feet, 'made_by': 'ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py', 'unity': 'not yet seen in Unity'}
    with open(os.path.join(folder, asset + '_rig.json'), 'w', encoding='utf-8') as f:
        json.dump(report, f, indent=1)
    print('fdy_rig:', asset, 'H %.2f' % H, 'cuts', got.get('cuts', 0), 'LOD triangles', lod_tris, 'clips:',
          ', '.join('%s%s' % (c['name'], (' slip %.1f cm/s' % c['foot_slip_cm_s']) if 'foot_slip_cm_s' in c else '')
                    for c in made))


if __name__ == '__main__':
    main()
