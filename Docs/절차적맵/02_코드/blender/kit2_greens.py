"""Family "greens": the yard's plants and its pawns (pass 1).

Recipes (each returns an empty root named SM_..., parts parented under it, standing on z = 0 at `at`; front faces -y):
  cypress(mats, col, at, yaw, height=7.0, seed)      a tall flame of stacked lumpy tufts on a short trunk
  bush(mats, col, at, radius, seed)                   a clipped round bush of merged lumps
  planter(mats, col, at, yaw, length)                 a low limestone planter with small bushes and flowers
  pawn(mats, col, at, yaw, team, pose)                the game's own rigged pawn, posed and painted
The greens are two paintings (a dark and a mid green, stroke by stroke with P.Canvas) mixed by a rule written into the
mesh: what sticks out of the form is mid green, what sits in the pinches is dark. The light does the rest.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import common as C
import kit_castle as K
import paintkit as P

PAINT = 'C:/cf-art/gen/paint/'
PAWN_FBX = r'C:\cf-gfx\proj\Assets\Art\PawnRushRig\Pawn_Rigged_PawnRush.fbx'

# one colour family per material
GREENS = {
    'cypress': ('#264a35', '#46784a'),     # dark, mid
    'bush': ('#4f8644', '#6fa155'),
}
TEAM = {'white': '#f3e6d0', 'black': '#2a2a30'}
FLOWERS = ('#e2504a', '#f28aa8', '#f3c74a', '#fff3e4', '#e2504a')

_cache = {}
_count = [0]


def _uid(prefix):
    _count[0] += 1
    return '%s%03d' % (prefix, _count[0])


# ------------------------------------------------------------------ paintings and materials

def _leafy(path, base, seed, size=512, lean=80.0):
    """Foliage: one flat green, big soft upward strokes one step either side, then short leaf-clump dabs."""
    b = P.rgb(base)
    c = P.Canvas(size, size, b, seed)
    c.strokes(20, b, steps=(-1, 1), length=(0.25, 0.55), width=(0.07, 0.14), lean=lean, spread=10, opacity=(0.35, 0.6), warm=0.8)
    c.strokes(46, b, steps=(-1, 1, 1), length=(0.06, 0.14), width=(0.025, 0.05), lean=lean - 10, spread=35, opacity=(0.4, 0.7), warm=0.8)
    return c.save(path)


def _smooth(path, base, seed, size=512):
    """A toy's painted skin: one flat colour and a few very big soft strokes."""
    b = P.rgb(base)
    c = P.Canvas(size, size, b, seed)
    c.strokes(12, b, steps=(-1, 1), length=(0.45, 0.85), width=(0.12, 0.22), opacity=(0.25, 0.45), warm=0.6)
    return c.save(path)


def _two_tone(name, dark_hex, mid_hex, seed, tile=1.4, edge=0.10, corner=0.18):
    """P.material on the dark painting, with the mid painting mixed in by the mesh's float attribute 'Tone'."""
    dark = _leafy(PAINT + name.lower() + '_dark.png', dark_hex, seed)
    mid = _leafy(PAINT + name.lower() + '_mid.png', mid_hex, seed + 50)
    m = P.material(name, dark, tile=tile, edge=edge, corner=corner)
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
    mapping = next(n for n in nt.nodes if n.type == 'MAPPING')
    tex2 = nt.nodes.new('ShaderNodeTexImage')
    tex2.image = bpy.data.images.load(mid, check_existing=True)
    tex2.projection = 'BOX'
    tex2.projection_blend = 0.2
    nt.links.new(mapping.outputs['Vector'], tex2.inputs['Vector'])
    attr = nt.nodes.new('ShaderNodeAttribute')
    attr.attribute_name = 'Tone'
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    nt.links.new(tex.outputs['Color'], mix.inputs['A'])
    nt.links.new(tex2.outputs['Color'], mix.inputs['B'])
    nt.links.new(attr.outputs['Fac'], mix.inputs['Factor'])
    for link in [l for l in nt.links if l.from_node == tex and l.from_socket.name == 'Color' and l.to_node != mix]:
        to = link.to_socket
        nt.links.remove(link)
        nt.links.new(mix.outputs['Result'], to)
    return m


