"""Lights the reception's still parts (R1191, R1203) as JY's grand stair hall is lit, and writes them as a hall picture (.cfhall).

JY's approved scene is not in the repository, but the finished hall is, and every surface of it knows the light that falls on it. Here
those surfaces give that light off, the glass shows the sky, and the sun stands where it stood; Cycles then gathers at every corner of
the reception what look3/c_bake.py gathered at the corners of the hall: what comes from around, the sun's share, how open the place is.
Broad faces of stone get it in a picture of their own instead (charts.py), Hall3_RegaliaLight.exr and Hall3_RegaliaSun.png beside --out.

    python bake.py --still still.bin --look <folder> --sky sky.exr --out Hall3_Regalia.cfhall
    python bake.py --look <folder> --sky sky.exr --check 20000        the hall's own corners once more, against JY's numbers

--look is Assets/Resources/PawnRushGrandStairHall/Look3 with its LFS files pulled, --sky is Assets/Resources/Gfx/Sky/sky.exr.
Needs Blender's Python module (bpy 5.3) and numpy. See README.md for still.bin.
"""
import argparse
import math
import os
import re
import struct
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cfhall  # noqa: E402
import charts  # noqa: E402

SUN = np.array([3.342, 3.108, 2.807])                   # what full sun adds to the light on a surface (10.5 / pi, a little warm)
SUN_WAY = np.array([.441, .792, .421])                  # where it stands, in the game's axes
GLASS = ('M3_Pane', 'M3_PaneDome', 'M3_GlassStone', 'M3_Outside')
SKY = np.array([3.2, 2.84, 2.18])                       # the sky's light through a pane: bluer to the eye than what it gave JY's stone (see check)
GLOWS = {'M3_Lamp': (3.2, 2.56, 1.76), 'M3_Flame': (22, 13.6, 6.2)}
GILT = ('M3_Gold', 'M3_InlayBrass')
# The colours the hall's light was baked with (linear). Its stone has been whiter and its carpet paler since 2026-12-28 (R1219), but the light
# is still the one baked before, and the reception has to stand in the same: with today's colours it would get more of every bounce.
BAKED_WITH = {'M3_Wall': (.66, .585, .475), 'M3_Stone': (.70, .648, .560), 'M3_Rib': (.80, .755, .675), 'M3_StepMarble': (.54, .512, .475), 'M3_Under': (.42, .40, .40),
              'M3_Way': (.60, .575, .54), 'M3_Tracery': (.72, .70, .68), 'M3_Polished': (.74, .72, .70), 'M3_Carpet': (1.10, .60, .75)}
MATERIAL = {'Stone': 'M3_Stone', 'Gold': 'M3_Gold', 'Porphyry': 'M3_Porphyry', 'Globe': 'M3_Lamp', 'Leaf': 'M3_Leaf', 'Hedge': 'M3_Hedge',
            'Rose': 'M3_Rose', 'Blush': 'M3_Blush', 'Black': 'M3_InlayNavy', 'Brass': 'M3_InlayBrass', 'Velvet': 'M3_Velvet', 'Floor': 'M3_Floor'}
# Light goes straight from corner to corner of a triangle, so an edge is cut where the light on it bends. No edge is longer than the
# first number (m); one shorter than the second is not cut any more; the third is how far the light may be off (share of what one sees).
CUTS = {'M3_Stone': (1.7, .24, .08), 'M3_Porphyry': (1.7, .24, .08), 'M3_Gold': (2.4, .40, .25), 'M3_InlayNavy': (.6, .12, .10), 'M3_InlayBrass': (.6, .12, .15),
        'M3_Floor': (.6, .12, .08)}
NO_CUTS = (99., 99., 9.)                                # flowers and lamps are small as they are
NEAR, FAR = 'landing near', 'landing far'               # one balustrade, fine and plain: never both at once
CLOSE = .55                                             # the fine one is passed at arm's length: there edges this much shorter are cut too
ROUND, HUB = 'round', (0, 92)                           # what goes round the hub of the climb, and where that is (x, z)
# What has its light in a picture: every piece of these longer than the shortest edge that would be cut. Seen from afar the corners do.
PICTURED = ('M3_Stone', 'M3_Porphyry')
PICTURE = (4096, 2048)                                  # its size
ROUND_IT = [(down, across) for down in (-1, 0, 1) for across in (-1, 0, 1) if down or across]
DOT, CLOSE_DOT = .04, .02                               # metres from dot to dot, and on the fine balustrade
LENT = 'Mended corners'                                 # corners of the hall's own slabs, which borrow the light of the slab beside them (lent)
t0 = time.time()


def say(*words):
    print('@@ %6.1f' % (time.time() - t0), *words, flush=True)


# ---------------------------------------------------------------------------------------------- shapes

def read_still(path):
    """What Still.cs wrote: per part its group, name, material, points, normals, triangles."""
    with open(path, 'rb') as f:
        data = f.read()
    at, parts = 0, []

    def number():
        nonlocal at
        at += 4
        return struct.unpack_from('<i', data, at - 4)[0]

    def word():
        nonlocal at
        n = number()
        at += n
        return data[at - n:at].decode()

    def numbers(kind, count):
        nonlocal at
        a = np.frombuffer(data, kind, count, at)
        at += 4 * count
        return a.reshape(-1, 3)

    for _ in range(number()):
        group, name, material = word(), word(), MATERIAL[word()]
        points, corners = number(), number()
        P, N = numbers('<f4', points * 3).astype(float), numbers('<f4', points * 3).astype(float)
        parts.append(dict(group=group, name=name, material=material, P=P, N=N, I=numbers('<i4', corners)))
    return parts


def face(T):
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    size = np.linalg.norm(n, axis=1)
    return n / (size[:, None] + 1e-20), size / 2


def unit(N):
    return N / (np.linalg.norm(N, axis=1, keepdims=True) + 1e-20)


def spots(n):
    """Places all over a triangle, as shares of its corners: the middles of the n * n small ones it splits into."""
    a = np.array([(i + k / 3, j + k / 3) for k in (1, 2) for i in range(n) for j in range(n - i - k + 1)]) / n
    return np.stack([1 - a.sum(1), a[:, 0], a[:, 1]], 1)


RIM = np.array([[.94, .03, .03], [.03, .94, .03], [.03, .03, .94], [.49, .49, .02], [.02, .49, .49], [.49, .02, .49]])     # hard by a triangle's corners and edges


def same(*columns):
    """One number for each different row (whole numbers)."""
    rows = np.concatenate([np.round(c).astype(np.int64).reshape(len(c), -1) for c in columns], 1)
    return np.unique(rows, axis=0, return_inverse=True)[1].ravel()


