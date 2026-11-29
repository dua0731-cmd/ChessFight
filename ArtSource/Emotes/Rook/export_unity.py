# Exports one rook emote preview scene (Preview/<name>.blend, made by build_<name>.py) to what Unity plays:
#   <out_dir>/RookEmote_<Name>.fbx  - the rook (with eye and cheek bones) and the DEVICES (walls, cannons, bricks,
#                                     ropes, floor cells...) with their transform / shape-key animation
#   <out_dir>/RookEmote_<Name>.txt  - per renderer: colours, when it is visible, how its alpha / glow change; the
#                                     rook's tint and hiding; where the dropped stand-in effects were
# The preview's stand-in effects (dust, sparks, fireworks, confetti, smoke) are left out: Unity makes them again
# (RookEmotePlayer.Cues). Their places and frames are printed and written as "fx" lines.
#
#   blender -b Preview/rook_basic_slide.blend --python export_unity.py -- <out_dir> <Name>
import bpy, os, re, sys
from mathutils import Vector

out_dir, NAME = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(out_dir, exist_ok=True)
scene = bpy.context.scene
scene.render.fps = 30          # the previews count 30 frames a second (two older scene files were saved at 24)
HEAD = "mixamorig:Head"
EYE_STRIPES, CHEEK_STRIPES = {2, 3}, {4}       # the rook's stripe atlas: eye, glint / blush

STAGE = re.compile(r"^(Floor|HalfStepGuide|Target|NameTag.*|p(Aura|Core|Dust|Fire|Flake|Fw|FwIn|Poof|Steam|Tail))(\.\d+)?$")
EFFECTS = {   # emote -> base names (digits and suffixes stripped) that Unity redoes as effects
    "Slide": r"Dust.*",
    "Taunt": r".*Puff|Rise[LR]|SlamRing|GateSpark|TorchSpark|Knock|Pebble",
    "Dance": r"conf|flash_.*|fw.*|grit|puff_.*|ring_.*|rocket_.*|rtail_.*",
    "Crumble": r"Cloud.*|LandDust|Crumb|Burst.*|Shock|Snap|FlashRing|Ray|Star|Sigh",
    "Fury": r"aura|big_dust.*|big_muzzle.*|big_ring|big_shell_tail|clank_spark.*|dust|dustring|ember|flagfire|flake|"
            r"fusesmoke|fusespark|fw.*|msmoke|mring|muzzle.*|poof|scorch|shell.*_tail|snap_puff|spark_.*|splinter|"
            r"steam.*|twinkle",
}[NAME]


def base_name(n):
    return re.sub(r"[_\.\-]*\d+$", "", re.sub(r"\.\d+$", "", n))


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
    b = node(m, 'BSDF_PRINCIPLED')
    if b is None:
        e = node(m, 'EMISSION')
        col = e.inputs["Color"].default_value if e else (0.8, 0.8, 0.8, 1)
        return srgb(col), (e.inputs["Strength"].default_value if e else 0.0), 1.0
    col = b.inputs["Base Color"].default_value
    glow = b.inputs["Emission Strength"].default_value
    if glow > 0:
        col = b.inputs["Emission Color"].default_value
    return srgb(col), glow, b.inputs["Alpha"].default_value

arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
rook = next(o for o in bpy.data.objects if o.type == 'MESH' and o.parent is arm and o.name.startswith("Rook"))

for o in list(bpy.data.objects):
    if o.type in ('CAMERA', 'LIGHT', 'FONT') or STAGE.match(o.name):
        bpy.data.objects.remove(o, do_unlink=True)

frames = list(range(scene.frame_start, scene.frame_end + 1))
lines = ["frames\t%d" % len(frames)]

# ---------------------------------------------------------------- the stand-in effects: note where, then drop
effect_re = re.compile("^(?:%s)$" % EFFECTS)
dropped = [o for o in bpy.data.objects if o is not arm and o is not rook and effect_re.match(base_name(o.name))]
seen = {o.name: [] for o in dropped}
for f in frames:
    scene.frame_set(f)
    for o in dropped:
        if not o.hide_render and max(abs(s) for s in o.matrix_world.to_scale()) > 0.002:
            # world size: the object's own dimensions (its mesh times its scale)
            d = o.dimensions
            seen[o.name].append((f, o.matrix_world.translation.copy(), max(d.x, d.y, d.z)))
