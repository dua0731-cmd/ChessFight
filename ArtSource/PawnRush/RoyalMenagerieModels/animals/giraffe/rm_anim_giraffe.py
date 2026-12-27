"""rm_anim_giraffe.py - the royal menagerie's giraffe (R1121, 1-7 Early_1-7_RoyalMenagerie), from the user's Tripo model
to a rigged mesh (12-21; the brief R1121_animal_rig_brief.md: lighten, clean, rig and the bend test stills; no clips,
nothing in Unity yet).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_giraffe.py
        -- [prep] [low] [rig] [stills] [export] [all]

Source (read only): ../../tripo/giraffe/*.fbx (+ .fbm, 4096 maps), one mesh of 97,648 triangles, 1 m tall, facing -x
(the only one of the seven that does), no bones. A cartoon foal: a short body, a short neck.

The map (RoyalMenagerieTimes.cs (4) and RoyalMenagerieBuilder.Devices.cs Giraffes): two "royal giant breed" giraffes in
the pen (floor 3.2 m under the north-east tier, L2 8.8). The pawns run over each one: up its back (a floor from its rump
at the tier's edge, 5.6 m over its hooves, rising 0.6 m over GirBack 4.4 m to the withers, 6.2 m) and on along its neck
(NeckW 1.4 wide, its top a floor) while it is lowered to the trough on the beach (NeckLength 4.98 m and 6.04 m, the two
giraffes); it raises the neck 70 degrees, chews and flicks its ears a second before lowering it again.

So the foal is made to fit the floors it carries (the brief: "기린은 90도 돌리고 목 굵기를 목 다리 폭(1.4 m)에 맞게"):
  prep    turned 90 degrees to face -y, 6.2 m to the withers (the top of the back where the neck leaves it), the origin on
          the ground between the four hooves. The tail, standing straight out 4 m behind, hung down (it would reach into
          the tier). The body lengthened behind the withers (the band between the shoulders and the hind legs only, the
          legs as they are) until the back is GirBack long. The neck widened to NeckW with its back (the top, when it is
          lowered) flattened to a floor and the mane pressed down onto it, then lengthened in its middle until its back
          from the withers to the head is NECK_SPAN, between the two giraffes' NeckLength (each giraffe's own by moving
          its neck bones in Unity - see NOTES). The stretched and widened skin cannot keep its old patches (they would be
          drawn out three times): the coat is drawn again (bake time) as 3D Voronoi patches the size of the old ones in
          the colours read off the Tripo map, the head, hooves, ossicone tips and tail tuft keeping the Tripo painting.
  low     decimated to about TRIS triangles on fresh UVs; the coat baked onto it (Cycles, selected to active): albedo and
          normal 2048, roughness 1024 (no metal map) -> textures/RM_Giraffe_{Albedo, Normal, Roughness}.png.
  rig     the armature fitted by measuring the mesh; deform bones only in the FBX (root, hips, spine, neck_01..08, head,
          jaw, ears, tail, legs to the hooves); IK targets and poles for the four legs (the .blend only).
  stills  the bend test: rest | pose for the map's moves, at game distance and close -> stills/
  export  Giraffe_rig.fbx (deform bones only, scale 1, no animation; not into Assets/ yet).
"""
import bpy, bmesh, glob, json, math, os, sys, tempfile, time
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", ".."))
SRC_DIR = os.path.join(MODELS, "tripo", "giraffe")
STILLS = os.path.join(HERE, "stills")
TEXDIR = os.path.join(HERE, "textures")
WORK = os.path.join(tempfile.gettempdir(), "ChessFight_RM_animals", "giraffe")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
NAME = "Giraffe"
PREFIX = "RM_Giraffe"

# the map's sizes (RoyalMenagerieTimes.cs (4))
PEN_FLOOR, L2 = 3.2, 8.8
WITHERS = L2 + 0.6 - PEN_FLOOR        # 6.2: the back's top at the neck's pivot (NeckFoot), over the hooves
RUMP = L2 - PEN_FLOOR                 # 5.6: the back's other end, at the tier's edge
BACK = 4.4                            # GirBack, along the back (it rises GirWithers 0.6 over it)
NECK_SPANS = (4.98, 6.04)             # NeckLength(0), NeckLength(1): the withers to the neck's tip at the trough
NECK_SPAN = 0.5 * sum(NECK_SPANS)     # the model's; each giraffe's own by its neck bones (NOTES)
NECK_W = 1.4                          # NeckW: the lowered neck's top, a floor

TRIS = 30000          # the brief's budget for the giraffe (two in the pen, big and seen close)
TEX, TEX_R = 2048, 1024
BAKE_SAMPLES = 4
CAGE_PAD = 0.02
NECK_BONES = 8
TAIL_BONES = 5

# measured off the Tripo mesh (turned to face -y, its hooves at z 0, 1 m tall; see stage_prep)
RAW_RUMP_Y = 0.07                     # the body's back end (behind it only the tail): the back's rear end
RAW_BAND = (-0.115, -0.035)           # the body lengthened only between these (behind the withers, before the thighs)
RAW_NECK = ((-0.244, 0.560), (-0.323, 0.857))   # (y, z): the neck's middle line from its base to under the head
NECK_T_HEAD = 2.95                    # m along that line (at the 6.2 m scale) where the head begins (the jaw's back)
NECK_RAMP = (0.9, 2.7)                # the neck lengthened only between these (m along it): over the shoulders, under the head

# the redrawn coat (the Tripo patches are about 1 m across on the body, the pale lines between them 0.13 - 0.18 m)
CELL = 1.0
BORDER = 0.075        # half the pale line
RANDOM = 0.8
BRAID = 0.28          # the mane's ridges, m apart along the neck

BODY_X = 0.0

for d in (WORK, STILLS, TEXDIR):
    os.makedirs(d, exist_ok=True)


def log(*a):
    print("[giraffe]", *a, flush=True)


def blend_path(stage):
    return os.path.join(WORK, "giraffe_%s.blend" % stage)



# ---------------------------------------------------------------------------------------------- shared (as rm_anim_elephant.py)

def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = 30
    return sc


def upd():
    bpy.context.view_layer.update()


def activate(ob, *others):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def coords(me):
    a = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_coords(me, co):
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()


def normals(me):
    a = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("normal", a)
    return a.reshape(-1, 3)


def edges(me):
    a = np.empty(len(me.edges) * 2, np.int64)
    me.edges.foreach_get("vertices", a)
    return a.reshape(-1, 2)


def smoothstep(x, a, b):
    t = np.clip((np.asarray(x, np.float64) - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smooth_field(f, ed, iters, keep=None):
    """Laplacian smoothing of a per-vertex field along the mesh edges; `keep` (mask) stays as it is."""
    f = f.astype(np.float64).copy()
    n = len(f)
    a, b = ed[:, 0], ed[:, 1]
    cnt = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1).astype(np.float64)
    base = f.copy()

    def nb_sum(g):
        return np.bincount(a, g[b], minlength=n) + np.bincount(b, g[a], minlength=n)

    for _ in range(iters):
        if f.ndim > 1:
            acc = np.stack([nb_sum(f[:, k]) for k in range(f.shape[1])], 1)
            f = 0.5 * f + 0.5 * acc / cnt[:, None]
        else:
            f = 0.5 * f + 0.5 * nb_sum(f) / cnt
        if keep is not None:
            f[keep] = base[keep]
    return f


def source_maps():
    fbm = glob.glob(os.path.join(SRC_DIR, "*.fbm"))[0]
    out = {}
    for key in ("basecolor", "normal", "roughness"):
        out[key] = glob.glob(os.path.join(fbm, "*_%s.jpg" % key))[0]
    return out


def import_tripo():
    fbx = glob.glob(os.path.join(SRC_DIR, "*.fbx"))[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    mw = ob.matrix_world.copy()
    ob.parent = None
    ob.data.transform(mw)
    ob.matrix_world = Matrix.Identity(4)
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    return ob


def vertex_rgb(me, path, size=1024):
    """Each vertex's colour in the Tripo base colour map (sRGB 0..1), the mean over its corners."""
    img = bpy.data.images.load(path, check_existing=True)
    im = img.copy()
    im.scale(size, size)
    px = np.empty(size * size * 4, np.float32)
    im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    px = px.reshape(size, size, 4)[..., :3]
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    lv = np.empty(len(me.loops), np.int64)
    me.loops.foreach_get("vertex_index", lv)
    ix = np.clip((uv[:, 0] % 1.0) * size, 0, size - 1).astype(np.int64)
    iy = np.clip((uv[:, 1] % 1.0) * size, 0, size - 1).astype(np.int64)
    acc = np.zeros((len(me.vertices), 3))
    cnt = np.zeros(len(me.vertices))
    np.add.at(acc, lv, px[iy, ix])
    np.add.at(cnt, lv, 1)
    return acc / np.maximum(cnt, 1)[:, None]


def thickness(ob, co, nrm, reach=0.8):
    """How far in from each vertex (against its normal) the mesh's other side is - an ear flap is thin, the body not."""
    me = ob.data
    polys = [tuple(p.vertices) for p in me.polygons]
    bvh = BVHTree.FromPolygons([tuple(v) for v in co], polys)
    out = np.full(len(co), reach)
    for i in range(len(co)):
        n = Vector(nrm[i])
        if n.length < 1e-6:
            continue
        hit = bvh.ray_cast(Vector(co[i]) - n * 0.004, -n, reach)
        if hit[0] is not None:
            out[i] = hit[3] + 0.004
    return out


def grow(mask, ed, allowed, rings):
    m = mask.copy()
    for _ in range(rings):
        nb = np.zeros_like(m)
        nb[ed[:, 0]] |= m[ed[:, 1]]
        nb[ed[:, 1]] |= m[ed[:, 0]]
        m = m | (nb & allowed)
    return m


def components(ed, mask):
    """Connected pieces of the vertices in `mask` (edges inside it only): a label per vertex, -1 outside."""
    n = len(mask)
    parent = np.arange(n)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b in ed[mask[ed[:, 0]] & mask[ed[:, 1]]]:
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
    lab = np.array([find(i) for i in range(n)])
    lab[~mask] = -1
    return lab


def polyline_param(pts):
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    return np.concatenate([[0.0], np.cumsum(seg)])


def project_polyline(co, pts):
    """For each point: the arc parameter of its nearest point on the polyline (extended linearly past both ends) and the
    distance to it."""
    s_at = polyline_param(pts)
    best_d = np.full(len(co), np.inf)
    best_s = np.zeros(len(co))
    n = len(pts) - 1
    for i in range(n):
        a, b = pts[i], pts[i + 1]
        ab = b - a
        L2 = max(ab.dot(ab), 1e-12)
        t = (co - a) @ ab / L2
        lo = -np.inf if i == 0 else 0.0
        hi = np.inf if i == n - 1 else 1.0
        t = np.clip(t, lo, hi)
        p = a + np.outer(t, ab)
        d = np.linalg.norm(co - p, axis=1)
        better = d < best_d
        best_d[better] = d[better]
        best_s[better] = s_at[i] + t[better] * math.sqrt(L2)
    return best_s, best_d


def resample(pts, n):
    """n+1 points evenly along the polyline."""
    s = polyline_param(pts)
    out = []
    for k in range(n + 1):
        u = s[-1] * k / n
        i = min(np.searchsorted(s, u, side="right") - 1, len(pts) - 2)
        t = (u - s[i]) / max(s[i + 1] - s[i], 1e-9)
        out.append(pts[i] + t * (pts[i + 1] - pts[i]))
    return np.array(out)


def chain_weights(s, joints_s):
    """Tent weights over a chain: bone k spans [joints_s[k], joints_s[k+1]], full at its middle, shared with the next
    bone toward the joint between them. Returns (n_verts, n_bones)."""
    mids = 0.5 * (np.asarray(joints_s[:-1]) + np.asarray(joints_s[1:]))
    nb = len(mids)
    w = np.zeros((len(s), nb))
    for k in range(nb):
        left = mids[k - 1] if k > 0 else -np.inf
        right = mids[k + 1] if k < nb - 1 else np.inf
        up = np.ones(len(s)) if k == 0 else np.clip((s - left) / (mids[k] - left), 0, 1)
        down = np.ones(len(s)) if k == nb - 1 else np.clip((right - s) / (right - mids[k]), 0, 1)
        w[:, k] = np.where(s < mids[k], up, down)
    tot = w.sum(1, keepdims=True)
    return w / np.maximum(tot, 1e-9)


def bend_chain(co, pts, new_pts, sel, root_blend):
    """Moves the vertices `sel` of a chain whose middle line was `pts` so that it runs along `new_pts` (the same segment
    lengths): each vertex keeps its offset from the line in the frame of its segment; the frames turn smoothly at the
    joints (slerp over the tent weights); near the root the move fades in over root_blend (arc metres)."""
    s, _ = project_polyline(co[sel], pts)
    js = polyline_param(pts)
    w = chain_weights(s, js)
    rots = []
    for i in range(len(pts) - 1):
        q = Vector(pts[i + 1] - pts[i]).rotation_difference(Vector(new_pts[i + 1] - new_pts[i]))
        rots.append(np.array(q.to_matrix()))
    out = co.copy()
    sub = co[sel]
    res = np.zeros_like(sub)
    for i in range(len(rots)):
        moved = (sub - pts[i]) @ rots[i].T + new_pts[i]
        res += w[:, i:i + 1] * moved
    k = smoothstep(s, 0.0, root_blend)[:, None]
    out[sel] = (1 - k) * sub + k * res
    return out


def load_maps():
    out = {}
    for key, path in source_maps().items():
        img = bpy.data.images.load(path, check_existing=True)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        out[key] = img
    return out


def wire(ob, name, imgs):
    """A Principled material on `ob` from images {basecolor, roughness, normal} (metal 0); returns (material, nodes)."""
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


def decimate(ob, ratio, group=None):
    d = ob.modifiers.new("lighten", "DECIMATE")
    d.ratio = ratio
    d.use_collapse_triangulate = True
    if group:
        d.vertex_group = group
        d.invert_vertex_group = True
    activate(ob)
    bpy.ops.object.modifier_apply(modifier=d.name)


def loop_uvs(me):
    uv = np.empty(len(me.loops) * 2, np.float64)
    me.uv_layers.active.data.foreach_get("uv", uv)
    return uv.reshape(-1, 2)


def uv_overlaps(me, res=1024):
    """Faces (a mask) whose uv lies over another face's (tu_eagle_v2.uv_overlaps): each triangle's inside (kept off its
    own edges, which its neighbours share) drawn on a res x res grid, every texel owned by the first face drawn there."""
    uv = loop_uvs(me) * res
    tri = uv[np.array([list(p.loop_indices) for p in me.polygons])]
    owner = -np.ones((res, res), np.int64)
    bad = np.zeros(len(tri), bool)
    for f, (a, b, c) in enumerate(tri):
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int), res - 1)
        xs, ys = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        xs, ys = xs.ravel(), ys.ravel()
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12:
            continue
        px, py = xs + 0.5, ys + 0.5
        l1 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den
        l2 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den
        inside = (l1 > 0.02) & (l2 > 0.02) & (1.0 - l1 - l2 > 0.02)
        xs, ys = xs[inside], ys[inside]
        hit = owner[ys, xs]
        if (hit >= 0).any():
            bad[f] = True
            bad[np.unique(hit[hit >= 0])] = True
        owner[ys[hit < 0], xs[hit < 0]] = f
    return bad


