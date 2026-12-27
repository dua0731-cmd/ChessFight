"""rm_bake_kangaroo_clips.py - the kangaroo's tested hop cycle (rm_anim_kangaroo.py -- cycle) baked into Unity clips
(R1121, the production session 12-21: the user "일단 유니티에 동물 다 넣어줘").

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_kangaroo_clips.py
        -- [--sheet] [--no-verify]

Writes Kangaroo_anim.fbx: the mesh and the rig as Kangaroo_rig.fbx has them (= Unity's RM_A_Kangaroo.fbx: the same
export settings, the same rest pose) plus one take per kangaroo, NLA strips (no "Kangaroo_rig|" in front), 30 fps:

  AN_Kangaroo_Cycle_0 .. _2   RooCycle (5.8 s) = 174 frames + the closing one (= frame 0), loop

Each is the cycle solved on that kangaroo's own path: its hop's chord (10.7 / 11.8 / 12.9 m), how far its home is from
the ha-ha's edge (1.34 / 1.48 / 1.62 m: the tail lies over the edge) - the same device times. The clip's time is
RooPhase(i, t) (NOTES.md "Unity 클립"). In place: the rig object never moves; every pose is relative to the model frame
= the grey kangaroo's own transform (Roo(i, t): its foot point, yaw and lean - the device moves it) with the model's
origin ROOT_BACK (0.35 m) ahead of that point. Then reads both FBX back and compares them (tiger/rm_clip_lib.verify)
and each take against the poses it was made from.
"""
import json
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "tiger"))
import rm_anim_kangaroo as RK                # noqa: E402
import rm_clip_lib as C                      # noqa: E402

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OPT = {a.lstrip("-") for a in ARGV}

FBX_RIG = RK.FBX
FBX_OUT = os.path.join(HERE, "Kangaroo_anim.fbx")
SHEET = os.path.join(HERE, "stills", "kangaroo_clips_sheet.png")
NUMBERS = os.path.join(HERE, "stills", "kangaroo_clips_numbers.json")
KANGAROOS = 3
PROBE = ("toe_l", "toe_r", "head", "tail_06", "pouch_lip", "hand_l")


def clip_name(i):
    return "AN_Kangaroo_Cycle_%d" % i


# ------------------------------------------------------------------ pictures (Workbench: fast, the textures shown)

def workbench(sc, w, h):
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.show_shadows = False
    sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = "PNG"
    sc.world = sc.world or bpy.data.worlds.new("sheet")


def label(cam, text):
    fc = bpy.data.curves.new("label", "FONT")
    fc.font = bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf", check_existing=True)
    fc.size = .05
    fc.body = text
    ob = bpy.data.objects.new("label", fc)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = cam
    hw = 18.0 / cam.data.lens
    ob.location = (-.95 * hw, -.86 * hw * 10 / 16, -1.0)
    m = bpy.data.materials.new("label")
    m.diffuse_color = (.08, .08, .08, 1)
    fc.materials.append(m)
    return ob


