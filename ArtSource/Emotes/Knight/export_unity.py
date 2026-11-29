# Exports one knight emote preview scene (Preview/<name>.blend, made by build_<name>.py) to what Unity plays:
#   <out_dir>/KnightEmote_<Name>.fbx - the knight (with eye, brow and cheek bones) and the DEVICES (flags, helmet,
#                                      lance, stage, hay, fences, wall, floor cells...) with their animation
#   <out_dir>/KnightEmote_<Name>.txt - per renderer: colours, when it is visible, how its alpha / glow change; the
#                                      knight's tint; where the dropped stand-in effects were; the mane flames; the
#                                      swaying pennant cloth as moving polygons
# The preview's stand-in effects (dust, sparks, steam, confetti, flames) are left out: Unity makes them again
# (KnightEmotePlayer.Cues). Same manifest format as ../Rook/export_unity.py, plus "flame" lines.
#
#   blender -b Preview/knight_basic_ljump.blend --python export_unity.py -- <out_dir> <Name>
import bpy, os, re, sys
from mathutils import Vector

out_dir, NAME = sys.argv[sys.argv.index("--") + 1:][:2]
out_dir = os.path.abspath(out_dir)
os.makedirs(out_dir, exist_ok=True)
scene = bpy.context.scene
scene.render.fps = 30          # the previews count 30 frames a second (the joust scene was saved at 24)
HEAD = "mixamorig:Head"
# stripe atlas columns of the knight mesh: 2 eye + 3 glint, 5 the lid line over the eye, 4 blush
FACE = (("Eye", {2, 3}), ("Brow", {5}), ("Cheek", {4}))

STAGE = re.compile(r"^(Floor|HalfStepGuide|Target|p(Core|Dust|Fire|Smoke|Steam))(\.\d+)?$")
EFFECTS = {   # emote -> base names (trailing digits stripped) that Unity redoes as effects
    "LJump": r"Dust|Sparkle|Steam",
    "Joust": r"ClankSpark|Gallop|HelmPoof|HitSpark|HitStar|HobGone|HobPoof|LancePoof|LanceSpark|MountPuff|"
             r"PoleDust|PoleSink|QuinRise|QuinSink|Snort|Whack|WhackDust",
    "Dance": r"conf|hop|open|petal_turn|slam|snort|stomp|tap",
    "Hay": r"Sniff|Snort|Spark",
    "Fury": r"brr|clank|douse|ember|eye_spark|fence_dust|fence_flash|hoof_spark|ignite|scrape_dust|shoe_off|sink_dust|"
            r"skid_smoke|slam_dust|slam_flash|smoke_line|snort|ting|wall_dust|wall_flash",
}[NAME]
FLAMES = r"mane_fire" if NAME == "Fury" else None
CLOTH = r"^Pennant(Stripe|StripeB)?[-_]?\d*(\.\d+)?$" if NAME == "Joust" else None


def base_name(n):
    """Name without its counters: "Steam_-1.002" -> "Steam", "hop3_0_1" -> "hop"."""
    n, last = re.sub(r"\.\d+$", "", n), None
    while n != last:
        n, last = re.sub(r"[_\.\-]*\d+$", "", n), n
    return n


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
        lit = b.inputs["Emission Color"].default_value
        # an emission colour nobody set is plain white: then the thing glows in its own base colour
        if min(lit[:3]) < 0.999 or min(col[:3]) > 0.999:
            col = lit
    return srgb(col), glow, min(1.0, max(0.0, b.inputs["Alpha"].default_value))


# the Mixamo reference pieces the preview loaded are not part of the show
for o in list(bpy.data.objects):
    if o.type == 'ARMATURE' and o.name.startswith("clip_"):
        for c in list(o.children_recursive):
            bpy.data.objects.remove(c, do_unlink=True)
        bpy.data.objects.remove(o, do_unlink=True)

arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
knight = next(o for o in bpy.data.objects if o.type == 'MESH' and o.parent is arm and o.name.startswith("Knight"))

