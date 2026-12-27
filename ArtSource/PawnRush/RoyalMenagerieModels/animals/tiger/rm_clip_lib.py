"""rm_clip_lib.py - tested motions baked into Unity clips and exported like the rig FBX (R1121; the tiger's and the
crocodile's rm_bake_*_clips.py use it; the crab's rm_bake_crab_clips.py was the pattern).

  bake(rig, clips)          one action per clip (keys on whole frames, 30 fps), then one NLA strip per clip named
                            after it - only after every clip is baked (a strip evaluated while the next clip is posed
                            overwrote that clip's first frame in the crab's bake)
  export_like_rig(...)      the rig FBX's own settings (rm_anim_<animal>.py stage_export: the triangulate modifier
                            first, FBX_SCALE_ALL, deform bones only, smoothing by face, -Z forward, Y up) with the
                            takes on: NLA strips, so a take is named after its clip with no "<rig>|" in front; the
                            scale channels that only hold 1 left out
  verify(...)               both FBX read back into an empty file: bones (names, order, parents, rest matrices), the
                            mesh (vertices, their places, materials, weight groups), the takes (names, lengths), each
                            loop's two ends, the ends of the play-once clips against the pose they start and end at,
                            how far the root wanders (in place: no travel), and the curve channels in the file
  mirror_pose(...)          a pose mirrored left <-> right (x -> -x, *_l <-> *_r)
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix

FPS = 30
MIRROR = Matrix.Diagonal((-1.0, 1.0, 1.0, 1.0))


def log(*a):
    print("[clips]", *a, flush=True)


def frames_for(seconds):
    return list(range(0, int(math.ceil(seconds * FPS - 1e-6)) + 1))


def prepare(rig):
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    ad = rig.animation_data_create()
    ad.action = None
    for t in list(ad.nla_tracks):
        ad.nla_tracks.remove(t)
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis = Matrix.Identity(4)
    off = max(abs(a - b) for ra, rb in zip(rig.matrix_world, Matrix.Identity(4)) for a, b in zip(ra, rb))
    log("rig object %s: %s at its origin, unturned (%.6f)" % (rig.name, "is" if off < 1e-6 else "is NOT", off))


def reset(rig):
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


# ------------------------------------------------------------------------------------------------ poses

class Skeleton:
    """Rest matrices and parents (armature space): pose matrices from bases and back, no depsgraph."""
    def __init__(self, rig):
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones}
        depth = {b.name: len(b.parent_recursive) for b in rig.data.bones}
        self.order = sorted((b.name for b in rig.data.bones), key=lambda n: depth[n])   # parents before children

    def fk(self, basis):
        pose = {}
        for nm in self.order:
            b = basis.get(nm, Matrix.Identity(4))
            p = self.parent[nm]
            pose[nm] = self.rest[nm] @ b if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm] @ b
        return pose

    def bases(self, pose, names):
        out = {}
        for nm in self.order:
            if nm not in names:
                continue
            p = self.parent[nm]
            base = self.rest[nm] if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm]
            out[nm] = base.inverted() @ pose[nm]
        return out


def partner(nm):
    if nm.endswith("_l"):
        return nm[:-2] + "_r"
    if nm.endswith("_r"):
        return nm[:-2] + "_l"
    return nm


def mirror_pose(sk, basis, names):
    """The pose mirrored across the animal's middle plane (x -> -x): each bone takes its partner's mirrored pose
    matrix (the bone's own x axis flipped back, so it stays a right-handed frame); the bases follow from those."""
    pose = sk.fk(basis)
    mirrored = {nm: MIRROR @ pose[partner(nm)] @ MIRROR for nm in sk.order}
    return sk.bases(mirrored, set(names))


def symmetry_error(sk):
    """How far the rest pose is from its own mirror (m): 0 for a rig built symmetric."""
    worst, who = 0.0, None
    for nm in sk.order:
        p = partner(nm)
        if p not in sk.rest:
            continue
        d = max(abs(a - b) for ra, rb in zip(MIRROR @ sk.rest[p] @ MIRROR, sk.rest[nm]) for a, b in zip(ra, rb))
        if d > worst:
            worst, who = d, nm
    return worst, who


def blend(a, b, k, names):
    """Bases a -> b by k (locations straight, rotations the short way round)."""
    out = {}
    for nm in names:
        ma, mb = a.get(nm, Matrix.Identity(4)), b.get(nm, Matrix.Identity(4))
        qa, qb = ma.to_quaternion(), mb.to_quaternion()
        if qa.dot(qb) < 0.0:
            qb.negate()
        q = qa.slerp(qb, k)
        loc = ma.to_translation().lerp(mb.to_translation(), k)
        out[nm] = Matrix.Translation(loc) @ q.to_matrix().to_4x4()
    return out


# ------------------------------------------------------------------------------------------------ baking

def assign(rig, act):
    ad = rig.animation_data_create()
    ad.action = act
    if act is not None and act.slots and ad.action_slot is None:
        ad.action_slot = act.slots[0]


def bake(rig, clips):
    """clips: dicts with name, frames (whole frames from 0), loop, bones (keyed), basis(f) -> {bone: basis}, and
    optionally setup() (called once before the clip's frames)."""
    ad = rig.animation_data_create()
    baked = []
    for c in clips:
        if c.get("setup"):
            c["setup"]()
        act = bpy.data.actions.new(c["name"])
        act.use_fake_user = True
        ad.action = act
        bpy.context.view_layer.update()      # the new action's (empty) evaluation before posing
        for f in c["frames"]:
            basis = c["basis"](f)
            for nm in c["bones"]:
                pb = rig.pose.bones[nm]
                pb.matrix_basis = basis.get(nm, Matrix.Identity(4))
                pb.keyframe_insert("location", frame=f)
                pb.keyframe_insert("rotation_quaternion", frame=f)
        ad.action = None
        baked.append((c["name"], act))
        log("%-26s %4d frames %6.2f s  %s" % (c["name"], len(c["frames"]), (len(c["frames"]) - 1) / FPS,
                                                 "loop" if c["loop"] else "once"))
    for name, act in baked:                  # the takes as NLA strips, only now
        track = ad.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, act)
        strip.name = name
        strip.extrapolation = "NOTHING"
    reset(rig)
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, max(len(c["frames"]) for c in clips) - 1


