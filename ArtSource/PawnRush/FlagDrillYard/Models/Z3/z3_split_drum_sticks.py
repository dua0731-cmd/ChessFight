"""Z3_A04 band drummer: part the drumsticks' tips from the drum before rigging (R1080 12-13, the rip seams).

The kit made the drummer in one piece, the two stick tips resting on the drum's top. The rig's "rip" cut them apart along
the mesh's own triangles, so when a stick rose the drum showed a ragged, filled hole where its tip had been (and the tip a
ragged end). This cuts both tips off the drum on one flat plane, the drum's top (DRUM_TOP of H above the foot, the same
line as the drummer's rig regions: hips below it, the stick boxes above), only inside a box round each tip, and closes
each side flat: the drum gets a level patch of its own top, the tip a flat end. The rig then needs no cut there.

Run it on the drummer's folder after z3_restore_people.py (which writes the unsplit <asset>.fbx); running it twice
changes nothing more:

  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python z3_split_drum_sticks.py -- [folder]
"""
import os
import sys

import bpy
import bmesh
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ASSET = 'Z3_A04_band_drummer'
DRUM_TOP = 0.407                       # fraction of H: the rig regions' hips / stick line
TIP_BOX = (0.0, 0.15, -0.32, -0.05)    # |x| 0 - 0.15, y -0.32 - -0.05 (front), fractions of H about the bbox middle
EPS = 1e-5


def main():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    folder = a[0] if a else os.path.join(HERE, ASSET)
    path = os.path.join(folder, ASSET + '.fbx')
    bpy.ops.wm.read_factory_settings(use_empty=True)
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
    me = ob.data
    vs = [v.co for v in me.vertices]
    H = max(v.z for v in vs) - min(v.z for v in vs)
    cx = (max(v.x for v in vs) + min(v.x for v in vs)) / 2
    cy = (max(v.y for v in vs) + min(v.y for v in vs)) / 2
    z0 = min(v.z for v in vs)
    zc = z0 + DRUM_TOP * H

    def in_box(co):
        x, y = abs(co.x - cx) / H, (co.y - cy) / H
        return TIP_BOX[0] <= x <= TIP_BOX[1] and TIP_BOX[2] <= y <= TIP_BOX[3]

    bm = bmesh.new()
    bm.from_mesh(me)
    faces = [f for f in bm.faces if all(in_box(v.co) for v in f.verts)
             and min(v.co.z for v in f.verts) < zc - EPS and max(v.co.z for v in f.verts) > zc + EPS]
    geom = list({e for f in faces for e in f.edges}) + faces + list({v for f in faces for v in f.verts})
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, zc), plane_no=(0, 0, 1))
    # the edges now lying on the plane inside the boxes, between a face above and a face below: cut them
    cut = []
    for e in bm.edges:
        if len(e.link_faces) != 2 or not all(abs(v.co.z - zc) < EPS and in_box(v.co) for v in e.verts):
            continue
        sides = []
        for f in e.link_faces:
            mz = sum(v.co.z for v in f.verts) / len(f.verts)
            sides.append(mz > zc)
        if sides[0] != sides[1]:
            cut.append(e)
    if not cut:
        print('z3_split_drum_sticks: nothing to cut (already split?)')
        bm.free()
        return
    res = bmesh.ops.split_edges(bm, edges=cut)
    split = set(res['edges']) | set(cut)
    rim = [e for e in bm.edges if e.is_boundary and e in split]
    # each closed loop: one side's hole; fill it flat on the plane
    filled = []
    seen = set()
    for e in rim:
        if e in seen:
            continue
        loop, todo = [], [e]
        seen.add(e)
        while todo:
            x = todo.pop()
            loop.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y not in seen and y.is_boundary and y in split:
                        seen.add(y)
                        todo.append(y)
        filled += bmesh.ops.holes_fill(bm, edges=loop, sides=0)['faces']
    if filled:
        filled = bmesh.ops.triangulate(bm, faces=filled)['faces']
        uv = bm.loops.layers.uv.active
        fset = set(filled)
        if uv is not None:              # each cap takes its own rim's picture (the drum top, the stick)
            for f in filled:
                for lp in f.loops:
                    own = [o[uv].uv for o in lp.vert.link_loops if o.face not in fset]
                    if own:
                        lp[uv].uv = sum(own, Vector((0, 0))) / len(own)
        bmesh.ops.recalc_face_normals(bm, faces=filled)
    bm.to_mesh(me)
    bm.free()
    me.update()
    print('z3_split_drum_sticks: %d edges cut, %d cap triangles, plane z %.3f m (H %.3f)' % (len(cut), len(filled), zc - z0, H))
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', path_mode='RELATIVE', bake_anim=False)


main()
