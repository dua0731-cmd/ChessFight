"""z2_motion_check.py - does a Z2 person's clip slide? Measures it on the skinned mesh and draws it in the world.

    blender -b --factory-startup --python z2_motion_check.py -- <model folder> <clip> <travel x,y,z m/s> [--frames 10]
            [--view side|front|back] [--rows 0.5,0.6,0.28] [--res 360] [--out name]

R1080 (12-13). Loads <asset>_rigged.fbx (fdy_rig.py's) and plays <clip> while the object is carried at the travel
speed, as C# carries it in the game (the bearer: 0,-1.8,0 - south is the figure's front; the climber: 0,0,1.0). Then:
  * slip: for the feet (march) or the hands and feet (climb) - the skinned vertices of each foot / hand bone - the
    world speed of the lowest (or the netmost) part while it is in contact. A planted foot or a gripping hand should
    read ~0 m/s. Written to <asset>_<clip>_check.json and printed.
  * a film strip <asset>_<clip>_check.jpg: frames side by side from a camera fixed in the world, ground ticks every
    0.25 m (or the net's rows for a climb), so a planted foot stays on its tick while the body passes over it.
"""
import bpy
import json
import math
import os
import sys
from mathutils import Vector


def args():
    a = sys.argv[sys.argv.index('--') + 1:]
    o = {'folder': a[0], 'clip': a[1], 'travel': a[2], 'frames': '10', 'view': 'side', 'rows': '', 'res': '360', 'out': '',
         'table': '0'}
    for i in range(3, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def main():
    o = args()
    folder = os.path.abspath(o['folder'])
    asset = os.path.basename(folder.rstrip('\\/'))
    travel = Vector([float(c) for c in o['travel'].split(',')])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = 30
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, asset + '_rigged.fbx'))
    rig = next(x for x in bpy.data.objects if x.type == 'ARMATURE')
    mesh = next(x for x in bpy.data.objects if x.type == 'MESH')
    act = next(a for a in bpy.data.actions if a.name.split('|')[-1] == o['clip'])
    rig.animation_data_create()
    rig.animation_data.action = act
    f0, f1 = (int(round(v)) for v in act.frame_range)
    n = f1 - f0                      # a loop's last frame is its first
    # the object C# carries: an empty over the rig (the takes key the rig object itself, so it cannot be moved directly)
    carrier = bpy.data.objects.new('carrier', None)
    sc.collection.objects.link(carrier)
    rig.parent = carrier
    base = Vector()
    rig_obj, rig = rig, carrier
    names = {g.index: g.name for g in mesh.vertex_groups}
    owner = {}
    for v in mesh.data.vertices:
        if v.groups:
            g = max(v.groups, key=lambda g: g.weight)
            if g.weight > 0.6:
                owner.setdefault(names[g.group], []).append(v.index)
    climb = travel.z > 0
    parts = ['hand.L', 'hand.R', 'foot.L', 'foot.R'] if climb else ['foot.L', 'foot.R']
    track = {p: [] for p in parts}
    verts = {}
    for k in range(n + 1):
        f = f0 + k
        t = k / 30.0
        sc.frame_set(f)
        rig.location = base + travel * t
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        ev = mesh.evaluated_get(dg)
        me = ev.to_mesh()
        mw = ev.matrix_world
        for p in parts:
            pts = [mw @ me.vertices[i].co for i in owner.get(p, [])]
            if not pts:
                continue
            verts.setdefault(p, []).append(pts)
            if climb and p.startswith('hand'):
                key = min(pts, key=lambda q: q.y)        # the fist's netmost point (the net is at -y)
                c = sum(pts, Vector()) / len(pts)
                track[p].append((t, c, key.y))
            else:
                lo = min(q.z for q in pts)
                sole = [q for q in pts if q.z < lo + 0.01]
                c = sum(sole, Vector()) / len(sole)
                track[p].append((t, c, lo))
        ev.to_mesh_clear()
        if o.get('table') == '1':
            print('  f%02d ' % k + '  '.join('%s key%+.3f c(%+.3f %+.3f)' % (p, track[p][-1][2], track[p][-1][1].y, track[p][-1][1].z) for p in parts if track[p]))
    report = {'asset': asset, 'clip': o['clip'], 'travel_m_s': list(travel), 'frames': n, 'parts': {}}
    for p, rows in track.items():
        if len(rows) < 2:
            continue
        if climb and p.startswith('hand'):
            near = min(r[2] for r in rows)
            contact = [r[2] < near + 0.03 for r in rows]
        else:
            ground = min(r[2] for r in rows)
            contact = [r[2] < ground + 0.012 for r in rows]
        slips = []
        vv = verts[p]
        for i in range(1, len(rows)):
            if climb and p.startswith('hand'):
                if contact[i] and contact[i - 1]:
                    slips.append((rows[i][1] - rows[i - 1][1]).length * 30.0)
                continue
            # a sole vertex on the ground in both frames should not move: the median of their moves
            moved = sorted((b - a).length for a, b in zip(vv[i - 1], vv[i]) if a.z < 0.012 and b.z < 0.012)
            if len(moved) >= 3:
                slips.append(moved[len(moved) // 2] * 30.0)
                contact[i] = True
        report['parts'][p] = {'contact_frames': sum(contact), 'max_slip_m_s': round(max(slips), 3) if slips else None,
                              'mean_slip_m_s': round(sum(slips) / len(slips), 3) if slips else None,
                              'lowest_z': round(min(r[2] for r in rows), 3)}
    tag = o['out'] or ('%s_%s_check' % (asset, o['clip']))
    with open(os.path.join(folder, tag + '.json'), 'w', encoding='utf-8') as fh:
        json.dump(report, fh, indent=1)
    print('z2_motion_check:', json.dumps(report['parts']))
    film(o, folder, tag, rig, base, travel, f0, n, climb, mesh)
    rig_obj.parent = None


def film(o, folder, tag, rig, base, travel, f0, n, climb, mesh):
    sc = bpy.context.scene
    for m in bpy.data.materials:            # the kit's PNG alpha is not a cut-out: draw the people solid, as Unity does
        if m.use_nodes:
            for ln in [ln for ln in m.node_tree.links if ln.to_socket.name == 'Alpha']:
                m.node_tree.links.remove(ln)
    sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
    res = int(o['res'])
    sc.render.resolution_x, sc.render.resolution_y = res, int(res * 1.25)
    sc.render.image_settings.file_format = 'PNG'
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    sc.world = w
    w.color = (0.85, 0.86, 0.9)
    w.use_nodes = True
    bg = next(nd for nd in w.node_tree.nodes if nd.type == 'BACKGROUND')
    bg.inputs['Color'].default_value = (0.85, 0.86, 0.9, 1)
    bg.inputs['Strength'].default_value = 1.0
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 4.0
    sun.rotation_euler = (math.radians(45), 0, math.radians(30))
    sc.collection.objects.link(sun)
    vs = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    H = max(v.z for v in vs) - min(v.z for v in vs)
    span = travel * (n / 30.0)
    # ticks: ground marks every 0.25 m along the travel, or the net's rows (+ the net's face as a thin sheet)
    mat = bpy.data.materials.new('tick')
    mat.diffuse_color = (0.15, 0.15, 0.18, 1)
    mat.use_nodes = True
    bsdf = next(nd for nd in mat.node_tree.nodes if nd.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Base Color'].default_value = (0.12, 0.12, 0.15, 1)
    if climb:
        r0, step, h0 = (float(c) for c in (o['rows'] or '0.5,0.6,0').split(','))
        net_y = -0.38
        z = r0 - h0
        while z < span.z + H + 1.0:
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0, net_y - 0.02, z))
            c = bpy.context.object
            c.scale = (2.4, 0.02, 0.03)
            c.data.materials.append(mat)
            z += step
    else:
        bpy.ops.mesh.primitive_plane_add(size=1, location=(0, span.y * 0.5, -0.002))
        g = bpy.context.object
        g.scale = (3, abs(span.y) + 6, 1)
        gm = bpy.data.materials.new('ground')
        gm.use_nodes = True
        next(nd for nd in gm.node_tree.nodes if nd.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.75, 0.7, 0.6, 1)
        g.data.materials.append(gm)
        y = math.floor(min(0, span.y) / 0.25) * 0.25 - 1.0
        while y < max(0, span.y) + 1.0:
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0.6, y, 0.004))
            c = bpy.context.object
            c.scale = (1.6, 0.02, 0.008)
            c.data.materials.append(mat)
            y += 0.25
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.type = 'ORTHO'
    sc.collection.objects.link(cam)
    sc.camera = cam
    view = o['view']
    shots = []
    frames = int(o['frames'])
    tmp = os.path.join(bpy.app.tempdir, 'z2check')
    os.makedirs(tmp, exist_ok=True)
    for k in range(frames):
        fk = round(n * k / frames)
        t = fk / 30.0
        sc.frame_set(f0 + fk)
        rig.location = base + travel * t
        # the camera stays in the world: centred on the middle of the travel
        mid = base + span * 0.5 + Vector((0, 0, H * 0.5))
        d = {'side': Vector((1, 0, 0.3)), 'front': Vector((0.0, -1, 0.0)), 'back': Vector((0.25, 1, 0.12))}[view]
        cam.location = mid + d.normalized() * 10
        cam.rotation_euler = (mid - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.ortho_scale = max(H * 1.15, span.length + H * 0.6)
        p = os.path.join(tmp, '%s_%02d.png' % (tag, k))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        shots.append(p)
    import numpy as np
    imgs = []
    for p in shots:
        im = bpy.data.images.load(p)
        w_, h_ = im.size
        imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h_, w_, 4))
        bpy.data.images.remove(im)
    big = np.concatenate(imgs, axis=1)
    out = bpy.data.images.new('film', big.shape[1], big.shape[0], alpha=False)
    out.pixels = big.ravel()
    out.filepath_raw = os.path.join(folder, tag + '.jpg')
    out.file_format = 'JPEG'
    out.save()


main()
