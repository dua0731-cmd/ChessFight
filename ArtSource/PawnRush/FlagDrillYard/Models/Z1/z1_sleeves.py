"""Z1 sleeves (R1080, 12-13): give a kit person arms of their own.

The TRELLIS people of zone 1 have their arms grown into the body: a recruit's sleeve is one skin with the tunic's flank
and its fist with the trouser, a hoister's forearms lie on the chest with the fists fused to it. A rig cannot swing such
an arm without dragging a sheet of tunic after it (the user's "팔이 늘어나면서 이상해지고", 12-13), and cutting along
the seam leaves a ragged slit (the sleeve's inner side was never modelled). So this rebuilds each arm:

  1. the core's own labels (fdy_rig.labels_for, the model's rig key) say which faces are upper arm / forearm / fist;
  2. the sleeve faces go, the fist is cut free of whatever it touched, and every hole left is closed (each patch takes
     the colour of the skin beside it);
  3. a new sleeve takes the arm's place: a tube from the shoulder through the elbow to the wrist and on into the fist,
     as thick as the old sleeve was there, with a turned-back cuff, each band coloured from the old sleeve's texture at
     that point (a texel of the same colour elsewhere on the model's own atlas, so the model keeps one material).

The model's <asset>.fbx is replaced; the kit's mesh stays beside it as <asset>_fused.fbx (this reads that one when it is
there, so it can run again). Then fdy_rig.py rigs it with "islands": true in the rig key (sleeve and fist keep to their
arm's bones, the body gives them up).

    blender -b --factory-startup --python z1_sleeves.py -- <model folder> [--sides L,R] [--rings 4] [--around 12]

Rig key "sleeves" (optional): {"reach": 0.3 (how far into the fist the tube goes, of wrist -> hand tip),
"cuff": 1.08 (the cuff's flare), "scale": 1.0 (thickness factor), "pct": 60 (which percentile of the old sleeve's
distance from the bone is its thickness), "fist": 1.0 (the fist's size, of the hand bone's thickness)}.
"""
import bpy
import bmesh
import json
import math
import os
import shutil
import sys
from collections import Counter, deque

import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, '..', '..', 'Rig')))
import fdy_rig as R  # noqa: E402


