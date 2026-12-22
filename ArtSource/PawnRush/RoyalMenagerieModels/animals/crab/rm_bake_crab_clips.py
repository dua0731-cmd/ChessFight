"""rm_bake_crab_clips.py - the crab's tested walk and gestures baked into Unity clips (R1121, beat 5).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_crab_clips.py
        -- [--sheet]

Writes Crab_anim.fbx: the same mesh and rig as Crab_rig.fbx (same export settings, rest pose) plus one take per clip,
named AN_Crab_<act> (NLA strips, so the take names carry no "Crab_Rig|" prefix). 30 fps. No root motion: the rig
object is never moved (BeachCrab moves the crab along its file); the body bone keeps only its own bob, lag, lean and
yaw. No scale curves (dropped at export when they only hold 1). Then reads the file back and checks it against
Crab_rig.fbx (bone names, parents, rest heads, the mesh), the takes' lengths and that each loop's ends match.

Clips (NOTES.md "Unity 클립" has the table with the map clock):
  AN_Crab_Walk0 .. Walk3      one map cycle (10 s, 300 frames + the closing frame), crab k's gait; every bone
  gestures (only the claws, eyestalks and mouth parts are posed; play them on an override layer masked to those
  bones over the walk - the exporter keys every bone, the rest at the bind pose):
  AN_Crab_Feed_L / _R         three scoops, claws taking turns, that claw first        2.85 s
  AN_Crab_Look                eyestalks up, each turning on its own                     2.0 s
  AN_Crab_Spar_L / _R         a claw raised at the neighbour on that side, two jabs     1.8 s
  AN_Crab_Display_<L|R|Both>_Up / _Down   claws up and spread (0.35 s, hold the last frame) / back down (0.5 s)
  the strike (rm_crab_grip.py; 12-22, the catch decided by the claw itself - NOTES.md '집게 판정 (12-22)'):
  AN_Crab_Strike_<L|R>_<Near|Far>   that claw raised, opened wide and lunged at a point 1.30 / 1.65 m out, snapped
                                    onto the grip (0.43 s; the catch is decided on its last frame)
  AN_Crab_Lift_<L|R>_<Near|Far>     the caught piece carried up in front of the face (0.47 s)
  AN_Crab_Toss_<L|R>_<Back|Left|Right>   swung and let go toward the pond, back to guard (1.3 s)
  AN_Crab_Miss_<L|R>_<Near|Far>     the empty claw snapped shut twice, back to guard (1.1 s)
  and claw_table.json + Assets/Scripts/PawnRush/RoyalMenagerieCrabGripTable.cs: the grip point G (and the hinge J,
  the propodus head E) on every frame of those clips, which BeachCrab judges with.
The body's raise in display / pinch / spar and its tip in feed (the Blender test) are left out: they would lift the
legs off the sand without the leg solver, which Unity does not have.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv
import rm_anim_crab_acts as A                                    # noqa: E402  (its Blender part: W, R, the poses)
import rm_crab_grip as GR                                        # noqa: E402
sys.argv = _argv
W, R = A.W, A.R

import bpy                                                       # noqa: E402
import numpy as np                                               # noqa: E402
from mathutils import Vector                                     # noqa: E402

OPT = {}
for _a in (_argv[_argv.index("--") + 1:] if "--" in _argv else []):
    _k, _, _v = _a.lstrip("-").partition("=")
    OPT[_k] = _v if _v else True

FPS = 30
FBX_OUT = os.path.join(HERE, "Crab_anim.fbx")
BAKE_BLEND = os.path.join(HERE, "rm_bake_crab_clips.blend")
SHEET = os.path.join(R.STILLS, "crab_clips_sheet.png")
TABLE_CS = os.path.normpath(os.path.join(HERE, "..", "..", "..", "..", "..", "Assets", "Scripts", "PawnRush",
                                         "RoyalMenagerieCrabGripTable.cs"))

GESTURE_BONES = ([R.bone_name("claw", s, g) for s in "lr" for g in ("merus", "propodus", "dactyl")]
                 + [R.bone_name("eyestalk", s, "") for s in "lr"] + [R.bone_name("mouth", s, "") for s in "lr"])

# Where the catch goes, by direction from the crab (the pond is behind crab 0 and toward the right of crabs 1 .. 3 -
# NOTES.md): the pinching claw's hinge over the shoulder, left side, mirrored for the right claw. "out" is the
# claw's own side, "in" across over the shell. (The toss clips, rm_crab_grip.py, swing onto these.)
A.CLAW_POSES.update({
    "toss_back": ((0.52, -0.12, 1.32), (1.0, -0.6, 0.2)),
    "toss_out": ((1.02, -0.40, 1.18), (1.0, -0.3, -0.2)),
    "toss_in": ((0.22, -0.30, 1.30), (1.0, -0.6, 0.4)),
})


def log(*a):
    print("[crab bake]", *a, flush=True)


def frames_for(seconds):
    return list(range(0, int(math.ceil(seconds * FPS - 1e-6)) + 1))


# ----------------------------------------------------------------------------------------------- the clips

def gesture(kind, tracks, start=0.0, end=None):
    """A clip from tracks: (kind, tracks, s0, s1) - clip time f / FPS maps to track time s0 + f / FPS."""
    tracks = {k: v for k, v in tracks.items() if k != "body"}
    if end is None: end = max(k[-1][0] for k in tracks.values())
    return dict(kind=kind, tracks=tracks, s0=start, s1=end)


def clip_list():
    clips = []
    for k in range(A.N_CRABS):
        clips.append(("AN_Crab_Walk%d" % k, dict(kind="walk", crab=k), frames_for(A.CRAB_CYCLE), True))
    for s, S in (("l", "L"), ("r", "R")):
        g = gesture("feed", A.feed_tracks(s))
        clips.append(("AN_Crab_Feed_" + S, g, frames_for(g["s1"]), False))
    g = gesture("look", A.look_tracks(5))
    clips.append(("AN_Crab_Look", g, frames_for(g["s1"]), False))
    for s, S in (("l", "L"), ("r", "R")):
        g = gesture("spar", A.spar_tracks(s))
        clips.append(("AN_Crab_Spar_" + S, g, frames_for(g["s1"]), False))
    for s, both, S in (("l", False, "L"), ("r", False, "R"), ("l", True, "Both")):
        tr = A.display_tracks(s, both, 0.0)
        clips.append(("AN_Crab_Display_%s_Up" % S, gesture("display", tr, 0.0, 0.35), frames_for(0.35), False))
        clips.append(("AN_Crab_Display_%s_Down" % S, gesture("display", tr, 0.35, 0.85), frames_for(0.5), False))
    for name, spec, frames in GR.clip_list():
        clips.append((name, spec, frames, False))
    return clips


# ----------------------------------------------------------------------------------------------- posing

class Poser:
    def __init__(self, rig, claws):
        self.rig = rig
        self.pb = rig.pose.bones
        self.legs, self.claws = W.Legs(rig), claws
        self.body_bone = rig.data.bones["body"]
        self.gaits = {}

    def delta(self):
        bpy.context.view_layer.update()
        return self.pb["body"].matrix @ self.body_bone.matrix_local.inverted()

    def walk(self, crab, t):
        """W.key_cycle / A.key_acts at map time t without the travel: the feet relative to the mover."""
        gait = self.gaits.setdefault(crab, W.Gait(crab, self.rig))
        R.reset(self.rig)
        x = W.crab_shift(t)
        off, lean, yaw, v = gait.body(t)
        R.body_to(self.rig, off, tilt_y=lean)
        if yaw: R.rot_about(self.pb["body"], (0, 0, 1), yaw)
        for leg in R.LEGS:
            p, _ = gait.foot(t, leg)
            self.legs.pose(leg, p - Vector((x, 0.0, 0.0)))
        delta = self.delta()
        A.apply_eyes(self.rig, None, lean)
        sway = math.degrees(W.spring(t - 0.04, 2 * math.pi * 2.2, 0.45) / 0.9)
        for s in "lr":
            self.claws.pose(s, (("guard", 10), ("guard", 10), 0.0), delta)
            R.rot_about(self.pb[R.bone_name("claw", s, "merus")], (0, 0, 1), -sway * (1 if s == "l" else -1))

    def gesture(self, g, s):
        """The claws, eyes and mouth at track time s, the body standing as it walks (its mean height)."""
        tl = A.Timeline()
        tl.acts.append(dict(kind=g["kind"], t0=0.0, t1=1e9, tracks=g["tracks"]))
        R.reset(self.rig)
        R.body_to(self.rig, (0.0, 0.0, W.DROP))
        delta = self.delta()
        A.apply_eyes(self.rig, tl.at(s, "eyes"), 0.0)
        A.apply_mouth(self.rig, tl.at(s, "mouth"))
        for side in "lr":
            cv = tl.at(s, "claw_" + side)
            self.claws.pose(side, cv if cv else (("guard", 10), ("guard", 10), 0.0), delta)


def bake(rig, clips, claws, geo):
    """Keys every clip; returns the table rows of the strike's clips: [(name, [(G, J, E) per frame])]."""
    sc = bpy.context.scene
    poser = Poser(rig, claws)
    rows = []
    ad = rig.animation_data_create()
    baked = []
    for name, spec, frames, loop in clips:
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        ad.action = act
        bpy.context.view_layer.update()        # let the new action's (empty) evaluation pass before posing
        lc, cc = poser.legs.clamped, poser.claws.clamped
        bones = [b.name for b in rig.pose.bones] if spec["kind"] == "walk" else GESTURE_BONES
        row = []
        for f in frames:
            if spec["kind"] == "walk": poser.walk(spec["crab"], f / FPS)
            elif spec["kind"] == "grip":
                GR.pose_grip(rig, claws, spec, f / FPS)
                bpy.context.view_layer.update()
                sd = spec["side"]
                row.append((GR.grip_point(rig, geo, sd).copy(),
                            rig.pose.bones[R.bone_name("claw", sd, "dactyl")].head.copy(),
                            rig.pose.bones[R.bone_name("claw", sd, "propodus")].head.copy(),
                            GR.grip_axis(rig, geo, sd)))
            else: poser.gesture(spec, spec["s0"] + f / FPS)
            for b in bones:
                pb = rig.pose.bones[b]
                if spec["kind"] == "walk": pb.keyframe_insert("location", frame=f)
                pb.keyframe_insert("rotation_quaternion", frame=f)
        ad.action = None
        baked.append((name, act))
        if row: rows.append((name, row))
        log("%-26s %3d frames %5.2f s %s%s, clamped legs %d claws %d" % (
            name, len(frames), (len(frames) - 1) / FPS, "loop" if loop else "once",
            "" if spec["kind"] == "walk" else "  (gesture bones only)",
            poser.legs.clamped - lc, poser.claws.clamped - cc))
    # the takes as NLA strips only now: a strip evaluated while the next clip is posed overwrote its first frame
    for name, act in baked:
        track = ad.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, act)
        strip.name = name
        strip.extrapolation = 'NOTHING'
    R.reset(rig)
    sc.frame_start, sc.frame_end = 0, max(len(c[2]) for c in clips) - 1
    log("legs clamped %d, claws clamped %d" % (poser.legs.clamped, poser.claws.clamped))
    return rows