def fix_uv_overlaps(low):
    """A smart-projected piece can lie over itself where the surface folds away from its projection (a leg's crease: a
    patch of the leg baked the belly's darker colour, PITFALLS 153). The faces that do, with three rings round them, are
    cut out as pieces of their own (seams round them, the projection's own island edges kept as seams) and the whole is
    unwrapped again, until none does."""
    me = low.data
    activate(low)
    for attempt in range(6):
        bad = uv_overlaps(me)
        log("uv: %d faces lying over another" % int(bad.sum()))
        if not bad.any():
            return
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.seams_from_islands()
        bpy.ops.object.mode_set(mode="OBJECT")
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        pairs = np.array([(e.link_faces[0].index, e.link_faces[1].index) for e in bm.edges if len(e.link_faces) == 2])
        cut = bad.copy()
        for _ in range(3):
            g = cut.copy()
            g[pairs[cut[pairs[:, 0]], 1]] = True
            g[pairs[cut[pairs[:, 1]], 0]] = True
            cut = g
        for e in bm.edges:
            if len(e.link_faces) == 2 and cut[e.link_faces[0].index] != cut[e.link_faces[1].index]:
                e.seam = True
        bm.to_mesh(me)
        bm.free()
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.004)
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
        bpy.ops.object.mode_set(mode="OBJECT")


def bake_cage(hi, low):
    """The low mesh blown out just past the original at every vertex: where the decimation cut a curve (a leg's big flat
    faces sit inside the round original by a few cm) a fixed extrusion left the ray starting inside, and it baked the
    leg's far side (a dark patch); a long one reached from the tusks across to the trunk. Each vertex moves out along its
    normal by how far the original lies outside it (0 if inside), plus CAGE_PAD, the most of it and its ring."""
    co = coords(hi.data)
    bvh = BVHTree.FromPolygons([tuple(v) for v in co], [tuple(p.vertices) for p in hi.data.polygons])
    lco = coords(low.data)
    nrm = normals(low.data)
    out = np.zeros(len(lco))
    for i in range(len(lco)):
        hit = bvh.find_nearest(Vector(lco[i]), 0.5)
        if hit[0] is not None:
            out[i] = max(0.0, (np.array(hit[0]) - lco[i]) @ nrm[i])
    ed = edges(low.data)
    ring = out.copy()
    np.maximum.at(ring, ed[:, 0], out[ed[:, 1]])
    np.maximum.at(ring, ed[:, 1], out[ed[:, 0]])
    off = ring + CAGE_PAD
    cage = bpy.data.objects.new(NAME + " cage", low.data.copy())
    bpy.context.scene.collection.objects.link(cage)
    set_coords(cage.data, lco + nrm * off[:, None])
    log("bake cage: out by %.3f m on average, %.3f at most" % (off.mean(), off.max()))
    return cage


