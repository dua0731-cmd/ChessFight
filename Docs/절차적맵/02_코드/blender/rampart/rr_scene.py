"""The first stretch of the rooks' rampart, assembled by rules from generated models (2026-12-03).

  blender -b --factory-startup --python rr_scene.py -- --models <dir> --out <dir> [--yaw name=deg,...] [--up name=x|y,...]
           [--samples 96] [--res 1536x1024] [--save 1] [--views concept,wide] [--tone 1]

What is generated and what is rule:
- Generated (one model each, C:\\cf-art\\gen\\rampart\\a1\\<name>.png -> <models>\\<name>.glb): wall_bay, round_tower, gatehouse,
  siege_ladder, crane, cone_tower, cypress, planter, shrub. Their forms and textures are used as they come.
- Rules (this file): every size and place comes from rr_layout.py, the game's own numbers. A model is turned, scaled
  to the level's size and set down; the wall is the wall_bay repeated along the game's wall lines (every second bay
  mirrored); higher walls are the same bay with its body band stacked; ladders stand at the game's six places with the
  game's lean; trees, shrubs and planters are put where the concept has them.
- Made here, not generated: the ground (a height field with the mound and its ramp), the wall walks behind the
  parapets (flat floors that are hardly seen), the red carpet with its arrows (the route marker, from rr_layout).
A model that is missing from <models> is skipped and printed, so the same script builds with whatever is there.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path += [HERE, r'C:\cf-art\blender\proc']
import rr_layout as L          # noqa: E402
import rr_blockout as RB       # noqa: E402
import pg_render as R          # noqa: E402
import pg_mats                 # noqa: E402

WALLTEX = 'C:/cf-art/gen/rampart/walltex'            # the wall's texture sets; set from --walltex
WALLS = 'stone'                                       # 'stone' (stones laid by rule over the whole wall), 'tex' (free tile material: rejected), 'modules', 'form' (rejected)
GUIDES = r'C:\cf-art\gen\rampart\a1'
# What each model must measure in the level (metres). w = width along the wall, dep = depth, h = height, d = diameter,
# length = longest side. Only the sizes named are forced; the others follow by the same factor.
SIZE = {
    # The bay is 16 cm wider than the pitch: neighbours run into each other and the bevelled ends leave no dark slit.
    'wall_bay': dict(w=L.PITCH, h=L.W1 + L.MERLON_H), 'round_tower': dict(d=12.6, h=L.W1 + 5 + 1.3),
    'gatehouse': dict(w=15.0, dep=12.0, h=L.W1 + L.MERLON_H), 'siege_ladder': dict(length=L.LADDER_L + 0.5),
    'crane': dict(h=11.0), 'cone_tower': dict(h=24.0), 'cypress': dict(h=7.0), 'planter': dict(h=1.7), 'shrub': dict(h=1.5),
    'gate_arch': dict(w=9.0, h=L.W1 + L.MERLON_H), 'cone_roof': dict(d=7.6),
}
CALM, STONE_SAT = 0.45, 0.82          # set from --calm and --stone_sat (clean models need little calming)
# Mean surface colours taken from JY's sheets (05 성벽 for the stone, 03 깃발 연무뜰 for the wood), and which model is what.
ALBEDO = {'stone': '#d3cec7', 'wood': '#a87446'}     # stone: near white for this map (JY 12-03 night: a real medieval castle, not the palace's cream)
MATERIAL = {'wall_bay': 'stone', 'gate_arch': 'stone', 'round_tower': 'stone', 'gatehouse': 'stone', 'siege_ladder': 'wood', 'crane': 'wood'}
# Triangles kept of each generated model (they come with about 200,000; the textures and normal maps carry the detail).
TRIS = {'wall_bay': 60000, 'gate_arch': 60000, 'siege_ladder': 24000, 'crane': 50000, 'cone_roof': 20000, 'cypress': 30000,
        'planter': 30000, 'shrub': 30000, 'round_tower': 80000, 'gatehouse': 120000, 'cone_tower': 80000}


def say(*a):
    print('SCENE', *a, flush=True)


def B(p):
    """Game (x, y up, z north) to Blender (x, y north, z up)."""
    return Vector((p[0], p[2], p[1]))


# ------------------------------------------------------------------ models
def bounds(me):
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    return co.min(axis=0), co.max(axis=0)


def load(path, name, col):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in new:
        if o != ob and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)
    for c in list(ob.users_collection):
        c.objects.unlink(ob)
    col.objects.link(ob)
    ob.name = 'SRC_' + name
    ob.data.name = 'SRC_' + name
    return ob


def prepare(ob, name, yaw, up):
    """Turn the model upright and to the front (-Y), stand it on the ground at the origin, scale it to the level."""
    me = ob.data
    M = Matrix.Identity(4)
    if up == 'pca':
        # A long flat thing that came out leaning (the ladder): its longest direction becomes up, its thinnest
        # direction becomes the front-to-back axis.
        co = np.empty(len(me.vertices) * 3, dtype=np.float64)
        me.vertices.foreach_get('co', co)
        co = co.reshape(-1, 3)[::5]
        w, v = np.linalg.eigh(np.cov((co - co.mean(axis=0)).T))
        thin, longest = v[:, 0], v[:, 2]
        if longest[2] < 0:
            longest = -longest
        if thin[1] < 0:
            thin = -thin
        side = np.cross(thin, longest)
        rot = np.stack([side, thin, longest])               # rows: the new x, y and z axes
        M = Matrix([[*rot[0], 0.0], [*rot[1], 0.0], [*rot[2], 0.0], [0.0, 0.0, 0.0, 1.0]])
        me.transform(M)
        M = Matrix.Identity(4)
    if up == 'x':
        M = Matrix.Rotation(math.radians(-90), 4, 'Y') @ M
    elif up == 'y':
        M = Matrix.Rotation(math.radians(90), 4, 'X') @ M
    M = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ M
    me.transform(M)
    lo, hi = bounds(me)
    me.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    d = hi - lo
    s = SIZE[name]
    if 'length' in s:
        f = s['length'] / max(d)
        fx = fy = fz = f
    elif 'd' in s:
        fx = fy = s['d'] / max(d[0], d[1])
        fz = s['h'] / d[2] if 'h' in s else fx
    else:
        fz = s['h'] / d[2]
        fx = s['w'] / d[0] if 'w' in s else fz
        fy = s['dep'] / d[1] if 'dep' in s else fz
    me.transform(Matrix.Diagonal((fx, fy, fz, 1.0)))
    lo, hi = bounds(me)
    say('model %-13s raw %.2f %.2f %.2f -> %.2f %.2f %.2f (factors %.2f %.2f %.2f)' % (name, *d, *(hi - lo), fx, fy, fz))
    return hi - lo


def thin(ob, tris):
    """Fewer triangles (collapse decimation), the same UVs and materials."""
    now = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if now <= tris * 1.15:
        return
    mod = ob.modifiers.new('thin', 'DECIMATE')
    mod.ratio = tris / now
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.remove(mod)
    old = ob.data
    ob.data = me
    me.name = old.name
    bpy.data.meshes.remove(old)
    say('thin  %-13s %d -> %d triangles' % (ob.name[4:], now, sum(len(p.vertices) - 2 for p in me.polygons)))


def ring(src, dims, radius, col, name, n=None):
    """Rule: a round tower is the wall bay wrapped round a circle. n bays (every second one mirrored), squeezed or
    stretched a little so that they close the ring; the bay's front face lies on the radius, its depth goes inward."""
    n = n or max(4, int(round(2 * math.pi * radius / L.PITCH)))
    pitch = 2 * math.pi * radius / n
    fx = pitch / L.PITCH
    count = len(src.data.vertices)
    co = np.empty(count * 3, dtype=np.float32)
    src.data.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    bm = bmesh.new()
    for i in range(n):
        me = src.data.copy()
        sx = (-fx if i % 2 else fx) * 1.035                  # a little wider than its share: bent bays must overlap at the joints
        s = i * pitch + co[:, 0] * sx
        th = s / radius
        r = radius - (co[:, 1] + dims[1] / 2)
        new = np.stack([r * np.sin(th), -r * np.cos(th), co[:, 2]], axis=1).astype(np.float32)
        me.vertices.foreach_set('co', new.ravel())
        if i % 2:
            me.flip_normals()
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    out = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(out)
    bm.free()
    for m in src.data.materials:
        out.materials.append(m)
    ob = bpy.data.objects.new(name, out)
    col.objects.link(ob)
    return ob