# ----------------------------------------------------------------------------------------------- export

def drop_unit_scale_curves():
    """The exporter keys every channel of every bone in a take; leave out the scale ones that only hold 1."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    if getattr(cls, "_crab_patched", False): return
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [c[2][1] for c in item[2].values()]
                if all(len(v) == 0 or np.allclose(v, 1.0, atol=1e-5) for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data
    cls._crab_patched = True


def export(rig, low):
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    R.reset(rig); rig.location = (0, 0, 0)
    bpy.context.view_layer.update()
    drop_unit_scale_curves()
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = rig
    # Crab_rig.fbx's settings (rm_anim_crab.export) with the takes on
    bpy.ops.export_scene.fbx(filepath=FBX_OUT, use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                             object_types={'ARMATURE', 'MESH'}, mesh_smooth_type='OFF', use_mesh_modifiers=False,
                             use_armature_deform_only=True, path_mode='STRIP', add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    log("export", FBX_OUT, "%.0f KB" % (os.path.getsize(FBX_OUT) / 1024))


# ----------------------------------------------------------------------------------------------- checks

def import_fbx(path):
    before = set(bpy.data.objects)
    acts_before = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path, anim_offset=0.0)
    objs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in objs if o.type == 'ARMATURE')
    mesh = next(o for o in objs if o.type == 'MESH')
    return arm, mesh, [a for a in bpy.data.actions if a not in acts_before]


def verify_table(a1, got, rows):
    """The read-back file's claw bones against the table: the hinge J and the propodus head E on every frame."""
    sc = bpy.context.scene
    ad = a1.animation_data_create()
    worst = 0.0
    for name, row in rows:
        act = got.get(name)
        if act is None: continue
        ad.action = act
        if act.slots: ad.action_slot = act.slots[0]
        sd = "l" if "_L_" in name else "r"
        f0 = int(act.frame_range[0])
        for i, (g, j, e, _) in enumerate(row):
            sc.frame_set(f0 + i)
            # the gesture takes leave the body at rest (only the claws, eyes and mouth are keyed; Unity takes the body
            # from the walk): compare from the body's head, the table's at the walk's mean height
            mw = a1.matrix_world
            H = mw @ a1.pose.bones["body"].head - Vector((0.0, 0.0, 0.5944 + W.DROP))
            J = mw @ a1.pose.bones[R.bone_name("claw", sd, "dactyl")].head - H
            E = mw @ a1.pose.bones[R.bone_name("claw", sd, "propodus")].head - H
            worst = max(worst, (J - j).length, (E - e).length)
    ad.action = None
    log("claw table against the read-back file: hinge J and propodus head E differ at most %.4f m" % worst)