for o in list(bpy.data.objects):
    if o.type in ('CAMERA', 'LIGHT', 'FONT') or STAGE.match(o.name):
        bpy.data.objects.remove(o, do_unlink=True)

frames = list(range(scene.frame_start, scene.frame_end + 1))
lines = ["frames\t%d" % len(frames)]


def visible_now(o):
    return not o.hide_render and max(abs(s) for s in o.matrix_world.to_scale()) > 0.002


def is_effect(o, rx):
    return o is not arm and o is not knight and o.type == 'MESH' and rx.match(base_name(o.name))


# ---------------------------------------------------------------- the mane flames: where and how big, every frame
if FLAMES:
    rx = re.compile("^(?:%s)$" % FLAMES)
    flames = [o for o in bpy.data.objects if is_effect(o, rx)]
    track = {o.name: [] for o in flames}
    for f in frames:
        scene.frame_set(f)
        for o in flames:
            if not visible_now(o):
                continue
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            base = Vector(((lo.x + hi.x) * 0.5, (lo.y + hi.y) * 0.5, lo.z))
            track[o.name].append("%d,%.3f,%.3f,%.3f,%.3f,%.3f" % (f, *base, max(hi.x - lo.x, hi.y - lo.y), hi.z - lo.z))
    for o in flames:
        if track[o.name]:
            lines.append("flame\t%s\t%s" % (o.name, " ".join(track[o.name])))
        bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- the stand-in effects: note where, then drop
effect_re = re.compile("^(?:%s)$" % EFFECTS)
dropped = [o for o in bpy.data.objects if is_effect(o, effect_re)]
seen = {o.name: [] for o in dropped}
for f in frames:
    scene.frame_set(f)
    for o in dropped:
        if visible_now(o):
            pts = o.matrix_world.translation.copy()
            d = o.dimensions
            seen[o.name].append((f, pts, max(d.x, d.y, d.z)))