def disc(col, name, radius, z, mat, loc):
    """The flat floor inside a ring of bays (the tower's roof walk)."""
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=0.4, vertices=48, location=(loc[0], loc[1], z - 0.2))
    ob = bpy.context.active_object
    ob.name = name
    ob.data.materials.append(mat)
    for c in list(ob.users_collection):
        c.objects.unlink(ob)
    col.objects.link(ob)
    return ob


def guide_mean(name):
    """Mean colour (linear) of the object in its guide picture: every pixel that is not the white background."""
    p = os.path.join(GUIDES, name + '.png')
    if not os.path.exists(p):
        return None
    im = bpy.data.images.load(p)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(-1, 4)[::7, :3]
    bpy.data.images.remove(im)
    keep = a.min(axis=1) < 0.93
    a = a[keep]
    lin = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    return lin.mean(axis=0)


def tone(ob, name):
    """Bring the model's base colour to its guide picture's mean colour with one gain a channel (models drift)."""
    target = guide_mean(name)
    if target is None:
        return
    for mat in ob.data.materials:
        if not (mat and mat.use_nodes):
            continue
        bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if not bsdf or not bsdf.inputs['Base Color'].is_linked:
            continue
        link = bsdf.inputs['Base Color'].links[0]
        tex = link.from_node
        if tex.type != 'TEX_IMAGE' or not tex.image:
            continue
        w, h = tex.image.size
        px = np.array(tex.image.pixels[:], dtype=np.float32).reshape(-1, 4)[::max(1, (w * h) // 200000)]
        rgb = px[:, :3]
        if tex.image.colorspace_settings.name == 'sRGB':
            rgb = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
        keep = rgb.max(axis=1) > 0.02                      # unused texture space is black
        rgb = rgb[keep]
        kind = MATERIAL.get(name)
        if kind:
            # Stone and wood are brought to the colours measured on JY's sheets (the guide pictures drift peach and
            # orange). The gain is found on the texels of that material only: the bright half for stone (not the
            # iron of a portcullis), the coloured ones for wood (not its iron bands).
            lum = rgb @ np.array([0.2126, 0.7152, 0.0722])
            if kind == 'stone':
                part = rgb[lum >= 0.5 * np.median(lum)]      # all the stone, light and dark blocks alike; not iron or deep joints
            else:
                chroma = (rgb.max(axis=1) - rgb.min(axis=1)) / np.maximum(rgb.max(axis=1), 1e-4)
                part = rgb[chroma > 0.3] if (chroma > 0.3).sum() > 1000 else rgb
            mean = part.mean(axis=0)
            target = np.array(col4(ALBEDO[kind])[:3])
            gain = np.clip(target / np.maximum(mean, 1e-4), 0.4, 4.5)
        else:
            mean = rgb.mean(axis=0)
            y = np.array([0.2126, 0.7152, 0.0722])           # a roof, leaves with flowers: brightness only
            gain = np.full(3, float(np.clip((target * y).sum() / max(float((mean * y).sum()), 1e-4), 0.5, 3.5)))
        mix = mat.node_tree.nodes.new('ShaderNodeMix')
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.inputs['Factor'].default_value = 1.0
        mix.inputs['B'].default_value = (float(gain[0]), float(gain[1]), float(gain[2]), 1.0)
        mat.node_tree.links.new(tex.outputs['Color'], mix.inputs['A'])
        mat.node_tree.links.new(mix.outputs['Result'], bsdf.inputs['Base Color'])
        if kind == 'stone':                                  # the generator's stone is patchy pink and tan: JY's is a calm cream-grey
            hsv = mat.node_tree.nodes.new('ShaderNodeHueSaturation')
            hsv.inputs['Saturation'].default_value = STONE_SAT
            calm = mat.node_tree.nodes.new('ShaderNodeMix')
            calm.data_type = 'RGBA'
            calm.inputs['Factor'].default_value = CALM
            calm.inputs['B'].default_value = (float(target[0]), float(target[1]), float(target[2]), 1.0)
            mat.node_tree.links.new(mix.outputs['Result'], hsv.inputs['Color'])
            mat.node_tree.links.new(hsv.outputs['Color'], calm.inputs['A'])
            mat.node_tree.links.new(calm.outputs['Result'], bsdf.inputs['Base Color'])
            # Only the stone: the dark texels (the iron of a portcullis) keep their own colour. Without this mask the
            # portcullis came out pale (scene5).
            sepv = mat.node_tree.nodes.new('ShaderNodeSeparateColor')
            sepv.mode = 'HSV'
            mat.node_tree.links.new(tex.outputs['Color'], sepv.inputs['Color'])
            stone_v = float(mean.max())                      # this model's stone brightness (linear)
            for node, top in ((calm, CALM), (mix, 1.0)):
                rngv = mat.node_tree.nodes.new('ShaderNodeMapRange')
                rngv.inputs['From Min'].default_value = 0.38 * stone_v
                rngv.inputs['From Max'].default_value = 0.62 * stone_v
                rngv.inputs['To Max'].default_value = top
                mat.node_tree.links.new(sepv.outputs['Blue'], rngv.inputs['Value'])
                mat.node_tree.links.new(rngv.outputs['Result'], node.inputs['Factor'])
        if kind == 'wood':                                   # the gain is for the wood: grey iron keeps its own colour
            sep = mat.node_tree.nodes.new('ShaderNodeSeparateColor')
            sep.mode = 'HSV'
            rng = mat.node_tree.nodes.new('ShaderNodeMapRange')
            rng.inputs['From Min'].default_value = 0.2
            rng.inputs['From Max'].default_value = 0.45
            mat.node_tree.links.new(tex.outputs['Color'], sep.inputs['Color'])
            mat.node_tree.links.new(sep.outputs['Green'], rng.inputs['Value'])
            mat.node_tree.links.new(rng.outputs['Result'], mix.inputs['Factor'])
        say('tone  %-13s texture mean %.2f %.2f %.2f -> target %.2f %.2f %.2f, gain %.2f %.2f %.2f' % (name, *mean, *target, *gain))


def finish(ob, rough=None, metal=0.0):
    for mat in ob.data.materials:
        if not (mat and mat.use_nodes):
            continue
        bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if not bsdf:
            continue
        if rough is not None and not bsdf.inputs['Roughness'].is_linked:
            bsdf.inputs['Roughness'].default_value = rough
        if not bsdf.inputs['Metallic'].is_linked:
            bsdf.inputs['Metallic'].default_value = metal


def put(src, col, name, loc, yaw=0.0, scale=(1.0, 1.0, 1.0), tilt_x=0.0):
    ob = bpy.data.objects.new(name, src.data)
    col.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (tilt_x, 0.0, yaw)
    ob.scale = scale
    return ob


def band(src, z0, z1, name):
    """A copy of the model's mesh between two heights (the body band of a wall bay), set down at z = 0."""
    bm = bmesh.new()
    bm.from_mesh(src.data)
    for z, clear_outer in ((z0, False), (z1, True)):
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, z), plane_no=(0, 0, 1), clear_outer=clear_outer, clear_inner=not clear_outer)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, -z0))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in src.data.materials:
        me.materials.append(m)
    return me


def tall_bay(src, dims, height, col, name):
    """The wall bay grown to another wall height: foot and body up to the parapet, the body band again as often as
    needed, the parapet on top. Returns a new source object (one mesh)."""
    par0 = L.W1 * dims[2] / (L.W1 + L.MERLON_H)            # where the parapet starts on the fitted bay
    foot = 0.9
    pieces = [(band(src, 0.0, par0, name + '_foot'), 0.0)]
    z = par0
    k = 0
    while z < height - 0.05:
        take = min(par0 - foot, height - z)
        pieces.append((band(src, foot, foot + take, '%s_body%d' % (name, k)), z))
        z += take
        k += 1
    pieces.append((band(src, par0, dims[2] + 0.01, name + '_top'), z))
    bm = bmesh.new()
    for me, dz in pieces:
        tmp = bmesh.new()
        tmp.from_mesh(me)
        bmesh.ops.translate(tmp, verts=tmp.verts, vec=(0, 0, dz))
        buf = bpy.data.meshes.new('tmp')
        tmp.to_mesh(buf)
        tmp.free()
        bm.from_mesh(buf)
        bpy.data.meshes.remove(buf)
        bpy.data.meshes.remove(me)
    out = bpy.data.meshes.new(name)
    bm.to_mesh(out)
    bm.free()
    for m in src.data.materials:
        out.materials.append(m)
    ob = bpy.data.objects.new(name, out)
    col.objects.link(ob)
    return ob