def _flat(name, hex_colour):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = C.srgb(hex_colour)
    b.inputs['Roughness'].default_value = 1.0
    for socket in ('Specular IOR Level', 'Specular'):
        if socket in b.inputs:
            b.inputs[socket].default_value = 0.0
    return m


def greens_materials():
    """Materials of this family, made once per file."""
    if _cache:
        return _cache
    os.makedirs(PAINT, exist_ok=True)
    _cache['cypress'] = _two_tone('MAT_Foliage_Cypress', *GREENS['cypress'], seed=21, tile=1.6)
    _cache['bush'] = _two_tone('MAT_Foliage_Bush', *GREENS['bush'], seed=31, tile=1.0)
    _cache['soil'] = _flat('MAT_Ground_Soil', '#6a4a35')
    for i, h in enumerate(FLOWERS[:4]):
        _cache['flower%d' % i] = _flat('MAT_Flower_%d' % i, h)
    for team, h in TEAM.items():
        _cache['pawn_' + team] = P.material('MAT_Pawn_Body_' + team.capitalize(), _smooth(PAINT + 'pawn_%s.png' % team, h, 41),
                                            tile=0.9, edge=0.08, corner=0.14)
    _cache['pawn_dark'] = _flat('MAT_Pawn_Hands_Black', '#1d1d22')
    _cache['pawn_eye'] = _flat('MAT_Pawn_Eye', '#0f0f13')
    _cache['pawn_shine'] = _flat('MAT_Pawn_Eye_Shine', '#ffffff')
    _cache['pawn_cheek'] = _flat('MAT_Pawn_Cheek', '#f29aa2')
    _cache['book'] = _flat('MAT_Paper_Book', '#f1e6cc')
    _cache['cover'] = _flat('MAT_Fabric_BookCover', '#2c4f9c')
    return _cache


def _mesh_obj(name, bm, col, parent, mat, smooth=True):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    o = K._add(name, mesh, col, parent, mat)
    if smooth:
        mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
    return o


def _set_tone(mesh, values):
    a = mesh.attributes.get('Tone') or mesh.attributes.new('Tone', 'FLOAT', 'POINT')
    a.data.foreach_set('value', values)


def _smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ cypress

def cypress(mats, col, at=(0, 0, 0), yaw=0.0, height=7.0, seed=1, width=None):
    """A stylized cypress, `height` m tall (default 7), about 0.32 x height wide (or `width`): a flame of 5-7 stacked
    rounded tufts, each bulging out and lumpy around, tilted a little, closing to a soft point; a short trunk.
    Dark green in the pinches, mid green where the tufts stick out. About 2000 triangles. Round, so no front."""
    g = greens_materials()
    rng = random.Random(seed)
    r = K.root(_uid('SM_Cypress_'), col, at, yaw)
    H = height
    trunk_h = max(0.35, 0.065 * H)
    z0 = trunk_h * 0.75
    R = (width / 2.0) if width else 0.125 * H
    seg, rings = 20, 48
    layers = rng.randint(8, 10)
    phase = [rng.uniform(0, 2 * math.pi) for _ in range(layers + 1)]
    lumps = [rng.choice((4, 5, 5, 6)) for _ in range(layers + 1)]
    tilt = [rng.uniform(0, 2 * math.pi) for _ in range(layers + 1)]
    lean = rng.uniform(-0.02, 0.02) * H

    def prof(t):
        p = (1 - t) ** 0.9 * (0.7 + 1.5 * t)
        p *= min(1.0, ((1 - t) / 0.1) ** 0.5) * (1 + 0.35 * _smoothstep(0.7, 0.92, t))   # a soft, blunt tip
        return p * (0.45 + 0.55 * _smoothstep(0.0, 0.12, t))
    peak = max(prof(i / 200.0) for i in range(200))

    bm = bmesh.new()
    grid, tone = [], []
    for i in range(rings + 1):
        t = i / (rings + 1.0)
        L = t * layers
        li = min(layers, int(L))
        s = L - li
        bulge = math.sin(math.pi * s ** 0.7) ** 0.7
        row = []
        for j in range(seg):
            th = 2 * math.pi * j / seg
            f = (0.84 + 0.16 * bulge) * (1 + 0.15 * math.cos(lumps[li] * th + phase[li]) * bulge)
            rr = R * prof(t) / peak * f
            z = z0 + t * (H - z0) + 0.3 * (H - z0) / layers * math.cos(th - tilt[li]) * bulge * (0.4 + t) * (1 - _smoothstep(0.7, 0.95, t))
            x = rr * math.cos(th) + lean * math.sin(math.pi * t * 0.9)
            y = rr * math.sin(th)
            row.append(bm.verts.new((x, y, z)))
            tone.append(0.15 + 0.85 * _smoothstep(0.86, 1.06, f))
        grid.append(row)
    bottom = bm.verts.new((0, 0, z0 - 0.06 * R))
    tone.append(0.0)
    top = bm.verts.new((lean * math.sin(math.pi * 0.9), 0, H))
    tone.append(1.0)
    for i in range(rings):
        for j in range(seg):
            k = (j + 1) % seg
            bm.faces.new((grid[i][j], grid[i][k], grid[i + 1][k], grid[i + 1][j]))
    for j in range(seg):
        k = (j + 1) % seg
        bm.faces.new((bottom, grid[0][k], grid[0][j]))
        bm.faces.new((grid[rings][j], grid[rings][k], top))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    leaves = _mesh_obj(r.name + '_foliage', bm, col, r, g['cypress'])
    _set_tone(leaves.data, tone)
    K.rod(r.name + '_trunk', (0, 0, 0), (0, 0, trunk_h + 0.2), max(0.09, 0.018 * H), mats['wood'], col, r, sides=10)
    return r