def verify(clips, rows):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    a0, m0, _ = import_fbx(R.FBX)
    a1, m1, acts = import_fbx(FBX_OUT)
    b0, b1 = a0.data.bones, a1.data.bones
    names0, names1 = [b.name for b in b0], [b.name for b in b1]
    log("bones: Crab_rig.fbx %d, Crab_anim.fbx %d, same names in the same order: %s" % (
        len(names0), len(names1), names0 == names1))
    bad_parent = [b.name for b in b0 if (b.parent.name if b.parent else None) !=
                  ((b1[b.name].parent.name if b1[b.name].parent else None) if b.name in b1 else "missing")]
    head = max((b.head_local - b1[b.name].head_local).length for b in b0 if b.name in b1)
    log("parents differ: %s; rest heads differ at most %.6f m; armature scale %s / %s" % (
        bad_parent or "none", head, tuple(round(x, 4) for x in a0.scale), tuple(round(x, 4) for x in a1.scale)))
    log("mesh: %d / %d vertices, %d / %d materials, groups %d / %d" % (
        len(m0.data.vertices), len(m1.data.vertices), len(m0.data.materials), len(m1.data.materials),
        len(m0.vertex_groups), len(m1.vertex_groups)))
    want = {c[0]: c for c in clips}
    got = {}
    for act in acts:
        take = act.name.split("|")[-1]
        got[take] = act
    log("takes: %d made, %d read back; missing %s; extra %s" % (
        len(want), len(got), sorted(set(want) - set(got)) or "none", sorted(set(got) - set(want)) or "none"))
    ad = a1.animation_data_create()
    worst_loop, worst_once, scale_curves = 0.0, 0.0, 0
    for name, spec, frames, loop in clips:
        act = got.get(name)
        if act is None: continue
        f0, f1 = act.frame_range
        paths = set()
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    for fc in cb.fcurves: paths.add(fc.data_path.rsplit(".", 1)[-1])
        scale_curves += "scale" in paths
        ad.action = act
        if act.slots: ad.action_slot = act.slots[0]
        msg = ""
        if not loop and spec["kind"] != "grip" and "Display" not in name:   # they start and end at guard
            sc.frame_set(int(f0)); m_a = [pb.matrix.copy() for pb in a1.pose.bones]
            sc.frame_set(int(f1)); m_b = [pb.matrix.copy() for pb in a1.pose.bones]
            d = max(max(abs(x - y) for ra, rb in zip(ma, mb) for x, y in zip(ra, rb)) for ma, mb in zip(m_a, m_b))
            worst_once = max(worst_once, d)
            msg = "  ends differ %.6f" % d
        if loop:
            sc.frame_set(int(f0)); m_a = [pb.matrix.copy() for pb in a1.pose.bones]
            sc.frame_set(int(f1)); m_b = [pb.matrix.copy() for pb in a1.pose.bones]
            d = max(max(abs(x - y) for ra, rb in zip(ma, mb) for x, y in zip(ra, rb)) for ma, mb in zip(m_a, m_b))
            worst_loop = max(worst_loop, d)
            xs = []
            for f in range(int(f0), int(f1) + 1, 5):
                sc.frame_set(f); xs.append(a1.pose.bones["body"].head.x)
            msg = "  ends differ %.6f, body x %.3f .. %.3f" % (d, min(xs), max(xs))
        log("%-26s frames %3d .. %3d (%3d), %s%s" % (name, f0, f1, f1 - f0 + 1, "loop" if loop else "once", msg))
        if f1 - f0 + 1 != len(frames): log("  !! expected %d frames" % len(frames))
    ad.action = None
    verify_table(a1, got, rows)
    log("takes read back with scale curves: %d (Blender's importer makes them; the file has none - below); "
        "loops' ends differ at most %.6f, gestures' ends at most %.6f" % (scale_curves, worst_loop, worst_once))
    from io_scene_fbx import parse_fbx
    root, _ = parse_fbx.parse(FBX_OUT)
    objs = next(e for e in root.elems if e.id == b"Objects")
    kinds = {}
    for e in objs.elems:
        if e.id == b"AnimationCurveNode":
            k = e.props[1].split(b"\x00")[0].decode()
            kinds[k] = kinds.get(k, 0) + 1
    log("curve nodes in Crab_anim.fbx by channel: %s (S = scale)" % kinds)