# ------------------------------------------------------------------------------------------------ export

def drop_unit_scale_curves():
    """The exporter keys every channel of every bone in a take; leave out the scale ones that only hold 1."""
    import io_scene_fbx.fbx_utils as FU
    cls = FU.AnimationCurveNodeWrapper
    if getattr(cls, "_rm_patched", False):
        return
    orig = cls.get_final_data

    def get_final_data(self, scene, ref_id, force_keep=False):
        for item in orig(self, scene, ref_id, force_keep):
            if item[3] == "Lcl Scaling":
                vals = [c[2][1] for c in item[2].values()]
                if all(len(v) == 0 or np.allclose(v, 1.0, atol=1e-5) for v in vals):
                    continue
            yield item
    cls.get_final_data = get_final_data
    cls._rm_patched = True


def activate(ob, *others):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    for o in others:
        o.select_set(True)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def export_like_rig(rig, low, path):
    """rm_anim_<animal>.py stage_export's settings, the takes on."""
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig.animation_data.action = None
    reset(rig)
    tm = low.modifiers.new("triangulate", "TRIANGULATE")
    tm.quad_method = tm.ngon_method = "BEAUTY"
    tm.keep_custom_normals = True
    activate(low)
    bpy.ops.object.modifier_move_to_index(modifier="triangulate", index=0)
    activate(rig, low)
    drop_unit_scale_curves()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False,
                             use_armature_deform_only=True, path_mode="STRIP", mesh_smooth_type="FACE",
                             use_mesh_modifiers=True,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    low.modifiers.remove(tm)
    log("exported %s (%.0f KB)" % (path, os.path.getsize(path) / 1024))


# ------------------------------------------------------------------------------------------------ checks

def import_fbx(path):
    before, acts_before = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path, anim_offset=0.0)
    objs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in objs if o.type == "ARMATURE")
    mesh = next(o for o in objs if o.type == "MESH")
    return arm, mesh, [a for a in bpy.data.actions if a not in acts_before]


def matrices(arm):
    return [pb.matrix.copy() for pb in arm.pose.bones]


def most_diff(ma, mb):
    return max(max(abs(x - y) for ra, rb in zip(a, b) for x, y in zip(ra, rb)) for a, b in zip(ma, mb))


