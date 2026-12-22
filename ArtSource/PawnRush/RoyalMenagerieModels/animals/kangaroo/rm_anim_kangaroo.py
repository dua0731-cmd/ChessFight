"""rm_anim_kangaroo.py - the royal menagerie's kangaroo (R1121, 1-7 왕실 동물원, beat ③), lightened and rigged.

The user (12-21): "애니메이션은 리깅 이런 부분 실사에 가깝게 자연스럽게 구현 할거고 ..." - Mixamo rigs two-legged people only,
so the four-legged animals are rigged here in Blender by script (the deform bones only, like the knight stables' horse
ks_r1072_horse_rig.py), and this step stops at the bend-test pictures: no clips, nothing in Unity yet.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_kangaroo.py
        -- [grid] [prep] [compare] [rig] [wpics] [poses] [export] [all]

Source: ../../tripo/kangaroo/*.fbx (the user's Tripo model, read only): one shell, 95,652 triangles, 1 m long (nose to tail
tip), standing, facing -Y, its 4096 maps (base colour, normal, roughness, metallic).

Stages (each reads the last one's .blend in WORK, %TEMP%/ChessFight_RM_anim, so only the results land here):
  prep    scale x5 (standing: head 3.75 m, ear tips 4.26 m - "서면 약 4 m", the design's beat ③; the grey box's crouched head
          is at 3.15 m, RoyalMenagerieBuilder.Devices.cs Kangaroos), the body's middle line onto x = 0, the origin on the
          ground between the feet, facing -Y; the tail (Tripo bent it to the kangaroo's left) straightened behind it;
          decimated to about TRIS on fresh UVs with the joints kept denser, every map baked from the original:
          base colour and normal 2048, roughness 1024, no metallic (an animal is not metal).
  compare before / after the lightening (stills/lighten_*.png).
  rig     the deform skeleton placed on the joints measured off this mesh (J below), bone heat weights, cleaned (no
          bone reaches across to the other leg, the tail, the ears; the pouch's own bones share out its skin by hand),
          even ramps round the pouch, across the crotch and over the thighs' weight steps, at most four bones a vertex;
          then every bone must weigh over 0.05 somewhere (PITFALLS 153) or the stage stops. Blender-only helpers (not
          exported): leg IK targets and poles. wpics: stills/weights.png, stills/bones.png.
  poses   bend tests, the rest pose beside each, white ground, at game distance and close
          (stills/bend_<pose>_{far,near}.png: crouch_pouch, tail_thump, hop_air, tip_pour, head_ears), the pouch's
          mouth and floor measured against the grey box's (stills/bend_numbers.json).
  export  Kangaroo_rig.fbx: the mesh and the deform bones, scale 1, no animation (not into Assets/ yet); read back
          into stills/fbx_check.json.
  grid    side / front / top pictures on a 0.25 m grid (stills/grid_*.png): where J was read from.

The kangaroo's frame: +x its left (it faces -Y), +y back (its nose at -y),
z up, metres, origin on the ground between its feet.
"""
import bpy
import bmesh
import glob
import json
import math
import os
import sys
import tempfile

import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, *[".."] * 5))
SRC = os.path.join(ROOT, "ArtSource", "PawnRush", "RoyalMenagerieModels", "tripo", "kangaroo")
STILLS = os.path.join(HERE, "stills")
TEXTURES = os.path.join(HERE, "textures")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_anim")
BLEND = os.path.join(HERE, "rm_anim_kangaroo.blend")
FBX = os.path.join(HERE, "Kangaroo_rig.fbx")
NAME = "Kangaroo"
for d in (STILLS, TEXTURES, WORK):
    os.makedirs(d, exist_ok=True)

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SCALE = 5.0        # Tripo's 1 m (nose to tail tip) -> 5 m: standing head 3.75 m, ears 4.26 m
TRIS = 12000
TEX = 2048         # base colour, normal
TEX_R = 1024       # roughness
BAKE_SAMPLES = 4

# ------------------------------------------------------------------ the joints (metres, the kangaroo's frame), read off
# stills/grid_side.png and grid_front.png (0.25 m lines) and checked on stills/rig_*.png. Left side only (+x); the right
# is the mirror. Spine and neck sit 60 % of the way from the belly line to the back line, as a kangaroo's do.
J = {
    "root": ((0, 0, 0), (0, -.6, 0)),
    "hips": ((0, .95, 1.95), (0, .76, 2.22)),
    "spine_01": ((0, .76, 2.22), (0, .62, 2.50)),
    "spine_02": ((0, .62, 2.50), (0, .46, 2.76)),
    "spine_03": ((0, .46, 2.76), (0, .34, 2.98)),
    "neck_01": ((0, .34, 2.98), (0, .29, 3.13)),
    "neck_02": ((0, .29, 3.13), (0, .26, 3.28)),
    "head": ((0, .26, 3.28), (0, -.40, 3.45)),
    "ear_01_l": ((.20, .39, 3.70), (.28, .57, 3.95)),
    "ear_02_l": ((.28, .57, 3.95), (.36, .78, 4.21)),
    "upperarm_l": ((.36, .22, 2.82), (.45, .19, 2.50)),
    "forearm_l": ((.45, .19, 2.50), (.52, -.40, 2.42)),
    "hand_l": ((.52, -.40, 2.42), (.54, -.58, 2.22)),
    "thigh_l": ((.42, .86, 2.05), (.56, .33, 1.25)),
    "shin_l": ((.56, .33, 1.25), (.55, .61, .24)),
    "foot_l": ((.55, .61, .24), (.60, -.29, .10)),
    "toe_l": ((.60, -.29, .10), (.62, -.70, .10)),
    # the tail down the middle of its cross-sections (measured every 0.25 m: it lies on the ground from y 3)
    "tail_01": ((0, 1.15, 1.80), (0, 1.65, 1.40)),
    "tail_02": ((0, 1.65, 1.40), (0, 2.15, .92)),
    "tail_03": ((0, 2.15, .92), (0, 2.65, .50)),
    "tail_04": ((0, 2.65, .50), (0, 3.15, .26)),
    "tail_05": ((0, 3.15, .26), (0, 3.65, .16)),
    "tail_06": ((0, 3.65, .16), (0, 4.22, .13)),
    # the pouch: the whole sack from where it hangs on the belly; its front lip (hinged low on the front wall) and its
    # two sides open the mouth. The mouth slants: the lip's top at z 1.7, the sides up to 2.0, the belly side 2.05.
    "pouch": ((0, .12, 1.95), (0, -.05, 1.08)),
    "pouch_lip": ((0, -.05, 1.25), (0, -.27, 1.70)),
    "pouch_l": ((.24, -.03, 1.15), (.55, -.03, 1.98)),
}
PARENT = {
    "hips": "root", "spine_01": "hips", "spine_02": "spine_01", "spine_03": "spine_02", "neck_01": "spine_03",
    "neck_02": "neck_01", "head": "neck_02", "ear_01_l": "head", "ear_02_l": "ear_01_l",
    "upperarm_l": "spine_03", "forearm_l": "upperarm_l", "hand_l": "forearm_l",
    "thigh_l": "hips", "shin_l": "thigh_l", "foot_l": "shin_l", "toe_l": "foot_l",
    "tail_01": "hips", "tail_02": "tail_01", "tail_03": "tail_02", "tail_04": "tail_03", "tail_05": "tail_04",
    "tail_06": "tail_05", "pouch": "hips", "pouch_lip": "pouch", "pouch_l": "pouch",
}
# where the decimation keeps more rings: the joints that fold (left side; the right is mirrored). Fixed points, not
# read from J, so that moving a bone later does not change the low mesh and its baked maps.
KEEP = {"hips": (0, .95, 1.95), "thigh_l": (.42, .86, 2.05), "shin_l": (.56, .33, 1.25), "foot_l": (.55, .61, .24),
        "toe_l": (.60, -.29, .10), "upperarm_l": (.36, .22, 2.82), "forearm_l": (.45, .19, 2.50),
        "hand_l": (.52, -.40, 2.42), "neck_01": (0, .34, 2.98), "head": (0, .26, 3.28), "tail_01": (0, 1.15, 1.92),
        "tail_02": (0, 1.65, 1.58), "ear_01_l": (.20, .39, 3.70)}


def log(*a):
    print("[kangaroo]", *a, flush=True)


