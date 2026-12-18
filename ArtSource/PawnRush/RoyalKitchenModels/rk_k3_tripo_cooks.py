"""K3 the Tripo cooks (R1097 follow-up, rk-north, 2026-12-15): the user's four Tripo chess-piece cooks (rook, knight,
bishop, king - TripoCooks/<piece>/*.fbx, made from Docs/PawnRush/ConceptArt/RoyalKitchenAssets/TripoCooks/
RK_cook_<piece>_Apose.png; the queen was not made: "4명으로 해서 리깅 모델링까지 전부 완벽하게 구현해") lightened, rigged
and animated here, in place of rk_k3_cooks.py's placeholders.

    blender -b --factory-startup --python rk_k3_tripo_cooks.py -- prep      # meshes, textures, rigs -> TripoCooks/<piece>_rig.blend
    blender -b --factory-startup --python rk_k3_tripo_cooks.py -- roles     # role clips, props, FBX + Unity textures/materials
    blender -b --factory-startup --python rk_k3_tripo_cooks.py -- stills    # contact sheets of every role (stills/k3/tripo_*)
    blender -b --factory-startup --python rk_k3_tripo_cooks.py -- materials # the textures and materials into Unity alone
    blender -b --factory-startup --python rk_k3_tripo_cooks.py -- albedo    # the armpits' baked shade lifted, then materials

prep, per piece: the Tripo mesh (about 30,000 triangles, 1 m tall, facing -y) turned to face +y and scaled to the
builder's 9.3 m (hat top), decimated to about TRIS triangles on fresh UVs; every 4096 map of the original baked onto it
(albedo, metallic in R with smoothness = 1 - roughness in A, normal: 2048, the metal/gloss map 1024); a humanoid armature
fitted to the mesh (the four share one body: the joints are measured from each mesh's slices, not typed in) and
automatic (bone heat) weights, the head and hat rigid; then clean_albedo lifts the baked shade under the arms.

roles: the kitchen's eleven cooks are seven roles (rk_k3_cook_roles.py: what each holds, where, and on which device's
clock; the saucier, a queen in the design, is a knight). Each role is one FBX - its piece's mesh and rig (the weights
cleaned per role build: clean_weights), the props it holds parented to hand bones, its stand, and one clip - under
Resources/RoyalKitchen/Models/K3/K3_cook_<role>.fbx. The clips are not free loops: Unity samples each at a time read
from the kitchen's device clock (RoyalKitchenDressing.Cooks.cs, ObstacleClock), so the chopper's cleaver comes down
on his knife's strokes, the pump cook hauls as the handle rises, the board cook watches his board's trip. The feet
stay where the dressing stands them.
"""
import glob, math, os, re, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_k3_cook_roles as cr   # noqa: E402
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
SRC = os.path.join(HERE, "TripoCooks")
STILLS = os.path.join(HERE, "stills", "k3")

H = 9.3            # the builder's hat top (rk_k3_cooks.py)
# 12-15 (the user: "기물 색 이음매 ... 자연스럽지 않아"): 5,000 tris with the Tripo UVs smeared the colours where the
# decimation pulled triangles across UV seams (the crown's gold, the sleeves' white). Now 8,000 tris on fresh UVs, every
# map baked from the 30,000-triangle original (selected to active), so no triangle spans two islands. 11 cooks with their
# props and stands: 97,301 triangles (the placeholders' were 96,576).
TRIS = 8000
TEX = 2048         # albedo, normal
TEX_MG = 1024      # metallic + smoothness
BAKE_SAMPLES = 4
FPS = 30
PIECES = ("rook", "knight", "bishop", "king")

# Unity humanoid names (Generic import; the names keep a humanoid mapping possible later)
SPINE = ["Hips", "Spine", "Chest", "Neck", "Head"]
ARM = ["Shoulder", "UpperArm", "LowerArm", "Hand"]
LEG = ["UpperLeg", "LowerLeg", "Foot", "Toes"]
SIDES = (("Left", -1.0), ("Right", 1.0))   # the model faces +y: its right hand is +x


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.fps = FPS
    return sc


def upd():
    bpy.context.view_layer.update()


def tris(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


# ------------------------------------------------------------------ prep: mesh

def activate(ob, *others):
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def load_piece(piece):
    """The Tripo original (about 30,000 tris, its own UVs and 4096 maps), turned and scaled: the bake's source."""
    fbx = glob.glob(os.path.join(SRC, piece, "*.fbx"))[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    new = [o for o in bpy.data.objects if o not in before]
    ob = next(o for o in new if o.type == "MESH")
    for o in new:
        if o is not ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    # Tripo: 1 m tall, feet at 0, facing -y -> face +y, 9.3 m
    ob.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(H, 4) @ ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    ob.name = ob.data.name = "K3 Tripo hi " + piece
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob, fbx


def make_low(hi, piece):
    """The cook's mesh: the original decimated to TRIS, smooth, on fresh smart-projected UVs."""
    me = hi.data.copy()
    low = bpy.data.objects.new("K3 Tripo cook " + piece, me)
    me.name = low.name
    bpy.context.scene.collection.objects.link(low)
    activate(low)
    before = tris(me)
    # one shell (Tripo splits its vertices at its UV seams): the decimation and the weights then run across them
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=.0004 * H)
    bpy.ops.object.mode_set(mode="OBJECT")
    d = low.modifiers.new("lighten", "DECIMATE")
    d.ratio = TRIS / before
    d.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=d.name)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.004, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in me.polygons:
        p.use_smooth = True
    low.data.materials.clear()
    print("[tripo cooks] %s: %d -> %d tris, fresh UVs" % (piece, before, tris(me)))
    return low


def maps(fbx):
    fbm = os.path.splitext(fbx)[0] + ".fbm"
    out = {}
    for key in ("basecolor", "normal", "roughness", "metallic"):
        f = glob.glob(os.path.join(fbm, "*_%s.jpg" % key))[0]
        img = bpy.data.images.load(f)
        img.colorspace_settings.name = "sRGB" if key == "basecolor" else "Non-Color"
        out[key] = img
    return out