def args():
    a = sys.argv[sys.argv.index('--') + 1:]
    o = {'folder': a[0], 'sides': 'L,R', 'rings': '4', 'around': '12'}
    for i in range(1, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def base_images(me):
    """The atlas behind Base Color (and the normal map's, if any) as arrays."""
    col = nrm = None
    for mat in me.materials:
        if not mat or not mat.use_nodes:
            continue
        nodes = mat.node_tree.nodes
        bsdf = next((n for n in nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf and bsdf.inputs['Base Color'].links:
            src = bsdf.inputs['Base Color'].links[0].from_node
            if src.type == 'TEX_IMAGE' and src.image:
                col = src.image
        for n in nodes:
            if n.type == 'TEX_IMAGE' and n.image and 'normal' in n.image.name.lower():
                nrm = n.image
    arr = []
    for im in (col, nrm):
        if im is None:
            arr.append(None)
            continue
        w, h = im.size
        arr.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[..., :3])
    return arr


def texel(img, uv):
    h, w = img.shape[:2]
    return img[min(h - 1, int((uv.y % 1.0) * h)), min(w - 1, int((uv.x % 1.0) * w))]


def flat_spots(bm, uvl, faces, img, nimg, tries=4000):
    """Places on the atlas (face middles) where the colour is even over a few texels and the normal map is flat: a
    band of new sleeve takes one of them, so the face shows one clean colour."""
    h, w = img.shape[:2]
    step = max(1, len(faces) // tries)
    out = []
    for f in faces[::step]:
        uv = sum((lp[uvl].uv for lp in f.loops), Vector((0, 0))) / len(f.loops)
        x, y = int((uv.x % 1) * w), int((uv.y % 1) * h)
        if not (3 <= x < w - 3 and 3 <= y < h - 3):
            continue
        win = img[y - 3:y + 4, x - 3:x + 4].reshape(-1, 3)
        sd = float(win.std(axis=0).mean())
        flat = 1.0
        if nimg is not None:
            nw = nimg[y - 3:y + 4, x - 3:x + 4].reshape(-1, 3)
            flat = float(nw[:, 2].mean())
        out.append((uv.copy(), win.mean(axis=0), sd, flat))
    return out


def pick(spots, colour):
    best, got = 1e9, None
    for uv, c, sd, flat in spots:
        sc = float(np.abs(c - colour).sum()) + 1.5 * sd + 0.4 * max(0.0, 0.92 - flat)
        if sc < best:
            best, got = sc, uv
    return got


def boundary_loops(edges):
    edges = set(edges)
    seen, loops = set(), []
    for e in edges:
        if e in seen:
            continue
        loop, dq = [], deque([e])
        seen.add(e)
        while dq:
            x = dq.popleft()
            loop.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y in edges and y not in seen:
                        seen.add(y)
                        dq.append(y)
        loops.append(loop)
    return loops


def close_holes(bm, uvl, edges):
    """Fill every hole the cut left; each patch face takes the colour (one UV) of the skin at its first corner."""
    made = []
    for loop in boundary_loops(edges):
        if len(loop) < 3:
            continue
        got = bmesh.ops.holes_fill(bm, edges=loop, sides=0)
        made += got['faces']
    if not made:
        return []
    made = bmesh.ops.triangulate(bm, faces=made)['faces']
    fset = set(made)
    for f in made:
        own = None
        for v in f.verts:
            own = next((o[uvl].uv.copy() for o in v.link_loops if o.face not in fset), None)
            if own is not None:
                break
        for lp in f.loops:
            if own is not None:
                lp[uvl].uv = own
        f.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=made)
    return made


def frames(points):
    """A ring frame (n1, n2) at each point of the path, carried along it without twist."""
    tang = []
    for i, p in enumerate(points):
        a = points[max(0, i - 1)]
        b = points[min(len(points) - 1, i + 1)]
        tang.append((b - a).normalized())
    ref = Vector((1, 0, 0)) if abs(tang[0].x) < 0.9 else Vector((0, 1, 0))
    n1 = (ref - tang[0] * ref.dot(tang[0])).normalized()
    out = []
    for t in tang:
        n1 = (n1 - t * n1.dot(t)).normalized()
        out.append((n1.copy(), t.cross(n1).normalized()))
    return out


def main():
    o = args()
    folder = os.path.abspath(o['folder'])
    asset = os.path.basename(folder.rstrip('\\/'))
    with open(os.path.join(folder, asset + '.json'), encoding='utf-8') as f:
        cfg = json.load(f).get('rig', {})
    sl = cfg.get('sleeves', {})
    reach, cuff = sl.get('reach', 0.3), sl.get('cuff', 1.08)
    thick, pct = sl.get('scale', 1.0), sl.get('pct', 60)
    src = os.path.join(folder, asset + '.fbx')
    fused = os.path.join(folder, asset + '_fused.fbx')
    if not os.path.isfile(fused):
        shutil.copyfile(src, fused)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ob = R.import_model(fused)
    me = ob.data
    vs = [v.co for v in me.vertices]
    H = max(v.z for v in vs) - min(v.z for v in vs)
    centre = Vector(((max(v.x for v in vs) + min(v.x for v in vs)) / 2, (max(v.y for v in vs) + min(v.y for v in vs)) / 2,
                     min(v.z for v in vs)))
    if 'centre' in cfg:
        centre = Vector((cfg['centre'][0] * H, cfg['centre'][1] * H, centre.z))
    J = R.joints_for(H, cfg)
    plain = dict(cfg)
    plain.pop('islands', None)
    w = R.Weigher(J, H, plain, centre)
    lab = R.labels_for(me, w)
    img, nimg = base_images(me)
    if img is None:
        raise SystemExit('z1_sleeves: no Base Color texture on %s' % asset)

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    uvl = bm.loops.layers.uv.active
    flab = {f: Counter(lab[v.index] for v in f.verts).most_common(1)[0][0] for f in bm.faces}
    sides = ['.' + s for s in o['sides'].split(',')]
    arm = {s: [f for f in bm.faces if flab[f] in ('upper_arm' + s, 'forearm' + s)] for s in sides}
    gone = set(f for s in sides for f in arm[s])
    fist = {}
    for s in sides:                         # the fist is the hand's faces round the hand bone; a strap or a belt end the
        wr, tip = J['wrist' + s] + centre, J['hand_tip' + s] + centre   # labels gave the hand stays on the body
        rh = w.r('hand' + s) * sl.get('fist', 1.0)
        fist[s] = set()
        for f in bm.faces:                  # and any face well inside the fist (a fist pressed on the trouser may have
            d = R.seg_dist(f.calc_center_median(), wr, tip)     # taken the hip's label)
            if (flab[f] == 'hand' + s and d < 1.8 * rh) or (d < 0.8 * rh and f not in gone):
                fist[s].add(f)
        print('z1_sleeves: %s%s fist %d faces (%d labelled hand)'
              % (asset, s, len(fist[s]), sum(1 for f in fist[s] if flab[f] == 'hand' + s)))
    body = [f for f in bm.faces if not any(f in arm[s] or f in fist[s] for s in sides)]
    spots = flat_spots(bm, uvl, body, img, nimg)

    # the new sleeve's path and thickness, from the old sleeve
    plans = {}
    for s in sides:
        sh, el, wr, tip = (J[k + s] + centre for k in ('shoulder', 'elbow', 'wrist', 'hand_tip'))
        path = [(sh, el), (el, wr)]
        bins = int(o['rings'])
        dist = [[[] for _ in range(bins)] for _ in path]
        cols = [[[] for _ in range(bins)] for _ in path]
        for f in arm[s]:
            c = f.calc_center_median()
            k = 0 if flab[f].startswith('upper_arm') else 1
            a, b = path[k]
            ab = b - a
            t = max(0.0, min(0.999, (c - a).dot(ab) / ab.length_squared))
            i = int(t * bins)
            for v in f.verts:                   # the sleeve's outer side only: its skin faces away from the bone
                tt = max(0.0, min(1.0, (v.co - a).dot(ab) / ab.length_squared))
                radial = v.co - a.lerp(b, tt)
                if radial.length > 1e-6 and radial.normalized().dot(v.normal) > 0.6:
                    dist[k][i].append(radial.length)
            uv = sum((lp[uvl].uv for lp in f.loops), Vector((0, 0))) / len(f.loops)
            cols[k][i].append(texel(img, uv))
        pts, rad, band = [], [], []
        for k, (a, b) in enumerate(path):
            fallback = w.r(('upper_arm' if k == 0 else 'forearm') + s)
            for i in range(bins):
                t = i / bins
                d = dist[k][i]
                r = min(float(np.percentile(d, pct)), 1.4 * fallback) if len(d) >= 6 else fallback
                pts.append(a.lerp(b, t))
                rad.append(r * thick)
                band.append(np.median(np.array(cols[k][i]), axis=0) if cols[k][i] else None)
        pts.append(wr.copy())
        rad.append(rad[-1] * cuff)
        band.append(band[-1])
        pts.append(wr.lerp(tip, reach))
        rad.append(rad[-1] * 0.92)
        band.append(band[-1])
        # a band with no old sleeve near it takes its neighbour's colour; a lone thick reading (a flank counted in)
        # is held to its neighbours
        for i in range(len(band)):
            if band[i] is None:
                band[i] = next((band[j] for j in sorted(range(len(band)), key=lambda j: abs(j - i)) if band[j] is not None),
                               np.array([0.5, 0.45, 0.35]))
        for i in range(1, len(rad) - 1):
            rad[i] = min(rad[i], 1.25 * max(rad[i - 1], rad[i + 1]))
        plans[s] = (pts, rad, band)
    if len(plans) == 2:                         # a sleeve fused along its length reads thick (the flank counted in):
        thin = [min(a, b) for a, b in zip(plans['.L'][1], plans['.R'][1])]   # both arms take the slimmer of the two
        for s in plans:
            plans[s] = (plans[s][0], list(thin), plans[s][2])
    for s in sides:
        print('z1_sleeves: %s%s rings %d, thickness %s cm'
              % (asset, s, len(plans[s][0]), ' '.join('%.1f' % (100 * r) for r in plans[s][1])))

    # out with the old sleeves - and with the fist's faces short of the wrist (the old cuff: the new sleeve's end takes
    # its place). Body faces stay even where the new sleeve passes them: the arm hangs against the flank, and a flank
    # cut away there leaves a hole no patch closes well
    for s in sides:
        pts, rad, _ = plans[s]
        el, wr = J['elbow' + s] + centre, J['wrist' + s] + centre
        fa = wr - el
        more = []
        for f in bm.faces:
            if f in arm[s]:
                continue
            c = f.calc_center_median()
            if f in fist[s] and (c - el).dot(fa) / fa.length_squared < 0.97:
                more.append(f)
        fist[s] -= set(more)
        arm[s] = list(arm[s]) + more
        print('z1_sleeves: %s%s %d faces of the old cuff out with it' % (asset, s, len(more)))
    gone = set()
    for s in sides:
        gone |= set(arm[s])
    bmesh.ops.delete(bm, geom=list(gone), context='FACES')
    # each fist comes away whole (its vertices copied off the body, so nothing - not a corner - still joins them)
    cut = []
    for s in sides:
        alive = [f for f in fist[s] if f.is_valid]
        cut += [e for f in alive for e in f.edges if any(g not in fist[s] for g in e.link_faces)]
        if alive:
            got = bmesh.ops.split(bm, geom=alive, use_only_faces=False)
            fist[s] = set(x for x in got['geom'] if isinstance(x, bmesh.types.BMFace))
    # loose crumbs (a few faces left hanging off nothing) go too
    keep = set()
    for s in sides:
        keep |= fist[s]
    seen, crumbs = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        comp, dq = [], deque([f])
        seen.add(f)
        while dq:
            x = dq.popleft()
            comp.append(x)
            for e in x.edges:
                for y in e.link_faces:
                    if y not in seen:
                        seen.add(y)
                        dq.append(y)
        if len(comp) < 40 and not any(x in keep for x in comp):
            crumbs += comp
    if crumbs:
        bmesh.ops.delete(bm, geom=crumbs, context='FACES')
    print('z1_sleeves: %s %d crumb faces out' % (asset, len(crumbs)))
    holes = [e for e in bm.edges if e.is_boundary]
    patched = close_holes(bm, uvl, holes)

    # the new sleeves
    around = int(o['around'])
    for s in sides:
        pts, rad, band = plans[s]
        fr = frames(pts)
        rings = []
        for p, r, (n1, n2) in zip(pts, rad, fr):
            rings.append([bm.verts.new(p + r * (math.cos(2 * math.pi * k / around) * n1 +
                                                math.sin(2 * math.pi * k / around) * n2)) for k in range(around)])
        faces = []
        for i in range(len(rings) - 1):
            uv = pick(spots, band[i])
            for k in range(around):
                a, b = rings[i][k], rings[i][(k + 1) % around]
                c, d = rings[i + 1][(k + 1) % around], rings[i + 1][k]
                f = bm.faces.new((a, b, c, d))
                for lp in f.loops:
                    lp[uvl].uv = uv
                f.smooth = True
                faces.append(f)
        for ring, p, b in ((rings[0], pts[0], band[0]), (rings[-1], pts[-1], band[-1])):
            mid = bm.verts.new(p)
            uv = pick(spots, b)
            for k in range(around):
                f = bm.faces.new((ring[k], ring[(k + 1) % around], mid))
                for lp in f.loops:
                    lp[uvl].uv = uv
                f.smooth = True
                faces.append(f)
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    print('z1_sleeves: %s - %d old sleeve faces out, %d fist edges cut, %d patch faces, %d vertices now'
          % (asset, sum(len(arm[s]) for s in sides), len(cut), len(patched), len(me.vertices)))

    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=src, use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_ALL', path_mode='RELATIVE', mesh_smooth_type='FACE')
    print('z1_sleeves: wrote', src)


if __name__ == '__main__':
    main()
