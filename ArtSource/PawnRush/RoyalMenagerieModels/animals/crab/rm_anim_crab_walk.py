"""rm_anim_crab_walk.py - the crab's sideways walk on the map's own clock (R1121, beat 5), the first motion test.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crab_walk.py
        -- [--crab=0..3] [--check] [--video] [--stills] [--samples=N]

Opens rm_anim_crab.blend (rm_anim_crab.py makes it), keys one map cycle (RoyalMenagerieTimes.CrabCycle, 10 s: 4.5 m out
at CrabV, 0.5 s stop, back, 0.5 s stop) and saves nothing into the rig file: the walk goes to rm_anim_crab_walk.blend.

Everything is a function of the map's time t (ObstacleClock in Unity), as the four crabs' movers are:
  x(t)    = CrabShift(t)                     the file's offset, out along the crab's left (+X here) first
  d(t)    = the distance walked so far       (0 .. 9 m a cycle, still while the crab stops)
  phase   = d / STRIDE + PHI0 + leg offset   so a foot in stance never slides: it is planted where the body is at the
                                             middle of that stance, whatever the body does meanwhile (the turn too)
STRIDE = 9 m / M with M whole, so every cycle repeats exactly, and PHI0 puts both stops inside the short window in
which all eight feet are down (double support), so a crab never stops with legs in the air.

The numbers and where they come from are in NOTES.md ("움직임 연구"). In short: alternating tetrapod (Schreiner 2004:
all four crab species walking sideways "predominately" used it; Martinez et al. 1998: alternating tetrapod or
metachronal on land), duty factor 0.57 (Martinez et al. 1998, Table 1, Grapsus on land, all legs), leading legs
pull and trailing legs push (Fraser 2001 after Clarac & Coulmance 1971: here it falls out of the planted feet - the
leading side's feet are drawn in, the trailing side's pushed out), and the stride from the rig's own reach.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv      # rm_anim_crab reads its own options
import rm_anim_crab as R                                                 # noqa: E402
sys.argv = _argv

OPT = {}
for a in _argv[_argv.index("--") + 1:] if "--" in _argv else []:
    k, _, v = a.lstrip("-").partition("=")
    OPT[k] = v if v else True

WALK_BLEND = os.path.join(HERE, "rm_anim_crab_walk.blend")
FPS = 30

# The map (RoyalMenagerieTimes.cs): CrabV 1, CrabSwing 4.5, CrabStop 0.5, CrabCycle = 2 (4.5 / 1 + 0.5) = 10 s
CRAB_V, CRAB_SWING, CRAB_STOP = 1.0, 4.5, 0.5
CRAB_CYCLE = 2.0 * (CRAB_SWING / CRAB_V + CRAB_STOP)
WALKED = 2.0 * CRAB_SWING                     # metres walked a cycle

# The gait
DUTY = 0.57             # Martinez, Full & Koehl 1998, Table 1: on land, all legs 0.57 +- 0.021
LIFT = 0.16             # swing clearance at the dactyl tip per metre of leg (no measured value found: 0.18 m
                        # for the 1.1 m middle legs, 0.12 m for the 0.77 m hind legs)
DROP = -0.09            # the body sits this much lower than the bind pose: the bind's hind feet hang 8 cm up
BOB = 0.02              # +- body rise, highest at each tetrapod's mid stance (inverted pendulum; Blickhan & Full
                        # 1987 found pendulum exchange in walking crabs - the size here is an estimate, not measured)
TILT = 3.0              # deg, the leading side up (Martinez 1998 Table 7: 3 +- 2 deg about the long axis, on land)
YAW = 1.5               # deg, the body's small turn with each tetrapod's push (Table 7: yaw 1 +- 5 deg)
GROUP_A = R.GROUP_A     # leg1_l leg3_l leg2_r leg4_r  (the other four are B, half a stride later)
GROUP_B = R.GROUP_B
# Each foot's resting spot: the bind pose's tip moved `tuck` m in toward the body (along X) and dy along Y. The bind
# pose's legs reach almost straight out (merus-carpus 121-135 deg inside; Grapsus walks at 93 deg mean, 68-119 -
# Martinez 1998 Table 6), so the feet come in. Found by `--search` (NOTES.md): every point of a stance and the lifted
# swing reachable with the body 0.06 .. 0.12 m low, the knee near 100 deg; the hind legs, short, come 0.2 m forward.
NEUTRAL = {("leg1", "l"): (0.35, 0.05), ("leg2", "l"): (0.30, 0.0), ("leg3", "l"): (0.35, 0.05), ("leg4", "l"): (0.0, -0.20),
           ("leg1", "r"): (0.30, 0.05), ("leg2", "r"): (0.35, -0.05), ("leg3", "r"): (0.30, 0.0), ("leg4", "r"): (0.0, -0.20)}

# The four crabs of the file: each its own whole number of strides a cycle (7: 1.29 m, 0.78 Hz / 8: 1.13 m, 0.89 Hz -
# individual crabs' stride frequency spreads +-13 %, Martinez 1998 Table 1: 1.17 +- 0.15 Hz; 6 strides of 1.5 m are
# out of the hind legs' reach), which tetrapod lands first, and a fixed small offset per leg (real crabs rarely keep
# a strict tetrapod: Evoy & Ayers 1982, in Fraser 2001)
CRABS = [dict(M=7, phi0=0.03, seed=11), dict(M=8, phi0=0.53, seed=23), dict(M=8, phi0=0.03, seed=37), dict(M=7, phi0=0.53, seed=51)]
JITTER = 0.022          # +- of a stride; keeps all eight feet down at each stop (double support 0 .. DUTY - 0.5)


def log(*a):
    print("[crab walk]", *a, flush=True)


def unit_hash(*k):
    """A fixed number in [0, 1) from integers (the same on every PC: no random state)."""
    h = 2166136261
    for x in k:
        for b in int(x).to_bytes(4, "little", signed=True):
            h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return (h >> 8) / float(1 << 24)


# ------------------------------------------------------------------------------------------- the map's clock

def crab_shift(t):
    """RoyalMenagerieTimes.CrabShift: the offset along the file."""
    u, go = t % CRAB_CYCLE, CRAB_SWING / CRAB_V
    if u < go: return u * CRAB_V
    u -= go
    if u < CRAB_STOP: return CRAB_SWING
    u -= CRAB_STOP
    if u < go: return CRAB_SWING - u * CRAB_V
    return 0.0


def walked(t):
    """The distance walked since t = 0 (still while the crab stops)."""
    n, u = divmod(t, CRAB_CYCLE)
    go = CRAB_SWING / CRAB_V
    d = min(u, go) * CRAB_V + max(0.0, min(u - go - CRAB_STOP, go)) * CRAB_V
    return n * WALKED + d


def x_at(d):
    """Where the body is once it has walked d (out, then back)."""
    u = d % WALKED
    return u if u <= CRAB_SWING else WALKED - u


def spring(t, omega, zeta):
    """The body's lag behind the mover: a damped spring answering each step in the mover's speed (4 a cycle)."""
    u = t % CRAB_CYCLE
    go = CRAB_SWING / CRAB_V
    steps = ((0.0, CRAB_V), (go, -CRAB_V), (go + CRAB_STOP, -CRAB_V), (2 * go + CRAB_STOP, CRAB_V))
    wd = omega * math.sqrt(1 - zeta * zeta)
    out = 0.0
    for t0, dv in steps:
        for back in (0.0, CRAB_CYCLE):             # the last stop's answer runs on into the next cycle
            s = u - t0 + back
            if 0 <= s < 3.0:
                out += -dv / wd * math.exp(-zeta * omega * s) * math.sin(wd * s)
    return out


# ------------------------------------------------------------------------------------------------ the gait

class Gait:
    def __init__(self, crab, rig):
        c = CRABS[crab]
        self.stride = WALKED / c["M"]
        self.phi0 = c["phi0"]
        self.legs = {}
        for i, (limb, side) in enumerate(R.LEGS):
            t0 = R.leg_tip_rest(rig, limb, side)
            sx = 1 if side == "l" else -1
            tuck, dy = NEUTRAL[(limb, side)]
            off = 0.0 if (limb, side) in GROUP_A else 0.5
            jit = JITTER * (2 * unit_hash(c["seed"], i) - 1)
            length = sum(rig.data.bones[R.bone_name(limb, side, g)].length for g in ("merus", "carpus", "propodus", "dactyl"))
            self.legs[(limb, side)] = dict(N=Vector((t0.x - sx * tuck, t0.y + dy, 0.0)), off=off + jit, lift=LIFT * length)

    def phase(self, d, leg):
        return d / self.stride + self.phi0 + self.legs[leg]["off"]

    def planted(self, n, leg):
        """Where stance n of a leg puts its foot: under its resting spot as the body stands mid-stance."""
        L = self.legs[leg]
        d_mid = (n + DUTY / 2 - self.phi0 - L["off"]) * self.stride
        return L["N"] + Vector((x_at(d_mid), 0.0, 0.0))

    def foot(self, t, leg):
        """The foot's world point at map time t, and whether it is on the sand."""
        p = self.phase(walked(t), leg)
        n = math.floor(p); f = p - n
        if f < DUTY:
            return self.planted(n, leg), True
        s = (f - DUTY) / (1 - DUTY)
        a, b = self.planted(n, leg), self.planted(n + 1, leg)
        h = s * s * s * (10 - 15 * s + 6 * s * s)                  # minimum-jerk reach
        lift = self.legs[leg]["lift"] * math.sin(math.pi * min(1.0, s ** 0.85))   # up a little early, set down gently
        return a.lerp(b, h) + Vector((0, 0, lift)), False

    def body(self, t):
        """The body's offset from the mover (bob, lag) and its turn (lean, yaw), all from t."""
        d = walked(t)
        p = d / self.stride + self.phi0
        bob = BOB * math.cos(2 * math.pi * 2 * (p - DUTY / 2))      # high at each tetrapod's mid stance
        lag = spring(t, 2 * math.pi * 3.0, 0.6)                      # ~2.6 cm behind at a start, past at a stop
        v = (crab_shift(t + 0.05) - crab_shift(t - 0.05)) / 0.1      # the mover's speed, eased over 0.1 s
        lean = -TILT * v / CRAB_V                                     # rotation about +Y: + lowers +X; leading side up
        yaw = YAW * math.sin(2 * math.pi * p) * min(1.0, abs(v))
        return Vector((lag, 0.0, DROP + bob)), lean, yaw, v