for o in dropped:
    s = seen[o.name]
    if not s:
        continue
    # one replayable piece per visible run (a pooled particle can be shown more than once)
    runs = [[s[0]]]
    for x in s[1:]:
        if x[0] == runs[-1][-1][0] + 1:
            runs[-1].append(x)
        else:
            runs.append([x])
    m = o.material_slots[0].material if o.type == 'MESH' and o.material_slots else None
    scene.frame_set(runs[0][len(runs[0]) // 2][0])
    col = mat_state(m)[0] if m else (1.0, 1.0, 1.0)
    for r in runs:
        a, m_, z = r[0], r[len(r) // 2], r[-1]
        lines.append("fx\t%s\t%d\t%d\t%.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f\t%.3f %.3f %.3f\t%.3f %.3f %.3f" %
                     (o.name, a[0], z[0], *a[1], *m_[1], *z[1], a[2], m_[2], z[2], *col))
for o in dropped:
    bpy.data.objects.remove(o, do_unlink=True)

# the pile's own eyes must not take the names of the eye bones
for o in bpy.data.objects:
    if o.type == 'MESH' and re.match(r"^(Eye|Cheek|Hand|Arm|Foot)[LR]", o.name):
        o.name = "Pile" + o.name

# ---------------------------------------------------------------- eye and cheek bones (stripe atlas UVs)
me = rook.data
uvl = me.uv_layers.active.data


def stripe_verts(stripes):
    out = set()
    for poly in me.polygons:
        got = {int(min(uvl[li].uv.x, 0.9999) * 8) for li in poly.loop_indices}
        if got <= stripes:
            out.update(poly.vertices)
    return out


sides = {}
for kind, stripes in (("Eye", EYE_STRIPES), ("Cheek", CHEEK_STRIPES)):
    ids = stripe_verts(stripes)
    if not ids:
        raise SystemExit("no %s vertices found" % kind)
    world = {i: rook.matrix_world @ me.vertices[i].co for i in ids}
    mid = sum(p.x for p in world.values()) / len(world)
    sides[kind + "L"] = [i for i, p in world.items() if p.x >= mid]      # the rook faces -Y: its left is +X
    sides[kind + "R"] = [i for i, p in world.items() if p.x < mid]

to_arm = arm.matrix_world.inverted()
centres = {}
for name, ids in sides.items():
    pts = [rook.matrix_world @ me.vertices[i].co for i in ids]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centres[name] = (lo + hi) * 0.5
    print("PART", name, len(ids), tuple(round(v, 3) for v in centres[name]))

# the armature stands at rest while the bones are added (rest positions = the mesh's own coordinates)
scene.frame_set(scene.frame_start)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
forward = (to_arm.to_3x3() @ Vector((0, -1, 0))).normalized()
length = 0.05 / arm.matrix_world.to_scale().x
for name, c in centres.items():
    eb = arm.data.edit_bones.new(name)
    eb.head = to_arm @ c
    eb.tail = eb.head + forward * length
    eb.parent = arm.data.edit_bones[HEAD]
    eb.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')
head_group = rook.vertex_groups.get(HEAD)
for name, ids in sides.items():
    vg = rook.vertex_groups.new(name=name)
    vg.add(ids, 1.0, 'REPLACE')
    for g in rook.vertex_groups:
        if g.name.startswith("mixamorig:"):
            g.remove(ids)
for pb in arm.pose.bones:
    if pb.name in sides:
        pb.rotation_mode = 'QUATERNION'

# ---------------------------------------------------------------- the pile wears the rook's own (team) material
SKIN_STRIPE = ((r"^(a|b|c|d|m)\d+$|^Sleeve|^PileArm", 0), (r"^PileHand|^PileFoot", 1), (r"^PileEye", 2),
               (r"^PileCheek", 4))
if NAME == "Crumble":
    uv_name = rook.data.uv_layers.active.name
    for o in bpy.data.objects:
        if o.type != 'MESH' or o is rook:
            continue
        stripe = next((s for rx, s in SKIN_STRIPE if re.match(rx, o.name)), None)
        if stripe is None:
            continue
        o.data = o.data.copy()
        uv = o.data.uv_layers.active or o.data.uv_layers.new(name=uv_name)
        for d in uv.data:
            d.uv = ((stripe + 0.5) / 8.0, 0.5)
        uv.name = uv_name
        lines.append("skin	%s" % o.name)

# ---------------------------------------------------------------- what FBX cannot carry: visibility, colours, fades
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
mats = {}
for o in meshes:
    for slot, s_ in enumerate(o.material_slots):
        mats[(o.name, slot)] = s_.material



vis = {o.name: [] for o in meshes}
state = {k: [] for k, m in mats.items() if m}
tint = []
mix = node(rook.data.materials[0], 'MIX') if rook.data.materials else None
for f in frames:
    scene.frame_set(f)
    for o in meshes:
        vis[o.name].append(not o.hide_render)
    for k in state:
        state[k].append(mat_state(mats[k]))
    if mix is not None:
        tint.append((mix.inputs[0].default_value, srgb(mix.inputs[7].default_value)))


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


for o in meshes:
    name = "Rook" if o is rook else o.name
    if not all(vis[o.name]):
        lines.append("vis\t%s\t%s" % (name, spans(vis[o.name])))
    if o is rook:
        continue
    for slot in range(len(o.material_slots)):
        k = (o.name, slot)
        if k not in state:
            continue
        s = state[k]
        # the colour it has when it shows best
        best = max(range(len(s)), key=lambda i: (vis[o.name][i], s[i][2], s[i][1]))
        col, glow, alpha = s[best]
        lines.append("mat\t%s\t%d\t%.3f %.3f %.3f\t%.2f\t%.2f" % (o.name, slot, *col, glow, alpha))
        shown = [i for i in range(len(s)) if vis[o.name][i]]
        if shown and max(s[i][2] for i in shown) - min(s[i][2] for i in shown) > 0.02:
            lines.append("alpha\t%s\t%d\t%s" % (o.name, slot, track([x[2] for x in s])))
        if shown and max(s[i][1] for i in shown) - min(s[i][1] for i in shown) > 0.05:
            lines.append("glow\t%s\t%d\t%s" % (o.name, slot, track([x[1] for x in s], 1)))
if tint and max(t[0] for t in tint) > 0.01:
    strong = max(tint, key=lambda t: t[0])
    lines.append("tint\t%.3f %.3f %.3f\t%s" % (*strong[1], track([t[0] for t in tint])))
    # several tints (red anger, then soot) need their colour per frame
    lines.append("tintcolor\t%s" % " ".join("%d:%.3f,%.3f,%.3f" % (i + 1, *t[1]) for i, t in enumerate(tint)
                                            if i == 0 or any(abs(a - b) > 0.01 for a, b in zip(t[1], tint[i - 1][1]))))

# meshes whose vertices are keyed: written out as moving polygons and left out of the FBX
for o in [o for o in meshes if o is not rook and o.data.animation_data and o.data.animation_data.action]:
    slot = o.material_slots[0].material if o.material_slots else None
    col = mat_state(slot)[0] if slot else (1.0, 1.0, 1.0)
    lines.append("poly	%s	%.3f %.3f %.3f	%s" % (o.name, *col, ";".join(",".join(map(str, p.vertices)) for p in o.data.polygons)))
    last = None
    for f in frames:
        if not vis[o.name][f - 1]:
            continue
        scene.frame_set(f)
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        if last is None or any((a - b).length > 0.002 for a, b in zip(pts, last)):
            lines.append("pframe	%s	%d	%s" % (o.name, f, " ".join("%.3f %.3f %.3f" % tuple(p) for p in pts)))
            last = pts
    bpy.data.objects.remove(o, do_unlink=True)

# hide keys off: every object is exported shown, Unity hides by the lines above
for o in bpy.data.objects:
    for bag, fc in fcurves(o):
        if fc.data_path in ("hide_render", "hide_viewport"):
            bag.fcurves.remove(fc)
    o.hide_render = o.hide_viewport = False
    o.hide_set(False)

rook.name = "Rook"
path = os.path.join(out_dir, "RookEmote_%s" % NAME)
bpy.ops.export_scene.fbx(
    filepath=path + ".fbx", use_selection=False, object_types={'ARMATURE', 'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
    use_mesh_modifiers=True, add_leaf_bones=False, mesh_smooth_type='FACE',
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.02,
    path_mode='STRIP', embed_textures=False)
open(path + ".txt", "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("EXPORTED", path, "frames", len(frames), "meshes", len(meshes), "dropped", len(dropped),
      "fbx_kb", os.path.getsize(path + ".fbx") // 1024)
