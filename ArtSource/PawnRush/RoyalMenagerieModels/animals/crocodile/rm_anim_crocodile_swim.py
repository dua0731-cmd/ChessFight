"""rm_anim_crocodile_swim.py - the crocodile's swim round the end of its loop on the map's own clock (R1121, beat 5),
the first motion test.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crocodile_swim.py
        -- [--video] [--stills] [--save]

Opens rm_anim_crocodile.blend (rm_anim_crocodile.py makes it) and keys 9 s of RoyalMenagerieTimes.Croc's loop: a
straight along lane 0 at CrocV, the half turn of radius CrocTurnR (0.8 m) over to lane 1, and back. Nothing is saved
into the rig file (--save writes rm_anim_crocodile_swim.blend beside it).

Everything is a function of the map's time t (ObstacleClock in Unity):
  u(t)       = CrocV * t                        metres along the loop (the mover's own u)
  centre line: the trunk's middle on the loop where the mover puts it (so the drawn body stays on the hit body);
               every joint ahead of it and behind it aims at its own place on the loop, but no joint bends more
               than its limit (LIMIT): in the tight turn the body cannot fold into the 1.6 m hairpin, so the head
               cuts wide ahead and the tail swings wide behind
  the wave   = A(x) sin(2 pi (f t - x / LAMBDA)) across the body, x the metres from the snout, growing from the
               pelvis to the tail's tip (Manter 1940 in Shaw 2023), f and LAMBDA from Shaw 2023's alligators
               and Watanabe et al. 2013's wild ones (NOTES.md "움직임 연구")
  the limbs  = held back along the flanks, soles toward the body (Shaw 2023: "the limbs were held to the side with
               the plantar surfaces of the feet angled towards the body"); the inner hind foot strokes in the turn
               ("strokes of the posterior limbs were used intermittently to correct for yaw")
"""
import math
import os
import sys

sys.dont_write_bytecode = True

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tiger"))
import rm_anim_lib as L                      # noqa: E402

OPT = {}
_argv = sys.argv
for a in _argv[_argv.index("--") + 1:] if "--" in _argv else []:
    k, _, v = a.lstrip("-").partition("=")
    OPT[k] = v if v else True

STILLS = os.path.join(HERE, "stills")
RIG_BLEND = os.path.join(HERE, "rm_anim_crocodile.blend")
SWIM_BLEND = os.path.join(HERE, "rm_anim_crocodile_swim.blend")
FPS = 30
SECONDS = 9.0

# ------------------------------------------------------------------ the map (RoyalMenagerieTimes.cs)
CROC_L, CROC_V = 3.6, 1.0
CROC_TURN_R = 0.8                            # (CrocLane1 - CrocLane0) / 2
FLOAT_BELOW = 0.38                           # CrocFloat = PoolWater - .38: the water 0.38 m over the root

# ------------------------------------------------------------------ the swim (NOTES.md "움직임 연구")
# Shaw 2023 (alligators, smaller than this one): a stride (metres a tail beat) = 0.655 L - 0.405 -> 1.95 m for 3.6 m: at 1 m/s
# 0.51 beats a second; Watanabe et al. 2013 (wild alligators ~100 kg): 0.58 Hz at 0.31 m/s. Wavelength 0.57 L, the
# tail's amplitude 0.12 L in Shaw's animals, falling with size (Shaw 2023, Seebacher et al. 2003): 0.08 L taken for
# 3.6 m (a guess past their sizes).
FREQ = (CROC_V / (0.655 * CROC_L - 0.405))
LAMBDA = 0.57 * CROC_L
A_TIP = 0.08 * CROC_L
A_TRUNK = 0.02
S1 = 4.0                                     # metres of straight before the turn (the test's own loop)

# The joints from the snout back, as the rig has them (bone, which end): the centre line runs through them
CHAIN = [("head", "tail"), ("head", "head"), ("neck_01", "head"), ("spine_03", "head"), ("spine_02", "head"),
         ("spine_01", "head"), ("hips", "tail")] + [("tail_%02d" % i, "tail") for i in range(1, 9)]