# ------------------------------------------------------------------ rule: a wall along a line of the level
def wall_run(src, dims, col, name, p, q, skip0=0.0, skip1=0.0, y=0.0):
    """Bays from p to q (game x, z of the wall's outer face, west to east), every second one mirrored."""
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    n = int(math.floor((length - skip0 - skip1) / L.PITCH + 1e-3))
    start = skip0 + (length - skip0 - skip1 - n * L.PITCH) / 2
    yaw = math.atan2(d.y, d.x)
    inward = Vector((-d.y, d.x))                           # north of the line for a west-to-east line
    for i in range(n):
        s = start + (i + 0.5) * L.PITCH
        c = Vector((p[0], p[1])) + d * s + inward * (dims[1] / 2)
        put(src, col, '%s_%02d' % (name, i), (c.x, c.y, y), yaw, (-1.0 if i % 2 else 1.0, 1.0, 1.0))
    return n


def walk(col, name, p, q, y_top, depth_from, mat, thick=None, inset=0.0):
    """The flat wall walk behind the bays of a run (hardly seen from the ground)."""
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    inward = Vector((-d.y, d.x))
    a = Vector((p[0], p[1])) + inward * depth_from + d * inset
    b = Vector((q[0], q[1])) + inward * depth_from - d * inset
    c = b + inward * ((thick or L.WALL_T) - depth_from)
    e = a + inward * ((thick or L.WALL_T) - depth_from)
    bm = bmesh.new()
    vs = [bm.verts.new((v.x, v.y, z)) for z in (y_top, -1.0) for v in (a, b, c, e)]
    for f in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
        bm.faces.new([vs[i] for i in f])
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    return ob


# ------------------------------------------------------------------ rule: a wall laid course by course (2026-12-03)
# JY on the first Tripo wall, where whole bays were set side by side: "벽 부분이 쭉 이어진거같지 않고 세로로 선이 보여",
# "벽돌이 자연스럽지 않고 저렇게 선이 보이는 부분이 너무 많은데? 이러면 안되지". Every course of a bay ends at the bay's
# two ends, so repeating the bay stacks those ends into one vertical line, and mirroring every second bay made the
# pattern symmetric about it. A mason never puts a joint above a joint. So the bay is no longer the unit: its COURSES are.
def _hist_peaks(vals, weights, lo, hi, step=0.01, floor=0.3, sep=0.3):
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


def bay_kit(src, dims, cap=None, trim=0.14):
    """Cut a generated wall bay into a kit of courses: the plinth, every body course (and its mirror image) and the
    parapet. The cuts follow the bay's own joints, found on the mesh: a joint is where the bevels of two blocks meet,
    so the faces there turn up and down (a horizontal joint) or left and right (a vertical one)."""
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
    # How far forward the wall reaches at each height: the plinth and the parapet stand proud of the body.
    zs = 0.02
    nb = int(H / zs) + 1
    prof = np.full(nb, np.inf)
    np.minimum.at(prof, np.clip((co[:, 2] / zs).astype(int), 0, nb - 1), co[:, 1])
    body_y = float(np.median(prof[int(0.3 * nb):int(0.6 * nb)]))
    back = np.full(nb, -np.inf)
    np.maximum.at(back, np.clip((co[:, 2] / zs).astype(int), 0, nb - 1), co[:, 1])
    back_y = float(np.median(back[int(0.3 * nb):int(0.6 * nb)]))
    thr = (front + body_y) / 2
    near = cen[:, 1] < body_y + 0.25
    m = near & (np.abs(nor[:, 2]) > 0.25) & (np.abs(nor[:, 1]) > 0.2)      # bevel faces: turned up or down, still facing out
    wz = (area * np.abs(nor[:, 2]))[m]
    proud = body_y - front > 0.03
    low = [i for i in range(int(0.3 * nb)) if prof[i] < thr] if proud else []
    high = [i for i in range(int(0.6 * nb), nb) if prof[i] < thr] if proud else []
    z_pl = (max(low) + 1) * zs if low else 0.1 * H
    z_par = min(high) * zs if high else 0.78 * H
    # The joints of the body alone (the plinth's top and the parapet's underside are far bigger faces and would hide them).
    zj = _hist_peaks(cen[m, 2], wz, z_pl + 0.2, z_par - 0.2, floor=0.25, sep=0.35)
    cuts = [z_pl] + zj + [z_par]
    hs = np.diff(cuts)
    med = float(np.median(hs))
    fixed = [cuts[0]]
    for a, b in zip(cuts[:-1], cuts[1:]):                    # a missed joint: split the tall course evenly
        k = max(1, int(round((b - a) / med)))
        fixed += [a + (b - a) * (i + 1) / k for i in range(k)]
    cuts = fixed
    hc = (cuts[-1] - cuts[0]) / (len(cuts) - 1)

    def vjoints(z0, z1):
        mm = near & (np.abs(nor[:, 0]) > 0.25) & (np.abs(nor[:, 1]) > 0.2) & (cen[:, 2] > z0 + 0.1) & (cen[:, 2] < z1 - 0.1)
        return np.array(_hist_peaks(cen[mm, 0], (area * np.abs(nor[:, 0]))[mm], -w / 2 + 0.15, w / 2 - 0.15, floor=0.25, sep=0.3))

    def piece(z0, z1, name, height=None, cut=0.0):
        me_ = band(src, z0, z1, name)
        if height:
            me_.transform(Matrix.Diagonal((1.0, 1.0, height / (z1 - z0), 1.0)))
        if cut:
            # The parapet's band has rounded ends: set side by side they notch the band at every piece. Cut the ends
            # off flat (and close them), so the band runs on as one.
            bm = bmesh.new()
            bm.from_mesh(me_)
            for x, outer in ((-w / 2 + cut, False), (w / 2 - cut, True)):
                geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
                r = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(x, 0, 0), plane_no=(1, 0, 0), clear_outer=outer, clear_inner=not outer)
                edges = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
                if edges:
                    bmesh.ops.edgeloop_fill(bm, edges=edges, mat_nr=1, use_smooth=False)
            bm.to_mesh(me_)
            bm.free()
        mir = me_.copy()
        mir.name = name + '_m'
        mir.transform(Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0)))
        mir.flip_normals()
        j = vjoints(z0, z1)
        return [dict(mesh=me_, joints=j, key=name), dict(mesh=mir, joints=-j[::-1], key=name + '_m')]
    # The walk on top of the wall is the top of the parapet's band (the merlons stand on it): the biggest level face there.
    up = (nor[:, 2] > 0.9) & (cen[:, 2] > z_par + 0.2) & (cen[:, 2] < H - 0.3)
    zw = _hist_peaks(cen[up, 2], area[up], z_par + 0.2, H - 0.3, step=0.02, floor=0.99, sep=0.1)
    band_h = (zw[0] - z_par) if zw else 0.0
    kit = dict(pitch=w, depth=dep, hc=hc, plinth_h=z_pl, parapet_h=H - z_par, band_h=band_h, trim=trim,
               body_in=body_y - front, back_in=dep / 2 - back_y,
               mats=list(src.data.materials) + ([cap] if cap else []),
               plinth=piece(0.0, z_pl, 'KIT_plinth', cut=0.04), parapet=piece(z_par, H + 0.02, 'KIT_parapet', cut=trim), courses=[])
    for i, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):
        kit['courses'] += piece(a, b, 'KIT_course%d' % i, hc)
    say('kit: plinth to %.2f, %d courses of %.2f m (cut at %s), parapet from %.2f, %.2f m high, its band (the walk) %.2f m; vertical joints per course %s' % (
        z_pl, len(cuts) - 1, hc, ' '.join('%.2f' % c for c in cuts), z_par, H - z_par, band_h, [len(c['joints']) for c in kit['courses'][::2]]))
    return kit