# ------------------------------------------------------------------------------------------------ keying

SHARE = (0.6, 0.15, 0.25)    # how a change of bend shares out over merus-carpus, carpus-propodus, propodus-dactyl
BENDS = ((20.0, 120.0), (0.0, 60.0), (-5.0, 60.0))   # deg off straight each of those hinges may reach (curled = +)


class Legs:
    """Each leg posed in closed form (no iterative IK: Blender's solver folded knees on single frames, and Unity
    must get the same answer every time). A crab leg moves sideways mostly at the leg's lift at the body
    (coxa-basis), the merus-carpus hinge - the joint the legs "pivot primarily about" (Martinez 1998) - and the
    propodus-dactyl hinge (Vidal-Gadea et al. 2008: CB, MC and PD move the leg in the transverse plane; the
    thorax-coxa angle stays near perpendicular in Carcinus, 159-175 deg). So the merus turns at the hip (a ball) to
    stand the leg's plane upright through the foot and to lift the leg (CB); in that plane the three hinges curl
    together, a change of bend shared SHARE between them (an assumption: no measured split was found), within BENDS
    - one number found by bisection, so no knee can ever fold the wrong way."""

    def __init__(self, rig):
        self.rig = rig
        self.rest = {}
        z = Vector((0, 0, 1))
        for limb, side in R.LEGS:
            bones = [rig.data.bones[R.bone_name(limb, side, s)] for s in ("merus", "carpus", "propodus", "dactyl")]
            hip, tip = bones[0].head_local, bones[-1].tail_local
            d = tip - hip; d.z = 0; d.normalize()
            ax = (bones[0].matrix_local.to_3x3() @ Vector((1, 0, 0))).normalized()
            sign = 1.0 if d.cross(z).dot(ax) > 0 else -1.0
            th = [math.atan2((b.tail_local - b.head_local).dot(z), (b.tail_local - b.head_local).dot(d)) for b in bones]
            lens = [(b.tail_local - b.head_local).length for b in bones]
            bend0 = [math.degrees(th[k] - th[k + 1]) for k in range(3)]     # + = curled down toward the foot
            self.rest[(limb, side)] = dict(lens=lens, bend0=bend0, sign=sign, d=d)
        self.clamped = 0

    def chain(self, leg, s):
        """The tip in the merus' own frame (x along the merus) for bend share s, and the bends."""
        r = self.rest[leg]
        bends = [r["bend0"][k] + SHARE[k] * s for k in range(3)]
        ang, x, y = 0.0, r["lens"][0], 0.0
        for k in range(3):
            ang -= math.radians(bends[k])
            x += r["lens"][k + 1] * math.cos(ang); y += r["lens"][k + 1] * math.sin(ang)
        return x, y, bends

    def s_range(self, leg):
        r = self.rest[leg]
        lo = max((BENDS[k][0] - r["bend0"][k]) / SHARE[k] for k in range(3))
        hi = min((BENDS[k][1] - r["bend0"][k]) / SHARE[k] for k in range(3))
        return lo, hi

    def solve(self, leg, u, v):
        """Plane coordinates of the foot from the hip (u out, v up) -> merus angle above level, bends (deg)."""
        D = math.hypot(u, v)
        lo, hi = self.s_range(leg)
        f = lambda s: math.hypot(*self.chain(leg, s)[:2]) - D
        if f(lo) < 0 or f(hi) > 0:                                  # nearer than fully curled / beyond straight
            self.clamped += 1
            s = lo if f(lo) < 0 else hi
        else:
            for _ in range(40):
                mid = (lo + hi) / 2
                if f(mid) > 0: lo = mid
                else: hi = mid
            s = (lo + hi) / 2
        x, y, bends = self.chain(leg, s)
        return math.atan2(v, u) - math.atan2(y, x), bends

    def pose(self, leg, target):
        """Set the leg's four bones so the dactyl's tip is at target (armature space)."""
        pb = self.rig.pose.bones
        r = self.rest[leg]
        bones = [pb[R.bone_name(leg[0], leg[1], s)] for s in ("merus", "carpus", "propodus", "dactyl")]
        bpy.context.view_layer.update()
        hip = bones[0].head.copy()
        z = Vector((0, 0, 1))
        e = target - hip; e.z = 0
        e = e.normalized() if e.length > 1e-3 else r["d"]
        n = e.cross(z).normalized() * r["sign"]
        alpha, bends = self.solve(leg, (target - hip).dot(e), (target - hip).dot(z))
        ang, at = alpha, hip
        for k, b in enumerate(bones):
            y = e * math.cos(ang) + z * math.sin(ang)
            b.matrix = basis(n, y, at)
            bpy.context.view_layer.update()                     # the next bone's matrix is set under this one
            at = at + y * r["lens"][k]
            if k < 3: ang -= math.radians(bends[k])
        bpy.context.view_layer.update()
        return bends