# Most joint j (CHAIN's point j, between its two segments) may bend sideways (deg). Not measured for crocodiles
# (none found): one rig joint stands for 4 - 5 vertebrae; the trunk's osteoderms stiffen it, the neck and the tail
# bend more - estimates, see NOTES.md
LIMIT = {1: 20.0, 2: 18.0, 3: 12.0, 4: 12.0, 5: 12.0, 6: 15.0}
LIMIT.update({j: 25.0 for j in range(7, 14)})
ANCHOR = 5                                   # spine_01's head (the hips' head): 0.11 m behind the root, on the loop


def path(u):
    """The test loop: down -Y along lane 0, the half turn to the crocodile's left (+X) round (0.8, -S1), back up +Y."""
    arc = math.pi * CROC_TURN_R
    if u <= S1:
        return Vector((0.0, -u, 0.0)), Vector((0.0, -1.0, 0.0))
    if u <= S1 + arc:
        th = (u - S1) / CROC_TURN_R
        c = Vector((CROC_TURN_R, -S1, 0.0))
        return c + CROC_TURN_R * Vector((-math.cos(th), -math.sin(th), 0.0)), Vector((math.sin(th), -math.cos(th), 0.0))
    return Vector((2 * CROC_TURN_R, -S1 + (u - S1 - arc), 0.0)), Vector((0.0, 1.0, 0.0))


def turning(u):
    """0 .. 1: how far into the half turn the snout is (for the inner hind foot's stroke)."""
    arc = math.pi * CROC_TURN_R
    return max(0.0, min(1.0, (u + 1.68 - S1) / arc))


def flat_angle(a, b):
    return math.degrees(math.atan2(a.x * b.y - a.y * b.x, a.x * b.x + a.y * b.y))


def rotate_flat(v, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return Vector((c * v.x - s * v.y, s * v.x + c * v.y, 0.0))


class Body:
    def __init__(self, rig):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones}
        self.order = [b.name for b in rig.data.bones]
        bones = rig.data.bones
        self.pts = [(bones[b].tail_local if end == "tail" else bones[b].head_local).copy() for b, end in CHAIN]
        self.d = [-p.y for p in self.pts]                       # metres ahead of the origin along the rest body
        self.seg = [(self.pts[i] - self.pts[i - 1]).length for i in range(1, len(self.pts))]
        self.x = [self.d[0] - d for d in self.d]                 # metres back from the snout

    def amp(self, x):
        pelvis = self.x[6]
        if x <= pelvis:
            return A_TRUNK
        k = (x - pelvis) / (self.x[-1] - pelvis)
        return A_TRUNK + (A_TIP - A_TRUNK) * k ** 1.6

    def centre(self, u, t):
        """The joints' points (world, at their rest heights) and how much each bends (deg).

        The trunk's middle (ANCHOR, the joint at the mover's own point) sits on the loop where the mover puts it, so
        the drawn body stays on the device's hit body; from there each joint, forward to the snout and back to the
        tail's tip, aims at its own place on the loop, bending no more than its limit."""
        n = len(self.pts)
        pts = [None] * n
        bends = [0.0] * n
        pa, ha = path(u + self.d[ANCHOR])
        pts[ANCHOR] = pa
        for step, rng, ref in ((-1, range(ANCHOR - 1, -1, -1), ha), (1, range(ANCHOR + 1, n), -ha)):
            prev = ref
            for i in rng:
                want, _ = path(u + self.d[i])
                d = want - pts[i - step]
                d.z = 0.0
                d = d.normalized() if d.length > 1e-6 else prev
                a = flat_angle(prev, d)
                j = i - step                         # the joint this segment bends at
                lim = LIMIT[j] * (0.5 if j == ANCHOR else 1.0)   # the anchor's bend is shared by both sides
                if abs(a) > lim:
                    a = math.copysign(lim, a)
                    d = rotate_flat(prev, a)
                seg = self.seg[i - 1] if step > 0 else self.seg[i]
                pts[i] = pts[i - step] + d * seg
                prev = d
        for j in range(1, n - 1):                    # how much each joint bends, from the points themselves
            a = pts[j - 1] - pts[j]
            b = pts[j] - pts[j + 1]
            bends[j] = flat_angle(b, a)
        # the wave across, along each joint's own left
        out = []
        for i, p in enumerate(pts):
            ahead = (pts[i - 1] - p) if i > 0 else -(pts[1] - p)
            ahead.z = 0.0
            left = Vector((-ahead.y, ahead.x, 0.0)).normalized()
            off = self.amp(self.x[i]) * math.sin(2 * math.pi * (FREQ * t - self.x[i] / LAMBDA))
            q = p + left * off
            q.z = self.pts[i].z
            out.append(q)
        return out, bends

    def rigid(self, targets):
        """The chain rebuilt with the rig's own lengths: from the pelvis forward to the snout and back to the tail's
        tip, each segment pointing at its target."""
        n = len(targets)
        j = [None] * n
        j[6] = targets[6]
        for i in range(5, -1, -1):
            j[i] = j[i + 1] + (targets[i] - j[i + 1]).normalized() * self.seg[i]
        for i in range(7, n):
            j[i] = j[i - 1] + (targets[i] - j[i - 1]).normalized() * self.seg[i - 1]
        return j

    def fk_one(self, nm, basis, pose):
        p = self.parent[nm]
        b = basis.get(nm, Matrix.Identity(4))
        return self.rest[nm] @ b if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm] @ b

    def basis_for(self, nm, want, pose):
        p = self.parent[nm]
        base = self.rest[nm] if p is None else pose[p] @ self.rest[p].inverted() @ self.rest[nm]
        return base.inverted() @ want