def pixels(img, size):
    im = img.copy()
    im.scale(size, size)
    a = np.empty(size * size * 4, dtype=np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(size, size, 4)


def save_png(arr, path, colorspace):
    s = arr.shape[0]
    im = bpy.data.images.new(os.path.basename(path), s, s, alpha=True)
    im.colorspace_settings.name = colorspace
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def wire(ob, name, imgs):
    """A Principled material on `ob` from images {basecolor, metallic, roughness, normal}; returns (material, nodes)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    tex = {}
    for key, socket in (("basecolor", "Base Color"), ("roughness", "Roughness"), ("metallic", "Metallic")):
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


def bake_maps(hi, low, piece, m, out_dir):
    """Every map of the original onto the low mesh's fresh UVs (Cycles, selected to active): the albedo, metallic and
    roughness through an emission shader, the normal in tangent space with the original's normal map in it. Writes the
    Unity textures RK_Cook_<P>_{Albedo, MetalGloss (R metallic, A smoothness), Normal} and wires the low mesh with them
    (material "RK cook <piece>": the dressing puts RK_Cook_<Piece> on it)."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = BAKE_SAMPLES
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = .08
    bk.max_ray_distance = .5
    bk.margin = 16
    try:
        bk.margin_type = "EXTEND"
    except (TypeError, AttributeError):
        pass
    bk.use_clear = True
    _, hn = wire(hi, "hi " + piece, m)
    hnt = hi.data.materials[0].node_tree
    emit = hnt.nodes.new("ShaderNodeEmission")
    lmat = bpy.data.materials.new("bake target")
    lmat.use_nodes = True
    target = lmat.node_tree.nodes.new("ShaderNodeTexImage")
    lmat.node_tree.nodes.active = target
    low.data.materials.clear()
    low.data.materials.append(lmat)
    baked = {}
    for key, size, cs in (("basecolor", TEX, "sRGB"), ("metallic", TEX_MG, "Non-Color"), ("roughness", TEX_MG, "Non-Color"),
                          ("normal", TEX, "Non-Color")):
        img = bpy.data.images.new("RK cook %s %s" % (piece, key), size, size, alpha=False)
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
        baked[key] = img
        print("[tripo cooks] %s: baked %s %d" % (piece, key, size), flush=True)
    name = "RK_Cook_" + piece.capitalize()

    def px(img):
        a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        return a.reshape(img.size[1], img.size[0], 4)

    for key, kind in (("basecolor", "Albedo"), ("normal", "Normal")):
        img = baked[key]
        img.filepath_raw = os.path.join(out_dir, "%s_%s.png" % (name, kind))
        img.file_format = "PNG"
        img.save()
    mg = np.zeros((TEX_MG, TEX_MG, 4), dtype=np.float32)
    mg[..., 0] = px(baked["metallic"])[..., 0]
    mg[..., 3] = 1.0 - px(baked["roughness"])[..., 0]
    save_png(mg, os.path.join(out_dir, name + "_MetalGloss.png"), "Non-Color")
    for img in baked.values():
        img.pack()
    wire(low, "RK cook " + piece, baked)
    bpy.data.materials.remove(lmat)


# ------------------------------------------------------------------ prep: the rig fitted to the mesh

def measure(ob):
    """The joints (metres, facing +y) from the mesh's slices: the arm's centre line, the legs' centres, the body's depth."""
    v = np.array([tuple(p.co) for p in ob.data.vertices])
    x, y, z = v[:, 0], v[:, 1], v[:, 2]
    torso = (np.abs(x) < .1 * H) & (z > .3 * H) & (z < .5 * H)
    yc = float((y[torso].min() + y[torso].max()) / 2)
    # the arms (A-pose, both sides folded onto +x): the centre line z(x), y(x) between the armpit and the wrist
    ax, az, ay = np.abs(x), z, y
    band = (ax > .15 * H) & (az > .2 * H) & (az < .47 * H)
    xs, zs, ys = [], [], []
    for x0 in np.arange(.155, .31, .01) * H:
        s = band & (ax >= x0) & (ax < x0 + .01 * H)
        if s.sum() > 10:
            xs.append(x0 + .005 * H)
            zs.append((az[s].min() + az[s].max()) / 2)
            ys.append((ay[s].min() + ay[s].max()) / 2)
    b, a = np.polyfit(xs, zs, 1)
    arm_y = float(np.mean(ys))
    reach = float(ax[band].max())
    zline = lambda xx: float(a + b * xx)
    # the legs: below the crotch
    low = z < .1 * H
    lx = float(np.mean(np.abs(x[low])))
    ankle = (z > .05 * H) & (z < .09 * H)
    ly = float((y[ankle].min() + y[ankle].max()) / 2)
    toe_y = float(y[z < .03 * H].max())
    J = {
        "Hips": (0, yc, .165 * H), "Spine": (0, yc, .27 * H), "Chest": (0, yc, .38 * H), "Neck": (0, yc, .5 * H),
        "Head": (0, yc, .545 * H), "HeadTop": (0, yc, .95 * H),
        "Shoulder": (.04 * H, yc, .455 * H),
        "UpperArm": (.125 * H, arm_y, zline(.125 * H)), "LowerArm": (.215 * H, arm_y, zline(.215 * H)),
        "Hand": (.285 * H, arm_y, zline(.285 * H)), "HandTip": (reach - .01 * H, arm_y, zline(reach - .01 * H)),
        "UpperLeg": (lx, ly, .155 * H), "LowerLeg": (lx, ly + .004 * H, .088 * H), "Foot": (lx, ly, .035 * H),
        "Toes": (lx, toe_y - .03 * H, .012 * H), "ToeTip": (lx, toe_y, .012 * H),
    }
    print("[tripo cooks] joints: body y %.2f, arm slope %.2f, reach %.2f, legs x %.2f" % (yc, b, reach, lx))
    return {k: Vector(p) for k, p in J.items()}


def rig(ob, J):
    arm_d = bpy.data.armatures.new("cook rig")
    arm = bpy.data.objects.new("Rig", arm_d)
    bpy.context.scene.collection.objects.link(arm)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_d.edit_bones

    def bone(name, head, tail, parent=None, connect=False, roll_up=Vector((0, 1, 0))):
        b = eb.new(name)
        b.head, b.tail = head, tail
        b.align_roll(roll_up)
        if parent:
            b.parent = eb[parent]
            b.use_connect = connect
        return b

    fwd = Vector((0, 1, 0))
    up = Vector((0, 0, 1))
    bone("Hips", J["Hips"], J["Spine"], roll_up=fwd)
    bone("Spine", J["Spine"], J["Chest"], "Hips", True, fwd)
    bone("Chest", J["Chest"], J["Neck"], "Spine", True, fwd)
    bone("Neck", J["Neck"], J["Head"], "Chest", True, fwd)
    bone("Head", J["Head"], J["HeadTop"], "Neck", True, fwd)
    for side, s in SIDES:
        m = lambda p: Vector((p.x * s, p.y, p.z))
        bone(side + "Shoulder", m(J["Shoulder"]), m(J["UpperArm"]), "Chest", False, up)
        bone(side + "UpperArm", m(J["UpperArm"]), m(J["LowerArm"]), side + "Shoulder", True, up)
        bone(side + "LowerArm", m(J["LowerArm"]), m(J["Hand"]), side + "UpperArm", True, up)
        bone(side + "Hand", m(J["Hand"]), m(J["HandTip"]), side + "LowerArm", True, up)
        bone(side + "UpperLeg", m(J["UpperLeg"]), m(J["LowerLeg"]), "Hips", False, fwd)
        bone(side + "LowerLeg", m(J["LowerLeg"]), m(J["Foot"]), side + "UpperLeg", True, fwd)
        bone(side + "Foot", m(J["Foot"]), m(J["Toes"]), side + "LowerLeg", True, up)
        bone(side + "Toes", m(J["Toes"]), m(J["ToeTip"]), side + "Foot", True, up)
    bpy.ops.object.mode_set(mode="OBJECT")
    # automatic weights
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    # 12-15 (the user: the shoulders bunched): the bone heat leaves hard steps at the armpit and the elbow on these
    # round bodies; smoothed, at most four bones a vertex (Unity's skin), normalised
    smooth_weights(ob)
    fix_weights(ob, J)
    smooth_weights(ob, .35, 2)
    return arm


def smooth_weights(ob, factor=.5, repeat=4, limit=4):
    """Laplacian smoothing of every bone's weights along the mesh's edges, then at most `limit` bones a vertex,
    normalised (bpy's vertex_group_smooth wants a paint mode headless Blender has no context for)."""
    me = ob.data
    nv, ng = len(me.vertices), len(ob.vertex_groups)
    W = np.zeros((nv, ng))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    e = np.array([tuple(ed.vertices) for ed in me.edges])
    deg = np.bincount(e.ravel(), minlength=nv).astype(float)
    has = (deg > 0)[:, None]
    for _ in range(repeat):
        S = np.zeros_like(W)
        np.add.at(S, e[:, 0], W[e[:, 1]])
        np.add.at(S, e[:, 1], W[e[:, 0]])
        W = W + factor * (S / np.maximum(deg, 1)[:, None] - W) * has
    if ng > limit:
        np.put_along_axis(W, np.argsort(-W, axis=1)[:, limit:], 0.0, axis=1)
    W[W < .01] = 0.0
    W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    for j, g in enumerate(ob.vertex_groups):
        g.remove(list(range(nv)))
        for i in np.nonzero(W[:, j])[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")


def fix_weights(ob, J):
    """The head, its piece top and the hat ride the Head bone alone; a vertex the heat left bare takes its nearest bone."""
    me = ob.data
    groups = {g.name: g for g in ob.vertex_groups}
    head = groups["Head"]
    neck_z = J["Head"].z + .01 * H
    bare = 0
    for v in me.vertices:
        if v.co.z > neck_z and abs(v.co.x) < .2 * H:
            for g in v.groups:
                ob.vertex_groups[g.group].remove([v.index])
            head.add([v.index], 1.0, "REPLACE")
        elif sum(g.weight for g in v.groups) < 1e-3:
            bare += 1
    if bare:
        arm = ob.parent
        heads = {b.name: (b.head_local + b.tail_local) / 2 for b in arm.data.bones}
        for v in me.vertices:
            if sum(g.weight for g in v.groups) < 1e-3:
                n = min(heads, key=lambda k: (heads[k] - v.co).length)
                groups[n].add([v.index], 1.0, "REPLACE")
    print("[tripo cooks] weights: %d bare vertices given their nearest bone" % bare)


def smooth01(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


def parts(ob, arm, gap=.4):
    """Which skin is the body's and which an arm's (12-16): `gap` below the shoulder the mesh falls apart into the body
    and two arms (all four pieces); above it a vertex goes with the part it is nearer over the skin (the side of the
    chest runs down into the body, the sleeve's top down the arm), blended over .45 of skin. Returns the vertices
    (armature space), the edges, {"Left"/"Right": membership 0..1}, which lie below the cut, and the cut."""
    me = ob.data
    B = arm.data.bones
    M = arm.matrix_world.inverted() @ ob.matrix_world
    P = np.array([(M @ v.co)[:] for v in me.vertices])
    nv = len(P)
    E = np.array([e.vertices[:] for e in me.edges])
    S = smooth01
    sh_z = B["LeftUpperArm"].head_local.z
    cut = sh_z - gap
    # the parts below the cut: union-find over edges whose both ends are below it
    low = P[:, 2] < cut
    par = np.arange(nv)

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a
    for a, c in E:
        if low[a] and low[c]:
            ra, rc = find(a), find(c)
            if ra != rc:
                par[ra] = rc
    roots = np.array([find(i) for i in range(nv)])
    side = {}
    for r in set(roots[low].tolist()):
        idx = np.nonzero(roots == r)[0]
        cx = P[idx, 0].mean()
        side[r] = "Left" if cx < -1.0 else "Right" if cx > 1.0 else None
    import heapq
    nbr = [[] for _ in range(nv)]
    for a, c in E:
        L = float(np.linalg.norm(P[a] - P[c]))
        nbr[a].append((c, L))
        nbr[c].append((a, L))

    def spread(seeds):
        dist = np.full(nv, 1e9)
        heap = [(0.0, int(i)) for i in seeds]
        for _, i in heap:
            dist[i] = 0.0
        heapq.heapify(heap)
        while heap:
            d0, i = heapq.heappop(heap)
            if d0 > dist[i]:
                continue
            for j, L in nbr[i]:
                if d0 + L < dist[j]:
                    dist[j] = d0 + L
                    heapq.heappush(heap, (d0 + L, j))
        return dist
    seed = {k: [i for i in range(nv) if low[i] and side.get(roots[i]) == k] for k in ("Left", "Right")}
    seed["Body"] = [i for i in range(nv) if (low[i] and side.get(roots[i]) is None) or P[i, 2] > B["Head"].head_local.z]
    dist = {k: spread(v) for k, v in seed.items()}
    blend = .45
    mem = {"Left": np.zeros(nv), "Right": np.zeros(nv)}
    for k in ("Left", "Right"):
        mem[k] = S((dist["Body"] - dist[k]) / blend + .5)
        mem[k][low] = np.array([1.0 if side.get(roots[i]) == k else 0.0 for i in np.nonzero(low)[0]])
    return P, E, mem, low, cut


def clean_weights(ob, arm, gap=.4, reach=.22, passes=20):
    """12-16: which bone may move which skin, then the heat's weights smoothed again inside that. The Unity pictures
    showed fins: in the A pose the arms hang by the body, so the heat (and the smoothing after it) gave the waist's
    sides to the shoulder and upper arm, the collar to the head, the wrist to the upper arm - a hand on the hip pulled
    the coat out in a blade. `gap` below the shoulder the mesh falls apart into the body and two arms (all four
    pieces): the body's skin there takes no arm bone, an arm's no body bone; above it the side is told by how far out
    it is. Along an arm a bone reaches `reach` past its joint; the shoulder takes the body's skin only near the armpit,
    the head the collar only close in, the legs nothing above the coat's hem."""
    me = ob.data
    names = [g.name for g in ob.vertex_groups]
    col = {n: i for i, n in enumerate(names)}
    B = arm.data.bones
    P, E, mem, low, cut = parts(ob, arm, gap)
    nv, ng = len(P), len(names)
    S = smooth01
    sh_z = B["LeftUpperArm"].head_local.z
    body = 1.0 - mem["Left"] - mem["Right"]

    A = np.zeros((nv, ng))
    design = []
    for n in ("Hips", "Spine", "Chest", "Neck"):
        if n in col:
            A[:, col[n]] = body
    hz = B["Head"].head_local.z
    if "Head" in col:
        A[:, col["Head"]] = body * np.maximum(S((.65 - np.abs(P[:, 0])) / .2), S((P[:, 2] - hz) / .3))
    leg_top = B["LeftUpperLeg"].head_local.z
    for s in ("Left", "Right"):
        for n, top in (("UpperLeg", leg_top + .55), ("LowerLeg", B[s + "LowerLeg"].head_local.z + .4),
                       ("Foot", B[s + "Foot"].head_local.z + .4), ("Toes", B[s + "Foot"].head_local.z + .4)):
            if s + n in col:
                A[:, col[s + n]] = body * S((top - P[:, 2]) / .4)
        # along the arm: the nearest point on shoulder -> elbow -> wrist -> fingertip, as a length from the shoulder
        pts = [B[s + "UpperArm"].head_local, B[s + "LowerArm"].head_local, B[s + "Hand"].head_local, B[s + "Hand"].tail_local]
        pts = [np.array(p[:]) for p in pts]
        best_d = np.full(nv, 1e9)
        arc = np.zeros(nv)
        run = 0.0
        joints = []
        for a, c in zip(pts[:-1], pts[1:]):
            seg = c - a
            L = np.linalg.norm(seg)
            u = np.clip(((P - a) @ seg) / (L * L), 0.0, 1.0)
            q = a + u[:, None] * seg
            d = np.linalg.norm(P - q, axis=1)
            take = d < best_d
            best_d[take] = d[take]
            arc[take] = run + u[take] * L
            run += L
            joints.append(run)
        el, wr = joints[0], joints[1]
        m = mem[s]
        r = reach
        # wide: the heat's own spread along the arm is smooth; these only keep a bone off the far part of the arm
        A[:, col[s + "UpperArm"]] = m * S((wr - arc) / (2 * r))
        A[:, col[s + "LowerArm"]] = m * S((arc - .4 * el) / (2 * r))
        A[:, col[s + "Hand"]] = m * S((arc - el) / (2 * r))
        # the shoulder: the arm's root, and the body's skin around the armpit only
        A[:, col[s + "Shoulder"]] = np.maximum(m * S((.35 - arc) / .35),
                                               (1.0 - mem["Left"] - mem["Right"]) * S((P[:, 2] - (sh_z - .6)) / .4)
                                               * S((np.abs(P[:, 0]) - .2) / .3))
        # 12-16: past the shoulder the arm bends by the elbow and wrist over a set width, not by the heat's own (narrow)
        # blend - an elbow bent for a pan stretched a few rows of the sleeve 4x, the cuff's brown drawn out in streaks
        fore = wr - el
        we, ww = min(.3, .35 * fore), min(.15, .2 * fore)
        e = S((arc - el + we) / (2 * we))
        w = S((arc - wr - .05 + ww) / (2 * ww))     # a little into the mitten: the cuff's end stays with the forearm
        k = m * S((arc - .35 * el) / (.3 * el))     # the shoulder's root keeps the heat's own weights
        design.append((k, {s + "UpperArm": 1 - e, s + "LowerArm": e * (1 - w), s + "Hand": w}))
    W = np.zeros((nv, ng))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    for k, D in design:
        W *= (1 - k)[:, None]
        for n, d in D.items():
            W[:, col[n]] += k * d
    W *= A
    empty = W.sum(1) < 1e-6
    W[empty] = A[empty]
    W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    deg = np.bincount(E.ravel(), minlength=nv).astype(float)
    for _ in range(passes):
        Sm = np.zeros_like(W)
        np.add.at(Sm, E[:, 0], W[E[:, 1]])
        np.add.at(Sm, E[:, 1], W[E[:, 0]])
        W = W + .5 * (Sm / np.maximum(deg, 1)[:, None] - W)
        W *= A
        W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    np.put_along_axis(W, np.argsort(-W, axis=1)[:, 4:], 0.0, axis=1)
    W[W < .01] = 0.0
    W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    for j, g in enumerate(ob.vertex_groups):
        g.remove(list(range(nv)))
        for i in np.nonzero(W[:, j])[0]:
            g.add([int(i)], float(W[i, j]), "REPLACE")
    print("[tripo cooks] clean weights: body / left arm / right arm below z %.2f: %d / %d / %d vertices"
          % (cut, int((low & (body > .5)).sum()), int((low & (mem["Left"] > .5)).sum()), int((low & (mem["Right"] > .5)).sum())))


def clean_albedo(which=None):
    """12-16 (the user: "기물 색 이음매 ... 자연스럽지 않아"): the bake carried the original's shade where an arm meets the
    body - Tripo paints that crevice dark brown - and an arm lifted off the body showed it as a dark, torn-looking patch
    under the shoulder (Unity pictures). Where an arm's inside and the body's side lie close in the rest pose, below the
    shoulder, texels darker than that part's own coat nearby are lifted to it. Reads <name>_Albedo_raw.png (the bake;
    taken from the albedo the first time), writes <name>_Albedo.png."""
    import shutil
    from mathutils.kdtree import KDTree
    tex_dir = os.path.join(SRC, "unity_textures")
    for piece in PIECES:
        if which and piece not in which:
            continue
        arm, body = open_rig(piece)
        name = "RK_Cook_" + piece.capitalize()
        raw = os.path.join(tex_dir, name + "_Albedo_raw.png")
        out = os.path.join(tex_dir, name + "_Albedo.png")
        if not os.path.exists(raw):
            shutil.copyfile(out, raw)
        img = bpy.data.images.load(raw)
        Wd, Ht = img.size
        px = np.empty(Wd * Ht * 4, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(Ht, Wd, 4)
        bpy.data.images.remove(img)
        P, E, mem, low, cut = parts(body, arm)
        sh_z = arm.data.bones["LeftUpperArm"].head_local.z
        nv = len(P)
        part = np.where(mem["Left"] > .5, 1, np.where(mem["Right"] > .5, 2, 0))
        d = np.full(nv, 9.0)
        for k in (0, 1, 2):
            others = np.nonzero(part != k)[0] if k == 0 else np.nonzero(part == 0)[0]
            kd = KDTree(len(others))
            for j, i in enumerate(others):
                kd.insert(P[i], j)
            kd.balance()
            for i in np.nonzero(part == k)[0]:
                d[i] = kd.find(P[i])[2]
        risk = smooth01((.45 - d) / .3) * smooth01((sh_z - .1 - P[:, 2]) / .25)
        me = body.data
        me.calc_loop_triangles()
        uv = me.uv_layers.active.data
        # each part's coat near the armpit: the median of the texels under its vertices a little way off
        near = (d > .5) & (d < 1.1) & (P[:, 2] > cut - 1.2) & (P[:, 2] < sh_z)
        vuv = np.zeros((nv, 2))
        for lp in me.loops:
            vuv[lp.vertex_index] = uv[lp.index].uv[:]
        def texel(i):
            x = min(Wd - 1, max(0, int(vuv[i, 0] * Wd)))
            y = min(Ht - 1, max(0, int(vuv[i, 1] * Ht)))
            return px[y, x, :3]
        target = {}
        for k in (0, 1, 2):
            idx = np.nonzero(near & (part == k))[0]
            target[k] = np.median(np.array([texel(i) for i in idx]), axis=0) if len(idx) else np.array([.8, .7, .55])
        kbuf = np.zeros((Ht, Wd), np.float32)
        tbuf = np.zeros((Ht, Wd, 3), np.float32)
        for tri in me.loop_triangles:
            vs = tri.vertices[:]
            rk = risk[list(vs)]
            if rk.max() < .02:
                continue
            q = np.array([uv[li].uv[:] for li in tri.loops]) * (Wd, Ht)
            x0, y0 = np.floor(q.min(0)).astype(int) - 1
            x1, y1 = np.ceil(q.max(0)).astype(int) + 1
            x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, Wd - 1), min(y1, Ht - 1)
            if x1 < x0 or y1 < y0:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            T = np.array([[q[0, 0] - q[2, 0], q[1, 0] - q[2, 0]], [q[0, 1] - q[2, 1], q[1, 1] - q[2, 1]]])
            if abs(np.linalg.det(T)) < 1e-9:
                continue
            Ti = np.linalg.inv(T)
            l0 = Ti[0, 0] * (gx - q[2, 0]) + Ti[0, 1] * (gy - q[2, 1])
            l1 = Ti[1, 0] * (gx - q[2, 0]) + Ti[1, 1] * (gy - q[2, 1])
            l2 = 1 - l0 - l1
            inside = (l0 > -.08) & (l1 > -.08) & (l2 > -.08)
            if not inside.any():
                continue
            r = np.clip(l0 * rk[0] + l1 * rk[1] + l2 * rk[2], 0, 1)
            tc = (l0[..., None] * target[part[vs[0]]] + l1[..., None] * target[part[vs[1]]]
                  + l2[..., None] * target[part[vs[2]]])
            ys, xs = np.nonzero(inside)
            Y, X = ys + y0, xs + x0
            better = r[ys, xs] > kbuf[Y, X]
            kbuf[Y[better], X[better]] = r[ys, xs][better]
            tbuf[Y[better], X[better]] = tc[ys, xs][better]
        rgb = px[..., :3]
        lum = rgb @ np.array([.3, .59, .11], np.float32)
        lum_t = np.maximum(tbuf @ np.array([.3, .59, .11], np.float32), 1e-3)
        k = kbuf * smooth01((1 - lum / lum_t - .1) / .3)
        # lifted to the coat, keeping a little of the texel's own grain
        lift = tbuf * (.85 + .15 * np.clip(lum / lum_t, 0, 1.4))[..., None]
        px[..., :3] = rgb + (lift - rgb) * k[..., None]
        save_png(px, out, "sRGB")
        print("[tripo cooks] %s albedo: %d texels under the arms lifted to the coat (coat %s / %s / %s)"
              % (piece, int((k > .05).sum()), *(tuple(round(float(c), 2) for c in target[j]) for j in (0, 1, 2))))


def prep(which=None):
    tex_dir = os.path.join(SRC, "unity_textures")
    os.makedirs(tex_dir, exist_ok=True)
    for piece in PIECES:
        if which and piece not in which:
            continue
        fresh()
        hi, fbx = load_piece(piece)
        ob = make_low(hi, piece)
        bake_maps(hi, ob, piece, maps(fbx), tex_dir)
        raw = os.path.join(tex_dir, "RK_Cook_%s_Albedo_raw.png" % piece.capitalize())
        if os.path.exists(raw):
            os.remove(raw)      # a fresh bake: clean_albedo takes it as the new raw
        hm = hi.data
        bpy.data.objects.remove(hi)
        bpy.data.meshes.remove(hm)
        J = measure(ob)
        arm = rig(ob, J)
        for b in arm.data.bones:
            if b.name in ("LeftUpperArm", "LeftLowerArm", "LeftHand", "Chest"):
                print("   %-13s head %s len %.2f" % (b.name, tuple(round(c, 2) for c in b.head_local), b.length))
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, piece + "_rig.blend"), compress=True)
    clean_albedo(which)


# ------------------------------------------------------------------ roles: posing (rk_k3_cook_roles.py: where, what, when)

GRIP = .45   # the fist's middle, along the hand bone
SHRUG = .33  # how far the shoulder bone turns with the upper arm


def reset(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
        pb.scale = Vector((1, 1, 1))


def turn(arm, name, q):
    """Turn bone `name` by q, a rotation in the armature's space about the bone's head."""
    pb = arm.pose.bones[name]
    upd()
    R = pb.matrix.to_quaternion()
    B = pb.rotation_quaternion.copy()
    R0 = R @ B.inverted()
    pb.rotation_quaternion = R0.inverted() @ q @ R0 @ B


def aim(arm, name, d):
    pb = arm.pose.bones[name]
    upd()
    y = (pb.matrix.to_3x3() @ Vector((0, 1, 0))).normalized()
    turn(arm, name, y.rotation_difference(d.normalized()))


def aim_frame(arm, name, d, b):
    """Bone `name` along d, its z (the back of a hand) toward b."""
    pb = arm.pose.bones[name]
    upd()
    Rm = pb.matrix.to_3x3().normalized()
    T = cr.frame(Vector(), d, b).to_3x3()
    turn(arm, name, (T @ Rm.inverted()).to_quaternion())


def euler_q(pitch, yaw, roll):
    """pitch > 0 leans forward (+y), yaw > 0 turns to the cook's left, roll > 0 tips to his right (degrees)."""
    return (Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((1, 0, 0), -math.radians(pitch))
            @ Quaternion((0, 1, 0), math.radians(roll)))


def two_bone(S, T, L1, L2, pole):
    d = T - S
    dist = min(max(d.length, abs(L1 - L2) + 1e-3), (L1 + L2) * .995)
    dn = d.normalized()
    c = (L1 * L1 + dist * dist - L2 * L2) / (2 * L1 * dist)
    c = max(-1.0, min(1.0, c))
    perp = pole - dn * pole.dot(dn)
    perp = perp.normalized() if perp.length > 1e-5 else Vector((0, 0, -1))
    E = S + dn * (L1 * c) + perp * (L1 * math.sqrt(max(0.0, 1 - c * c)))
    return E, S + dn * dist


def fist_frame(arm, side):
    """The fist's frame (armature space): the hand bone's axes at its middle."""
    pb = arm.pose.bones[side + "Hand"]
    M = pb.matrix.normalized()
    F = M.copy()
    F.translation = pb.head + M.col[1].xyz.normalized() * (pb.length * GRIP)
    return F


def plant_feet(arm):
    """Legs to the feet's rest places after the hips moved (knees forward), the feet as they stood."""
    upd()
    for side, s in SIDES:
        ul, ll = arm.pose.bones[side + "UpperLeg"], arm.pose.bones[side + "LowerLeg"]
        foot = arm.data.bones[side + "Foot"]
        S = ul.head.copy()
        E, W = two_bone(S, foot.head_local.copy(), ul.bone.length, ll.bone.length, Vector((0, 1, 0)))
        aim(arm, side + "UpperLeg", E - S)
        aim(arm, side + "LowerLeg", W - E)
        ml = foot.matrix_local
        aim_frame(arm, side + "Foot", ml.col[1].xyz, ml.col[2].xyz)
    upd()


def reach_arm(arm, side, g, d, b, pole, report):
    """The fist on g, the hand along d with its back toward b; the elbow toward pole (default out, back and down)."""
    upd()
    up_b, lo_b, hb = (arm.data.bones[side + n] for n in ("UpperArm", "LowerArm", "Hand"))
    S = arm.pose.bones[side + "UpperArm"].head.copy()
    d = Vector(d).normalized()
    W = Vector(g) - d * (hb.length * GRIP)
    s = 1.0 if side == "Right" else -1.0
    pole_v = Vector(pole) if pole is not None else Vector((s, -.35, -.45))
    E, Wr = two_bone(S, W, up_b.length, lo_b.length, pole_v)
    # 12-16: the shoulder goes a third of the way with the upper arm (a raised or reaching arm lifts and brings it
    # forward); without it the sleeve's top, on the shoulder bone, tore when the arm went up to the rope
    upd()
    y = (arm.pose.bones[side + "UpperArm"].matrix.to_3x3() @ Vector((0, 1, 0))).normalized()
    turn(arm, side + "Shoulder", Quaternion().slerp(y.rotation_difference((E - S).normalized()), SHRUG))
    upd()
    S = arm.pose.bones[side + "UpperArm"].head.copy()
    E, Wr = two_bone(S, W, up_b.length, lo_b.length, pole_v)
    aim(arm, side + "UpperArm", E - S)
    aim(arm, side + "LowerArm", Wr - E)
    aim_frame(arm, side + "Hand", d, b)
    # 12-16: the forearm takes half the hand's roll (a wrist only bends; the forearm turns) - all of it at the wrist
    # wrung the cuff (Unity pictures)
    upd()
    q = arm.pose.bones[side + "Hand"].rotation_quaternion.copy()
    if q.w < 0:
        q.negate()
    th = 2 * math.atan2(q.y, q.w)
    lo = arm.pose.bones[side + "LowerArm"]
    lo.rotation_quaternion = lo.rotation_quaternion @ Quaternion((0, 1, 0), th * .5)
    aim_frame(arm, side + "Hand", d, b)
    if report is not None:
        report[side] = max(report.get(side, 0.0), (W - Wr).length)


def apply_pose(arm, P, held, report=None):
    """P: a pose from rk_k3_cook_roles (its text); held: {hand letter: prop name}. Returns the props' actual frames."""
    reset(arm)
    hx = P.get("hips")
    if hx:
        dx, dy, dz, hp, hy, hr = hx
        pb = arm.pose.bones["Hips"]
        pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector((dx, dy, dz))
        upd()
        turn(arm, "Hips", euler_q(hp, hy, hr))
    p, y, r = P.get("spine", (0, 0, 0))
    turn(arm, "Spine", euler_q(p * .4, y * .4, r * .4))
    turn(arm, "Chest", euler_q(p * .6, y * .6, r * .6))
    hp, hy, hr = P.get("head", (0, 0, 0))
    turn(arm, "Neck", euler_q(hp * .4, hy * .4, hr * .4))
    turn(arm, "Head", euler_q(hp * .6, hy * .6, hr * .6))
    if hx:
        plant_feet(arm)
    upd()
    props = P.get("props", {})
    actual = {}
    for letter, side in (("R", "Right"), ("L", "Left")):
        spec = None
        h = P.get(letter)
        if letter in props:
            G = props[letter] @ cr.grip_frame(held[letter])
            spec = (G.translation, G.col[1].xyz, G.col[2].xyz, P.get("pole" + letter))
        elif isinstance(h, tuple) and h[0] == "on":
            G = actual[h[1]] @ cr.grip_frame(held[h[1]], h[2])
            spec = (G.translation, G.col[1].xyz, G.col[2].xyz, P.get("pole" + letter))
        elif isinstance(h, dict):
            spec = (h["g"], h["d"], h["b"], h["pole"])
        if spec:
            reach_arm(arm, side, *spec, report)
        if letter in held:
            upd()
            actual[letter] = fist_frame(arm, side) @ cr.grip_frame(held[letter]).inverted()
    if "food" in P:
        upd()
        arm.pose.bones["Food"].matrix = P["food"]
    upd()
    return actual


# ------------------------------------------------------------------ roles: props, bake, export

def add_bone(arm, name, parent):
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    b = eb.new(name)
    b.head, b.tail = Vector((0, 0, 0)), Vector((0, .3, 0))
    b.align_roll(Vector((0, 0, 1)))
    b.parent = eb[parent]
    b.use_connect = False
    b.use_deform = False
    bpy.ops.object.mode_set(mode="OBJECT")


def parent_to_bone(ob, arm, bone, world):
    ob.parent = arm
    ob.parent_type = "BONE"
    ob.parent_bone = bone
    upd()
    ob.matrix_world = world


def piece_obj(name, bm_slots, col, salt):
    import rk_k3_common as k3
    bm, slots = bm_slots
    ob = k3.obj(name, bm, col, slots)
    activate(ob)
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    k3.uvs(ob, salt=salt)
    return ob


def bake(arm, role):
    piece, fn, length, held, static, hosts = cr.ROLES[role]
    act = bpy.data.actions.new(role)
    arm.animation_data_create()
    arm.animation_data.action = act
    n = int(round(length * FPS))
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, n
    prev = {}
    report = {}
    moved = {"Hips", "Food"}
    for f in range(n + 1):
        t = min(f / FPS, length - 1e-6) if f < n else 0.0   # the last frame is the first again (a seamless loop)
        r = {}
        apply_pose(arm, fn(t), held, r)
        for side, v in r.items():
            if v > report.get(side, (0.0, 0.0))[0]:
                report[side] = (v, t)
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q.negate()
                pb.rotation_quaternion = q
            prev[pb.name] = q
            pb.keyframe_insert("rotation_quaternion", frame=f)
            if pb.name in moved:
                pb.keyframe_insert("location", frame=f)
    for fc in fcurves(act):
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
    print("[tripo cooks] %s: %d frames; hands short of their holds by at most %s" %
          (role, n + 1, ", ".join("%s %.2f m at %.2f s" % (k, v[0], v[1]) for k, v in sorted(report.items())) or "-"))
    return act, report


def fcurves(act):
    try:
        return list(act.fcurves)
    except AttributeError:   # layered actions (Blender 4.4+)
        out = []
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    out.extend(cb.fcurves)
        return out


# 12-16: where the elbow bends, as a share of the shoulder -> elbow length prep measured. Prep put the elbow where the
# arm's slices narrow - the mouth of the puffed sleeve, the glove's cuff just inside it - so a bent arm swung the cuff
# out of the sleeve and showed the sleeve's inside (Tripo paints it in brown streaks). All four pieces' sleeves are
# fullest at about two thirds of that length (measured along the arm: cream to 0.8, the sleeve's mouth and cuff to
# 1.6, the mitten after): the arm now bends there, inside the cream sleeve, and mouth, cuff and mitten move as one.
ELBOW = .65


def elbow_in_sleeve(arm, f=ELBOW):
    activate(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for side in ("Left", "Right"):
        up, lo = eb[side + "UpperArm"], eb[side + "LowerArm"]
        e = up.head + (up.tail - up.head) * f
        up.tail = e
        lo.head = e
        for b in (up, lo):
            b.align_roll(Vector((0, 0, 1)))
    bpy.ops.object.mode_set(mode="OBJECT")


def open_rig(piece):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, piece + "_rig.blend"))
    bpy.context.scene.render.fps = FPS
    arm = bpy.data.objects["Rig"]
    body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("K3 Tripo cook"))
    elbow_in_sleeve(arm)
    clean_weights(body, arm)
    return arm, body


