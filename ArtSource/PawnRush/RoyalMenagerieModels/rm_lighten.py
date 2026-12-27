"""Royal menagerie lightening and LOD (R1121, 2026-12-21; the user: "경량화 LOD먼저 해주고 전 후 사진 비교해가면서 크게
달라진 점 없는데 까지 전체 진행"). Blender only: nothing goes to Unity.

The kitchen's rk_lighten.py (R1097) with the menagerie's kit, zone blends rm_z<N>_*.blend, tables rm_<zone>_light.json
and one change in what the near views look at: a menagerie model is one joined object spread over tens of metres, so
the near views go to the two densest 3 m cells of it (most triangles), never to the middle of its box, which may be
empty (the clock tower's lesson: a check of an empty spot passes).

    blender -b --factory-startup --python rm_lighten.py -- count <blend> [...]
    blender -b --factory-startup --python rm_lighten.py -- tune <blend> <target> [ratios...] [small=<m>] [fix=<m>:<r>] [planar=<deg>]
    blender -b --factory-startup --python rm_lighten.py -- auto <blend> <target>
    blender -b --factory-startup --python rm_lighten.py -- many <n> <jobs.json>
    blender -b --factory-startup --python rm_lighten.py -- lite <zone>
    blender -b --factory-startup --python rm_lighten.py -- lodshot <zone>

<zone> is z1 ... z6. See rk_lighten.py for what each mode and each step does; the spec of every target is kept in
rm_<zone>_light.json, which the export step reads (the zone scripts and blends are not changed).
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rm_kit as k                                                   # noqa: E402  (puts the gallery folder on sys.path)
import pg_top_lighten as P                                           # noqa: E402

NEAR_MAX, FAR_MAX = P.NEAR_MAX, P.FAR_MAX
SMALL = P.SMALL
MIN_PART = 1500             # an object's triangles to get a far copy
SMALL_NORMALS = False       # see lighten_mesh; set from the small-piece test below
LOD_RATIO = 0.5             # the gallery's and the water garden's one level
LOD_SHARP = 30.0
LOD_DIST = 32.0             # metres: the gallery's 20 m switch at scale 1, x1.6 for the PC
RENDER_SAMPLES = 16         # the user (12-14): "1개씩 진행해 느려진다" - see also `many`
ROOM_MID = (0.0, 54.0)      # Blender x, y of the cage's middle (Unity (0, 0, 54)): lodshot looks from there
PANEL_BEVEL = .032          # metres: a wall panel's bevel reaches this far from its box's corner (1.8 cm on three sides)
LOD_SKIP = ("animal",)      # the animals come from the user's Tripo and get their own LOD with the rigging


def stills(zone):
    p = os.path.join(HERE, "stills", "lighten", zone)
    os.makedirs(p, exist_ok=True)
    return p


def _abs(blend):
    return blend if os.path.isabs(blend) else os.path.join(HERE, blend)


def models():
    return [o for o in bpy.context.scene.objects if o.type in ("MESH", "CURVE") and not o.hide_render]


def tris(obs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in obs:
        ev = o.evaluated_get(dg)
        try:
            me = ev.to_mesh()
        except RuntimeError:
            continue
        me.calc_loop_triangles()
        n += len(me.loop_triangles)
        ev.to_mesh_clear()
    return n


def pick(target):
    obs = models()
    if target.endswith("*"):
        return [o for o in obs if o.name.startswith(target[:-1])]
    if target.startswith("col:"):                 # a collection even when an object has the same name
        target = target[4:]
    else:
        same = [o for o in obs if o.name == target]
        if same:                                  # an exact object name wins over a collection of that name
            return same
    if target in bpy.data.collections:
        live = set(obs)
        return [o for o in bpy.data.collections[target].all_objects if o in live]
    return [o for o in obs if o.name == target]


def _bake(ob):
    """Curves to meshes, modifiers applied, own mesh data."""
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
        if ob.type == "CURVE":
            bpy.ops.object.convert(target="MESH")
            return
        if ob.data.users > 1:
            ob.data = ob.data.copy()
        for m in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)


def _normals_from(ob, src):
    dt = ob.modifiers.new("rk_lighten normals", 'DATA_TRANSFER')
    dt.object = src
    dt.use_loop_data = True
    dt.data_types_loops = {'CUSTOM_NORMAL'}
    dt.loop_mapping = 'NEAREST_POLYNOR'
    with bpy.context.temp_override(object=ob, active_object=ob):
        bpy.ops.object.modifier_apply(modifier=dt.name)


def _small_parts(ob, size, ratio, src):
    """pg_top_lighten._small_parts, but the old shading goes back onto the decimated small pieces only."""
    import bmesh
    sc = max(ob.matrix_world.to_scale())
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    seen, small = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index)
                    stack.append(y)
        lo = Vector((min(x.co.x for x in comp), min(x.co.y for x in comp), min(x.co.z for x in comp)))
        hi = Vector((max(x.co.x for x in comp), max(x.co.y for x in comp), max(x.co.z for x in comp)))
        if (hi - lo).length * sc < size:
            small.extend(x.index for x in comp)
    bm.free()
    if not small:
        return
    keep = set(small)
    keep_n = _corner_keys(ob.data)                    # the big parts' shading, corner by corner, before any change
    part = ob.copy()
    part.data = ob.data.copy()
    for c in ob.users_collection:
        c.objects.link(part)
    for target, drop_small in ((ob, True), (part, False)):
        b = bmesh.new()
        b.from_mesh(target.data)
        b.verts.ensure_lookup_table()
        bmesh.ops.delete(b, geom=[x for x in b.verts if (x.index in keep) == drop_small], context='VERTS')
        b.to_mesh(target.data)
        b.free()
    P._decimate(part, ratio)
    if src is not None:
        _normals_from(part, src)
    with bpy.context.temp_override(active_object=ob, object=ob, selected_editable_objects=[ob, part], selected_objects=[ob, part]):
        bpy.ops.object.join()
    _corner_restore(ob.data, keep_n)


def _corner_keys(me):
    """Each corner's final normal keyed by its face's centre and its vertex (both rounded): the same corner after a
    join or a reorder finds it again, and a neighbour stone's corner at the same spot has another face centre."""
    out, by_plane = {}, {}
    co = me.vertices
    cn = me.corner_normals
    for p in me.polygons:
        c = tuple(round(x, 4) for x in p.center)
        f = tuple(round(x, 3) for x in p.normal)
        for li in p.loop_indices:
            v = tuple(round(x, 4) for x in co[me.loops[li].vertex_index].co)
            out[(c, v)] = tuple(cn[li].vector)
            by_plane[(f, v)] = tuple(cn[li].vector)   # a merged flat face keeps its plane and its corners
    return out, by_plane