def lay_wall(kit, p, q, walk, col, name, seed=1, core=None):
    """A wall of any length and height from the kit: plinth, then as many courses as the height takes, then the parapet.
    Each place in a course gets one of the kit's courses or its mirror image, and each course starts at its own shift;
    both are chosen so that no joint comes to stand over a joint of the course below. The ends are cut flat."""
    rng = random.Random(seed)
    d = Vector((q[0] - p[0], q[1] - p[1]))
    length = d.length
    d.normalize()
    inward = Vector((-d.y, d.x))
    w = kit['pitch'] - 0.012                                 # copies overlap by 12 mm: no slit where two meet
    bm = bmesh.new()
    state = dict(prev=np.zeros(0), last=None)

    def add(me, x, z, sz):
        n0 = len(bm.verts)
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        for v in bm.verts[n0:]:
            v.co.x += x
            v.co.z = z + v.co.z * sz

    def row(variants, z, sz, w=w):
        prev = state['prev']

        def gap(js):
            js = js[(js > 0.0) & (js < length)]
            if len(js) == 0 or len(prev) == 0:
                return 9.9
            return float(np.min(np.abs(js[:, None] - prev[None, :])))
        offs = [rng.random() * w for _ in range(16)]
        o = max(offs, key=lambda o_: gap(np.arange(-1, int(length / w) + 3) * w + o_ - w / 2))
        joints, k = [], -1
        while o + k * w - w / 2 < length:
            xc = o + k * w
            opts = [v for v in rng.sample(variants, min(len(variants), 8)) if v['key'] != state['last']] or variants
            v = max(opts, key=lambda v_: gap(xc + v_['joints']))
            add(v['mesh'], xc, z, sz)
            state['last'] = v['key']
            joints += [xc - w / 2] + list(xc + v['joints'])
            k += 1
        state['prev'] = np.array(sorted(joints))
    row(kit['plinth'], 0.0, 1.0, kit['pitch'] - 0.08 - 0.004)
    base = walk - kit['band_h']                              # the parapet's band ends at the walk level
    rows = max(1, int(round((base - kit['plinth_h']) / kit['hc'])))
    hr = (base - kit['plinth_h']) / rows
    for r in range(rows):
        row(kit['courses'], kit['plinth_h'] + r * hr, hr / kit['hc'])
    row(kit['parapet'], base, 1.0, kit['pitch'] - 2 * kit['trim'] - 0.004)
    for x, outer in ((0.0, False), (length, True)):
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(x, 0, 0), plane_no=(1, 0, 0), clear_outer=outer, clear_inner=not outer)
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for mat in kit['mats']:
        me.materials.append(mat)
    for poly in me.polygons:
        poly.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    col.objects.link(ob)
    at = Vector((p[0], p[1])) + inward * (kit['depth'] / 2)
    ob.location = (at.x, at.y, 0.0)
    ob.rotation_euler = (0.0, 0.0, math.atan2(d.y, d.x))
    if core is not None:                                     # plain stone inside, so a cut end never opens on a void
        fi, bi = kit['body_in'] + 0.14, kit['back_in'] + 0.14     # behind the body's face, not the proud plinth's
        a = Vector((p[0], p[1])) + inward * fi
        b_ = Vector((q[0], q[1])) + inward * fi
        c = b_ + inward * (kit['depth'] - fi - bi)
        e = a + inward * (kit['depth'] - fi - bi)
        cb = bmesh.new()
        vs = [cb.verts.new((v.x, v.y, z)) for z in (base + 0.5 * kit['band_h'], -0.5) for v in (a, b_, c, e)]
        for f in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            cb.faces.new([vs[i] for i in f])
        cme = bpy.data.meshes.new(name + '_core')
        cb.normal_update()
        cb.to_mesh(cme)
        cb.free()
        cme.materials.append(core)
        col.objects.link(bpy.data.objects.new(name + '_core', cme))
    return rows, sum(len(pl.vertices) - 2 for pl in me.polygons)


# ------------------------------------------------------------------ rule: walls from the wall-test modules
# JY 2026-12-03: "제일 중요한 건 저 벽 시험때만큼의 벽 퀄리티가 나와야하고, 표면에 벽돌 패턴이 이상하거나 이어진 부분에 금이
# 보이거나 그런거 없이 자연스러웠으면 좋겠어. 그것만 가능하다면 내가 추천한거 말고 다른 방법을 써도 상관없어".
# The surest way to the wall test's quality is the wall test's own pieces: the four Tripo modules of 2026-11-26
# (wall bay, parapet, pier), cleaned and toned by modkit as they were then. No line shows where two bays meet because
# a pier stands over every joint, as in the test. Here they follow the level's wall lines; the whole assembly is
# scaled as one (never stretched), so the stones keep their own proportions.
LADDER_AT = []          # where the ladders stand along the outer wall (one in each bay), filled by module_walls


def module_walls(col, walk_mat):
    sys.path.insert(0, r'C:\cf-art\blender')
    import modkit as MK
    src = bpy.data.collections.new('COL_ModSource')
    bpy.context.scene.collection.children.link(src)
    MK.DESIGN['pier_plan'], MK.DESIGN['pier_proud'] = 0.92, 0.40
    MK.kit(src, merlons=2, back=False, pitch=4.34)
    MK.fill_pits(depth=0.004, max_area=0.02)
    MK.share_top(corbels=False)
    P, H = MK._plan['P'], MK.DESIGN['height']
    w = L.WALL1
    tower_half = 3.6                                    # how far a round tower covers the wall line on each side of its centre

    def run(name, p, q, walk, storeys=1, clear0=0.0, clear1=0.0, bays=None, turn0=0):
        """Bays from p to q, the ends kept clear by clear0 / clear1 metres (a tower or a gate stands there)."""
        d = Vector((q[0] - p[0], q[1] - p[1]))
        length = d.length
        d.normalize()
        sc = walk / (H * storeys)                        # one scale for width, depth and height
        room = length - clear0 - clear1
        n = bays or max(1, int(round(room / (P * sc))))
        if bays:
            sc_fit = room / (P * n)                      # the bays must fill the room: let the scale follow (a few per cent)
            sc = sc_fit
        mid = Vector((p[0], p[1])) + d * (clear0 + room / 2)
        yaw = math.degrees(math.atan2(d.y, d.x))
        for k in range(storeys):
            root = MK.wall(col, at=(mid.x, mid.y, k * H * sc), yaw=yaw, bays='A' * n, parapet=(k == storeys - 1), piers=True, merlons=2,
                           double=False, name='%s_%d' % (name, k), pier_turns=[(turn0 + 3 * i) % 4 for i in range(n + 1)], mirror=True)
            root.scale = (sc, sc, sc)
        top = H * sc * storeys
        inward = Vector((-d.y, d.x))
        a = Vector((p[0], p[1])) + inward * 0.5
        b_ = Vector((q[0], q[1])) + inward * 0.5
        bm = bmesh.new()                                 # the wall's mass behind the bays: its top is the walk (plain, for now)
        vs = [bm.verts.new((v.x, v.y, z)) for z in (top, -0.5) for v in (a, b_, b_ + inward * 9.5, a + inward * 9.5)]
        for f in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            bm.faces.new([vs[i] for i in f])
        me = bpy.data.meshes.new(name + '_mass')
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        me.materials.append(walk_mat)
        col.objects.link(bpy.data.objects.new(name + '_mass', me))
        start = clear0 + (room - n * P * sc) / 2
        say('modules %-9s %d bays x %.2f m (scale %.3f), %d storey(s), walk at %.2f m' % (name, n, P * sc, sc, storeys, top))
        return [Vector((p[0], p[1])) + d * (start + (i + 0.5) * P * sc) for i in range(n)], top
    # the outer wall, west of the gate: six bays between the tower and the gatehouse, a ladder in each
    centres, top = run('W1_west', w[1], (L.GATE_X0, L.FACE1), L.W1, clear0=tower_half, bays=6)
    LADDER_AT[:] = [(c.x, top) for c in centres]
    run('W1_east', (L.GATE_X1, L.FACE1), w[2], L.W1, clear1=tower_half, bays=4)
    run('W1_wingW', w[0], w[1], L.W1, clear0=tower_half, clear1=tower_half, turn0=1)
    run('W1_wingE', w[2], w[3], L.W1, clear0=tower_half, clear1=tower_half, turn0=2)
    run('W2_west', L.WALL2W[0], L.WALL2W[1], L.W2, storeys=2, clear0=tower_half, turn0=1)
    run('W2_east', L.WALL2E[0], L.WALL2E[1], L.W2, storeys=2, clear1=tower_half, turn0=3)
    run('GT_south', (L.TOWER_X0, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0), L.W2, storeys=2, turn0=2)
    # as in the wall test: dark paint lifted out of the pits, the four modules brought to one tone, the gold kept
    MK.clean_albedo(dark=0.96, lift=1.0)
    MK.match_tone(shift=(-0.002, 0.72, 1.05))
    for k in 'ACD':
        nt = MK._mods[k].mesh.materials[0].node_tree
        for nd in nt.nodes:
            if nd.type == 'NORMAL_MAP':
                nd.inputs['Strength'].default_value = 0.3
    MK.keep_gold()


