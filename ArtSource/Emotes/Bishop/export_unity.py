# Exports one bishop emote preview scene (made by build_<name>.py) to what Unity plays:
#   <out_dir>/BishopEmote_<Name>.fbx  - the bishop (with eye, glint and cheek bones) and the DEVICES (chess table and
#                                       figure, hand bells, halo, shadow picture, check floor, sleeve things, candle
#                                       sticks, tactics book, clouds, rain...) with their transform animation
#   <out_dir>/BishopEmote_<Name>.txt  - what FBX cannot carry: when each renderer shows, its colour, how alpha / glow
#                                       change, which parts are flat light, the body's flash / soot colour, moving
#                                       polygons, where the dropped stand-in effects were, and reference hand positions
# The preview's stand-in effects (sparkles, strokes, falling notes, ash, sweat, candle flames, light beams, the bolt)
# are left out: Unity draws them again from the "fx" / "path" lines (BishopEmotePlayer.Cues).
# Copied from ../Queen/export_unity.py and changed for the bishop.
#
#   blender -b <dir>/bishop_basic_glide.blend --python export_unity.py -- <out_dir> <Glide|Taunt|Dance|Spill|Fury>
import bmesh, bpy, os, re, sys
from mathutils import Matrix, Vector

out_dir, NAME = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(out_dir, exist_ok=True)
scene = bpy.context.scene
scene.render.fps = 30          # the previews count 30 frames a second (FBX imports overwrite the scene's rate)
scene.render.fps_base = 1.0
HEAD = "mixamorig:Head"

if NAME == "Dance":            # opening + two rounds is all the game plays (the second round repeats)
    scene.frame_end = 16 + 34 + 2 * 144 + 1

STAGE = re.compile(r"^(Floor|HalfStepGuide|Target|clip_.*)(\.\d+)?$")
EFFECTS = {   # emote -> names (".001" stripped) that Unity redraws as effects
    "Glide": r"NoSuchEffect",
    "Taunt": r"(Flick|Flinch|HaloOn|Puff|RollArc|SetDown|Slip|TableGone|TableUp|Tok|Zap)\d+",
    "Dance": r"Appear[LR]|Clash\d+|ClashIn\d+|Flash.*|Ray\d+_\d+|Note.*|StepNote\d+|Shower\d+",
    "Spill": r"Excl.*|Fall\d+_\d+|Sweat[A-F](Rim|Shine)?|(Startle|HaloOff|HaloPop|Huu|HuuRim|CoinGone|SpinArc|Sweep|"
             r"Swish|Tok|Unroll)\d+|Ting\d+|TingStar(in)?|Twinkle\d+(in)?",
    "Fury": r"(BeadSmoke|BodyZap|CloudFlash|CloudGone|Flake|HaloCrackle|HaloPop|HaloShard|Light|Pisik|PisikDrop|"
            r"Relight|RainPuff|Shoo|Splash|Strike|StrikeIn|Tak|TipZap|TipZapIn|Ttadak|Flip|Beam|BeamCore|Bolt|BoltCore|"
            r"BoltEdge|BoltBranch|SighA|SighB)\d+|BeamBead\d+_\d+|CrossStar|GroundRing|StrikeRing|Candle\d+(Flame|FlameIn)|"
            r"Candle\d+Smoke\d+",
}[NAME]
PETALS = re.compile(r"^(Note.*|StepNote\d+|Shower\d+|Flake\d+)$")     # replayed along their whole path


def plain(n):
    return re.sub(r"\.\d+$", "", n)


def fcurves(owner):
    ad = getattr(owner, "animation_data", None)
    if not ad or not ad.action:
        return []
    out = []
    for layer in ad.action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                if ad.action_slot is not None and bag.slot_handle == ad.action_slot.handle:
                    out += [(bag, fc) for fc in bag.fcurves]
    return out


def srgb(c):
    return tuple((12.92 * v) if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055 for v in (max(0.0, x) for x in c[:3]))