def bone_frame(head, y, left):
    y = y.normalized()
    x = (left - y * left.dot(y)).normalized()
    z = x.cross(y)
    m = Matrix.Identity(4)
    for i in range(3):
        m[i][0], m[i][1], m[i][2], m[i][3] = x[i], y[i], z[i], head[i]
    return m


# the bones the centre line poses: (bone, joint index of its head, of its tail)
SEGMENTS = [("hips", 5, 6), ("spine_01", 5, 4), ("spine_02", 4, 3), ("spine_03", 3, 2), ("neck_01", 2, 1),
            ("head", 1, 0)] + [("tail_%02d" % i, 5 + i, 6 + i) for i in range(1, 9)]
# held limbs, in the rest frame of the bone they ride on: (IK target, rides on, hock / wrist point, toe / finger way)
FOLD = {"ik_hand_l": ("spine_03", Vector((0.30, -0.56, 0.24)), Vector((0.05, 1.0, -0.15))),
        "ik_hand_r": ("spine_03", Vector((-0.30, -0.56, 0.24)), Vector((-0.05, 1.0, -0.15))),
        "ik_foot_l": ("hips", Vector((0.27, 0.46, 0.22)), Vector((0.05, 1.0, -0.1))),
        "ik_foot_r": ("hips", Vector((-0.27, 0.46, 0.22)), Vector((-0.05, 1.0, -0.1)))}
STROKE_OUT = Vector((0.58, 0.22, 0.14))      # the inner hind foot's stroke: out and forward, then swept back


def pose_at(body, t):
    u = CROC_V * t
    rig = body.rig
    basis = {}
    pose = {}
    # the root where the mover puts it (T.Croc: on the loop, facing a little ahead along it)
    p, _ = path(u)
    pa, _ = path(u + 0.05)
    fwd = (pa - p).normalized()
    yaw = math.atan2(fwd.x, -fwd.y)          # 0 facing -Y, +90 facing +X (the rig's left)
    R = Matrix.Rotation(yaw, 4, "Z")         # Rz(+90) turns -Y into +X
    basis["root"] = body.rest["root"].inverted() @ (Matrix.Translation(p) @ R) @ body.rest["root"]
    pose["root"] = body.fk_one("root", basis, pose)
    targets, bends = body.centre(u, t)
    j = body.rigid(targets)
    for nm, a, b in SEGMENTS:
        head, tail = j[a], j[b]
        fwd_body = (j[a - 1] - j[a]) if a > 0 else (j[0] - j[1])
        if nm.startswith("tail") or nm == "hips":
            fwd_body = head - tail
        fwd_body.z = 0.0
        left = Vector((-fwd_body.y, fwd_body.x, 0.0)).normalized()
        want = bone_frame(head, tail - head, left)
        par = body.parent[nm]
        if par not in pose:
            pose[par] = body.fk_one(par, basis, pose)
        basis[nm] = body.basis_for(nm, want, pose)
        pose[nm] = want
    # the limbs held back along the flanks; the inner (left) hind foot strokes in the turn, one stroke a tail beat
    k = turning(u)
    stroke = math.sin(math.pi * k) * max(0.0, math.sin(2 * math.pi * FREQ * t)) if 0.0 < k < 1.0 else 0.0
    for tgt, (ride, at, way) in FOLD.items():
        ride_m = pose[ride] @ body.rest[ride].inverted()
        pt = at.copy()
        dr = way.copy()
        if tgt == "ik_foot_l" and stroke > 0.0:
            pt = at.lerp(STROKE_OUT, stroke)
            dr = way.lerp(Vector((0.6, 0.8, -0.2)), stroke)
        wp = ride_m @ pt
        wd = (ride_m.to_3x3() @ dr).normalized()
        left = (ride_m.to_3x3() @ Vector((1.0, 0.0, 0.0))).normalized()
        want = bone_frame(wp, wd, left)
        basis[tgt] = body.basis_for(tgt, want, pose)
    return basis, max(abs(b) for b in bends), bends