def basis(x, y, at):
    x = (x - y * x.dot(y)).normalized()
    zz = x.cross(y).normalized()
    M = Matrix((x, y, zz)).transposed().to_4x4()
    M.translation = at
    return M


def key_cycle(rig, gait, frames):
    sc = bpy.context.scene
    pb = rig.pose.bones
    for leg in R.LEGS:                                          # the rig's IK is for posing by hand: off here
        for con in pb[R.bone_name(leg[0], leg[1], "dactyl")].constraints: con.mute = True
    legs = Legs(rig)
    rig.animation_data_create()
    rig.animation_data.action = bpy.data.actions.new("CrabWalk")
    for f in frames:
        t = f / FPS
        R.reset(rig)
        x = crab_shift(t)
        rig.location = (x, 0.0, 0.0)
        rig.keyframe_insert("location", frame=f)
        off, lean, yaw, v = gait.body(t)
        R.body_to(rig, off, tilt_y=lean)
        if yaw: R.rot_about(pb["body"], (0, 0, 1), yaw)
        for side in "lr":                                         # the eyes kept upright (statocyst reflex)
            R.rot_about(pb[R.bone_name("eyestalk", side, "")], (0, 1, 0), -lean)
            # the claws, held still in front while walking (Martinez 1998: not used in locomotion), swing a little
            # behind the body's lag (their own spring, softer)
            sway = math.degrees(spring(t - 0.04, 2 * math.pi * 2.2, 0.45) / 0.9)
            R.rot_about(pb[R.bone_name("claw", side, "merus")], (0, 0, 1), sway * (1 if side == "l" else -1) * -1)
        for leg in R.LEGS:
            p, _ = gait.foot(t, leg)
            legs.pose(leg, p - Vector((x, 0.0, 0.0)))
        for b in pb:
            b.keyframe_insert("location", frame=f)
            b.keyframe_insert("rotation_quaternion", frame=f)
    for fc in rig.animation_data.action.fcurves if hasattr(rig.animation_data.action, "fcurves") else []:
        for k in fc.keyframe_points: k.interpolation = 'LINEAR'
    sc.frame_start, sc.frame_end = frames[0], frames[-1]
    log("feet out of the leg's reach (clamped): %d of %d" % (legs.clamped, len(frames) * len(R.LEGS)))