for o in dropped:
    s = seen[o.name]
    if not s:
        continue
    runs = [[s[0]]]
    for x in s[1:]:
        if x[0] == runs[-1][-1][0] + 1:
            runs[-1].append(x)
        else:
            runs.append([x])
    m = o.material_slots[0].material if o.material_slots else None
    scene.frame_set(runs[0][len(runs[0]) // 2][0])
    col = mat_state(m)[0] if m else (1.0, 1.0, 1.0)
    for r in runs:
        a, m_, z = r[0], r[len(r) // 2], r[-1]
        lines.append("fx\t%s\t%d\t%d\t%.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f %.3f\t%.3f %.3f %.3f\t%.3f %.3f %.3f" %
                     (base_name(o.name), a[0], z[0], *a[1], *m_[1], *z[1], a[2], m_[2], z[2], *col))
dropped_count = len(dropped)
for o in dropped:
    bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- eye, brow and cheek bones (stripe atlas UVs)
me = knight.data
uvl = me.uv_layers.active.data


def stripe_verts(stripes):
    out = set()
    for poly in me.polygons:
        got = {int(min(uvl[li].uv.x, 0.9999) * 8) for li in poly.loop_indices}
        if got <= stripes:
            out.update(poly.vertices)
    return out


sides = {}
for kind, stripes in FACE:
    ids = stripe_verts(stripes)
    if not ids:
        raise SystemExit("no %s vertices found" % kind)
    world = {i: knight.matrix_world @ me.vertices[i].co for i in ids}
    sides[kind + "L"] = [i for i, p in world.items() if p.x >= 0]      # the knight faces -Y: its left is +X
    sides[kind + "R"] = [i for i, p in world.items() if p.x < 0]

scene.frame_set(scene.frame_start)
to_arm = arm.matrix_world.inverted()
centres = {}
for name, ids in sides.items():
    pts = [knight.matrix_world @ me.vertices[i].co for i in ids]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centres[name] = (lo + hi) * 0.5
    print("PART", name, len(ids), tuple(round(v, 3) for v in centres[name]))

bpy.context.view_layer.objects.active = arm
arm.hide_set(False)
arm.hide_viewport = False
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
for name, ids in sides.items():
    vg = knight.vertex_groups.new(name=name)
    vg.add(ids, 1.0, 'REPLACE')
    for g in knight.vertex_groups:
        if g.name.startswith("mixamorig:"):
            g.remove(ids)
for pb in arm.pose.bones:
    if pb.name in sides:
        pb.rotation_mode = 'QUATERNION'

# ---------------------------------------------------------------- what FBX cannot carry: visibility, colours, fades
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
mats = {}
for o in meshes:
    for slot, s_ in enumerate(o.material_slots):
        mats[(o.name, slot)] = s_.material

vis = {o.name: [] for o in meshes}
state = {k: [] for k, m in mats.items() if m}
tint = []
mix = node(knight.data.materials[0], 'MIX') if knight.data.materials else None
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
    keys = []
    for i, v in enumerate(values):
        r = round(v, digits)
        prev = round(values[i - 1], digits) if i else None
        nxt = round(values[i + 1], digits) if i + 1 < len(values) else None
        if i == 0 or i == len(values) - 1 or r != prev or r != nxt:
            keys.append("%d:%g" % (i + 1, r))
    return " ".join(keys)


for o in meshes:
    name = "Knight" if o is knight else o.name
    if not all(vis[o.name]):
        lines.append("vis\t%s\t%s" % (name, spans(vis[o.name])))
    if o is knight:
        continue
    for slot in range(len(o.material_slots)):
        k = (o.name, slot)
        if k not in state:
            continue
        s = state[k]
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
    lines.append("tintcolor\t%s" % " ".join("%d:%.3f,%.3f,%.3f" % (i + 1, *t[1]) for i, t in enumerate(tint)
                                            if i == 0 or any(abs(a - b) > 0.01 for a, b in zip(t[1], tint[i - 1][1]))))

# the pennant cloth (shape keys in the preview) and any vertex-keyed mesh: moving polygons, left out of the FBX
cloth = re.compile(CLOTH) if CLOTH else None
moving = [o for o in meshes if o is not knight and ((cloth and cloth.match(o.name))
                                                    or (o.data.animation_data and o.data.animation_data.action))]
for o in moving:
    slot = o.material_slots[0].material if o.material_slots else None
    col = mat_state(slot)[0] if slot else (1.0, 1.0, 1.0)
    lines.append("poly\t%s\t%.3f %.3f %.3f\t%s" % (o.name, *col, ";".join(",".join(map(str, p.vertices)) for p in o.data.polygons)))
    last = None
    for f in frames:
        if not vis[o.name][f - 1]:
            continue
        scene.frame_set(f)
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        pts = [ev.matrix_world @ v.co for v in ev.data.vertices]
        if last is None or any((a - b).length > 0.002 for a, b in zip(pts, last)):
            lines.append("pframe\t%s\t%d\t%s" % (o.name, f, " ".join("%.3f %.3f %.3f" % tuple(p) for p in pts)))
            last = pts
for o in moving:
    bpy.data.objects.remove(o, do_unlink=True)

# hide keys off: every object is exported shown, Unity hides by the lines above
for o in bpy.data.objects:
    for bag, fc in fcurves(o):
        if fc.data_path in ("hide_render", "hide_viewport"):
            bag.fcurves.remove(fc)
    o.hide_render = o.hide_viewport = False
    o.hide_set(False)

knight.name = "Knight"
path = os.path.join(out_dir, "KnightEmote_%s" % NAME)
bpy.ops.export_scene.fbx(
    filepath=path + ".fbx", use_selection=False, object_types={'ARMATURE', 'MESH', 'EMPTY'},
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
    use_mesh_modifiers=True, add_leaf_bones=False, mesh_smooth_type='FACE',
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.02,
    path_mode='STRIP', embed_textures=False)
open(path + ".txt", "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("EXPORTED", path, "frames", len(frames), "meshes", len(meshes), "dropped", dropped_count,
      "fbx_kb", os.path.getsize(path + ".fbx") // 1024, "txt_kb", os.path.getsize(path + ".txt") // 1024)