def worn(P):
    """Edges that stand out are worn, where the shape is fine enough to say so: JY's rule (look3/e_pack.py)."""
    n = len(P)
    at = same(P.reshape(-1, 3) * 5000).reshape(n, 3)
    normal, area = face(P)
    middle = P.mean(1)
    edge = np.sort(np.concatenate([at[:, [0, 1]], at[:, [1, 2]], at[:, [2, 0]]]), 1)
    long = np.concatenate([np.linalg.norm(P[:, i] - P[:, (i + 1) % 3], axis=1) for i in range(3)])
    owner = np.tile(np.arange(n), 3)
    key = edge[:, 0] * (at.max() + 1) + edge[:, 1]
    order = np.argsort(key, kind='stable')
    pair = np.nonzero(key[order][1:] == key[order][:-1])[0]
    x, y = owner[order[pair]], owner[order[pair + 1]]
    turn = np.clip(1 - (normal[x] * normal[y]).sum(1), 0, 1)
    out = (normal[x] * (middle[y] - middle[x])).sum(1) < 0
    value = turn * out * (long[order[pair]] < .12)
    wear = np.zeros(at.max() + 1)
    for j in range(2):
        np.maximum.at(wear, edge[order[pair]][:, j], value)
    return np.where((np.sqrt(area * 2) < .10)[:, None], np.clip(wear[at] * 1.6, 0, 1), 0)


def split(I, mids):
    """Cuts triangles at the middles of their edges. mids: per triangle and edge the point in its middle, or -1. Gives the new triangles
    and which old one each came from."""
    I, mids = I.copy(), mids.copy()
    many = (mids >= 0).sum(1)
    # turned so that one cut edge comes first, and of two the other one next
    turn = np.where(many == 1, (mids >= 0).argmax(1), np.where(many == 2, ((mids < 0).argmax(1) + 1) % 3, 0))
    at = (np.arange(3)[None] + turn[:, None]) % 3
    a, b, c = np.take_along_axis(I, at, 1).T
    ab, bc, ca = np.take_along_axis(mids, at, 1).T
    none, one, two, three = (many == k for k in range(4))
    new = [(none, a, b, c), (one, a, ab, c), (one, ab, b, c), (two, ab, b, bc), (two, a, ab, bc), (two, a, bc, c),
           (three, a, ab, ca), (three, ab, b, bc), (three, ca, bc, c), (three, ab, bc, ca)]
    return np.concatenate([np.stack([x[q], y[q], z[q]], 1) for q, x, y, z in new]), np.concatenate([np.nonzero(q)[0] for q, *_ in new])


# ---------------------------------------------------------------------------------------------- the scene

class Nodes:
    """A material's nodes, put together from the inside out."""

    def __init__(self, material):
        material.use_nodes = True
        self.tree = material.node_tree
        self.tree.nodes.clear()

    def put(self, socket, value):
        if isinstance(value, bpy.types.NodeSocket):
            self.tree.links.new(value, socket)
        elif isinstance(value, (tuple, list, np.ndarray)):
            socket.default_value = (*value, 1) if len(socket.default_value) == 4 and len(value) == 3 else tuple(value)
        else:
            socket.default_value = value

    def new(self, kind, *inputs, **settings):
        node = self.tree.nodes.new(kind)
        for name, value in settings.items():
            setattr(node, name, value)
        for k, value in enumerate(inputs):
            self.put(node.inputs[k], value)
        return node

    def number(self, how, a, b):
        return self.new('ShaderNodeMath', a, b, operation=how).outputs[0]

    def times(self, a, b):
        return self.new('ShaderNodeVectorMath', a, b, operation='MULTIPLY').outputs[0]

    def scaled(self, a, by):
        node = self.new('ShaderNodeVectorMath', a, operation='SCALE')
        self.put(node.inputs['Scale'], by)
        return node.outputs[0]

    def choose(self, share, a, b):
        """a, or b where the share is one."""
        return self.new('ShaderNodeVectorMath', self.scaled(a, self.number('SUBTRACT', 1., share)), self.scaled(b, share), operation='ADD').outputs[0]

    def read(self, name):
        return self.new('ShaderNodeAttribute', attribute_name=name)

    def picture(self, path, place, srgb=False):
        image = bpy.data.images.load(path, check_existing=True)
        image.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
        return self.new('ShaderNodeTexImage', place, image=image, extension='REPEAT' if srgb else 'EXTEND').outputs[0]

    def end(self, shader):
        self.new('ShaderNodeOutputMaterial', shader)


def material(name, *shader):
    """A material of one plain shader."""
    m = bpy.data.materials.new(name)
    m.cycles.emission_sampling = 'NONE'
    n = Nodes(m)
    n.end(n.new(*shader).outputs[0])
    return m


def linear(x):
    return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4


class Look:
    """The materials of a folder of hall pictures (Hall3_*.mat), and the light pictures beside them."""

    def __init__(self, folder, sky):
        self.folder, self.sky = folder, sky

    def file(self, name):
        return os.path.join(self.folder, name)

    def colour(self, name):
        if name in BAKED_WITH:
            return BAKED_WITH[name]
        path = self.file(name.replace('M3_', 'Hall3_') + '.mat')
        with open(path, encoding='utf-8') as f:
            base = re.search(r'- _Base: \{r: ([^,]+), g: ([^,]+), b: ([^,]+),', f.read())
        assert base, path + ' has no colour'
        return tuple(linear(float(x)) for x in base.groups())

    def giving(self, name):
        """A surface of the hall as a lamp: what its baked light makes of its colour."""
        if name in GLOWS:
            return material(name, 'ShaderNodeEmission', GLOWS[name])
        m = bpy.data.materials.new(name)
        m.cycles.emission_sampling = 'NONE'
        n = Nodes(m)
        if name in GLASS:
            axes = n.new('ShaderNodeSeparateXYZ', n.scaled(n.new('ShaderNodeNewGeometry').outputs['Incoming'], -1.))
            up = n.number('MAXIMUM', axes.outputs[2], .035)                           # the sky picture has a ground: never that
            way = n.new('ShaderNodeCombineXYZ', axes.outputs[0], axes.outputs[1], up).outputs[0]
            image = bpy.data.images.load(self.sky, check_existing=True)
            image.colorspace_settings.name = 'Non-Color'
            pale = n.new('ShaderNodeHueSaturation')                                   # LOOK3_SKY_COLOUR in Look3Light.hlsl
            n.put(pale.inputs['Saturation'], .74)
            n.put(pale.inputs['Color'], n.new('ShaderNodeTexEnvironment', way, image=image).outputs[0])
            light = n.new('ShaderNodeEmission', n.times(pale.outputs[0], tuple(SKY))).outputs[0]
            clear = n.new('ShaderNodeBsdfTransparent').outputs[0]
            n.end(n.new('ShaderNodeMixShader', n.new('ShaderNodeLightPath').outputs['Is Shadow Ray'], light, clear).outputs[0])
            return m
        # its light is in the picture, or at the corner itself; the sun picture holds the square root
        place, corner = n.new('ShaderNodeUVMap', uv_map='place').outputs[0], n.read('light')
        inside, rim = n.read('inside').outputs['Fac'], n.read('open').outputs['Fac']
        share = n.new('ShaderNodeSeparateColor', n.picture(self.file('Hall3_SunMask.png'), place)).outputs[0]
        pictured = n.new('ShaderNodeVectorMath', n.picture(self.file('Hall3_Light.exr'), place), n.scaled(tuple(SUN), n.number('MULTIPLY', share, share)), operation='ADD').outputs[0]
        cornered = n.new('ShaderNodeVectorMath', corner.outputs['Color'], n.scaled(tuple(SUN), corner.outputs['Alpha']), operation='ADD').outputs[0]
        colour = n.times(n.choose(inside, cornered, n.scaled(pictured, rim)), self.colour(name))
        if name in ('M3_Carpet', 'M3_Banner', 'M3_Walnut'):
            colour = n.times(colour, n.picture(self.file(name.replace('M3_', 'Hall3_') + '.png'), n.new('ShaderNodeUVMap', uv_map='uv').outputs[0], True))
        n.end(n.new('ShaderNodeEmission', colour).outputs[0])
        return m

    def catching(self, name):
        """A part of the reception, lit by the hall: what one part throws on the next is gathered too."""
        if name in GLOWS:
            return material(name + ' here', 'ShaderNodeEmission', GLOWS[name])
        if name in GILT:
            return material(name + ' here', 'ShaderNodeBsdfAnisotropic', self.colour(name), .3)
        return material(name + ' here', 'ShaderNodeBsdfDiffuse', self.colour(name))