def check(rig, gait, frames):
    """Feet sliding while down, reach errors, merus-carpus angles, feet down, ground."""
    sc = bpy.context.scene; pb = rig.pose.bones
    slide, err, low_z, worst = {}, 0.0, 9.0, {}
    mc = {leg: [999, -999] for leg in R.LEGS}
    down_counts, stop_down = [], []
    for f in frames:
        sc.frame_set(f)
        t = f / FPS
        down = 0
        for leg in R.LEGS:
            n = lambda s: R.bone_name(leg[0], leg[1], s)
            tip = rig.matrix_world @ pb[n("dactyl")].tail
            want, on = gait.foot(t, leg)
            e = (tip - want).length
            err = max(err, e)
            if e > worst.get(leg, (0, 0))[0]: worst[leg] = (e, f, on)
            low_z = min(low_z, tip.z)
            if on:
                down += 1
                slide.setdefault(leg, []).append(tip.copy())
            u = (pb[n("merus")].tail - pb[n("merus")].head).normalized()
            w = (pb[n("carpus")].tail - pb[n("carpus")].head).normalized()
            a = 180 - math.degrees(u.angle(w))
            mc[leg][0] = min(mc[leg][0], a); mc[leg][1] = max(mc[leg][1], a)
        down_counts.append(down)
        u = t % CRAB_CYCLE
        if 4.5 < u < 5.0 or 9.5 < u < 10.0: stop_down.append(down)
    log("IK reach error max %.4f m, lowest tip z %.4f m" % (err, low_z))
    log("feet down: mean %.2f, min %d, max %d; during the stops min %d" % (
        sum(down_counts) / len(down_counts), min(down_counts), max(down_counts), min(stop_down) if stop_down else -1))
    for leg in R.LEGS:
        w = worst.get(leg, (0.0, -1, None))
        log("  %s_%s merus-carpus %.0f .. %.0f deg, worst miss %.3f m at frame %d (%s)" % (
            leg[0], leg[1], mc[leg][0], mc[leg][1], w[0], w[1], "down" if w[2] else "swing"))
    return err, low_z, down_counts, stop_down, mc