def build_role(role):
    piece, fn, length, held, static, hosts = cr.ROLES[role]
    arm, body = open_rig(piece)
    col = bpy.context.scene.collection
    if role in cr.FOOD:
        add_bone(arm, "Food", "LeftHand")
    reset(arm)
    upd()
    extra = []
    for letter, name in held.items():
        side = "Right" if letter == "R" else "Left"
        ob = piece_obj("K3 cook %s %s" % (role, name), cr.PROPS[name][0](), col, len(name))
        parent_to_bone(ob, arm, side + "Hand", fist_frame(arm, side) @ cr.grip_frame(name).inverted())
        extra.append(ob)
    if role in cr.FOOD:
        ob = piece_obj("K3 cook %s food" % role, cr.food_mesh(), col, 3)
        parent_to_bone(ob, arm, "Food", arm.pose.bones["Food"].matrix.copy())
        extra.append(ob)
    if static:
        extra.append(piece_obj("K3 cook %s stand" % role, static(), col, 5))
    _, report = bake(arm, role)
    body.name = "K3 cook " + role
    return arm, body, extra, report


def export_role(role, arm, body, extra):
    rel = "Assets/Resources/RoyalKitchen/Models/K3/K3_cook_%s.fbx" % role
    bpy.ops.object.select_all(action="DESELECT")
    for o in [arm, body] + extra:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, rel), use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
                             path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    meta = os.path.join(ROOT, rel + ".meta")
    if not os.path.exists(meta):
        tpl = open(os.path.join(ROOT, "ArtSource/Common/ModelImportTemplate.fbx.meta"), encoding="utf-8").read().split("\n")
        tpl[1] = "guid: " + unity_guid(rel)
        text = "\n".join(tpl)
        for a, b in (("importAnimation: 0", "importAnimation: 1"), ("animationType: 0", "animationType: 2"),
                     ("avatarSetup: 0", "avatarSetup: 1")):
            assert a in text, a
            text = text.replace(a, b)
        with open(meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    n = tris(body.data) + sum(tris(o.data) for o in extra)
    print("[tripo cooks] exported %s (%d tris, %d bones)" % (rel, n, len(arm.data.bones)))
    return n


def unity_guid(rel):
    import hashlib
    return hashlib.md5(("chessfight:" + rel).encode()).hexdigest()


# ------------------------------------------------------------------ roles: Unity textures and materials

TEX_REL = "Assets/Art/RoyalKitchen/Textures"
MAT_REL = "Assets/Resources/RoyalKitchen/Materials"
LIT_GUID = "933532a4fcc9baf4fa0491de14d08ed7"


def unity_materials():
    sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
    import rcy_unity_materials as ru
    import shutil
    ru.ROOT = ROOT
    for piece in PIECES:
        name = "RK_Cook_" + piece.capitalize()
        g = {}
        for kind, linear, normal in (("Albedo", False, False), ("MetalGloss", True, False), ("Normal", True, True)):
            rel = "%s/%s_%s.png" % (TEX_REL, name, kind)
            shutil.copyfile(os.path.join(SRC, "unity_textures", "%s_%s.png" % (name, kind)), os.path.join(ROOT, rel))
            meta = os.path.join(ROOT, rel + ".meta")
            size = TEX_MG if kind == "MetalGloss" else TEX     # the 12-15 bakes: 2048, the metal/gloss map 1024
            if os.path.exists(meta):
                text = open(meta, encoding="utf-8").read()
                g[kind] = text.split("\n")[1].split()[1]
                fixed = re.sub(r"(maxTextureSize: )\d+", r"\g<1>%d" % size, text)
                if fixed != text:
                    with open(meta, "w", encoding="utf-8", newline="\n") as f:
                        f.write(fixed)
                continue
            g[kind] = ru.guid(rel)
            text = ru.texture_meta(g[kind], normal, size)
            if linear and not normal:
                text = text.replace("sRGBTexture: 1", "sRGBTexture: 0")
            ru.write(rel + ".meta", text)
        envs = "".join([ru.tex_env("_BaseMap", g["Albedo"]), ru.tex_env("_BumpMap", g["Normal"]), ru.tex_env("_DetailAlbedoMap"),
                        ru.tex_env("_DetailMask"), ru.tex_env("_DetailNormalMap"), ru.tex_env("_EmissionMap"),
                        ru.tex_env("_MainTex", g["Albedo"]), ru.tex_env("_MetallicGlossMap", g["MetalGloss"]),
                        ru.tex_env("_OcclusionMap"), ru.tex_env("_ParallaxMap"), ru.tex_env("_SpecGlossMap")])
        floats = {"_AlphaClip": 0, "_Blend": 0, "_BlendModePreserveSpecular": 1, "_BumpScale": 1, "_Cull": 2, "_Cutoff": .5,
                  "_DstBlend": 0, "_DstBlendAlpha": 0, "_EnvironmentReflections": 1, "_GlossyReflections": 1, "_Metallic": 0,
                  "_OcclusionStrength": 1, "_QueueOffset": 0, "_ReceiveShadows": 1, "_Smoothness": 1,
                  "_SmoothnessTextureChannel": 0, "_SpecularHighlights": 1, "_SrcBlend": 1, "_SrcBlendAlpha": 1, "_Surface": 0,
                  "_WorkflowMode": 1, "_ZWrite": 1}
        mat = ("%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!21 &2100000\nMaterial:\n  serializedVersion: 8\n"
               "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n"
               "  m_PrefabAsset: {fileID: 0}\n  m_Name: %s\n  m_Shader: {fileID: 4800000, guid: %s, type: 3}\n  m_Parent: {fileID: 0}\n"
               "  m_ModifiedSerializedProperties: 0\n  m_ValidKeywords:\n  - _METALLICSPECGLOSSMAP\n  - _NORMALMAP\n"
               "  m_InvalidKeywords: []\n  m_LightmapFlags: 4\n  m_EnableInstancingVariants: 0\n  m_DoubleSidedGI: 0\n"
               "  m_CustomRenderQueue: -1\n  stringTagMap:\n    RenderType: Opaque\n  disabledShaderPasses:\n  - MOTIONVECTORS\n"
               "  m_LockedProperties: \n  m_SavedProperties:\n    serializedVersion: 3\n    m_TexEnvs:\n%s    m_Ints: []\n"
               "    m_Floats:\n%s    m_Colors:\n    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n    - _Color: {r: 1, g: 1, b: 1, a: 1}\n"
               "    - _EmissionColor: {r: 0, g: 0, b: 0, a: 1}\n    - _SpecColor: {r: 0.2, g: 0.2, b: 0.2, a: 1}\n"
               "  m_BuildTextureStacks: []\n  m_AllowLocking: 1\n"
               % (name, LIT_GUID, envs, "".join("    - %s: %g\n" % kv for kv in sorted(floats.items()))))
        rel = "%s/%s.mat" % (MAT_REL, name)
        ru.write(rel, mat)
        if not os.path.exists(os.path.join(ROOT, rel + ".meta")):
            ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n"
                                    "  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
                     % ru.guid(rel))
        print("[tripo cooks] material", rel)


