# Rook anger emote (paid, the face of the set) "full broadside" - preview builder.
# Script: Docs/Project/EMOTE_SCRIPTS_ROOK.md section 3.5, steps 1-6. Shared stage / rook: rook_common.py (read-only).
#
#   blender -b --factory-startup --python build_cannon_fury.py -- <stills|video|blend> [out_dir] [views]
#
# Every device and effect here is a SIMPLE STAND-IN for judging the preview; the real ones are Unity's job, as is
# sound. Nothing in this file goes into the game.

import math, os, random, sys
import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rook_common as rc

NAME = "rook_cannon_fury"
LENGTH = 5.9                       # seconds (limit 6.0)
random.seed(7)

R = rc.setup(NAME)

# ---------------------------------------------------------------- time table (emote seconds)
STOMP1, STOMP2 = 0.73, 1.13        # landings
STAND = 1.27                       # step 2: stand tall
DRUMS = (1.33, 1.47, 1.61)
FLAG_UP = 1.50
CLANKS = (1.67, 1.77, 1.87, 1.97)  # the four small cannons come out
SPIN0 = 2.07                       # step 3
STEP = 0.27                        # one ratchet step of the turret: turn 90 deg, dead stop, fire
TURN = 0.13
SHOTS = tuple(SPIN0 + i * STEP + TURN + 0.02 for i in range(4))
STOP = SPIN0 + 4 * STEP            # 3.15: facing front again
BIG_UP = STOP + 0.04               # step 4: big cannon rises
FUSE0, FIRE = 3.36, 4.00           # fuse burns, step 5: fire
BURST = FIRE + 0.30                # rook-shaped firework
DAZE = 4.70                        # step 6
POOF = 4.98
SNAP = 5.18                        # charred flag stick breaks
SHAKE0, SHAKE1 = 5.36, 5.68

# yaw angles (degrees in the XY plane) of the four crown gaps used by the small cannons; the merlons sit at
# 30, 90 (back), 150, 210, 270 (front), 330. The firing order sends the shots alternately screen-left / screen-right.
GAP_ANGLES = (60.0, 120.0, 240.0, 300.0)
FIRE_ORDER = (0, 1, 2, 3)


def ramp(t, a, b):
    return rc.ramp(t, a, b)


def back_out(t, a, d, over=1.7):
    """0 -> 1 from a over d seconds with an overshoot (a part snapping into place)."""
    if t <= a:
        return 0.0
    u = min((t - a) / d, 1.0) - 1.0
    return 1.0 + (over + 1) * u ** 3 + over * u ** 2


# ---------------------------------------------------------------- the body
class PBody(rc.Body):
    """rc.Body plus 'puff': the whole tower swells (wider more than taller) about the floor."""
    __slots__ = ("puff",)

    def __init__(self, puff=0.0, **kw):
        super().__init__(**kw)
        self.puff = puff

    def matrix(self):
        p = self.puff
        return super().matrix() @ Matrix.Diagonal((1 + p, 1 + p, 1 + p * 0.45, 1.0))


HIP = (0.320, 0.000, 0.430)        # hands on the hips
EAR = (0.310, 0.055, 0.700)        # pressed on the sides of the tower, the "ears"
LIMP = (0.320, 0.010, 0.420)       # dazed, hanging


def hand_track(t, keys):
    """keys = [(time, (out, fwd, up))...], smooth between them."""
    if t <= keys[0][0]:
        return Vector(keys[0][1])
    for (ta, a), (tb, b) in zip(keys, keys[1:]):
        if t <= tb:
            return Vector(a).lerp(Vector(b), rc.smooth((t - ta) / (tb - ta)))
    return Vector(keys[-1][1])


REST = rc.HAND_REST
HAND_KEYS = [
    (0.00, REST),
    (0.30, (0.360, 0.080, 0.560)),     # fists up in front of the sides, boiling
    (0.50, (0.370, 0.060, 0.600)),
    (0.62, (0.390, 0.030, 0.680)),     # up for stomp 1
    (STOMP1, (0.370, 0.040, 0.400)),   # slammed down
    (0.88, (0.360, 0.060, 0.500)),
    (1.02, (0.390, 0.030, 0.690)),
    (STOMP2, (0.370, 0.040, 0.390)),
    (STAND, (0.360, 0.040, 0.420)),
    (STAND + 0.14, HIP),
    (SPIN0 - 0.06, HIP),
    (SPIN0 + 0.08, (0.420, 0.030, 0.560)),   # braced out while the turret turns
    (STOP - 0.02, (0.420, 0.030, 0.560)),
    (STOP + 0.20, (0.370, 0.050, 0.600)),
    (FUSE0 + 0.06, (0.380, 0.040, 0.640)),   # wind up, then clap onto the "ears"
    (FUSE0 + 0.17, EAR),
    (FIRE + 0.20, EAR),
    (FIRE + 0.48, (0.400, 0.040, 0.600)),    # flung loose by the blast
    (DAZE + 0.05, LIMP),
    (SHAKE0 - 0.05, LIMP),
    (SHAKE0 + 0.06, (0.430, 0.000, 0.520)),
    (SHAKE1, (0.400, 0.000, 0.500)),
    (LENGTH - 0.05, REST),
]


# Whole-body curve of the Mixamo "Stomping" clip already in the repo (ArtSource/Emotes/Pawn/Mixamo/Stomping.fbx,
# measured read-only): clip frame -> (side lean away from the stomping foot, forward lean, hips sink), each as a
# fraction of the clip's own maximum (37.3 deg, 32.9 deg, 0.204 m). Frames 11-21 = wind up and drive down,
# 21 = the foot hits, 21-35 = the hips bottom out and come back. The rook has no legs to show, so the leg lift is
# replaced by the whole tower hopping; lean and sink are carried over.
STOMP_CLIP = {11: (0.25, 0.25, 0.08), 13: (0.45, 0.49, 0.11), 15: (0.69, 0.77, 0.17), 17: (0.93, 1.00, 0.34),
              19: (1.00, 0.91, 0.65), 21: (0.90, 0.62, 0.96), 23: (0.81, 0.43, 1.00), 25: (0.75, 0.31, 0.80),
              27: (0.67, 0.25, 0.51), 29: (0.58, 0.21, 0.27), 31: (0.49, 0.17, 0.10), 33: (0.40, 0.12, 0.02),
              35: (0.32, 0.08, 0.00)}