def search(rig, half):
    """Each foot's resting spot for a stance sweep of +-half: every point reachable, the knee (merus-carpus) near
    100 deg inside and within 65..130 (Grapsus on land 68..119, mean 93 - Martinez 1998 Table 6)."""
    legs = Legs(rig)
    z = Vector((0, 0, 1))
    for drop in (-0.06, -0.09, -0.12):
        log("--- half %.3f  body %+.2f" % (half, drop))
        for leg in R.LEGS:
            hip = rig.data.bones[R.bone_name(leg[0], leg[1], "merus")].head_local + Vector((0, 0, drop))
            t0 = R.leg_tip_rest(rig, *leg); sx = 1 if leg[1] == "l" else -1
            best = None
            for i in range(0, 15):
                tuck = i * 0.05
                # fore and aft only a little (the feet keep their spacing along the body; the short hind legs
                # may come forward to reach the sand)
                for dy in (-0.2, -0.15, -0.1, -0.05, 0.0) if leg[0] == "leg4" else (-0.05, 0.0, 0.05):
                    N = Vector((t0.x - sx * tuck, t0.y + dy, 0.0))
                    legs.clamped = 0
                    mcs, alphas = [], []
                    length = sum(rig.data.bones[R.bone_name(leg[0], leg[1], g)].length for g in ("merus", "carpus", "propodus", "dactyl"))
                    for dx, lift in ((-half, 0), (-half / 2, 0), (0, 0), (half / 2, 0), (half, 0), (0, LIFT * length)):
                        T = N + Vector((dx, 0, lift)) - hip
                        e = T.copy(); e.z = 0; e.normalize()
                        a, bends = legs.solve(leg, T.dot(e), T.dot(z))
                        mcs.append(180 - bends[0]); alphas.append(math.degrees(a))
                    score = legs.clamped * 100 + abs(sum(mcs[:5]) / 5 - 100) / 5 + max(0, max(mcs) - 130) + max(0, 65 - min(mcs))
                    if best is None or score < best[0]:
                        best = (score, tuck, dy, min(mcs), max(mcs), sum(mcs[:5]) / 5, min(alphas), max(alphas), legs.clamped)
            sc_, tuck, dy, mn, mx, mean, amin, amax, cl = best
            log("NEUTRAL %s_%s tuck %.2f dy %+.2f  knee %.0f..%.0f mean %.0f  merus lift %.0f..%.0f deg  clamped %d score %.1f"
                % (leg[0], leg[1], tuck, dy, mn, mx, mean, amin, amax, cl, sc_))