def work(stage):
    return os.path.join(WORK, "kangaroo_%s.blend" % stage)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = 30
    return sc


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def activate(ob, *others):
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def smooth01(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


# ------------------------------------------------------------------ prep: place

def load_source():
    """The Tripo original, scaled, centred and its tail straightened: the bake's source ("hi")."""
    fbx = glob.glob(os.path.join(SRC, "*.fbx"))[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    ob.data.transform(Matrix.Scale(SCALE, 4) @ ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    me = ob.data
    v = np.array([tuple(p.co) for p in me.vertices])
    # the feet: low and in front of the tail's root
    feet = (v[:, 2] < .25) & (v[:, 1] < -.9)
    fx = (v[feet, 0].min() + v[feet, 0].max()) / 2
    fy = (v[feet, 1].min() + v[feet, 1].max()) / 2
    v[:, 0] -= fx
    v[:, 1] -= fy
    # the tail: its middle line x(y) behind the rump, moved onto x = 0 (blended in over its root)
    y0, y1 = .9, 1.9          # (origin's frame) behind y0 only the tail; full shift from y1 on
    ys = np.arange(y0, v[:, 1].max() + .05, .05)
    xs = []
    for a in ys:
        s = (v[:, 1] >= a) & (v[:, 1] < a + .05)
        xs.append((v[s, 0].min() + v[s, 0].max()) / 2 if s.sum() > 3 else np.nan)
    xs = np.array(xs)
    ok = ~np.isnan(xs)
    mid = np.interp(v[:, 1], ys[ok] + .025, xs[ok])
    k = smooth01((v[:, 1] - y0) / (y1 - y0))
    shift = np.where(v[:, 1] > y0, mid * k, 0.0)
    v[:, 0] -= shift
    log("feet middle (%.3f, %.3f) -> origin; tail tip moved %.2f m across" % (fx, fy, float(shift.max())))
    for i, p in enumerate(me.vertices):
        p.co = v[i]
    me.update()
    ob.name = me.name = NAME + " hi"
    for p in me.polygons:
        p.use_smooth = True
    return ob, fbx


def maps(fbx):
    fbm = os.path.splitext(fbx)[0] + ".fbm"
    out = {}
    for key in ("basecolor", "normal", "roughness"):
        f = glob.glob(os.path.join(fbm, "*_%s.jpg" % key))[0]
        img = bpy.data.images.load(f)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        out[key] = img
    return out


def wire(ob, name, imgs):
    """A Principled material on `ob` from images {basecolor, roughness, normal}; metallic 0."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    bsdf.inputs["Metallic"].default_value = 0.0
    tex = {}
    for key, socket in (("basecolor", "Base Color"), ("roughness", "Roughness")):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = imgs[key]
        nt.links.new(t.outputs[0], bsdf.inputs[socket])
        tex[key] = t
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = imgs["normal"]
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    tex["normal"] = tn
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return mat, dict(bsdf=bsdf, out=out, tex=tex)


# ------------------------------------------------------------------ grid pictures (where J was read)

def white_world(sc, engine="BLENDER_WORKBENCH"):
    sc.render.engine = engine
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("white")
    w.color = (1, 1, 1)
    sc.world = w
    if engine == "BLENDER_WORKBENCH":
        sh = sc.display.shading
        sh.light = "STUDIO"
        sh.color_type = "TEXTURE"
        sh.show_cavity = False


def ortho_cam(sc, size):
    cd = bpy.data.cameras.new("cam")
    cd.type = "ORTHO"
    cd.ortho_scale = size
    cam = bpy.data.objects.new("cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def grid_pictures(ob, extra=None, tag="grid", step=.25, res=1600):
    """Side (nose left), front and top pictures with metre lines (bold every metre, red at 0)."""
    sc = bpy.context.scene
    white_world(sc)
    sc.render.resolution_x = sc.render.resolution_y = res
    v = np.array([tuple(ob.matrix_world @ p.co) for p in ob.data.vertices])
    lo, hi = v.min(0), v.max(0)
    c = (lo + hi) / 2
    size = float((hi - lo).max()) * 1.08
    cam = ortho_cam(sc, size)
    views = {"side": ((1, 0, 0), (1, 2, 1)), "front": ((0, -1, 0), (0, 2, 1)), "top": ((0, 0, 1), (0, 1, 1))}
    for name, (d, ax) in views.items():
        d = Vector(d)
        cam.location = Vector(c) + d * size * 3
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler() if abs(d.z) < .9 else (0, 0, 0)
        f = os.path.join(STILLS, "%s_%s.png" % (tag, name))
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(f)
        W, H = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
        for k, dim in ((0, ax[0]), (1, ax[1])):
            lo_c = c[dim] - size / 2
            for g in np.arange(math.floor(lo_c / step) * step, lo_c + size + step, step):
                px = int(round((g - lo_c) / size * (W if k == 0 else H)))
                major = abs(g - round(g)) < 1e-6
                col = np.array((.9, .1, .1, 1) if abs(g) < 1e-6 else ((.1, .3, .9, 1) if major else (.55, .7, 1, 1)))
                if k == 0 and 0 <= px < W:
                    a[:, px:px + 1] = a[:, px:px + 1] * .45 + col * .55
                if k == 1 and 0 <= px < H:
                    a[px:px + 1, :] = a[px:px + 1, :] * .45 + col * .55
        if extra:
            extra(a, name, c, size, W, H)
        im.pixels.foreach_set(a.ravel())
        im.save()
        bpy.data.images.remove(im)
    bpy.data.objects.remove(cam)


def stage_grid():
    fresh()
    ob, fbx = load_source()
    wire(ob, "hi", maps(fbx))
    grid_pictures(ob)
    log("grid pictures written")


# ------------------------------------------------------------------ prep: lighten, fresh UVs, bake

def mirrored():
    """J with the right side added (x mirrored, _l -> _r)."""
    out = {}
    for k, (a, b) in J.items():
        out[k] = (Vector(a), Vector(b))
        if k.endswith("_l"):
            out[k[:-2] + "_r"] = (Vector((-a[0], a[1], a[2])), Vector((-b[0], b[1], b[2])))
    return out


def keep_group(ob, radius=.32, low=.3):
    """Vertex weights for the decimation: 1 where it may thin out freely, down to `low` round the folding joints (and
    the pouch's rim, which opens): Blender's collapse keeps the low-weight vertices longer."""
    v = np.array([tuple(p.co) for p in ob.data.vertices])
    w = np.ones(len(v))
    centres = []
    for k, c in KEEP.items():
        centres.append(np.array(c, dtype=float))
        if k.endswith("_l"):
            centres.append(np.array((-c[0], c[1], c[2]), dtype=float))
    for c in centres:
        d = np.linalg.norm(v - c, axis=1)
        w = np.minimum(w, low + (1 - low) * smooth01((d - radius * .5) / (radius * .5)))
    rim = (np.abs(v[:, 0]) < .62) & (v[:, 1] < .15) & (v[:, 2] > 1.8) & (v[:, 2] < 2.06)
    w[rim] = np.minimum(w[rim], low)
    g = ob.vertex_groups.new(name="keep")
    for i, x in enumerate(w):
        g.add([i], float(x), "REPLACE")
    return g


def unfold(low, hi, limit=35.0, crease=40.0, rounds=6):
    """12-21: the collapse folded a long thin triangle along the inside of a shin - a dark crease the normal bake then
    drew in (stills/lighten_*). A low face is folded when its normal turns more than `limit` degrees from the original
    surface under its corners - only where that surface is smooth (its normals at the three corners within `crease`
    of each other): in the original's own creases (the arm on the chest, the pouch's rim on the thigh) the nearest
    surface jumps between the two sides and is no guide. A folded face is first mended by turning one of its edges (no
    vertex moves); what is left has its corners relaxed toward their neighbours and put back on the original surface,
    a round kept only if it leaves fewer folded faces."""
    hbm = bmesh.new()
    hbm.from_mesh(hi.data)
    hbm.normal_update()
    tree = BVHTree.FromBMesh(hbm)
    bm = bmesh.new()
    bm.from_mesh(low.data)
    cl, cc = math.cos(math.radians(limit)), math.cos(math.radians(crease))
    under = {}

    def hn(v):
        k = v.index
        if k not in under or under[k][0] != v.co.to_tuple():
            _, n, _, _ = tree.find_nearest(v.co)
            under[k] = (v.co.to_tuple(), n)
        return under[k][1]

    def folded(f):
        ns = [hn(v) for v in f.verts]
        if min(ns[0].dot(ns[1]), ns[1].dot(ns[2]), ns[0].dot(ns[2])) < cc:
            return False
        f.normal_update()
        return f.normal.dot((ns[0] + ns[1] + ns[2]).normalized()) < cl

    def all_folded():
        bm.verts.index_update()
        return [f for f in bm.faces if folded(f)]

    bad = all_folded()
    first = len(bad)
    turned = 0
    for f in bad:
        if not f.is_valid or not folded(f):
            continue
        for e in sorted(f.edges, key=lambda e: -e.calc_length()):
            if len(e.link_faces) != 2:
                continue
            ne = bmesh.utils.edge_rotate(e, True)
            if ne is None:
                continue
            if any(folded(g) for g in ne.link_faces):
                bmesh.utils.edge_rotate(ne, False)
                continue
            turned += 1
            break
    bm.verts.index_update()
    under.clear()
    bad = all_folded()
    for r in range(rounds):
        if not bad:
            break
        keep = {v: v.co.copy() for f in bad for v in f.verts}
        for v in keep:
            nb = [e.other_vert(v).co for e in v.link_edges]
            q, _, _, _ = tree.find_nearest(v.co * .4 + sum(nb, Vector()) / len(nb) * .6)
            if q is not None:
                v.co = q
        now = all_folded()
        if len(now) >= len(bad):
            for v, c in keep.items():
                v.co = c
            break
        bad = now
    log("unfold: %d folded faces after the collapse, %d edges turned, %d left %s"
        % (first, turned, len(bad), [tuple(round(c, 2) for c in f.calc_center_median()) for f in bad[:8]]))
    bm.to_mesh(low.data)
    bm.free()
    hbm.free()
    return len(bad)


def make_low(hi):
    """The mesh the game draws: the original decimated to about TRIS (joints kept denser), smooth, fresh UVs."""
    me = hi.data.copy()
    low = bpy.data.objects.new(NAME, me)
    me.name = NAME
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    before = tris(me)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=.0005)
    bpy.ops.object.mode_set(mode="OBJECT")
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    keep_group(low)
    # the collapse with a vertex group stops short of its ratio: aim it until it lands within 3 %
    ratio = TRIS / before
    for _ in range(8):
        d = low.modifiers.new("lighten", "DECIMATE")
        d.ratio = ratio
        d.use_collapse_triangulate = True
        d.vertex_group = "keep"
        d.vertex_group_factor = .4
        d.use_symmetry = True
        d.symmetry_axis = "X"
        dg = bpy.context.evaluated_depsgraph_get()
        e = low.evaluated_get(dg).to_mesh()
        got = tris(e)
        low.evaluated_get(dg).to_mesh_clear()
        if abs(got - TRIS) <= .03 * TRIS:
            break
        low.modifiers.remove(d)
        ratio *= TRIS / got
    bpy.ops.object.modifier_apply(modifier=d.name)
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    unfold(low, hi)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in me.polygons:
        p.use_smooth = True
    low.data.materials.clear()
    log("decimated %d -> %d triangles (ratio %.4f), fresh UVs" % (before, tris(me), ratio))
    return low, before


def bake_maps(hi, low, m):
    """The original's maps onto the low mesh's fresh UVs (Cycles, selected to active): base colour and roughness through
    an emission shader, the normal in tangent space with the original's normal map in it. Writes textures/
    RM_Kangaroo_{Albedo,Normal,Roughness}.png and wires the low mesh with them."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = BAKE_SAMPLES
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = .03
    bk.max_ray_distance = .12
    bk.margin = 12
    try:
        bk.margin_type = "EXTEND"
    except (TypeError, AttributeError):
        pass
    bk.use_clear = True
    _, hn = wire(hi, "hi", m)
    hnt = hi.data.materials[0].node_tree
    emit = hnt.nodes.new("ShaderNodeEmission")
    lmat = bpy.data.materials.new("bake target")
    lmat.use_nodes = True
    target = lmat.node_tree.nodes.new("ShaderNodeTexImage")
    lmat.node_tree.nodes.active = target
    low.data.materials.clear()
    low.data.materials.append(lmat)
    baked = {}
    for key, size, cs, kind in (("basecolor", TEX, "sRGB", "Albedo"), ("roughness", TEX_R, "Non-Color", "Roughness"),
                                ("normal", TEX, "Non-Color", "Normal")):
        img = bpy.data.images.new("RM_%s_%s" % (NAME, kind), size, size, alpha=False)
        img.colorspace_settings.name = cs
        target.image = img
        for l in list(hnt.links):
            if l.to_node == hn["out"]:
                hnt.links.remove(l)
        if key == "normal":
            hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
        else:
            hnt.links.new(hn["tex"][key].outputs[0], emit.inputs["Color"])
            hnt.links.new(emit.outputs[0], hn["out"].inputs["Surface"])
        activate(low, hi)
        bpy.ops.object.bake(type="NORMAL" if key == "normal" else "EMIT", normal_space="TANGENT")
        img.filepath_raw = os.path.join(TEXTURES, "RM_%s_%s.png" % (NAME, kind))
        img.file_format = "PNG"
        img.save()
        baked[key] = img
        log("baked %s %d" % (kind, size))
    for l in list(hnt.links):
        if l.to_node == hn["out"]:
            hnt.links.remove(l)
    hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
    wire(low, "RM_" + NAME, baked)
    bpy.data.materials.remove(lmat)
    for img in baked.values():
        img.filepath = img.filepath_raw   # the blend points at textures/ (not packed)


def stage_prep():
    fresh()
    hi, fbx = load_source()
    m = maps(fbx)
    low, before = make_low(hi)
    bake_maps(hi, low, m)
    hi.hide_render = True
    hi.hide_set(True)
    info = {"source_tris": before, "low_tris": tris(low.data), "scale": SCALE}
    json.dump(info, open(os.path.join(WORK, "kangaroo_prep.json"), "w"))
    bpy.ops.wm.save_as_mainfile(filepath=work("prep"))
    log("prep saved", work("prep"))


# ------------------------------------------------------------------ pictures

def eevee(sc):
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng
            return eng
        except TypeError:
            continue
    sc.render.engine = "BLENDER_WORKBENCH"
    return "BLENDER_WORKBENCH"


def light_rig(sc):
    """A plain studio: white ground colour, a key sun and a soft fill (for every picture of this script)."""
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("studio")
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 1, 1, 1)
    bg.inputs["Strength"].default_value = .55
    sc.world = w
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.2),
                         ("fill", (math.radians(65), 0, math.radians(140)), 1.0)):
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = e
        ld.angle = math.radians(8)
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = rot
        sc.collection.objects.link(lo)


def persp_cam(sc, name, target, direction, dist, lens=50):
    cd = bpy.data.cameras.new(name)
    cd.lens = lens
    cd.clip_end = 500
    cam = bpy.data.objects.new(name, cd)
    sc.collection.objects.link(cam)
    d = Vector(direction).normalized()
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    return cam


def shoot(sc, cam, path, res=(900, 900)):
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    W, H = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
    bpy.data.images.remove(im)
    return a


def save_rgba(a, path):
    H, W = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), W, H, alpha=True)
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def side_by_side(panels, path, gap=8):
    H = max(p.shape[0] for p in panels)
    W = sum(p.shape[1] for p in panels) + gap * (len(panels) - 1)
    out = np.ones((H, W, 4), dtype=np.float32)
    x = 0
    for p in panels:
        out[H - p.shape[0]:, x:x + p.shape[1]] = p
        x += p.shape[1] + gap
    save_rgba(out, path)


def stage_compare():
    """Before / after the lightening at the same spots - the densest: the face, a foot, the pouch, an ear."""
    bpy.ops.wm.open_mainfile(filepath=work("prep"))
    sc = bpy.context.scene
    hi = bpy.data.objects[NAME + " hi"]
    low = bpy.data.objects[NAME]
    eng = eevee(sc)
    light_rig(sc)
    spots = {"face": ((0, -.2, 3.4), (-.55, -1, .25), 1.6), "foot": ((.6, -.2, .2), (.7, -1, .5), 1.7),
             "pouch": ((0, -.2, 1.6), (-.3, -1, .3), 2.0), "ear": ((.3, .55, 3.95), (.9, -.6, .35), 1.4),
             "whole": ((0, 1.0, 2.0), (-.8, -1, .3), 9.0)}
    for k, (t, d, dist) in spots.items():
        cam = persp_cam(sc, "c_" + k, t, d, dist)
        panels = []
        for show in (hi, low):
            for o in (hi, low):
                o.hide_render = o is not show
            panels.append(shoot(sc, cam, os.path.join(WORK, "cmp_%s.png" % k)))
        side_by_side(panels, os.path.join(STILLS, "lighten_%s.png" % k))
    hi.hide_render = True
    log("compare pictures (%s): stills/lighten_*.png (left original %d tris | right %d tris)"
        % (eng, tris(hi.data), tris(low.data)))


# ------------------------------------------------------------------ rig

# how far from its own line a bone may reach over the skin (m): the heat's weights are kept only inside these
REACH = {"root": 0, "hips": 1.15, "spine_01": .95, "spine_02": .9, "spine_03": .85, "neck_01": .6, "neck_02": .6,
         "head": .75, "ear_01": .36, "ear_02": .36, "upperarm": .32, "forearm": .26, "hand": .24, "thigh": .78,
         "shin": .34, "foot": .4, "toe": .4, "tail_01": .75, "tail_02": .62, "tail_03": .52, "tail_04": .45,
         "tail_05": .42, "tail_06": .38, "pouch": .75, "pouch_lip": .6, "pouch_l": .6}
SEAM = .4          # the ramp's width round the pouch (m over the skin), outside the sack
SEAM_IN = .15      # ... and inside it
FWD = Vector((0, -1, 0))
UP = Vector((0, 0, 1))


def order():
    """J's names (with the right side), parents before children."""
    names = list(mirrored())
    par = parents()
    done, out = set(), []
    while len(out) < len(names):
        for n in names:
            if n not in done and (n not in par or par[n] in done):
                out.append(n)
                done.add(n)
    return out


def parents():
    out = {}
    for k, p in PARENT.items():
        out[k] = p
        if k.endswith("_l"):
            out[k[:-2] + "_r"] = p[:-2] + "_r" if p.endswith("_l") else p
    return out