def node(mat, kind):
    if not mat or not mat.use_nodes:
        return None
    return next((n for n in mat.node_tree.nodes if n.type == kind), None)


def mat_state(m):
    """(sRGB colour, emission strength, alpha) of a material on the current frame."""
    b = node(m, 'BSDF_PRINCIPLED')
    if b is None:
        return (0.8, 0.8, 0.8), 0.0, 1.0
    col = b.inputs["Base Color"].default_value
    glow = b.inputs["Emission Strength"].default_value
    flat = b.inputs["Specular IOR Level"].default_value == 0.0
    if glow > 0 and (flat or glow >= 0.9 or max(col[:3]) < 0.01):
        col = b.inputs["Emission Color"].default_value
    return srgb(col), glow, b.inputs["Alpha"].default_value


arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and not o.name.startswith("clip_"))
bishop = next(o for o in bpy.data.objects if o.type == 'MESH' and o.parent is arm)
bishop.name = "Bishop"


def remove(o):
    bpy.data.objects.remove(o, do_unlink=True)


def under_stage(o):
    while o is not None:
        if STAGE.match(o.name):
            return True
        o = o.parent
    return False


for o in [o for o in bpy.data.objects if o.type in ('CAMERA', 'LIGHT', 'FONT') or under_stage(o)]:
    remove(o)

frames = list(range(scene.frame_start, scene.frame_end + 1))
lines = ["frames\t%d" % len(frames)]


def run_list(indices):
    runs = []
    for i in indices:
        if runs and i == runs[-1][-1] + 1:
            runs[-1].append(i)
        else:
            runs.append([i])
    return runs


# ---------------------------------------------------------------- the stand-in effects: note where, then drop
effect_re = re.compile("^(?:%s)$" % EFFECTS)
dropped = [o for o in bpy.data.objects if o.type == 'MESH' and o is not bishop and effect_re.match(plain(o.name))]
seen = {o.name: {} for o in dropped}
for f in frames:
    scene.frame_set(f)
    for o in dropped:
        if not o.hide_render and max(abs(s) for s in o.matrix_world.to_scale()) > 0.02:
            mw = o.matrix_world
            d = o.dimensions
            nrm = (mw.to_3x3() @ Vector((0, 0, 1))).normalized()
            seen[o.name][f] = (mw.translation.copy(), max(d.x, d.y, d.z), nrm)