def still_setup(width=800, height=800, lens=50):
    """White ground for the camera, a key and a fill sun (pg_kit.still_setup's light); returns (scene, camera)."""
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = width, height
    sc.render.film_transparent = False
    w = sc.world or bpy.data.worlds.new("white")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    bg.inputs[1].default_value = 0.9
    if not any(n.type == "LIGHT_PATH" for n in nt.nodes):
        lp = nt.nodes.new("ShaderNodeLightPath")
        mix = nt.nodes.new("ShaderNodeMixRGB")
        mix.inputs[1].default_value = (0.75, 0.7, 0.62, 1)
        mix.inputs[2].default_value = (1, 1, 1, 1)
        nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
        nt.links.new(mix.outputs["Color"], bg.inputs[0])
    for name, rot, e in (("key", (math.radians(50), 0, math.radians(-35)), 3.0),
                         ("fill", (math.radians(65), 0, math.radians(150)), 1.0)):
        if name not in bpy.data.objects:
            l = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
            l.data.energy = e
            l.rotation_euler = rot
            sc.collection.objects.link(l)
    cam = bpy.data.objects.get("still cam") or bpy.data.objects.new("still cam", bpy.data.cameras.new("still cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.lens = lens
    cam.data.clip_end = 500
    sc.camera = cam
    return sc, cam


def aim(cam, target, yaw_deg, pitch_deg, dist):
    """Camera `dist` from target; yaw 0 = from the front (-y), positive = from the animal's left (+x); pitch up."""
    a, p = math.radians(yaw_deg), math.radians(pitch_deg)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def render_to(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    sc.render.image_settings.file_format = "PNG"
    bpy.ops.render.render(write_still=True)


def read_png(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, w, 4)


def write_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def side_by_side(paths, out, gap=8):
    arrs = [read_png(p) for p in paths]
    h = max(a.shape[0] for a in arrs)
    parts = []
    for i, a in enumerate(arrs):
        if i:
            parts.append(np.ones((h, gap, 4), np.float32) * np.array([0.55, 0.55, 0.55, 1.0], np.float32))
        parts.append(a)
    write_png(np.concatenate(parts, axis=1), out)
    for p in paths:
        try:
            os.remove(p)
        except OSError:
            pass


def show_only(*obs):
    for o in bpy.context.scene.objects:
        if o.type in ("MESH", "ARMATURE"):
            o.hide_render = o not in obs


def kd_of(pts):
    kd = KDTree(len(pts))
    for i, p in enumerate(pts):
        kd.insert(Vector(p), i)
    kd.balance()
    return kd


def build_rig(specs):
    arm = bpy.data.armatures.new("Giraffe rig")
    rig = bpy.data.objects.new("Armature", arm)
    bpy.context.scene.collection.objects.link(rig)
    activate(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, parent, h, t, deform, ref in specs:
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = h, t
        y = (t - h).normalized()
        x = (ref - y * ref.dot(y)).normalized()
        eb.align_roll(x.cross(y))
        eb.use_deform = deform
        if parent:
            eb.parent = arm.edit_bones[parent]
            eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    # the leg IK: two bones to the wrist / ankle, the hand / foot keeping its IK bone's turn (flat on the ground)
    for side in ("l", "r"):
        for mid, end, tgt, pole in (("forearm", "hand", "ik_hand", "pole_arm"), ("shin", "foot", "ik_foot", "pole_leg")):
            pb = rig.pose.bones["%s_%s" % (mid, side)]
            c = pb.constraints.new("IK")
            c.name = "leg IK"
            c.target, c.subtarget = rig, "%s_%s" % (tgt, side)
            c.pole_target, c.pole_subtarget = rig, "%s_%s" % (pole, side)
            c.chain_count = 2
            c.pole_angle = best_pole_angle(rig, pb, c)
            cr = rig.pose.bones["%s_%s" % (end, side)].constraints.new("COPY_ROTATION")
            cr.target, cr.subtarget = rig, "%s_%s" % (tgt, side)
    return rig


def best_pole_angle(rig, pb, c):
    """The pole angle that leaves the chain where it was built (the targets at rest): tried, not worked out."""
    best = (1e9, 0.0)
    for deg in range(-180, 180, 5):
        c.pole_angle = math.radians(deg)
        upd()
        err = (rig.matrix_world @ pb.head - rig.matrix_world @ rig.data.bones[pb.name].head_local).length
        err += (pb.tail - rig.data.bones[pb.name].tail_local).length
        if err < best[0]:
            best = (err, math.radians(deg))
    c.pole_angle = best[1]
    upd()
    log("  %s pole angle %.0f deg (rest miss %.4f m)" % (pb.name, math.degrees(best[1]), best[0]))
    return best[1]


def read_weights(ob, names):
    W = np.zeros((len(ob.data.vertices), len(names)))
    gi = {g.index: names.index(g.name) for g in ob.vertex_groups if g.name in names}
    for v in ob.data.vertices:
        for g in v.groups:
            if g.group in gi:
                W[v.index, gi[g.group]] = g.weight
    return W


def write_weights(ob, names, W):
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = [ob.vertex_groups.new(name=n) for n in names]
    for j, g in enumerate(groups):
        idx = np.where(W[:, j] > 1e-4)[0]
        for i in idx:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def move_to(W, cols, into, rows=None):
    """The weight of bones `cols` (in `rows`, default all) given to bone `into`."""
    rows = np.arange(len(W)) if rows is None else rows
    sub = W[np.ix_(rows, cols)].sum(1)
    W[np.ix_(rows, cols)] = 0.0
    W[rows, into] += sub


def limit_normalize(W, n=4):
    out = np.zeros_like(W)
    top = np.argsort(-W, axis=1)[:, :n]
    r = np.arange(len(W))[:, None]
    out[r, top] = W[r, top]
    s = out.sum(1, keepdims=True)
    return out / np.maximum(s, 1e-9)


def chain_points(line, n, first=0.0, last_len=None, shrink=0.9):
    """n+1 joints along the polyline from arc `first` to its end; each bone `shrink` times the one before; with
    last_len the last bone has that length and the n-1 before it share the rest."""
    s_at = polyline_param(line)
    L = s_at[-1]
    if last_len:
        body = L - last_len - first
        ls = np.array([shrink ** k for k in range(n - 1)])
        cuts = first + np.concatenate([[0.0], np.cumsum(ls / ls.sum() * body), [body + last_len]])
    else:
        ls = np.array([shrink ** k for k in range(n)])
        cuts = first + np.concatenate([[0.0], np.cumsum(ls / ls.sum() * (L - first))])

    def at(u):
        i = min(np.searchsorted(s_at, u, side="right") - 1, len(line) - 2)
        t = (u - s_at[i]) / max(s_at[i + 1] - s_at[i], 1e-9)
        return line[i] + t * (line[i + 1] - line[i])

    return np.array([at(u) for u in cuts]), cuts


def reset_pose(rig):
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    upd()


def rot(rig, name, x=0.0, y=0.0, z=0.0):
    """A turn in the bone's own axes, degrees: x bends (positive tips the bone toward the animal's back / under), y
    twists, z swings it sideways."""
    pb = rig.pose.bones[name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))


def chain(rig, names, xs, zs=None):
    for i, n in enumerate(names):
        rot(rig, n, xs[i], 0.0, zs[i] if zs else 0.0)


def place_ik(rig, name, move=(0.0, 0.0, 0.0), pitch=0.0, world=None):
    """An IK bone to its rest place moved by `move` (armature space) and tipped `pitch` degrees about its own x (toe
    down = positive); `world`: the armature-space matrix to keep instead (a planted foot while the body turns)."""
    pb = rig.pose.bones[name]
    rest = rig.data.bones[name].matrix_local
    if world is not None:
        pb.matrix = world
    else:
        m = Matrix.Translation(Vector(move)) @ rest @ Matrix.Rotation(math.radians(pitch), 4, "X")
        pb.matrix = m
    upd()


def floor_plane():
    me = bpy.data.meshes.new("floor")
    s = 30.0
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("floor", me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new("floor")
    mat.use_nodes = True
    b = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.82, 0.82, 0.8, 1)
    b.inputs["Roughness"].default_value = 0.9
    me.materials.append(mat)
    return ob


def stage_export():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_giraffe.blend"))
    rig = bpy.data.objects["Armature"]
    low = bpy.data.objects[NAME]
    reset_pose(rig)
    rig.data.pose_position = "REST"
    for o in bpy.context.scene.objects:
        o.select_set(False)
    rig.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(HERE, NAME + "_rig.fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=False, path_mode="STRIP")
    # read back: the bones, the skin, the size
    fresh()
    bpy.ops.import_scene.fbx(filepath=path)
    arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    me = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    upd()
    co = np.array([me.matrix_world @ v.co for v in me.data.vertices])
    most = max(len(v.groups) for v in me.data.vertices)
    log("exported %s: %d bones %s, mesh %d triangles, %d vertex groups, at most %d bones a vertex, size %s"
        % (os.path.basename(path), len(arm.data.bones), [b.name for b in arm.data.bones][:6] + ["..."],
           tris(me.data), len(me.vertex_groups), most, np.round(co.max(0) - co.min(0), 2)))



# ---------------------------------------------------------------------------------------------- stage: prep

def kmeans(x, k=6, iters=30, seed=1):
    rng = np.random.default_rng(seed)
    C = x[rng.choice(len(x), k, replace=False)].copy()
    lab = np.zeros(len(x), np.int64)
    for _ in range(iters):
        lab = ((x[:, None, :] - C[None]) ** 2).sum(2).argmin(1)
        C = np.array([x[lab == j].mean(0) if (lab == j).any() else C[j] for j in range(k)])
    return C, lab


def srgb_to_linear(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def taubin(co, ed, iters, keep, lam=0.5, mu=-0.53):
    """Smoothing that does not shrink (a step in, a step back out); `keep` stays where it is."""
    co = co.copy()
    n = len(co)
    a, b = ed[:, 0], ed[:, 1]
    cnt = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1).astype(np.float64)
    base = co.copy()
    for _ in range(iters):
        for f in (lam, mu):
            acc = np.stack([np.bincount(a, co[b, k], minlength=n) + np.bincount(b, co[a, k], minlength=n)
                            for k in range(3)], 1)
            co = co + f * (acc / cnt[:, None] - co)
            co[keep] = base[keep]
    return co


def withers_raw(co):
    """The withers on the turned Tripo mesh (raw units): going forward along the top of the back (its middle, |x| <
    0.02), where the line first climbs steeper than 35 degrees - the neck leaving the back. Before the head (y > -0.2)
    the highest point of each slice is the back's or the neck's top."""
    mid = np.abs(co[:, 0]) < 0.02
    ys, zs = [], []
    for y in np.arange(RAW_RUMP_Y - 0.02, -0.2, -0.01):
        m = mid & (np.abs(co[:, 1] - y) < 0.006)
        if m.sum() < 3:
            continue
        ys.append(y)
        zs.append(co[m, 2].max())
    ys, zs = np.array(ys), np.array(zs)
    slope = np.diff(zs) / -np.diff(ys)
    i = int(np.argmax(slope > math.tan(math.radians(35))))
    return float(ys[i]), float(zs[i])


def neck_frame(s):
    a = np.array([0.0, RAW_NECK[0][0] * s, RAW_NECK[0][1] * s])
    b = np.array([0.0, RAW_NECK[1][0] * s, RAW_NECK[1][1] * s])
    u = (b - a) / np.linalg.norm(b - a)
    n = np.array([0.0, u[2], -u[1]])     # across the neck in its plane, toward its back (the mane)
    return a, u, n


def neck_sections(co, a, u, n):
    """Per 0.1 m along the neck: its half width, the middle of its depth (v where it is widest) and its half depth (from
    there to the throat - the back is not measured: the mane's braids stand on it)."""
    t = (co - a) @ u
    v = (co - a) @ n
    ts = np.arange(0.4, NECK_T_HEAD + 0.31, 0.1)
    hw, vc, hd = [], [], []
    for tt in ts:
        m = (np.abs(t - tt) < 0.06) & (np.abs(v) < 2.2) & (np.abs(co[:, 0]) < 1.6) & (co[:, 2] > 4.6)
        x_, v_ = co[m, 0], v[m]
        h_ = 0.5 * np.ptp(x_)
        c_ = float(np.mean(v_[np.abs(x_) > 0.9 * h_]))
        hw.append(h_)
        vc.append(c_)
        hd.append(c_ - v_.min())
    k = np.array([0.25, 0.5, 0.25])
    sm = lambda f: np.convolve(np.pad(np.asarray(f), 1, mode="edge"), k, mode="valid")
    return ts, sm(hw), sm(vc), sm(hd)


def ramp_fn(x0, x1, e):
    """0 before x0, 1 after x1, straight in between with its corners rounded over e: the share of a lengthening."""
    g = np.linspace(x0 - 3 * e, x1 + 3 * e, 4001)
    d = smoothstep(g, x0 - e, x0 + e) * (1.0 - smoothstep(g, x1 - e, x1 + e))
    c = np.concatenate([[0.0], np.cumsum(0.5 * (d[1:] + d[:-1]) * np.diff(g))])
    c /= c[-1]
    return lambda x: np.interp(x, g, c)


def dorsal_length(co, a, u, n, t0, v0, t1):
    """The neck's top line from the withers (t0, v0) to the head (t1): the highest point within 0.2 m of the middle,
    slice by slice."""
    t = (co - a) @ u
    v = (co - a) @ n
    pts = [(t0, v0)]
    for tt in np.arange(t0 + 0.1, t1 + 1e-6, 0.1):
        m = (np.abs(t - tt) < 0.05) & (np.abs(co[:, 0]) < 0.2) & (v > 0)
        if m.sum():
            pts.append((tt, v[m].max()))
    pts = np.array(pts)
    return float(np.linalg.norm(np.diff(pts, axis=0), axis=1).sum()), pts


def measure_tail(co, y0, z_min=4.2, step=0.15):
    """The tail's middle line as it stands in the Tripo model (straight back from the rump): slice by slice along y."""
    y1 = co[:, 1].max() - 0.05
    pts, rads = [], []
    prev = None
    y = y0
    while y < y1:
        m = (np.abs(co[:, 1] - y) < step * 0.5) & (co[:, 2] > z_min)
        c = co[m]
        if prev is not None and len(c):
            c = c[np.hypot(c[:, 0] - prev[0], c[:, 2] - prev[1]) < 0.9]
        if len(c) >= 4:
            cx = 0.5 * (c[:, 0].min() + c[:, 0].max())
            cz = 0.5 * (c[:, 2].min() + c[:, 2].max())
            pts.append((cx, y, cz))
            rads.append(0.5 * max(np.ptp(c[:, 0]), np.ptp(c[:, 2])))
            prev = (cx, cz)
        y += step
    return np.array(pts), np.array(rads)


def hoof_centres(co):
    h = co[co[:, 2] < 0.3]
    ymid = np.median(h[:, 1])
    out = {}
    for key, fore in (("front", True), ("hind", False)):
        for side, sgn in (("l", 1.0), ("r", -1.0)):
            m = ((h[:, 1] < ymid) if fore else (h[:, 1] >= ymid)) & (h[:, 0] * sgn > 0)
            out[key + "_" + side] = h[m].mean(0)
    return out


def stage_prep():
    t0 = time.time()
    fresh()
    ob = import_tripo()
    ob.name = "giraffe hi"
    me = ob.data
    raw = coords(me)
    co = np.stack([-raw[:, 1], raw[:, 0], raw[:, 2]], 1)     # turned 90 degrees about z: the nose from -x to -y
    co[:, 2] -= co[:, 2].min()
    co[:, 0] -= np.median(co[:, 0])
    wy, wz = withers_raw(co)
    s = WITHERS / wz
    co *= s
    log("scale %.4f (the withers at y %.3f, z %.3f tripo)" % (s, wy, wz))
    rgb = vertex_rgb(me, source_maps()["basecolor"])
    rough = vertex_rgb(me, source_maps()["roughness"])[:, 0]
    ed = edges(me)
    co0 = co.copy()

    # --- the coat's colours and where the coat is drawn again
    C, lab = kmeans(rgb)
    order = np.argsort(C.mean(1))
    dark = lab == order[0]
    a, u, n = neck_frame(s)
    t = (co - a) @ u
    v = (co - a) @ n
    mane = dark & (t > -0.4) & (t < NECK_T_HEAD + 0.1) & (v > 0.15) & (co[:, 2] > 5.0)
    hoof = dark & (co[:, 2] < 1.0)
    tuft = dark & (co[:, 1] > 2.6)
    head = smoothstep(t, NECK_T_HEAD - 0.30, NECK_T_HEAD)
    paint = 1.0 - head
    paint[hoof | tuft] = 0.0
    paint = smooth_field(paint, ed, 2)
    mane_k = np.zeros(len(co))
    colours = {"patch_a": srgb_to_linear(C[order[1]]).tolist(), "patch_b": srgb_to_linear(C[order[2]]).tolist(),
               "border": srgb_to_linear(0.5 * (C[order[4]] + C[order[5]])).tolist(),
               "mane": srgb_to_linear(np.median(rgb[mane], 0)).tolist(),
               "rough": float(np.median(rough[paint > 0.9]))}
    log("coat: %s" % {k: np.round(c, 3).tolist() for k, c in colours.items()})
    for nm, f in (("paint", paint), ("mane", mane_k)):
        at = me.attributes.new(nm, "FLOAT", "POINT")
        at.data.foreach_set("value", f.astype(np.float32))
    # the old patches' grooves smoothed away where the coat is drawn again (the head keeps its own)
    co = taubin(co, ed, 20, keep=paint < 0.5)

    # --- the tail hung down
    rump_y = RAW_RUMP_Y * s
    pts, rads = measure_tail(co, rump_y + 0.15)
    first = pts[0] - (pts[1] - pts[0]) * ((pts[0][1] - rump_y) / max(pts[1][1] - pts[0][1], 1e-6))
    pts = np.vstack([first, pts])
    rads = np.concatenate([[rads[0]], rads])
    line = resample(pts, 8)
    seg = np.linalg.norm(np.diff(line, axis=0), axis=1)
    downs = [18, 40, 62, 76, 84, 88, 89, 89]
    new = [np.array([0.0, line[0][1], line[0][2]])]
    for L, dn in zip(seg, downs):
        r = math.radians(dn)
        new.append(new[-1] + L * np.array([0.0, math.cos(r), -math.sin(r)]))
    new = np.array(new)
    sp, dist = project_polyline(co, line)
    rad_at = np.interp(sp, polyline_param(pts), rads)
    tail = (co[:, 1] > rump_y + 0.05) & (dist < rad_at + 0.15) & (sp > -0.1) & (co[:, 2] > 3.6)
    co = bend_chain(co, line, new, tail, 0.45)
    log("tail: %d vertices, %.2f m long, its end from (%.2f, %.2f) to (%.2f, %.2f) (y, z)"
        % (tail.sum(), seg.sum(), line[-1][1], line[-1][2], new[-1][1], new[-1][2]))

    # --- the body lengthened behind the withers until the back is GirBack long
    W = np.array([0.0, wy * s, wz * s])
    back_flat = math.sqrt(BACK ** 2 - (WITHERS - RUMP) ** 2)
    D = back_flat - (rump_y - W[1])
    ramp = ramp_fn(RAW_BAND[0] * s, RAW_BAND[1] * s, 0.08)
    co[:, 1] += D * ramp(co[:, 1])
    line_new = new.copy()
    line_new[:, 1] += D
    rump = np.array([0.0, rump_y + D, co[np.abs(co[:, 1] - (rump_y + D - 0.1)) < 0.05, 2].max()])
    log("body: %.2f m put in behind the withers (y %.2f .. %.2f, %.1f times there): the back %.2f m flat, the rump %.2f m up"
        % (D, RAW_BAND[0] * s, RAW_BAND[1] * s, 1 + D / ((RAW_BAND[1] - RAW_BAND[0]) * s), rump[1] - W[1], rump[2]))

    # --- the neck: widened to NeckW, its back flattened (the mane pressed onto it), then lengthened in its middle
    # Each section as an ellipse (half width, half depth about the widest line); the back half made a squarer curve
    # (a superellipse, exponent up to 4: a flat top) NeckW wide; whatever stands out of the back (the mane's braids)
    # pressed down to a twelfth of its height - all of it continuous, then the pressed back relaxed.
    ts, hw, vcs, hds = neck_sections(co, a, u, n)
    t = (co - a) @ u
    v = (co - a) @ n
    x = co[:, 0]
    k = smoothstep(t, 0.55, 0.95) * (1.0 - smoothstep(t, NECK_T_HEAD - 0.25, NECK_T_HEAD + 0.05))
    k *= smoothstep(co[:, 2], 4.6, 5.0)
    hw_t, vc, hd = np.interp(t, ts, hw), np.interp(t, ts, vcs), np.interp(t, ts, hds)
    xn, vn = x / hw_t, (v - vc) / hd
    r, phi = np.hypot(xn, vn), np.arctan2(vn, xn)
    k *= 1.0 - smoothstep(r, 2.5, 3.5)
    r = np.where((vn > 0) & (r > 1.0), 1.0 + (r - 1.0) * (1.0 - 0.92 * k), r)
    p = np.where(vn > 0, 2.0 + 2.0 * k, 2.0)
    c_, s_ = np.cos(phi), np.sin(phi)
    xn2 = r * np.sign(c_) * np.abs(c_) ** (2.0 / p)
    vn2 = r * np.sign(s_) * np.abs(s_) ** (2.0 / p)
    W2 = hw_t + k * (np.maximum(hw_t, NECK_W / 2) - hw_t)
    x_new = x + k * (xn2 * W2 - x)
    v_new = v + k * (vc + vn2 * hd - v)
    co = co + (x_new - x)[:, None] * np.array([1.0, 0.0, 0.0]) + (v_new - v)[:, None] * n
    back = (k > 0.05) & (vn > 0.2)
    co = taubin(co, ed, 30, keep=~back)
    t_orig = t
    vn_post = ((co - a) @ n - vc) / hd
    tw, vw = float((W - a) @ u), float((W - a) @ n)
    L_now, _ = dorsal_length(co, a, u, n, tw, vw, NECK_T_HEAD)
    nramp = ramp_fn(NECK_RAMP[0], NECK_RAMP[1], 0.15)
    Dn = 0.0
    L_new = L_now
    for _ in range(3):      # the back line grows a little less than the middle line: aimed again
        step = (NECK_SPAN - L_new) * (1.0 if Dn == 0.0 else Dn / max(L_new - L_now, 1e-6))
        co = co + (step * nramp(t_orig))[:, None] * u
        Dn += step
        L_new, top = dorsal_length(co, a, u, n, tw, vw, NECK_T_HEAD + Dn)
        if abs(L_new - NECK_SPAN) < 0.02:
            break
    # the mane: a stripe down the middle of the flat back (painted at bake time; the head keeps its own)
    mane_k = (smoothstep(vn_post, 0.35, 0.65) * (1.0 - smoothstep(np.abs(co[:, 0]), 0.13, 0.19))
              * smoothstep(t_orig, tw - 0.3, tw) * (1.0 - smoothstep(t_orig, NECK_T_HEAD - 0.1, NECK_T_HEAD + 0.1)))
    me.attributes["mane"].data.foreach_set("value", mane_k.astype(np.float32))
    log("neck: %.2f m wide (was %.2f .. %.2f over its length), its back %.2f -> %.2f m from the withers to the head (%.2f put in)"
        % (NECK_W, 2 * hw[ts > 0.9].min(), 2 * hw[ts > 0.9].max(), L_now, L_new, Dn))
    log("mane stripe: %d vertices" % int((mane_k > 0.5).sum()))

    # --- the origin between the four hooves
    hooves = hoof_centres(co)
    mid = np.mean([h_ for h_ in hooves.values()], 0)
    off = np.array([mid[0], mid[1], 0.0])
    co -= off
    co0 -= off       # the untouched original at the same place (the comparison stills)
    set_coords(me, co)
    for poly in me.polygons:
        poly.use_smooth = True
    np.save(os.path.join(WORK, "original_co.npy"), co0)
    info = {"scale": s, "withers": (W - off).tolist(), "rump": (rump - off).tolist(), "body_added": D,
            "neck_added": Dn, "neck_a": (a - off).tolist(), "neck_u": u.tolist(), "neck_n": n.tolist(),
            "neck_t_head": NECK_T_HEAD + Dn, "neck_top": top.tolist(), "neck_withers_tv": [tw, vw],
            "tail_line_new": (line_new - off).tolist(), "hooves": {k_: (h_ - off).tolist() for k_, h_ in hooves.items()},
            "coat": colours, "size": (co.max(0) - co.min(0)).tolist(), "min": co.min(0).tolist(),
            "max": co.max(0).tolist(), "tris": tris(me)}
    with open(os.path.join(WORK, "prep.json"), "w") as f:
        json.dump(info, f, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path("prep"))
    log("prep done in %.0f s: size %s, hooves %s" % (time.time() - t0, np.round(co.max(0) - co.min(0), 2),
                                                   {k_: np.round(h_ - off, 2).tolist() for k_, h_ in hooves.items()}))


# ---------------------------------------------------------------------------------------------- stage: low

def sock(coll, ident):
    return next(s_ for s_ in coll if s_.identifier == ident)


def coat_material(hi, prep):
    """The bake source: the Tripo painting where the coat is kept (attribute 'paint' 0: the head, hooves, tail tuft), the
    redrawn coat elsewhere - 3D Voronoi patches in the object's own space (the same size everywhere however the skin was
    stretched), a darker rim inside each, shrinking to nothing down the lower legs; the mane ('mane') a dark brown
    stripe ridged across like the braid. Returns the nodes to bake: final colour, roughness."""
    mat, hn = wire(hi, "hi giraffe", load_maps())
    nt = mat.node_tree
    N, L = nt.nodes, nt.links
    cz = prep["coat"]

    def feed(socket, val):
        if isinstance(val, bpy.types.NodeSocket):
            L.new(val, socket)
        elif isinstance(val, (tuple, list)):
            socket.default_value = tuple(val) + ((1.0,) if len(val) == 3 and len(socket.default_value) == 4 else ())
        else:
            socket.default_value = val

    def mth(op, a_, b_=None, c_=None):
        m = N.new("ShaderNodeMath")
        m.operation = op
        for i, val in enumerate((a_, b_, c_)):
            if val is not None:
                feed(m.inputs[i], val)
        return m.outputs[0]

    def rng(val, f0, f1, t0_=0.0, t1_=1.0):
        m = N.new("ShaderNodeMapRange")
        m.interpolation_type = "SMOOTHSTEP"
        for name, x_ in (("Value", val), ("From Min", f0), ("From Max", f1), ("To Min", t0_), ("To Max", t1_)):
            feed(m.inputs[name], x_)
        return m.outputs[0]

    def mix(kind, fac, a_, b_, blend="MIX"):
        m = N.new("ShaderNodeMix")
        m.data_type = kind
        if kind == "RGBA":
            m.blend_type = blend
        sfx = {"RGBA": "Color", "FLOAT": "Float", "VECTOR": "Vector"}[kind]
        feed(sock(m.inputs, "Factor_Float"), fac)
        feed(sock(m.inputs, "A_" + sfx), a_)
        feed(sock(m.inputs, "B_" + sfx), b_)
        return sock(m.outputs, "Result_" + sfx)

    obj = N.new("ShaderNodeTexCoord").outputs["Object"]
    sep = N.new("ShaderNodeSeparateXYZ")
    L.new(obj, sep.inputs[0])
    vor = {}
    for feat in ("DISTANCE_TO_EDGE", "F1"):
        vn_ = N.new("ShaderNodeTexVoronoi")
        vn_.voronoi_dimensions = "3D"
        vn_.feature = feat
        vn_.inputs["Scale"].default_value = 1.0 / CELL
        vn_.inputs["Randomness"].default_value = RANDOM
        L.new(obj, vn_.inputs["Vector"])
        vor[feat] = vn_
    dm = mth("MULTIPLY", vor["DISTANCE_TO_EDGE"].outputs["Distance"], CELL)
    fade = rng(sep.outputs["Z"], 1.2, 2.8, 1.0, 0.0)
    bw = mth("MULTIPLY_ADD", fade, 0.55, BORDER)
    line = rng(dm, bw, mth("ADD", bw, 0.015), 1.0, 0.0)
    rim = rng(dm, bw, mth("ADD", bw, 0.08), 1.0, 0.0)
    cell = N.new("ShaderNodeSeparateColor")
    L.new(vor["F1"].outputs["Color"], cell.inputs[0])
    patch = mix("RGBA", cell.outputs[0], cz["patch_a"], cz["patch_b"])
    patch = mix("RGBA", mth("MULTIPLY", rim, 0.35), patch, (0.6, 0.6, 0.6), "MULTIPLY")
    coat = mix("RGBA", line, patch, cz["border"])
    u = prep["neck_u"]
    along = N.new("ShaderNodeVectorMath")
    along.operation = "DOT_PRODUCT"
    L.new(obj, along.inputs[0])
    along.inputs[1].default_value = u
    wave = mth("SINE", mth("MULTIPLY", along.outputs["Value"], 2 * math.pi / BRAID))
    noise = N.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 2.5
    L.new(obj, noise.inputs["Vector"])
    shade = mth("MULTIPLY_ADD", noise.outputs["Fac"], 0.35, 0.68)
    mane_col = N.new("ShaderNodeVectorMath")
    mane_col.operation = "SCALE"
    mane_col.inputs[0].default_value = cz["mane"]
    L.new(shade, mane_col.inputs["Scale"])
    mane_col = mix("RGBA", mth("MULTIPLY_ADD", wave, 0.12, 0.12), mane_col.outputs["Vector"], (0.25, 0.2, 0.15), "MULTIPLY")
    a_paint = N.new("ShaderNodeAttribute")
    a_paint.attribute_name = "paint"
    a_mane = N.new("ShaderNodeAttribute")
    a_mane.attribute_name = "mane"
    body = mix("RGBA", a_mane.outputs["Fac"], coat, mane_col)
    final = mix("RGBA", a_paint.outputs["Fac"], hn["tex"]["basecolor"].outputs["Color"], body)
    h_body = mth("ADD", mth("MULTIPLY", rng(dm, bw, mth("ADD", bw, 0.03)), 0.55),
                 mth("MULTIPLY", rng(dm, bw, mth("ADD", bw, 0.25)), 0.45))
    h = mix("FLOAT", a_mane.outputs["Fac"], h_body, mth("MULTIPLY_ADD", wave, 0.5, 0.5))
    bump = N.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = 0.025
    L.new(h, bump.inputs["Height"])
    nmap = next(nd for nd in N if nd.type == "NORMAL_MAP")
    nrm = mix("VECTOR", a_paint.outputs["Fac"], nmap.outputs["Normal"], bump.outputs["Normal"])
    L.new(nrm, hn["bsdf"].inputs["Normal"])
    rough = mix("FLOAT", a_paint.outputs["Fac"], hn["tex"]["roughness"].outputs["Color"], cz["rough"])
    L.new(final, hn["bsdf"].inputs["Base Color"])
    L.new(rough, hn["bsdf"].inputs["Roughness"])
    return mat, hn, {"basecolor": final, "roughness": rough}


def make_low(hi):
    """The game mesh: the prepared original decimated evenly to about TRIS, smooth, on fresh smart-projected UVs (the
    faces lying over others cut out and laid again)."""
    me = hi.data.copy()
    low = bpy.data.objects.new(NAME, me)
    me.name = NAME
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    for nm in ("paint", "mane"):
        if nm in me.attributes:
            me.attributes.remove(me.attributes[nm])
    before = tris(me)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0004 * WITHERS)
    bpy.ops.object.mode_set(mode="OBJECT")
    for g in list(low.vertex_groups):
        low.vertex_groups.remove(g)
    decimate(low, TRIS / tris(me))
    log("lightened: %d -> %d triangles, %d vertices" % (before, tris(me), len(me.vertices)))
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.003, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    fix_uv_overlaps(low)
    for p in me.polygons:
        p.use_smooth = True
    low.data.materials.clear()
    return low, before


def bake_maps(hi, low, prep):
    """The coat onto the low mesh's fresh UVs (Cycles CPU, selected to active, through a cage fitted just outside the
    original): albedo and roughness through an emission shader, the normal in tangent space. Writes
    textures/RM_Giraffe_{Albedo, Normal, Roughness}.png and wires the low mesh with them (material "RM_Giraffe")."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = BAKE_SAMPLES
    bk = sc.render.bake
    bk.use_selected_to_active = True
    cage = bake_cage(hi, low)
    bk.use_cage = True
    bk.cage_object = cage
    bk.cage_extrusion = 0.0
    bk.max_ray_distance = 0.0
    bk.margin = 16
    try:
        bk.margin_type = "EXTEND"
    except (TypeError, AttributeError):
        pass
    bk.use_clear = True
    mat, hn, outs = coat_material(hi, prep)
    hnt = mat.node_tree
    emit = hnt.nodes.new("ShaderNodeEmission")
    lmat = bpy.data.materials.new("bake target")
    lmat.use_nodes = True
    target = lmat.node_tree.nodes.new("ShaderNodeTexImage")
    lmat.node_tree.nodes.active = target
    low.data.materials.clear()
    low.data.materials.append(lmat)
    baked = {}
    for key, size, cs in (("basecolor", TEX, "sRGB"), ("roughness", TEX_R, "Non-Color"), ("normal", TEX, "Non-Color")):
        t0 = time.time()
        img = bpy.data.images.new("%s %s" % (PREFIX, key), size, size, alpha=False)
        img.colorspace_settings.name = cs
        target.image = img
        for l in list(hnt.links):
            if l.to_node == hn["out"]:
                hnt.links.remove(l)
        if key == "normal":
            hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])
        else:
            hnt.links.new(outs[key], emit.inputs["Color"])
            hnt.links.new(emit.outputs[0], hn["out"].inputs["Surface"])
        activate(low, hi)
        bpy.ops.object.bake(type="NORMAL" if key == "normal" else "EMIT", normal_space="TANGENT")
        baked[key] = img
        log("baked %s %d in %.0f s" % (key, size, time.time() - t0))
    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal"), ("roughness", "Roughness")):
        img = baked[key]
        img.filepath_raw = os.path.join(TEXDIR, "%s_%s.png" % (PREFIX, kind))
        img.file_format = "PNG"
        img.save()
        img.pack()
    wire(low, PREFIX, baked)
    bpy.data.materials.remove(lmat)
    m = cage.data
    bpy.data.objects.remove(cage)
    bpy.data.meshes.remove(m)
    for l in list(hnt.links):
        if l.to_node == hn["out"]:
            hnt.links.remove(l)
    hnt.links.new(hn["bsdf"].outputs[0], hn["out"].inputs["Surface"])


def original_object():
    """The Tripo model untouched (turned, scaled and placed like the prepared one) with its own painting."""
    ob = import_tripo()
    ob.name = "giraffe original"
    set_coords(ob.data, np.load(os.path.join(WORK, "original_co.npy")))
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


def stage_low():
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend_path("prep"))
    with open(os.path.join(WORK, "prep.json")) as f:
        prep = json.load(f)
    hi = bpy.data.objects["giraffe hi"]
    low, before = make_low(hi)
    bake_maps(hi, low, prep)
    sc, cam = still_setup(700, 700, 50)
    a, u, n = (np.array(prep[k]) for k in ("neck_a", "neck_u", "neck_n"))
    th = prep["neck_t_head"]
    head = a + u * (th + 0.5)
    neck_mid = a + u * (0.5 * th) + n * 0.6
    W, R = np.array(prep["withers"]), np.array(prep["rump"])
    hoof = np.array(prep["hooves"]["front_l"])
    views = [("face", tuple(head), -35, 5, 5.0), ("neck_top", tuple(neck_mid), -60, 40, 7.0),
             ("flank", tuple(0.5 * (W + R) + np.array([0, 0, -1.0])), 90, 5, 8.0),
             ("hoof", tuple(hoof + np.array([0, 0, 0.8])), -40, 10, 3.0),
             ("whole", (0.0, 0.0, 6.5), -55, 10, 30.0)]
    for name, tgt, yaw, pitch, dist in views:
        aim(cam, tgt, yaw, pitch, dist)
        parts = []
        for ob, tag in ((hi, "before"), (low, "after")):
            show_only(ob)
            p = os.path.join(WORK, "lighten_%s_%s.png" % (name, tag))
            render_to(p)
            parts.append(p)
        side_by_side(parts, os.path.join(STILLS, "giraffe_lighten_%s.png" % name))
    # the Tripo foal | the reshaped giraffe (its new coat), the same cameras
    orig = original_object()
    for name, tgt, yaw, pitch, dist in (("side", (0.0, 0.0, 6.0), 90, 3, 30.0), ("q34", (0.0, 0.0, 6.0), -50, 12, 30.0),
                                        ("top", (0.0, 0.0, 5.0), 90, 80, 30.0)):
        aim(cam, tgt, yaw, pitch, dist)
        parts = []
        for ob, tag in ((orig, "tripo"), (low, "game")):
            show_only(ob)
            p = os.path.join(WORK, "reshape_%s_%s.png" % (name, tag))
            render_to(p)
            parts.append(p)
        side_by_side(parts, os.path.join(STILLS, "giraffe_reshape_%s.png" % name))
    for ob in (hi, orig):
        m = ob.data
        bpy.data.objects.remove(ob)
        bpy.data.meshes.remove(m)
    for l in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA")]:
        bpy.data.objects.remove(l)
    info = {"tris_before": before, "tris_after": tris(low.data), "verts_after": len(low.data.vertices)}
    with open(os.path.join(WORK, "low.json"), "w") as f:
        json.dump(info, f, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=blend_path("low"))
    log("low done in %.0f s" % (time.time() - t0))



# ---------------------------------------------------------------------------------------------- stage: rig

NECK = ["neck_%02d" % (i + 1) for i in range(NECK_BONES)]
TAIL = ["tail_%02d" % (i + 1) for i in range(TAIL_BONES)]
TAIL_FROM = 0.30      # tail_01 starts this far (arc m) along the hung tail's line, at the rump's skin
# The head's cut from the neck, read off the side (prepared mesh): a line in (y, z) through the neck's end moved
# (-0.13, +0.21), leaning back 47 degrees (the throat meets the jaw low in front, the neck's back meets the skull high
# behind); the head is in front of / above it.
HEAD_CUT_OFF = (-0.13, 0.21)
HEAD_CUT_NORMAL = (-0.731, 0.682)
MOUTH = ((-5.60, 10.42), (-5.04, 10.52), (-4.60, 10.62))   # (y, z): the lips' line, the muzzle to the corner and on back
PALETTE = [tuple(__import__("colorsys").hsv_to_rgb((k * 0.618034) % 1.0, 0.75 if k % 2 else 0.55, 0.95 if k % 3 else 0.75))
           for k in range(48)]


def load_hi():
    with bpy.data.libraries.load(blend_path("prep")) as (src, dst):
        dst.objects = ["giraffe hi"]
    hi = dst.objects[0]
    bpy.context.scene.collection.objects.link(hi)
    return hi


def leg_joints(co, hooves, BX):
    """Each leg's joints read off its slices (z every 0.1 m, near its hoof only - the hung tail passes the hind legs):
    the fetlock and the knee / hock are where the leg is deepest front to back (their knobs), the top is the slice at
    3.6 m; the hoof's front (both hooves point to -y) for the toe's end."""
    J = {}
    for key in ("front", "hind"):
        for side, sgn in (("l", 1.0), ("r", -1.0)):
            h = np.array(hooves[key + "_" + side])
            zs = np.arange(0.3, 3.65, 0.1)
            cx, cy, dep = [], [], []
            for z in zs:
                m = ((np.abs(co[:, 2] - z) < 0.04) & (np.abs(co[:, 1] - h[1]) < 0.75) & (np.abs(co[:, 0] - h[0]) < 0.55)
                     & ((co[:, 0] - BX) * sgn > 0.25))
                c = co[m]
                cx.append(0.5 * (c[:, 0].min() + c[:, 0].max()))
                cy.append(0.5 * (c[:, 1].min() + c[:, 1].max()))
                dep.append(np.ptp(c[:, 1]))
            cx, cy, dep = np.array(cx), np.array(cy), np.array(dep)

            def knob(z0, z1):
                return int(np.argmax(np.where((zs >= z0) & (zs <= z1), dep, -1.0)))

            i_f, i_k = knob(0.55, 1.1), knob(2.1, 3.1)
            sole = co[(co[:, 2] < 0.12) & (np.abs(co[:, 1] - h[1]) < 0.6) & (np.abs(co[:, 0] - h[0]) < 0.5)]
            J[key + "_" + side] = dict(fet=[cx[i_f], cy[i_f], zs[i_f]], knee=[cx[i_k], cy[i_k], zs[i_k]],
                                       top=[cx[-1], cy[-1], zs[-1]], toe=[h[0], sole[:, 1].min() + 0.12, 0.04],
                                       heel=float(sole[:, 1].max()))
    return J


NECK_BLEND = tuple(float(x) for x in os.environ.get("RMG_BLEND", "-0.3,0.8").split(","))   # the back's skin from the body to the neck over this (m along the neck's joints from the withers)
JUNCTION = tuple(float(x) for x in os.environ.get("RMG_JUNCTION", "1.2,2.2,30").split(","))   # radius full, radius none, smoothing passes
NECK_INSET = 0.35     # the neck's joints this far under its back (its top): it bends there, as the grey box hinges at the withers


def neck_line(prep, BX):
    """The neck's joints along its back (its top line from the withers to the head, measured in prep), NECK_INSET under
    it: lowered, the neck turns about the withers and its back stays near the floor's line instead of arching over a
    hinge in the chest. neck_01 starts under the withers."""
    a, u, n = (np.array(prep[k]) for k in ("neck_a", "neck_u", "neck_n"))
    tv = np.array(prep["neck_top"])
    k = np.array([0.2, 0.6, 0.2])
    tv[1:-1, 1] = np.convolve(tv[:, 1], k, mode="valid")
    seg = np.linalg.norm(np.diff(tv, axis=0), axis=1)
    s_at = np.concatenate([[0.0], np.cumsum(seg)])
    cuts = np.linspace(0.0, s_at[-1], NECK_BONES + 1)
    pts = []
    for c in cuts:
        i = min(np.searchsorted(s_at, c, side="right") - 1, len(tv) - 2)
        f = (c - s_at[i]) / max(s_at[i + 1] - s_at[i], 1e-9)
        p_ = tv[i] + f * (tv[i + 1] - tv[i])
        lo, hi = max(i - 2, 0), min(i + 3, len(tv) - 1)
        T = tv[hi] - tv[lo]
        T /= np.linalg.norm(T)
        out = np.array([-T[1], T[0]])           # outward (the back's side) in (t, v)
        q = p_ - NECK_INSET * out
        pts.append(a + u * q[0] + n * q[1])
    pts = np.array(pts)
    pts[:, 0] = BX
    return pts


def neck_mid_line(co, prep, BX):
    """The neck's middle line, joint by joint (where the neck leaves the chest, for its weights): along the prepared neck's axis, each point at the middle of the neck's
    depth there (from 0.8 m up; below it the neck is in the chest and the axis is kept)."""
    a, u, n = (np.array(prep[k]) for k in ("neck_a", "neck_u", "neck_n"))
    th = prep["neck_t_head"]
    t = (co - a) @ u
    v = (co - a) @ n
    ts = np.linspace(0.0, th, NECK_BONES + 1)
    vs = []
    for tt in ts:
        if tt < 0.8:
            vs.append(None)
            continue
        m = (np.abs(t - tt) < 0.06) & (np.abs(co[:, 0] - BX) < 1.0) & (np.abs(v) < 2.0)
        vs.append(0.5 * (v[m].min() + v[m].max()))
    v08 = next(x for x in vs if x is not None)
    vs = [v08 * tt / 0.8 if x is None else x for tt, x in zip(ts, vs)]
    pts = np.array([a + u * tt + n * vv for tt, vv in zip(ts, vs)])
    pts[:, 0] = BX
    return pts


def geodesic(co, ed, seeds):
    """Shortest distances over the mesh's edges from the seed vertices (Dijkstra)."""
    import heapq
    n = len(co)
    ln = np.linalg.norm(co[ed[:, 0]] - co[ed[:, 1]], axis=1)
    nb = [[] for _ in range(n)]
    for (a_, b_), l_ in zip(ed.tolist(), ln.tolist()):
        nb[a_].append((b_, l_))
        nb[b_].append((a_, l_))
    g = np.full(n, np.inf)
    h = []
    for s_ in seeds:
        g[s_] = 0.0
        h.append((0.0, int(s_)))
    heapq.heapify(h)
    while h:
        d, i = heapq.heappop(h)
        if d > g[i]:
            continue
        for j, l_ in nb[i]:
            if d + l_ < g[j]:
                g[j] = d + l_
                heapq.heappush(h, (g[j], j))
    return g


def head_parts(co, ed, prep, BX):
    """The head's share (1 in front of the cut from the neck), its middle across (the Tripo head sits a little to its
    left), the two ears (root, tip) and the jaw's share (under the lips, in front of the jaw's angle). An ear is what
    lies nearer its tip, over the skin, than its root does: the cheek and the horn beside the root stay the head's."""
    a, u = np.array(prep["neck_a"]), np.array(prep["neck_u"])
    end = a + u * prep["neck_t_head"]
    p0 = np.array([end[1] + HEAD_CUT_OFF[0], end[2] + HEAD_CUT_OFF[1]])
    side = (co[:, 1] - p0[0]) * HEAD_CUT_NORMAL[0] + (co[:, 2] - p0[1]) * HEAD_CUT_NORMAL[1]
    hk = smoothstep(side, -0.12, 0.12)
    head = hk > 0.5
    lowhead = head & (co[:, 2] < 11.0)
    HX = float(0.5 * (co[lowhead, 0].min() + co[lowhead, 0].max()))
    ax = np.abs(co[:, 0] - HX)
    ears = {}
    ear_k = {}
    for s_, sgn in (("l", 1.0), ("r", -1.0)):
        m = head & ((co[:, 0] - HX) * sgn > 0.45) & (co[:, 2] > 11.0) & (co[:, 2] < 12.05)
        p = co[m]
        d = (p[:, 0] - HX) * sgn
        root = p[d <= np.percentile(d, 8)].mean(0)
        tip = p[d >= np.percentile(d, 95)].mean(0)
        ears[s_] = (root, tip)
        g = geodesic(co, ed, [int(np.argmin(np.linalg.norm(co - tip, axis=1)))])
        Lr = g[int(np.argmin(np.linalg.norm(co - root, axis=1)))]
        ear_k[s_] = (1.0 - smoothstep(g, Lr - 0.10, Lr + 0.04)) * hk
    my, mz = zip(*MOUTH)
    lips = np.interp(co[:, 1], my, mz)
    jaw = ((1.0 - smoothstep(co[:, 2] - lips, -0.05, 0.03)) * (1.0 - smoothstep(co[:, 1], -4.7, -4.4))
           * smoothstep(co[:, 2], 10.0, 10.15) * (1.0 - smoothstep(ax, 0.5, 0.62)) * hk)
    return hk, HX, ears, ear_k, jaw


def bone_specs(J, neck_pts, ears, tail_line, prep, BX, HX):
    """(name, parent, head, tail, deform, roll reference) in order; roll reference = the world direction the bone's x
    leans to: +X (the animal's left: bending is a turn about the bone's x) for all but the ears (down, both: a turn
    about their z lifts either ear for a positive angle)."""
    V = lambda x, y, z: Vector((x, y, z))
    X, Z = Vector((1, 0, 0)), Vector((0, 0, 1))
    rump = np.array(prep["rump"])
    out = [("root", None, V(BX, 0, 0), V(BX, -1.0, 0), True, X),
           ("hips", "root", V(BX, rump[1] - 1.0, 5.05), V(BX, rump[1] - 0.1, 5.2), True, X)]
    spine = [V(BX, rump[1] - 1.0, 5.05), V(BX, 0.6, 5.1), V(BX, -0.7, 5.2), Vector(neck_pts[0])]
    parent = "hips"
    for i in range(3):
        out.append(("spine_%02d" % (i + 1), parent, spine[i], spine[i + 1], True, X))
        parent = "spine_%02d" % (i + 1)
    for i in range(NECK_BONES):
        out.append((NECK[i], parent, Vector(neck_pts[i]), Vector(neck_pts[i + 1]), True, X))
        parent = NECK[i]
    nk = Vector(neck_pts[-1])
    out += [("head", parent, nk, V(HX, -5.35, 10.75), True, X),
            ("jaw", "head", V(HX, -4.55, 10.72), V(HX, -5.42, 10.32), True, X)]
    for s_, ref in (("l", -Z), ("r", -Z)):
        root, tip = ears[s_]
        out.append(("ear_" + s_, "head", Vector(root), Vector(tip), True, ref))
    tl, _ = chain_points(tail_line, TAIL_BONES, first=TAIL_FROM, shrink=0.92)
    parent = "hips"
    for i in range(TAIL_BONES):
        out.append((TAIL[i], parent, Vector(tl[i]), Vector(tl[i + 1]), True, X))
        parent = TAIL[i]
    W = np.array(prep["withers"])
    for side, sgn in (("l", 1.0), ("r", -1.0)):
        f, h = J["front_" + side], J["hind_" + side]
        x = f["top"][0]
        sh = V(x - 0.1 * sgn, f["top"][1] - 0.45, 4.75)       # the point of the shoulder, low in front of the chest
        el = V(x, f["top"][1] + 0.15, 4.0)                    # the elbow behind, at the belly
        kn, fe, toe = Vector(f["knee"]), Vector(f["fet"]), Vector(f["toe"])
        out += [("shoulder_" + side, "spine_03", V(BX + 0.4 * sgn, W[1] - 0.3, 5.85), sh, True, X),
                ("upperarm_" + side, "shoulder_" + side, sh, el, True, X),
                ("forearm_" + side, "upperarm_" + side, el, kn, True, X),
                ("hand_" + side, "forearm_" + side, kn, fe, True, X),
                ("finger_" + side, "hand_" + side, fe, toe, True, X),
                ("ik_hand_" + side, "root", kn, fe, False, X),
                ("pole_arm_" + side, "root", el + V(0, 1.6, 0), el + V(0, 1.6, 0.3), False, X)]
        x = h["top"][0]
        hp = V(BX + 0.75 * (x - BX), rump[1] - 0.7, 4.85)     # the hip joint, under the rump's front
        st = V(x, h["top"][1] - 0.45, 3.85)                   # the stifle, in front at the belly
        hk_, fe, toe = Vector(h["knee"]) + V(0, 0.05, 0), Vector(h["fet"]), Vector(h["toe"])
        out += [("thigh_" + side, "hips", hp, st, True, X),
                ("shin_" + side, "thigh_" + side, st, hk_, True, X),
                ("foot_" + side, "shin_" + side, hk_, fe, True, X),
                ("toe_" + side, "foot_" + side, fe, toe, True, X),
                ("ik_foot_" + side, "root", hk_, fe, False, X),
                ("pole_leg_" + side, "root", st + V(0, -1.6, 0), st + V(0, -1.6, 0.3), False, X)]
    return out


def weigh(low, rig, names, cls, specs, prep):
    co = coords(low.data)
    ed = edges(low.data)
    col = {n_: i for i, n_ in enumerate(names)}
    sp = {s_[0]: s_ for s_ in specs}
    # 1. bone heat over the deform bones (root off: it carries the rest, no skin of its own)
    rig.data.bones["root"].use_deform = False
    activate(rig, low)
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    rig.data.bones["root"].use_deform = True
    W = read_weights(low, names)
    empty = W.sum(1) < 1e-6
    log("  bone heat: %d vertices got nothing" % int(empty.sum()))
    if empty.any():     # the nearest bone's (the heat misses some folds)
        mids = np.array([0.5 * (np.array(sp[n_][2]) + np.array(sp[n_][3])) for n_ in names])
        for i in np.where(empty)[0]:
            W[i, int(np.argmin(np.linalg.norm(mids - co[i], axis=1)))] = 1.0
    # 1b. the body: the spine lies deep in a 2 m barrel - what the heat gave it is shared out again along the body
    fam = [col[n_] for n_ in ("hips", "spine_01", "spine_02", "spine_03")]
    joints_u = [-sp["hips"][3].y, -sp["spine_01"][2].y, -sp["spine_02"][2].y, -sp["spine_03"][2].y,
                -sp["spine_03"][3].y]
    S = W[:, fam].sum(1)
    W[:, fam] = chain_weights(-co[:, 1], joints_u) * S[:, None]
    # 2. the neck: even tents along its joints' line (under its back), coming in from the body over its base: in the
    # chest by the middle line (the chest front stays with the body), on the back from the withers on (the back of the
    # neck's root goes down with the neck - it is the floor)
    ncols = [col[n_] for n_ in NECK]
    line = np.array([np.array(sp[NECK[0]][2])] + [np.array(sp[n_][3]) for n_ in NECK])
    s, d = project_polyline(co, line)
    js = polyline_param(line)
    s_m, d_m = project_polyline(co, cls["neck_mid"])
    near_back = (s > -0.2) & (d < 0.9) & (co[:, 2] > 5.3)
    neck = (((s_m > -0.2) & (d_m < 1.6)) | near_back) & (co[:, 2] > 4.9)
    move_to(W, ncols, col["spine_03"], np.where(~neck)[0])
    n_idx = np.where(neck)[0]
    chain_w = chain_weights(s[n_idx], js)
    k = np.maximum(smoothstep(s_m[n_idx], 0.25, 1.0),
                   smoothstep(s[n_idx], NECK_BLEND[0], NECK_BLEND[1]) * (1.0 - smoothstep(d[n_idx], 0.5, 0.9)))[:, None]
    base = W[n_idx].copy()
    base[:, ncols] = 0.0
    e_ = base.sum(1) < 1e-6
    base[e_, col["spine_03"]] = 1.0
    base /= base.sum(1, keepdims=True)
    W[n_idx] = (1 - k) * base
    W[np.ix_(n_idx, ncols)] += k * chain_w
    # 3. the head in front of its cut; the ears and the jaw out of it
    hk = cls["head_k"]
    one = np.zeros(len(names))
    one[col["head"]] = 1.0
    W = (1.0 - hk)[:, None] * W + hk[:, None] * one[None]
    for s_ in ("l", "r"):
        ek = cls["ear_" + s_]
        W *= (1.0 - ek)[:, None]
        W[:, col["ear_" + s_]] += ek
    jk = cls["jaw"]
    W *= (1.0 - jk)[:, None]
    W[:, col["jaw"]] += jk
    # 4. the tail from the hips
    tcols = [col[n_] for n_ in TAIL]
    tline = np.array([np.array(sp[TAIL[0]][2])] + [np.array(sp[n_][3]) for n_ in TAIL])
    s, d = project_polyline(co, tline)
    rump_y = prep["rump"][1]
    tail = (d < 0.6) & (s > -0.25) & (co[:, 1] > rump_y - 0.15) & (co[:, 2] > 1.0)
    move_to(W, tcols, col["hips"], np.where(~tail)[0])
    t_idx = np.where(tail)[0]
    chain_w = chain_weights(s[t_idx], polyline_param(tline))
    k = smoothstep(s[t_idx], -0.15, 0.15)[:, None]
    base = W[t_idx].copy()
    base[:, tcols] = 0.0
    e_ = base.sum(1) < 1e-6
    base[e_, col["hips"]] = 1.0
    base /= base.sum(1, keepdims=True)
    W[t_idx] = (1 - k) * base
    W[np.ix_(t_idx, tcols)] += k * chain_w
    # 5. smoothed along the edges, at most four bones, normalized
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    W = smooth_field(W, ed, 3)
    # the neck's root (where it leaves the withers, bent 75 degrees when lowered): smoothed further, so the skin
    # rounds the bend over a metre instead of folding over the shoulders
    root_ = np.array(sp[NECK[0]][2])
    jr = np.linalg.norm(co - root_, axis=1)
    jk = (1.0 - smoothstep(jr, JUNCTION[0], JUNCTION[1]))[:, None]
    if JUNCTION[2] > 0:
        W = (1.0 - jk) * W + jk * smooth_field(W, ed, int(JUNCTION[2]))
    W = limit_normalize(W, 4)
    write_weights(low, names, W)
    share = {n_: int((W[:, i] > 0.05).sum()) for i, n_ in enumerate(names)}
    log("  vertices each bone moves (weight > 0.05):", share)
    bad = [n_ for n_, c_ in share.items() if c_ == 0]
    assert not bad, "bones with no vertex of their own (Unity would strip them): %s" % bad
    return W


def weight_colours(low, W, names, out_prefix, colours=None):
    """The mesh painted by its strongest bone (a palette by bone), four views."""
    me = low.data
    top = np.argmax(W, 1)
    colr = colours if colours is not None else np.array([PALETTE[i % len(PALETTE)] for i in range(len(names))])
    c = (W[:, :, None] * colr[None]).sum(1)
    c = 0.75 * c + 0.25 * colr[top]
    rgba = np.concatenate([c, np.ones((len(c), 1))], 1).astype(np.float32)
    attr = me.color_attributes.new("bones", "FLOAT_COLOR", "POINT")
    attr.data.foreach_set("color", rgba.ravel())
    sc = bpy.context.scene
    keep = sc.render.engine
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "VERTEX"
    me.color_attributes.active_color = attr
    cam = bpy.data.objects.new("wcam", bpy.data.cameras.new("wcam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.resolution_x = sc.render.resolution_y = 900
    views = (("side", (BODY_X, -0.5, 6.0), 90, 3, 30.0), ("front", (BODY_X, -1.0, 6.0), -20, 5, 30.0),
             ("back", (BODY_X, 0.0, 5.5), 155, 15, 28.0), ("head", (BODY_X, -4.3, 11.0), -55, 8, 8.0),
             ("head_back", (BODY_X, -4.0, 11.2), 150, 15, 8.0))
    if "parts" in out_prefix:
        views = views[3:]
    for view, tgt, yaw, pitch, dist in views:
        aim(cam, tgt, yaw, pitch, dist)
        render_to(out_prefix + "_" + view + ".png")
    bpy.data.objects.remove(cam)
    me.color_attributes.remove(me.color_attributes["bones"])
    sc.render.engine = keep


def stage_rig():
    global BODY_X
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=blend_path("low"))
    with open(os.path.join(WORK, "prep.json")) as f:
        prep = json.load(f)
    BODY_X = prep["withers"][0]
    low = bpy.data.objects[NAME]
    hi = load_hi()
    hco = coords(hi.data)
    J = leg_joints(hco, prep["hooves"], BODY_X)
    npts = neck_line(prep, BODY_X)
    cls_mid = neck_mid_line(hco, prep, BODY_X)
    m = hi.data
    bpy.data.objects.remove(hi)
    bpy.data.meshes.remove(m)
    lco = coords(low.data)
    hk, HX, ears, ear_k, jaw = head_parts(lco, edges(low.data), prep, BODY_X)
    cls = {"head_k": hk, "ear_l": ear_k["l"], "ear_r": ear_k["r"], "jaw": jaw, "neck_mid": cls_mid}
    for k_, v_ in J.items():
        log("  %s: knee %s, fetlock %s, top %s" % (k_, np.round(v_["knee"], 2).tolist(), np.round(v_["fet"], 2).tolist(),
                                                   np.round(v_["top"], 2).tolist()))
    log("  neck line %s .. %s; head middle x %.2f; ears %s; %d vertices on the jaw" % (
        np.round(npts[0], 2).tolist(), np.round(npts[-1], 2).tolist(), HX,
        {s_: (np.round(a_, 2).tolist(), np.round(b_, 2).tolist()) for s_, (a_, b_) in ears.items()}, int((jaw > 0.5).sum())))
    specs = bone_specs(J, npts, ears, np.array(prep["tail_line_new"]), prep, BODY_X, HX)
    rig = build_rig(specs)
    names = [s_[0] for s_ in specs if s_[4] and s_[0] != "root"]
    W = weigh(low, rig, names, cls, specs, prep)
    weight_colours(low, W, names, os.path.join(STILLS, "giraffe_weights"))
    parts = np.zeros((len(lco), 4))
    parts[:, 0] = hk
    parts[:, 1] = ear_k["l"]
    parts[:, 2] = ear_k["r"]
    parts[:, 3] = jaw
    pc = np.array([[0.35, 0.75, 0.4], [0.9, 0.15, 0.1], [0.15, 0.3, 0.95], [0.95, 0.85, 0.1]])
    rest = np.clip(1.0 - parts.max(1), 0.0, 1.0)
    Wp = np.concatenate([parts[:, :1] - parts[:, 1:].sum(1, keepdims=True), parts[:, 1:], rest[:, None]], 1).clip(0, 1)
    weight_colours(low, Wp, ["head", "ear_l", "ear_r", "jaw", "rest"], os.path.join(STILLS, "giraffe_parts"),
                   colours=np.concatenate([pc, [[0.6, 0.6, 0.6]]]))
    info = {"bones": [s_[0] for s_ in specs], "deform": [s_[0] for s_ in specs if s_[4]], "legs": J,
            "neck_line": npts.tolist(), "head_x": HX, "ears": {s_: [a_.tolist(), b_.tolist()] for s_, (a_, b_) in ears.items()}}
    with open(os.path.join(WORK, "rig.json"), "w") as f:
        json.dump(info, f, indent=1, default=float)
    rig.data.pose_position = "REST"
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "rm_anim_giraffe.blend"))
    log("rig done in %.0f s: %d bones (%d deform)" % (time.time() - t0, len(specs), len(info["deform"])))


# ---------------------------------------------------------------------------------------------- stage: stills

def neck_model_length(prep):
    """The model's neck along its back, the withers to the head (prep's measure)."""
    tv = np.array(prep["neck_top"])
    return float(np.linalg.norm(np.diff(tv, axis=0), axis=1).sum())


def neck_k(rig, prep, span):
    """The factor on the neck bones' offsets that makes the neck's back `span` long: the stretch goes into the chain
    (its joints' line), the back follows it."""
    chain_len = sum(rig.data.bones[n_].length for n_ in NECK)
    return 1.0 + (span - neck_model_length(prep)) / chain_len


def set_neck_length(rig, k):
    """Each giraffe's own neck from the one model: every neck bone after the first, and the head, moved along its
    parent by (k - 1) of the parent's length - in Unity: localPosition *= k on neck_02 .. neck_08 and head (each one's
    localPosition is its parent bone, the chain being joined)."""
    for name in NECK[1:] + ["head"]:
        b = rig.data.bones[name]
        par = b.parent
        move = (par.tail_local - par.head_local) * (k - 1.0)
        rig.pose.bones[name].location = b.matrix_local.to_3x3().inverted() @ move


def pose_neck_down(rig):
    """목을 여물통까지 내림(다리): the neck from 75 degrees up to level from the withers, the head bowed to the trough."""
    chain(rig, NECK, [29, 23.5, 17, 11, 7, 5, 4.5, 4.5])   # fitted: its top against the floor line (NOTES)
    rot(rig, "head", 15)
    rot(rig, "ear_l", 0, 0, 10)
    rot(rig, "ear_r", 0, 0, 10)


NECK_KS = {}      # giraffe -> the factor on its neck bones' offsets (stage_stills fills it: neck_k)
NECK_DOWN = {0: [30, 24, 16.5, 11, 7, 5, 4.5, 4.5], 1: [29, 23.5, 17, 10, 6, 4.5, 4, 4.5]}   # fitted as the model's


def pose_neck_down_g0(rig):
    """기린 0(목 4.98 m): its neck bones drawn together, lowered to the trough."""
    set_neck_length(rig, NECK_KS[0])
    chain(rig, NECK, NECK_DOWN[0])
    rot(rig, "head", 15)
    rot(rig, "ear_l", 0, 0, 10)
    rot(rig, "ear_r", 0, 0, 10)


def pose_neck_down_g1(rig):
    """기린 1(목 6.04 m): its neck bones drawn apart, lowered to the trough."""
    set_neck_length(rig, NECK_KS[1])
    chain(rig, NECK, NECK_DOWN[1])
    rot(rig, "head", 15)
    rot(rig, "ear_l", 0, 0, 10)
    rot(rig, "ear_r", 0, 0, 10)


def pose_neck_half(rig):
    """목을 반쯤 내림(오르내리는 사이): half the trough's angles, the head level."""
    chain(rig, NECK, [14.5, 11.75, 8.5, 5.5, 3.5, 2.5, 2.25, 2.25])
    rot(rig, "head", 8)


def pose_neck_up(rig):
    """목을 듦(먹은 뒤 씹으며 서 있는 자세): the neck up as built, the head looking down at the yard, chewing."""
    chain(rig, NECK, [-2, -1, -1, 0, 0, 1, 2, 3])
    rot(rig, "head", 14)
    rot(rig, "jaw", 8, 0, 5)


def pose_chew(rig):
    """씹기: the jaw open and slid aside (the far end of a chew), the head a little down."""
    rot(rig, "head", 6)
    rot(rig, "jaw", 14, 0, 7)


def pose_ear_flick(rig):
    """귀 털기: both ears flicked up (the map flicks them +-35 degrees a second before the hay runs out)."""
    rot(rig, "ear_l", 0, 0, 35)
    rot(rig, "ear_r", 0, 0, 35)
    rot(rig, "head", -4)


def pose_ear_flick_down(rig):
    rot(rig, "ear_l", 0, 0, -35)
    rot(rig, "ear_r", 0, 0, -35)


def pose_step(rig):
    """한 걸음: the left fore and the right hind lifted and set forward, the other two planted; the neck swaying."""
    place_ik(rig, "ik_hand_l", move=(0.0, -0.55, 0.75), pitch=45)
    place_ik(rig, "ik_foot_r", move=(0.0, -0.45, 0.6), pitch=-12)
    chain(rig, NECK, [3, 2, 1, 1, 0, 0, 0, 0], [-2, -2, -2, -1, -1, 0, 0, 0])
    chain(rig, TAIL, [6, 4, 4, 4, 4], [0, 8, 10, 10, 10])


POSES = [("neck_down", pose_neck_down, "whole_side"), ("neck_down_top", pose_neck_down, "whole_top"),
         ("neck_down_withers", pose_neck_down, "withers"), ("neck_down_chest", pose_neck_down, "chest"),
         ("neck_down_g0", pose_neck_down_g0, "whole_side"), ("neck_down_g1", pose_neck_down_g1, "whole_side"),
         ("neck_half", pose_neck_half, "whole_side"), ("neck_up", pose_neck_up, "whole_q34"), ("chew", pose_chew, "head"), ("ear_flick", pose_ear_flick, "head_front"),
         ("ear_flick_down", pose_ear_flick_down, "head_front"), ("step", pose_step, "body")]
VIEWS = {   # (target, yaw, pitch, close distance); the game distance is GAME_DIST at the same angle
    "whole_side": ((0.0, -1.5, 6.0), 90, 3, 26.0),
    "whole_top": ((0.0, -2.0, 5.0), 120, 70, 26.0),
    "whole_q34": ((0.0, -1.0, 6.5), -45, 10, 28.0),
    "head": ((0.0, -4.4, 11.0), -60, 5, 6.5),
    "head_front": ((0.0, -4.0, 11.3), -10, 5, 7.0),
    "body": ((0.0, 0.0, 3.2), -50, 12, 16.0),
    "withers": ((0.0, -1.8, 6.2), 55, 35, 7.0),
    "chest": ((0.0, -2.8, 5.0), -60, 0, 7.0),
}
GAME_DIST = 32.0


def neck_top_check(rig, low, prep, span):
    """The lowered neck against the map's floor: its top's height every 0.5 m from the withers (the grey box's floor
    runs from the withers 6.2 m to the tip 5.6 m over NeckLength, straight)."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = low.evaluated_get(dg)
    me = ev.to_mesh()
    co = coords(me)
    ev.to_mesh_clear()
    W = np.array(prep["withers"])
    out = []
    for dist in np.arange(0.5, span + 0.01, 0.5):
        y = W[1] - dist
        m = (np.abs(co[:, 1] - y) < 0.12) & (np.abs(co[:, 0] - BODY_X) < 0.35) & (co[:, 2] > 3.5)
        if not m.any():
            continue
        top = co[m, 2].max()
        floor = WITHERS - (WITHERS - RUMP) * dist / span     # NeckTip stands at L2, as high as the rump
        w_ = co[(np.abs(co[:, 1] - y) < 0.12) & (np.abs(co[:, 2] - top) < 0.12), 0]
        out.append((round(dist, 1), round(float(top), 2), round(float(top - floor), 2), round(float(np.ptp(w_)), 2)))
    log("  lowered neck %.2f m (m from the withers, top z, above the grey box's floor, top width): %s" % (span, out))


def stage_stills():
    global BODY_X
    t0 = time.time()
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "rm_anim_giraffe.blend"))
    with open(os.path.join(WORK, "prep.json")) as f:
        prep = json.load(f)
    BODY_X = prep["withers"][0]
    rig = bpy.data.objects["Armature"]
    low = bpy.data.objects[NAME]
    rig.data.pose_position = "POSE"
    sc, cam = still_setup(800, 800, 50)
    floor_plane()
    which = [a_ for a_ in ARGS if a_ not in ("prep", "low", "rig", "stills", "export", "all")]
    for g in (0, 1):
        NECK_KS[g] = neck_k(rig, prep, NECK_SPANS[g])
    spans = {"neck_down": neck_model_length(prep), "neck_down_g0": NECK_SPANS[0], "neck_down_g1": NECK_SPANS[1]}
    log("  neck bones' offsets x %.3f (giraffe 0, %.2f m) and x %.3f (giraffe 1, %.2f m); the model's neck %.2f m"
        % (NECK_KS[0], NECK_SPANS[0], NECK_KS[1], NECK_SPANS[1], spans["neck_down"]))
    for name, fn, view in POSES:
        if which and name not in which and not any(w in name for w in which):
            continue
        tgt, yaw, pitch, dist = VIEWS[view]
        tgt = (BODY_X, tgt[1], tgt[2])
        for tag, d in (("close", dist), ("game", max(GAME_DIST, dist))):
            if tag == "game" and dist >= GAME_DIST - 6:
                continue
            aim(cam, tgt, yaw, pitch, d)
            parts = []
            for state in ("rest", "pose"):
                reset_pose(rig)
                if state == "pose":
                    fn(rig)
                    upd()
                    if name in spans and tag == "close":
                        neck_top_check(rig, low, prep, spans[name])
                p = os.path.join(WORK, "bend_%s_%s_%s.png" % (name, tag, state))
                render_to(p)
                parts.append(p)
            side_by_side(parts, os.path.join(STILLS, "giraffe_bend_%s_%s.png" % (name, tag)))
        log("  still %s" % name)
    if not which or "neck_lengths" in which:
        neck_lengths_still(rig, cam)
    if not which or "proportion" in which:
        proportion_still(prep, rig, low, cam)
    reset_pose(rig)
    rig.data.pose_position = "REST"
    log("stills done in %.0f s" % (time.time() - t0))


def neck_lengths_still(rig, cam):
    """기린 0 | 모델 | 기린 1, standing: one model, the neck bones' offsets scaled."""
    tgt, yaw, pitch, dist = VIEWS["whole_side"]
    aim(cam, (BODY_X, tgt[1], tgt[2] + 0.5), yaw, pitch, dist + 1.5)
    parts = []
    for tag, k in (("g0", NECK_KS[0]), ("model", 1.0), ("g1", NECK_KS[1])):
        reset_pose(rig)
        set_neck_length(rig, k)
        upd()
        p = os.path.join(WORK, "neck_lengths_%s.png" % tag)
        render_to(p)
        parts.append(p)
    side_by_side(parts, os.path.join(STILLS, "giraffe_bend_neck_lengths_side.png"))
    log("  still neck_lengths")


def grey_back(prep):
    """The grey box's back, the floor the pawns run on (the rump at the tier's edge, 5.6 m, up GirBack 4.4 m to the
    withers, 6.2 m; GirBackW 1.5 wide): a see-through plate on its top, for the proportion still."""
    W_ = np.array(prep["withers"])
    run = math.sqrt(BACK ** 2 - (WITHERS - RUMP) ** 2)
    a = np.array([BODY_X, W_[1], WITHERS + 0.06])
    b = np.array([BODY_X, W_[1] + run, RUMP + 0.06])
    half, th = 0.75, 0.3
    vs = []
    for e in (a, b):
        for dx in (-half, half):
            for dz in (0.0, -th):
                vs.append((e[0] + dx, e[1], e[2] + dz))
    faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    me = bpy.data.meshes.new("grey back")
    me.from_pydata(vs, [], faces)
    ob = bpy.data.objects.new("grey back", me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new("grey back")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.15, 0.45, 1.0, 1.0)
    bsdf.inputs["Alpha"].default_value = 0.55
    for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        try:
            setattr(mat, attr, val)
        except (AttributeError, TypeError):
            pass
    me.materials.append(mat)
    return ob


def proportion_still(prep, rig, low, cam):
    """원래 Tripo 비례 | 늘린 몸통, from the side, the grey box's back (blue) on both: the foal's back is 1.95 m, the
    floor 4.4 m."""
    orig = original_object()
    plate = grey_back(prep)
    floor = bpy.data.objects.get("floor")
    reset_pose(rig)
    upd()
    tgt, yaw, pitch, dist = VIEWS["whole_side"]
    aim(cam, (BODY_X, tgt[1] + 0.5, tgt[2] + 0.5), yaw, pitch, dist + 1.5)
    parts = []
    for ob, tag in ((orig, "tripo"), (low, "game")):
        show_only(ob, plate, *([floor] if floor else []))
        p = os.path.join(WORK, "proportion_%s.png" % tag)
        render_to(p)
        parts.append(p)
    side_by_side(parts, os.path.join(STILLS, "giraffe_bend_proportion_side.png"))
    show_only(*[o for o in bpy.context.scene.objects if o not in (orig, plate)])
    for ob in (orig, plate):
        m = ob.data
        bpy.data.objects.remove(ob)
        bpy.data.meshes.remove(m)
    log("  still proportion")



if __name__ == "__main__":
    stages = ARGS or ["all"]
    order = ["prep", "low", "rig", "stills", "export"]
    if "all" in stages:
        stages = order
    for st in order:
        if st in stages:
            globals()["stage_" + st]()