def build_armature():
    JJ = mirrored()
    par = parents()
    ad = bpy.data.armatures.new(NAME + "_rig")
    arm = bpy.data.objects.new(NAME + "_rig", ad)
    bpy.context.scene.collection.objects.link(arm)
    ad.display_type = "STICK"
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = ad.edit_bones
    for n in order():
        h, t = JJ[n]
        b = eb.new(n)
        b.head, b.tail = h, t
        d = (t - h).normalized()
        # the bend axis across the body: Z toward the front for bones that stand up, toward up for those that lie
        b.align_roll(FWD if abs(d.z) > .7 else UP)
        if n in par:
            b.parent = eb[par[n]]
            b.use_connect = (eb[par[n]].tail - h).length < 1e-4
    # Blender-only helpers (use_deform off; not in the FBX): a foot target at each hock, a knee pole ahead of each knee
    for s, sx in (("l", 1), ("r", -1)):
        h, t = JJ["foot_" + s]
        b = eb.new("ik_foot_" + s)
        b.head, b.tail = h, t
        b.align_roll(UP)
        b.parent = eb["root"]
        b.use_deform = False
        k = JJ["shin_" + s][0]
        p = eb.new("pole_knee_" + s)
        p.head = k + Vector((.15 * sx, -1.6, 0))
        p.tail = p.head + Vector((0, 0, .3))
        p.parent = eb["root"]
        p.use_deform = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def add_leg_ik(arm):
    """IK on each leg: thigh + shin reach the hock target, the foot lies as the target lies; the pole angle that keeps
    the rest pose still is searched for."""
    for s in ("l", "r"):
        shin = arm.pose.bones["shin_" + s]
        c = shin.constraints.new("IK")
        c.target, c.subtarget = arm, "ik_foot_" + s
        c.pole_target, c.pole_subtarget = arm, "pole_knee_" + s
        c.chain_count = 2
        rest = shin.bone.matrix_local.copy()
        best = (1e9, 0)
        for deg in range(-180, 180, 2):
            c.pole_angle = math.radians(deg)
            bpy.context.view_layer.update()
            err = (shin.matrix.to_translation() - rest.to_translation()).length + \
                (shin.matrix.col[1].to_3d() - rest.col[1].to_3d()).length
            if err < best[0]:
                best = (err, deg)
        lo = best[1]
        for deg10 in range((lo - 2) * 10, (lo + 2) * 10):
            c.pole_angle = math.radians(deg10 / 10)
            bpy.context.view_layer.update()
            err = (shin.matrix.to_translation() - rest.to_translation()).length + \
                (shin.matrix.col[1].to_3d() - rest.col[1].to_3d()).length
            if err < best[0]:
                best = (err, deg10 / 10)
        c.pole_angle = math.radians(best[1])
        foot = arm.pose.bones["foot_" + s]
        cr = foot.constraints.new("COPY_ROTATION")
        cr.target, cr.subtarget = arm, "ik_foot_" + s
        bpy.context.view_layer.update()
        log("leg IK %s: pole angle %.1f deg, rest error %.4f" % (s, best[1], best[0]))