def swap(P):
    return P[..., [0, 2, 1]]                          # the game's y is up, Blender's z


def lay(name, P, N, I, materials, which):
    """A mesh of points, normals and triangles in the game's axes and order; gives the thing and its corners in Blender's order."""
    I, which = np.asarray(I)[:, ::-1], np.asarray(which)
    keep = (I[:, 0] != I[:, 1]) & (I[:, 1] != I[:, 2]) & (I[:, 2] != I[:, 0])
    I, which = I[keep], which[keep]
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(P))
    mesh.vertices.foreach_set('co', swap(P).astype('f4').ravel())
    mesh.loops.add(len(I) * 3)
    mesh.loops.foreach_set('vertex_index', I.astype('i4').ravel())
    mesh.polygons.add(len(I))
    mesh.polygons.foreach_set('loop_start', np.arange(len(I), dtype='i4') * 3)
    for m in materials:
        mesh.materials.append(m)
    mesh.polygons.foreach_set('material_index', which.astype('i4'))
    mesh.polygons.foreach_set('use_smooth', np.ones(len(I), bool))
    mesh.update(calc_edges=True)
    mesh.normals_split_custom_set_from_vertices(swap(N).astype('f4'))
    thing = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(thing)
    return thing, I


def lay_hall(chunks, look, whole):
    """JY's hall; not whole: without what the reception stands in for."""
    made, things = {}, []
    for c in chunks:
        keep = np.ones(len(c['index']), bool)
        for k, name in enumerate(c['materials']):
            q = c['material'] == k
            if not whole:
                keep[q] = ~cfhall.stood_in(name, c['P'][c['index'][q]])
            if name not in made:
                made[name] = look.giving(name)
        thing, corners = lay(c['name'], c['P'], c['N'], c['index'][keep], [made[m] for m in c['materials']], c['material'][keep])
        mesh = thing.data
        for name, uv in (('place', c['place']), ('uv', c['uv'])):
            mesh.uv_layers.new(name=name).data.foreach_set('uv', uv[corners.ravel()].astype('f4').ravel())
        inside = c['colour'][:, 3] > 127
        mesh.color_attributes.new('light', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.where(inside[:, None], 0, c['light']).astype('f4').ravel())
        for name, value in (('inside', inside), ('open', c['colour'][:, 0] / 255.)):
            mesh.attributes.new(name, 'FLOAT', 'POINT').data.foreach_set('value', value.astype('f4'))
        things.append(thing)
    return things


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.world = bpy.data.worlds.new('nothing')
    scene.world.use_nodes = True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value = (0, 0, 0, 1)
    c = scene.cycles
    c.device, c.use_denoising, c.use_adaptive_sampling = 'CPU', False, False
    c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transparent_max_bounces = 8, 5, 3, 32
    c.sample_clamp_indirect, c.caustics_reflective, c.caustics_refractive = 6, False, False
    scene.render.bake.use_selected_to_active, scene.render.bake.margin = False, 0
    lamp = bpy.data.lights.new('sun', 'SUN')
    lamp.energy, lamp.angle, lamp.color = 10.5, math.radians(.53), tuple(SUN / SUN[0])
    sun = bpy.data.objects.new('sun', lamp)
    sun.rotation_euler = Vector(swap(SUN_WAY)).to_track_quat('Z', 'Y').to_euler()
    scene.collection.objects.link(sun)
    return scene, sun