# ------------------------------------------------------------------ rule: walls as form + a free stylized stone material
# JY 2026-12-03: the result decides (wall-test quality, natural pattern, no line at joins), the method is free; and
# "무료 애셋들을 찾아보고 적용하거나, 그걸 분석해서 참고해도 될 거 같아". The wall face is a rule-made form carrying a seamless
# sculpted stone material from FreeStylized.com as relief tiles (rr_texwall). The parapet is the wall test's own Tripo
# unit at twice its size (one merlon every 4 m, the level's pitch), taken from the prepared wall-test file.
WALL_TEX = 'stone_bricks_wall_05'
WALL_TONE = (1.02, 1.125, 1.172)
STONE_TONE = (1.0, 1.0, 1.0)
BASE_WT = 'C:/cf-art/gen/rampart/texwall/base_walltest.blend'
RAW_HSV = {'SM_Wall_Parapet00': (0.0789, 0.6676, 0.6454), 'SM_Wall_Pier0': (0.0772, 0.6367, 0.6558)}   # modkit log: the pieces' own albedo


def _hsv(rgb):
    r, g, b = rgb
    mx, mn = max(rgb), min(rgb)
    if mx == mn:
        h = 0.0
    elif mx == r:
        h = ((g - b) / (mx - mn)) % 6
    elif mx == g:
        h = (b - r) / (mx - mn) + 2
    else:
        h = (r - g) / (mx - mn) + 4
    return h / 6.0, (0.0 if mx <= 0 else (mx - mn) / mx), mx


def tex_walls(col, walk_mat):
    sys.path.insert(0, r'C:\cf-art\blender')
    import rr_texwall as TW
    stone = tuple(pg_mats.srgb(ALBEDO['stone']))[:3]
    names = ('SM_Wall_Parapet00', 'SM_Wall_Parapet01', 'SM_Wall_Pier0')
    with bpy.data.libraries.load(BASE_WT, link=False) as (have, take):
        take.objects = [n for n in names if n in have.objects]
    got = {o.name: o for o in take.objects if o is not None}
    th, ts, tv = _hsv(stone)
    for nm, (h, s_, v) in RAW_HSV.items():                 # the wall-test pieces brought to this scene's stone
        nd = got[nm].data.materials[0].node_tree.nodes.get('MODKIT_Tone')
        if nd:
            nd.inputs['Hue'].default_value = 0.5 + (th - h)
            nd.inputs['Saturation'].default_value = ts / s_
            nd.inputs['Value'].default_value = tv / v
    units = [got['SM_Wall_Parapet00'].data, got['SM_Wall_Parapet01'].data]
    xs = [v.co.x for v in units[0].vertices]
    unit = max(xs) - min(xs)
    # measured on the first render: the wall came out pinker than the tower beside it; this brings its lit face to the tower's
    wall_stone = tuple(c * f for c, f in zip(stone, WALL_TONE))
    mat = TW.material(WALL_TEX, paint_layer=('C:/cf-art/gen/study/paintdabs/tex_long', 2, 1.0, 0.85, 0.4), stone=wall_stone, hue_keep=0.25)
    w = L.WALL1
    # crenels fall on the ladders: the units' joints stand at the ladders' x (and on the same grid east of the gate)
    runs = (('W1_west', w[1], (L.GATE_X0, L.FACE1), L.W1, L.WALL_T, ((L.LADDERS[0] - w[1][0]) % L.PITCH) - L.PITCH),
            ('W1_east', (L.GATE_X1, L.FACE1), w[2], L.W1, L.WALL_T, ((L.LADDERS[0] - L.GATE_X1) % L.PITCH) - L.PITCH),
            ('W1_wingW', w[0], w[1], L.W1, L.WALL_T, -99.0), ('W1_wingE', w[2], w[3], L.W1, L.WALL_T, -99.0),
            ('W2_west', L.WALL2W[0], L.WALL2W[1], L.W2, L.WALL_T, -99.0), ('W2_east', L.WALL2E[0], L.WALL2E[1], L.W2, L.WALL_T, -99.0),
            ('GT_south', (L.TOWER_X0, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0), L.W2, 16.0, None),
            ('GT_east', (L.TOWER_X1, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0 + 16.0), L.W2, 3.0, None),
            ('GT_west', (L.TOWER_X0, L.TOWER_Z0 + 16.0), (L.TOWER_X0, L.TOWER_Z0), L.W2, 3.0, None))
    jm = flat_mat('RR_joint', '#5f5449', 0.95)              # the dark of a joint, behind the gap between two parapet units
    n_par = 0
    for i, (nm, p, q, top, thick, first) in enumerate(runs):
        TW.build(col, nm, p, q, top, WALL_TEX, mat=mat)    # every run is cut at its two ends: nothing runs on past a corner
        if nm == 'GT_south':                               # the gate tower is one block: its mass stays clear of all three faces
            walk(col, nm + '_walk', p, q, top, 0.12, walk_mat, thick=thick, inset=0.12)
        elif not nm.startswith('GT'):
            walk(col, nm + '_walk', p, q, top, 0.12, walk_mat, thick=thick)
        if first is not None and first < -90:              # no ladders on this run: the left-over is shared by both ends
            length = (Vector((q[0], q[1])) - Vector((p[0], p[1]))).length
            first = (length % L.PITCH) / 2.0 - L.PITCH
        n_par += TW.parapet_run(col, nm, p, q, top, units, L.PITCH, first=first, joint_mat=jm, flip=i)[0]
    for o in got.values():
        bpy.data.objects.remove(o)
    say('texture walls: %s, %d runs, %d parapet units (the wall-test unit of %.2f m at x %.2f)' % (WALL_TEX, len(runs), n_par, unit, L.PITCH / unit))


# ------------------------------------------------------------------ rule: walls whose stones are laid by rule (no tile)
# JY 2026-12-03 evening, on the tiled free material: "벽돌 패턴이 너무 규칙적이고, 크기도 다 똑같고, 타일링되는게 뻔히 보여서
# 징그러울 정도야. 저 벽돌 하나하나가 더 크면 좋겠고 … 절차적 쉐이더로 우리 게임의 그림체와 맞으면서 저정도 퀄리티를 내고싶은데".
# rr_stonewall lays every course and every stone of a whole run by formula (nothing repeats); the parapet stays the wall
# test's Tripo unit. STONE_PAR: bigger stones than the tile had.
STONE_PAR = dict(band=1.4, cell=2.6, length=1.5, min_off=0.30)
PIER_OUT = 0.30                                        # how far a pier's shaft stands out of the wall face (m, at the pier's own scale 1)
STONE_RES = {'W1_west': 0.010, 'W1_east': 0.014, 'W1_wingW': 0.02, 'W1_wingE': 0.02}      # metres between vertices; others 0.028


