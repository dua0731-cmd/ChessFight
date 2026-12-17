"""pg-top's share of the gallery's lightening (2026-12-13; the user, through the main session: "모양이 바뀌지 않는 선에서
경량화 ... 전이랑 후사진 비교해서 거기까지", then "경량화랑 LOD 끝까지 진행하고 다 되면 유니티에 적용"). G6, G7, G8's
north end wall, G0's crates and all of G1. (pg-shell's own pg_lighten.py is another file: its planar merge for G8.)

    blender -b --factory-startup --python pg_top_lighten.py -- tune <zone> <model> [small=<m>] [fix=<m>:<r>] [ratios...]
    blender -b --factory-startup --python pg_top_lighten.py -- batch <zone>/<model> [...]     (small step, then the rest)
    blender -b --factory-startup --python pg_top_lighten.py -- compare <zone> <model> <before.fbx> [tag]
    blender -b --factory-startup --python pg_top_lighten.py -- count <zone> [...]

LIGHT (below) holds, per exported model, what is taken off; install(k) makes pg_kit.export apply it to the collection's
meshes just before they go out, so a part's own script, run again, writes the same light model. One line pair in each
export script that takes part: `import pg_top_lighten` / `pg_top_lighten.install(k)` (after pg_kit is imported).

What apply() does to every mesh of the model (object names, origins, slots and positions untouched):
  1. planar: limited dissolve at `planar` degrees, never across a material or a UV seam (nothing moves);
  2. small: (size, ratio) - the loose pieces under `size` metres across (rivets, bolts, nails, caps) taken out,
     collapse-decimated to `ratio` on their own and joined back, so the big parts' rounded edges are not touched;
     ratio: Blender's collapse decimate of the rest (quadric: flat runs and the insides of bevels go first);
  3. the UVs as decimate carried them (they were laid before; a re-lay would shift the grain);
  4. the normals copied back from the untouched mesh (data transfer, nearest corner of a like-facing face), so the
     rounded edges' and the gilt's highlights stay where they were.
`tune` imports the model's FBX as it is now and renders it from a near and a game-distance view; then for each ratio
(smallest last) applies the same steps to a fresh copy and renders the same views. A pixel counts as changed when,
after a BLUR-pixel blur (the grain sliding a pixel does not count), a channel is off by more than DIFF. The smallest
ratio whose near view changes at most NEAR_MAX and far view FAR_MAX of the model's pixels is kept - the step before a
difference shows - with stills/lighten/<model>_pair_near|far.png (before | after).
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

STILLS = os.path.join(HERE, "stills", "lighten")
NEAR_MAX, FAR_MAX = .004, .002          # changed share of the model's pixels allowed
DIFF = .06                              # a channel off by more than this counts as changed
BLUR = 2                                # ...after this many pixels' box blur (of 1000 x 750)
SMALL = .15                             # metres: a "small piece"

# model -> what comes off. Filled from `batch` (12-13); before -> after in PLAN 3절 '경량화'.
LIGHT = {
    # small = the loose pieces under 15 cm (rivets, bolts, nails, caps) to that share; ratio = the rest (12-13 batch:
    # the step before a difference shows in the near / far views; stills/lighten/<model>_pair_*.png)
    "pg_g0_crates": {"small": [SMALL, .04]},                       # 305,424 -> 198,968 (1,680 nails / bolt heads)
    "pg_g7_hatch_rails": {"small": [SMALL, .15]},                  # the caps' rivets
    "pg_g7_ladders": {"small": [SMALL, .3]},                       # the straps' bolts (.04 made them faceted)
    "pg_g1_lintels": {"small": [SMALL, .04]},                      # 47,340 -> 44,804
    "pg_g7_leaf": {"small": [SMALL, .15]},                         # 14,010 -> 10,380 (the hinges' pins)
    "pg_g6_louver_rails": {"small": [SMALL, .04], "ratio": .8},    # 22,000 -> 14,814
    "pg_g6_louver_crank": {"ratio": .8},                           # 12,000 -> 9,600
    "pg_g6_louver_slat": {"small": [SMALL, .08], "ratio": .9},     # 2,400 -> 1,634 a slat (its thickness kept)
    "pg_g7_chute_back": {"small": [SMALL, .04]},                   # the nails (ratio .9 moved the side moulding)
    "pg_g7_sidewalls": {"small": [SMALL, .04], "ratio": .5},       # 33,440 -> 7,353 (the sweep's flat runs)
    "pg_g8_north_wall": {"small": [SMALL, .04]},                   # with its own LINE_SEGS 2 / back faces off (pg-shell's)
    "pg_g1_shavings": {"ratio": .9},                               # 51,460 -> 46,302
}
for _i in range(10):                                               # the ten torn canvases: one shape
    LIGHT["pg_g7_torn_%d" % _i] = {"small": [SMALL, .04], "ratio": .8}   # 16,000 -> 4,455 each


def _spec(spec):
    s = {"planar": 1.0, "ratio": 1.0, "normals": True, "small": None}
    s.update(spec or {})
    return s


def tris_of(obs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs if o.type == 'MESH')


def _decimate(ob, ratio):
    d = ob.modifiers.new("pg_top_lighten", 'DECIMATE')
    d.decimate_type = 'COLLAPSE'
    d.ratio = ratio
    d.use_collapse_triangulate = True
    with bpy.context.temp_override(object=ob, active_object=ob):
        bpy.ops.object.modifier_apply(modifier=d.name)


def _small_parts(ob, size, ratio):
    sc = max(ob.matrix_world.to_scale())
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    seen = set()
    small = []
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
    part = ob.copy()
    part.data = ob.data.copy()
    for c in ob.users_collection:
        c.objects.link(part)
    for target, drop_small in ((ob, True), (part, False)):
        b = bmesh.new()
        b.from_mesh(target.data)
        b.verts.ensure_lookup_table()
        gone = [x for x in b.verts if (x.index in keep) == drop_small]
        bmesh.ops.delete(b, geom=gone, context='VERTS')
        b.to_mesh(target.data)
        b.free()
    _decimate(part, ratio)
    with bpy.context.temp_override(active_object=ob, object=ob, selected_editable_objects=[ob, part], selected_objects=[ob, part]):
        bpy.ops.object.join()


def lighten_mesh(ob, spec):
    s = _spec(spec)
    sc = bpy.context.scene
    src = None
    if s["normals"]:
        src = ob.copy()
        src.data = ob.data.copy()
        sc.collection.objects.link(src)
        src.hide_render = True
    if s["planar"] and s["planar"] > 0:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(s["planar"]), use_dissolve_boundaries=False,
                                 verts=bm.verts[:], edges=bm.edges[:], delimit={'MATERIAL', 'SEAM', 'UV'})
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='BEAUTY', ngon_method='BEAUTY')
        bm.to_mesh(ob.data)
        bm.free()
    if s["small"]:
        _small_parts(ob, *s["small"])
    if s["ratio"] < 1.0:
        _decimate(ob, s["ratio"])
    if src is not None:
        dt = ob.modifiers.new("pg_top_lighten normals", 'DATA_TRANSFER')
        dt.object = src
        dt.use_loop_data = True
        dt.data_types_loops = {'CUSTOM_NORMAL'}
        dt.loop_mapping = 'NEAREST_POLYNOR'
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.object.modifier_apply(modifier=dt.name)
        bpy.data.objects.remove(src)


def apply(meshes, model, spec=None):
    spec = spec if spec is not None else LIGHT.get(model)
    if not spec:
        return 0, 0
    for ob in meshes:                      # as the FBX it was tuned on: modifiers applied (bevels' harden normals too)
        if ob.type == 'MESH':
            for m in list(ob.modifiers):
                with bpy.context.temp_override(object=ob, active_object=ob):
                    bpy.ops.object.modifier_apply(modifier=m.name)
    before = tris_of(meshes)
    for ob in meshes:
        if ob.type == 'MESH':
            lighten_mesh(ob, spec)
    after = tris_of(meshes)
    print("[top_lighten] %s: %d -> %d tris (%s)" % (model, before, after, json.dumps(spec)))
    return before, after


def install(k):
    """pg_kit.export, for this run, lightens the models in LIGHT first."""
    if getattr(k.export, "_pg_top_lighten", False):
        return
    original = k.export

    def export(collection_name, model, zone, frame_name=None, frame_index=0):
        if model in LIGHT:
            col = bpy.data.collections[collection_name]
            apply([o for o in col.all_objects if o.type == 'MESH'], model)
        return original(collection_name, model, zone, frame_name, frame_index)
    export._pg_top_lighten = True
    k.export = export


# ------------------------------------------------------------------ tune / batch / compare (FBX in, pictures out)

def fbx_path(zone, model):
    return os.path.normpath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "PortraitGallery", "Models", zone, model + ".fbx"))


def load(path, name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y")
    obs = [o for o in bpy.data.objects if o not in before]
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    for o in obs:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
    return col, [o for o in obs if o.type == 'MESH']


def bbox(meshes):
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def views(meshes):
    """(name, target, yaw, pitch, dist): far = the whole model; near = its heaviest object, close."""
    lo, hi = bbox(meshes)
    c = (lo + hi) / 2
    size = max((hi - lo).length, .5)
    big = max(meshes, key=lambda o: tris_of([o]))
    blo, bhi = bbox([big])
    bc = (blo + bhi) / 2
    bs = max((bhi - blo).length, .3)
    d = max(1.2, min(bs * .8, 3.0))
    # near from both sides: a wall-like part shows its face to one of them only
    return [("far", c, 30, 20, size * 1.15), ("near", bc, 35, 15, d), ("near2", bc, 215, 15, d)]


def setup():
    import pg_kit as k
    sc, cam = k.still_setup(1000, 750, lens=40)
    sc.render.film_transparent = True
    return sc, cam


def shoot(sc, cam, target, yaw, pitch, dist, out):
    import pg_kit as k
    k.aim(cam, target, yaw, pitch, dist)
    cam.data.clip_start = .01
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    return out


def pixels(path):
    import numpy as np
    im = bpy.data.images.load(path, check_existing=False)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], 4)
    bpy.data.images.remove(im)
    return a


def _blur(x, r=BLUR):
    import numpy as np
    out = x.copy()
    for ax in (0, 1):
        acc = np.zeros_like(out)
        for d in range(-r, r + 1):
            acc += np.roll(out, d, axis=ax)
        out = acc / (2 * r + 1)
    return out


def changed(a, b):
    import numpy as np
    mask = (a[..., 3] > .05) | (b[..., 3] > .05)
    d = np.abs(_blur(a[..., :3]) - _blur(b[..., :3])).max(axis=2) > DIFF
    d |= np.abs(a[..., 3] - b[..., 3]) > .5
    n = max(1, int(mask.sum()))
    return float((d & mask).sum()) / n


def pair(a_png, b_png, out):
    import numpy as np
    a, b = pixels(a_png), pixels(b_png)
    gap = np.ones((a.shape[0], 16, 4), dtype=np.float32)
    row = np.concatenate([a, gap, b], axis=1)
    alpha = row[..., 3:4]
    row = row * alpha + (1 - alpha)
    row[..., 3] = 1
    im = bpy.data.images.new("pair", row.shape[1], row.shape[0], alpha=False)
    im.pixels = row.ravel().tolist()
    im.filepath_raw = out
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def prepare():
    import pg_kit as k
    k.preview_materials()


def tune(zone, model, ratios, small=None, fix=None, tag="tune"):
    """Returns (best ratio or None, tris after it, tris before)."""
    os.makedirs(STILLS, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc, cam = setup()
    col, meshes = load(fbx_path(zone, model), "before")
    prepare()
    vs = views(meshes)
    base = {}
    for name, t, yaw, pitch, dist in vs:
        base[name] = shoot(sc, cam, t, yaw, pitch, dist, os.path.join(STILLS, "%s_before_%s.png" % (model, name)))
    before = tris_of(meshes)
    best = None
    for r in ratios:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc, cam = setup()
        col, meshes = load(fbx_path(zone, model), "after")
        if fix:
            spec = {"ratio": r, "small": fix}
        elif small:
            spec = {"small": (small, r)}
        else:
            spec = {"ratio": r}
        for o in meshes:
            lighten_mesh(o, spec)
        prepare()
        after = tris_of(meshes)
        ch = {}
        for name, t, yaw, pitch, dist in vs:
            p = shoot(sc, cam, t, yaw, pitch, dist, os.path.join(STILLS, "%s_try_%s.png" % (model, name)))
            ch[name] = changed(pixels(base[name]), pixels(p))
        ok = max(ch["near"], ch["near2"]) <= NEAR_MAX and ch["far"] <= FAR_MAX
        print("[tune] %s %s %.2f: %d -> %d tris, changed near %.4f / %.4f far %.4f %s" % (
            model, tag, r, before, after, ch["near"], ch["near2"], ch["far"], "ok" if ok else "SHOWS"))
        if not ok:
            break
        best = (r, after)
        for name, *_ in vs:
            os.replace(os.path.join(STILLS, "%s_try_%s.png" % (model, name)), os.path.join(STILLS, "%s_after_%s.png" % (model, name)))
    if best:
        for name, *_ in vs:
            pair(base[name], os.path.join(STILLS, "%s_after_%s.png" % (model, name)), os.path.join(STILLS, "%s_pair_%s.png" % (model, name)))
    return best, before


def batch(items):
    """Each zone/model: the small pieces first (ratios down to .04), then the rest (.9 down to .5) with that kept."""
    out = {}
    for item in items:
        zone, model = item.split("/")
        try:
            b1, before = tune(zone, model, [.15, .08, .04], small=SMALL, tag="small")
            rs = b1[0] if b1 else None
            fix = (SMALL, rs) if rs else (SMALL, 1.0)
            b2, _ = tune(zone, model, [.9, .8, .65, .5], fix=fix, tag="rest")
            spec = {}
            if rs:
                spec["small"] = [SMALL, rs]
            if b2:
                spec["ratio"] = b2[0]
            after = b2[1] if b2 else (b1[1] if b1 else before)
            out[model] = {"zone": zone, "spec": spec, "before": before, "after": after}
        except Exception as e:                                    # noqa: BLE001 - one model's trouble, not the batch's
            out[model] = {"zone": zone, "error": repr(e)}
        print("[batch] " + json.dumps({model: out[model]}))
        with open(os.path.join(STILLS, "batch_%s.json" % model), "w", encoding="utf-8") as f:
            json.dump(out[model], f)
    return out


def compare(zone, model, before_fbx, tag):
    """The old FBX (kept aside before the export) and the new one from the same views, side by side, with the counts."""
    os.makedirs(STILLS, exist_ok=True)
    shots = {}
    vs = None
    for which, path in (("old", before_fbx), ("new", fbx_path(zone, model))):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc, cam = setup()
        col, meshes = load(path, which)
        prepare()
        if vs is None:
            vs = views(meshes)
        shots[which] = ([shoot(sc, cam, t, yaw, pitch, dist, os.path.join(STILLS, "%s_%s_%s_%s.png" % (model, tag, which, name)))
                         for name, t, yaw, pitch, dist in vs], tris_of(meshes))
    res = {"model": model, "old": shots["old"][1], "new": shots["new"][1]}
    for i, (name, *_) in enumerate(vs):
        a, b = shots["old"][0][i], shots["new"][0][i]
        res[name] = changed(pixels(a), pixels(b))
        pair(a, b, os.path.join(STILLS, "%s_%s_pair_%s.png" % (model, tag, name)))
    print("[compare] " + json.dumps(res))


def count(zones):
    for zone in zones:
        d = os.path.dirname(fbx_path(zone, "x"))
        for f in sorted(os.listdir(d)):
            if f.endswith(".fbx"):
                bpy.ops.wm.read_factory_settings(use_empty=True)
                col, meshes = load(os.path.join(d, f), "c")
                print("[count] %s %s %d objects %d tris" % (zone, f[:-4], len(meshes), tris_of(meshes)))


def main(argv):
    mode = argv[0]
    if mode == "tune":
        zone, model = argv[1], argv[2]
        small = fix = None
        ratios = []
        for a in argv[3:]:
            if a.startswith("small="):
                small = float(a[6:])
            elif a.startswith("fix="):
                a0, a1 = a[4:].split(":")
                fix = (float(a0), float(a1))
            else:
                ratios.append(float(a))
        print("[tune] RESULT", tune(zone, model, ratios or [.9, .8, .65, .5], small, fix))
    elif mode == "batch":
        batch(argv[1:])
    elif mode == "compare":
        compare(argv[1], argv[2], argv[3], argv[4] if len(argv) > 4 else "v1")
    elif mode == "count":
        count(argv[1:])


if __name__ == "__main__" and "--" in sys.argv:
    main(sys.argv[sys.argv.index("--") + 1:])