# ------------------------------------------------------------------ bush

def _blobs(name, balls, col, parent, mat, resolution, target_radius=None):
    """Merged lumps: metaballs turned into one smooth mesh (Tone: farther from the middle = mid green)."""
    mb_name = _uid('MB_tmp')
    mb = bpy.data.metaballs.new(mb_name)
    mb.resolution = resolution
    mb.render_resolution = resolution
    mb.threshold = 0.6
    obj = bpy.data.objects.new(mb_name, mb)
    col.objects.link(obj)
    for co, rad in balls:
        e = mb.elements.new()
        e.co = co
        e.radius = rad
        e.stiffness = 2.0
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
    bpy.data.objects.remove(obj)
    bpy.data.metaballs.remove(mb)
    mesh.name = name
    vs = [v.co.copy() for v in mesh.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    k = 1.0
    if target_radius:
        k = 2 * target_radius / max(hi.x - lo.x, hi.y - lo.y)
    centre = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for v in mesh.vertices:
        v.co = (v.co - centre) * k
    mid = Vector((0, 0, (hi.z - lo.z) * k * 0.42))
    ds = [(v.co - mid).length for v in mesh.vertices]
    d0, d1 = min(ds), max(ds)
    _set_tone(mesh, [_smoothstep(0.5, 0.95, (d - d0) / max(1e-6, d1 - d0)) for d in ds])
    mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
    o = K._add(name, mesh, col, parent, mat)
    return o


def bush(mats, col, at=(0, 0, 0), radius=0.6, seed=1, yaw=0.0, parent=None):
    """A clipped round bush, `radius` m (default 0.6; about 1.6 x radius tall): one fat middle lump and 5-7 smaller
    ones merged around its shoulders, lighter green. A few hundred to 1500 triangles. Round, so no front."""
    g = greens_materials()
    rng = random.Random(seed)
    r = K.root(_uid('SM_Bush_'), col, at, yaw)
    if parent is not None:
        r.parent = parent
    balls = [((0, 0, 0.75), 1.0)]
    n = rng.randint(5, 7)
    for i in range(n):
        a = 2 * math.pi * (i + rng.uniform(-0.2, 0.2)) / n
        rad = rng.uniform(0.55, 0.72)
        d = rng.uniform(0.55, 0.7)
        balls.append(((d * math.cos(a), d * math.sin(a), rng.uniform(0.45, 1.05)), rad))
    balls.append(((rng.uniform(-0.15, 0.15), rng.uniform(-0.15, 0.15), 1.35), 0.62))
    for i in range(rng.randint(9, 12)):                 # small clumps over the crown: a clipped, leafy surface
        a = rng.uniform(0, 2 * math.pi)
        up = rng.uniform(0.15, 1.0)
        d = 0.72 * math.cos(up * 1.2)
        balls.append(((d * math.cos(a), d * math.sin(a), 0.8 + 0.6 * math.sin(up * 1.2)), rng.uniform(0.4, 0.5)))
    _blobs(r.name + '_leaves', balls, col, r, g['bush'], resolution=0.16, target_radius=radius)
    return r


# ------------------------------------------------------------------ planter

def _ball(name, at, radius, mat, col, parent, subdiv=1):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    o = _mesh_obj(name, bm, col, parent, mat)
    o.location = at
    return o


def planter(mats, col, at=(0, 0, 0), yaw=0.0, length=2.4, seed=1):
    """A low limestone planter box `length` m long (along its own x), 0.7 m deep, 0.55 m tall, with a fat lip, dark
    soil, a row of small clipped bushes (one each 0.55 m) and a few flowers (tiny coloured balls) among them.
    Front faces -y."""
    g = greens_materials()
    rng = random.Random(seed)
    r = K.root(_uid('SM_Planter_'), col, at, yaw)
    D, Hh = 0.7, 0.55
    K.box(r.name + '_box', (length, D, Hh - 0.1), (0, 0, (Hh - 0.1) / 2), mats['stone'], col, r, bevel=0.06)
    K.box(r.name + '_foot', (length + 0.08, D + 0.08, 0.12), (0, 0, 0.06), mats['stone'], col, r, bevel=0.04)
    for sy in (-1, 1):
        K.box('%s_lip_%d' % (r.name, sy), (length + 0.14, 0.16, 0.14), (0, sy * (D / 2 - 0.02), Hh - 0.07), mats['stone'], col, r, bevel=0.05)
    for sx in (-1, 1):
        K.box('%s_lipend_%d' % (r.name, sx), (0.16, D + 0.1, 0.14), (sx * (length / 2 - 0.02), 0, Hh - 0.07), mats['stone'], col, r, bevel=0.05)
    K.box(r.name + '_soil', (length - 0.2, D - 0.2, 0.06), (0, 0, Hh - 0.08), g['soil'], col, r, bevel=0.0)
    n = max(1, int(round((length - 0.2) / 0.55)))
    step = (length - 0.2) / n
    tops = []
    for i in range(n):
        x = -(length - 0.2) / 2 + step * (i + 0.5) + rng.uniform(-0.04, 0.04)
        rad = rng.uniform(0.27, 0.33)
        b = bush(mats, col, at=(x, rng.uniform(-0.03, 0.03), Hh - 0.12), radius=rad, seed=seed * 10 + i, parent=r)
        tops.append((x, rad))
    for i, (x, rad) in enumerate(tops):
        for k in range(rng.randint(3, 5)):
            a = rng.uniform(0, 2 * math.pi)
            up = rng.uniform(0.35, 0.95)
            px = x + math.cos(a) * rad * 0.85 * math.sin(up * 1.3)
            py = math.sin(a) * rad * 0.85 * math.sin(up * 1.3) - 0.04
            pz = Hh - 0.12 + rad * 1.6 * (0.45 + 0.5 * up)
            _ball('%s_flower_%d_%d' % (r.name, i, k), (px, py, pz), rng.uniform(0.06, 0.08),
                  g['flower%d' % rng.randrange(4)], col, r)
    return r


# ------------------------------------------------------------------ pawn

def _components(mesh):
    """Loose parts: a list of vertex-index lists."""
    adj = [[] for _ in mesh.vertices]
    for e in mesh.edges:
        a, b = e.vertices
        adj[a].append(b)
        adj[b].append(a)
    seen = [False] * len(mesh.vertices)
    parts = []
    for v in range(len(mesh.vertices)):
        if seen[v]:
            continue
        stack, ids = [v], []
        seen[v] = True
        while stack:
            a = stack.pop()
            ids.append(a)
            for b in adj[a]:
                if not seen[b]:
                    seen[b] = True
                    stack.append(b)
        parts.append(ids)
    return parts


def _aim(arm, bone, direction):
    """Turn a pose bone so it points along a world direction (keeps its head where its parent put it)."""
    pb = arm.pose.bones[bone]
    d = (arm.matrix_world.to_3x3().inverted() @ Vector(direction)).normalized()
    cur = pb.matrix.to_3x3().normalized()
    q = cur.col[1].rotation_difference(d)
    head = pb.matrix.translation.copy()
    pb.matrix = Matrix.Translation(head) @ (q.to_matrix() @ cur).to_4x4()
    bpy.context.view_layer.update()


def _bone_world(arm, bone, end='tail'):
    pb = arm.pose.bones[bone]
    return arm.matrix_world @ (pb.tail if end == 'tail' else pb.head)


def pawn(mats, col, at=(0, 0, 0), yaw=0.0, team='white', pose='stand', tools=True):
    """The game's own pawn (Pawn_Rigged_PawnRush.fbx), 1.1 m tall, front -y, armature kept (pose applied as its rest).
    team: 'white' (cream #f3e6d0) or 'black' (#2a2a30); hands and feet black, eyes black with a white shine, pink cheeks.
    pose: 'stand' (arms relaxed down), 'carve' (right arm forward and up with a chisel, left low with a mallet when
    tools), 'read' (both hands together in front, holding a little book when tools)."""
    g = greens_materials()
    r = K.root(_uid('SM_Pawn_%s_' % team.capitalize()), col, at, yaw)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PAWN_FBX)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    body = next(o for o in new if o.type == 'MESH')
    for o in new:
        C.move_to(o, col)
        o.animation_data_clear()
    arm.name = r.name + '_Rig'
    body.name = r.name + '_Body'
    arm.parent = r
    arm.scale = (1.1, 1.1, 1.1)
    bpy.context.view_layer.update()

    # paint: parts told apart by the model's own vertex colours and its loose parts
    m = body.data
    m.materials.clear()
    for key in ('pawn_' + team, 'pawn_dark', 'pawn_eye', 'pawn_shine', 'pawn_cheek'):
        m.materials.append(g[key])
    cols = m.color_attributes[0]
    vcol = [0.0] * len(m.vertices)
    for p in m.polygons:
        for li in p.loop_indices:
            vcol[m.loops[li].vertex_index] = cols.data[li].color[0]
    part_of = [0] * len(m.vertices)
    face_parts = []
    for ids in _components(m):
        avg = sum(vcol[i] for i in ids) / len(ids)
        if avg > 0.5:
            kind = 0
        elif avg > 0.012:
            kind = 1
        else:
            kind = 2
            face_parts.append((len(ids), ids))
        for i in ids:
            part_of[i] = kind
    sizes = sorted({s for s, _ in face_parts}, reverse=True)
    for s, ids in face_parts:
        kind = 2
        if len(sizes) >= 3:
            kind = {sizes[0]: 2, sizes[1]: 4, sizes[2]: 3}.get(s, 2)
        for i in ids:
            part_of[i] = kind
    for p in m.polygons:
        p.material_index = part_of[p.vertices[0]]
    # smooth shading: drop the file's custom split normals and sharp marks
    try:
        bpy.ops.object.select_all(action='DESELECT')
        body.select_set(True)
        bpy.context.view_layer.objects.active = body
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception as exc:
        print('PAWN normals kept:', exc)
    for a in ('sharp_edge', 'sharp_face', 'custom_normal'):
        if a in m.attributes:
            try:
                m.attributes.remove(m.attributes[a])
            except Exception:
                pass
    m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))

    # pose through the bones, then apply it and keep the armature
    down = -1.0
    posed = True
    try:
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode='POSE')
        R, L = 'mixamorig:Right', 'mixamorig:Left'
        if pose == 'carve':
            _aim(arm, R + 'Arm', (-0.75, -0.55, 0.35))
            _aim(arm, R + 'ForeArm', (-0.3, -0.8, 0.5))
            _aim(arm, R + 'Hand', (-0.1, -0.9, 0.4))
            _aim(arm, L + 'Arm', (0.35, -0.6, -0.55))
            _aim(arm, L + 'ForeArm', (0.15, -0.85, -0.2))
            _aim(arm, L + 'Hand', (0.05, -0.9, 0.1))
        elif pose == 'read':
            for side, sx in ((R, -1), (L, 1)):
                sh = _bone_world(arm, side + 'Arm', 'head')
                tgt = r.matrix_world @ Vector((sx * 0.035, -0.36, 0.5))
                d = (tgt - sh).normalized()
                _aim(arm, side + 'Arm', d)
                _aim(arm, side + 'ForeArm', d + Vector((0, 0, 0.15)))
                _aim(arm, side + 'Hand', d + Vector((-sx * 0.3, 0, 0.2)))
        else:
            _aim(arm, R + 'Arm', (-0.55, -0.1, down))
            _aim(arm, R + 'ForeArm', (-0.45, -0.15, down))
            _aim(arm, L + 'Arm', (0.55, -0.1, down))
            _aim(arm, L + 'ForeArm', (0.45, -0.15, down))
        hands = {s: _bone_world(arm, 'mixamorig:%sHand' % s, 'tail') for s in ('Right', 'Left')}
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.ops.object.select_all(action='DESELECT')
        body.select_set(True)
        bpy.context.view_layer.objects.active = body
        mod = next(md for md in body.modifiers if md.type == 'ARMATURE')
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.context.view_layer.objects.active = arm
        arm.select_set(True)
        bpy.ops.object.mode_set(mode='POSE')
        bpy.ops.pose.armature_apply(selected=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        mod = body.modifiers.new('Armature', 'ARMATURE')
        mod.object = arm
    except Exception as exc:                     # leave the default pose and say so
        print('PAWN pose not applied:', exc)
        posed = False
        hands = {}
    bpy.context.view_layer.update()
    lo, hi = C.bounds([body])
    arm.location.z -= lo.z - r.location.z

    # little props in the hands (positions in the root's own space)
    if tools and posed and pose in ('carve', 'read'):
        bpy.context.view_layer.update()
        inv = r.matrix_world.inverted()
        shift = Vector((0, 0, -(lo.z - r.location.z)))
        hr = inv @ (hands['Right'] + shift)
        hl = inv @ (hands['Left'] + shift)
        if pose == 'carve':
            K.rod(r.name + '_chisel_grip', hr + Vector((0, 0.04, -0.01)), hr + Vector((0, -0.08, 0.01)), 0.03, mats['wood'], col, r, sides=8)
            K.rod(r.name + '_chisel', hr + Vector((0, -0.08, 0.01)), hr + Vector((0, -0.28, 0.03)), 0.02, mats['iron'], col, r, sides=8)
            K.rod(r.name + '_mallet_handle', hl + Vector((0, 0, -0.06)), hl + Vector((0, -0.02, 0.2)), 0.02, mats['wood'], col, r, sides=8)
            K.box(r.name + '_mallet_head', (0.16, 0.1, 0.1), hl + Vector((0, -0.02, 0.24)), mats['wood'], col, r, bevel=0.025)
        else:
            mid = (hr + hl) / 2 + Vector((0, -0.05, 0.05))
            tilt = (math.radians(-55), 0, 0)
            K.box(r.name + '_book_cover', (0.3, 0.012, 0.22), mid, g['cover'], col, r, bevel=0.004, rot=tilt)
            for sx in (-1, 1):
                K.box('%s_book_page_%d' % (r.name, sx), (0.135, 0.02, 0.2), mid + Vector((sx * 0.072, -0.01, 0.008)), g['book'], col, r,
                      bevel=0.006, rot=(tilt[0], sx * math.radians(8), 0))
    r['posed'] = posed
    return r


# ------------------------------------------------------------------ demo

def demo(mats, col):
    """One cypress, one bush, one planter, a white pawn reading and a black pawn carving, side by side along x.
    KIT2_GREENS_DEMO=pawns shows only the pawns (for close looks)."""
    for im in bpy.data.images:                  # read once now: other runs may rewrite the shared paintings mid-render
        try:
            if im.filepath and not im.packed_file:
                im.pack()
        except Exception:
            pass
    which = os.environ.get('KIT2_GREENS_DEMO', 'all')
    if which in ('all', 'plants'):
        cypress(mats, col, at=(0, 0, 0), height=7.0, seed=3)
        bush(mats, col, at=(3.0, 0, 0), radius=0.6, seed=4)
        planter(mats, col, at=(6.0, 0, 0), length=2.4, seed=5)
    if which in ('all', 'pawns'):
        pawn(mats, col, at=(8.8, 0, 0), yaw=0, team='white', pose='read')
        pawn(mats, col, at=(10.4, 0, 0), yaw=0, team='black', pose='carve')
    if which == 'pawns':
        pawn(mats, col, at=(12.0, 0, 0), yaw=0, team='white', pose='stand')