for o in dropped:
    s = seen[o.name]
    if not s:
        continue
    m = o.material_slots[0].material if o.material_slots else None
    keys = sorted(s)
    scene.frame_set(keys[len(keys) // 2])
    col = mat_state(m)[0] if m else (1.0, 1.0, 1.0)
    for r in run_list(keys):
        if PETALS.match(plain(o.name)):
            picks = r[::2]
            if picks[-1] != r[-1]:
                picks.append(r[-1])
            samples = ";".join("%.3f %.3f %.3f %.2f %.2f %.2f %.3f" % (*s[f][0], *s[f][2], s[f][1]) for f in picks)
            lines.append("path\t%s\t%d\t%d\t%.3f %.3f %.3f\t%s" % (plain(o.name), r[0], r[-1], *col, samples))
        else:
            a, mid, z = s[r[0]], s[r[len(r) // 2]], s[r[-1]]
            lines.append("fx\t%s\t%d\t%d\t%.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f\t%.3f %.3f %.3f\t%.3f %.3f %.3f" %
                         (plain(o.name), r[0], r[-1], *a[0], *mid[0], *z[0], a[1], mid[1], z[1], *col))
effect_count = len(dropped)
for o in dropped:
    remove(o)


# ---------------------------------------------------------------- vines: a growing curve becomes pieces that appear in turn
extra_vis = {}      # object name -> [visible per frame], for objects whose visibility the scene does not key itself


def make_vine_pieces(curve_obj, pieces=8):
    cu = curve_obj.data
    pts = [Vector(p.co[:3]) for p in cu.splines[0].points]
    radii = [p.radius for p in cu.splines[0].points]
    grown = []
    for f in frames:
        scene.frame_set(f)
        grown.append(cu.bevel_factor_end if not curve_obj.hide_render else 0.0)
    material = cu.materials[0]
    last = len(pts) - 1
    for j in range(pieces):
        i0, i1 = j * last // pieces, (j + 1) * last // pieces
        part = bpy.data.curves.new("%s_c%d" % (curve_obj.name, j), 'CURVE')
        part.dimensions = '3D'
        part.bevel_depth = cu.bevel_depth
        part.bevel_resolution = 1
        part.use_fill_caps = True
        sp = part.splines.new('POLY')
        sp.points.add(i1 - i0)
        for k, i in enumerate(range(i0, i1 + 1)):
            sp.points[k].co = (*pts[i], 1.0)
            sp.points[k].radius = radii[i]
        tmp = bpy.data.objects.new("tmp", part)
        scene.collection.objects.link(tmp)
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
        remove(tmp)
        me.materials.clear()
        me.materials.append(material)
        o = bpy.data.objects.new("%s_s%d" % (curve_obj.name, j), me)
        scene.collection.objects.link(o)
        extra_vis[o.name] = [g > i0 / float(last) + 0.002 for g in grown]


for o in [o for o in bpy.data.objects if o.type == 'CURVE']:
    make_vine_pieces(o)
    remove(o)

# ---------------------------------------------------------------- sample every mesh and material on every frame
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
mats = {m for o in meshes for m in (s.material for s in o.material_slots) if m}
moving = [o for o in meshes if o is not bishop and o.data.animation_data and o.data.animation_data.action]
vis = {o.name: [] for o in meshes}
world = {o.name: [] for o in meshes}
state = {m.name: [] for m in mats}
verts = {o.name: [] for o in moving}
tint, hands = [], []
corner_keys = {o.name: [(int(fc.data_path.split("[")[1].split("]")[0]), fc.array_index, fc)
                        for _, fc in fcurves(o.data) if fc.data_path.startswith("vertices[")] for o in moving}
hand_ids = []
for side in ("Left", "Right"):
    g = bishop.vertex_groups["mixamorig:%sHand" % side].index
    hand_ids.append([v.index for v in bishop.data.vertices if any(w.group == g and w.weight > 0.5 for w in v.groups)])
    print("HAND", side, len(hand_ids[-1]), "corners")
mix = node(bishop.data.materials[0], 'MIX') if bishop.data.materials else None
for i, f in enumerate(frames):
    scene.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        vis[o.name].append(extra_vis[o.name][i] if o.name in extra_vis else not o.hide_render)
        world[o.name].append(o.matrix_world.copy())
    for m in mats:
        state[m.name].append(mat_state(m))
    for o in moving:
        # read the keys themselves (asking Blender for the evaluated mesh of these crashes 5.2)
        co = [v.co.copy() for v in o.data.vertices]
        for k, axis, fc in corner_keys[o.name]:
            co[k][axis] = fc.evaluate(f)
        verts[o.name].append([o.matrix_world @ c for c in co])
    if mix is not None:
        tint.append((mix.inputs[0].default_value, srgb(mix.inputs[7].default_value)))
    if i % 5 == 0 and vis["Bishop"][i]:      # a hidden bishop is not posed by Blender
        ev = bishop.evaluated_get(dg)
        shape = ev.to_mesh()
        hands.append((f, [sum((ev.matrix_world @ shape.vertices[k].co for k in ids), Vector()) / len(ids)
                          for ids in hand_ids]))
        ev.to_mesh_clear()

# never shown: not exported
for o in [o for o in meshes if o is not bishop and not any(vis[o.name])]:
    meshes.remove(o)
    if o in moving:
        moving.remove(o)
    remove(o)


def is_flat(m):
    """Unlit light in Unity: emission-only materials, see-through ones and strongly glowing ones."""
    b = node(m, 'BSDF_PRINCIPLED')
    s = state[m.name]
    return (b.inputs["Specular IOR Level"].default_value == 0.0 or min(x[2] for x in s) < 0.98
            or max(x[1] for x in s) >= 0.9)


# ---------------------------------------------------------------- thin lit pieces need both sides in Unity
for o in meshes:
    if o is bishop or o in moving:
        continue
    if all(s.material is None or is_flat(s.material) for s in o.material_slots):
        continue
    bm = bmesh.new()
    bm.from_mesh(o.data)
    if any(e.is_boundary for e in bm.edges):
        dup = bmesh.ops.duplicate(bm, geom=list(bm.faces))
        bmesh.ops.reverse_faces(bm, faces=[g for g in dup["geom"] if isinstance(g, bmesh.types.BMFace)])
        o.data = o.data.copy()
        bm.to_mesh(o.data)
    bm.free()


# ---------------------------------------------------------------- join pieces that always move and show together
def relative(a, b, flags):
    """The fixed matrix carrying b's mesh into a's space on every frame they show, or None."""
    best = max((i for i in range(len(frames)) if flags[i]), key=lambda i: abs(world[a][i].determinant()))
    if abs(world[a][best].determinant()) < 1e-9:
        return None
    C = world[a][best].inverted() @ world[b][best]
    for i in range(len(frames)):
        if not flags[i]:
            continue
        want, got = world[b][i], world[a][i] @ C
        if any(abs(want[r][c] - got[r][c]) > 0.002 for r in range(3) for c in range(4)):
            return None
    return C


def join(leader, others):
    slots = []
    points, faces, face_mat, smooth = [], [], [], []
    for o, C in [(leader, Matrix.Identity(4))] + others:
        base = len(points)
        points += [C @ v.co for v in o.data.vertices]
        for p in o.data.polygons:
            m = o.material_slots[p.material_index].material if o.material_slots else None
            if m not in slots:
                slots.append(m)
            faces.append([base + v for v in p.vertices])
            face_mat.append(slots.index(m))
            smooth.append(p.use_smooth)
    me = bpy.data.meshes.new(leader.name + "_mesh")
    # loose double-sided copies share corners: from_pydata keeps both faces
    me.from_pydata([tuple(v) for v in points], [], faces)
    for m in slots:
        me.materials.append(m)
    for p, mi, sm in zip(me.polygons, face_mat, smooth):
        p.material_index = mi
        p.use_smooth = sm
    me.update()
    leader.data = me
    for o, _ in others:
        meshes.remove(o)
        remove(o)


groups = {}
for o in meshes:
    # the halo stays its own object: Unity finds it by name to light it (the dance's mirror chips ride on it)
    if o is bishop or o in moving or o.children or o.name.startswith("Halo_"):
        continue
    groups.setdefault((o.parent.name if o.parent else "", tuple(vis[o.name])), []).append(o)
for (_, flags), members in groups.items():
    while len(members) > 1:
        leader, rest, others, left = members[0], members[1:], [], []
        for o in rest:
            C = relative(leader.name, o.name, flags)
            if C is None:
                left.append(o)
            else:
                others.append((o, C))
        if others:
            join(leader, others)
        members = left

# ---------------------------------------------------------------- eye, glint and cheek bones (loose face pieces)
me = bishop.data
scene.frame_set(scene.frame_start)
pose_before = arm.data.pose_position
arm.data.pose_position = 'REST'
parent = list(range(len(me.vertices)))


def find(i):
    while parent[i] != i:
        parent[i] = parent[parent[i]]
        i = parent[i]
    return i


for e in me.edges:
    a, b = find(e.vertices[0]), find(e.vertices[1])
    if a != b:
        parent[a] = b
islands = {}
for i in range(len(me.vertices)):
    islands.setdefault(find(i), []).append(i)
sides = {}
for ids in islands.values():
    pts = [bishop.matrix_world @ me.vertices[i].co for i in ids]
    lo = Vector(tuple(min(p[k] for p in pts) for k in range(3)))
    hi = Vector(tuple(max(p[k] for p in pts) for k in range(3)))
    mid, size = (lo + hi) * 0.5, hi - lo
    if mid.y > -0.1:            # the face is on the -Y side
        continue
    if 0.85 < mid.z < 0.92 and size.z > 0.07:
        kind = "Eye"
    elif 0.85 < mid.z < 0.92 and size.z < 0.025:
        kind = "Star"           # the white glint dot
    elif 0.79 < mid.z < 0.86 and size.z < 0.06:
        kind = "Cheek"
    else:
        continue
    name = kind + ("L" if mid.x > 0 else "R")       # the bishop faces -Y: its left is +X
    sides.setdefault(name, []).extend(ids)
names = ("EyeL", "EyeR", "StarL", "StarR", "CheekL", "CheekR")
if sorted(sides) != sorted(names):
    raise SystemExit("face pieces not found: %s" % sorted(sides))

to_arm = arm.matrix_world.inverted()
centres = {}
for name, ids in sides.items():
    pts = [bishop.matrix_world @ me.vertices[i].co for i in ids]
    lo = Vector(tuple(min(p[k] for p in pts) for k in range(3)))
    hi = Vector(tuple(max(p[k] for p in pts) for k in range(3)))
    centres[name] = (lo + hi) * 0.5
    print("PART", name, len(ids), tuple(round(v, 3) for v in centres[name]))

bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
forward = (to_arm.to_3x3() @ Vector((0, -1, 0))).normalized()
length = 0.04 / arm.matrix_world.to_scale().x
for name in names:
    eb = arm.data.edit_bones.new(name)
    eb.head = to_arm @ centres[name]
    eb.tail = eb.head + forward * length
    eb.parent = arm.data.edit_bones["Eye" + name[-1] if name.startswith("Star") else HEAD]
    eb.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')
arm.data.pose_position = pose_before
for name, ids in sides.items():
    vg = bishop.vertex_groups.new(name=name)
    vg.add(ids, 1.0, 'REPLACE')
    for g in bishop.vertex_groups:
        if g.name.startswith("mixamorig:"):
            g.remove(ids)
for pb in arm.pose.bones:
    if pb.name in sides:
        pb.rotation_mode = 'QUATERNION'


# ---------------------------------------------------------------- what FBX cannot carry
def spans(flags):
    out, start = [], None
    for i, on in enumerate(flags + [False]):
        if on and start is None:
            start = i
        if not on and start is not None:
            out.append("%d-%d" % (start + 1, i))
            start = None
    return ",".join(out) or "-"


def track(values, digits=2):
    """Frame:value pairs, only where the curve changes direction or value."""
    keys = []
    for i, v in enumerate(values):
        r = round(v, digits)
        prev = round(values[i - 1], digits) if i else None
        nxt = round(values[i + 1], digits) if i + 1 < len(values) else None
        if i == 0 or i == len(values) - 1 or r != prev or r != nxt:
            keys.append("%d:%g" % (i + 1, r))
    return " ".join(keys)


def usual_colour(m, flags):
    count = {}
    for i, s in enumerate(state[m.name]):
        if flags[i]:
            k = tuple(round(v, 3) for v in s[0])
            count[k] = count.get(k, 0) + 1
    return max(count, key=count.get) if count else state[m.name][0][0]


for o in meshes:
    name = o.name
    flags = vis[name]
    if not all(flags):
        lines.append("vis\t%s\t%s" % (name, spans(flags)))
    if o is bishop or o in moving:
        continue
    any_flat = False
    for slot, ms in enumerate(o.material_slots):
        m = ms.material
        if m is None:
            continue
        s = state[m.name]
        shown = [i for i in range(len(s)) if flags[i]]
        glow = max(s[i][1] for i in shown)
        alpha = max(s[i][2] for i in shown)
        lines.append("mat\t%s\t%d\t%.3f %.3f %.3f\t%.2f\t%.2f" % (name, slot, *usual_colour(m, flags), glow, alpha))
        if not is_flat(m):
            continue
        any_flat = True
        lines.append("flat\t%s\t%d\t%s" % (name, slot, "add" if False else "alpha"))
        if max(s[i][2] for i in shown) - min(s[i][2] for i in shown) > 0.02:
            lines.append("alpha\t%s\t%d\t%s" % (name, slot, track([x[2] for x in s])))
        if max(s[i][1] for i in shown) - min(s[i][1] for i in shown) > 0.05:
            lines.append("glow\t%s\t%d\t%s" % (name, slot, track([x[1] for x in s], 1)))
    if any_flat:
        # flat light lying on the floor is drawn in the order of its height
        i = max((k for k in range(len(frames)) if flags[k]), key=lambda k: abs(world[name][k].determinant()))
        zs = [(world[name][i] @ v.co).z for v in o.data.vertices]
        if zs and max(zs) < 0.03:
            lines.append("layer\t%s\t%d" % (name, int(round(max(zs) * 2000)) - 100))

if tint and max(t[0] for t in tint) > 0.01:
    strong = max(tint, key=lambda t: t[0])
    lines.append("tint\t%.3f %.3f %.3f\t%s" % (*strong[1], track([t[0] for t in tint])))
    lines.append("tintc\t%s\t%s\t%s" % tuple(track([t[1][k] for t in tint], 3) for k in range(3)))

# meshes whose corners are keyed (keyed corners): written as moving polygons, left out of the FBX
for o in moving:
    flags = vis[o.name]
    by_slot = {}
    for p in o.data.polygons:
        by_slot.setdefault(p.material_index, []).append(",".join(map(str, p.vertices)))
    parts = []
    for slot in sorted(by_slot):
        col = usual_colour(o.material_slots[slot].material, flags)
        parts.append("%.3f %.3f %.3f\t%s" % (*col, ";".join(by_slot[slot])))
    lines.append("poly\t%s\t%s" % (o.name, "\t".join(parts)))
    last = None
    for i, f in enumerate(frames):
        if not flags[i]:
            continue
        pts = verts[o.name][i]
        if last is None or any((a - b).length > 0.002 for a, b in zip(pts, last)):
            lines.append("pframe\t%s\t%d\t%s" % (o.name, i + 1, " ".join("%.3f %.3f %.3f" % tuple(p) for p in pts)))
            last = pts
for o in list(moving):
    meshes.remove(o)
    remove(o)

for f, (l, r) in hands:
    lines.append("hand\t%d\t%.4f %.4f %.4f\t%.4f %.4f %.4f" % (f - scene.frame_start + 1, *l, *r))

# hide keys off: every object is exported shown, Unity hides by the lines above
for o in bpy.data.objects:
    for bag, fc in fcurves(o):
        if fc.data_path in ("hide_render", "hide_viewport"):
            bag.fcurves.remove(fc)
    o.hide_render = o.hide_viewport = False
    o.hide_set(False)

path = os.path.join(out_dir, "BishopEmote_%s" % NAME)
bpy.ops.export_scene.fbx(
    filepath=path + ".fbx", use_selection=False, object_types={'ARMATURE', 'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
    use_mesh_modifiers=True, add_leaf_bones=False, mesh_smooth_type='FACE',
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.02,
    path_mode='STRIP', embed_textures=False)
open(path + ".txt", "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("EXPORTED", path, "frames", len(frames), "meshes", len(meshes), "effects", effect_count,
      "fbx_kb", os.path.getsize(path + ".fbx") // 1024, "txt_kb", os.path.getsize(path + ".txt") // 1024)