def verify(rig_fbx, anim_fbx, clips, root="root", ends_like=None):
    """ends_like: {clip name: (other clip, frame)} - a play-once clip's first and last frames should be that pose."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    a0, m0, _ = import_fbx(rig_fbx)
    a1, m1, acts = import_fbx(anim_fbx)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0             # the importer may set the scene's rate
    rn0, rn1 = os.path.basename(rig_fbx), os.path.basename(anim_fbx)
    b0, b1 = a0.data.bones, a1.data.bones
    n0, n1 = [b.name for b in b0], [b.name for b in b1]
    log("bones: %s %d, %s %d, the same names in the same order: %s" % (rn0, len(n0), rn1, len(n1), n0 == n1))
    bad_parent = [b.name for b in b0 if b.name in b1 and
                  (b.parent.name if b.parent else None) != (b1[b.name].parent.name if b1[b.name].parent else None)]
    rest = max(max(abs(x - y) for ra, rb in zip(b.matrix_local, b1[b.name].matrix_local) for x, y in zip(ra, rb))
               for b in b0 if b.name in b1)
    log("parents differ: %s; rest matrices differ at most %.6f; armature object scale %s / %s, rotation %s / %s" % (
        bad_parent or "none", rest, tuple(round(x, 4) for x in a0.scale), tuple(round(x, 4) for x in a1.scale),
        tuple(round(math.degrees(x), 2) for x in a0.rotation_euler),
        tuple(round(math.degrees(x), 2) for x in a1.rotation_euler)))
    nv0, nv1 = len(m0.data.vertices), len(m1.data.vertices)
    vd = -1.0
    if nv0 == nv1:
        c0 = np.zeros(nv0 * 3)
        c1 = np.zeros(nv1 * 3)
        m0.data.vertices.foreach_get("co", c0)
        m1.data.vertices.foreach_get("co", c1)
        vd = float(np.abs(c0 - c1).max())
    log("mesh: %d / %d vertices (places differ at most %.6f), %d / %d faces, materials %s / %s, weight groups %d / %d "
        "(same names: %s)" % (nv0, nv1, vd, len(m0.data.polygons), len(m1.data.polygons),
                              [m.name for m in m0.data.materials], [m.name for m in m1.data.materials],
                              len(m0.vertex_groups), len(m1.vertex_groups),
                              [g.name for g in m0.vertex_groups] == [g.name for g in m1.vertex_groups]))
    want = {c["name"]: c for c in clips}
    got = {a.name.split("|")[-1]: a for a in acts}
    log("takes: %d made, %d read back; missing %s; extra %s" % (
        len(want), len(got), sorted(set(want) - set(got)) or "none", sorted(set(got) - set(want)) or "none"))
    ad = a1.animation_data_create()

    def at(name, f):
        act = got[name]
        ad.action = act
        if act.slots:
            ad.action_slot = act.slots[0]
        sc.frame_set(int(f))
        return matrices(a1)

    worst_loop = 0.0
    for c in clips:
        act = got.get(c["name"])
        if act is None:
            continue
        f0, f1 = (int(round(x)) for x in act.frame_range)
        first, last = at(c["name"], f0), at(c["name"], f1)
        msg = ""
        if c["loop"]:
            d = most_diff(first, last)
            worst_loop = max(worst_loop, d)
            msg = "ends differ %.6f" % d
        elif ends_like and c["name"] in ends_like:
            other, fo = ends_like[c["name"]]
            ref = at(other, fo)
            msg = "first / last against %s %d: %.6f / %.6f" % (other, fo, most_diff(first, ref), most_diff(last, ref))
        else:
            msg = "ends differ %.6f" % most_diff(first, last)
        xs, ys, zs = [], [], []
        for f in range(f0, f1 + 1, 2):
            ad.action = act
            sc.frame_set(f)
            h = a1.pose.bones[root].head
            xs.append(h.x), ys.append(h.y), zs.append(h.z)
        log("%-26s frames %4d .. %4d (%4d) %s, %s; root head x %.3f .. %.3f, y %.3f .. %.3f, z %.3f .. %.3f" % (
            c["name"], f0, f1, f1 - f0 + 1, "loop" if c["loop"] else "once", msg,
            min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
        if f1 - f0 + 1 != len(c["frames"]):
            log("  !! expected %d frames" % len(c["frames"]))
    ad.action = None
    log("loops' ends differ at most %.6f" % worst_loop)
    from io_scene_fbx import parse_fbx
    rootel, _ = parse_fbx.parse(anim_fbx)
    objs = next(e for e in rootel.elems if e.id == b"Objects")
    kinds = {}
    stacks = []
    for e in objs.elems:
        if e.id == b"AnimationCurveNode":
            k = e.props[1].split(b"\x00")[0].decode()
            kinds[k] = kinds.get(k, 0) + 1
        if e.id == b"AnimationStack":
            stacks.append(e.props[1].split(b"\x00")[0].decode())
    log("curve nodes in %s by channel: %s (S = scale); takes in the file: %s" % (rn1, kinds, stacks))