ANIMATED = ["root"] + [s[0] for s in SEGMENTS] + list(FOLD)


def key_swim(rig):
    body = Body(rig)
    frames = int(round(SECONDS * FPS))
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    most = [0.0] * len(CHAIN)
    for f in range(frames + 1):
        t = f / FPS
        basis, _, bends = pose_at(body, t)
        for i, b in enumerate(bends):
            most[i] = max(most[i], abs(b))
        for nm in ANIMATED:
            pb = rig.pose.bones[nm]
            pb.matrix_basis = basis.get(nm, Matrix.Identity(4))
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, frames
    print("[swim] %.2f Hz tail beat (period %.2f s), wavelength %.2f m, tail amplitude %.2f m, %.1f m/s"
          % (FREQ, 1.0 / FREQ, LAMBDA, A_TIP, CROC_V))
    print("[swim] most sideways bend per joint (deg, snout back; the limit hit = '*'): " +
          " ".join("%d:%.0f%s" % (j, most[j], "*" if most[j] >= LIMIT[j] - 0.01 else "") for j in sorted(LIMIT)))
    return frames, body


def check(rig, frames, body):
    """The bones' heads where their parents' tails are (no stretch), the snout on the loop."""
    sc = bpy.context.scene
    gap = 0.0
    drift, drift_t = 0.0, 0.0
    snout_off = 0.0
    for f in range(0, frames + 1, 3):
        sc.frame_set(f)
        for nm, a, b in SEGMENTS:
            pb = rig.pose.bones[nm]
            if pb.parent is None:
                continue
            # where its head sits on its parent at rest, carried by the parent's pose: no stretch means no gap
            par = pb.parent
            at = par.matrix @ par.bone.matrix_local.inverted() @ pb.bone.head_local
            if par.name == "root":           # the body's own place against the mover's point (its drift)
                drift = max(drift, (pb.head - at).length)
                if (pb.head - at).length >= drift - 1e-9:
                    drift_t = f / FPS
            else:
                gap = max(gap, (pb.head - at).length)
        sn = rig.pose.bones["head"].tail
        want, _ = path(CROC_V * f / FPS + body.d[0])
        snout_off = max(snout_off, (Vector((sn.x, sn.y, 0)) - want).length)
    print("[swim check] largest gap between a bone and where its parent carries it %.3f m; snout off the loop at most "
          "%.3f m; the pelvis off the mover's point (the root) at most %.3f m (t %.2f s)" % (gap, snout_off, drift, drift_t))


# ------------------------------------------------------------------ pictures
def image_material(name, rgb):
    im = bpy.data.images.new(name, 8, 8)
    px = np.zeros((8, 8, 4), np.float32)
    px[..., :3] = rgb
    px[..., 3] = 1.0
    im.pixels.foreach_set(px.ravel())
    im.pack()
    mat = bpy.data.materials.new(name)
    try:
        mat.use_nodes = True
    except AttributeError:
        pass
    nt = mat.node_tree
    bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = im
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs[0], bsdf.inputs[0])
    nt.nodes.active = tex
    return mat


def plane(name, z, size, rgb, centre=(0.8, -2.0)):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(centre[0], centre[1], z))
    ob = bpy.context.active_object
    ob.name = name
    ob.data.materials.append(image_material(name + "_mat", rgb))
    return ob