def stone_walls(col, walk_mat):
    sys.path.insert(0, r'C:\cf-art\blender')
    import numpy as np_
    import rr_stonewall as SW
    import rr_texwall as TW
    stone = tuple(pg_mats.srgb(ALBEDO['stone']))[:3]
    names = ('SM_Wall_Parapet00', 'SM_Wall_Parapet01', 'SM_Wall_Pier0')
    with bpy.data.libraries.load(BASE_WT, link=False) as (have, take):
        take.objects = [n for n in names if n in have.objects]
    got = {o.name: o for o in take.objects if o is not None}
    for o_ in got.values():                               # the wall-test pieces brought to this scene's stone
        for m_ in o_.data.materials:
            SW.retone(m_, stone)
    units = [got['SM_Wall_Parapet00'].data, got['SM_Wall_Parapet01'].data]
    # cleaner faces and clearer painted edges than the palace's cream stone had (reference: Polyart's castle walls)
    mat = SW.material(tuple(c * f for c, f in zip(stone, STONE_TONE)), paint_layer=('C:/cf-art/gen/study/paintdabs/tex_long', 2.4, 0.45, 0.7, 0.3),
                      top=0.19, lip=0.04, joint=0.52)
    jm = flat_mat('RR_joint', '#5f5449', 0.95)
    w = L.WALL1
    runs = (('W1_west', w[1], (L.GATE_X0, L.FACE1), L.W1, L.WALL_T, ((L.LADDERS[0] - w[1][0]) % L.PITCH) - L.PITCH),
            ('W1_east', (L.GATE_X1, L.FACE1), w[2], L.W1, L.WALL_T, ((L.LADDERS[0] - L.GATE_X1) % L.PITCH) - L.PITCH),
            ('W1_wingW', w[0], w[1], L.W1, L.WALL_T, -99.0), ('W1_wingE', w[2], w[3], L.W1, L.WALL_T, -99.0),
            ('W2_west', L.WALL2W[0], L.WALL2W[1], L.W2, L.WALL_T, -99.0), ('W2_east', L.WALL2E[0], L.WALL2E[1], L.W2, L.WALL_T, -99.0),
            ('GT_south', (L.TOWER_X0, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0), L.W2, 16.0, None),
            ('GT_east', (L.TOWER_X1, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0 + 16.0), L.W2, 3.0, None),
            ('GT_west', (L.TOWER_X0, L.TOWER_Z0 + 16.0), (L.TOWER_X0, L.TOWER_Z0), L.W2, 3.0, None))
    n_par = n_pier = 0
    for i, (nm, p, q, top, thick, first) in enumerate(runs):
        d = Vector((q[0] - p[0], q[1] - p[1]))
        length = d.length
        d.normalize()
        out = Vector((d.y, -d.x))                           # the face looks this way

        def ground(sx, p=p, d=d, out=out):                  # ground level just in front of the face, along the run
            return np_.array([ground_height(p[0] + d.x * float(v) + out.x * 0.5, p[1] + d.y * float(v) + out.y * 0.5) for v in sx])
        SW.build(col, nm, p, q, top, mat, seed=11 + 7 * i, res=STONE_RES.get(nm, 0.028),
                 par=dict(STONE_PAR, first=L.MOUND if nm.startswith('W1') else 0.0),      # the mound's top is a bed joint on the outer wall
                 ground=ground if nm.startswith('W1') else None,
                 # the far walls are plain quads with the same stones as pictures (the game's way): a coarse relief grid
                 # cannot hold joints this fine and turned them into wide grey grooves
                 flat=None if nm.startswith('W1') else dict(stone=tuple(c * f for c, f in zip(stone, STONE_TONE)),
                                                           paint_layer=('C:/cf-art/gen/study/paintdabs/tex_long', 2.4, 0.45, 0.7, 0.3), res=0.015,
                                                           top=0.19, lip=0.04, joint=0.52))
        if nm == 'GT_south':                               # the gate tower is one block: its mass stays clear of all three faces
            walk(col, nm + '_walk', p, q, top, 0.16, walk_mat, thick=thick, inset=0.16)
        elif not nm.startswith('GT'):
            walk(col, nm + '_walk', p, q, top, 0.16, walk_mat, thick=thick)
        if first is not None and first < -90:              # no ladders on this run: the left-over is shared by both ends
            first = (length % L.PITCH) / 2.0 - L.PITCH
        n_par += TW.parapet_run(col, nm, p, q, top, units, L.PITCH, first=first, joint_mat=jm, flip=i)[0]
        if nm.startswith('W1'):                            # piers of the wall test along the outer wall: depth and rhythm on a long face
            pier = got['SM_Wall_Pier0'].data
            ys_ = [v.co.y for v in pier.vertices]
            cy = (min(ys_) + max(ys_)) / 2.0
            inw = Vector((-d.y, d.x))
            if nm == 'W1_west':                            # between every second pair of ladders, and after the last
                places = [x - p[0] for x in (L.LADDERS[0] - 2.0, L.LADDERS[2] - 2.0, L.LADDERS[4] - 2.0, L.LADDERS[5] + 2.0)]
            else:
                m = max(1, int(round(length / 8.0)) - 1)
                places = [length * (j + 1) / (m + 1) for j in range(m)]
            for j, s_ in enumerate(places):
                g = float(ground([s_])[0]) if nm.startswith('W1') else 0.0
                ks = (top - g) / 4.5                        # the pier keeps its proportions: on the mound it is the wall test's own size
                ang = (0, 1, 3, 2)[(j + i) % 4] * math.pi / 2.0
                lx, ly = s_ + cy * ks * math.sin(ang), -PIER_OUT * ks + cy * ks - cy * ks * math.cos(ang)
                wp = Vector((p[0], p[1])) + d * lx + inw * ly
                o = bpy.data.objects.new('%s_pier_%d' % (nm, j), pier)
                col.objects.link(o)
                o.location = (wp.x, wp.y, g)
                o.rotation_euler = (0.0, 0.0, math.atan2(d.y, d.x) + ang)
                o.scale = (ks, ks, ks)
                n_pier += 1
    for o in got.values():
        bpy.data.objects.remove(o)
    say('rule-laid stone walls: %d runs, %d parapet units, %d piers' % (len(runs), n_par, n_pier))


# ------------------------------------------------------------------ ground: a height field with the mound and its ramp
def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def ground_height(x, z):
    mz = L.FACE1 - L.MOUND_DEPTH
    up = smooth((z - (mz - 5.0)) / 5.0)
    side = smooth((x - (L.MOUND_X0 - 3.5)) / 3.5) * smooth(((L.MOUND_X1 + 1.6) - x) / 1.6)
    return L.MOUND * up * side


def col4(hexcolour):
    c = tuple(pg_mats.srgb(hexcolour))
    return (c[0], c[1], c[2], 1.0)