def ground(sc):
    me = bpy.data.meshes.new("Sand")
    import bmesh
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=14); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("Sand", me); sc.collection.objects.link(ob); ob.location = (2.25, 0, 0)
    m = bpy.data.materials.new("SandMat"); m.use_nodes = True
    nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    chk = nt.nodes.new("ShaderNodeTexChecker"); chk.inputs["Scale"].default_value = 28.0     # 0.5 m squares
    chk.inputs["Color1"].default_value = (0.52, 0.42, 0.28, 1); chk.inputs["Color2"].default_value = (0.47, 0.38, 0.25, 1)
    nt.links.new(chk.outputs[0], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.95
    me.materials.append(m)
    return ob


def footprints(sc, gait, frames):
    """A dark spot where each stance put its foot, from that moment on (the sand's sideways track)."""
    m = bpy.data.materials.new("PrintMat"); m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (0.20, 0.15, 0.09, 1); bsdf.inputs["Roughness"].default_value = 1.0
    proto = bpy.data.meshes.new("Print")
    import bmesh
    bm = bmesh.new(); bmesh.ops.create_circle(bm, cap_ends=True, segments=12, radius=0.05); bm.to_mesh(proto); bm.free()
    proto.materials.append(m)
    seen = {}
    for f in frames:
        t = f / FPS
        for leg in R.LEGS:
            p = gait.phase(walked(t), leg); n = math.floor(p)
            if p - n < DUTY and (leg, n) not in seen: seen[(leg, n)] = f
    for (leg, n), f0 in seen.items():
        ob = bpy.data.objects.new("Print", proto); sc.collection.objects.link(ob)
        ob.location = gait.planted(n, leg) + Vector((0, 0, 0.003))
        ob.scale = (0.001, 0.001, 0.001); ob.keyframe_insert("scale", frame=max(frames[0], f0 - 1))
        ob.scale = (1, 1, 1); ob.keyframe_insert("scale", frame=f0)
    return len(seen)


def render_setup(sc, samples):
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = eng; break
        except TypeError:
            continue
    try: sc.eevee.taa_render_samples = samples
    except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new("Sky"); w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.70, 0.78, 0.88, 1); bg.inputs[1].default_value = 0.55; sc.world = w
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); sc.collection.objects.link(sun)
    sun.data.energy = 2.6; sun.data.angle = math.radians(4)
    sun.rotation_euler = (math.radians(42), 0, math.radians(-25))
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cu = bpy.data.curves.new("Label", 'FONT')
    if os.path.exists(R.FONT): cu.font = bpy.data.fonts.load(R.FONT)
    cu.size = 0.026
    txt = bpy.data.objects.new("Label", cu); sc.collection.objects.link(txt); txt.parent = cam
    txt.location = (-0.48, 0.20, -1.0)     # inside the frame for lenses 30 .. 35
    tm = bpy.data.materials.new("LabelMat"); tm.use_nodes = True
    e = tm.node_tree.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (0.03, 0.03, 0.03, 1)
    out = next(n for n in tm.node_tree.nodes if n.type == "OUTPUT_MATERIAL")
    tm.node_tree.links.new(e.outputs[0], out.inputs[0]); cu.materials.append(tm)
    return cam, txt