def roles(which=None):
    total = 0
    for role in cr.ROLES:
        if which and role not in which:
            continue
        arm, body, extra, report = build_role(role)
        total += export_role(role, arm, body, extra) * len(cr.ROLES[role][5])
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, "role_%s.blend" % role), compress=True)
    if not which:
        unity_materials()
        print("[tripo cooks] all eleven cooks: %d tris" % total)


# ------------------------------------------------------------------ stills

def stills(which=None):
    """Per role a strip of its clip at 6 times, from the front-left (the cook's own colours under a sun)."""
    os.makedirs(STILLS, exist_ok=True)
    for role in cr.ROLES:
        if which and role not in which:
            continue
        bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, "role_%s.blend" % role))
        sc = bpy.context.scene
        arm = bpy.data.objects["Rig"]
        n = sc.frame_end
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        sc.collection.objects.link(cam)
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = 12.5
        yaw = math.radians(35)
        cam.location = (-math.sin(yaw) * 30, math.cos(yaw) * 30, 5.2)
        cam.rotation_euler = (math.radians(90), 0, math.radians(180) + yaw)
        sc.camera = cam
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy = 3.5
        sun.rotation_euler = (math.radians(45), 0, math.radians(200))
        sc.collection.objects.link(sun)
        w = bpy.data.worlds.new("w")
        sc.world = w
        w.use_nodes = True
        bg = next(nn for nn in w.node_tree.nodes if nn.type == "BACKGROUND")
        bg.inputs[0].default_value = (.75, .74, .72, 1)
        bg.inputs[1].default_value = .7
        try:
            sc.render.engine = "BLENDER_EEVEE_NEXT"
        except TypeError:
            sc.render.engine = "BLENDER_EEVEE"
        sc.render.resolution_x, sc.render.resolution_y = 420, 560
        frames = [int(round(n * i / 6)) for i in range(6)]
        paths = []
        for f in frames:
            sc.frame_set(f)
            pth = os.path.join(STILLS, "tripo_%s_%03d.png" % (role, f))
            sc.render.filepath = pth
            bpy.ops.render.render(write_still=True)
            paths.append(pth)
        strip(paths, os.path.join(STILLS, "tripo_%s.png" % role))
        for pth in paths:
            os.remove(pth)


def strip(paths, out):
    ims = []
    for p in paths:
        im = bpy.data.images.load(p)
        a = np.empty(im.size[0] * im.size[1] * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(im.size[1], im.size[0], 4))
    row = np.concatenate(ims, axis=1)
    save_png(np.ascontiguousarray(row), out, "sRGB") if row.shape[0] == row.shape[1] else _save_rect(row, out)


def _save_rect(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    pick = [a for a in args if a in cr.ROLES]
    if "prep" in args:
        prep([a for a in args if a in PIECES])
    if "roles" in args:
        roles(pick)
    if "stills" in args:
        stills(pick)
    if "albedo" in args:        # the armpits' baked shade lifted (prep does it after its bake)
        clean_albedo([a for a in args if a in PIECES])
    if "materials" in args or "albedo" in args:     # the Unity textures and materials alone (roles: only with all seven)
        unity_materials()