# ----------------------------------------------------------------------------------------------- sheet

def sheet(rig, low):
    """A workbench contact sheet of the gestures' key poses (claws in the pose, from the front-left)."""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x, sc.render.resolution_y = 480, 400
    sc.render.film_transparent = False
    world = bpy.data.worlds.get("Sheet") or bpy.data.worlds.new("Sheet"); sc.world = world; world.color = (0.82, 0.84, 0.86)
    cam = bpy.data.objects.new("SheetCam", bpy.data.cameras.new("SheetCam")); sc.collection.objects.link(cam)
    sc.camera = cam
    shots = [("AN_Crab_Feed_L", 19), ("AN_Crab_Look", 24), ("AN_Crab_Spar_L", 16), ("AN_Crab_Display_L_Up", 11),
             ("AN_Crab_Strike_L_Near", GR.WIND), ("AN_Crab_Strike_L_Near", GR.LUNGE), ("AN_Crab_Strike_L_Near", GR.SNAP),
             ("AN_Crab_Lift_L_Near", GR.HELD_F), ("AN_Crab_Toss_L_Back", GR.RELEASE_F), ("AN_Crab_Strike_R_Far", GR.SNAP),
             ("AN_Crab_Miss_R_Far", 3), ("AN_Crab_Walk0", 150)]
    ad = rig.animation_data
    for t in ad.nla_tracks: t.mute = True
    paths = []
    for i, (name, f) in enumerate(shots):
        ad.action = bpy.data.actions[name]
        sc.frame_set(f)
        loc, at = Vector((2.4, -3.6, 1.9)), Vector((0.0, -0.3, 0.75))
        if "_R_" in name: loc, at = Vector((-2.4, -3.6, 1.9)), Vector((-0.2, -0.5, 0.75))
        if "Lift" in name or "Toss" in name: loc, at = Vector((2.6, -3.2, 2.4)), Vector((0.0, -0.3, 1.0))
        cam.location = loc; cam.data.lens = 32
        cam.rotation_euler = (at - loc).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(R.STILLS, "_tmp_sheet_%02d.png" % i)
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append((p, "%s %d" % (name.replace("AN_Crab_", ""), f)))
    ad.action = None
    for t in ad.nla_tracks: t.mute = False
    cols, w, h = 4, sc.render.resolution_x, sc.render.resolution_y
    rows = (len(paths) + cols - 1) // cols
    out = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, (p, _) in enumerate(paths):
        img = bpy.data.images.load(p)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        r, c = rows - 1 - i // cols, i % cols
        out[r * h:(r + 1) * h, c * w:(c + 1) * w] = px
        bpy.data.images.remove(img); os.remove(p)
    img = bpy.data.images.new("sheet", cols * w, rows * h, alpha=True)
    img.pixels = out.ravel()
    img.filepath_raw = SHEET; img.file_format = 'PNG'; img.save()
    log("sheet", SHEET, "order:", ", ".join(n for _, n in paths))
    bpy.data.objects.remove(cam)


# ----------------------------------------------------------------------------------------------- main

def main():
    bpy.ops.wm.open_mainfile(filepath=R.BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig, low = bpy.data.objects["Crab_Rig"], bpy.data.objects["Crab"]
    if rig.animation_data:
        rig.animation_data.action = None
        for t in list(rig.animation_data.nla_tracks): rig.animation_data.nla_tracks.remove(t)
    for leg in R.LEGS:                                   # the rig's IK is for posing by hand: off here, as in the tests
        for con in rig.pose.bones[R.bone_name(leg[0], leg[1], "dactyl")].constraints: con.mute = True
    rig.location = (0, 0, 0)
    geo, claws = GR.setup(rig, low)
    clips = clip_list()
    rows = bake(rig, clips, claws, geo)
    GR.write_table(rows, geo, TABLE_CS)
    export(rig, low)
    if "sheet" in OPT: sheet(rig, low)
    bpy.ops.wm.save_as_mainfile(filepath=BAKE_BLEND)
    log("saved", BAKE_BLEND)
    verify(clips, rows)


if __name__ == "__main__":
    main()