def aim_cam(cam, loc, at, lens):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()


def main():
    crab = int(OPT.get("crab", 0))
    bpy.ops.wm.open_mainfile(filepath=R.BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig = bpy.data.objects["Crab_Rig"]
    if "search" in OPT:
        for half in (WALKED / 7 * DUTY / 2, WALKED / 8 * DUTY / 2): search(rig, half)
        return
    gait = Gait(crab, rig)
    frames = list(range(0, int(round(CRAB_CYCLE * FPS)) + 1))      # 0 .. 300: one cycle, both ends the same pose
    c = CRABS[crab]
    log("crab %d: %d strides a cycle, stride %.3f m, %.3f Hz at %.1f m/s, stance %.2f s, swing %.2f s, sweep %.3f m" % (
        crab, c["M"], gait.stride, CRAB_V / gait.stride, CRAB_V, DUTY * gait.stride / CRAB_V,
        (1 - DUTY) * gait.stride / CRAB_V, DUTY * gait.stride))
    key_cycle(rig, gait, frames)
    if "check" in OPT: check(rig, gait, frames)
    n = 0
    if "video" in OPT or "stills" in OPT:
        ground(sc)
        n = footprints(sc, gait, frames)
        cam, txt = render_setup(sc, int(OPT.get("samples", 32)))
        label = ("게 옆걸음 시험 %d — 지도 시계 10초 한 주기: 4.5 m 가고 0.5초 서고 돌아옴\n"
                 "초당 1.0 m · 보폭 %.2f m · %.2f Hz · 접지 %.0f %%" % (crab, gait.stride, CRAB_V / gait.stride, DUTY * 100))
        txt.data.body = label
        if "stills" in OPT:
            os.makedirs(R.STILLS, exist_ok=True)
            # a close view of the planted feet through one stride, from the front-left
            shots = [("wide", (2.25, -9.6, 3.0), (2.25, 0.2, 0.45), 30, False),
                     ("close", (1.7, -4.4, 1.25), (0.0, 0.0, 0.42), 35, True)]
            for name, loc, at, lens, follow in shots:
                for f in (0, 9, 18, 27, 36, 140, 150):
                    sc.frame_set(f)
                    x = crab_shift(f / FPS) if follow else 0.0
                    aim_cam(cam, Vector(loc) + Vector((x, 0, 0)), Vector(at) + Vector((x, 0, 0)), lens)
                    txt.data.body = "%s — %.2f초" % (label.split(" — ")[0], f / FPS)
                    sc.render.filepath = os.path.join(R.STILLS, "crab_walk_%d_%s_%03d.png" % (crab, name, f))
                    bpy.ops.render.render(write_still=True)
                    log("still", sc.render.filepath)
            txt.data.body = label
        if "video" in OPT:
            # the camera follows the crab a little behind (a first-order lag of 0.35 s, run in from the cycle before
            # so the first frame is already settled), front-left and low: the legs and the footprints both in view
            follow, x = [], 0.0
            for f in range(-len(frames), len(frames)):
                x += (crab_shift(f / FPS) - x) * (1 - math.exp(-1.0 / FPS / 0.35))
                if f >= 0: follow.append(x)
            for f, fx in zip(frames, follow):
                aim_cam(cam, (fx + 2.0, -5.6, 1.7), (fx, 0.0, 0.45), 32)
                cam.keyframe_insert("location", frame=f); cam.keyframe_insert("rotation_euler", frame=f)
            ims = sc.render.image_settings
            try: ims.media_type = 'VIDEO'
            except Exception: pass
            ims.file_format = 'FFMPEG'
            sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'
            sc.render.ffmpeg.constant_rate_factor = 'HIGH'
            sc.frame_start, sc.frame_end = frames[0], frames[-1] - 1        # 300 frames = 10.0 s exactly
            sc.render.filepath = os.path.join(R.STILLS, "crab_walk_%d.mp4" % crab)
            bpy.ops.render.render(animation=True)
            log("video", sc.render.filepath)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=WALK_BLEND)
    log("saved", WALK_BLEND, "footprints", n)


if __name__ == "__main__":
    main()