def loop_line():
    pts = [path(u)[0] for u in np.arange(-2.0, S1 + math.pi * CROC_TURN_R + 4.0, 0.05)]
    verts, faces = [], []
    for i, p in enumerate(pts):
        nxt = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        side = Vector((-nxt.y, nxt.x, 0.0)).normalized() * 0.02
        verts += [p + side + Vector((0, 0, -0.55)), p - side + Vector((0, 0, -0.55))]
        if i:
            faces.append((2 * i - 2, 2 * i - 1, 2 * i + 1, 2 * i))
    me = bpy.data.meshes.new("loop")
    me.from_pydata([tuple(v) for v in verts], [], faces)
    ob = bpy.data.objects.new("loop", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(image_material("loop_mat", (0.15, 0.15, 0.15)))
    return ob


def render_video(path_out):
    sc = bpy.context.scene
    img = sc.render.image_settings
    if "media_type" in img.bl_rna.properties:
        img.media_type = "VIDEO"
    img.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "HIGH"
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    sc.render.filepath = path_out
    bpy.ops.render.render(animation=True)
    if "media_type" in img.bl_rna.properties:
        img.media_type = "IMAGE"
    img.file_format = "PNG"
    clip = bpy.data.movieclips.load(path_out)
    secs = clip.frame_duration / clip.fps
    print("[swim video] %s: %d frames at %.1f fps = %.2f s" % (os.path.basename(path_out), clip.frame_duration, clip.fps, secs))
    bpy.data.movieclips.remove(clip)
    return secs


def main():
    bpy.ops.wm.open_mainfile(filepath=RIG_BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.endswith(" hi"):
            o.hide_render = True
    frames, body = key_swim(rig)
    check(rig, frames, body)
    if not (OPT.get("stills") or OPT.get("video") or OPT.get("save")):
        return
    L.setup_workbench(1280, 720, "TEXTURE")
    floor = plane("floor", -0.6, 30.0, (0.72, 0.74, 0.70))
    line = loop_line()
    water = plane("water", FLOAT_BELOW, 30.0, (0.22, 0.38, 0.40))
    top = L.look_camera(Vector((0.8, -2.6, 0.0)), (0.0, 0.0, 1.0), size=8.5, dist=20.0, name="top")
    game = L.look_camera(Vector((0.8, -3.6, 0.3)), (-0.55, 0.62, 0.56), lens=35, dist=7.0, name="game")
    sh = sc.display.shading
    # no shadows: Workbench draws them as shadow volumes, and the mouth's open edges throw long dark streaks
    # across the water (a thin line from the body to the frame's edge); the floor's shadow also read as a second animal
    sh.show_shadows = False
    shots = []
    if OPT.get("stills"):
        os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
        water.hide_render = True
        sc.camera = top
        sc.render.resolution_x, sc.render.resolution_y = 720, 720
        for i, t in enumerate((0.0, 1.5, 3.0, 4.0, 5.0, 6.0, 7.0, 8.5)):
            sc.frame_set(int(round(t * FPS)))
            pth = os.path.join(STILLS, "work", "croc_swim_top_%d.png" % i)
            L.shoot(pth)
            shots.append(pth)
        L.sheet(shots, 4, os.path.join(STILLS, "croc_swim_top.png"))
        water.hide_render = False
        floor.hide_render = line.hide_render = True
        sc.camera = game
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        sc.frame_set(int(round(4.5 * FPS)))
        L.shoot(os.path.join(STILLS, "croc_swim_game.png"))
        floor.hide_render = line.hide_render = False
    if OPT.get("video"):
        water.hide_render = True
        sc.camera = top
        sc.render.resolution_x, sc.render.resolution_y = 960, 960
        render_video(os.path.join(STILLS, "croc_swim_top.mp4"))
        water.hide_render = False
        floor.hide_render = line.hide_render = True
        sc.camera = game
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        render_video(os.path.join(STILLS, "croc_swim_game.mp4"))
    if OPT.get("save"):
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=SWIM_BLEND, copy=True)


if __name__ == "__main__":            # rm_anim_crocodile_hunt.py imports the helpers above
    main()