def _corner_restore(me, keep):
    """Sets custom normals: the kept ones where a corner is found again (the untouched big parts), the mesh's own
    elsewhere (rk-west's riser pipe, 12-14: the join recomputed the weighted-normal pipe's shading, 31 % changed)."""
    by_face, by_plane = keep
    co = me.vertices
    cn = me.corner_normals
    normals = [tuple(v.vector) for v in cn]
    hit = 0
    for p in me.polygons:
        c = tuple(round(x, 4) for x in p.center)
        f = tuple(round(x, 3) for x in p.normal)
        for li in p.loop_indices:
            v = tuple(round(x, 4) for x in co[me.loops[li].vertex_index].co)
            n = by_face.get((c, v))
            if n is None:
                n = by_plane.get((f, v))
            if n is not None:
                normals[li] = n
                hit += 1
    me.normals_split_custom_set(normals)
    return hit


def lighten_mesh(ob, spec):
    """pg_top_lighten.lighten_mesh with one change (rk-mid, 12-13: the masonry floor's and the ash trench's shading
    moved under steps that took little or nothing off): the old normals are copied back only after a ratio step, the
    one that moves the big surfaces. A planar merge keeps the shading as it was - Blender's own normals (same planes,
    same corners) and Blender 5's custom normals (weighted-normal bevels) alike, both measured 0 changed pixels - while
    a nearest-corner copy onto stones that touch their neighbours picks the neighbour's corner (8-45 % of pixels).
    The small pieces get the copy only with SMALL_NORMALS."""
    import bmesh
    s = P._spec(spec)
    src = None
    if s["normals"]:
        src = ob.copy()
        src.data = ob.data.copy()
        bpy.context.scene.collection.objects.link(src)
        src.hide_render = True
    if s["planar"] and s["planar"] > 0:
        keep_n = _corner_keys(ob.data)            # rk-west's riser pipe (12-14): the merge alone moved its shading
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(s["planar"]), use_dissolve_boundaries=False,
                                 verts=bm.verts[:], edges=bm.edges[:], delimit={'MATERIAL', 'SEAM', 'UV'})
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='BEAUTY', ngon_method='BEAUTY')
        bm.to_mesh(ob.data)
        bm.free()
        _corner_restore(ob.data, keep_n)
    whole = False
    if s["small"]:
        _small_parts(ob, s["small"][0], s["small"][1], None if s["ratio"] < 1.0 else (src if SMALL_NORMALS else None))
    if s["ratio"] < 1.0:
        P._decimate(ob, s["ratio"])
        whole = True
    if src is not None:
        if whole:
            _normals_from(ob, src)
        bpy.data.objects.remove(src)