def tile(paths, cols, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    w, h = imgs[0].size
    rows = (len(imgs) + cols - 1) // cols
    big = np.ones((rows * h + (rows - 1) * 6, cols * w + (cols - 1) * 6, 4), np.float32)
    for k, im in enumerate(imgs):
        a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
        r, c = divmod(k, cols)
        y0 = (rows - 1 - r) * (h + 6)          # pixel rows run bottom-up
        big[y0:y0 + h, c * (w + 6):c * (w + 6) + w] = a
    img = bpy.data.images.new("sheet", big.shape[1], big.shape[0], alpha=True)
    img.pixels.foreach_set(big.ravel())
    img.filepath_raw = out
    img.file_format = "PNG"
    img.save()
    C.log("sheet", out)


def sheet(rig):
    """The three cycles side on, in place (the device's hop and turn left out), at the same moments."""
    sc = bpy.context.scene
    workbench(sc, 480, 300)
    bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0.0, 0.0, 0.0))
    plane = bpy.context.active_object
    m = bpy.data.materials.new("sheet ground")
    m.diffuse_color = (.78, .76, .70, 1)
    plane.data.materials.append(m)
    cam_d = bpy.data.cameras.new("sheet")
    cam_d.lens = 50
    cam = bpy.data.objects.new("sheet", cam_d)
    sc.collection.objects.link(cam)
    target = Vector((0.0, .3, 2.3))
    d = Vector((1.0, -.35, .18)).normalized()
    cam.location = target + d * 13.0
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    moments = ((1.0, "웅크려 기다림"), (2.05, "뒷발 구르기"), (2.5, "밀기"), (3.0, "공중"), (3.6, "착지"),
               (4.15, "숙여 쏟기"))
    for t in rig.animation_data.nla_tracks:
        t.mute = True
    os.makedirs(os.path.join(RK.WORK, "clip_sheet"), exist_ok=True)
    paths = []
    for i in range(KANGAROOS):
        C.assign(rig, bpy.data.actions[clip_name(i)])
        for t, name in moments:
            f = int(round(t * C.FPS))
            sc.frame_set(f)
            lab = label(cam, "Cycle_%d  %d프레임  %s" % (i, f, name))
            p = os.path.join(RK.WORK, "clip_sheet", "roo_%d_%03d.png" % (i, f))
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            paths.append(p)
            bpy.data.objects.remove(lab, do_unlink=True)
    C.assign(rig, None)
    for t in rig.animation_data.nla_tracks:
        t.mute = False
    tile(paths, len(moments), SHEET)
    bpy.data.objects.remove(plane, do_unlink=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def drop_constant_scale_curves():
    """The exporter keys every channel of every node in a take; leave out the scale ones that never change: the
    bones' (1) and the armature object's (100: this rig's export settings put the unit scale on it, as in the rig
    FBX itself). No scale key reaches Unity."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    if getattr(cls, "_rm_const_patched", False):
        return
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [c[2][1] for c in item[2].values()]
                if all(len(v) == 0 or float(np.ptp(np.asarray(v, float))) < 1e-5 for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data
    cls._rm_const_patched = True


# ------------------------------------------------------------------ export: the rig FBX's own settings, takes on

def export(rig, low, path):
    """rm_anim_kangaroo.py stage_export's settings (FBX_SCALE_NONE, unit scale applied, -Z forward, Y up, no mesh
    modifiers, deform bones only, primary Y / secondary X) with the takes: NLA strips, scale channels holding only 1
    left out (rm_clip_lib)."""
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    rig.animation_data.action = None
    C.reset(rig)
    drop_constant_scale_curves()
    # the file's own node pose must be the rest pose (Unity takes it as the model's pose before any clip, and the LOD1
    # meshes are bound through it): the exporter writes the pose of the current frame, where the NLA strips would hold
    # their first frame - so no strip extends past its ends, and the export starts on a frame before all of them
    for t in rig.animation_data.nla_tracks:
        for st in t.strips:
            st.extrapolation = "NOTHING"
    sc.frame_set(-1000)
    C.activate(rig, low)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False,
                             primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, path_mode="AUTO", embed_textures=False, colors_type="LINEAR")
    C.log("exported %s (%.0f KB)" % (path, os.path.getsize(path) / 1024))


def readback(path, probes):
    """Each take read back (anim_offset 0, 30 fps) against the bone ends it was made from: the bone's own length
    (an FBX keeps no tails: the importer guesses them)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    arm, _mesh, acts = C.import_fbx(path)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = C.FPS, 1.0
    JJ = RK.mirrored()
    lengths = {n: (Vector(JJ[n][1]) - Vector(JJ[n][0])).length for n in PROBE}
    M = arm.matrix_world
    got_acts = {a.name.split("|")[-1]: a for a in acts}
    ad = arm.animation_data_create()
    worst = {}
    for name, frames in probes.items():
        ad.action = got_acts[name]
        if ad.action.slots:
            ad.action_slot = ad.action.slots[0]
        err = 0.0
        for f, want in frames.items():
            sc.frame_set(int(f))
            for n, w in want.items():
                p = M @ (arm.pose.bones[n].matrix @ Vector((0, lengths[n], 0)))
                err = max(err, (p - Vector(w)).length)
        worst[name] = round(err, 5)
    C.log("takes read back against their poses (m):", worst)
    return worst


def main():
    solved = []
    for i in range(KANGAROOS):
        solved.append(RK.stage_cycle(which=i, export=False))
    # the rig file as the rig FBX was made from it: only the rig and the mesh, no constraints (the keys are the pose)
    bpy.ops.wm.open_mainfile(filepath=RK.work("rig"))
    rig, low = bpy.data.objects[RK.NAME + "_rig"], bpy.data.objects[RK.NAME]
    for o in list(bpy.data.objects):
        if o not in (rig, low):
            bpy.data.objects.remove(o, do_unlink=True)
    for pb in rig.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
    C.prepare(rig)
    deform = solved[0]["deform"]
    frames = list(range(RK.FRAMES + 1))
    clips = [dict(name=clip_name(i), frames=frames, loop=True, bones=deform,
                  basis=lambda f, i=i: solved[i]["baked"][f % RK.FRAMES]) for i in range(KANGAROOS)]
    C.bake(rig, clips)
    # the bone ends the takes should read back as (armature space, the model frame)
    probes = {}
    for t in rig.animation_data.nla_tracks:
        t.mute = True
    for c in clips:
        C.assign(rig, bpy.data.actions[c["name"]])
        probes[c["name"]] = {}
        for f in (0, 60, 72, 87, 106, 125, 150, 174):
            bpy.context.scene.frame_set(f)
            probes[c["name"]][f] = {n: list(rig.matrix_world @ rig.pose.bones[n].tail) for n in PROBE}
    C.assign(rig, None)
    for t in rig.animation_data.nla_tracks:
        t.mute = False
    export(rig, low, FBX_OUT)
    if "sheet" in OPT:
        sheet(rig)
    numbers = {clip_name(i): {k: v for k, v in solved[i]["numbers"].items() if k != "probe"} for i in range(KANGAROOS)}
    if "no-verify" not in OPT:
        C.verify(FBX_RIG, FBX_OUT, clips)
        numbers["readback_m"] = readback(FBX_OUT, probes)
    json.dump(numbers, open(NUMBERS, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    C.log("numbers", NUMBERS)


if __name__ == "__main__":
    main()