def stomp_curve(t, a, b):
    """(lean, nod, sink) at time t for a stomp that leaves the floor at a and hits at b."""
    if t <= a or t >= b + 0.19:
        return 0.0, 0.0, 0.0
    fr = 11 + 10 * (t - a) / (b - a) if t < b else 21 + 14 * (t - b) / 0.19
    lo = min(max(int((fr - 11) // 2) * 2 + 11, 11), 33)
    w = (fr - lo) / 2.0
    lean, nod, sink = (rc.lerp(x, y, w) for x, y in zip(STOMP_CLIP[lo], STOMP_CLIP[lo + 2]))
    fade = ramp(t, a, a + 0.05) * (1.0 - ramp(t, b + 0.07, b + 0.19))
    return lean * fade, nod * fade, sink


def body(t):
    up = squash = puff = x = fwd = yaw = tf = ts = 0.0

    # step 1: boiling and swelling, then two stomps
    if t < STAND + 0.1:
        boil = ramp(t, 0.05, 0.45) * (1.0 - ramp(t, 0.47, 0.55))
        x += 0.016 * boil * math.sin(t * 2 * math.pi * 13.0)
        ts += 2.4 * boil * math.sin(t * 2 * math.pi * 11.0 + 1.3)
        puff += 0.10 * ramp(t, 0.03, 0.47) * (1.0 - ramp(t, STOMP2 - 0.05, STAND + 0.05))
        squash += 0.12 * rc.bump(t, 0.43, 0.56)                          # crouch before jump 1
        for (a, b), side in (((0.53, STOMP1), 1.0), ((0.92, STOMP2), -1.0)):
            up += rc.hop(t, a, b, 0.17)
            squash -= 0.11 * rc.bump(t, a - 0.01, b - 0.03)              # stretched in the air
            lean, nod, sink = stomp_curve(t, a, b)                       # Mixamo "Stomping"
            ts += side * 12.0 * lean
            tf += 7.0 * nod
            if t >= b - 0.015:
                squash += 0.26 * sink * ramp(t, b - 0.015, b + 0.02)     # slammed flat, hips come back
            squash += 0.035 * rc.settle(t, b + 0.17, 6.0, 9.0)
        squash += 0.10 * rc.bump(t, STOMP1 + 0.08, 0.94)                 # crouch before jump 2

    # step 2: chest out, tall; a little dip on every drum beat and clank
    tall = ramp(t, STAND - 0.04, STAND + 0.10) * (1.0 - ramp(t, SPIN0 - 0.10, SPIN0))
    squash -= 0.075 * tall
    tf -= 7.0 * tall
    for d in DRUMS:
        squash += 0.065 * rc.pulse(t, d, 0.03, 0.10)
    for c in CLANKS:
        squash += 0.028 * rc.pulse(t, c, 0.02, 0.07)
        x += 0.012 * rc.settle(t, c, 9.0, 18.0)

    # step 3: turret ratchet, one full turn; every shot kicks the tower away from the firing cannon
    for i in range(4):
        a = SPIN0 + i * STEP
        yaw += 90.0 * rc.slide(t, a, a + TURN)
        yaw += 5.0 * rc.settle(t, a + TURN, 7.0, 20.0)
        shot = SHOTS[i]
        k = rc.pulse(t, shot, 0.03, 0.13)
        if k:
            world = math.radians(GAP_ANGLES[FIRE_ORDER[i]] + 90.0 * (i + 1))
            dx, dy = math.cos(world), math.sin(world)                    # shot direction on the floor plane
            # lean away from the shot: tilt_side>0 leans toward +X, tilt_fwd>0 toward -Y
            ts += -dx * 11.0 * k
            tf += dy * 11.0 * k
            x += -dx * 0.045 * k
            fwd += dy * 0.045 * k
            squash += 0.11 * k

    # step 4: stops facing front, braces for its own big cannon
    jolt = rc.pulse(t, BIG_UP + 0.08, 0.04, 0.12)                        # the big cannon arrives: "clunk"
    squash += 0.10 * jolt
    brace = ramp(t, FUSE0 - 0.02, FUSE0 + 0.22) * (1.0 - ramp(t, FIRE - 0.01, FIRE + 0.02))
    squash += 0.15 * brace
    tf += 6.0 * brace
    tremble = brace * (0.4 + 0.6 * ramp(t, FUSE0, FIRE))
    x += 0.009 * tremble * math.sin(t * 2 * math.pi * 14.0)

    # step 5: FIRE - flattened, shoved back half a step, comes back
    if t >= FIRE:
        squash += 0.34 * rc.pulse(t, FIRE, 0.04, 0.34) - 0.07 * rc.bump(t, FIRE + 0.32, FIRE + 0.55)
        shove = ramp(t, FIRE, FIRE + 0.13) * (1.0 - ramp(t, FIRE + 0.36, DAZE - 0.02))
        fwd -= 0.23 * shove
        tf -= 13.0 * rc.pulse(t, FIRE, 0.08, 0.40)
        up += rc.hop(t, FIRE + 0.40, FIRE + 0.60, 0.055)                 # a small hop on the way back
        squash += 0.09 * rc.pulse(t, FIRE + 0.60, 0.03, 0.14)

    # step 6: dazed - leaning a little, slow sway; dead still except that; then one good shake
    daze = ramp(t, DAZE - 0.08, DAZE + 0.14) * (1.0 - ramp(t, SHAKE0 - 0.08, SHAKE0))
    ts += daze * (6.0 + 1.6 * math.sin((t - DAZE) * 2 * math.pi * 1.4))
    squash += 0.045 * daze
    squash += 0.07 * rc.pulse(t, POOF, 0.04, 0.16)                       # "pof"
    squash += 0.05 * rc.pulse(t, SNAP, 0.03, 0.10)
    squash += 0.09 * rc.bump(t, SHAKE0 - 0.10, SHAKE0 + 0.02)            # gathers itself
    shake = ramp(t, SHAKE0, SHAKE0 + 0.05) * (1.0 - ramp(t, SHAKE1 - 0.08, SHAKE1))
    yaw += 24.0 * shake * math.sin((t - SHAKE0) * 2 * math.pi * 7.0)
    up += rc.hop(t, SHAKE0 + 0.02, SHAKE1 - 0.06, 0.06)
    squash += 0.10 * rc.pulse(t, SHAKE1 - 0.07, 0.03, 0.13)

    e = rc.env(t, LENGTH, 0.10, 0.15)
    hl = hand_track(t, HAND_KEYS)
    hr = hl.copy()
    if t < 0.55:                                                          # fists shaking
        j = 0.016 * ramp(t, 0.10, 0.45)
        hl.z += j * math.sin(t * 2 * math.pi * 12.0)
        hr.z -= j * math.sin(t * 2 * math.pi * 12.0)
    press = brace * (0.5 + 0.5 * math.sin(t * 2 * math.pi * 6.0))
    hl.x -= 0.018 * press
    hr.x -= 0.018 * press
    return PBody(puff=puff * e, x=x * e, fwd=fwd * e, up=up * e, yaw=yaw, tilt_fwd=tf * e, tilt_side=ts * e,
                 squash=squash * e, hands={"L": tuple(hl), "R": tuple(hr)})


R.bake(body, LENGTH)
ALL = range(1, R.total + 1)


def body_m(frame):
    return R.body_at(frame).matrix()


def at(t, local):
    """World position of a rook-local point at emote time t."""
    return body_m(R.f(t)) @ Vector(local)


# ---------------------------------------------------------------- materials
def glow(name, color, strength=2.0):
    return rc.mat(name, color, 0.6, strength)


M_IRON = rc.mat("Iron", (0.055, 0.055, 0.07), 0.35, metallic=0.6)
M_BAND = rc.mat("Band", (0.55, 0.38, 0.12), 0.35, metallic=0.8)
M_BORE = rc.mat("Bore", (0.004, 0.004, 0.004), 1.0)
M_WOOD = rc.mat("Wood", rc.WOOD, 0.8)
M_RED = rc.mat("WarRed", (0.55, 0.004, 0.004), 0.75, 0.12)
M_EMBLEM = rc.mat("Emblem", (0.95, 0.75, 0.2), 0.5, 0.3)
M_CHAR = rc.mat("Char", (0.015, 0.012, 0.010), 1.0)
M_FLASH = glow("Flash", (1.0, 0.55, 0.06), 3.0)
M_CORE = glow("Core", (1.0, 0.92, 0.6), 4.0)
M_FIRE = glow("Fire", rc.FIRE, 2.2)
M_SHELL = rc.mat("Shell", (0.02, 0.02, 0.02), 0.4)
M_TAIL = glow("Tail", (1.0, 0.5, 0.05), 2.0)
M_STEAM = rc.mat("Steam", (0.93, 0.93, 0.93), 1.0, 0.25, alpha=0.75)
M_DUST = rc.mat("DustM", rc.DUST, 1.0, alpha=0.75)
M_AURA = rc.mat("Aura", (0.85, 0.0, 0.0), 0.8, 1.1, alpha=0.85)
M_SOOTF = rc.mat("SootFlake", rc.SOOT, 1.0)


# ---------------------------------------------------------------- prop helpers
def join(name, parts):
    """Joins parts (any loc / rot / scale) into one object whose origin is the world origin."""
    bpy.context.view_layer.update()
    for o in parts:
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    return o


def show_between(o, t0, t1):
    """Drawn only from t0 to t1 (emote seconds)."""
    if R.f(t0) > 1:
        rc.key_show(o, 1, False)
    rc.key_show(o, R.f(t0), True)
    rc.key_show(o, R.f(t1), False)


def run(o, t0, t1, fn):
    """Shows o between t0 and t1 and keys fn(t) -> dict(loc=, rot=, scale=) on every frame of that span."""
    show_between(o, t0, t1)
    for f in range(R.f(t0), R.f(t1) + 1):
        d = fn(R.t(f))
        rc.key(o, f, d.get("loc"), d.get("rot"), d.get("scale"))


def copy_of(proto, name):
    o = bpy.data.objects.new(name, proto.data)
    bpy.context.scene.collection.objects.link(o)
    return o


def proto_ball(name, material):
    o = rc.ball(name, 1.0, (0, 0, -50), material)
    o.hide_render = o.hide_viewport = True
    return o


P_STEAM = proto_ball("pSteam", M_STEAM)
P_DUST = proto_ball("pDust", M_DUST)
P_AURA = proto_ball("pAura", M_AURA)
P_TAIL = proto_ball("pTail", M_TAIL)
P_FIRE = proto_ball("pFire", M_FIRE)
P_CORE = proto_ball("pCore", M_CORE)
P_FLAKE = proto_ball("pFlake", M_SOOTF)


def puff(proto, t0, life, start, end, r0, r1, name="puff"):
    """A ball that drifts from start to end, grows quickly and shrinks away."""
    o = copy_of(proto, name)
    a, b = Vector(start), Vector(end)

    def fn(t):
        u = min(max((t - t0) / life, 0.0), 1.0)
        e = 1 - (1 - u) ** 2
        s = rc.lerp(r0, r1, e) * (1.0 - rc.ramp(u, 0.55, 1.0))
        return dict(loc=a.lerp(b, e), scale=max(s, 0.001))
    run(o, t0, t0 + life, fn)
    return o


def star_mesh(name, material, points=8, r_in=0.42):
    """Flat star in the XY plane, radius 1."""
    verts = [(0, 0, 0)]
    for i in range(points * 2):
        a = math.pi * i / points
        r = 1.0 if i % 2 == 0 else r_in
        verts.append((r * math.cos(a), r * math.sin(a), 0))
    faces = [(0, 1 + i, 1 + (i + 1) % (points * 2)) for i in range(points * 2)]
    return rc.mesh_from(name, verts, faces, material)


def facing_camera(o, roll=0.0):
    """Turns a flat XY shape toward the front34 camera."""
    d = Vector((-rc.HEIGHT * 1.4, -rc.HEIGHT * 2.6, rc.HEIGHT * 0.45)).normalized()
    q = d.to_track_quat('Z', 'Y')
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = q @ Matrix.Rotation(roll, 4, 'Z').to_quaternion()


def flash(t0, pos, size, frames=4, name="flash"):
    outer = star_mesh(name, M_FLASH, 9, 0.45)
    inner = star_mesh(name + "_c", M_CORE, 7, 0.5)
    facing_camera(outer, random.random())
    facing_camera(inner, random.random())
    toward = Vector((-0.47, -0.87, 0.15)) * 0.03
    t1 = t0 + frames / rc.FPS
    sizes = [1.0, 1.15, 0.8, 0.45, 0.3, 0.2]

    def mk(o, k, off):
        def fn(t):
            i = min(max(int(round((t - t0) * rc.FPS)), 0), len(sizes) - 1)
            return dict(loc=Vector(pos) + off, scale=size * k * sizes[i])
        run(o, t0, t1, fn)
    mk(outer, 1.0, Vector())
    mk(inner, 0.55, toward)


def smoke_ring(t0, life, pos, direction, r0, r1, travel, thick, name="sring", alpha=0.85,
               color=(0.88, 0.88, 0.9)):
    m = rc.mat(name + "_m", color, 1.0, 0.15, alpha=alpha)
    o = rc.ring(name, 1.0, thick, (0, 0, 0), m)
    d = Vector(direction).normalized()
    o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d)

    def fn(t):
        u = min(max((t - t0) / life, 0.0), 1.0)
        e = 1 - (1 - u) ** 3
        rc.key_alpha(m, R.f(t), alpha * (1.0 - rc.ramp(u, 0.35, 1.0)))
        return dict(loc=Vector(pos) + d * travel * e, scale=rc.lerp(r0, r1, e))
    run(o, t0, t0 + life, fn)


def light_flash(t0, pos, energy, color, frames):
    d = bpy.data.lights.new("FL", 'POINT')
    d.color = color
    d.shadow_soft_size = 0.15
    o = bpy.data.objects.new("FL", d)
    bpy.context.scene.collection.objects.link(o)
    o.location = pos
    for i, k in ((-1, 0.0), (0, 1.0), (1, 0.8), (frames, 0.0)):
        d.energy = energy * k
        d.keyframe_insert("energy", frame=R.f(t0) + i)


# ---------------------------------------------------------------- red anger glow and soot on the rook
def tint_at(t):
    anger = ramp(t, 0.03, 0.45) * (1.0 - ramp(t, FIRE - 0.02, FIRE + 0.02))
    throb = 0.85 + 0.15 * math.sin(t * 2 * math.pi * 3.5)
    if t < 1.3:
        throb = 0.90 + 0.10 * math.sin(t * 2 * math.pi * 4.5)
    soot = ramp(t, FIRE + 0.01, FIRE + 0.07) * (1.0 - 0.55 * ramp(t, SHAKE0 + 0.04, SHAKE0 + 0.18)
                                               - 0.45 * ramp(t, SHAKE0 + 0.18, SHAKE1))
    if soot > 0.001 and t > FIRE:
        return rc.SOOT, 0.74 * soot
    level = 0.90 if t < STAND else 0.80
    return (0.55, 0.0, 0.0), level * anger * throb


for f in ALL:
    color, amount = tint_at(R.t(f))
    R.key_tint(f, color, amount)

# the rook's own faint red emission while it boils (the "red aura" reads at a distance)
_b = rc.bsdf(R.material)
_b.inputs["Emission Color"].default_value = (1.0, 0.03, 0.01, 1)
for f in ALL:
    t = R.t(f)
    k = ramp(t, 0.15, 0.8) * (1.0 - ramp(t, STAND, STAND + 0.3))
    rc.key_glow(R.material, f, k * (0.05 + 0.04 * math.sin(t * 2 * math.pi * 4.5)))

# red wisps licking up around the skirt (below the waist)
for i in range(30):
    t0 = 0.10 + i * 0.038
    a = i * 2.39996
    r = 0.37 + 0.07 * random.random()
    puff(P_AURA, t0, 0.30, (r * math.cos(a), r * math.sin(a), 0.05),
         (r * 1.12 * math.cos(a), r * 1.12 * math.sin(a), 0.36 + 0.14 * random.random()), 0.035, 0.05, "aura")

# ---------------------------------------------------------------- steam between the battlements
gaps_all = [0, 60, 120, 180, 240, 300]
steam_times = [0.10 + 0.105 * i for i in range(11)]          # "chik chik chik", faster than the eye counts
for i, t0 in enumerate(steam_times):
    for j, ga in enumerate(gaps_all):
        if (i + j) % 2:
            continue
        a = math.radians(ga)
        p0 = at(t0, (0.27 * math.cos(a), 0.27 * math.sin(a), 1.07))
        p1 = p0 + Vector((math.cos(a) * 0.26, math.sin(a) * 0.26, 0.30))
        puff(P_STEAM, t0, 0.30, p0, p1, 0.035, 0.085, "steam")
for t0 in (STOMP1, STOMP2):                                  # a harder blast on each stomp
    for ga in gaps_all:
        a = math.radians(ga)
        p0 = at(t0, (0.27 * math.cos(a), 0.27 * math.sin(a), 1.07))
        puff(P_STEAM, t0, 0.33, p0, p0 + Vector((math.cos(a) * 0.40, math.sin(a) * 0.40, 0.34)), 0.05, 0.12,
             "steam_hard")

# ---------------------------------------------------------------- stomp dust and chips
for t0, big in ((STOMP1, 1.0), (STOMP2, 1.2)):
    smoke_ring(t0, 0.40, (0, 0, 0.04), (0, 0, 1), 0.38, 0.85 * big, 0.0, 0.075, "dustring", 0.8, rc.DUST)
    for i in range(10):
        a = i * math.tau / 10 + big
        puff(P_DUST, t0, 0.38, (0.36 * math.cos(a), 0.36 * math.sin(a), 0.05),
             (0.72 * big * math.cos(a), 0.72 * big * math.sin(a), 0.14), 0.045, 0.085, "dust")


# ---------------------------------------------------------------- floor cracks
def crack_segment(name, a, b, wa, wb, z, material):
    a, b = Vector((a[0], a[1], z)), Vector((b[0], b[1], z))
    d = (b - a).normalized()
    n = Vector((-d.y, d.x, 0))
    return rc.mesh_from(name, [a + n * wa, a - n * wa, b - n * wb, b + n * wb], [(0, 1, 2, 3)], material)


M_CRACK = rc.mat("Crack", (0.035, 0.012, 0.008), 1.0, alpha=0.99)
M_CRACKG = rc.mat("CrackGlow", (1.0, 0.16, 0.02), 1.0, 1.6, alpha=0.99)
CRACK_SEGS = 5
for k in range(9):
    ang = k * math.tau / 9 + 0.17
    p = Vector((0.30 * math.cos(ang), 0.30 * math.sin(ang)))
    reach = 0.105 + 0.03 * random.random()
    for s in range(CRACK_SEGS):
        jit = random.uniform(-0.75, 0.75)
        q = p + Vector((math.cos(ang + jit), math.sin(ang + jit))) * reach * (1.25 if k % 2 == 0 else 1.0)
        w0, w1 = 0.034 * (1 - s / (CRACK_SEGS + 0.6)), 0.034 * (1 - (s + 1) / (CRACK_SEGS + 0.6))
        # half of them spread with the first stomp, the outer half with the second
        t0 = (0.30 + s * 0.12) if s < 2 else (STOMP1 + (s - 2) * 0.03 if s < 4 else STOMP2)
        segs = [crack_segment("crack", p, q, w0, w1, 0.0045, M_CRACK),
                crack_segment("crack_glow", p, q, w0 * 0.42, w1 * 0.42, 0.0052, M_CRACKG)]
        if s in (1, 3):
            side = ang + (1.1 if (k + s) % 2 else -1.1)
            end = q + Vector((math.cos(side), math.sin(side))) * 0.10
            segs.append(crack_segment("crack_br", q, end, w1 * 0.8, 0.003, 0.0046, M_CRACK))
        for o in segs:
            show_between(o, t0, SHAKE1 + 0.12)
        p = q
for f in ALL:
    t = R.t(f)
    fade = 1.0 - ramp(t, SHAKE0 + 0.08, SHAKE1 + 0.10)
    rc.key_alpha(M_CRACK, f, 0.99 * fade)
    rc.key_alpha(M_CRACKG, f, 0.99 * fade)
    heat = 1.6 + 0.5 * math.sin(t * 2 * math.pi * 3.0)
    rc.key_glow(M_CRACKG, f, heat * (1.0 - 0.7 * ramp(t, FIRE + 0.3, DAZE)))

# ---------------------------------------------------------------- red cross of light under the feet
cross = []
for di, (dx, dy) in enumerate(((0, -1), (1, 0), (0, 1), (-1, 0))):
    for step in range(2):
        m = rc.mat("Cross%d_%d" % (di, step), (0.7, 0.0, 0.0), 0.8, 0.7, alpha=0.85)
        dist = rc.SKIRT_R + rc.CELL * (step + 0.5) - 0.02
        o = rc.tile("cross", rc.CELL, (dx * dist, dy * dist, 0.0060), m)
        t0 = DRUMS[0] + step * 0.14
        show_between(o, t0, SHAKE1)
        for f in range(R.f(t0), R.f(SHAKE1) + 1):
            t = R.t(f)
            on = ramp(t, t0, t0 + 0.05)
            beat = 1.0 + sum(1.2 * rc.pulse(t, d, 0.02, 0.10) for d in DRUMS + SHOTS + (FIRE,))
            fade = 1.0 - ramp(t, DAZE - 0.05, DAZE + 0.25)
            rc.key_glow(m, f, 0.6 * on * beat * fade)
            rc.key_alpha(m, f, (0.88 - 0.16 * step) * on * fade)
            rc.key(o, f, scale=back_out(t, t0, 0.14) if t < t0 + 0.14 else 1.0)


# ---------------------------------------------------------------- war flag on the back merlon
def ride(o, t0, t1, local_fn):
    """Prop riding on the rook: matrix = body @ local_fn(t), drawn between t0 and t1."""
    show_between(o, t0, t1)
    for f in range(R.f(t0), R.f(t1) + 1):
        rc.key_matrix(o, f, body_m(f) @ local_fn(R.t(f)))


FLAG_BASE = Vector((0.0, 0.225, 1.08))
POLE_LOW, POLE_TOP = 0.38, 0.30          # the stick breaks between the two
FLAG_END = SHAKE1 - 0.02
BURN0, BURN1 = FIRE + 0.10, DAZE + 0.10


def flag_grow(t):
    g = back_out(t, FLAG_UP, 0.14, 2.2)
    g *= 1.0 - ramp(t, FLAG_END - 0.16, FLAG_END)
    return max(g, 0.001)


def flag_frame(t):
    g = flag_grow(t)
    return Matrix.Translation(FLAG_BASE + Vector((0, 0, -0.08 * (1 - min(g, 1.0))))) @ Matrix.Diagonal((1, 1, g, 1))


pole_low = rc.cyl("pole_low", 0.019, POLE_LOW, (0, 0, POLE_LOW / 2), M_WOOD, 10)
pole_low = join("pole_low", [pole_low])
pole_top = rc.cyl("pole_top", 0.017, POLE_TOP, (0, 0, POLE_TOP / 2), M_WOOD, 10)
knob = rc.ball("knob", 0.034, (0, 0, POLE_TOP + 0.015), M_BAND)
pole_top = join("pole_top", [pole_top, knob])
char_low = pole_low.copy()
char_low.data = pole_low.data.copy()
char_low.data.materials.clear()
char_low.data.materials.append(M_CHAR)
bpy.context.scene.collection.objects.link(char_low)
char_top = pole_top.copy()
char_top.data = pole_top.data.copy()
char_top.data.materials.clear()
char_top.data.materials.append(M_CHAR)
bpy.context.scene.collection.objects.link(char_top)
for poly in char_top.data.polygons:
    poly.material_index = 0
CHARRED = FIRE + 0.28
ride(pole_low, FLAG_UP, CHARRED, flag_frame)
ride(char_low, CHARRED, FLAG_END, flag_frame)


def top_frame(t):
    bend = 0.0
    if t >= SNAP:
        u = (t - SNAP) / 0.10
        bend = 128.0 * min(u * u, 1.0) + 14.0 * rc.settle(t, SNAP + 0.10, 6.0, 9.0)
    return (flag_frame(t) @ Matrix.Translation((0, 0, POLE_LOW))
            @ Matrix.Rotation(math.radians(bend), 4, 'Y'))


ride(pole_top, FLAG_UP, CHARRED, top_frame)
ride(char_top, CHARRED, FLAG_END, top_frame)

# the cloth: a swallow-tailed sheet flying toward the rook's left (+X), with a small gold battlement on it
NX, NZ = 10, 4
CW, CH = 0.44, 0.27
CLOTH_Z = POLE_LOW + POLE_TOP - CH - 0.02


def cloth_point(i, j, yoff=0.0):
    u, v = i / NX, j / NZ
    w = CW
    if u > 0.72:
        w = CW * (1.0 - 0.34 * (u - 0.72) / 0.28 * (1.0 - abs(v - 0.5) * 2))
    return Vector((u * w + 0.015, yoff, CLOTH_Z + v * CH))


verts = [cloth_point(i, j) for j in range(NZ + 1) for i in range(NX + 1)]
faces = [(j * (NX + 1) + i, j * (NX + 1) + i + 1, (j + 1) * (NX + 1) + i + 1, (j + 1) * (NX + 1) + i)
         for j in range(NZ) for i in range(NX)]
n_cloth_v, n_cloth_f = len(verts), len(faces)
# emblem: a rook head (bar + three teeth), a hair in front and behind
for yoff in (-0.006, 0.006):
    for x0, x1, z0, z1 in ((0.12, 0.27, 0.28, 0.42), (0.145, 0.245, 0.42, 0.60), (0.12, 0.27, 0.60, 0.68),
                           (0.12, 0.155, 0.68, 0.77), (0.178, 0.212, 0.68, 0.77), (0.235, 0.27, 0.68, 0.77)):
        b0 = len(verts)
        verts += [Vector((x0, yoff, CLOTH_Z + z0 * CH)), Vector((x1, yoff, CLOTH_Z + z0 * CH)),
                  Vector((x1, yoff, CLOTH_Z + z1 * CH)), Vector((x0, yoff, CLOTH_Z + z1 * CH))]
        faces.append((b0, b0 + 1, b0 + 2, b0 + 3))
cloth = rc.mesh_from("war_flag", verts, faces, M_RED)
cloth.data.materials.append(M_EMBLEM)
cloth.data.materials.append(M_CHAR)
for i, poly in enumerate(cloth.data.polygons):
    poly.material_index = 0 if i < n_cloth_f else 1
cloth.shape_key_add(name="Basis")
for kname, phase in (("A", 0.0), ("B", math.pi / 2)):
    sk = cloth.shape_key_add(name=kname)
    sk.slider_min, sk.slider_max = -1.0, 1.0
    for idx, v in enumerate(verts):
        u = max((v.x - 0.015) / CW, 0.0)
        sk.data[idx].co = v + Vector((0, 0.055 * u * math.sin(u * 7.5 + phase), 0))
# burning away: the sheet is eaten from the fly end down to the pole
burn_key = cloth.shape_key_add(name="Burnt")
for idx, v in enumerate(verts):
    u = max((v.x - 0.015) / CW, 0.0)
    burn_key.data[idx].co = Vector((0.012 + u * 0.025, 0, CLOTH_Z + CH * 0.5 + (v.z - CLOTH_Z - CH * 0.5) * 0.25))
ride(cloth, FLAG_UP + 0.03, BURN1 - 0.06, flag_frame)
cloth_char = None
for f in ALL:
    t = R.t(f)
    ph = t * 2 * math.pi * 3.2 + 3.0 * rc.pulse(t, FLAG_UP, 0.1, 0.3)
    amp = 1.0 + 0.9 * rc.pulse(t, FLAG_UP, 0.05, 0.35) + 1.2 * rc.pulse(t, FIRE, 0.03, 0.4)
    for name, val in (("A", math.cos(ph) * amp * 0.7), ("B", math.sin(ph) * amp * 0.7)):
        kb = cloth.data.shape_keys.key_blocks[name]
        kb.value = max(-1.0, min(1.0, val))
        kb.keyframe_insert("value", frame=f)
    kb = cloth.data.shape_keys.key_blocks["Burnt"]
    kb.value = ramp(t, BURN0 + 0.12, BURN1)
    kb.keyframe_insert("value", frame=f)
# blacken it shortly after it catches: a second slot swap is not keyable, so fade the colours instead
for m, base in ((M_RED, (0.55, 0.004, 0.004)), (M_EMBLEM, (0.95, 0.75, 0.2))):
    for f in ALL:
        k = ramp(R.t(f), BURN0 + 0.08, BURN0 + 0.42)
        col = tuple(rc.lerp(c, 0.012, k) for c in base) + (1,)
        for sock in ("Base Color", "Emission Color"):
            s = rc.bsdf(m).inputs[sock]
            s.default_value = col
            s.keyframe_insert("default_value", frame=f)
# flames licking the cloth
for i in range(26):
    t0 = BURN0 + i * 0.024
    u = 1.0 - min(i / 24.0, 1.0)
    p0 = at(t0, FLAG_BASE + Vector((0.03 + u * CW * 0.85, 0, CLOTH_Z + random.uniform(0.02, CH))))
    puff(P_FIRE if i % 3 else P_CORE, t0, 0.22, p0, p0 + Vector((0, 0, 0.17)), 0.050, 0.025, "flagfire")
puff(P_STEAM, SNAP + 0.02, 0.30, at(SNAP, FLAG_BASE + Vector((0, 0, POLE_LOW))),
     at(SNAP, FLAG_BASE + Vector((-0.08, 0, POLE_LOW + 0.14))), 0.02, 0.05, "snap_puff")
for i in range(4):                                            # splinters on "ttok"
    p0 = at(SNAP, FLAG_BASE + Vector((0, 0, POLE_LOW)))
    puff(P_FLAKE, SNAP, 0.24, p0, p0 + Vector((random.uniform(-0.16, 0.16), random.uniform(-0.1, 0.1),
                                                random.uniform(0.02, 0.16))), 0.018, 0.014, "splinter")


# ---------------------------------------------------------------- four small cannons in the battlement gaps
def barrel(name, length, r_back, r_front, bands=True):
    """Cannon barrel along +X from x = 0 (breech) to x = length (muzzle)."""
    parts = []
    body_ = rc.cyl(name, r_back, length, (0, 0, 0), M_IRON, 20, cone_top=r_front)
    body_.rotation_euler = (0, math.pi / 2, 0)
    body_.location = (length / 2, 0, 0)
    parts.append(body_)
    lip = rc.cyl(name + "_lip", r_front * 1.32, length * 0.12, (length * 0.95, 0, 0), M_IRON, 20)
    lip.rotation_euler = (0, math.pi / 2, 0)
    parts.append(lip)
    hole = rc.cyl(name + "_bore", r_front * 0.75, 0.006, (length * 1.012, 0, 0), M_BORE, 20)
    hole.rotation_euler = (0, math.pi / 2, 0)
    parts.append(hole)
    parts.append(rc.ball(name + "_butt", r_back * 0.85, (0, 0, 0), M_IRON))
    if bands:
        for x, rr in ((0.12, r_back), (0.55, rc.lerp(r_back, r_front, 0.55)), (0.92, r_front * 1.30)):
            b = rc.cyl(name + "_band", rr * 1.13, length * 0.07, (length * x, 0, 0), M_BAND, 20)
            b.rotation_euler = (0, math.pi / 2, 0)
            parts.append(b)
    return join(name, parts)


SM_LEN, SM_ELEV, SM_R, SM_Z = 0.27, math.radians(42), 0.185, 1.055
SM_OFF = SHAKE0 + 0.02
cannon_local = []
for i, ga in enumerate(GAP_ANGLES):
    gun = barrel("small_cannon%d" % i, SM_LEN, 0.062, 0.048)
    spin_m = Matrix.Rotation(math.radians(ga), 4, 'Z')
    i_order = FIRE_ORDER.index(i)
    shot = SHOTS[i_order]
    out_t = CLANKS[i]
    off_t = SM_OFF + i * 0.045

    def local(t, spin_m=spin_m, shot=shot, out_t=out_t, off_t=off_t):
        g = back_out(t, out_t, 0.11, 2.4) * (1.0 - ramp(t, off_t, off_t + 0.10))
        recoil = rc.pulse(t, shot, 0.02, 0.16)
        r = rc.lerp(-0.06, SM_R, g) - 0.07 * recoil
        s = max(min(g * 1.6, 1.0), 0.05) * (1.0 + 0.22 * recoil)
        return (spin_m @ Matrix.Translation((r, 0, SM_Z)) @ Matrix.Rotation(-SM_ELEV, 4, 'Y')
                @ Matrix.Diagonal((1, s, s, 1)))
    ride(gun, out_t, off_t + 0.10, local)
    cannon_local.append(local)
    # a spark of metal on the "cheolkeok"
    flash(out_t + 0.03, body_m(R.f(out_t + 0.03)) @ local(out_t + 0.2) @ Vector((SM_LEN, 0, 0.03)), 0.065, 3,
          "clank_spark")


def sparkle(t0, pos, size, life=0.22):
    o = star_mesh("twinkle", M_CORE, 4, 0.18)
    facing_camera(o, 0.0)

    def fn(t):
        u = min(max((t - t0) / life, 0.0), 1.0)
        return dict(loc=pos, scale=max(size * math.sin(u * math.pi), 0.001))
    run(o, t0, t0 + life, fn)


def shell(t0, flight, start, velocity, drop, r, tail_n, name="shell"):
    """A ball with a glowing tail that flies up and vanishes in a twinkle."""
    start, v = Vector(start), Vector(velocity)

    def pos(tt):
        dt = max(tt - t0, 0.0)
        return start + v * dt + Vector((0, 0, -drop * dt * dt))

    head = rc.ball(name, r, (0, 0, 0), M_SHELL)
    run(head, t0, t0 + flight, lambda t: dict(loc=pos(t)))
    for i in range(1, tail_n + 1):
        lag = i * 0.016
        o = copy_of(P_TAIL if i > 2 else P_CORE, name + "_tail")

        def fn(t, lag=lag, i=i):
            if t - lag <= t0:
                return dict(loc=start, scale=0.001)
            return dict(loc=pos(t - lag), scale=r * 1.15 * (1.0 - i / (tail_n + 1.5)))
        run(o, t0, t0 + flight, fn)
    sparkle(t0 + flight - 0.01, pos(t0 + flight), r * 4.5)


for i_order, ci in enumerate(FIRE_ORDER):
    shot = SHOTS[i_order]
    M = body_m(R.f(shot)) @ cannon_local[ci](shot - 0.01)
    muzzle = M @ Vector((SM_LEN * 1.05, 0, 0))
    direction = (M.to_3x3() @ Vector((1, 0, 0))).normalized()
    flash(shot, muzzle + direction * 0.07, 0.19, 4, "muzzle")
    light_flash(shot, muzzle + direction * 0.12, 18.0, (1.0, 0.55, 0.2), 4)
    smoke_ring(shot + 0.02, 0.42, muzzle + direction * 0.04, direction, 0.06, 0.17, 0.34, 0.22, "mring%d" % i_order)
    for k in range(3):
        puff(P_STEAM, shot + 0.01, 0.30, muzzle,
             muzzle + direction * (0.14 + 0.08 * k) + Vector((0, 0, 0.06)), 0.03, 0.07 - 0.012 * k, "msmoke")
    shell(shot + 0.02, 0.36, muzzle, direction * 3.1, 0.6, 0.032, 9, "shell%d" % i_order)

# ---------------------------------------------------------------- the big cannon, its fuse
BIG_LEN, BIG_ELEV = 0.46, math.radians(76)
BIG_OFF = DAZE - 0.03
big = barrel("big_cannon", BIG_LEN, 0.165, 0.125)
BIG_TURN = Matrix.Rotation(math.radians(-90), 4, 'Z')          # leans toward the face (-Y), aimed at the sky


def big_local(t):
    g = back_out(t, BIG_UP, 0.15, 1.6) * (1.0 - ramp(t, BIG_OFF, BIG_OFF + 0.17))
    recoil = rc.pulse(t, FIRE, 0.03, 0.30)
    z = rc.lerp(0.52, 1.115, g) - 0.13 * recoil
    s = 1.0 + 0.30 * rc.pulse(t, FIRE, 0.02, 0.12) + 0.06 * rc.pulse(t, BIG_UP + 0.12, 0.03, 0.12)
    s *= max(min(0.35 + g * 0.75, 1.0), 0.05)
    s *= 1.0 + 0.045 * ramp(t, FUSE0 + 0.3, FIRE) * (1.0 - ramp(t, FIRE, FIRE + 0.02))  # straining
    return (Matrix.Translation((0, 0.03, z)) @ BIG_TURN @ Matrix.Rotation(-BIG_ELEV, 4, 'Y')
            @ Matrix.Diagonal((1, s, s, 1)))


ride(big, BIG_UP, BIG_OFF + 0.17, big_local)
mount = join("big_mount", [rc.cyl("m0", 0.20, 0.05, (0, 0, 0), M_WOOD, 18),
                           rc.box("m1", (0.42, 0.07, 0.07), (0, 0.03, 0.03), M_WOOD)])
ride(mount, BIG_UP, BIG_OFF + 0.17,
     lambda t: Matrix.Translation((0, 0.03, rc.lerp(0.80, 1.11, back_out(t, BIG_UP, 0.15, 1.6)
                                                    * (1.0 - ramp(t, BIG_OFF, BIG_OFF + 0.17))))))
for k in range(8):                                            # dust as it clunks into place
    a = k * math.tau / 8
    p0 = at(BIG_UP + 0.11, (0.24 * math.cos(a), 0.24 * math.sin(a), 1.14))
    puff(P_DUST, BIG_UP + 0.11, 0.28, p0, p0 + Vector((0.18 * math.cos(a), 0.18 * math.sin(a), 0.07)), 0.03, 0.055,
         "big_dust")

# fuse: from the breech out over the front-right merlons, curling up in clear view
FUSE_PTS = [Vector(p) for p in ((-0.02, -0.03, 1.17), (-0.13, -0.15, 1.24), (-0.23, -0.24, 1.22),
                                (-0.31, -0.27, 1.28), (-0.37, -0.27, 1.37), (-0.35, -0.27, 1.45),
                                (-0.40, -0.27, 1.50))]
FUSE_PTS_FINE = []
for a, b in zip(FUSE_PTS, FUSE_PTS[1:]):
    for k in range(3):
        FUSE_PTS_FINE.append(a.lerp(b, k / 3.0))
FUSE_PTS_FINE.append(FUSE_PTS[-1])
N_FUSE = len(FUSE_PTS_FINE) - 1
M_ROPE = rc.mat("Fuse", (0.10, 0.05, 0.02), 0.9)


def burn_index(t):
    """Index (float) of the burning end: N_FUSE at FUSE0, 0 at FIRE."""
    return N_FUSE * (1.0 - min(max((t - FUSE0) / (FIRE - 0.02 - FUSE0), 0.0), 1.0))


for i in range(N_FUSE):
    a, b = FUSE_PTS_FINE[i], FUSE_PTS_FINE[i + 1]
    seg = rc.cyl("fuse%d" % i, 0.019, (b - a).length * 1.15, (0, 0, 0), M_ROPE, 8)
    seg.data.transform(Matrix.Translation((a + b) / 2)
                       @ Vector((0, 0, 1)).rotation_difference((b - a).normalized()).to_matrix().to_4x4())
    off = FIRE
    for f in range(R.f(FUSE0), R.f(FIRE)):
        if burn_index(R.t(f)) <= i + 0.5:
            off = R.t(f)
            break
    ride(seg, BIG_UP + 0.12, off, lambda t: Matrix.Identity(4))


def spark_pos(t):
    x = burn_index(t)
    i = min(int(x), N_FUSE - 1)
    return body_m(R.f(t)) @ FUSE_PTS_FINE[i].lerp(FUSE_PTS_FINE[i + 1], x - i)


spark_core = copy_of(P_CORE, "spark_core")
run(spark_core, FUSE0, FIRE, lambda t: dict(loc=spark_pos(t), scale=0.040 + 0.012 * math.sin(t * 90)))
for variant in range(2):
    s = star_mesh("spark_star%d" % variant, M_FLASH if variant else M_CORE, 7, 0.22)
    facing_camera(s)

    def fn(t, variant=variant):
        k = (int(round(t * rc.FPS)) + variant) % 2
        return dict(loc=spark_pos(t) + Vector((-0.02, -0.035, 0.005)), scale=0.075 + 0.055 * k)
    run(s, FUSE0, FIRE, fn)
for i in range(30):
    t0 = FUSE0 + i * (FIRE - FUSE0 - 0.05) / 30
    p0 = spark_pos(t0)
    puff(P_FIRE if i % 2 else P_CORE, t0, 0.17, p0,
         p0 + Vector((random.uniform(-0.17, 0.17), random.uniform(-0.17, 0.08), random.uniform(-0.12, 0.17))),
         0.017, 0.012, "fusespark")
    if i % 4 == 0:
        puff(P_STEAM, t0, 0.33, p0, p0 + Vector((-0.06, 0, 0.20)), 0.022, 0.05, "fusesmoke")
fl = bpy.data.lights.new("FuseLight", 'POINT')
fl.color = (1.0, 0.6, 0.2)
flo = bpy.data.objects.new("FuseLight", fl)
bpy.context.scene.collection.objects.link(flo)
for f in ALL:
    t = R.t(f)
    on = FUSE0 <= t < FIRE
    fl.energy = (5.0 + 3.0 * ((f % 2) * 1.0)) if on else 0.0
    fl.keyframe_insert("energy", frame=f)
    if on:
        rc.key(flo, f, loc=spark_pos(t) + Vector((0, -0.08, 0.04)))


# ---------------------------------------------------------------- the surroundings dim (around the rook only)
def dim_material():
    m = rc.mat("Dim", (0.0, 0.0, 0.01), 1.0, alpha=0.5)
    b = rc.bsdf(m)
    b.inputs["Specular IOR Level"].default_value = 0.0
    nt = m.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    ln = nt.nodes.new("ShaderNodeVectorMath")
    ln.operation = 'LENGTH'
    nt.links.new(tc.outputs["Object"], ln.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.interpolation_type = 'SMOOTHSTEP'
    mr.inputs["From Min"].default_value = 0.9
    mr.inputs["From Max"].default_value = 2.1
    mr.inputs["To Min"].default_value = 1.0
    mr.inputs["To Max"].default_value = 0.0
    nt.links.new(ln.outputs["Value"], mr.inputs["Value"])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = 0.0
    nt.links.new(mr.outputs["Result"], mul.inputs[0])
    nt.links.new(mul.outputs[0], b.inputs["Alpha"])
    return m, mul.inputs[1]


dim_m, dim_amount = dim_material()
bpy.ops.mesh.primitive_circle_add(vertices=48, radius=2.15, fill_type='NGON', location=(0, 0, 0.0035))
dim_disc = bpy.context.active_object
dim_disc.name = "dim_disc"
dim_disc.data.materials.append(dim_m)
show_between(dim_disc, BIG_UP, BURST + 0.5)
for f in ALL:
    t = R.t(f)
    k = ramp(t, BIG_UP + 0.05, FUSE0 + 0.25) * (1.0 - ramp(t, BURST + 0.05, BURST + 0.45))
    dim_amount.default_value = 0.70 * k
    dim_amount.keyframe_insert("default_value", frame=f)

# ---------------------------------------------------------------- step 5: the big shot
M = body_m(R.f(FIRE)) @ big_local(FIRE - 0.02)
muzzle = M @ Vector((BIG_LEN * 1.05, 0, 0))
aim = (M.to_3x3() @ Vector((1, 0, 0))).normalized()
flash(FIRE, muzzle + aim * 0.10, 0.52, 6, "big_muzzle")
light_flash(FIRE, muzzle + aim * 0.2, 90.0, (1.0, 0.55, 0.2), 6)
smoke_ring(FIRE + 0.02, 0.44, muzzle, aim, 0.14, 0.50, 0.22, 0.17, "big_ring", 0.9)
smoke_ring(FIRE + 0.07, 0.34, muzzle, aim, 0.10, 0.28, 0.44, 0.17, "big_ring2", 0.7)
for k in range(12):
    a = k * math.tau / 12
    puff(P_STEAM, FIRE + 0.01, 0.42, muzzle,
         muzzle + Vector((0.40 * math.cos(a), 0.40 * math.sin(a), 0.10 + 0.12 * (k % 3))), 0.06, 0.13, "big_smoke")
# big dust ring on the floor
smoke_ring(FIRE + 0.01, 0.55, (0, 0.08, 0.05), (0, 0, 1), 0.40, 1.35, 0.0, 0.075, "big_dustring", 0.85, rc.DUST)
for i in range(18):
    a = i * math.tau / 18
    puff(P_DUST, FIRE + 0.02, 0.55, (0.38 * math.cos(a), 0.38 * math.sin(a) + 0.08, 0.06),
         (1.15 * math.cos(a), 1.15 * math.sin(a) + 0.08, 0.20), 0.07, 0.13, "big_dust_floor")

# the shell climbs to where the firework opens
FW_CENTER = Vector((0.0, -0.10, 2.30))
flight = BURST - FIRE - 0.02
drop = 0.8
v = (FW_CENTER - muzzle + Vector((0, 0, drop * flight * flight))) / flight
shell(FIRE + 0.02, flight, muzzle, v, drop, 0.062, 12, "big_shell")

# ---------------------------------------------------------------- the rook-shaped firework (team colour)
M_FW = rc.mat("FwTeam", (0.0, 0.05, 0.85), 0.5, 1.1)
M_FWIN = rc.mat("FwTeamIn", (0.01, 0.22, 1.0), 0.5, 1.2)
P_FW = proto_ball("pFw", M_FW)
P_FWIN = proto_ball("pFwIn", M_FWIN)
d_cam = Vector((-1.4, -2.6, 0.0)).normalized()
FW_X = Vector((0, 0, 1)).cross(d_cam).normalized()      # right on screen
FW_Z = Vector((0, 0, 1))
# rook outline (u right, w up), height 1.0, centred
OUTLINE = [(-0.36, -0.50), (0.36, -0.50), (0.36, -0.36), (0.23, -0.30), (0.17, 0.14), (0.31, 0.20), (0.31, 0.50),
           (0.18, 0.50), (0.18, 0.36), (0.065, 0.36), (0.065, 0.50), (-0.065, 0.50), (-0.065, 0.36),
           (-0.18, 0.36), (-0.18, 0.50), (-0.31, 0.50), (-0.31, 0.20), (-0.17, 0.14), (-0.23, -0.30),
           (-0.36, -0.36)]
FW_H = 0.92


def outline_points(spacing):
    pts = []
    for a, b in zip(OUTLINE, OUTLINE[1:] + OUTLINE[:1]):
        a, b = Vector(a), Vector(b)
        n = max(int(round((b - a).length / spacing)), 1)
        pts += [a.lerp(b, k / n) for k in range(n)]
    return pts


fw_pts = [(p, P_FW, 0.031) for p in outline_points(0.062)]
# inner lights: two eyes and a sparse fill, so it reads as a solid rook from far away
for u, w in ((-0.065, 0.02), (0.065, 0.02)):
    fw_pts += [(Vector((u, w)), P_CORE, 0.030), (Vector((u, w + 0.065)), P_CORE, 0.030)]
for w, half in ((-0.40, 0.24), (-0.22, 0.13), (-0.10, 0.09), (0.25, 0.20)):
    n = int(half * 2 / 0.11) + 1
    for k in range(n):
        fw_pts.append((Vector((-half + 2 * half * k / max(n - 1, 1), w)), P_FWIN, 0.024))

FW_END = BURST + 1.12
for idx, (p, proto, rad) in enumerate(fw_pts):
    o = copy_of(proto, "fw")
    target = FW_CENTER + FW_X * (p.x * FW_H * 1.08) + FW_Z * (p.y * FW_H)
    jitter = random.random()
    end = BURST + 0.80 + 0.32 * jitter

    def fn(t, target=target, rad=rad, jitter=jitter, end=end):
        u = min(max((t - BURST) / 0.20, 0.0), 1.0)
        e = back_out(t, BURST, 0.20, 1.2) if u < 1 else 1.0
        pos = FW_CENTER.lerp(target, e)
        sag = max(t - (BURST + 0.45), 0.0)
        pos = pos + Vector((0, 0, -0.42 * sag * sag)) + (target - FW_CENTER) * (0.10 * sag)
        s = rad * (1.0 + 0.7 * rc.pulse(t, BURST, 0.05, 0.25))
        if t > BURST + 0.45:
            s *= 1.0 if (int(t * 30) + int(jitter * 7)) % 5 else 0.55      # twinkling
        s *= 1.0 - ramp(t, end - 0.30, end)
        return dict(loc=pos, scale=max(s, 0.001))
    run(o, BURST, end, fn)
# the opening flash and a thin ring of streaks around the shape
flash(BURST, FW_CENTER, 0.42, 4, "fw_open")
light_flash(BURST, FW_CENTER + Vector((0, -0.4, -0.3)), 45.0, (0.25, 0.45, 1.0), 9)
for k in range(16):
    a = k * math.tau / 16 + 0.1
    d = FW_X * math.cos(a) + FW_Z * math.sin(a)
    puff(P_CORE if k % 2 else P_TAIL, BURST, 0.34, FW_CENTER + d * 0.18, FW_CENTER + d * 0.82, 0.030, 0.022,
         "fw_streak")
for k in (0, 1, 2, 3, 4):
    a = k * math.tau / 5 + 0.6
    sparkle(BURST + 0.22 + 0.09 * k, FW_CENTER + FW_X * (0.52 * math.cos(a)) + FW_Z * (0.50 * math.sin(a)), 0.09)
# embers drifting down; they die well above the head
for i in range(46):
    t0 = BURST + 0.35 + random.random() * 0.62
    start = FW_CENTER + FW_X * random.uniform(-0.48, 0.48) + FW_Z * random.uniform(-0.45, 0.25)
    end = start + Vector((random.uniform(-0.12, 0.12), random.uniform(-0.08, 0.08), 0))
    end.z = max(start.z - random.uniform(0.35, 0.75), 1.38)
    o = copy_of(P_FW if i % 3 == 0 else (P_TAIL if i % 3 == 1 else P_CORE), "ember")
    life = 0.42 + 0.25 * random.random()

    def fn(t, t0=t0, start=start, end=end, life=life):
        u = min(max((t - t0) / life, 0.0), 1.0)
        pos = start.lerp(end, u)
        pos.x += 0.025 * math.sin(u * 11)
        return dict(loc=pos, scale=max(0.019 * (1 - u), 0.001))
    run(o, t0, min(t0 + life, LENGTH), fn)

# ---------------------------------------------------------------- step 6: smoke puff, soot shaken off
# smoke still curling off the scorched tower
for i in range(9):
    t0 = FIRE + 0.30 + i * 0.12
    a = i * 2.39996
    p0 = at(t0, (0.20 * math.cos(a), 0.20 * math.sin(a), 1.10))
    puff(P_DUST if i % 2 else P_STEAM, t0, 0.40, p0, p0 + Vector((0.05 * math.cos(a), 0.05 * math.sin(a), 0.28)),
         0.025, 0.055, "scorch")
M_POOF = rc.mat("Poof", (0.16, 0.16, 0.17), 1.0, alpha=0.88)
P_POOF = proto_ball("pPoof", M_POOF)
p0 = at(POOF, (0.0, 0.0, 1.12))
for off, r in (((0, 0, 0.38), 0.17), ((-0.13, 0, 0.31), 0.11), ((0.13, 0.02, 0.33), 0.12),
               ((0.03, -0.06, 0.48), 0.11), ((-0.07, 0.04, 0.45), 0.09)):
    puff(P_POOF, POOF, 0.62, p0 + Vector(off) * 0.25, p0 + Vector(off) * 1.25, r * 0.5, r, "poof")
for i in range(46):
    t0 = SHAKE0 + 0.02 + random.random() * 0.22
    a = random.random() * math.tau
    z = random.uniform(0.20, 1.05)
    start = at(t0, (0.29 * math.cos(a), 0.29 * math.sin(a), z))
    out = Vector((math.cos(a), math.sin(a), 0))
    end = start + out * random.uniform(0.18, 0.42)
    end.z = max(start.z - random.uniform(0.15, 0.45), 0.02)
    puff(P_FLAKE, t0, 0.26, start, end, 0.030, 0.022, "flake")

# ---------------------------------------------------------------- camera: room for the sky
R.frame_stage(look_z=1.27, zoom=1.45)
_c = Vector((0, 0, 1.27))
R.cam_views["far"] = _c + Vector((-rc.HEIGHT * 5.0, -rc.HEIGHT * 10.0, rc.HEIGHT * 4.0)) * 0.80

STILLS = [0.03, 0.40, 0.63, 0.75, 1.03, 1.17,                 # step 1
          1.37, 1.57, 1.73, 2.00,                             # step 2
          SHOTS[0] + 0.035, SHOTS[1] + 0.035, SHOTS[2] + 0.07, SHOTS[3] + 0.17,     # step 3
          3.27, 3.50, 3.73, 3.93,                             # step 4
          4.03, 4.17, 4.37, 4.57, 4.77, 4.93,                 # step 5
          5.07, 5.25, 5.47, 5.63, 5.77, 5.89]                 # step 6
_only = os.environ.get("EMOTE_STILLS")
if _only:
    STILLS = [float(x) for x in _only.split(",")]
R.finish(stills=STILLS, still_size=int(os.environ.get("EMOTE_STILL_SIZE", "400")))
