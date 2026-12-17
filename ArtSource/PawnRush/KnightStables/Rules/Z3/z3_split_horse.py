"""Split the generated saddled horse (A01) into the three pieces the bucking code moves (NOTES.md section 2).

  blender -b --factory-startup --python z3_split_horse.py -- --fbx <model.fbx> --out <dir> [--render 1] [--stretch 1.25]

The script measures rather than assumes the model's frame:
  1. turn it so its own +X runs rump -> head (the knight's frame in KnightStablesBuilder.Devices.cs BuckingRows);
  2. scale so the saddle seat's top is at KN_BACK_H (1.9 m, the judgment box's top the riders stand on);
  3. put the origin at the front hooves (the code's pivot);
  4. cut it by faces into body (barrel, legs, tail, saddle), neck + head (pivot = the withers, NECK_PIVOT) and ears
     (their own material, the one that turns red);
  5. write <out>/Z3_A01_saddled_horse_split.fbx (three objects, pivots set) and check pictures (rest, bucking).
Faces go to a piece by their centre: the seams stay open, hidden under the neighbouring piece when it moves a little.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import z3_layout as L  # noqa: E402


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    opt = {'render': '1'}
    for i in range(0, len(a) - 1, 2):
        opt[a[i].lstrip('-')] = a[i + 1]
    return opt


def verts(ob):
    return [ob.matrix_world @ v.co for v in ob.data.vertices]


def box(vs):
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return lo, hi


def apply(ob, m):
    ob.data.transform(m @ ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)


def main():
    opt = args()
    opt['out'] = os.path.abspath(opt['out'])   # Blender reads a relative render path from the drive's root
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=opt['fbx'])
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.parent = None
    for o in list(bpy.context.scene.objects):
        if o != ob:
            bpy.data.objects.remove(o)
    apply(ob, Matrix.Identity(4))

    # 1. the long horizontal axis is the horse's; the head is the higher end (held up)
    vs = verts(ob)
    lo, hi = box(vs)
    ax = 0 if (hi.x - lo.x) > (hi.y - lo.y) else 1
    mid = (lo[ax] + hi[ax]) / 2
    front = max(v.z for v in vs if v[ax] > mid)
    back = max(v.z for v in vs if v[ax] <= mid)
    sign = 1.0 if front > back else -1.0
    ang = {(0, 1.0): 0.0, (0, -1.0): math.pi, (1, 1.0): -math.pi / 2, (1, -1.0): math.pi / 2}[(ax, sign)]
    apply(ob, Matrix.Rotation(ang, 4, 'Z'))

    # 2. the saddle seat's top: the highest point near the middle of the barrel (40-55 % from the tail), on the spine
    vs = verts(ob)
    lo, hi = box(vs)
    length, cy = hi.x - lo.x, (lo.y + hi.y) / 2
    seat = max(v.z for v in vs if lo.x + 0.40 * length < v.x < lo.x + 0.55 * length and abs(v.y - cy) < 0.15)
    k = L.KN_BACK_H / (seat - lo.z)
    apply(ob, Matrix.Diagonal((k, k, k, 1.0)) @ Matrix.Translation(Vector((0.0, -cy, -lo.z))))

    # 3. the front hooves: the lowest verts in the front half; their mean x is the pivot
    vs = verts(ob)
    lo, hi = box(vs)
    length = hi.x - lo.x
    feet = [v for v in vs if v.z < 0.12 and v.x > lo.x + 0.5 * length]
    fx = sum(v.x for v in feet) / len(feet)
    apply(ob, Matrix.Translation(Vector((-fx, 0.0, 0.0))))
    # stretch behind the front feet only (the user 12-11: "모델 길이를 늘려"): the generated horse's rump ends about 2.0 m
    # behind its front feet, the judgment box at KN_LENGTH 2.6; the head and the chest keep their shape
    stretch = float(opt.get('stretch', '1.25'))
    for v in ob.data.vertices:
        if v.co.x < 0.0:
            v.co.x *= stretch
    ob.data.update()
    vs = verts(ob)
    lo, hi = box(vs)
    rear = [v for v in vs if v.z < 0.12 and v.x < lo.x + 0.5 * (hi.x - lo.x)]
    rear_x = sum(v.x for v in rear) / len(rear)

    # 4. cut: neck + head = before a plane through the withers pivot, tilted 30 degrees from upright toward the head;
    #    ears = the top of the head piece
    px, pz = L.NECK_PIVOT
    n = Vector((math.sin(math.radians(30)), 0.0, math.cos(math.radians(30))))
    p0 = Vector((px, 0.0, pz))
    # the ears: around the highest point (an ear tip), not the mane's top behind them
    tip = max(vs, key=lambda v: v.z)
    ear_z, ear_x = tip.z - 0.22, tip.x
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    part = []
    for f in bm.faces:
        c = f.calc_center_median()
        if (c - p0).dot(n) > 0.0 and c.x > px - 0.6:
            part.append(2 if (c.z > ear_z and abs(c.x - ear_x) < 0.13) else 1)
        else:
            part.append(0)
    bm.free()
    pieces = {}
    for i, nm in enumerate(['body', 'neck_head', 'ears']):
        b2 = bmesh.new()
        b2.from_mesh(me)
        b2.faces.ensure_lookup_table()
        bmesh.ops.delete(b2, geom=[f for f in b2.faces if part[f.index] != i], context='FACES')
        m2 = me.copy()
        b2.to_mesh(m2)
        b2.free()
        o2 = bpy.data.objects.new('Z3_A01_saddled_horse_' + nm, m2)
        bpy.context.scene.collection.objects.link(o2)
        pieces[nm] = o2
    bpy.data.objects.remove(ob)
    head, ears, body = pieces['neck_head'], pieces['ears'], pieces['body']
    head.data.transform(Matrix.Translation(Vector((-px, 0.0, -pz))))
    head.location = Vector((px, 0.0, pz))
    head.parent = body
    ears.data.transform(Matrix.Translation(Vector((-px, 0.0, -pz))))
    ears.parent = head
    if ears.data.materials:
        em = ears.data.materials[0].copy()
        em.name = 'MAT_Z3_A01_ears'
        ears.data.materials[0] = em

    print('Z3 horse: scale %.3f; seat %.2f m; ears tip %.2f m; nose %.2f m before the front feet; tail %.2f m behind them; '
          'rear feet %.2f m behind; width %.2f m' % (k, L.KN_BACK_H, hi.z, hi.x, -lo.x, -rear_x, hi.y - lo.y))
    print('Z3 horse pieces (faces):', {nm: len(o.data.polygons) for nm, o in pieces.items()})
    os.makedirs(opt['out'], exist_ok=True)
    out_fbx = os.path.join(opt['out'], 'Z3_A01_saddled_horse_split.fbx')
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, path_mode='RELATIVE', apply_unit_scale=True)
    print('Z3 wrote', out_fbx)

    if opt['render'] == '1':
        cols = {'body': (0.85, 0.55, 0.3, 1), 'neck_head': (0.3, 0.6, 0.9, 1), 'ears': (0.95, 0.15, 0.15, 1)}
        for nm, o in pieces.items():
            m = bpy.data.materials.new('CHECK_' + nm)
            m.use_nodes = True
            m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = cols[nm]
            o.data.materials.clear()
            o.data.materials.append(m)
        sc = bpy.context.scene
        sc.render.engine = 'CYCLES'
        sc.cycles.device = 'CPU'
        sc.cycles.samples = 16
        sc.render.resolution_x, sc.render.resolution_y = 1200, 700
        world = bpy.data.worlds.new('W')
        world.use_nodes = True
        world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.8, 0.85, 0.9, 1)
        sc.world = world
        sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
        sun.data.energy = 3.0
        sun.rotation_euler = (math.radians(40), 0, math.radians(30))
        sc.collection.objects.link(sun)
        # the judgment box, as a thin frame, to compare
        jb = bpy.data.objects.new('judge', bpy.data.meshes.new('judge'))
        b3 = bmesh.new()
        bmesh.ops.create_cube(b3, size=1.0, matrix=Matrix.Translation(Vector((-L.KN_LENGTH / 2, 0, L.KN_BACK_H / 2)))
                              @ Matrix.Diagonal((L.KN_LENGTH, 2 * L.KN_HALF_W, L.KN_BACK_H, 1)))
        b3.to_mesh(jb.data)
        b3.free()
        jb.modifiers.new('w', 'WIREFRAME').thickness = 0.02
        sc.collection.objects.link(jb)
        jb.parent = body
        cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = 5.0
        cam.location = (-0.8, -8.0, 1.7)
        cam.rotation_euler = (math.radians(90), 0, 0)
        sc.collection.objects.link(cam)
        sc.camera = cam
        sc.render.filepath = os.path.join(opt['out'], 'split_check_rest.png')
        bpy.ops.render.render(write_still=True)
        body.rotation_euler = (0.0, math.radians(L.BUCK_DEG), 0.0)   # rump up about the front feet
        head.rotation_euler = (0.0, math.radians(25), 0.0)           # head bowed
        sc.render.filepath = os.path.join(opt['out'], 'split_check_buck.png')
        bpy.ops.render.render(write_still=True)
        print('Z3 check pictures in', opt['out'])


main()