def lighten(obs, spec):
    """Each distinct mesh once (objects sharing data and modifiers share the result). Returns (before, after) placed."""
    before = tris(obs)
    groups = {}
    for o in obs:
        key = (o.type, o.data.name if o.data else o.name, tuple((m.type, m.name) for m in getattr(o, "modifiers", [])))
        groups.setdefault(key, []).append(o)
    for same in groups.values():
        lead = same[0]
        _bake(lead)
        lighten_mesh(lead, spec)
        for o in same[1:]:
            if o.type == "CURVE":
                _bake(o)
            o.modifiers.clear()
            o.data = lead.data
    after = tris(obs)
    return before, after


# ------------------------------------------------------------------ pictures

def _scene():
    for o in list(bpy.context.scene.objects):
        if o.type in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(o)
    sc, cam = k.still_setup(1000, 750, lens=40)
    sc.render.film_transparent = True
    try:                                          # 16 samples: before and after alike, 4x quicker than 64
        sc.eevee.taa_render_samples = RENDER_SAMPLES
    except AttributeError:
        pass
    cam.data.clip_start = .01
    cam.data.clip_end = 2000
    return sc, cam


def _solo(obs):
    keep = set(obs)
    for o in models():
        if o not in keep:
            o.hide_render = True


def _box(obs):
    pts = [o.matrix_world @ Vector(c) for o in obs for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    return lo, hi


def _dense(obs, cell=3.0, n=2):
    """The middles of the n densest cell-metre cubes of the objects (triangles per cube), at least 2 cells apart."""
    import numpy as np
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in obs:
        ev = o.evaluated_get(dg)
        try:
            me = ev.to_mesh()
        except RuntimeError:
            continue
        me.calc_loop_triangles()
        tv = np.empty(len(me.loop_triangles) * 3, dtype=np.int32)
        me.loop_triangles.foreach_get("vertices", tv)
        co = np.empty(len(me.vertices) * 3, dtype=np.float32)
        me.vertices.foreach_get("co", co)
        c = co.reshape(-1, 3)[tv.reshape(-1, 3)].mean(axis=1)
        m = np.array(o.matrix_world, dtype=np.float32)
        pts.append(c @ m[:3, :3].T + m[:3, 3])
        ev.to_mesh_clear()
    p = np.concatenate(pts)
    key = np.floor(p / cell).astype(np.int64)
    uniq, inv, cnt = np.unique(key, axis=0, return_inverse=True, return_counts=True)
    out = []
    for i in np.argsort(-cnt):
        mid = p[inv.ravel() == i].mean(axis=0)
        if all(np.linalg.norm(mid - q) > 2 * cell for q in out):
            out.append(mid)
        if len(out) == n:
            break
    while len(out) < n:
        out.append(out[-1])
    return [Vector(q.tolist()) for q in out]


def views(obs):
    lo, hi = _box(obs)
    a, b = _dense(obs)
    return [("far", (lo + hi) / 2, 30, 20, max((hi - lo).length, .5) * 1.15),
            ("near", a, 35, 15, 3.0), ("near2", b, 215, 15, 3.0)]


def shoot(sc, cam, v, out):
    _, t, yaw, pitch, dist = v
    k.aim(cam, t, yaw, pitch, dist)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return out


def _open(blend, target):
    bpy.ops.wm.open_mainfile(filepath=_abs(blend))
    obs = pick(target)
    if not obs:
        raise SystemExit("rk_lighten: nothing called %r in %s" % (target, blend))
    _solo(obs)
    k.preview_materials()
    sc, cam = _scene()
    return obs, sc, cam


def _zone_of(blend):
    b = os.path.basename(blend)
    return b.split("_")[1] if b.startswith("rm_z") else "misc"


def _safe(name):
    return "".join(c if c.isalnum() or c in "-_" else "_" for c in name.rstrip("*"))


def tune(blend, target, ratios, small=None, fix=None, planar=None):
    out_dir = stills(_zone_of(blend))
    tag = _safe(target)
    obs, sc, cam = _open(blend, target)
    vs = views(obs)
    base = {v[0]: shoot(sc, cam, v, os.path.join(out_dir, "%s_before_%s.png" % (tag, v[0]))) for v in vs}
    before = tris(obs)
    best = None
    for r in ratios:
        obs, sc, cam = _open(blend, target)
        if fix:
            spec = {"ratio": r, "small": list(fix)}
        elif small:
            spec = {"small": [small, r]}
        else:
            spec = {"ratio": r}
        if planar is not None:
            spec["planar"] = planar
        _, after = lighten(obs, spec)
        ch = {}
        for v in vs:
            p = shoot(sc, cam, v, os.path.join(out_dir, "%s_try_%s.png" % (tag, v[0])))
            ch[v[0]] = P.changed(P.pixels(base[v[0]]), P.pixels(p))
        ok = max(ch["near"], ch["near2"]) <= NEAR_MAX and ch["far"] <= FAR_MAX
        print("[rm tune] %s %s: %d -> %d tris, changed near %.4f / %.4f far %.4f %s" % (
            target, json.dumps(spec), before, after, ch["near"], ch["near2"], ch["far"], "ok" if ok else "SHOWS"), flush=True)
        if not ok:
            break
        best = (spec, after)
        for v in vs:
            os.replace(os.path.join(out_dir, "%s_try_%s.png" % (tag, v[0])), os.path.join(out_dir, "%s_after_%s.png" % (tag, v[0])))
    if best:
        for v in vs:
            P.pair(base[v[0]], os.path.join(out_dir, "%s_after_%s.png" % (tag, v[0])),
                   os.path.join(out_dir, "%s_pair_%s.png" % (tag, v[0])))
    print("[rm tune] RESULT %s" % json.dumps({"target": target, "before": before,
                                              "spec": best[0] if best else None, "after": best[1] if best else before}))
    return best, before


def auto(blend, target):
    """pg_top_lighten.batch for one target: the small pieces first (.15, .08, .04), then the rest (.9 .. .5) with that
    small step kept. Writes stills/lighten/<zone>/auto_<target>.json and returns it."""
    b1, before = tune(blend, target, [.15, .08, .04], small=SMALL)
    fix = (SMALL, b1[0]["small"][1]) if b1 else (SMALL, 1.0)
    b2, _ = tune(blend, target, [.95, .9, .8, .65, .5], fix=fix)
    spec = (b2 or b1 or (None,))[0]
    if spec and spec.get("small", [0, 1.0])[1] >= 1.0:
        spec.pop("small", None)
    res = {"blend": blend, "target": target, "before": before, "spec": spec or None,
           "after": (b2 or b1)[1] if (b2 or b1) else before}
    with open(os.path.join(stills(_zone_of(blend)), "auto_%s.json" % _safe(target)), "w", encoding="utf-8") as f:
        json.dump(res, f)
    print("[rm auto] RESULT " + json.dumps(res), flush=True)
    return res


def many(n, jobs_path):
    """Runs the jobs of a JSON list n at a time, each in its own Blender: a job is [blend, target] (auto) or
    ["tune", blend, target, args...]. Logs go to stills/lighten/<zone>/logs/; the RESULT lines are gathered into
    <jobs file>.results.json as they come in (a rerun skips the jobs already there)."""
    import subprocess
    import time
    jobs = json.load(open(jobs_path, encoding="utf-8"))
    out_path = jobs_path + ".results.json"
    done = json.load(open(out_path, encoding="utf-8")) if os.path.exists(out_path) else {}
    todo = [j for j in jobs if json.dumps(j) not in done]
    running = []
    me = os.path.abspath(__file__)
    while todo or running:
        while todo and len(running) < n:
            j = todo.pop(0)
            args = ["tune"] + j[1:] if j[0] == "tune" else ["auto"] + j
            blend = args[1]
            logs = os.path.join(stills(_zone_of(blend)), "logs")
            os.makedirs(logs, exist_ok=True)
            log = open(os.path.join(logs, "%s_%s.log" % (args[0], _safe(args[2]))), "w", encoding="utf-8")
            pr = subprocess.Popen([bpy.app.binary_path, "-b", "--factory-startup", "--python", me, "--"] + args,
                                  cwd=HERE, stdout=log, stderr=subprocess.STDOUT)
            running.append((j, pr, log))
            print("[rm many] started %s (%d running, %d waiting)" % (json.dumps(j), len(running), len(todo)), flush=True)
        time.sleep(2)
        for item in list(running):
            j, pr, log = item
            if pr.poll() is None:
                continue
            running.remove(item)
            log.close()
            res = None
            for line in open(log.name, encoding="utf-8", errors="replace"):
                if "] RESULT " in line:
                    try:
                        res = json.loads(line.split("] RESULT ", 1)[1])
                    except ValueError:
                        pass
            done[json.dumps(j)] = res if res is not None else {"error": "exit %s, see %s" % (pr.returncode, log.name)}
            with open(out_path, "w", encoding="utf-8") as f:
                json.dump(done, f, indent=1, ensure_ascii=False)
            print("[rm many] finished %s -> %s" % (json.dumps(j), json.dumps(done[json.dumps(j)])), flush=True)
    print("[rm many] all done -> %s" % out_path, flush=True)


# ------------------------------------------------------------------ the zone's light copy and its far level

def _people(o):
    return any(s in o.name for s in LOD_SKIP) or any(any(s in c.name for s in LOD_SKIP) for c in o.users_collection)


def _panels(ob):
    """A far copy's wall panels (rm_rings.panels: butted boxes, 6 cm deep, 1.8 cm bevels), taken out of ob and given
    their boxes back, without the bevel: beyond LOD_DIST it is thinner than a pixel, and halved with the rest it left
    slits of up to 12 mm between the panels and side faces that shone in the sky's light - bright broken lines on every
    joint (R1121, 2026-12-22, PLAN.md 16-8). -> their mesh, or None."""
    slots = {i for i, m in enumerate(ob.data.materials) if m and m.name.split(".")[0] == "RM | panel"}
    if not slots:
        return None
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    seen, boxes, weld = set(), [], {}
    for f0 in bm.faces:
        if f0 in seen:
            continue
        piece, todo = [f0], [f0]
        seen.add(f0)
        while todo:
            for e in todo.pop().edges:
                for f in e.link_faces:
                    if f not in seen:
                        seen.add(f)
                        piece.append(f)
                        todo.append(f)
        if any(f.material_index not in slots for f in piece):
            continue
        vs = list({v for f in piece for v in f.verts})
        at = [ob.matrix_world @ v.co for v in vs]
        a = [math.atan2(c.x - ROOM_MID[0], c.y - ROOM_MID[1]) for c in at]
        r = [math.hypot(c.x - ROOM_MID[0], c.y - ROOM_MID[1]) for c in at]
        z = [c.z for c in at]
        if max(a) - min(a) > .2 or not .05 < max(r) - min(r) < .07 or max(z) - min(z) < .3:
            continue
        back = ob.matrix_world.inverted()
        # (most are bent once in the middle, to follow the ring)
        corners = [back @ Vector((ROOM_MID[0] + q * math.sin(b), ROOM_MID[1] + q * math.cos(b), h))
                   for b in (min(a), (min(a) + max(a)) / 2, max(a)) for q in (min(r), max(r)) for h in (min(z), max(z))]
        scale = ob.matrix_world.median_scale
        near = [min(range(12), key=lambda i, v=v: (v.co - corners[i]).length_squared) for v in vs]
        if any((v.co - corners[i]).length * scale > PANEL_BEVEL for v, i in zip(vs, near)) or len(set(near)) not in (8, 12):
            continue
        first = {}
        for v, i in zip(vs, near):
            v.co = corners[i]
            if first.setdefault(i, v) is not v:
                weld[v] = first[i]
        boxes += piece
    if not boxes:
        bm.free()
        return None
    bm.faces.index_update()
    mine = {f.index for f in boxes}
    others = [f for f in bm.faces if f.index not in mine]
    rest = bm.copy()                                  # the same faces in the same order
    rest.faces.ensure_lookup_table()
    bmesh.ops.delete(rest, geom=[rest.faces[i] for i in mine], context="FACES")
    rest.to_mesh(ob.data)
    rest.free()
    bmesh.ops.delete(bm, geom=others, context="FACES")
    bmesh.ops.weld_verts(bm, targetmap=weld)
    me = ob.data.copy()
    bm.to_mesh(me)
    bm.free()
    return me


def _add(ob, me):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.from_mesh(me)
    bm.to_mesh(ob.data)
    bm.free()
    bpy.data.meshes.remove(me)


def lite(zone):
    table = json.load(open(os.path.join(HERE, "rm_%s_light.json" % zone), encoding="utf-8"))
    lines = []
    for blend, targets in table.items():
        bpy.ops.wm.open_mainfile(filepath=_abs(blend))
        all0 = tris(models())
        for target, spec in targets.items():
            obs = pick(target)
            if not obs:
                lines.append("%s %s: NOT FOUND" % (blend, target))
                continue
            b, a = lighten(obs, spec)
            lines.append("%s %s: %d -> %d %s" % (blend, target, b, a, json.dumps(spec)))
        all1 = tris(models())
        col = bpy.data.collections.new("%s LOD1" % zone)
        bpy.context.scene.collection.children.link(col)
        lod0 = 0
        done = {}
        for o in list(models()):
            if o.type != "MESH" or _people(o):
                continue
            t = tris([o])
            if t < MIN_PART:
                continue
            ready = bpy.data.objects.get(o.name + " far")
            if ready is not None:                         # its far mesh came with it (rm_ashlar.py's walls, 12-27)
                for c in list(ready.users_collection):
                    c.objects.unlink(ready)
                col.objects.link(ready)
                ready.name = o.name + "_LOD1"
                lod0 += t
                continue
            key = (o.data.name, tuple((m.type, m.name) for m in o.modifiers))
            c = o.copy()                                  # same parent, transform and slots; data shared for now
            col.objects.link(c)
            if key in done:                               # a copy of a shared mesh: one far mesh too
                c.modifiers.clear()
                c.data = done[key]
            else:
                c.data = o.data.copy()
                _bake(c)
                boxes = _panels(c)
                d = c.modifiers.new("LOD1", "DECIMATE")
                d.decimate_type, d.ratio, d.use_collapse_triangulate = "COLLAPSE", LOD_RATIO, True
                with bpy.context.temp_override(object=c, active_object=c, selected_objects=[c],
                                               selected_editable_objects=[c]):
                    bpy.ops.object.modifier_apply(modifier=d.name)
                    if boxes:
                        print("[rm lite] %s: %d triangles of wall panels as plain boxes" % (o.name, sum(len(p.vertices) - 2 for p in boxes.polygons)), flush=True)
                        _add(c, boxes)
                    if c.data.has_custom_normals:
                        bpy.ops.mesh.customdata_custom_splitnormals_clear()
                    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(LOD_SHARP))
                done[key] = c.data
            c.name = o.name + "_LOD1"
            lod0 += t
        lod1 = tris(list(col.objects))                    # counted while still drawn, then hidden
        for c in col.objects:
            c.hide_render = True
            c.hide_viewport = True
        out = _abs(blend)[:-6] + "_lite.blend"
        bpy.ops.wm.save_as_mainfile(filepath=out, copy=True)
        lines.append("%s: whole %d -> %d; far level %d objects, %d -> %d (LOD1 x%.2f) -> %s" % (
            blend, all0, all1, len(col.objects), lod0, lod1, LOD_RATIO, os.path.basename(out)))
        print("[rm lite] " + lines[-1], flush=True)
    with open(os.path.join(stills(zone), "lite_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


def lodshot(zone):
    table = json.load(open(os.path.join(HERE, "rm_%s_light.json" % zone), encoding="utf-8"))
    for blend in table:
        lite_path = _abs(blend)[:-6] + "_lite.blend"
        shots = []
        frame = None
        for level in (0, 1):
            bpy.ops.wm.open_mainfile(filepath=lite_path)
            col = bpy.data.collections.get("%s LOD1" % zone)
            far = set(col.objects) if col else set()
            near = {o.name[:-5] for o in far}
            for o in bpy.context.scene.objects:
                if o in far:
                    o.hide_render = level == 0
                    o.hide_viewport = False
                elif level == 1 and o.name in near:
                    o.hide_render = True
            k.preview_materials()
            sc, cam = _scene()
            if frame is None:                             # one camera for both levels, from the room's side
                lo, hi = _box(models())
                c = (lo + hi) / 2
                to_room = Vector((ROOM_MID[0] - c.x, ROOM_MID[1] - c.y))
                yaw = math.degrees(math.atan2(to_room.x, -to_room.y)) if to_room.length > 4 else 30.0
                frame = ("far", c, yaw, 20, max(LOD_DIST, (hi - lo).length * .9))
            p = os.path.join(stills(zone), "_lod_%s_%d.png" % (os.path.basename(blend)[:-6], level))
            shoot(sc, cam, frame, p)
            shots.append(p)
        out = os.path.join(stills(zone), "lod_%s.png" % os.path.basename(blend)[:-6])
        P.pair(shots[0], shots[1], out)
        print("[rm lodshot] %s changed %.4f -> %s" % (blend, P.changed(P.pixels(shots[0]), P.pixels(shots[1])), out), flush=True)


def lodnear(zone):
    """lodshot's LOD0 | LOD1 pair, but from LOD_DIST metres at the zone's densest 3 m cell (the switch distance at the
    busiest spot, where a far copy would show first): stills/lighten/<zone>/lodnear_<blend>.png."""
    table = json.load(open(os.path.join(HERE, "rm_%s_light.json" % zone), encoding="utf-8"))
    for blend in table:
        lite_path = _abs(blend)[:-6] + "_lite.blend"
        shots, frame = [], None
        for level in (0, 1):
            bpy.ops.wm.open_mainfile(filepath=lite_path)
            col = bpy.data.collections.get("%s LOD1" % zone)
            far = set(col.objects) if col else set()
            near = {o.name[:-5] for o in far}
            for o in bpy.context.scene.objects:
                if o in far:
                    o.hide_render = level == 0
                    o.hide_viewport = False
                elif level == 1 and o.name in near:
                    o.hide_render = True
            bpy.context.view_layer.update()
            k.preview_materials()
            sc, cam = _scene()
            if frame is None:
                frame = ("lodnear", _dense([o for o in models() if o not in far])[0], 35, 15, LOD_DIST)
            p = os.path.join(stills(zone), "_lodnear_%s_%d.png" % (os.path.basename(blend)[:-6], level))
            shoot(sc, cam, frame, p)
            shots.append(p)
        out = os.path.join(stills(zone), "lodnear_%s.png" % os.path.basename(blend)[:-6])
        P.pair(shots[0], shots[1], out)
        print("[rm lodnear] %s changed %.4f -> %s" % (blend, P.changed(P.pixels(shots[0]), P.pixels(shots[1])), out), flush=True)


def main(argv):
    mode = argv[0]
    if mode == "count":
        for b in argv[1:]:
            bpy.ops.wm.open_mainfile(filepath=_abs(b))
            print("[rm count] %s %d" % (os.path.basename(b), tris(models())), flush=True)
    elif mode == "tune":
        blend, target = argv[1], argv[2]
        small = fix = planar = None
        ratios = []
        for a in argv[3:]:
            if a.startswith("small="):
                small = float(a[6:])
            elif a.startswith("fix="):
                a0, a1 = a[4:].split(":")
                fix = (float(a0), float(a1))
            elif a.startswith("planar="):
                planar = float(a[7:])
            else:
                ratios.append(float(a))
        tune(blend, target, ratios or [.9, .8, .65, .5], small, fix, planar)
    elif mode == "auto":
        auto(argv[1], argv[2])
    elif mode == "many":
        many(int(argv[1]), os.path.abspath(argv[2]))
    elif mode == "lite":
        lite(argv[1])
    elif mode == "lodshot":
        lodshot(argv[1])
    elif mode == "lodnear":
        lodnear(argv[1])


if __name__ == "__main__" and "--" in sys.argv:
    main(sys.argv[sys.argv.index("--") + 1:])