class Gatherer:
    """What light arrives at points: at each a triangle of a millimetre, unseen by the rays."""

    def __init__(self, scene, sun, things):
        self.scene, self.sun, self.things = scene, sun, things
        self.slots = [list(thing.data.materials) for thing in things]
        self.white = material('white', 'ShaderNodeBsdfDiffuse', (.8, .8, .8))
        self.black, self.clear = material('black', 'ShaderNodeBsdfDiffuse', (0, 0, 0)), material('clear', 'ShaderNodeBsdfTransparent')
        self.inner = bpy.data.materials.new('inner')
        self.inner.cycles.emission_sampling = 'NONE'
        n = Nodes(self.inner)
        n.end(n.new('ShaderNodeEmission', n.new('ShaderNodeNewGeometry').outputs['Backfacing']).outputs[0])

    def wear(self, choose):
        for thing, slots in zip(self.things, self.slots):
            for k, m in enumerate(slots):
                thing.data.materials[k] = choose(m)

    def one(self, thing, kind, samples, sun=False, only=()):
        self.sun.hide_render = not sun
        self.scene.cycles.samples = samples
        layers = thing.data.color_attributes
        layers.active_color = layers.new('gathered', 'FLOAT_COLOR', 'CORNER')
        for other in bpy.context.selected_objects:
            other.select_set(False)
        thing.select_set(True)
        bpy.context.view_layer.objects.active = thing
        bpy.ops.object.bake(type=kind, target='VERTEX_COLORS', **({'pass_filter': set(only)} if only else {}))
        out = np.empty(len(thing.data.loops) * 4, 'f4')
        layers['gathered'].data.foreach_get('color', out)
        layers.remove(layers['gathered'])
        return out.reshape(-1, 3, 4)[..., :3].mean(1)

    def lay(self, Q, N):
        """The small triangles, one for each point."""
        side = np.where(np.abs(N[:, [1]]) < .9, [[0., 1., 0.]], [[1., 0., 0.]])
        u = np.cross(N, side)
        u /= np.linalg.norm(u, axis=1, keepdims=True)
        v = np.cross(N, u)
        spread = [(1., 0.), (-.5, .866), (-.5, -.866)]
        P = np.stack([Q + (u * x + v * y) * 6e-4 for x, y in spread], 1)
        I = np.arange(len(Q) * 3).reshape(-1, 3)
        if (np.cross(P[0, 1] - P[0, 0], P[0, 2] - P[0, 0]) * N[0]).sum() < 0:
            I = I[:, ::-1]
        thing, _ = lay('points', P.reshape(-1, 3), np.repeat(N, 3, 0), I, [self.white], np.zeros(len(Q), int))
        assert len(thing.data.polygons) == len(Q)
        for ray in ('camera', 'diffuse', 'glossy', 'transmission', 'volume_scatter', 'shadow'):
            setattr(thing, 'visible_' + ray, False)
        return thing

    def inside(self, thing, samples=24):
        """How much of what each point sees is the inside of something."""
        self.wear(lambda m: self.inner)
        share = self.one(thing, 'DIFFUSE', samples, False, ('DIRECT',))[:, 0]
        self.wear(lambda m: m)
        return share

    def hidden(self, Q, N):
        thing = self.lay(Q, N)
        share = self.inside(thing)
        bpy.data.meshes.remove(thing.data)
        return share

    def all(self, Q, N, samples):
        """Per point: what comes from around (3), the sun's share, how open it is; and how much of what it sees is inside something."""
        thing = self.lay(Q, N)
        self.scene.world.light_settings.distance = .30
        self.wear(lambda m: m)
        whole = self.one(thing, 'DIFFUSE', samples, True, ('DIRECT', 'INDIRECT'))
        opened = self.one(thing, 'AO', max(16, samples // 4))[:, 0]
        self.wear(lambda m: self.clear if m.name in GLASS else self.black)          # the sun alone, through the glass
        share = np.clip(self.one(thing, 'DIFFUSE', max(16, samples // 8), True, ('DIRECT',))[:, 0] / SUN[0], 0, 1)
        inner = self.inside(thing, min(24, samples))
        bpy.data.meshes.remove(thing.data)
        say('gathered at', len(Q), 'points')
        return np.concatenate([np.maximum(whole - share[:, None] * SUN, 0), share[:, None], np.clip(opened, 0, 1)[:, None]], 1), inner


# ---------------------------------------------------------------------------------------------- the two ways to run it

def check(look, hall, count, samples):
    """The hall's own fine pieces once more, where the reception stands, against what JY's bake says of them."""
    P, N, theirs = [], [], []
    for c in hall:
        middle = c['P'][c['index']].mean(1)
        q = np.isin(np.array(c['materials'])[c['material']], ('M3_Stone', 'M3_Under', 'M3_Rib', 'M3_Statue', 'M3_Wall', 'M3_Polished'))
        q &= (c['colour'][c['index'], 3] < 128).all(1) & (np.abs(middle[:, 0]) < 22) & (middle[:, 2] > 48) & (middle[:, 2] < 131) & (middle[:, 1] < 27)
        i = c['index'][q]
        P.append(c['P'][i]), N.append(c['N'][i]), theirs.append(np.concatenate([c['light'][i], c['colour'][i, :1] / 255.], 2))
    P, N, theirs = (np.concatenate(x) for x in (P, N, theirs))
    normal, area = face(P)
    q = (np.sqrt(area) < .3) & ((N * normal[:, None]).sum(2) > .9).all(1)
    P, N, theirs, normal, area = P[q], N[q], theirs[q].mean(1), normal[q], area[q]
    pick = np.random.default_rng(3).choice(len(P), min(count, len(P)), False, area / area.sum())
    P, theirs, normal = P[pick], theirs[pick], normal[pick]
    scene, sun = fresh()
    ours, inner = Gatherer(scene, sun, lay_hall(hall, look, True)).all(P.mean(1) + normal * .002, normal, samples)
    q = (inner < .5) & (theirs[:, :3].mean(1) > .02)
    for k, name in enumerate(('red', 'green', 'blue', 'sun', 'open')):
        a, b = theirs[q, k], ours[q, k]
        say('%-6s JY %.3f  here %.3f, times %.3f; middle of the ratios %.3f, alike %.3f' % (name, a.mean(), b.mean(), b.mean() / a.mean(), np.median(b[a > .02] / a[a > .02]), np.corrcoef(a, b)[0, 1]))


class Skin:
    """The reception's points and triangles, cut finer where the light bends."""

    def __init__(self, parts, gatherer, samples):
        self.names = sorted({p['material'] for p in parts})
        self.gatherer, self.samples = gatherer, samples
        V, I, self.material, self.group, count = [], [], [], [], 0
        for p in parts:
            T = p['P'][p['I']]
            keep = face(T)[1] > 1e-9
            corners = np.concatenate([T, p['N'][p['I']], worn(T)[..., None]], 2)[keep].reshape(-1, 7)
            key = same(corners[:, :3] * 5000, corners[:, 3:6] * 400)
            _, first = np.unique(key, return_index=True)
            wear = np.zeros(len(first))
            np.maximum.at(wear, key, corners[:, 6])
            V.append(np.concatenate([corners[first, :6], wear[:, None]], 1))
            I.append(key.reshape(-1, 3) + count)
            count += len(first)
            self.material.append(np.full(keep.sum(), self.names.index(p['material'])))
            self.group.append(np.full(keep.sum(), p['group'], 'U16'))
        self.V, self.I, self.material, self.group = (np.concatenate(x) for x in (V, I, self.material, self.group))
        self.limits = np.array([CUTS.get(name, NO_CUTS) for name in self.names])
        self.light, self.inner = np.zeros((0, 5)), np.zeros(0, bool)
        self.pairs, self.middles = np.zeros(0, np.int64), np.zeros(0, np.int64)         # which point is the middle of which two
        self.settled, self.seen = np.zeros(0, np.int64), np.zeros(len(self.I), bool)      # edges and triangles that are asked and good

    @staticmethod
    def pair(a, b):
        return (np.minimum(a, b) << 32) | np.maximum(a, b)

    def middle(self, pairs):
        """The point in the middle of each two, made where there is none yet."""
        new = np.setdiff1d(pairs, self.pairs)
        a, b = new >> 32, new & 0xffffffff
        made = np.arange(len(new)) + len(self.V)
        self.V = np.concatenate([self.V, (self.V[a] + self.V[b]) / 2])
        keys, points = np.concatenate([self.pairs, new]), np.concatenate([self.middles, made])
        order = np.argsort(keys)
        self.pairs, self.middles = keys[order], points[order]
        return self.middles[np.searchsorted(self.pairs, pairs)]

    def cut(self, chosen):
        """chosen: per triangle and edge."""
        ends = self.pair(self.I, np.roll(self.I, -1, 1))
        mids = np.full(self.I.shape, -1)
        mids[chosen] = self.middle(ends[chosen])
        self.I, old = split(self.I, mids)
        self.material, self.group, self.seen = self.material[old], self.group[old], self.seen[old] & (mids[old] < 0).all(1)

    def length(self):
        T = self.V[self.I, :3]
        return np.linalg.norm(T - np.roll(T, -1, 1), axis=2)

    def look_at(self, points, toward, size):
        """Gathers light at new points: a little inside the triangles they belong to, and a hair above them."""
        if not len(points):
            return
        way = toward - self.V[points, :3]
        far = np.linalg.norm(way, axis=1, keepdims=True)
        N = unit(self.V[points, 3:6])
        Q = self.V[points, :3] + way * np.minimum(.14, .03 / np.maximum(far, 1e-9)) + N * np.clip(size * .02, .0004, .003)[:, None]
        light, inner = self.gatherer.all(Q, N, self.samples)
        grow = len(self.V) - len(self.light)
        self.light, self.inner = np.concatenate([self.light, np.full((grow, 5), np.nan)]), np.concatenate([self.inner, np.zeros(grow, bool)])
        self.light[points], self.inner[points] = light, inner > .5

    def around(self, points, corners, middles, size):
        """Per point the mean middle and size of the triangles it belongs to."""
        n = len(self.V)
        many = np.maximum(np.bincount(corners, minlength=n), 1)
        toward = np.stack([np.bincount(corners, middles[:, k], n) / many for k in range(3)], 1)
        return toward[points], (np.bincount(corners, size, n) / many)[points]

    def shortest(self):
        """Per triangle the length below which an edge is not cut any more."""
        return self.limits[self.material, 1] * np.where(self.group == NEAR, CLOSE, 1)

    def shape(self):
        T = self.V[self.I, :3]
        return T.mean(1), np.sqrt(np.maximum(face(T)[1] * 2, 1e-12))

    def grow(self):
        while True:                                                                 # first what is too long whatever the light
            long = self.length() > self.limits[self.material, 0][:, None]
            if not long.any():
                break
            self.cut(long)
        middles, size = self.shape()
        points = np.unique(self.I)
        self.look_at(points, *self.around(points, self.I.ravel(), np.repeat(middles, 3, 0), np.repeat(size, 3)))
        for turn in range(9):
            ends, long = self.pair(self.I, np.roll(self.I, -1, 1)), self.length()
            can = long > self.shortest()[:, None]
            ask = can & ~np.isin(ends, self.settled)
            if not ask.any():
                break
            middles, size = self.shape()
            # broad triangles are asked in their middle too: a panel's corners may all lie under its frame
            broad = np.nonzero(~self.seen & can.any(1) & (size > self.shortest() * .7))[0]
            centre = np.arange(len(broad)) + len(self.V)
            self.V = np.concatenate([self.V, self.V[self.I[broad]].mean(1)])
            owner = np.nonzero(ask)[0]
            pairs, where, back = np.unique(ends[ask], return_index=True, return_inverse=True)
            a, b, far = pairs >> 32, pairs & 0xffffffff, long[ask][where]
            m = self.middle(pairs)
            deep = far > .8                                                         # long ones are asked at their quarters too
            q1, q3 = np.full(len(m), -1), np.full(len(m), -1)
            q1[deep], q3[deep] = self.middle(self.pair(a[deep], m[deep])), self.middle(self.pair(m[deep], b[deep]))
            corners = np.concatenate([m[back], q1[back], q3[back]])
            know = corners >= 0
            fresh_ = np.unique(corners[know])
            fresh_ = fresh_[(fresh_ >= len(self.light)) | np.isnan(self.light[np.minimum(fresh_, len(self.light) - 1), 0])]
            toward, wide = self.around(fresh_, corners[know], np.tile(middles[owner], (3, 1))[know], np.tile(size[owner], 3)[know])
            self.look_at(np.concatenate([fresh_, centre]), np.concatenate([toward, middles[broad]]), np.concatenate([wide, size[broad]]))
            off = self.bend(np.stack([a, b], 1), m, [.5, .5])
            off[deep] = np.maximum(off[deep], np.maximum(self.bend(np.stack([a, b], 1)[deep], q1[deep], [.75, .25]), self.bend(np.stack([a, b], 1)[deep], q3[deep], [.25, .75])))
            too_far = off[back] > self.limits[self.material[owner], 2]
            uneven = broad[self.bend(self.I[broad], centre, [1 / 3] * 3) > self.limits[self.material[broad], 2]]
            self.seen[broad] = True
            # an edge is shared by triangles that face elsewhere: all of them cut it, or none; and no triangle is cut without its longest
            # edge, or what stays long grows a fan of splinters
            place = same(self.V[:, :3] * 5000)
            edge = self.pair(place[self.I], place[np.roll(self.I, -1, 1)])
            edge = np.unique(edge, return_inverse=True)[1].reshape(-1, 3)
            marked = np.zeros(edge.max() + 1, bool)
            marked[edge[ask][too_far]] = True
            marked[edge[uneven][can[uneven]]] = True
            longest = edge[np.arange(len(edge)), long.argmax(1)]
            while True:
                chosen = marked[edge]
                more = longest[chosen.any(1)]
                if marked[more].all():
                    break
                marked[more] = True
            self.settled = np.concatenate([self.settled, np.setdiff1d(pairs, ends[chosen])])
            say('turn', turn, 'asked', len(pairs), 'edges, cut', int(chosen.sum()), 'sides')
            if not chosen.any():
                break
            self.cut(chosen)
        # what was cut for a neighbour's sake may have points nobody has asked yet
        middles, size = self.shape()
        points = np.unique(self.I)
        points = points[(points >= len(self.light)) | np.isnan(self.light[np.minimum(points, len(self.light) - 1), 0])]
        self.look_at(points, *self.around(points, self.I.ravel(), np.repeat(middles, 3, 0), np.repeat(size, 3)))

    def bend(self, ends, m, share):
        """How far the light at a point between others is from what theirs give there, against how bright it is. Ends that lie inside
        something have no say; where none has, the point says something new."""
        known, share = ~self.inner[ends], np.array(share)[None]
        weight = np.where(known, share, 0)
        line = (np.nan_to_num(self.light[ends]) * (weight / np.maximum(weight.sum(1, keepdims=True), 1e-9))[..., None]).sum(1)
        here = self.light[m]
        seen = lambda x: x[:, :3].mean(1) + SUN.mean() * x[:, 3]
        off = np.maximum(np.abs(seen(here) - seen(line)) / (.35 + np.maximum(seen(line), seen(here))), .25 * np.abs(here[:, 4] - line[:, 4]))
        off[~known.any(1)] = 9
        off[self.inner[m]] = 0
        return off

    def buried(self, ask):
        """Which of these triangles look shut in from a few spots."""
        T = self.V[self.I[ask], :3]
        Q = np.einsum('sk,nkx->nsx', np.concatenate([spots(1), spots(2), RIM]), T) + face(T)[0][:, None] * .0015
        shut = self.gatherer.hidden(Q.reshape(-1, 3), np.repeat(face(T)[0], Q.shape[1], 0)).reshape(len(ask), -1) > .95
        return ask[shut.all(1)]

    def shed(self, dark):
        """Lets go of those of the triangles `dark` that nobody can see: wholly shut in, from hard by the corners and edges to every spot between.
        A few spots are not enough, what peeps out from under a roundel would be a hole in the wall; nor is half shut in: a globe in its cup,
        petals and leaves that see each other's backs."""
        if not len(dark):
            return
        normal, _ = face(self.V[self.I[dark], :3])
        fine = np.clip(np.ceil(self.length()[dark].max(1) / .035), 1, 16).astype(int)
        owner, share = [], []
        for n in np.unique(fine):
            q, at = np.nonzero(fine == n)[0], np.concatenate([spots(n), RIM])
            owner.append(np.repeat(q, len(at))), share.append(np.tile(at, (len(q), 1)))
        owner, share = np.concatenate(owner), np.concatenate(share)
        Q = np.einsum('nk,nkx->nx', share, self.V[self.I[dark[owner]], :3]) + normal[owner] * .0015
        seen = np.concatenate([self.gatherer.hidden(Q[i], normal[owner[i]]) <= .95 for i in np.array_split(np.arange(len(Q)), len(Q) // 500000 + 1)])
        gone = np.bincount(owner, seen, len(dark)) == 0
        keep = np.ones(len(self.I), bool)
        keep[dark[gone]] = False
        say(int(gone.sum()), 'of', len(self.I), 'triangles are inside something and go, asked on', len(Q), 'spots')
        self.leave(keep)

    def leave(self, keep):
        self.I, self.material, self.group, self.seen = self.I[keep], self.material[keep], self.group[keep], self.seen[keep]

    def fit(self):
        """The points' normals, and the light at them that comes nearest, all over the triangles, to what falls there: asked in the middle of
        each, of broad ones on four spots. What a point sees itself has a smaller say: in a corner or beside a pier that is dark, and the
        dark would reach as far as its triangles do. Points at one place that face the same way are one."""
        T = self.V[self.I]
        normal, area = face(T[..., :3])
        broad = np.nonzero(area > .02)[0]
        owner = np.concatenate([np.arange(len(T)), np.tile(broad, 3)])
        share = np.concatenate([np.tile(spots(1), (len(T), 1)), np.repeat(spots(2)[:3], len(broad), 0)])
        Q = np.einsum('nk,nkx->nx', share, T[owner, :, :3]) + normal[owner] * np.clip(np.sqrt(area[owner]) * .02, .0004, .003)[:, None]
        asked = [self.gatherer.all(Q[i], unit(np.einsum('nk,nkx->nx', share[i], T[owner[i], :, 3:6])), self.samples // 2)
                 for i in np.array_split(np.arange(len(Q)), len(Q) // 400000 + 1)]
        there, shut = np.concatenate([x for x, _ in asked]), np.concatenate([x for _, x in asked]) > .5
        narrow = np.bincount(owner, ~shut, len(T)) == 0                             # a crevice: the little it sees has a small say, or it were black
        weight = area[owner] / np.where(np.isin(owner, broad), 4, 1) * np.where(shut, .05 * narrow[owner], 1)

        N, used = unit(self.V[:, 3:6]), np.unique(self.I)
        joint = np.zeros(len(self.V), int)
        joint[used] = same(self.V[used, :3] * 5000, N[used] * 24)
        n, at = joint[used].max() + 1, joint[self.I]
        add = lambda index, x: np.stack([np.bincount(index, x[:, k], n) for k in range(x.shape[1])], 1)
        own = ~self.inner[used]
        many = np.bincount(joint[used], own, n)
        seen = add(joint[used], np.nan_to_num(self.light[used]) * own[:, None]) / np.maximum(many, 1)[:, None]
        say_own = .25 * np.bincount(at.ravel(), np.repeat(area / 3, 3), n) * (many > 0)
        even = .03 * area                                                           # and neighbours are alike where nothing else is known

        def left(x):
            here = (x[at[owner]] * share[..., None]).sum(1) * weight[:, None]
            out = x * say_own[:, None]
            for k in range(3):
                a, b = at[:, k], at[:, (k + 1) % 3]
                step = (x[a] - x[b]) * even[:, None]
                out += add(at[owner, k], here * share[:, [k]]) + add(a, step) - add(b, step)
            return out

        right, scale = seen * say_own[:, None], say_own + 1e-12
        for k in range(3):
            right += add(at[owner, k], there * (weight * share[:, k])[:, None])
            scale += np.bincount(at[owner, k], weight * share[:, k] ** 2, n) + 2 * np.bincount(at[:, k], even, n)
        x = seen                                                                    # conjugate gradients, the light's five numbers side by side
        off = right - left(x)
        way = off / scale[:, None]
        size = (off * way).sum(0)
        for turn in range(400):
            pushed = left(way)
            far = size / np.maximum((way * pushed).sum(0), 1e-30)
            x, off = x + way * far, off - pushed * far
            if np.abs(way * far).max() < .002:                                      # nobody's light changes any more, not the smallest one's
                break
            now = (off * off / scale[:, None]).sum(0)
            way = off / scale[:, None] + way * (now / np.maximum(size, 1e-30))
            size = now
        # no darker and no brighter than what was seen round it
        low, high = np.where((many > 0)[:, None], seen, np.inf), np.where((many > 0)[:, None], seen, -np.inf)
        for k in range(3):
            np.minimum.at(low, at[owner[~shut], k], there[~shut])
            np.maximum.at(high, at[owner[~shut], k], there[~shut])
        x = np.where(high >= low, np.clip(x, low, high), np.maximum(x, 0))
        say('light fitted to', len(Q), 'spots,', int(shut.sum()), 'of them inside something, in', turn, 'turns')
        return N, x[joint]


class Picture:
    """The light of the reception's broad stone faces, a dot every few centimetres: taken out of a skin, unrolled and laid side by side."""

    def __init__(self, skin, gatherer):
        ask = np.nonzero(np.isin(np.array(skin.names)[skin.material], PICTURED))[0]
        skin.shed(skin.buried(ask))
        ask = np.nonzero(np.isin(np.array(skin.names)[skin.material], PICTURED))[0]
        points, corners = np.unique(skin.I[ask], return_inverse=True)
        piece, flat = charts.unroll(skin.V[points, :3], corners.reshape(-1, 3))
        long = np.zeros(piece.max() + 1)
        np.maximum.at(long, piece, flat.reshape(-1, 6).max(1))
        q = long[piece] > skin.shortest()[ask]
        self.V, self.I, self.material, self.group = skin.V, skin.I[ask[q]], skin.material[ask[q]], skin.group[ask[q]]
        keep = np.ones(len(skin.I), bool)
        keep[ask[q]] = False
        skin.leave(keep)
        piece = np.unique(piece[q], return_inverse=True)[1]
        dot = np.full(piece.max() + 1, DOT)
        dot[piece[self.group == NEAR]] = CLOSE_DOT
        self.gatherer, self.dot, self.sheet = gatherer, dot, charts.Layout(piece, flat[q], dot, PICTURE)
        say('a picture of', len(self.I), 'triangles in', len(dot), 'pieces,', round(100 * self.sheet.used), '% full, dots', round(self.sheet.coarser, 2), 'times as far apart as asked')

    def gather(self, samples):
        sheet = self.sheet
        owner, pixel, on, share = sheet.spots()
        T, M = self.V[self.I[on], :3], self.V[self.I[on], 3:6]                      # (dot, spot, corner, xyz)
        Q, N = np.einsum('nsk,nskx->nsx', share, T), unit(np.einsum('nsk,nskx->nsx', share, M).reshape(-1, 3)).reshape(-1, 3, 3)
        # a round face is laid in flat pieces: out to where it would be if it were round, or it shades itself
        under = np.minimum(((Q[:, :, None] - T) * M).sum(3), 0)
        Q += np.einsum('nsk,nskx->nsx', -share * under, M) + N * .0015
        # spots of one dot that lie far apart are on different parts of a piece: those that lie with another count
        gap = np.linalg.norm(Q[:, [0, 1, 2]] - Q[:, [1, 2, 0]], axis=2) > 4 * self.dot[owner, None] * sheet.coarser
        stray = gap & gap[:, [2, 0, 1]]
        stray[stray.all(1), 1:], stray[stray.all(1), 0] = True, False
        say(len(owner), 'dots,', int(stray.any(1).sum()), 'of them on two parts at once')
        Q, N = Q.reshape(-1, 3), N.reshape(-1, 3)
        asked = [self.gatherer.all(Q[i], N[i], samples) for i in np.array_split(np.arange(len(Q)), len(Q) // 1200000 + 1)]
        light = np.concatenate([x for x, _ in asked]).reshape(-1, 3, 5)
        weight = ((np.concatenate([x for _, x in asked]).reshape(-1, 3) <= .5) & ~stray).astype('f4')
        many = weight.sum(1)
        light = (light * weight[..., None]).sum(1) / np.maximum(many, 1)[:, None]

        wide, high = PICTURE
        picture, known, own = np.zeros((high, wide, 5), 'f4'), np.zeros((high, wide), bool), np.full((high, wide), -1, np.int32)
        for k, ((x, y), (u, v)) in enumerate(zip(sheet.at, sheet.steps + 1 + 2 * charts.GUTTER)):
            own[y:y + v, x:x + u] = k
        x, y = pixel[many > 0].T
        picture[y, x], known[y, x] = light[many > 0], True
        self.under = np.zeros((high, wide), bool)
        self.under[pixel[many == 0, 1], pixel[many == 0, 0]] = True
        lines = sheet.seams(self.I)
        say(int((many == 0).sum()), 'dots lie under something;', len(lines), 'seams')
        self.picture = np.maximum(charts.sew(self.fill(self.calm(picture, known, own), known, own), own, self.under, lines), 0)

    @staticmethod
    def beside(own, known, down, across):
        """Every dot and the one so far down and across from it, as slices (here, there) of the picture, and whether both are known and on one piece."""
        high, wide = own.shape
        here = slice(max(0, -down), high - max(0, down)), slice(max(0, -across), wide - max(0, across))
        there = slice(max(0, down), high + min(0, down)), slice(max(0, across), wide + min(0, across))
        return here, there, (own[here] == own[there]) & known[here] & known[there]

    def calm(self, picture, known, own):
        """Takes the grain out, on every piece by itself. No dot stays brighter or darker than the second brightest or darkest of the eight round it;
        then it becomes the mean of those near it whose surroundings look as its own do (non-local means), close by and once more further off."""
        picture = picture.copy()
        for k in (0, 1, 2, 4):
            value = picture[..., k]
            most, least = np.full((3, *own.shape), -np.inf, 'f4'), np.full((3, *own.shape), np.inf, 'f4')
            for down, across in ROUND_IT:
                here, there, one = self.beside(own, known, down, across)
                most[0], least[2] = -np.inf, np.inf
                most[0][here][one], least[2][here][one] = value[there][one], value[there][one]
                most.sort(0)
                least.sort(0)
            low, high = np.where(np.isfinite(least[1]), least[1], value), np.where(np.isfinite(most[1]), most[1], value)
            picture[..., k] = np.clip(value, np.minimum(low, high), np.maximum(low, high))
        for step, grain, least in (1, None, .02), (3, .03, .02):
            bright, open_ = np.log(picture[..., :3].mean(2) + .05), picture[..., 4]
            looks = [(x, grain or max(self.grain(x, known, own), least)) for x in (bright, open_)]
            picture[..., [0, 1, 2, 4]] = self.mean(picture[..., [0, 1, 2, 4]], looks, step, known, own)
        picture[..., 3:4] = self.mean(picture[..., 3:4], [(picture[..., 3], .05)], 1, known, own)
        return picture

    def grain(self, value, known, own):
        """How uneven a dot is by itself: from how much it differs from the next."""
        here, there, one = self.beside(own, known, 0, 1)
        return float(np.median(np.abs(value[here] - value[there])[one])) / .954

    def mean(self, values, looks, step, known, own, reach=3):
        """The mean of the dots up to `reach` steps off, each counting as much as the nine dots round it look like the nine round this one: `looks`
        are what is compared, and how much of a difference is grain."""
        def nine(a):
            a = a + np.pad(a, ((1, 0), (0, 0)))[:-1] + np.pad(a, ((0, 1), (0, 0)))[1:]
            return a + np.pad(a, ((0, 0), (1, 0)))[:, :-1] + np.pad(a, ((0, 0), (0, 1)))[:, 1:]
        total, weight = values.copy(), np.ones(own.shape, 'f4')
        for down in range(reach + 1):
            for across in range(-reach, reach + 1):
                if down == 0 and across <= 0:
                    continue
                here, there, one = self.beside(own, known, down * step, across * step)
                apart = np.zeros(own.shape, 'f4')
                for x, grain in looks:
                    apart[here] += np.where(one, (x[here] - x[there]) ** 2 / (2 * grain * grain * len(looks)), 0)
                many = np.zeros(own.shape, 'f4')
                many[here] = one
                apart = (nine(apart) / np.maximum(nine(many), 1))[here]
                w = (np.exp(-np.maximum(apart - 1, 0) / .6) * one).astype('f4')
                total[here] += values[there] * w[..., None]
                total[there] += values[here] * w[..., None]
                weight[here] += w
                weight[there] += w
        return total / weight[..., None]

    def fill(self, picture, known, own):
        """Dots under something, and those round a piece: as the nearest ones on it; what is far from any, as the piece is on the whole."""
        many = np.maximum(np.bincount(own[known], minlength=own.max() + 1), 1)
        mean = np.stack([np.bincount(own[known], picture[known][:, k], own.max() + 1) / many for k in range(5)], 1)
        known = known.copy()
        for turn in range(charts.GUTTER + 6):
            total, weight = np.zeros_like(picture), np.zeros(own.shape, 'f4')
            for down, across in ROUND_IT:
                here, there, _ = self.beside(own, known, down, across)
                w = ((own[here] == own[there]) & known[there] & ~known[here]) * np.float32(.5 if down and across else 1)
                total[here] += picture[there] * w[..., None]
                weight[here] += w
            new = weight > 0
            picture[new] = total[new] / weight[new][:, None]
            known |= new
        rest = ~known & (own >= 0)
        picture[rest] = mean[own[rest]]
        return picture

    def meet(self, light):
        """The light at the skin's points: at those on the edge of what is in the picture the picture's own, so that one goes on where the other ends."""
        sheet, point = self.sheet, self.I.ravel()
        dot, share = charts.dots_of((sheet.flat + sheet.at[sheet.piece][:, None] + charts.GUTTER).reshape(-1, 2), PICTURE)
        seen = (share * ~self.under.ravel()[dot]).sum(1) > .5
        many = np.bincount(point[seen], minlength=len(light))
        here = (self.picture.reshape(-1, 5)[dot[seen]] * share[seen][..., None]).sum(1)
        here = np.stack([np.bincount(point[seen], here[:, k], len(light)) for k in range(5)], 1) / np.maximum(many, 1)[:, None]
        return np.where(many[:, None] > 0, here, light)

    def chunk(self, name):
        """What of a group is in the picture, as bake() puts it together."""
        q = self.group == name
        place = self.sheet.place[q].reshape(-1, 2)
        _, first, index = np.unique(np.concatenate([self.I[q].reshape(-1, 1), self.material[q].repeat(3)[:, None], np.round(place * 65535).astype(int)], 1), axis=0, return_index=True, return_inverse=True)
        v = self.I[q].ravel()[first]
        n = len(v)
        return dict(material=self.material[q], index=index.reshape(-1, 3), P=self.V[v, :3], N=unit(self.V[v, 3:6]), worn=self.V[v, 6], open=np.ones(n), light=np.zeros((n, 4)),
                    place=place[first], pictured=np.ones(n))

    def write(self, folder):
        high, wide = self.picture.shape[:2]
        scene = bpy.context.scene
        how = scene.render.image_settings
        how.file_format, how.color_mode, how.color_depth, how.exr_codec = 'OPEN_EXR', 'RGB', '16', 'ZIP'
        scene.view_settings.view_transform = 'Raw'
        for name, rgb, deep in (('Hall3_RegaliaLight.exr', self.picture[..., :3], True),
                                ('Hall3_RegaliaSun.png', np.stack([np.sqrt(np.clip(self.picture[..., 3], 0, 1)), np.clip(self.picture[..., 4], 0, 1), np.zeros((high, wide), 'f4')], 2), False)):
            image = bpy.data.images.new(name, wide, high, alpha=False, float_buffer=deep)
            image.colorspace_settings.name = 'Non-Color'
            image.pixels.foreach_set(np.concatenate([rgb, np.ones((high, wide, 1), 'f4')], 2).astype('f4').ravel())
            path = os.path.join(folder, name)
            if deep:
                image.save_render(path, scene=scene)
            else:
                image.filepath_raw, image.file_format = path, 'PNG'
                image.save()
            say(name, round(os.path.getsize(path) / 1e6, 2), 'MB')


def lent(part, hall, names):
    """Corners of slabs that are missing from the landing (StairHallRegalia.Mends), as the hall's own slabs are, so that nobody can tell them
    apart: their light is in the hall's picture, where the slab south of them has its own, mirrored in the joint between the two; and
    they know how far it is to the joints on their west and south, which the game's shader draws (look3/fine.py). The landing's slabs are
    a metre square and lie on whole metres. Put together like Picture.chunk()."""
    P = part['P'][part['I']]
    flat = P[:, :, [0, 2]]
    middle = flat.mean(1, keepdims=True)
    off = flat - np.floor(middle)
    there = np.concatenate([flat - 2 * off * [0, 1], np.ones((len(P), 3, 1))], 2)
    place = np.full((len(P), 3, 2), np.nan)
    for c in hall:
        if 'M3_Floor' not in c['materials']:
            continue
        I = c['index'][c['material'] == c['materials'].index('M3_Floor')]
        T = c['P'][I]
        q = (c['colour'][I, 3] > 127).all(1) & (np.abs(T[..., 1] - P[..., 1].mean()) < .002).all(1) & (face(T)[1] > 1e-4)
        shares = np.linalg.inv(np.concatenate([T[q][:, :, [0, 2]], np.ones((q.sum(), 3, 1))], 2))
        for k, t in enumerate(there):
            under = np.nonzero((t.mean(0) @ shares > 0).all(1))[0]
            if len(under):
                place[k] = t @ shares[under[0]] @ c['place'][I[q][under[0]]]
    assert not np.isnan(place).any(), part['name'] + ' has no slab south of it'
    n = P.shape[0] * 3
    return dict(material=np.full(len(P), names.index(part['material'])), index=np.arange(n).reshape(-1, 3), P=P.reshape(-1, 3), N=part['N'][part['I']].reshape(-1, 3), worn=np.zeros(n),
                open=np.ones(n), light=np.concatenate([off, np.ones_like(off)], 2).reshape(-1, 4), place=place.reshape(-1, 2), pictured=np.ones(n))


def by_sector(chunk, count=6):
    """What stands all round the hub, in as many pieces as sectors: the game leaves out those the camera does not see."""
    middle = chunk['P'][chunk['index']].mean(1)
    sector = ((np.arctan2(middle[:, 2] - HUB[1], middle[:, 0] - HUB[0]) / (2 * np.pi) + 1) * count).astype(int) % count
    return [dict(chunk, name='%s %d' % (chunk['name'], k + 1), index=chunk['index'][sector == k], material=chunk['material'][sector == k])
            for k in range(count) if (sector == k).any()]


def bake(look, hall, parts, out, samples, only):
    borrowed, parts = [p for p in parts if p['name'] == LENT], [p for p in parts if p['name'] != LENT]
    scene, sun = fresh()
    things = lay_hall(hall, look, False)
    laid = [lay(p['name'], p['P'], p['N'], p['I'], [look.catching(p['material'])], np.zeros(len(p['I']), int))[0] for p in parts]
    gatherer = Gatherer(scene, sun, things + laid)
    chunks = []
    for away in (FAR, NEAR):
        for p, thing in zip(parts, laid):
            thing.hide_render = p['group'] == away
        mine = [p for p in parts if (p['group'] == FAR) == (away == NEAR) and (not only or p['group'] in only)]
        if not mine:
            continue
        skin = Skin(mine, gatherer, samples)
        say(len(skin.I), 'triangles without the', away)
        picture = None
        if away == FAR:
            picture = Picture(skin, gatherer)
            picture.gather(max(4, samples // 10))
            picture.write(os.path.dirname(os.path.abspath(out)))
        skin.grow()
        skin.shed(np.nonzero(skin.inner[skin.I].all(1))[0])
        N, light = skin.fit()
        if picture:
            light = picture.meet(light)
        for name in sorted({p['group'] for p in mine}):
            q = skin.group == name
            # one corner for each point and material
            corners, index = np.unique(skin.I[q] * len(skin.names) + skin.material[q][:, None], return_inverse=True)
            v = corners // len(skin.names)
            chunk = dict(material=skin.material[q], index=index.reshape(-1, 3), P=skin.V[v, :3], N=N[v], worn=skin.V[v, 6], open=light[v, 4], light=light[v, :4],
                         place=np.zeros((len(v), 2)), pictured=np.zeros(len(v)))
            for more in ([picture.chunk(name)] if picture else []) + [lent(p, hall, skin.names) for p in borrowed if p['group'] == name]:
                more['index'] = more['index'] + len(chunk['P'])
                chunk = {k: np.concatenate([chunk[k], more[k]]) for k in chunk}
            chunks.append(dict(chunk, name=name, materials=skin.names, piece=np.full(len(chunk['P']), .5)))
            say(name, len(chunk['index']), 'triangles', len(chunk['P']), 'corners')
    chunks = [piece for c in chunks for piece in (by_sector(c) if c['name'] == ROUND else [c])]
    say('written', round(cfhall.write(out, chunks) / 1e6, 2), 'MB')


if __name__ == '__main__':
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('--still')
    a.add_argument('--look', required=True)
    a.add_argument('--sky', required=True)
    a.add_argument('--out', default='Hall3_Regalia.cfhall')
    a.add_argument('--samples', type=int, default=160)
    a.add_argument('--only', nargs='+', metavar='GROUP', help='these groups alone, to look at a change; the game needs all of them')
    a.add_argument('--check', type=int, metavar='TRIANGLES')
    a = a.parse_args()
    folder = Look(os.path.abspath(a.look), os.path.abspath(a.sky))
    picture = cfhall.read(folder.file('Hall3.cfhall'))
    if a.check:
        check(folder, picture, a.check, a.samples)
    else:
        bake(folder, picture, read_still(a.still), a.out, a.samples, a.only)