def seg_dist(P, a, b):
    """Distance from points P to segment a-b, and the share along it."""
    a, b = np.array(a[:]), np.array(b[:])
    ab = b - a
    u = np.clip(((P - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
    return np.linalg.norm(P - (a + u[:, None] * ab), axis=1), u


def reach_of(n):
    base = n[:-2] if n.endswith(("_l", "_r")) else n
    if base in REACH:
        return REACH[base]
    return REACH[base.rsplit("_", 1)[0]] if base.rsplit("_", 1)[0] in REACH else .5


def weights_matrix(ob):
    names = [g.name for g in ob.vertex_groups]
    nv = len(ob.data.vertices)
    W = np.zeros((nv, len(names)))
    for v in ob.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    return names, W


def write_weights(ob, names, W):
    for j, n in enumerate(names):
        g = ob.vertex_groups[n]
        g.remove(list(range(len(W))))
        for i in np.nonzero(W[:, j])[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def edges_of(me):
    return np.array([tuple(e.vertices) for e in me.edges])


def smooth_masked(W, E, A, passes, k=.5):
    deg = np.bincount(E.ravel(), minlength=len(W)).astype(float)
    for _ in range(passes):
        S = np.zeros_like(W)
        np.add.at(S, E[:, 0], W[E[:, 1]])
        np.add.at(S, E[:, 1], W[E[:, 0]])
        W = W + k * (S / np.maximum(deg, 1)[:, None] - W)
        W *= A
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    return W


def graph_dist(P, E, seeds, limit):
    """Distance over the skin (along edges) from the seed vertices, up to `limit`."""
    import heapq
    adj = [[] for _ in range(len(P))]
    L = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
    for (a, b), l in zip(E, L):
        adj[a].append((b, l))
        adj[b].append((a, l))
    d = np.full(len(P), np.inf)
    hq = [(0.0, int(i)) for i in np.nonzero(seeds)[0]]
    for _, i in hq:
        d[i] = 0.0
    heapq.heapify(hq)
    while hq:
        di, i = heapq.heappop(hq)
        if di > d[i] or di > limit:
            continue
        for j, l in adj[i]:
            if di + l < d[j]:
                d[j] = di + l
                heapq.heappush(hq, (di + l, j))
    return d


def seam_blend(W, A, E, zone, passes=300):
    """Harmonic weights over `zone`: every zone vertex the mean of its neighbours, the rest held - a step between two
    bones' skin becomes an even ramp across the zone."""
    deg = np.bincount(E.ravel(), minlength=len(W)).astype(float)
    for _ in range(passes):
        S = np.zeros_like(W)
        np.add.at(S, E[:, 0], W[E[:, 1]])
        np.add.at(S, E[:, 1], W[E[:, 0]])
        M = S / np.maximum(deg, 1)[:, None] * A
        M /= np.maximum(M.sum(1, keepdims=True), 1e-9)
        W[zone] = M[zone]
    return W


def masks(P, names, JJ):
    """Which bone may move which skin (0..1): within its reach of its own line, on its own side, the legs and arms off
    the pouch and the tail, the ears off the face, the tail off the legs."""
    S = smooth01
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    A = np.zeros((len(P), len(names)))
    for j, n in enumerate(names):
        h, t = JJ[n]
        d, u = seg_dist(P, h, t)
        r = reach_of(n)
        if r <= 0:
            continue
        m = S((r - d) / (.35 * r))
        if n.endswith("_l"):
            m *= S((x + .02) / .1)
        if n.endswith("_r"):
            m *= S((-x + .02) / .1)
        base = n[:-2] if n.endswith(("_l", "_r")) else n
        if base in ("thigh", "shin", "foot", "toe"):
            m *= S((y - 1.25) / -.25)                      # not the tail
        if base == "thigh":
            m *= 1 - S((z - 2.0) / .2) * S((.6 - y) / .2)  # not the flank over the hip joint, in front
        if base in ("shin", "foot", "toe"):
            m *= 1 - S((z - 1.0) / .15) * S((.42 - np.abs(x)) / .08) * S((.22 - y) / .1)   # not the pouch's bottom
        if base.startswith("ear"):
            m *= S((z - 3.62) / .06)
        if base == "head":
            m *= S((z - 3.05) / .12)
        if base.startswith("tail"):
            m *= S((y - .95) / .15)
        A[:, j] = m
    return A


def pouch_weights(P, names, W, A, JJ):
    """The pouch's skin by hand (the heat leaves it to the hips and the thighs it touches): inside the sack - in front
    of the belly, between the thighs, from its bottom to the rim - the sack bone takes it from its root down; nearer
    the rim the front lip's bone takes the front and the sides' bones the sides."""
    S = smooth01
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    col = {n: i for i, n in enumerate(names)}
    # the sack: |x| under 0.62, in front of the belly's line (y under 0.18 at the bottom, 0.05 at the rim), z 0.98-2.06
    front = .18 - .13 * S((z - 1.1) / .9)
    sack = S((.62 - np.abs(x)) / .06) * S((front - y) / .06) * S((z - .97) / .05) * S((2.07 - z) / .04)
    # not the thighs' skin: outside 0.45 the sack's wall is only in front of the thigh's own front line
    thigh_front = -.12 + .5 * S((1.9 - z) / .8)
    sack *= 1 - S((np.abs(x) - .47) / .06) * S((y - thigh_front) / .06)
    ang = np.arctan2(np.abs(x), -(y - .05))       # 0 straight ahead (the lip), pi/2 to the side
    # the mouth's height round the sack: 1.66 ahead, 2.02 at the sides (measured); 0 low on the sack, 1 near the rim
    mouth = 1.66 + .36 * S((np.degrees(ang) - 25) / 65)
    rim = S((z - (mouth - .45)) / .35)
    lipness = S((1.0 - ang) / .45)
    side = 1 - lipness
    D = np.zeros_like(W)
    D[:, col["pouch"]] = 1 - rim * .85
    D[:, col["pouch_lip"]] = rim * .85 * lipness
    D[:, col["pouch_l"]] = rim * .85 * side * (x > 0)
    D[:, col["pouch_r"]] = rim * .85 * side * (x <= 0)
    keep = (1 - sack)[:, None]
    W = W * keep + D * sack[:, None]
    for n in ("pouch", "pouch_lip", "pouch_l", "pouch_r"):
        A[:, col[n]] = np.maximum(A[:, col[n]] * 0, sack)
    # the sack's root blends into the hips / spine along the belly
    return W, A, sack


def stage_rig():
    bpy.ops.wm.open_mainfile(filepath=work("prep"))
    low = bpy.data.objects[NAME]
    arm = build_armature()
    # automatic (bone heat) weights on the deform bones
    activate(arm, low)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    JJ = mirrored()
    names, W = weights_matrix(low)
    missing = [b.name for b in arm.data.bones if b.use_deform and b.name not in names]
    for n in missing:
        low.vertex_groups.new(name=n)
    names, W = weights_matrix(low)
    P = np.array([tuple(v.co) for v in low.data.vertices])
    E = edges_of(low.data)
    A = masks(P, names, JJ)
    col = {n: i for i, n in enumerate(names)}
    A[:, col["root"]] = 0
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    W, A, sack = pouch_weights(P, names, W, A, JJ)
    # skin no bone may move (out of every reach): its nearest bone, measured in reaches, takes it
    lone = A.max(1) < .05
    if lone.any():
        R = np.full((int(lone.sum()), len(names)), 1e9)
        for j, n in enumerate(names):
            if n == "root":
                continue
            d, _ = seg_dist(P[lone], *JJ[n])
            R[:, j] = d / reach_of(n)
        A[np.nonzero(lone)[0], R.argmin(1)] = 1
        log("%d vertices out of every reach, given to their nearest bone" % lone.sum())
    W *= A
    empty = W.sum(1) < 1e-6
    W[empty] = A[empty]
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    W = smooth_masked(W, E, A, 6)
    # 12-21: the crouch tore the pouch's side rim off the thighs (an edge 33 times its length): the heat gives the
    # haunch's front to the thigh right up to the rim. Over the skin within SEAM of the sack (above the knees) the
    # sack's bones, the hips and the thighs now share it in an even ramp instead.
    d_out = graph_dist(P, E, sack > .5, SEAM + .05)
    d_in = graph_dist(P, E, sack <= .5, SEAM_IN + .05)
    zone = ((sack <= .5) & (d_out < SEAM) | (sack > .5) & (d_in < SEAM_IN)) & (P[:, 2] > 1.25) & (P[:, 1] < 1.0)
    for n in ("pouch", "pouch_lip", "pouch_l", "pouch_r", "hips"):
        A[zone, col[n]] = 1.0
    A[zone & (P[:, 0] > .05), col["pouch_r"]] = 0
    A[zone & (P[:, 0] < -.05), col["pouch_l"]] = 0
    W = seam_blend(W, A, E, zone)
    # the crotch: between the thighs the two legs' weights meet in one edge; ramp them across the middle
    crotch = (np.abs(P[:, 0]) < .22) & (P[:, 2] > .8) & (P[:, 2] < 1.6) & (P[:, 1] > -.1) & (P[:, 1] < 1.2) & (sack <= .5)
    for n in ("thigh_l", "thigh_r", "hips"):
        A[crotch, col[n]] = 1.0
    W = seam_blend(W, A, E, crotch)
    # what is left: single edges round the pouch across which a thigh's weight still jumps (the sack's wall pressed
    # into the inner thigh's crease) - those edges' ends and two rings round them, ramped among the bones they share
    box = (np.abs(P[:, 0]) < .75) & (P[:, 1] < .6) & (P[:, 2] > 1.0) & (P[:, 2] < 2.2)
    th = [col["thigh_l"], col["thigh_r"]]
    step = np.abs(W[E[:, 0]][:, th] - W[E[:, 1]][:, th]).sum(1)
    fix = np.zeros(len(P), bool)
    fix[E[(step > .45) & box[E[:, 0]] & box[E[:, 1]]].ravel()] = True
    for _ in range(2):
        grow = fix.copy()
        grow[E[fix[E[:, 0]], 1]] = True
        grow[E[fix[E[:, 1]], 0]] = True
        fix = grow
    near = np.zeros_like(A)
    np.maximum.at(near, E[:, 0], (W[E[:, 1]] > .05).astype(float))
    np.maximum.at(near, E[:, 1], (W[E[:, 0]] > .05).astype(float))
    A[fix] = np.maximum(A[fix], near[fix])
    W = seam_blend(W, A, E, fix, passes=60)
    log("seam: %d vertices round the sack, %d in the crotch, %d at weight steps ramped"
        % (zone.sum(), crotch.sum(), fix.sum()))
    np.put_along_axis(W, np.argsort(-W, axis=1)[:, 4:], 0.0, axis=1)
    W[W < .01] = 0
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    write_weights(low, names, W)
    low.data.update()
    # PITFALLS 153: every deform bone must weigh over 0.05 somewhere, or Unity drops it
    peak = {n: float(W[:, col[n]].max()) for n in names}
    weak = [n for n in names if n != "root" and peak[n] <= .05]
    log("weights: %d deform bones, %d vertices, sack %d vertices; weakest %s"
        % (len(names), len(P), int((sack > .5).sum()),
           sorted(((round(v, 2), k) for k, v in peak.items() if k != "root"))[:5]))
    if weak:
        raise SystemExit("bones without weight: %s" % weak)
    add_leg_ik(arm)
    json.dump({"peak": peak}, open(os.path.join(WORK, "kangaroo_rig.json"), "w"), indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=work("rig"))
    log("rig saved", work("rig"))


# ------------------------------------------------------------------ pictures of the rig: weights, bones

PALETTE = {"root": (.5, .5, .5), "hips": (.85, .2, .2), "spine_01": (.95, .55, .1), "spine_02": (.95, .85, .1),
           "spine_03": (.6, .9, .2), "neck_01": (.2, .8, .4), "neck_02": (.1, .7, .7), "head": (.2, .4, .95),
           "ear_01": (.6, .3, .95), "ear_02": (.95, .3, .8), "upperarm": (.1, .9, .9), "forearm": (.9, .1, .5),
           "hand": (.3, .3, .3), "thigh": (.2, .6, .2), "shin": (.95, .95, .3), "foot": (.4, .2, .7),
           "toe": (.9, .6, .6), "tail_01": (.9, .3, .3), "tail_02": (.3, .9, .3), "tail_03": (.3, .3, .9),
           "tail_04": (.9, .9, .3), "tail_05": (.3, .9, .9), "tail_06": (.9, .3, .9), "pouch": (1, .5, 0),
           "pouch_lip": (.0, .5, 1), "pouch_l": (.7, 1, .3), "pouch_r": (1, .2, .6)}


def bone_colour(n):
    base = n[:-2] if n.endswith(("_l", "_r")) else n
    c = PALETTE.get(n, PALETTE.get(base, (.5, .5, .5)))
    if n.endswith("_r") and not n.startswith("pouch"):
        c = tuple(.55 * v for v in c)
    return c


def paint_weights(ob):
    names, W = weights_matrix(ob)
    C = np.array([bone_colour(n) for n in names])
    rgb = W @ C
    me = ob.data
    attr = me.color_attributes.get("weights") or me.color_attributes.new("weights", "FLOAT_COLOR", "POINT")
    data = np.ones((len(rgb), 4), dtype=np.float32)
    data[:, :3] = rgb
    attr.data.foreach_set("color", data.ravel())
    me.color_attributes.active_color = attr
    return attr


def stage_weight_pictures():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    low = bpy.data.objects[NAME]
    paint_weights(low)
    white_world(sc)
    sh = sc.display.shading
    sh.color_type = "VERTEX"
    sh.light = "FLAT"
    views = {"front": ((0, -1, .15), 9.5), "side": ((1, 0, .1), 9.5), "back": ((-.5, 1, .4), 10),
             "below": ((.4, -.8, -.5), 7.5)}
    panels = []
    for k, (d, dist) in views.items():
        cam = persp_cam(sc, "w_" + k, (0, .9, 2.0), d, dist)
        panels.append(shoot(sc, cam, os.path.join(WORK, "w_%s.png" % k), (800, 800)))
    side_by_side(panels, os.path.join(STILLS, "weights.png"))
    # the bones over the see-through skin, from the side and the front
    mat = bpy.data.materials.new("stick")
    mat.diffuse_color = (.9, .05, .05, 1)
    sticks = []
    arm = bpy.data.objects[NAME + "_rig"]
    for b in arm.data.bones:
        if not b.use_deform:
            continue
        h, t = b.head_local, b.tail_local
        L = (t - h).length
        bpy.ops.mesh.primitive_cylinder_add(radius=.025, depth=L, location=(h + t) / 2)
        c = bpy.context.active_object
        c.rotation_euler = (t - h).to_track_quat("Z", "Y").to_euler()
        c.data.materials.append(mat)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.045, location=h)
        bpy.context.active_object.data.materials.append(mat)
        sticks += [c, bpy.context.active_object]
    sh.color_type = "MATERIAL"
    sh.light = "STUDIO"
    sh.show_xray = True
    sh.xray_alpha = .35
    skin = bpy.data.materials.new("skin")
    skin.diffuse_color = (.75, .62, .5, 1)
    low.data.materials.append(skin)
    low.active_material_index = len(low.data.materials) - 1
    for p in low.data.polygons:
        p.material_index = len(low.data.materials) - 1
    panels = []
    for k, d in (("side", (1, 0, 0)), ("front", (0, -1, 0)), ("top", (0, .001, 1))):
        cd = bpy.data.cameras.new("o")
        cd.type = "ORTHO"
        cd.ortho_scale = 5.4
        cam = bpy.data.objects.new("o_" + k, cd)
        sc.collection.objects.link(cam)
        dd = Vector(d).normalized()
        cam.location = Vector((0, 1.7, 2.1)) + dd * 20
        cam.rotation_euler = (-dd).to_track_quat("-Z", "Y").to_euler() if k != "top" else (0, 0, 0)
        if k == "top":
            cam.location = Vector((0, 1.7, 30))
        panels.append(shoot(sc, cam, os.path.join(WORK, "b_%s.png" % k), (900, 900)))
    side_by_side(panels, os.path.join(STILLS, "bones.png"))
    log("weights and bones pictures: stills/weights.png, stills/bones.png")


# ------------------------------------------------------------------ bend tests

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
TAIL = ["tail_0%d" % i for i in range(1, 7)]
# the grey box's pouch (RoyalMenagerieTimes / RoyalMenagerieBuilder.Devices.cs Kangaroos): 1.4 wide, 1.2 deep, its lip
# 0.6 m over the ground; centre 0.95 m ahead of the device's root, whose feet are 0.35 ahead -> 0.6 ahead of our origin
GOAL = {"lip": .6, "width": 1.4, "depth": 1.2, "ahead": .6, "bottom": .1}
# how far the hips drop in the crouch: 0.7 brings the lip to 0.68 m and the mouth to 1.39 m wide; the floor stays at
# 0.37 (deeper folds the haunches over the pouch: 0.9 tore its side rim off the thighs, 12-21)
CROUCH_DROP = .7


def pose_reset(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
        pb.scale = Vector((1, 1, 1))
    bpy.context.view_layer.update()


def frame(pb):
    """The world rotation a bone's own (basis) turns and shifts are taken in, as its parents stand now."""
    if pb.parent:
        rest = pb.parent.bone.matrix_local.to_3x3().inverted() @ pb.bone.matrix_local.to_3x3()
        return pb.parent.matrix.to_3x3() @ rest
    return pb.bone.matrix_local.to_3x3()


def turn(arm, name, axis, deg):
    """Turn a bone about a world axis, about its own head, on top of what it and its parents have."""
    bpy.context.view_layer.update()
    pb = arm.pose.bones[name]
    ax = (frame(pb).inverted() @ Vector(axis)).normalized()
    pb.rotation_quaternion = Quaternion(ax, math.radians(deg)) @ pb.rotation_quaternion
    bpy.context.view_layer.update()


def move_world(arm, name, delta):
    bpy.context.view_layer.update()
    pb = arm.pose.bones[name]
    pb.location = pb.location + frame(pb).inverted() @ Vector(delta)
    bpy.context.view_layer.update()


def fit_angle(arm, name, axis, f, lo=-70, hi=70):
    """The turn about a world axis that brings f() nearest 0 (2 degree steps, then 0.1)."""
    pb = arm.pose.bones[name]
    q0 = pb.rotation_quaternion.copy()

    def at(deg):
        pb.rotation_quaternion = q0
        turn(arm, name, axis, deg)
        return abs(f())
    best = min((at(d), d) for d in range(lo, hi + 1, 2))
    c = best[1]
    best = min([best] + [(at(d / 10), d / 10) for d in range((c - 2) * 10, (c + 2) * 10 + 1)])
    at(best[1])
    return best[1]


def place_foot(arm, s, hock, direction):
    """A foot's IK target: its hock at a world point, the foot along a world direction."""
    pb = arm.pose.bones["ik_foot_" + s]
    move_world(arm, pb.name, Vector(hock) - pb.head)
    cur = (pb.tail - pb.head).normalized()
    ax, ang = cur.rotation_difference(Vector(direction).normalized()).to_axis_angle()
    turn(arm, pb.name, ax, math.degrees(ang))


def posed_verts(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    e = ob.evaluated_get(dg)
    me = e.to_mesh()
    a = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", a)
    e.to_mesh_clear()
    return a.reshape(-1, 3)


class Body:
    """The rest mesh's parts, by weight: the sack, its rim band, its inner wall, the lip, the tail - and how high
    each tail joint's underside sits under it."""

    def __init__(self, low, JJ):
        self.low = low
        names, W = weights_matrix(low)
        col = {n: i for i, n in enumerate(names)}
        self.names, self.W, self.col = names, W, col
        P = np.array([tuple(v.co) for v in low.data.vertices])
        N = np.array([tuple(v.normal) for v in low.data.vertices])
        self.P0 = P
        self.E = edges_of(low.data)
        self.sack = W[:, [col[n] for n in ("pouch", "pouch_lip", "pouch_l", "pouch_r")]].sum(1) > .5
        self.lip = W[:, col["pouch_lip"]] > .35
        d = P[:, :2] - np.array([0, .05])
        outw = (N[:, :2] * d).sum(1) / np.maximum(np.linalg.norm(d, axis=1), 1e-6)
        self.inner = self.sack & (outw < -.2)
        ang = np.degrees(np.arctan2(np.abs(P[:, 0]), -(P[:, 1] - .05)))
        mouth = 1.66 + .36 * smooth01((ang - 25) / 65)
        self.rim = self.sack & (P[:, 2] > mouth - .22)
        tailv = W[:, [col[t] for t in TAIL]].sum(1) > .5
        self.tail_under = []
        for n in TAIL:
            e = JJ[n][1]
            m = tailv & (np.abs(P[:, 1] - e.y) < .12)
            self.tail_under.append(float(e.z - P[m, 2].min()) if m.any() else .1)

    def pouch(self):
        P = posed_verts(self.low)
        r = P[self.rim]
        return {"bottom_in": round(float(P[self.inner, 2].min()), 3), "bottom_out": round(float(P[self.sack, 2].min()), 3),
                "lip": round(float(P[self.lip, 2].max()), 3), "width": round(float(r[:, 0].max() - r[:, 0].min()), 3),
                "mouth_front": round(float(r[:, 1].min()), 3), "mouth_back": round(float(r[:, 1].max()), 3),
                "ahead": round(float(-P[self.sack, 1].mean()), 3), "lowest": round(float(P[:, 2].min()), 3)}

    def stretch(self):
        """Edge length posed / rest: the worst stretch and squash, where (rest point) and whose bone."""
        P = posed_verts(self.low)
        E = self.E
        L0 = np.linalg.norm(self.P0[E[:, 0]] - self.P0[E[:, 1]], axis=1)
        L1 = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
        r = L1 / np.maximum(L0, 1e-6)

        def where(i):
            v = E[i, 0]
            return [round(float(c), 2) for c in self.P0[v]], self.names[int(np.argmax(self.W[v]))]
        hi, lo = int(np.argmax(r)), int(np.argmin(r))
        return {"p99": round(float(np.percentile(r, 99)), 2), "max": round(float(r[hi]), 2), "max_at": where(hi),
                "p1": round(float(np.percentile(r, 1)), 2), "min": round(float(r[lo]), 2), "min_at": where(lo),
                "lowest": round(float(P[:, 2].min()), 3)}


# how far over the ground each tail joint is left (on top of its own underside): the drop to the ground shared out
# along the tail - all of it at one joint creased the tail's root (stills/bend_tail_thump, 12-21)
TAIL_EASE = (.45, .2, .08, 0, 0, 0)


def lay_tail(arm, body, start=0, lift=.03):
    """Each tail bone from `start` turned so its end comes down to the ground (its underside just over it), easing in
    from the root."""
    for i in range(start, len(TAIL)):
        n = TAIL[i]
        t = body.tail_under[i] + lift + TAIL_EASE[i]
        fit_angle(arm, n, X, lambda: arm.pose.bones[n].tail.z - t)


def pose_crouch(arm, body, drop, lean=10.0, bow=20.0, lip=40.0, side=14.0, sag=.15, swing=-12.0, lay=True):
    """Beat ③'s first 1.8 s: down on its haunches, the back bowed in (the pelvis tips only `lean`: every degree it
    tips the thighs must fold back), knees a little out, the sack swung forward, sagging, its mouth pulled open, the
    face level, the arms toward the rim, the tail flat behind."""
    pose_reset(arm)
    move_world(arm, "hips", (0, -.2, -drop))
    turn(arm, "hips", X, lean)
    turn(arm, "spine_01", X, bow * .6)
    turn(arm, "spine_02", X, bow * .4)
    level = lean + bow
    for n, d in (("neck_01", -level * .35), ("neck_02", -level * .3), ("head", -level * .35)):
        turn(arm, n, X, d)
    for s, sx in (("l", 1), ("r", -1)):
        move_world(arm, "ik_foot_" + s, (.15 * sx, 0, 0))
        move_world(arm, "pole_knee_" + s, (.45 * sx, 0, 0))
        turn(arm, "upperarm_" + s, X, -25)
        turn(arm, "forearm_" + s, X, 15)
        turn(arm, "pouch_" + s, Y, side * sx)
    move_world(arm, "pouch", (0, -sag * .4, -sag))
    turn(arm, "pouch", X, swing)
    turn(arm, "pouch_lip", X, lip)
    if lay:
        lay_tail(arm, body)


def pose_tail(arm, body, drop, up):
    """Beat ③'s thump: the crouch with the tail raised (up > 0) or slammed flat (up = 0)."""
    pose_crouch(arm, body, drop, lay=not up)
    if up:      # carried up by the lean, then curled up evenly along its length
        for n in TAIL:
            turn(arm, n, X, up / len(TAIL))


def pose_hop(arm, lift=1.2, lean=30.0):
    """Mid-air over the ditch: the body pitched forward, legs stretched back, feet trailing, the tail out level as
    the counterweight, the arms tucked, the ears laid back."""
    pose_reset(arm)
    move_world(arm, "root", (0, 0, lift))
    turn(arm, "hips", X, lean)
    for n, d in (("neck_01", -12), ("neck_02", -8), ("head", -14)):
        turn(arm, n, X, d)
    for s, sx in (("l", 1), ("r", -1)):
        hip = arm.pose.bones["thigh_" + s].head.copy()
        place_foot(arm, s, hip + Vector((.04 * sx, .62, -.78)).normalized() * 1.92, (0, .78, -.62))
        turn(arm, "toe_" + s, X, 10)
        turn(arm, "upperarm_" + s, X, 25)
        turn(arm, "forearm_" + s, X, -40)
        turn(arm, "ear_01_" + s, X, -30)
        turn(arm, "ear_02_" + s, X, -15)
    for n, d in zip(TAIL, (-8, 4, 6, 6, 6, 6)):
        turn(arm, n, X, d)


def pose_tip(arm, body, drop, lean=35.0):
    """Beat ③'s pour: the crouched body tipped forward about its feet (RoyalMenagerieTimes.Roo turns the whole
    kangaroo), up on its toes, the sack swung forward and its lip folded down to empty it."""
    pose_crouch(arm, body, drop)
    toes = {s: arm.pose.bones["ik_foot_" + s].tail.copy() for s in "lr"}
    turn(arm, "root", X, lean)
    for s in "lr":
        pb = arm.pose.bones["ik_foot_" + s]
        move_world(arm, pb.name, toes[s] - pb.tail)
        turn(arm, "toe_" + s, X, -lean)
    turn(arm, "pouch", X, -30)
    turn(arm, "pouch_lip", X, 25)


def pose_head(arm):
    """The head turned to its right and down a little, one ear swivelled forward, the other laid back."""
    pose_reset(arm)
    for n, d in (("neck_01", 12), ("neck_02", 14), ("head", 18)):
        turn(arm, n, Z, -d)
    turn(arm, "head", X, 10)
    turn(arm, "ear_01_l", Z, -35)
    turn(arm, "ear_01_r", X, -40)
    turn(arm, "ear_02_r", X, -20)


def ground(sc):
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0))
    g = bpy.context.active_object
    m = bpy.data.materials.new("ground")
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (.92, .92, .92, 1)
    bsdf.inputs["Roughness"].default_value = .9
    g.data.materials.append(m)
    return g


def stage_poses():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    hi = bpy.data.objects.get(NAME + " hi")
    if hi:
        hi.hide_render = True
    eevee(sc)
    light_rig(sc)
    ground(sc)
    JJ = mirrored()
    body = Body(low, JJ)
    log("tail undersides over the ground at rest: %s" % [round(v, 2) for v in body.tail_under])
    pose_reset(arm)
    report = {"rest": {"pouch": body.pouch()}}
    drop = CROUCH_DROP
    for d in (.5, .6, .7, .8):
        pose_crouch(arm, body, d, lay=False)
        log("crouch drop %.1f: pouch %s, stretch p99 %.2f" % (d, body.pouch(), body.stretch()["p99"]))
    poses = {
        "crouch_pouch": [lambda: pose_crouch(arm, body, drop)],
        "tail_thump": [lambda: pose_tail(arm, body, drop, 36), lambda: pose_tail(arm, body, drop, 0)],
        "hop_air": [lambda: pose_hop(arm)],
        "tip_pour": [lambda: pose_tip(arm, body, drop)],
        "head_ears": [lambda: pose_head(arm)],
    }
    cams = {  # (target, direction, distance, lens): far = game distance, near = the bend up close
        "crouch_pouch": (((0, -.1, 1.4), (-.75, -1, .35), 12, 35), ((0, -.3, .9), (-.45, -1, .5), 4.6, 50)),
        "tail_thump": (((0, 1.7, 1.2), (1, .12, .3), 12, 35), ((0, 2.1, .7), (1, -.35, .45), 5.2, 50)),
        "hop_air": (((0, 1.0, 2.4), (1, -.3, .15), 14, 35), ((.3, 1.1, 2.0), (1, .25, .15), 5.8, 50)),
        "tip_pour": (((0, -.1, 1.4), (-.8, -1, .3), 12, 35), ((0, -.6, 1.0), (-.35, -1, .55), 4.8, 50)),
        "head_ears": (((0, .2, 3.0), (-.6, -1, .3), 9, 35), ((0, .15, 3.55), (-.45, -1, .2), 3.2, 50)),
    }
    for name, setters in poses.items():
        for k, (t, d, dist, lens) in zip(("far", "near"), cams[name]):
            cam = persp_cam(sc, "%s_%s" % (name, k), t, d, dist, lens)
            pose_reset(arm)
            panels = [shoot(sc, cam, os.path.join(WORK, "p_%s_%s_0.png" % (name, k)))]
            for i, setp in enumerate(setters):
                setp()
                panels.append(shoot(sc, cam, os.path.join(WORK, "p_%s_%s_%d.png" % (name, k, i + 1))))
            side_by_side(panels, os.path.join(STILLS, "bend_%s_%s.png" % (name, k)))
        for i, setp in enumerate(setters):
            setp()
            key = name if len(setters) == 1 else "%s_%d" % (name, i + 1)
            report[key] = {"stretch": body.stretch()}
            if name in ("crouch_pouch", "tip_pour"):
                report[key]["pouch"] = body.pouch()
            log("%s: %s" % (key, json.dumps(report[key])))
    report["crouch_drop"] = drop
    report["goal"] = GOAL
    json.dump(report, open(os.path.join(HERE, "stills", "bend_numbers.json"), "w"), indent=1)
    pose_reset(arm)
    log("bend pictures: stills/bend_*_{far,near}.png (left: rest), numbers stills/bend_numbers.json")


# ------------------------------------------------------------------ export

def stage_export():
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    for o in list(bpy.data.objects):
        if o not in (arm, low):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    pose_reset(arm)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    # read the FBX back: deform bones only, no helpers, the triangle count, every bone weighted
    fresh()
    bpy.ops.import_scene.fbx(filepath=FBX)
    a = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    m = next(o for o in bpy.data.objects if o.type == "MESH")
    bones = [b.name for b in a.data.bones]
    groups = {g.name for g in m.vertex_groups}
    out = {"bones": len(bones), "helpers_in_fbx": [b for b in bones if b.startswith(("ik_", "pole_"))],
           "tris": tris(m.data), "groups_missing": [b for b in bones if b not in groups and b != "root"],
           "size": [round(v, 2) for v in m.dimensions], "anims": len(bpy.data.actions)}
    json.dump(out, open(os.path.join(HERE, "stills", "fbx_check.json"), "w"), indent=1)
    log("export: %s  %s" % (FBX, out))


# ------------------------------------------------------------------ cycle: beat ③'s device cycle as one clip (12-21)
#
# Phase 2 (the user, by the production session: "이 맵은 애니메이션이 생명이다 사실적인 움직임과 애니메이션 그에따른 웃긴장면
# ... 공부한 후 어떻게 움직일 지 연구 후 애니메이션을 넣는다"): the motion worked out from the anatomy (NOTES.md 2단계) on
# the device's own clock. The clip is one RooCycle long and is to be SAMPLED at RoyalMenagerieTimes.RooPhase(i, t),
# never played, the model riding the grey kangaroo's transform (Roo: foot point, yaw, lean). So the clip holds the
# body's own motion only; where the feet must stay on the ground while the grey transform moves (the push-off, the
# landing, the tip) they are pinned in the world and solved back into the clip. Output: anim_test/ (not Assets/).

ANIM = os.path.join(HERE, "anim_test")
CYCLE_FBX = os.path.join(ANIM, "Kangaroo_cycle.fbx")
FPS = 30
# RoyalMenagerieTimes (read 12-21)
CZ, L1, L2 = 54.0, 4.4, 8.8
ROO_R = (38.5, 42.5, 46.5)
ROO_B, ROO_LAND_B, HAHA_B0, HAHA_B1 = 64.0, 48.0, 52.0, 62.0
TIER_R0, TIER_R1 = 36.0, 53.8
CROUCH, THUMP, HOP, TIP, BACK = 1.8, .6, 1.3, .8, 1.3
CYCLE = CROUCH + THUMP + HOP + TIP + BACK     # 5.8 s
T_HOP = CROUCH + THUMP                        # 2.4: the grey kangaroo leaves the east tier
T_LAND = T_HOP + HOP                          # 3.7: it is on the north-east tier
T_BACK = T_LAND + TIP                         # 4.5: it hops back, home again at 5.8 = 0
LEAN = 35.0
# 12-22 (the user's decision 2, "approved"): the hops are thrown - RoyalMenagerieTimes.Thrown, a parabola the whole HOP /
# BACK in the air under ROO_G (1.5 g), even speed across - in place of the old eased arc (0.97 s in the air, 2.7 g)
ROO_G = 14.7
TUCK_OUT, TUCK_IN = .34, .24   # the feet's swing off the ground after a push-off and onto it before a touch-down (s)
ROOT_BACK = .35       # the grey kangaroo's root is 0.35 m behind the model's feet (its grey feet sit at local z .35)
FRAMES = int(round(CYCLE * FPS))              # 174 frames; frame 174 is frame 0 again
WHICH = 0             # kangaroo 0 (r 38.5): at home the ha-ha's edge is 1.34 m behind its root


def u_pos(b, r, y=0.0):
    """RoyalMenagerieTimes.P, Unity's (x, y, z)."""
    a = math.radians(b)
    return Vector((r * math.sin(a), y, CZ + r * math.cos(a)))


def ease(k):
    k = min(max(k, 0.0), 1.0)
    return k * k * (3 - 2 * k)


def lerp_angle(a, b, t):
    """Mathf.LerpAngle."""
    d = (b - a) % 360.0
    if d > 180.0:
        d -= 360.0
    return a + d * min(max(t, 0.0), 1.0)


def thrown(a, b, k, seconds):
    """RoyalMenagerieTimes.Thrown: from a to b in `seconds` under ROO_G, k of the way (time)."""
    p = a.lerp(b, k)
    t = k * seconds
    up = (b.y - a.y + .5 * ROO_G * seconds * seconds) / seconds
    p.y = a.y + up * t - .5 * ROO_G * t * t
    return p


def roo(i, u):
    """RoyalMenagerieTimes.Roo at phase u: the foot point (Unity), yaw, lean (degrees)."""
    home, land = u_pos(ROO_B, ROO_R[i], L1), u_pos(ROO_LAND_B, ROO_R[i], L2)
    hy, ly = ROO_B + 90.0, ROO_LAND_B - 90.0
    u %= CYCLE
    if u < T_HOP:
        return home, hy, 0.0
    u -= T_HOP
    if u < HOP:
        k = u / HOP
        return thrown(home, land, k, HOP), lerp_angle(hy, ly, ease(k * 1.6)), 0.0
    u -= HOP
    if u < TIP:
        return land, ly, LEAN * math.sin(math.pi * u / TIP)
    u -= TIP
    j = u / BACK
    return thrown(land, home, j, BACK), lerp_angle(ly, hy, ease(j * 1.6)), 0.0


OFF = u_pos(ROO_B, ROO_R[WHICH], 0.0)


def to_scene(p):
    """Unity (x, y, z) -> this scene (x, z, y), kangaroo WHICH's home over the origin: the same picture from above
    (left-handed Unity to right-handed Blender is that swap)."""
    return Vector((p.x - OFF.x, p.z - OFF.z, p.y))


def ground_np(P):
    """The ground under scene points (x, y): the east tier 4.4 from the ha-ha's bearing 62, the north-east tier 8.8 up
    to its 52, the ha-ha's floor 0 between (radii not limited: the test looks at the ha-ha only)."""
    P = np.atleast_2d(P)
    b = np.degrees(np.arctan2(P[:, 0] + OFF.x, P[:, 1] + OFF.z - CZ))
    return np.where(b >= HAHA_B1, L1, np.where(b <= HAHA_B0, L2, 0.0))


def ground_at(x, y):
    return float(ground_np(np.array([[x, y]]))[0])


def root_matrix(u):
    """The grey kangaroo's transform at phase u, in this scene: Unity's Euler(lean, yaw, 0) at its foot point. Yaw is
    clockwise from above and the model faces -Y, so it turns pi - yaw about +Z; the lean tips its front down about X."""
    p, yaw, lean = roo(WHICH, u)
    return (Matrix.Translation(to_scene(p)) @ Matrix.Rotation(math.pi - math.radians(yaw), 4, "Z")
            @ Matrix.Rotation(math.radians(lean), 4, "X"))


def model_matrix(u):
    return root_matrix(u) @ Matrix.Translation((0, -ROOT_BACK, 0))


def curve(keys, u, period=CYCLE):
    """A periodic curve through (time, value) keys: cubic, slopes clamped like Blender's auto-clamped handles (a key
    that is a peak or a dip is flat there, no overshoot)."""
    ks = sorted(keys)
    u %= period
    ks = [(t - period, v) for t, v in ks[-2:]] + ks + [(t + period, v) for t, v in ks[:2]]
    i = max(j for j in range(len(ks) - 1) if ks[j][0] <= u)

    def slope(j):
        (t0, v0), (t1, v1), (t2, v2) = ks[j - 1], ks[j], ks[j + 1]
        d0, d1 = (v1 - v0) / (t1 - t0), (v2 - v1) / (t2 - t1)
        if d0 * d1 <= 0:
            return 0.0
        m = (v2 - v0) / (t2 - t0)
        return math.copysign(min(abs(m), 3 * min(abs(d0), abs(d1))), m)
    (t0, v0), (t1, v1) = ks[i], ks[i + 1]
    h = t1 - t0
    s = (u - t0) / h
    m0, m1 = slope(i) * h, slope(i + 1) * h
    return ((2 * s ** 3 - 3 * s ** 2 + 1) * v0 + (s ** 3 - 2 * s ** 2 + s) * m0 + (-2 * s ** 3 + 3 * s ** 2) * v1
            + (s ** 3 - s ** 2) * m1)


def sm(x):
    return float(smooth01(x))


# The body's own motion through the cycle (NOTES.md 2단계 2. 움직임 연구 has the why of each). Times in seconds of
# RooPhase: 0 home again (landed), 1.8 the tell, 2.4 the grey kangaroo leaves the ground, 3.7 it is on the north-east
# tier, 4.5 it hops back.
KEYS = {
    # hips lowered (m) from standing: the landing's give and recoil, the crouch, the dip as the feet slam, the push
    # (starting a little before the grey kangaroo moves), stretched out in the air
    "drop": ((0, .76), (.12, .86), (.36, .66), (.62, .72), (1.0, .70), (1.8, .70), (2.1, .74), (2.25, .80), (2.34, .90),
             (2.4, .80), (2.5, .62), (2.62, .45), (3.45, .45), (3.7, .76), (3.82, .86), (4.06, .68), (4.3, .72),
             (4.38, .80), (4.44, .90), (4.5, .80), (4.6, .62), (4.72, .45), (5.55, .45)),
    # the pelvis' forward tip (deg): upright as the legs drive, flat and forward over the top, upright again to land
    "pitch": ((0, 12), (.12, 16), (.4, 9), (1.0, 10), (1.8, 10), (2.3, 13), (2.36, 16), (2.5, 6), (2.85, 24), (3.15, 30),
              (3.45, 16), (3.62, 6), (3.7, 9), (3.82, 15), (4.05, 10), (4.36, 13), (4.46, 16), (4.6, 6), (4.95, 24),
              (5.25, 30), (5.55, 16), (5.72, 6)),
    # the back's curl (deg)
    "bow": ((0, 22), (.12, 28), (.4, 19), (1.0, 20), (1.8, 20), (2.3, 22), (2.36, 27), (2.5, 6), (3.0, 4), (3.4, 10),
            (3.62, 14), (3.7, 22), (3.82, 28), (4.05, 20), (4.36, 22), (4.46, 27), (4.6, 6), (5.1, 4), (5.5, 10),
            (5.72, 14)),
    # the head's pitch below level (deg): kept level by the neck, but down at the landing spot and into the pouch
    "look": ((0, 6), (.3, 2), (1.8, 0), (2.36, 6), (2.5, -8), (3.0, 4), (3.45, 14), (3.7, 8), (3.95, 22), (4.15, 38),
             (4.33, 30), (4.46, 6), (4.6, -8), (5.1, 4), (5.55, 14)),
    # the ears laid back (deg, - = back): up in the crouch, flat in the air
    "ears": ((0, -14), (.4, 0), (1.8, 0), (2.36, -8), (2.55, -35), (3.4, -28), (3.7, -12), (4.0, 0), (4.4, -6),
             (4.6, -35), (5.5, -28)),
    # the arms (upper arm, forearm; deg): toward the pouch's rim in the crouch, swung back by the push, tucked in the
    # air, forward to land, holding the rim as it tips
    "upper": ((0, -12), (.4, -25), (1.8, -25), (2.36, -10), (2.5, 22), (2.85, 25), (3.4, 12), (3.62, -15), (3.8, -20),
              (4.1, -35), (4.4, -28), (4.6, 22), (4.95, 25), (5.5, 12), (5.72, -15)),
    "fore": ((0, 10), (.4, 15), (1.8, 15), (2.36, 5), (2.52, -35), (3.3, -40), (3.62, 5), (3.8, 12), (4.1, 25),
             (4.4, 18), (4.62, -35), (5.4, -40), (5.72, 5)),
    # the pouch held open (0..1)
    "pouch": ((0, .25), (.5, 1), (1.8, 1), (2.36, 1), (2.55, 0), (3.6, 0), (3.78, .4), (3.95, 1), (4.42, .8), (4.6, 0),
              (5.7, 0)),
    # the tail held out (1) or lying limp (0)
    "tail": ((0, .5), (.35, 0), (1.8, 0), (2.3, 0), (2.45, .8), (2.55, 1), (3.5, 1), (3.75, .35), (3.95, 0), (4.38, 0),
             (4.5, .8), (4.6, 1), (5.6, 1)),
    # the tail's counter-swing (deg, tail_01; half on tail_02): lowest at the take-off, up as the legs swing forward
    "swing": ((0, 0), (1.8, 0), (2.36, 0), (2.52, -16), (2.9, 4), (3.3, 14), (3.55, 6), (3.75, 0), (4.46, 0),
              (4.62, -16), (5.0, 4), (5.4, 14), (5.65, 6)),
}

# The tell (NOTES.md 2단계: a kangaroo warns by thumping its HIND FEET, about 0.67 s of two pulses; no record of a tail
# thump; and at home the tail lies over the ha-ha's edge, where a slam would hit nothing). The grey box's two slams in
# THUMP fall at 2.1 and 2.4: both feet lifted and slammed twice, the second the push-off's start.
STAMPS = ((1.86, 2.0, 2.1, .22), (2.13, 2.26, 2.37, .15))     # start, top, slam, height (m)


def stamp(u):
    for a, p, i, h in STAMPS:
        if a <= u < p:
            return h * math.sin(math.pi * .5 * (u - a) / (p - a))
        if p <= u < i:
            return h * (1 - ((u - p) / (i - p)) ** 2)
    return 0.0


def jolt(u, at, size, decay=.14, hz=2.6):
    """A damped bounce after a hit at time `at` (wrapping round the cycle)."""
    d = (u - at) % CYCLE
    return 0.0 if d > 1.0 else size * math.exp(-d / decay) * math.cos(2 * math.pi * hz * d)


TAIL_ACTIVE = (-8, 4, 6, 6, 6, 6)    # pose_hop's: held out level behind as the counterweight, curling up to the tip
TAIL_LIMIT = (-35.0, 30.0)           # a tail joint's bend from rest, down / up (deg)
L_FOOT = (Vector(J["foot_l"][1]) - Vector(J["foot_l"][0])).length
LEG = ((Vector(J["thigh_l"][1]) - Vector(J["thigh_l"][0])).length
       + (Vector(J["shin_l"][1]) - Vector(J["shin_l"][0])).length)
LEG_REACH = .985 * LEG     # (not REACH: that is the weights' table, stage_rig)
# touch-down: the foot is on the ground only once the hip has come this near the hock - the knee already bent to
# about 140 deg (T fig. 3: 140 at landing), not reaching down straight-legged
TOUCH_REACH = .94 * LEG
# the push: over its last quarter second the heel rises with the leg's extension to HEEL_UP (the ball joint 171 ->
# about 113 deg at take-off, T fig. 3) - the toes push off last, not the flat foot
HEEL_UP = 62.0
PUSHES = ((2.33, 2.54), (4.46, 4.67))     # each ends on its last frame on the ground (take-offs 2.567, 4.700)

# 12-22, the thrown hops (ROO_G): the body's keys above were timed on the eased arc's contacts (take-off 2.567, landing
# 3.533, take-off 4.700, landing 5.667). On the parabola the feet leave as the grey kangaroo does and land as it arrives,
# so every hop-bound time is moved onto the new contacts (CONTACTS, as `stage_cycle` logs them) piecewise linearly: the
# tell and the push into the first take-off, the air between, the landing's give after it; the tip's own times (the pouch
# shaken and looked into, 3.95 - 4.2) stay, the push back is squeezed into the tip's end.
OLD_CONTACTS = (2.567, 3.533, 4.700, 5.667)
CONTACTS = (2.5, 3.633, 4.6, 5.767)          # the three kangaroos' logged contacts on the parabola, rounded to frames


def _retime_anchors():
    to1, td1, to2, td2 = CONTACTS
    return ((-CYCLE + 5.667, -CYCLE + td2), (.40, .40), (1.80, 1.80), (OLD_CONTACTS[0], to1), (OLD_CONTACTS[1], td1),
            (3.95, 3.95), (4.20, 4.20), (OLD_CONTACTS[2], to2), (OLD_CONTACTS[3], td2), (CYCLE + .40, CYCLE + .40))


def retime(u):
    """An old key time (on the eased arc's contacts) moved onto the thrown hops' (CONTACTS), in [0, CYCLE)."""
    a = _retime_anchors()
    w = u % CYCLE
    for x in (w, w + CYCLE, w - CYCLE):
        for (o0, n0), (o1, n1) in zip(a, a[1:]):
            if o0 <= x < o1:
                return (n0 + (n1 - n0) * (x - o0) / (o1 - o0)) % CYCLE
    return w


def _retime_all():
    global STAMPS, PUSHES
    for name, keys in list(KEYS.items()):
        KEYS[name] = tuple(sorted(((retime(t), v) for t, v in keys), key=lambda kv: kv[0]))
    STAMPS = tuple((retime(a), retime(p), retime(i), h) for a, p, i, h in STAMPS)
    PUSHES = tuple((retime(a), retime(b)) for a, b in PUSHES)


_retime_all()
# the landing: toes first, the heel up HEEL_LAND (the ankle about 145 deg, T fig. 3: 141-151 at landing), rolled
# down over 0.15 s as the leg takes the weight
HEEL_LAND = 35.0
HEEL0 = math.degrees(math.asin((J["foot_l"][0][2] - J["foot_l"][1][2]) / L_FOOT))   # the foot's rest slope
BALL = Vector((J["foot_l"][1][0] + .15, J["foot_l"][1][1], J["foot_l"][1][2]))      # the crouch's ball (feet .15 out)
# the feet in the air, from the hip joint (left; x mirrored): pose_hop's legs out behind, then swung under, ready
TRAIL = (Vector((.04, .62, -.78)).normalized() * 1.92, Vector((0, .78, -.62)).normalized())
READY = (Vector((.06, -.30, -.95)).normalized() * 1.88, Vector((0, -.85, -.5)).normalized())
UPV = Vector((0, 0, 1))


def pins_at(u):
    """Where the balls of the feet rest on the ground at phase u (world) and which way the feet point (level)."""
    M = model_matrix(u)
    out = {}
    for s, sx in (("l", 1), ("r", -1)):
        b = M @ Vector((BALL.x * sx, BALL.y, BALL.z))
        h = M.to_3x3() @ Vector((.05 * sx, -.9, 0))
        h.z = 0
        out[s] = (b, h.normalized())
    return out


def heel_min(u):
    """The least heel rise (deg over flat) at phase u: HEEL0 (resting) but in the pushes."""
    for a, b in PUSHES:
        if a <= u:
            if u < b:
                return HEEL0 + (HEEL_UP - HEEL0) * sm((u - a) / (b - a))
            if u < b + .4:
                return HEEL_UP
    return HEEL0


def heel(H, b, h, lift=0.0, least=None, reach=None):
    """The foot rolled up about its ball only as far as the leg needs to reach (the heel stays down while the leg can
    reach it, rises late in the push - NOTES: heel up at 80 % of the stance). None when even up on its toes the leg
    cannot: the foot is off the ground."""
    b = b + UPV * lift
    for d in np.arange(max(HEEL0, least or HEEL0), 80.01, .5):
        th = math.radians(d)
        hock = b + (-h * math.cos(th) + UPV * math.sin(th)) * L_FOOT
        if (H - hock).length <= (reach or LEG_REACH):
            return hock, b
    return None


def level_head(arm, Mw, rest_pitch, down):
    """Neck and head turned so the head's line is `down` degrees under its rest pitch in the world (the head kept
    steady whatever the body does), shared 35 / 30 / 35."""
    for _ in range(2):
        pb = arm.pose.bones["head"]
        d = Mw.to_3x3() @ (pb.tail - pb.head)
        err = math.degrees(math.atan2(d.z, math.hypot(d.x, d.y))) - (rest_pitch - down)
        for n, k in (("neck_01", .35), ("neck_02", .3), ("head", .35)):
            turn(arm, n, X, err * k)


def ground_wide(x, y, r):
    """The ground's height under a round thing of radius r there (the highest of its middle and four sides): keeps a
    tail hanging over the ha-ha's edge its own thickness off the wall."""
    return float(ground_np(np.array([[x, y], [x + r, y], [x - r, y], [x, y + r], [x, y - r]])).max())


def drape(arm, body, i, Mw, limp=True):
    """Tail bone i's turn (deg, about the body's X), from the lowest a joint bends (TAIL_LIMIT) raised until no point
    along it is under the ground (or inside the ha-ha's wall) by its own thickness. With `limp` (a limp tail's own
    angle) also never past hanging straight down: a heavy tail over the ha-ha's edge hangs, it does not curl back
    under. Without, it is the floor the held-out tail is kept over."""
    n = TAIL[i]
    pb = arm.pose.bones[n]
    head, v = pb.head.copy(), pb.tail - pb.head
    R3 = Mw.to_3x3()
    m = Vector(R3.row[2])
    a = Vector((1, 0, 0))
    w0 = (Mw @ head).z
    r = max(body.tail_under[i], .08)
    clear = body.tail_under[i] + .03 + TAIL_EASE[i]
    phi = math.radians(TAIL_LIMIT[0])
    if limp:
        down = R3.inverted() @ Vector((0, 0, -1))
        vp, dp = Vector((0, v.y, v.z)), Vector((0, down.y, down.z))
        phi = max(math.radians(TAIL_LIMIT[0]), math.atan2(a.dot(vp.cross(dp)), vp.dot(dp)))
    for _ in range(8):
        worst = phi
        for s in (.2, .4, .6, .8, 1.0):
            vs = v * s
            p = Mw @ (head + Quaternion(a, phi) @ vs)
            g = ground_wide(p.x, p.y, r) + clear
            if p.z >= g - 1e-3:
                continue
            A = m.dot(vs) - m.dot(a) * a.dot(vs)
            B = m.dot(a.cross(vs))
            Rr = math.hypot(A, B)
            D = g - w0 - m.dot(a) * a.dot(vs)
            need = math.radians(TAIL_LIMIT[1]) if D >= Rr else \
                (math.atan2(B, A) - math.acos(max(-1.0, D / Rr)) + math.pi) % (2 * math.pi) - math.pi
            worst = max(worst, need)
        if worst <= phi + 1e-4:
            break
        phi = worst
    return min(math.degrees(phi), TAIL_LIMIT[1])


def phase_name(u, ev):
    """The phase's Korean name for the film's caption."""
    names = ((.5, "착지 · 주머니 벌림"), (CROUCH, "웅크려 주머니 벌림 · 기다림"), (T_HOP, "뒷발 구르기 두 번 (뜀 신호)"),
             (ev["to1"], "도약 — 발로 밀기"), (ev["td1"], "공중 — 꼬리로 균형"), (T_LAND, "착지 — 다리로 받음"),
             (T_BACK, "숙여 쏟기"), (ev["to2"], "돌아가는 도약"), (ev["td2"], "공중"), (CYCLE, "착지 — 다리로 받음"))
    for t, n in names:
        if u < t:
            return n
    return names[-1][1]


def stage_cycle(which=None, export=True):
    """The clip: posed frame by frame on the grey kangaroo's path, the feet solved onto the ground, baked to keys on
    the deform bones, checked (feet on the ground, nothing under it, stretch), exported. With `which`, on that
    kangaroo's own path (its hop's chord, its distance to the ha-ha's edge); with export False only the poses and the
    numbers come back (rm_bake_kangaroo_clips.py)."""
    global WHICH, OFF
    if which is not None:
        WHICH = which
        OFF = u_pos(ROO_B, ROO_R[WHICH], 0.0)
    os.makedirs(ANIM, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=work("rig"))
    sc = bpy.context.scene
    sc.render.fps = FPS
    arm = bpy.data.objects[NAME + "_rig"]
    low = bpy.data.objects[NAME]
    hi = bpy.data.objects.get(NAME + " hi")
    if hi:
        bpy.data.objects.remove(hi, do_unlink=True)
    mods = [m for m in low.modifiers if m.type == "ARMATURE"]
    JJ = mirrored()
    body = Body(low, JJ)
    pose_reset(arm)
    hd = JJ["head"][1] - JJ["head"][0]
    rest_pitch = math.degrees(math.atan2(hd.z, math.hypot(hd.x, hd.y)))

    def mesh(on):
        for m in mods:
            m.show_viewport = on

    def pose_body(u, Mw):
        """Everything but the tail and the feet (which need it)."""
        pose_reset(arm)
        lift = stamp(u)
        rock = lift / .22                                     # back onto the tail as the feet come up
        drop = curve(KEYS["drop"], u) + jolt(u, STAMPS[0][2], .05)
        hold = curve(KEYS["tail"], u)
        move_world(arm, "hips", (0, -.2 + .15 * hold + .08 * rock, -drop))
        turn(arm, "hips", X, curve(KEYS["pitch"], u) - 4 * rock)
        bow = curve(KEYS["bow"], u)
        turn(arm, "spine_01", X, bow * .6)
        turn(arm, "spine_02", X, bow * .4)
        up, fore, ears = curve(KEYS["upper"], u), curve(KEYS["fore"], u), curve(KEYS["ears"], u)
        for s, sx in (("l", 1), ("r", -1)):
            move_world(arm, "pole_knee_" + s, (.45 * sx, 0, 0))
            turn(arm, "upperarm_" + s, X, up)
            turn(arm, "forearm_" + s, X, fore)
            turn(arm, "ear_01_" + s, X, ears)
            turn(arm, "ear_02_" + s, X, ears * .5)
        level_head(arm, Mw, rest_pitch, curve(KEYS["look"], u))
        # the head leads the turn in the air: it looks where the body is going a quarter second on
        lead = max(-40.0, min(40.0, lerp_angle(0, roo(WHICH, u + .25)[1] - roo(WHICH, u)[1], 1)))
        for n, k in (("neck_01", .3), ("neck_02", .3), ("head", .4)):
            turn(arm, n, Z, -lead * k)

    # pass 1: the hip joints' path, for when each foot can reach the ground
    mesh(False)
    H = {"l": [], "r": []}
    Ms = []
    for f in range(FRAMES):
        u = f / FPS
        Mw = model_matrix(u)
        arm.matrix_world = Mw
        Ms.append(Mw)
        pose_body(u, Mw)
        for s in "lr":
            H[s].append(Mw @ arm.pose.bones["thigh_" + s].head)
    home, land = pins_at(0.0), pins_at(T_LAND)

    def can(f, pins, reach=None, least=None):
        return all(heel(H[s][f], *pins[s], 0.0, least or heel_min(f / FPS), reach) is not None for s in "lr")
    f_hop, f_land, f_back = (int(round(t * FPS)) for t in (T_HOP, T_LAND, T_BACK))
    to1 = next((f for f in range(f_hop, f_land) if not can(f, home)), f_land)
    td1 = f_land
    while td1 - 1 > to1 and can(td1 - 1, land, TOUCH_REACH, HEEL_LAND):
        td1 -= 1
    to2 = next((f for f in range(f_back, FRAMES) if not can(f, land)), FRAMES)
    td2 = FRAMES
    while td2 - 1 > to2 and can(td2 - 1, home, TOUCH_REACH, HEEL_LAND):
        td2 -= 1
    ev = {"to1": to1 / FPS, "td1": td1 / FPS, "to2": to2 / FPS, "td2": td2 / FPS}
    log("contacts: push-off ends %.3f s, lands %.3f s (the grey arrives %.1f), pushes off %.3f, lands %.3f (home %.1f)"
        % (ev["to1"], ev["td1"], T_LAND, ev["to2"], ev["td2"], CYCLE))

    def stance_at(f, pins):
        """The feet's hock and ball in armature space at frame f, pinned to `pins`."""
        inv = Ms[f].inverted()
        out = {}
        lift = stamp(f / FPS) if pins is home and f < f_hop else 0.0
        # the first 0.3 s after a touch-down keep the knee bent as it landed (the hips sink from there)
        since = min(f - td1 if f >= td1 else 99, (f - td2) % FRAMES)
        soft = since < .3 * FPS
        least = max(heel_min(f / FPS), HEEL0 + (HEEL_LAND - HEEL0) * (1 - sm(since / (.15 * FPS))))
        for s in "lr":
            r = heel(H[s][f], *pins[s], lift, least, TOUCH_REACH if soft else None)
            if r is None:   # past reach by a frame's rounding: as far up on the toes as it goes
                b = pins[s][0] + UPV * lift
                r = (b + (-pins[s][1] * math.cos(math.radians(80)) + UPV * math.sin(math.radians(80))) * L_FOOT, b)
            out[s] = (inv @ r[0], inv @ r[1])
        return out
    edges = {"to1": stance_at(to1 - 1, home), "td1": stance_at(td1, land), "to2": stance_at(to2 - 1, land),
             "td2": stance_at(td2 % FRAMES, home)}

    def feet(f, Mw):
        u = f / FPS
        if f < to1 or f >= td2:
            st = stance_at(f, home)
        elif td1 <= f < to2:
            st = stance_at(f, land)
        else:
            st = None
        if st:
            for s in "lr":
                hock, ball = st[s]
                place_foot(arm, s, hock, ball - hock)
                flat_toe(s, Mw)
            return True
        a, b, ea, eb = (to1, td1, "to1", "td1") if f < td1 else (to2, td2, "to2", "td2")
        k = (f - a) / max(b - a, 1)
        swing = sm((k - .35) / .4)
        # 12-22: the feet tuck in over TUCK_OUT after the push-off and reach for the ground over TUCK_IN before it (they
        # were 0.15 / 0.14 s: a ball of the foot swung about 2.5 m across a frame, 60 - 80 m/s, in Unity's P40)
        wa, wb = sm((f - a) / (TUCK_OUT * FPS)), sm((f - (b - TUCK_IN * FPS)) / (TUCK_IN * FPS))
        for s, sx in (("l", 1), ("r", -1)):
            hip = arm.pose.bones["thigh_" + s].head
            off = TRAIL[0].lerp(READY[0], swing)
            d_air = TRAIL[1].lerp(READY[1], swing).normalized()
            p_air = hip + Vector((off.x * sx, off.y, off.z))
            p0, b0 = edges[ea][s]
            p1, b1 = edges[eb][s]
            p = p0.lerp(p_air, wa).lerp(p1, wb)
            d = (b0 - p0).normalized().lerp(d_air, wa).lerp((b1 - p1).normalized(), wb).normalized()
            place_foot(arm, s, p, d)
            flat = flat_toe(s, Mw, apply=False)
            turn(arm, "toe_" + s, X, flat + (10 + (-12 - 10) * swing - flat) * min(wa, 1 - wb))
            # 12-22: on the parabola the body leaves slower at first than on the old arc, so a foot just off the ground
            # (or about to land) could swing a few cm into it - lifted until its ball and toe are as high over the
            # ground as they stand at rest
            if wa < 1 or wb > 0:
                low = 0.0
                for bone, rest_h in (("foot_" + s, J["foot_l"][1][2]), ("toe_" + s, J["toe_l"][1][2])):
                    q = Mw @ arm.pose.bones[bone].tail
                    low = max(low, ground_at(q.x, q.y) + rest_h - .005 - q.z)
                if low > 0:
                    place_foot(arm, s, p + Mw.inverted().to_3x3() @ Vector((0, 0, low)), d)
                    turn(arm, "toe_" + s, X, flat + (10 + (-12 - 10) * swing - flat) * min(wa, 1 - wb))
        return False

    def flat_toe(s, Mw, apply=True):
        pb = arm.pose.bones["toe_" + s]
        d = Mw.to_3x3() @ (pb.tail - pb.head)
        ang = math.degrees(math.atan2(d.z, math.hypot(d.x, d.y)))
        if apply:
            turn(arm, pb.name, X, ang)
        return ang

    hits = (STAMPS[0][2], ev["td1"], ev["td2"] % CYCLE)
    deform = [b.name for b in arm.data.bones if b.use_deform]
    check = ("toe_l", "toe_r", "head", "tail_06", "pouch_lip", "hand_l")
    baked, probe, rows = [], {}, []
    for f in range(FRAMES):
        u = f / FPS
        Mw = Ms[f]
        arm.matrix_world = Mw
        mesh(False)
        pose_body(u, Mw)
        # the pouch: open, sagging and jiggling after each hit, swung forward and shaken out at the tip
        w = curve(KEYS["pouch"], u)
        tip = math.sin(math.pi * (u - T_LAND) / TIP) if T_LAND <= u < T_BACK else 0.0
        sag = .15 * w * (1 - .5 * tip) + sum(jolt(u, t, .07) for t in hits)   # swung out, it hangs less
        shake = 9 * math.sin(2 * math.pi * 5.5 * (u - 3.98)) * math.sin(math.pi * (u - 3.98) / .36) if 3.98 <= u < 4.34 else 0
        move_world(arm, "pouch", (0, -sag * .4, -sag))
        turn(arm, "pouch", X, -12 * w - 30 * tip)
        turn(arm, "pouch_lip", X, 40 * w + 25 * tip)
        for s, sx in (("l", 1), ("r", -1)):
            turn(arm, "pouch_" + s, Y, (14 * w + shake) * sx)
        hold, swing = curve(KEYS["tail"], u), curve(KEYS["swing"], u)
        for i, n in enumerate(TAIL):
            act = TAIL_ACTIVE[i] + (swing if i == 0 else swing * .5 if i == 1 else 0.0)
            lay = drape(arm, body, i, Mw) if hold < 1 else act
            turn(arm, n, X, max(lay + (act - lay) * hold, drape(arm, body, i, Mw, limp=False)))
        on_ground = feet(f, Mw)
        bpy.context.view_layer.update()
        baked.append({n: arm.convert_space(pose_bone=arm.pose.bones[n], matrix=arm.pose.bones[n].matrix,
                                           from_space="POSE", to_space="LOCAL").copy() for n in deform})
        if f % 15 == 0 or f in (to1, td1, to2, td2 % FRAMES):
            probe[f] = {n: [round(c, 4) for c in arm.pose.bones[n].tail] for n in check}
        # checks on the deformed mesh: feet on the ground when they should be, nothing under the ground, stretch
        mesh(True)
        P = posed_verts(low) @ np.array(low.matrix_world.to_3x3()).T + np.array(low.matrix_world.translation)
        under = P[:, 2] - ground_np(P[:, :2])
        row = {"f": f, "u": round(u, 3), "ground": on_ground, "lowest": round(float(under.min()), 3),
               "lowest_bone": body.names[int(np.argmax(body.W[int(np.argmin(under))]))]}
        for s in "lr":
            feet_v = body.W[:, [body.col["foot_" + s], body.col["toe_" + s]]].sum(1) > .5
            row["sole_" + s] = round(float(under[feet_v].min()), 3)
        if f % 2 == 0:
            st = body.stretch()
            row["p99"], row["max"], row["max_at"] = st["p99"], st["max"], st["max_at"]
        rows.append(row)
    mesh(True)
    if export:
        # bake: the constraints off, every deform bone keyed every frame (quaternions kept on one side)
        for s in "lr":
            for pbn in ("shin_" + s, "foot_" + s):
                pb = arm.pose.bones[pbn]
                for c in list(pb.constraints):
                    pb.constraints.remove(c)
        pose_reset(arm)
        arm.matrix_world = Matrix()
        arm.animation_data_create()
        act = bpy.data.actions.new("RM_Kangaroo_Cycle")
        arm.animation_data.action = act
        last = {}
        for f in list(range(FRAMES)) + [FRAMES]:
            mats = baked[f % FRAMES]
            for n in deform:
                pb = arm.pose.bones[n]
                loc, q, scl = mats[n].decompose()
                if n in last and last[n].dot(q) < 0:
                    q = -q
                last[n] = q
                pb.location, pb.rotation_quaternion, pb.scale = loc, q, scl
                for path in ("location", "rotation_quaternion", "scale"):
                    pb.keyframe_insert(path, frame=f, group=n)
        sc.frame_start, sc.frame_end = 0, FRAMES
        sc.frame_set(0)
    # numbers
    stance = [r for r in rows if r["ground"]]
    air = [r for r in rows if not r["ground"]]
    sole = [max(abs(r["sole_l"]), abs(r["sole_r"])) for r in stance if stamp(r["u"]) == 0.0]   # the stamps lift them
    st_rows = [r for r in rows if "p99" in r]
    worst = max(st_rows, key=lambda r: r["max"])
    # what the grey path asks of gravity: the hips' fall in the air against the real 9.81
    zs = np.array([(Ms[f] @ JJ["hips"][0]).z for f in range(FRAMES)])
    acc = (zs[2:] - 2 * zs[1:-1] + zs[:-2]) * FPS * FPS
    mid = [f for f in range(to1 + 3, td1 - 3)]
    path = [to_scene(roo(WHICH, f / FPS)[0]) for f in range(f_hop, f_land + 1)]
    apex = max(p.z for p in path)
    ballistic = math.sqrt(2 * (apex - L1) / 9.81) + math.sqrt(2 * (apex - L2) / 9.81)
    out = {"fps": FPS, "frames": FRAMES, "seconds": CYCLE, "contacts_s": {k: round(v, 3) for k, v in ev.items()},
           "stance_frames": len(stance), "air_frames": len(air),
           "sole_gap_in_stance_max_m": round(max(sole), 3),
           "lowest_under_ground_m": min(r["lowest"] for r in rows),
           "lowest_under_ground_at": min(rows, key=lambda r: r["lowest"]),
           "stretch_p99_max": max(r["p99"] for r in st_rows), "stretch_worst": worst,
           "hop_apex_over_home_m": round(apex - L1, 2), "hop_chord_m": round((path[-1] - path[0]).length, 2),
           "air_time_grey_s": round((td1 - to1) / FPS, 2),
           "ballistic_time_real_gravity_s": round(ballistic, 2),
           "grey_gravity_in_air_mps2": round(float(-np.mean(acc[[f - 1 for f in mid]])), 1) if mid else None,
           "probe": probe}
    if not export:    # rm_bake_kangaroo_clips.py: the poses of this kangaroo's cycle, nothing written
        log("cycle %d: %s" % (WHICH, json.dumps({k: v for k, v in out.items() if k != "probe"})))
        return {"baked": baked, "deform": deform, "numbers": out}
    json.dump(out, open(os.path.join(ANIM, "kangaroo_cycle_numbers.json"), "w"), indent=1)
    json.dump(rows, open(os.path.join(WORK, "kangaroo_cycle_rows.json"), "w"))
    log("cycle: %s" % json.dumps({k: v for k, v in out.items() if k != "probe"}))
    bpy.ops.wm.save_as_mainfile(filepath=work("cycle"))
    # the FBX: the mesh, the deform bones and the one clip, frame 0 to 174 at 30 fps
    for o in list(bpy.data.objects):
        if o not in (arm, low):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=CYCLE_FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    log("clip exported: %s" % CYCLE_FBX)


# ------------------------------------------------------------------ film: the exported clip on the ha-ha

SLOT, P_FLICK, FLICK = .6, .2, .4      # the ears' flicks: one chance in five per 0.6 s slot, 0.4 s each


def hash01(*k):
    """A fixed integer hash to 0..1 (the same on every PC: C# can do the same sums)."""
    h = 2166136261
    for v in k:
        h = ((h ^ (int(v) & 0xffffffff)) * 16777619) & 0xffffffff
    h ^= h >> 13
    h = (h * 0x5bd1e995) & 0xffffffff
    h ^= h >> 15
    return h / 4294967296.0


def ear_flick(i, ear, t, seed=0):
    """A runtime layer over the sampled clip (not in it): each ear on its own, from (seed, kangaroo, ear, slot) - in
    each SLOT one chance in P_FLICK of a flick at a random moment in it, 25-40 degrees round, quick out, slow back. On
    average one flick an ear every SLOT / P_FLICK = 3 s, never the same twice, the same on every PC."""
    out = 0.0
    n0 = math.floor(t / SLOT)
    for n in (n0 - 1, n0):
        if hash01(seed, i, ear, n, 1) >= P_FLICK:
            continue
        d = t - (n + hash01(seed, i, ear, n, 2)) * SLOT
        if 0 <= d < FLICK:
            amp = (25 + 15 * hash01(seed, i, ear, n, 3)) * (1 if hash01(seed, i, ear, n, 4) < .5 else -1)
            out += amp * (sm(d / .08) - sm((d - .12) / (FLICK - .12)))
    return out


def sector(name, b0, b1, r0, r1, z0, z1, colour):
    """A ring sector block (bearings, radii in Unity's frame) in this scene."""
    bm = bmesh.new()
    n = max(2, int(abs(b1 - b0)))
    outer = [to_scene(u_pos(b0 + (b1 - b0) * k / n, r1)) for k in range(n + 1)]
    inner = [to_scene(u_pos(b0 + (b1 - b0) * k / n, r0)) for k in range(n, -1, -1)]
    ring = outer + inner
    top = [bm.verts.new((p.x, p.y, z1)) for p in ring]
    bot = [bm.verts.new((p.x, p.y, z0)) for p in ring]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    for k in range(len(ring)):
        j = (k + 1) % len(ring)
        bm.faces.new((bot[k], bot[j], top[j], top[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    m = bpy.data.materials.new(name)
    bsdf = next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = colour
    bsdf.inputs["Roughness"].default_value = .9
    me.materials.append(m)
    return ob


def caption(cam):
    fc = bpy.data.curves.new("caption", "FONT")
    fc.font = bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf")
    fc.size = .045
    fc.body = " "
    ob = bpy.data.objects.new("caption", fc)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = cam
    hw = 18.0 / cam.data.lens                 # the frame's half width 1 m ahead (36 mm sensor, 16:9)
    ob.location = (-.95 * hw, -.88 * hw * 9 / 16, -1.0)   # the bottom left corner, off the animal
    m = bpy.data.materials.new("caption")
    m.use_nodes = True
    nt = m.node_tree
    for x in list(nt.nodes):
        if x.type != "OUTPUT_MATERIAL":
            nt.nodes.remove(x)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (.05, .05, .05, 1)
    nt.links.new(em.outputs[0], next(x for x in nt.nodes if x.type == "OUTPUT_MATERIAL").inputs[0])
    fc.materials.append(m)
    return ob


def encode(frames_dir, n, path, res):
    """The PNG frames into an H.264 MP4 at FPS through the sequencer; returns the video's length read back (s)."""
    vs = bpy.data.scenes.new("encode")
    vs.render.fps = FPS
    vs.render.resolution_x, vs.render.resolution_y = res
    vs.render.resolution_percentage = 100
    se = vs.sequence_editor_create()
    strips = se.strips if hasattr(se, "strips") else se.sequences
    files = ["f_%04d.png" % f for f in range(n)]
    st = strips.new_image("frames", os.path.join(frames_dir, files[0]), 1, 1)
    for fn in files[1:]:
        st.elements.append(fn)
    vs.frame_start, vs.frame_end = 1, n
    ims = vs.render.image_settings
    if "media_type" in ims.bl_rna.properties:
        ims.media_type = "VIDEO"
    ims.file_format = "FFMPEG"
    vs.render.ffmpeg.format = "MPEG4"
    vs.render.ffmpeg.codec = "H264"
    vs.render.ffmpeg.constant_rate_factor = "HIGH"
    vs.render.use_file_extension = False
    vs.render.filepath = path
    bpy.ops.render.render(animation=True, scene=vs.name)
    clip = bpy.data.movieclips.load(path)
    secs = clip.frame_duration / clip.fps if clip.fps else None
    bpy.data.movieclips.remove(clip)
    bpy.data.scenes.remove(vs)
    return secs


def stage_film():
    """The exported clip read back as Unity would get it (fps set again after the import), riding the grey kangaroo's
    path over the ha-ha's tiers, the ears' flick layer on top; two films (wide, close) and a contact sheet."""
    sc = fresh()
    bpy.ops.import_scene.fbx(filepath=CYCLE_FBX, anim_offset=0.0)   # (its default 1 starts the clip on frame 1)
    sc.render.fps = FPS                    # the FBX import resets it (PITFALLS / memory)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    low = next(o for o in bpy.data.objects if o.type == "MESH")
    act = arm.animation_data.action if arm.animation_data else None
    num = json.load(open(os.path.join(ANIM, "kangaroo_cycle_numbers.json")))
    ev = num["contacts_s"]
    imgs = {}
    for key, fn in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        imgs[key] = bpy.data.images.load(os.path.join(TEXTURES, "RM_%s_%s.png" % (NAME, fn)))
        imgs[key].colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
    wire(low, "RM_" + NAME, imgs)
    imported = arm.matrix_world.copy()
    root = bpy.data.objects.new("grey root", None)
    sc.collection.objects.link(root)
    # the model's origin ROOT_BACK ahead of the grey root, on an empty between them: the imported action keys the
    # armature object's own transform too (constant), so a matrix_basis set on it is undone on every frame
    model = bpy.data.objects.new("model origin", None)
    sc.collection.objects.link(model)
    model.parent = root
    model.location = (0, -ROOT_BACK, 0)
    arm.parent = model
    arm.matrix_parent_inverse = Matrix()
    root.rotation_mode = "XYZ"
    prev = None
    for f in range(FRAMES + 1):
        p, yaw, lean = roo(WHICH, f / FPS)
        z = math.pi - math.radians(yaw)
        if prev is not None:
            z = prev + (z - prev + math.pi) % (2 * math.pi) - math.pi
        prev = z
        root.location = to_scene(p)
        root.rotation_euler = (math.radians(lean), 0, z)
        root.keyframe_insert("location", frame=f)
        root.keyframe_insert("rotation_euler", frame=f)
    # the ears' flicks over the clip (as the runtime would add them)
    to_arm = imported.to_3x3().inverted()
    for f in range(FRAMES):
        sc.frame_set(f)
        for e, s in enumerate("lr"):
            pb = arm.pose.bones.get("ear_01_" + s)
            if pb is None:
                continue
            deg = ear_flick(WHICH, e, f / FPS)
            if abs(deg) < .01:
                continue
            ax = (frame(pb).inverted() @ (to_arm @ Vector((0, 0, 1)))).normalized()
            q = Quaternion(ax, math.radians(deg))
            if pb.rotation_mode == "QUATERNION":
                pb.rotation_quaternion = q @ pb.rotation_quaternion
                pb.keyframe_insert("rotation_quaternion", frame=f)
            elif pb.rotation_mode != "AXIS_ANGLE":
                pb.rotation_euler = (q @ pb.rotation_euler.to_quaternion()).to_euler(pb.rotation_mode, pb.rotation_euler)
                pb.keyframe_insert("rotation_euler", frame=f)
    # does the clip read back as it was made? (model frame, the probe bones' ends)
    JJ0 = mirrored()
    JL = {n: (Vector(JJ0[n][1]) - Vector(JJ0[n][0])).length for n in JJ0}
    err = 0.0
    for fs, bones in num["probe"].items():
        sc.frame_set(int(fs))
        M = model.matrix_world.inverted() @ arm.matrix_world
        for n, want in bones.items():
            if n.startswith("ear"):
                continue
            # FBX keeps no bone tails (the import guesses them): the point at the rig's own length along the bone
            got = M @ (arm.pose.bones[n].matrix @ Vector((0, JL[n], 0)))
            err = max(err, (got - Vector(want)).length)
    # the scene: the east tier, the ha-ha's floor, the north-east tier
    sector("east tier", HAHA_B1, 76, TIER_R0, TIER_R1, -.5, L1, (.80, .77, .70, 1))
    sector("ha-ha floor", HAHA_B0, HAHA_B1, TIER_R0, TIER_R1, -.5, 0.0, (.52, .56, .42, 1))
    sector("north-east tier", 34, HAHA_B0, TIER_R0, TIER_R1, -.5, L2, (.74, .71, .64, 1))
    eevee(sc)
    light_rig(sc)
    if hasattr(sc, "eevee"):
        sc.eevee.taa_render_samples = 16
    home_s, land_s = to_scene(roo(WHICH, 0)[0]), to_scene(roo(WHICH, T_LAND)[0])
    mid = (home_s + land_s) * .5
    centre = to_scene(Vector((0, 0, CZ)))
    side = Vector((centre.x - mid.x, centre.y - mid.y, 0)).normalized()
    res = (960, 540)
    films = {}
    for name, lens in (("wide", 30), ("near", 40)):
        cd = bpy.data.cameras.new(name)
        cd.lens = lens
        cd.clip_end = 500
        cam = bpy.data.objects.new(name, cd)
        sc.collection.objects.link(cam)
        cap = caption(cam)
        sc.camera = cam
        sc.render.resolution_x, sc.render.resolution_y = res
        sc.render.image_settings.file_format = "PNG"
        out_dir = os.path.join(WORK, "film_" + name)
        os.makedirs(out_dir, exist_ok=True)
        for f in range(FRAMES):
            sc.frame_set(f)
            if name == "wide":
                tgt = mid + Vector((0, 0, 5.5))
                cam.location = tgt + (side + Vector((0, 0, .18))).normalized() * 27
            else:
                tgt = root.matrix_world.translation + Vector((0, 0, 2.0))
                cam.location = tgt + (side + Vector((.0, 0, .22))).normalized() * 12
            cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
            u = f / FPS
            cap.data.body = "%.2f s / %.1f   %s" % (u, CYCLE, phase_name(u, ev))
            sc.render.filepath = os.path.join(out_dir, "f_%04d.png" % f)
            bpy.ops.render.render(write_still=True)
        path = os.path.join(ANIM, "kangaroo_cycle_%s.mp4" % name)
        films[name] = round(encode(out_dir, FRAMES, path, res), 3)
        bpy.data.objects.remove(cap, do_unlink=True)
        log("film %s: %s (%.3f s)" % (name, path, films[name]))
    # contact sheet from the close film
    picks = (.1, 1.0, 2.0, 2.1, 2.34, ev["to1"], 2.85, 3.15, ev["td1"], 3.7, 3.85, 4.15, ev["to2"], 5.0, ev["td2"], 5.75)
    tiles = []
    for u in picks:
        im = bpy.data.images.load(os.path.join(WORK, "film_near", "f_%04d.png" % min(int(round(u * FPS)), FRAMES - 1)))
        W, Hh = im.size
        a = np.array(im.pixels[:], dtype=np.float32).reshape(Hh, W, 4)[::2, ::2]
        bpy.data.images.remove(im)
        tiles.append(a)
    rows = [side_by_side_arr(tiles[r * 4:(r + 1) * 4]) for r in range(4)]
    gap = np.ones((6, rows[0].shape[1], 4), dtype=np.float32)
    sheet = np.concatenate([x for r in reversed(rows) for x in (r, gap)][:-1], axis=0)
    save_rgba(sheet, os.path.join(ANIM, "kangaroo_cycle_sheet.png"))
    out = {"fbx_frames": list(act.frame_range) if act else None, "fps_after_import": sc.render.fps,
           "clip_readback_error_m": round(err, 4), "films_s": films, "sheet_times_s": [round(u, 2) for u in picks]}
    json.dump(out, open(os.path.join(ANIM, "kangaroo_film_check.json"), "w"), indent=1)
    log("film: %s" % out)


def side_by_side_arr(panels, gap=6):
    H = max(p.shape[0] for p in panels)
    W = sum(p.shape[1] for p in panels) + gap * (len(panels) - 1)
    out = np.ones((H, W, 4), dtype=np.float32)
    x = 0
    for p in panels:
        out[H - p.shape[0]:, x:x + p.shape[1]] = p
        x += p.shape[1] + gap
    return out


if __name__ == "__main__":
    want = set(ARGS) or {"all"}
    if "grid" in want:
        stage_grid()
    if want & {"prep", "all"}:
        stage_prep()
    if want & {"compare", "prep", "all"}:
        stage_compare()
    if want & {"rig", "all"}:
        stage_rig()
    if want & {"rig", "all", "wpics"}:
        stage_weight_pictures()
    if want & {"poses", "all"}:
        stage_poses()
    if want & {"export", "all"}:
        stage_export()
    if "cycle" in want:
        stage_cycle()
    if "film" in want:
        stage_film()