def flat_mat(name, colour, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = col4(colour)
    b.inputs['Roughness'].default_value = rough
    return m


def ground(col):
    x0, x1, z0, z1, step = -96.0, 60.0, -30.0, 24.0, 0.6
    nx, nz = int((x1 - x0) / step) + 1, int((z1 - z0) / step) + 1
    bm = bmesh.new()
    grid = [[bm.verts.new((x0 + i * step, z0 + j * step, ground_height(x0 + i * step, z0 + j * step))) for i in range(nx)] for j in range(nz)]
    for j in range(nz - 1):
        for i in range(nx - 1):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    me = bpy.data.meshes.new('RR_ground')
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    # Sand where pawns walk, grass further out: one material, mixed by a soft mask painted from the level's numbers.
    mask = me.color_attributes.new('grass', 'FLOAT_COLOR', 'POINT')
    for v in me.vertices:
        x, z = v.co.x, v.co.y
        far = max(smooth((-44.0 - x) / 7.0), smooth((-16.0 - z) / 3.0), smooth((x - 22.0) / 6.0))   # grass beyond the trodden yard
        g = min(1.0, far + 0.12 * math.sin(x * 0.9) * math.cos(z * 1.1) * far)
        e = smooth(v.co.z / 0.5)                             # green channel: the earth of the mound and its ramp
        mask.data[v.index].color = (g, e, 0.0, 1.0)
    m = bpy.data.materials.new('RR_ground')
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = 0.92
    att = nt.nodes.new('ShaderNodeAttribute')
    att.attribute_name = 'grass'
    noise = nt.nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value = 0.35
    noise.inputs['Detail'].default_value = 3.0
    ramp = nt.nodes.new('ShaderNodeMix')
    ramp.data_type = 'RGBA'
    ramp.inputs['A'].default_value = col4('#e4d1ab')      # the yard's sand, pale cream-beige as in the concept
    ramp.inputs['B'].default_value = col4('#d9c397')
    nt.links.new(noise.outputs['Fac'], ramp.inputs['Factor'])
    sepm = nt.nodes.new('ShaderNodeSeparateColor')
    nt.links.new(att.outputs['Color'], sepm.inputs['Color'])
    earth = nt.nodes.new('ShaderNodeMix')                    # the mound and its ramp: the concept's warmer packed earth
    earth.data_type = 'RGBA'
    earth.inputs['B'].default_value = col4('#d3b580')
    nt.links.new(ramp.outputs['Result'], earth.inputs['A'])
    nt.links.new(sepm.outputs['Green'], earth.inputs['Factor'])
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.inputs['B'].default_value = col4('#7fb04c')       # grass of the concept
    nt.links.new(earth.outputs['Result'], mix.inputs['A'])
    nt.links.new(sepm.outputs['Red'], mix.inputs['Factor'])
    nt.links.new(mix.outputs['Result'], b.inputs['Base Color'])
    bump = nt.nodes.new('ShaderNodeBump')                    # soft unevenness of trodden sand, in the shading only
    bump.inputs['Strength'].default_value = 0.35
    bump.inputs['Distance'].default_value = 0.25
    big = nt.nodes.new('ShaderNodeTexNoise')
    big.inputs['Scale'].default_value = 0.9
    big.inputs['Detail'].default_value = 2.0
    nt.links.new(big.outputs['Fac'], bump.inputs['Height'])
    nt.links.new(bump.outputs['Normal'], b.inputs['Normal'])
    me.materials.append(m)
    ob = bpy.data.objects.new('RR_ground', me)
    col.objects.link(ob)
    return ob


def carpets(col):
    """The route marker of the level: the red carpet and its gold arrows on the ground stretch (from rr_layout)."""
    d = RB.Drawer()
    k = 0
    for s in L.shapes():
        if s.get('tag') == 'way' and s.get('mat') in ('carpet', 'arrow') and s['c'][1] < L.W1 - 0.5 and s['c'][2] < L.FACE1:
            s = dict(s)
            c = s['c']
            k += 1                                           # pieces overlap where the route turns: no two at one height
            s['c'] = (c[0], ground_height(c[0], c[2]) + (c[1] if c[1] < 0.5 else c[1] - L.MOUND) + 0.045 + 0.0005 * k, c[2])
            d.box(s)
    for key, bm in d.bm.items():
        me = bpy.data.meshes.new('RR_way_' + key)
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new('RR_way_' + key, me)
        ob.data.materials.append(RB.material(key))
        col.objects.link(ob)


def banners(col):
    """The two banners on the gatehouse front: flat cloth with the banner of the concept picture on it."""
    p = os.path.join(GUIDES, 'banner_crop.png')
    if not os.path.exists(p):
        return
    m = bpy.data.materials.new('RR_banner')
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = 0.9
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(p)
    nt.links.new(tex.outputs['Color'], b.inputs['Base Color'])
    wood = flat_mat('RR_banner_rod', '#6b4423', 0.6)
    wdt, hgt, top = 1.9, 5.4, L.W1 + 1.2
    for i, x in enumerate((L.GATE_X0 + 1.55, L.GATE_X1 - 1.55)):
        bm = bmesh.new()
        y = 3 * L.K - 0.22
        pts = [(-0.5, 1.0), (0.5, 1.0), (0.5, 0.0), (0.0, 0.14), (-0.5, 0.0)]
        vs = [bm.verts.new((x + u * wdt, y, top - (1.0 - v) * hgt)) for u, v in pts]
        f = bm.faces.new(vs)
        uv = bm.loops.layers.uv.new('UVMap')
        for loop, (u, v) in zip(f.loops, pts):
            loop[uv].uv = (u + 0.5, v)
        me = bpy.data.meshes.new('RR_banner_%d' % i)
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        me.materials.append(m)
        col.objects.link(bpy.data.objects.new('RR_banner_%d' % i, me))
        bpy.ops.mesh.primitive_cylinder_add(radius=0.07, depth=wdt + 0.5, location=(x, y - 0.03, top + 0.05), rotation=(0.0, math.radians(90), 0.0))
        rod = bpy.context.active_object
        rod.name = 'RR_banner_rod_%d' % i
        rod.data.materials.append(wood)
        for c in list(rod.users_collection):
            c.objects.unlink(rod)
        col.objects.link(rod)


# ------------------------------------------------------------------ the scene
def build(models, yaw, up, do_tone):
    sc = bpy.context.scene
    col = bpy.data.collections.new('Rampart')
    sc.collection.children.link(col)
    srcs = bpy.data.collections.new('Sources')
    sc.collection.children.link(srcs)
    src, dim = {}, {}
    for name in SIZE:
        p = os.path.join(models, name + '.glb')
        if not os.path.exists(p):
            say('MISSING', name)
            continue
        ob = load(p, name, srcs)
        dim[name] = prepare(ob, name, yaw.get(name, 0.0), up.get(name, ''))
        thin(ob, TRIS.get(name, 40000))
        if do_tone:
            tone(ob, name)
        finish(ob, rough={'siege_ladder': 0.62, 'crane': 0.62}.get(name, 0.8 if name in ('wall_bay', 'round_tower', 'gatehouse', 'cone_tower', 'planter') else 0.7))
        src[name] = ob
    srcs.hide_render = True                                  # only after thinning: hidden objects are not evaluated
    srcs.hide_viewport = True

    ground(col)
    carpets(col)
    stone = flat_mat('RR_walk', '#d9cab4', 0.85)

    if 'wall_bay' in src:
        bay, bd = src['wall_bay'], dim['wall_bay']
        w = L.WALL1
        if WALLS == 'form':
            # The walls: a simple form pushed along each wall line, with the masonry as a texture and a shader
            # (rr_wallform, rr_walltex). JY 2026-12-03: form by rule, surface by texture; not a repeated bay, not single stones.
            import rr_wallform as F
            wmats = F.materials(WALLTEX)
            ladders = [x - w[1][0] for x in L.LADDERS]
            behind_gate = [L.GATE_X0 - w[1][0] + 2.0 + 4.0 * k for k in range(4)]
            runs = (('W1_main', w[1], w[2], L.W1, L.WALL_T, ladders + behind_gate), ('W1_wingW', w[0], w[1], L.W1, L.WALL_T, ()),
                    ('W1_wingE', w[2], w[3], L.W1, L.WALL_T, ()),
                    ('W2_west', L.WALL2W[0], L.WALL2W[1], L.W2, L.WALL_T, ()), ('W2_east', L.WALL2E[0], L.WALL2E[1], L.W2, L.WALL_T, ()),
                    ('GT_south', (L.TOWER_X0, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0), L.W2, 16.0, ()),
                    ('GT_east', (L.TOWER_X1, L.TOWER_Z0), (L.TOWER_X1, L.TOWER_Z0 + 16.0), L.W2, 3.0, ()),
                    ('GT_west', (L.TOWER_X0, L.TOWER_Z0 + 16.0), (L.TOWER_X0, L.TOWER_Z0), L.W2, 3.0, ()))
            for i, (nm, a_, b_, top, thick, open_at) in enumerate(runs):
                F.build_wall(a_, b_, top, col, nm, wmats, seed=31 + i, thick=thick, open_at=open_at)

    if WALLS == 'modules':
        module_walls(col, flat_mat('RR_walk', '#d9cab4', 0.85))
    if WALLS == 'tex':
        tex_walls(col, stone)
    if WALLS == 'stone':
        stone_walls(col, stone)

    # Round towers: the generated tower when there is one, otherwise the rule (the wall bay wrapped round a circle).
    if 'round_tower' in src:
        for i, (x, z, r, top) in enumerate(L.TOWERS[:4]):
            f = (2 * r) / dim['round_tower'][0]
            put(src['round_tower'], col, 'tower_%d' % i, (x, z, 0.0), 0.6 * i, (f, f, (top + 1.3) / dim['round_tower'][2]))
    elif 'wall_bay' in src:
        made = {}
        for i, (x, z, r, top) in enumerate(L.TOWERS[:4]):
            key = (round(r, 2), round(top, 2))
            if key not in made:
                tb = tall_bay(src['wall_bay'], dim['wall_bay'], top, srcs, 'SRC_bay_h%d' % int(top * 10))
                made[key] = ring(tb, dim['wall_bay'], r, srcs, 'SRC_ring_%d_%d' % (int(r * 10), int(top * 10)))
                say('tower by rule: radius %.1f, top %.1f, %d triangles' % (r, top, sum(len(p.vertices) - 2 for p in made[key].data.polygons)))
            put(made[key], col, 'tower_%d' % i, (x, z, 0.0), 0.5 * i)
            disc(col, 'tower_roof_%d' % i, r - 0.7, top, stone, (x, z))
    # Towers with a cone roof behind (the look of the concept; their exact places are not gameplay).
    cones = ((-66.0, 81.0, 1.0), (-22.0, 66.0, 0.85), (22.0, 57.0, 0.85), (66.0, 75.0, 1.0), (-42.0, 100.0, 1.2), (6.0, 106.0, 1.25))
    if 'cone_tower' in src:                                  # the generated tower as it is: one scale, its own proportions
        for i, (x, z, s) in enumerate(cones):
            put(src['cone_tower'], col, 'cone_%d' % i, (x, z, 0.0), 0.9 * i, (s * 1.15, s * 1.15, s * 1.15))
    elif 'wall_bay' in src and 'cone_roof' in src:
        tb = tall_bay(src['wall_bay'], dim['wall_bay'], 19.0, srcs, 'SRC_bay_h190')
        drum = ring(tb, dim['wall_bay'], 4.4, srcs, 'SRC_ring_cone')
        for i, (x, z, s) in enumerate(cones):
            put(drum, col, 'cone_drum_%d' % i, (x, z, 0.0), 0.9 * i, (s, s, s))
            put(src['cone_roof'], col, 'cone_roof_%d' % i, (x, z, 19.2 * s), 0.9 * i, (s, s, s))
    # The gatehouse: the generated block when there is one, otherwise the rule (wall bays round a rectangle, the
    # generated arch piece in the middle of the front).
    if 'gatehouse' in src:
        put(src['gatehouse'], col, 'gatehouse', ((L.GATE_X0 + L.GATE_X1) / 2, (3 * L.K + L.FACE1) / 2, 0.0))
        banners(col)
    elif 'wall_bay' in src and 'gate_arch' in src:
        bay, bd, ga, gd = src['wall_bay'], dim['wall_bay'], src['gate_arch'], dim['gate_arch']
        zf = 3 * L.K
        put(ga, col, 'gate_arch', ((L.GATE_X0 + L.GATE_X1) / 2, zf + gd[1] / 2, 0.0))
        side_w = (L.GATE_X1 - L.GATE_X0 - gd[0]) / 2 + 0.3
        for i, x in enumerate((L.GATE_X0 + side_w / 2 - 0.12, L.GATE_X1 - side_w / 2 + 0.12)):
            put(bay, col, 'gate_front_%d' % i, (x, zf + bd[1] / 2, 0.0), 0.0, ((-1.0 if i else 1.0) * side_w / bd[0], 1.0, 1.0))
        wall_run(bay, bd, col, 'gate_west', (L.GATE_X0, L.FACE1), (L.GATE_X0, zf))
        wall_run(bay, bd, col, 'gate_east', (L.GATE_X1, zf), (L.GATE_X1, L.FACE1))
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=((L.GATE_X0 + L.GATE_X1) / 2, (zf + L.FACE1) / 2 + 0.6, L.W1 / 2 - 0.5))
        roof = bpy.context.active_object
        roof.name = 'RR_gate_roof'
        roof.scale = (L.GATE_X1 - L.GATE_X0 - 2.6, L.FACE1 - zf - 1.4, L.W1 + 1.0)
        roof.data.materials.append(stone)
        for c in list(roof.users_collection):
            c.objects.unlink(roof)
        col.objects.link(roof)
        banners(col)
    if 'siege_ladder' in src:
        lean = math.radians(90.0 - L.LEAN)
        spots = [x for x, _ in LADDER_AT] or L.LADDERS
        for i, x in enumerate(spots):
            jit = (0.035, -0.02, 0.0, 0.03, -0.035, 0.015)[i]
            ob = put(src['siege_ladder'], col, 'ladder_%d' % i, (x, L.LADDER_FOOT_Z - 0.25, L.MOUND - 0.1), (0.05, -0.04, 0.02, -0.03, 0.04, -0.02)[i],
                     (1.0, 1.0, (1.0, 1.0, 0.94, 1.0, 1.0, 1.0)[i]), -(lean + jit))
            ob.rotation_mode = 'XYZ'
    if 'crane' in src:
        for i, x in enumerate((L.ROOK_CRANE_X, L.KNIGHT_CRANE_X)):
            put(src['crane'], col, 'crane_%d' % i, (x, L.wall2_face(x) + 5.0, L.W2), math.radians(-75 - 30 * i))    # the jib (the model's +Y) swings out to the east
    if 'cypress' in src:
        for i, (x, z, s) in enumerate(((-34.0, 10.5, 1.0), (-36.5, 8.5, 1.15), (-38.5, 11.5, 0.9), (-45.5, 12.5, 1.0), (-49.0, 15.0, 1.1), (18.5, 13.5, 1.0), (-70.0, 30.0, 1.1), (-60.0, 22.0, 0.95))):
            put(src['cypress'], col, 'cypress_%d' % i, (x, z, ground_height(x, z) - 0.1), 1.3 * i, (s, s, s))
    if 'shrub' in src:
        for i, (x, z, s) in enumerate(((-32.6, 7.6, 1.2), (-35.0, 6.2, 0.95), (-31.2, 5.6, 0.8), (-0.9, 3.4, 1.1), (-41.0, 13.0, 1.0), (16.2, 5.0, 1.1))):
            put(src['shrub'], col, 'shrub_%d' % i, (x, z, ground_height(x, z) - 0.08), 0.8 * i, (s, s, s))
    if 'planter' in src:
        for i, x in enumerate((L.GATE_X0 + 1.3, L.GATE_X1 - 1.3)):
            put(src['planter'], col, 'planter_%d' % i, (x, 3 * L.K - 1.1, 0.0), 1.57 * i)
    return col


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    arg = dict(zip(argv[0::2], argv[1::2]))
    models, out = arg['--models'], arg['--out']
    yaw = {k: float(v) for k, v in (kv.split('=') for kv in arg.get('--yaw', '').split(',') if kv)}
    up = dict(kv.split('=') for kv in arg.get('--up', '').split(',') if kv)
    w, h = (int(v) for v in arg.get('--res', '1536x1024').split('x'))
    os.makedirs(out, exist_ok=True)

    global CALM, STONE_SAT, WALLTEX, WALLS, WALL_TEX
    WALLS = arg.get('--walls', WALLS)
    WALL_TEX = arg.get('--wall_tex', WALL_TEX)
    WALLTEX = arg.get('--walltex', WALLTEX)
    CALM, STONE_SAT = float(arg.get('--calm', '0.45')), float(arg.get('--stone_sat', '0.82'))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    col = build(models, yaw, up, arg.get('--tone', '1') == '1')

    sc.world = pg_mats.world(top='#4f9cec', horizon='#cfe6fb', ground='#b9ad98', light=0.62, seen=1.0)
    # The concept's light: the sun stands in the south-east, so the wall's face is lit and shadows fall to the left.
    elev, azim, power = (float(v) for v in arg.get('--sun', '40,122,4.7').split(','))
    R.sun('Sun', elev, azim, power, colour=(1.0, 0.95, 0.86), angle_deg=1.6, col=col)
    R.cycles(w, h, samples=int(arg.get('--samples', '96')), exposure=0.0, bounces=4)
    if arg.get('--cpu') == '1':                              # while the local generator holds the graphics card
        sc.cycles.device = 'CPU'
    views = {
        # The concept's camera: rr_blockout's q2_glacis, cropped to the frame of the approved picture (c6\q2_glacis_s4).
        'concept': (B((9.0, 7.5, -15.0)), B((-15.0, 2.0, 13.0)), 24.0 * 1536 / 1236 * 1.12, 0.135),
        'wide': (B((9.0, 7.5, -15.0)), B((-15.0, 2.0, 13.0)), 24.0, 0.0),
        'eye': (B((-4.5, 1.8, -5.5)), B((-17.0, 4.0, 15.0)), 20.0, 0.0),         # a pawn's eye on the carpet before the ramp
        'west': (B((-46.0, 4.0, -5.0)), B((-2.0, 3.5, 13.0)), 26.0, 0.0),        # from the west end, along the wall to the gatehouse
        'mound': (B((-24.5, 2.65, 9.6)), B((-9.0, 4.4, 16.5)), 22.0, 0.0),      # a pawn on the mound, right in front of the ladders
        'foot': (B((-12.0, 2.6, 13.6)), B((-17.5, 4.2, 16.5)), 24.0, 0.0),      # at the wall's foot between two ladders
        'walk': (B((-31.0, 7.15, 22.5)), B((-14.0, 6.9, 18.3)), 22.0, 0.0),      # a pawn on the wall walk, along the parapet
    }
    for v in [x for x in arg.get('--views', 'concept').split(',') if x]:
        pos, tgt, lens, shift = views[v]
        cam = R.camera(v, tuple(pos), tuple(tgt), lens=lens, col=col)
        cam.data.shift_x = shift
        sc.camera = cam
        R.render(os.path.join(out, v + '.png'))
        R.post(os.path.join(out, v + '.png'), os.path.join(out, v + '_post.png'), bloom=0.16, threshold=0.82, sigma=12.0, saturation=1.06)
        say('rendered', v)
    if arg.get('--save') == '1':
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'rampart_scene.blend'))
        say('saved')


if __name__ == '__main__':
    main()
