"""rm_anim_crocodile_hunt.py - the crocodile's hunt at the bridge on the map's own clock (R1121, beat 5), the second
motion test: up onto the planks, the jaws open at the pawn, the bite, and down into the water with it.

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_anim_crocodile_hunt.py
        -- [--miss] [--deep] [--stills] [--video] [--save]

Opens rm_anim_crocodile.blend and keys one hunt of BridgeCrocodile (RoyalMenagerieMovers.cs) against a 1 m stand-in
pawn standing 1 m in from the deck's edge. The hunt's own times are the device's (RoyalMenagerieTimes): Track 0.6 s,
Lock 0.45 s, Bite (LungeT) 0.22 s, then Recover (SnapRecover 1.8 s). The jaws shut when the device judges the bite
(Track + Lock + LungeT = 1.27 s), and the pawn then flies the device's own arc (LaunchPad.ArcVelocity from its feet to
T.CrocDrop: DragOut 2.6 m off the edge, the water + 0.2, SnapClear 0.5 m over its feet): 0.834 s. The crocodile holds
it in its jaws along that arc - its head is put where the arc puts the pawn, the body hung behind it - and swings off
the deck round to its left, lands with it beside the deck, rolls once (the death roll) and lets go.

The test frame: the deck's edge on x = 0, the deck at x < 0 (2.8 m wide, its top 1 m over the water, 0.5 m thick),
the water's surface z = 0, y along the deck. The crocodile's root is the rig's origin (the belly's underside, under
the trunk's middle); its body is a chain built from the pelvis by bends at each joint (forward to the snout, back to
the tail's tip).

Where this differs from the device's own root path (no gameplay changes: the crocodile has no collider; the bite's
time, the ring and the pawn's arc stay the device's) is in NOTES.md "사냥 시험".
"""
import math
import os
import sys

sys.dont_write_bytecode = True

import bpy                                   # noqa: E402
import numpy as np                           # noqa: E402
from mathutils import Matrix, Quaternion, Vector   # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "tiger"))
import rm_anim_lib as L                      # noqa: E402
import rm_anim_crocodile_swim as S           # noqa: E402

OPT = {}
_argv = sys.argv
for a in _argv[_argv.index("--") + 1:] if "--" in _argv else []:
    k, _, v = a.lstrip("-").partition("=")
    OPT[k] = v if v else True

STILLS = os.path.join(HERE, "stills")
RIG_BLEND = os.path.join(HERE, "rm_anim_crocodile.blend")
HUNT_BLEND = os.path.join(HERE, "rm_anim_crocodile_hunt.blend")
RATE, FPS = 120, 30                          # keys a second; the real-speed video takes every 4th, the slow one all

# ------------------------------------------------------------------ the map (RoyalMenagerieTimes.cs, LaunchPad.cs)
G = 9.81
DECK_TOP, DECK_THICK, BRIDGE_W = 1.0, 0.5, 2.8      # L2 - PoolWater; BridgeDeck; BridgeW
FLOAT = -0.38                                       # CrocFloat - PoolWater
SNAP_TRACK, SNAP_LOCK, LUNGE_T, DRAG_T, SNAP_RECOVER = 0.6, 0.45, 0.22, 0.55, 1.8
SNAP_CLEAR, DRAG_OUT, DROP_UP = 0.5, 2.6, 0.2       # SnapClear, DragOut, CrocDrop's PoolWater + .2
LANE0 = 1.0                                         # CrocLane0 - BridgeW / 2: its inner lane, off the edge
PAWN_IN = 1.0                                       # the ring between ReachNear 0.5 and ReachFar 1.8 in from the edge
GRIP_H = 0.32                                       # where the jaws hold the 1 m stand-in, over its feet (low, as a
                                                    # crocodile takes prey at the water's edge: by the legs)
FEET0 = Vector((-PAWN_IN, 0.0, DECK_TOP))
DROP = Vector((DRAG_OUT, 0.0, DROP_UP))
_rise = DROP.z - FEET0.z
_apex = max(_rise, 0.0) + max(0.05, SNAP_CLEAR)
V_UP = math.sqrt(2.0 * G * _apex)
T_ARC = math.sqrt(2.0 * _apex / G) + math.sqrt(2.0 * (_apex - _rise) / G)     # LaunchPad.ArcSeconds
V_ACROSS = Vector((DROP.x - FEET0.x, DROP.y - FEET0.y, 0.0)) / T_ARC
ROLL_HZ = 1.6                                       # Fish et al. 2007: the death roll

# the hunt's moments (seconds from the start of Track)
U_LOCK = SNAP_TRACK
U_BITE = U_LOCK + SNAP_LOCK
U_DRAG = U_BITE + LUNGE_T                           # the device's Bite(): the jaws shut, the pawn is launched
U_SPLASH = U_DRAG + T_ARC                           # the arc's end, the pawn's feet 0.2 m over the water
T_FALL = 0.20                                       # on down into the water at the arc's end speed (~5 m/s) and g
U_IN = U_SPLASH + T_FALL
U_ROLLED = U_IN + 1.0 / ROLL_HZ
U_LET_GO = U_ROLLED + 0.3
U_RECOVERED = U_DRAG + SNAP_RECOVER
U0, U1 = -1.2, 4.2                                  # the keyed span: a little swim before, the swim away after
SLOW = (0.0, 3.2)                                   # the slow video's span (Track's start to the let-go)

TRACK_FROM = Vector((LANE0, 1.5, FLOAT))            # where its root is when Track starts (its head beside the pawn)
TRACK_TO = Vector((1.85, 0.0, -0.30))               # Track's end: facing the deck, the snout at its edge
LOCK_TO = Vector((0.85, 0.0, 0.62))                 # Lock's end: the front feet on the planks, the chest up
LOCK_HEAD_Z = 1.52                                  # Lock's end: the head's base this high, the gaping jaws over the planks
CHEST_Z = DECK_TOP + 0.41                           # the bite: the chest's joint line when its belly lies on the planks
ROLL_C = Vector((0.0, 0.0, 0.28))                   # the roll's axis runs through the trunk, over the belly (root)


def feet_on_arc(t):
    """The pawn's feet t seconds after the bite, on the device's arc."""
    t = max(0.0, min(T_ARC, t))
    return FEET0 + V_ACROSS * t + Vector((0.0, 0.0, V_UP * t - 0.5 * G * t * t))


def grip_target(u):
    """Where the jaws hold the pawn at hunt time u: its waist over its feet (standing, then on the arc)."""
    return feet_on_arc(u - U_DRAG) + Vector((0.0, 0.0, GRIP_H))


# ------------------------------------------------------------------ small helpers
def ease(k):
    k = min(1.0, max(0.0, k))
    return k * k * (3.0 - 2.0 * k)


def lerp(a, b, k):
    return a + (b - a) * k


def span(u, a, b):
    return min(1.0, max(0.0, (u - a) / (b - a)))


def rad(d):
    return math.radians(d)


def elevation(v):
    """How far v points up (deg)."""
    return math.degrees(math.atan2(v.z, math.hypot(v.x, v.y)))


def root_of(f, lo, hi, steps=40):
    """Where the rising function f crosses 0 in [lo, hi] (bisection); the nearer end when it does not."""
    flo, fhi = f(lo), f(hi)
    if flo >= 0.0:
        return lo
    if fhi <= 0.0:
        return hi
    for _ in range(steps):
        mid = 0.5 * (lo + hi)
        if f(mid) < 0.0:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def body_turn(psi, theta, phi):
    """The body's turn: yaw psi (0 facing -Y, + to its left), pitch theta (+ nose up), roll phi (+ its left side down)."""
    return (Matrix.Rotation(rad(psi), 3, "Z") @ Matrix.Rotation(rad(-theta), 3, "X")
            @ Matrix.Rotation(rad(phi), 3, "Y"))


def fwd_bend(p, w):
    """A forward segment's bend at its joint: p up (+ the segment rises), w to the animal's left."""
    return Matrix.Rotation(rad(w), 3, "Z") @ Matrix.Rotation(rad(-p), 3, "X")


def back_bend(p, w):
    """A backward segment's bend (pelvis, tail): p up (+ the tail rises), w to the animal's left."""
    return Matrix.Rotation(rad(-w), 3, "Z") @ Matrix.Rotation(rad(p), 3, "X")


# bone: (head joint, tail joint, its segment's frame key) - joints as rm_anim_crocodile_swim.CHAIN numbers them
# (0 the snout's tip, 1 the head's base, 2 the neck's base, 3 - 4 the trunk, 5 the pelvis, 6 - 14 the tail)
BONES = [("hips", 5, 6, 6), ("spine_01", 5, 4, 4), ("spine_02", 4, 3, 3), ("spine_03", 3, 2, 2),
         ("neck_01", 2, 1, 1), ("head", 1, 0, 0)] + [("tail_%02d" % i, 5 + i, 6 + i, 6 + i) for i in range(1, 9)]


# ------------------------------------------------------------------ the designed motion
class Pose:
    """Everything the hunt sets at one moment."""
    def __init__(self):
        self.O = Vector((0.0, 0.0, FLOAT))    # the rig's origin (before the roll's axis and the fit)
        self.psi = self.theta = self.phi = 0.0
        self.fb = {}                          # forward bends {joint: [p, w]}: the segment forward of joint 5 .. 1
        self.tb = {}                          # backward bends {joint: [p, w]}: the segment behind joint 5 .. 13
        self.jaw = 0.0                        # 0 .. 1 of JAW_MOST
        self.fit = 0.0                        # how much of the way the whole body is moved to put the grip on target
        self.fit_flat = False                 # ... across only (the bite: the belly stays on the planks)
        self.target = None
        self.chest_z, self.chest_w = None, 0.0   # the chest's joint line put at this height (the whole body lifted)
        self.neck_z = None                    # the neck bent so the head's base is this high ...
        self.aim_at, self.aim_w = None, 0.0   # ... and the head turned so the jaws point here (aim_w of the way)
        self.head_roll = 0.0                  # the head turned about its own length (deg): a sideways bite
        self.hands = ("fold", 1.0)            # mode, blend into it from the previous frame's target
        self.feet = ("fold", 1.0)
        self.wave = (0.0, 0.51)               # the tail's wave: amplitude scale, beats a second


JAW_MOST = 50.0                               # the bend test's wide gape (stills/bend_gape.png)
JAW_LOCK = 0.85                               # the gape while it rises and aims
JAW_HOLD = 38.0 / JAW_MOST                    # holding the pawn's legs (0.35 m across) 0.45 m in front of the hinge
HEAD_LIFT = 8.0                               # a gaping crocodile tips its head up (deg at the full gape)
BITE_ROLL = 35.0                              # the sideways bite (Porro et al.: crocodiles swipe their heads sideways)
CACHE = {}                                    # the bends at the bite, the root at the arc's end (filled before keying)

# designed up-bends (deg) of the forward segments at the hunt's moments, the trunk's only (the neck and the head
# are bent by the aim): with the root's pitch, the trunk's segments rise 34, 30, 22 at Lock's end and 32, 17, 0 at
# the bite (the chest flat on the planks)
LOCK_FB = {4: -4.0, 3: -8.0}
BITE_FB = {4: -15.0, 3: -17.0}
CARRY_FB = {4: -4.0, 3: 0.0, 2: 6.0, 1: 0.0}
LOCK_THETA, BITE_THETA = 34.0, 32.0


def addb(d, j, p=0.0, w=0.0):
    a = d.setdefault(j, [0.0, 0.0])
    a[0] += p
    a[1] += w


def mix(a, b, k):
    return {j: lerp(a.get(j, 0.0), b.get(j, 0.0), k) for j in set(a) | set(b)}


def design(u):
    """The designed pose at hunt time u (before the wave, the fit and the limbs)."""
    if MISS and u >= U_DRAG:
        return design_miss(u)
    q = Pose()
    if u < 0.0:                                                 # swimming its inner lane at 1 m/s toward the pawn
        q.O = TRACK_FROM + Vector((0.0, -u, 0.0))
        q.wave = (1.0, 0.51)
        return q
    if u < U_LOCK:                                               # Track: the head swung at the pawn, the body after it
        s = span(u, 0.0, U_LOCK)
        h = (2 * s ** 3 - 3 * s * s + 1, s ** 3 - 2 * s * s + s, -2 * s ** 3 + 3 * s * s, s ** 3 - s * s)
        m0 = Vector((0.0, -1.0, 0.0)) * U_LOCK                   # from its swimming speed ...
        q.O = TRACK_FROM * h[0] + m0 * h[1] + TRACK_TO * h[2]   # ... to a stop, eyeing the pawn
        q.O.z = lerp(FLOAT, TRACK_TO.z, ease(s))
        q.psi = -90.0 * ease(s)
        c = math.sin(math.pi * min(1.0, s * 1.15))               # the C of the turn, concave to its right
        for j in (4, 3, 2, 1):
            addb(q.fb, j, 0.0, -5.0 * c)
        for j in range(5, 10):
            addb(q.tb, j, 0.0, -7.0 * c)
        q.jaw = 0.15 * ease(s)
        q.wave = (lerp(1.0, 0.35, ease(s)) + 0.8 * math.sin(math.pi * s), 0.9)
        return q
    if u < U_BITE:                                               # Lock: up onto the deck's edge, the jaws wide
        s = span(u, U_LOCK, U_BITE)
        e = ease(s)
        # (the deep bite's further climb comes once the head is over the planks: in the second half)
        q.O = TRACK_TO.lerp(_LOCK_TO_0, e) + (LOCK_TO - _LOCK_TO_0) * ease(span(s, CLIMB_FROM, 1.0))
        q.psi = -90.0
        q.theta = LOCK_THETA * e
        for j, p in LOCK_FB.items():
            addb(q.fb, j, p * e)
        for j in range(6, 10):
            addb(q.tb, j, -10.0 * e)                             # the tail down into the water behind
        q.neck_z, q.aim_at, q.aim_w = LOCK_HEAD_Z, grip_target(U_DRAG), ease(s / 0.7)   # the head up at the pawn
        q.jaw = (lerp(0.15, 0.0, ease(s / 0.3)) if s < 0.55       # shut while the head comes over the edge, then
                 else lerp(0.0, JAW_LOCK, ease((s - 0.55) / 0.45)))   # wide once it is over the planks
        q.wave = (lerp(0.35, 0.6, s) + 1.6 * math.sin(math.pi * s), 1.3)   # one hard sweep drives it up
        q.hands = ("climb", s)
        q.feet = ("kick", s)
        return q
    if u < U_DRAG:                                               # Bite: the chest onto the planks, the jaws at the pawn
        s = span(u, U_BITE, U_DRAG)
        e = ease(s)
        q.O = LOCK_TO.copy()
        q.target = grip_target(U_DRAG)
        q.fit, q.fit_flat = e, True
        q.chest_z, q.chest_w = CHEST_Z, e
        q.neck_z, q.aim_at, q.aim_w = lerp(LOCK_HEAD_Z, q.target.z + 0.12, e), q.target, 1.0
        q.head_roll = BITE_ROLL * ease(s / 0.6)
        q.psi = -90.0
        q.theta = lerp(LOCK_THETA, BITE_THETA, e)
        for j, p in mix(LOCK_FB, BITE_FB, e).items():
            addb(q.fb, j, p)
        for j in range(6, 10):
            addb(q.tb, j, -10.0)
        q.jaw = (lerp(JAW_LOCK, 1.0, ease(s / 0.45)) if s < 0.6
                 else lerp(1.0, JAW_HOLD, ease(span(s, 0.6, 1.0))))
        q.wave = (0.6, 1.3)
        q.hands = ("step", s) if PAWN_IN > SHALLOW_IN + 1e-6 else ("planted", 1.0)
        q.feet = ("kick", 1.0)
        return q
    if u < U_SPLASH:                                             # off the deck with it, swinging round to its left
        s = span(u, U_DRAG, U_SPLASH)
        e = ease(s)
        sw = math.sin(math.pi * min(1.0, s / 0.9))
        q.fit, q.target = 1.0, grip_target(u)
        q.psi = -90.0 + 90.0 * ease(s / 0.9)                     # the swing done just before the splash: the last
        q.theta = (lerp(BITE_THETA, 48.0, ease(s / 0.35)) if s < 0.35   # few hundredths it falls as one with the pawn
                   else lerp(48.0, -10.0, ease((s - 0.35) / 0.55)))   # reared up with it, then down
        q.phi = 40.0 * ease(s / 0.9)                             # twisting into the swing, its left side down
        q.head_roll = BITE_ROLL * (1.0 - ease(s / 0.4))
        for j, p in mix(CACHE.get("bite_fb", BITE_FB), CARRY_FB, ease(s / 0.5)).items():
            addb(q.fb, j, p, 10.0 * sw)
        for j in range(5, 11):
            addb(q.tb, j, lerp(-10.0 if j >= 6 else 0.0, 0.0, e), 9.0 * sw)
        q.jaw = JAW_HOLD
        q.wave = (lerp(0.6, 1.4, sw), 1.3)
        dk = (PAWN_IN - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN)
        q.hands = ("fold_after", ease(span(s, 0.0, lerp(0.25, FOLD_DEEP[0], dk))))
        q.feet = ("fold_after", ease(span(s, 0.0, lerp(0.4, FOLD_DEEP[1], dk))))
        return q
    o = CACHE.get("splash", Vector((DRAG_OUT, 1.55, 0.4)))
    for j, p in CARRY_FB.items():                                # the carry's bends, eased out over the roll
        addb(q.fb, j, p * (1.0 - ease(span(u, U_IN, U_ROLLED))))
    if u < U_IN:                                                 # on down into the water with it
        s = span(u, U_SPLASH, U_IN)
        t = u - U_SPLASH
        vz = V_UP - G * T_ARC                                    # the arc's end speed, down
        q.O = Vector((o.x + V_ACROSS.x * t * (1.0 - 0.5 * s), o.y,
                      max(FLOAT - 0.08, o.z + vz * t - 0.5 * G * t * t)))
        q.theta = lerp(-10.0, 0.0, s)
        q.phi = 40.0
        q.jaw = JAW_HOLD
        q.wave = (lerp(0.6, 0.3, s), 1.3)
        return q
    if u < U_LET_GO:                                             # the death roll: once round, head and tail canted
        s = span(u, U_IN, U_ROLLED)
        x_in = o.x + V_ACROSS.x * T_FALL * 0.5
        # rolling at the surface: the roll's axis (0.28 over the root) about at the water, half of it above
        q.O = Vector((lerp(x_in, DRAG_OUT, ease(s)), o.y - 0.15 * s, lerp(FLOAT - 0.08, -0.30, ease(s))))
        q.phi = 40.0 + 360.0 * ease(s)
        k = ease(span(u, U_IN, U_IN + 0.15)) * (1.0 - ease(span(u, U_ROLLED, U_LET_GO)))
        for j in (2, 1):
            addb(q.fb, j, 0.0, 16.0 * k)
        for j in (5, 6, 7):
            addb(q.tb, j, 0.0, 10.0 * k)
        q.jaw = JAW_HOLD
        q.wave = (0.3 * (1.0 - s), 0.51)
        return q
    # lets go of it, settles level at its eyes and swims off along its outer lane
    d = u - U_LET_GO
    q.O = Vector((DRAG_OUT, o.y - 0.15 - 0.9 * d * ease(span(d, 0.0, 0.6)), lerp(-0.30, FLOAT, ease(span(d, 0.2, 0.9)))))
    q.phi = 400.0 - 40.0 * ease(span(d, 0.0, 0.4))
    q.jaw = JAW_HOLD + (0.7 - JAW_HOLD) * math.sin(math.pi * span(d, -0.15, 0.45))
    q.wave = (ease(span(d, 0.0, 0.5)), 0.51)
    return q


# ------------------------------------------------------------------ the miss (12-22, the user's video review)
# "실제로 집게 ... 판정" / "튀는 부분 전부 자연스럽게": a hunt whose ring is empty at the bite no longer carries an empty
# mouth through the throw and the death roll. From the bite on (U_DRAG) the jaws snap shut on nothing, the head shakes
# once, it pushes back off the planks (back first, then down, so the head clears the deck) into the water facing the
# deck, swings round to its left about its shoulders and swims off ahead (-Y) at 1 m/s - the swim the device carries on
# with. AN_Crocodile_Hunt_R_Miss / _L_Miss (rm_bake_crocodile_clips.py); identical to the hunt up to the bite.
MISS = False                                        # design() draws the miss after the bite (the bake sets it)
U_SHUT = U_DRAG + 0.08                              # the jaws shut on nothing
U_BACK = U_DRAG + 1.0                               # off the planks, in the water facing the deck (= TRACK_TO)
U_TURNED = U_BACK + 0.72                            # swung round to its left: facing ahead (-Y)
U_MISS_END = 3.6                                    # swimming ahead at 1 m/s; ends on the swim's first frame
SHOULDER = 0.9                                      # it turns about its shoulders, this far ahead of its root
MISS_BACK = TRACK_TO.copy()
SWIM_OFF_V, SWIM_OFF_ACC = 1.0, 1.25                # the swim off: m/s, reached this many s after U_BACK


def heading(psi):
    """The way the body faces at yaw psi (the test frame: psi 0 faces -Y, + to its left)."""
    return Vector((math.sin(rad(psi)), -math.cos(rad(psi)), 0.0))


def miss_psi(u):
    return -90.0 + 90.0 * ease(span(u, U_BACK, U_TURNED))


def miss_speed(u):
    return SWIM_OFF_V * ease((u - U_BACK) / SWIM_OFF_ACC)


def miss_shoulder(u, step=1.0 / 480.0):
    """Its shoulders from U_BACK: a swimmer's point that only ever moves the way the body faces (no sideways slide)."""
    s = Vector((MISS_BACK.x - SHOULDER, MISS_BACK.y, 0.0))
    t = U_BACK
    while t < u - 1e-9:
        h = min(step, u - t)
        m = t + 0.5 * h
        s += heading(miss_psi(m)) * (miss_speed(m) * h)
        t += h
    return s


def design_miss(u):
    q = Pose()
    d = u - U_DRAG
    target = grip_target(U_DRAG)                               # where the pawn stood: nobody there now
    if u < U_BACK:
        s = span(u, U_DRAG, U_BACK)
        late = MISS_DOWN_DEEP * (PAWN_IN - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN)
        sx, sz = ease(s / 0.75), ease((s - 0.3 - late) / (0.7 - late))   # back off the planks first (3 m/s at most), then down
        q.O = Vector((lerp(LOCK_TO.x, MISS_BACK.x, sx), 0.0, lerp(LOCK_TO.z, MISS_BACK.z, sz)))
        q.target = target
        q.fit, q.fit_flat = 1.0 - sx, True                     # the bite's reach taken back with the same push
        cl = MISS_CHEST_LATE * (PAWN_IN - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN)
        q.chest_z, q.chest_w = CHEST_Z, 1.0 - ease(span(s, cl, 0.6 + cl))
        q.neck_z, q.aim_at, q.aim_w = target.z + 0.12 - 0.15 * ease(d / 0.2), target, 1.0 - ease(s / 0.55)
        q.head_roll = BITE_ROLL * (1.0 - ease(d / 0.22))
        q.psi = -90.0
        q.theta = lerp(BITE_THETA, 0.0, sz)
        for j, p in mix(CACHE.get("bite_fb", BITE_FB), {}, ease(s / 0.8)).items():
            addb(q.fb, j, p)
        # one shake of the empty jaws, side to side
        addb(q.fb, 1, 0.0, 7.0 * math.sin(2.0 * math.pi * 3.0 * d) * ease(d / 0.05) * (1.0 - ease(d / 0.35)))
        for j in range(6, 10):
            addb(q.tb, j, -10.0 * (1.0 - sz))
        q.jaw = JAW_HOLD * (1.0 - ease(d / (U_SHUT - U_DRAG)))
        q.wave = (lerp(0.6, 0.5, s), lerp(1.3, 0.9, s))
        fg = MISS_FOLD_LONG * (PAWN_IN - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN)
        q.hands = ("fold_after", ease(span(s, 0.05, 0.4 + fg)))
        q.feet = ("fold_after", ease(span(s, 0.0, 0.35)))
        return q
    psi = miss_psi(u)
    q.psi = psi
    q.O = miss_shoulder(u) - heading(psi) * SHOULDER
    q.O.z = lerp(MISS_BACK.z, FLOAT, ease(span(u, U_BACK, U_TURNED)))
    if u < U_TURNED:                                           # the swing round: a C to its left, one hard sweep
        s = span(u, U_BACK, U_TURNED)
        c = math.sin(math.pi * s)
        for j in (4, 3, 2, 1):
            addb(q.fb, j, 0.0, 6.0 * c)
        for j in range(5, 10):
            addb(q.tb, j, 0.0, 8.0 * c)
        q.wave = (0.5 + 0.5 * ease(s) + 0.6 * c, lerp(0.9, 0.51, ease(s)))
        return q
    q.wave = (1.0, 0.51)                                       # swimming ahead
    return q


# ------------------------------------------------------------------ the root's jerks smoothed (12-22, the user's review)
# "중간에 튀는 부분 전부 자연스럽게 다듬어 프레임별로": the design's root changed speed at once at three moments of the
# catch - the bite (U_DRAG: at rest on the planks, then at once on the thrown pawn's arc, 5.6 m/s in a frame), the arc's
# end (U_SPLASH: the carry's fit handing over to the fall, 2 m/s) and the water (U_IN: the fall stopped dead at its
# floor, 6.5 m/s). SHIFT moves the whole body (rigidly; the limbs' IK follows) so the root keeps its speed through them:
# from the bite the root goes on at the speed it had and its lag behind the arc closes over YANK_T (a cubic: the jaws
# trail the pawn by at most ~0.17 m for a fifth of a second; the pawn in the game is a thrown ragdoll anyway), and
# around the splash and the water it is smoothed (a Gaussian, SPLASH_SIGMA). The miss keeps its own root: the hunt and
# the miss stay one up to the bite.
YANK_T = 0.2
SPLASH_SIGMA = 0.045
SHIFT = {}                                          # keyed frame -> the whole body's shift (filled by prepare_shift)


def raw_root(hunt, u):
    """The design's root at u (no shift; the tail's wave does not move it)."""
    q = design(u)
    lift = HEAD_LIFT * max(0.0, q.jaw - JAW_HOLD) / (1.0 - JAW_HOLD)
    return hunt.chain(q, 0.0, lift)[0]


def shift_at(u):
    return SHIFT.get(frame_of(u), Vector((0.0, 0.0, 0.0)))


def prepare_shift(hunt, end):
    """SHIFT for the keys from U0 to `end` (after CACHE is filled; nothing for the miss)."""
    SHIFT.clear()
    FOLD_FROM.clear()
    if MISS:
        return
    n = frame_of(end)
    raw = [raw_root(hunt, U0 + f / RATE) for f in range(n + 1)]
    fd = frame_of(U_DRAG)
    if U0 + fd / RATE < U_DRAG - 1e-9:
        fd += 1
    v_pre = (raw[fd - 1] - raw[fd - 2]) * RATE
    v_post = (raw[fd + 1] - raw[fd]) * RATE
    e0 = raw[fd] - (raw[fd - 1] + v_pre / RATE)            # the lag at the bite, and how fast it opens
    e1 = (v_post - v_pre) * YANK_T
    for f in range(fd, min(n, fd + int(round(YANK_T * RATE))) + 1):
        k = (f - fd) / (YANK_T * RATE)
        SHIFT[f] = -(e0 * (2 * k ** 3 - 3 * k * k + 1) + e1 * (k ** 3 - 2 * k * k + k))
    sig = SPLASH_SIGMA * RATE
    half = int(3.0 * sig) + 1
    a, b = U_SPLASH - 0.2, U_IN + 0.25
    for f in range(frame_of(a - 0.08), min(n, frame_of(b + 0.08)) + 1):
        u = U0 + f / RATE
        w = ease(span(u, a - 0.08, a)) * (1.0 - ease(span(u, b, b + 0.08)))
        if w <= 0.0:
            continue
        acc, ws = Vector((0.0, 0.0, 0.0)), 0.0
        for j in range(-half, half + 1):
            g = math.exp(-0.5 * (j / sig) ** 2)
            acc += raw[max(0, min(n, f + j))] * g
            ws += g
        SHIFT[f] = SHIFT.get(f, Vector((0.0, 0.0, 0.0))) + (acc / ws - raw[f]) * w


# ------------------------------------------------------------------ building the body from a Pose
class Hunt:
    def __init__(self, rig):
        self.rig = rig
        self.b = S.Body(rig)
        self.R = [p.copy() for p in self.b.pts]
        # between the jaws, 0.45 m in front of the hinge: where it holds the pawn (rest frame)
        self.grip_local = Vector((0.0, -1.55, 0.16)) - self.R[1]
        self.rest_root = self.b.rest["root"]

    def build(self, O, B, fb, tb, q, lift):
        """The joints' points P, each segment's frame F, and the up-bends used at joints 5 .. 1 (the neck's and the
        head's found by the aim)."""
        R = self.R
        P = [None] * 15
        F = {}
        used = {}
        P[5] = O + B @ R[5]
        M = B.copy()
        head_axis = (R[0] - R[1]).normalized()
        for k in (4, 3, 2, 1, 0):
            p, w = fb.get(k + 1, (0.0, 0.0))
            if k == 1 and q.neck_z is not None and q.aim_w > 0.0:
                def miss(pp):
                    return (P[2] + (M @ fwd_bend(pp, w)) @ (R[1] - R[2])).z - q.neck_z
                p = lerp(p, root_of(miss, -30.0, 45.0), q.aim_w)       # a stiff neck: at most 45 up
            if k == 0 and q.aim_at is not None and q.aim_w > 0.0:
                roll = Matrix.Rotation(rad(q.head_roll), 3, head_axis)
                want = elevation(q.aim_at - P[1])

                def miss(pp):
                    return elevation((M @ fwd_bend(pp, w) @ roll) @ self.grip_local) - want
                p = lerp(p, root_of(miss, -45.0, 45.0), q.aim_w)
            used[k + 1] = p
            if k == 0:
                p += lift
            M = M @ fwd_bend(p, w)
            if k == 0 and q.head_roll:
                M = M @ Matrix.Rotation(rad(q.head_roll), 3, head_axis)
            P[k] = P[k + 1] + M @ (R[k] - R[k + 1])
            F[k] = M.copy()
        M = B.copy()
        for k in range(6, 15):
            M = M @ back_bend(*tb.get(k - 1, (0.0, 0.0)))
            P[k] = P[k - 1] + M @ (R[k] - R[k - 1])
            F[k] = M.copy()
        return P, F, used

    def chain(self, q, phase, lift=0.0):
        """The joints' points P and each segment's frame F (world) for Pose q; the tail's wave at `phase`. Also the
        root (O) and the root as the design would give it for the same place (before the roll's axis)."""
        B = body_turn(q.psi, q.theta, q.phi)
        B0 = body_turn(q.psi, q.theta, 0.0)
        axis_shift = B0 @ ROLL_C - B @ ROLL_C                    # rolling about the trunk, not the belly
        O = q.O + axis_shift
        fb = {j: list(v) for j, v in q.fb.items()}
        tb = {j: list(v) for j, v in q.tb.items()}
        amp = q.wave[0]
        if amp > 0.0:                                            # the tail's wave, as sideways bends at each joint
            offs = [amp * self.b.amp(self.b.x[i]) * math.sin(phase - 2 * math.pi * self.b.x[i] / S.LAMBDA)
                    for i in range(5, 15)]
            prev = 0.0
            for n, i in enumerate(range(6, 15)):
                a = math.degrees(math.atan2(offs[n + 1] - offs[n], self.b.seg[i - 1]))
                addb(tb, i - 1, 0.0, a - prev)
                prev = a
        if q.chest_z is not None and q.chest_w > 0.0:            # lifted so the chest lies on the planks
            P, _, _ = self.build(O, B, fb, tb, q, lift)
            O = O + Vector((0.0, 0.0, (q.chest_z - P[3].z) * q.chest_w))
        P, F, used = self.build(O, B, fb, tb, q, lift)
        if q.target is not None and q.fit > 0.0:                 # the whole body moved so the jaws are on the pawn
            shift = (q.target - self.grip(P, F)) * q.fit
            if q.fit_flat:
                shift.z = 0.0
            O = O + shift
            P = [p + shift for p in P]
        return O, O - axis_shift, B, P, F, used

    def grip(self, P, F):
        return P[1] + F[0] @ self.grip_local

    def bones_want(self, P, F):
        left = Vector((1.0, 0.0, 0.0))
        return {nm: S.bone_frame(P[h], P[t] - P[h], F[key] @ left) for nm, h, t, key in BONES}


# the limbs: where each IK target (the wrist / the ankle) goes in each mode. 'fold' rides a bone (the swim's FOLD,
# rest-frame points); 'reach' forward and up off the shoulders; 'planted' fixed on the planks; 'kick' the hind feet
# pushed back and down off the hips. 'climb' is fold -> reach -> planted.
REACH = {"ik_hand_l": ("spine_03", Vector((0.34, -1.00, 0.58)), Vector((0.1, -1.0, 0.2))),
         "ik_hand_r": ("spine_03", Vector((-0.34, -1.00, 0.58)), Vector((-0.1, -1.0, 0.2)))}
KICK = {"ik_foot_l": ("hips", Vector((0.32, 0.42, 0.12)), Vector((0.1, 1.0, -0.5))),
        "ik_foot_r": ("hips", Vector((-0.32, 0.42, 0.12)), Vector((-0.1, 1.0, -0.5)))}
# on the planks just in from the edge, the wrist 0.09 over them; the crocodile faces -X there, its left is -Y
PLANT = {"ik_hand_l": (Vector((-0.10, -0.36, DECK_TOP + 0.09)), Vector((-0.95, -0.3, -0.1))),
         "ik_hand_r": (Vector((-0.10, 0.36, DECK_TOP + 0.09)), Vector((-0.95, 0.3, -0.1)))}
HANDS = ("ik_hand_l", "ik_hand_r")
FEET = ("ik_foot_l", "ik_foot_r")

# 12-22, third pass (the coordinator, after a real pawn's pictures: "깊은 자리까지 닿게 ... 앞발을 판자에 두거나 한 발 더
# 디디면서 목 · 앞몸을 더 뻗는 덮치기"): the shallow bite takes a pawn SHALLOW_IN in from the deck's edge (the test above),
# the deep one DEEP_IN in. For the deep one it climbs DEEP_CLIMB of the extra further up onto the planks while it rears
# (its root and its planted hands that much further in: one more step) and the bite's lunge takes it the rest of the
# way. Unity blends the two by how far in the ring is (RoyalMenagerieTimes CrocBiteNear .. CrocBiteFar); both are the same
# up to the Lock and keep the same moments (the arc's time does not depend on how far it goes).
SHALLOW_IN, DEEP_IN = 1.0, 1.6
STEP_UP = float(OPT.get("step_up", 0.1))
STEP_IN = float(OPT.get("step_in", 0.9))               # how much further in the deep bite's hands come down
DEEP_CLIMB = float(OPT.get("deep_climb", 0.5))
# (12-22, third pass: in Play the deep clip's arm turned 2,000 deg/s - the bite's step, .6 m in .14 s, and the fold back
# from that far in) the climb from CLIMB_FROM of the Lock; the step over STEP_SPAN of the Bite (the hands put down
# STEP_IN further in, lifted STEP_UP on the way); the deep bite's hands and feet fold back over FOLD_DEEP of the carry's
# arc (the shallow's .25 / .4)
CLIMB_FROM = float(OPT.get("climb_from", 0.45))
STEP_SPAN = tuple(float(x) for x in OPT.get("step_span", "0.0,0.85").split(","))
FOLD_DEEP = tuple(float(x) for x in OPT.get("fold_deep", "0.5,0.6").split(","))
# the deep bite's fold from where each hand / foot was as it began, carried along with the body (FOLD_FROM: in its fold
# bone's rest frame) - the planted hands left behind by the body as it is dragged back whipped the arms round (2,100 deg/s)
FOLD_REL = str(OPT.get("fold_rel", "1")) == "1"
# (12-22, fourth pass: the hand's straight way from in front of the shoulder to its fold went through the shoulder and
# folded the arm right up, 1,900 deg/s) the way bows out by FOLD_BULGE (in the fold bone's rest frame, +z up): the
# carried bite's down (over the water by then), the miss's up (still over the planks)
FOLD_BULGE = tuple(float(x) for x in str(OPT.get("fold_bulge", "0,0,-0.15")).split(","))
MISS_BULGE = tuple(float(x) for x in str(OPT.get("miss_bulge", "0,0,0.15")).split(","))
# the deep miss (its head and chest .6 m further in): down off the planks MISS_DOWN_DEEP of its back-off later, its chest
# held up MISS_CHEST_LATE longer and its hands folded over MISS_FOLD_LONG more of it - the shallow miss's timing put its
# head .24 m and its fingers .23 m into the planks
MISS_DOWN_DEEP = float(OPT.get("miss_down_deep", 0.25))
MISS_CHEST_LATE = float(OPT.get("miss_chest_late", 0.2))
MISS_FOLD_LONG = float(OPT.get("miss_fold_long", 0.2))
FOLD_FROM = {}
BITE_THETA_DEEP = float(OPT.get("deep_theta", 12.0))   # the deep bite lies flatter: more of it is on the planks
_BITE_THETA_0 = BITE_THETA
_LOCK_TO_0 = LOCK_TO.copy()
_PLANT_0 = {k: (v[0].copy(), v[1].copy()) for k, v in PLANT.items()}
PLANT_BITE = PLANT


def set_depth(pawn_in):
    """The test's pawn pawn_in in from the deck's edge, and what follows from it."""
    global PAWN_IN, FEET0, V_ACROSS, LOCK_TO, PLANT, PLANT_BITE, BITE_THETA
    PAWN_IN = pawn_in
    BITE_THETA = lerp(_BITE_THETA_0, BITE_THETA_DEEP, (pawn_in - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN))
    FEET0 = Vector((-PAWN_IN, 0.0, DECK_TOP))
    V_ACROSS = Vector((DROP.x - FEET0.x, DROP.y - FEET0.y, 0.0)) / T_ARC
    extra = Vector(((pawn_in - SHALLOW_IN) * DEEP_CLIMB, 0.0, 0.0))
    LOCK_TO = _LOCK_TO_0 - extra
    PLANT = {k: (p - extra, d.copy()) for k, (p, d) in _PLANT_0.items()}
    every = Vector(((pawn_in - SHALLOW_IN) / (DEEP_IN - SHALLOW_IN) * STEP_IN, 0.0, 0.0))     # the bite's step
    PLANT_BITE = {k: (p - every, d.copy()) for k, (p, d) in _PLANT_0.items()}


def ride(pose, rest, bone, at, way):
    m = pose[bone] @ rest[bone].inverted()
    return m @ at, (m.to_3x3() @ way).normalized()


def turn_dir(a, b, w, down):
    """Direction a turned toward b by w (12-22: a lerp of the two went through nothing where they point opposite ways -
    fold back, reach and planted forward - and the hand flipped over in one frame, 161 degrees). Opposite ones turn by
    way of `down`: the fingers swing down past it, as a forelimb strokes."""
    a, b = a.normalized(), b.normalized()
    s = a + b
    m = s + down.normalized() * (2.0 * max(0.0, 1.2 - s.length))
    m = m.normalized() if m.length > 1e-6 else down.normalized()
    if w < 0.5:
        return Quaternion().slerp(a.rotation_difference(m), 2.0 * w) @ a
    return Quaternion().slerp(m.rotation_difference(b), 2.0 * w - 1.0) @ m


# 12-22: each target swings round its limb's root (the shoulder on spine_03, the hip on the hips) and its direction
# turns at most LIMB_TURN degrees a second from the last frame's
LIMB_ROOT = {"ik_hand_l": ("spine_03", "upperarm_l"), "ik_hand_r": ("spine_03", "upperarm_r"),
             "ik_foot_l": ("hips", "thigh_l"), "ik_foot_r": ("hips", "thigh_r")}
LIMB_TURN, LIMB_NEAR = 500.0, 0.9


def swing(name, a, b, w, pose, rest, down):
    """Target point a -> b by w, kept LIMB_NEAR of the nearer end's distance off the limb's root: a straight lerp from
    fold to reach passed by the shoulder, the short arm folded right up and its IK whipped round in a frame (12-22, 60
    degrees a frame at 30 a second). (Swinging it round the shoulder instead crossed the IK's pole: worse.)"""
    bone, top = LIMB_ROOT[name]
    root = ride(pose, rest, bone, rest[top].translation, Vector((0.0, 0.0, 1.0)))[0]
    p = a.lerp(b, w)
    v = p - root
    near = LIMB_NEAR * min((a - root).length, (b - root).length)
    return root + v.normalized() * near if 1e-4 < v.length < near else p


def limb_target(name, mode, k, pose, rest, prev, down=Vector((0.0, 0.0, -1.0))):
    """(point, direction) of IK target `name`: `mode` blended in by k from `prev` (the last frame's) or 'fold'."""
    def of(md):
        if md == "fold":
            bone, at, way = S.FOLD[name]
            return ride(pose, rest, bone, at, way)
        if md == "reach":
            return ride(pose, rest, *REACH[name])
        if md == "planted":
            return PLANT[name][0].copy(), PLANT[name][1].normalized()
        if md == "bite_planted":
            return PLANT_BITE[name][0].copy(), PLANT_BITE[name][1].normalized()
        if md == "kick":
            return ride(pose, rest, *KICK[name])
        raise ValueError(md)
    after = mode == "fold_after"           # the fold once the bite is done (the shallow's: the fold as before)
    if after:
        mode = "fold"
    if after and FOLD_REL and PAWN_IN > SHALLOW_IN + 1e-6 and (prev is not None or name in FOLD_FROM):
        bone, at, way = S.FOLD[name]
        m = pose[bone] @ rest[bone].inverted()
        if name not in FOLD_FROM:
            FOLD_FROM[name] = (m.inverted() @ prev[0], (m.to_3x3().inverted() @ prev[1]).normalized())
        a0, ad = FOLD_FROM[name]
        side = 1.0 if at.x >= 0.0 else -1.0
        bow = MISS_BULGE if MISS else FOLD_BULGE
        mid = a0.lerp(at, k) + Vector((side * bow[0], bow[1], bow[2])) * math.sin(math.pi * k)
        a = ride(pose, rest, bone, a0, ad)
        b = of("fold")
        p = m @ mid
        d = turn_dir(a[1], b[1], k, down)
        d = d.normalized() if d.length > 1e-6 else b[1]
        if prev is not None:
            ang, most = prev[1].angle(d, 0.0), math.radians(LIMB_TURN) / RATE
            if ang > most:
                d = (Quaternion().slerp(prev[1].normalized().rotation_difference(d), most / ang) @ prev[1]).normalized()
        return p, d
    if mode == "step":     # the deep bite: the hands lifted off the Lock's spot and set down further in (one step)
        x = ease(span(k, *STEP_SPAN))
        a, b = of("planted"), of("bite_planted")
        return a[0].lerp(b[0], x) + Vector((0.0, 0.0, STEP_UP * math.sin(math.pi * x))), a[1]
    if mode == "climb":    # 12-22: the stroke forward over 0.66 of the Lock (was 0.55), a fifth eased (a lower peak:
        if k < 0.66:       # in Play its arm turned 1,500+ deg/s, now about 1,200 at 30 a second), planted by the Bite
            x = min(1.0, k / 0.66)
            a, b, w = of("fold"), of("reach"), 0.8 * x + 0.2 * ease(x)
        else:
            x = min(1.0, (k - 0.66) / 0.34)
            a, b, w = of("reach"), of("planted"), 0.8 * x + 0.2 * ease(x)
    elif mode == "kick":
        a, b, w = of("fold"), of("kick"), ease(k / 0.35)
    else:
        a = prev if prev is not None else of(mode)
        b, w = of(mode), k
    p = swing(name, a[0], b[0], w, pose, rest, down)
    d = turn_dir(a[1], b[1], w, down)
    d = d.normalized() if d.length > 1e-6 else b[1]
    if prev is not None:
        ang, most = prev[1].angle(d, 0.0), math.radians(LIMB_TURN) / RATE
        if ang > most:
            d = (Quaternion().slerp(prev[1].normalized().rotation_difference(d), most / ang) @ prev[1]).normalized()
    return p, d


def solve(hunt, u, last, phase):
    """Bases of every animated bone at hunt time u; also what the checks need."""
    q = design(u)
    lift = HEAD_LIFT * max(0.0, q.jaw - JAW_HOLD) / (1.0 - JAW_HOLD)
    O, O_design, B, P, F, used = hunt.chain(q, phase, lift)
    d = SHIFT.get(frame_of(u))
    if d is not None:                                            # the root's jerks smoothed (prepare_shift)
        O, O_design, P = O + d, O_design + d, [p + d for p in P]
    want = hunt.bones_want(P, F)
    b = hunt.b
    basis, pose = {}, {}
    root_m = Matrix.Translation(O) @ B.to_4x4()
    basis["root"] = hunt.rest_root.inverted() @ root_m @ hunt.rest_root
    pose["root"] = hunt.rest_root @ basis["root"]
    for nm, _, _, _ in BONES:
        par = b.parent[nm]
        if par not in pose:
            pose[par] = b.fk_one(par, basis, pose)
        basis[nm] = b.basis_for(nm, want[nm], pose)
        pose[nm] = want[nm]
    basis["jaw"] = Matrix.Rotation(rad(JAW_MOST * q.jaw), 4, "X")
    left_body = B @ Vector((1.0, 0.0, 0.0))
    down_body = B @ Vector((0.0, 0.0, -1.0))
    targets = {}
    for names, (mode, k) in ((HANDS, q.hands), (FEET, q.feet)):
        for nm in names:
            p, d = limb_target(nm, mode, k, pose, b.rest, last.get(nm), down_body)
            targets[nm] = (p, d)
            basis[nm] = b.basis_for(nm, S.bone_frame(p, d, left_body), pose)
    miss = (hunt.grip(P, F) - q.target).length if q.target is not None else 0.0
    return basis, {"q": q, "O": O, "O_design": O_design, "P": P, "miss": miss, "head": want["head"],
                   "targets": targets, "used": used, "grip": hunt.grip(P, F)}


ANIMATED = ["root", "jaw"] + [b[0] for b in BONES] + list(HANDS) + list(FEET)


# ------------------------------------------------------------------ the pawn stand-in
def make_pawn():
    """A 1 m chess pawn (stand-in for the player): base, body, collar, head; its origin at its feet."""
    parts = []
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.27, depth=0.12, location=(0, 0, 0.06))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cone_add(vertices=32, radius1=0.21, radius2=0.10, depth=0.56, location=(0, 0, 0.40))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.16, depth=0.05, location=(0, 0, 0.69))
    parts.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.165, location=(0, 0, 0.835))
    parts.append(bpy.context.active_object)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    pawn = bpy.context.active_object
    pawn.name = "pawn"
    pawn.data.materials.append(S.image_material("pawn_mat", (0.93, 0.89, 0.80)))
    return pawn


def pawn_matrix(u, rec):
    """The pawn's world matrix at u: standing; in the jaws on the device's arc (turned with the head); carried into the
    water and rolled with the head; let go, it bobs up and tips onto its side."""
    if MISS:                                                     # it steps out of the ring before the bite
        return Matrix.Translation(FEET0 + Vector((0.0, 2.6 * ease(span(u, U_LOCK + 0.1, U_DRAG - 0.05)), 0.0)))
    if u < U_DRAG:
        return Matrix.Translation(FEET0)
    grip_off = Matrix.Translation(Vector((0.0, 0.0, -GRIP_H)))
    if u <= U_SPLASH:
        turn = (rec["head"](u).to_3x3() @ rec["head"](U_DRAG).to_3x3().inverted()).to_4x4()
        return Matrix.Translation(grip_target(u) + shift_at(u)) @ turn @ grip_off   # in the jaws (SHIFT)
    held = rec["pawn_splash"]
    hs = rec["head"](U_SPLASH)
    if u < U_LET_GO:
        return rec["head"](u) @ hs.inverted() @ held
    last = rec["head"](U_LET_GO) @ hs.inverted() @ held
    k = u - U_LET_GO
    mid = last @ Vector((0.0, 0.0, GRIP_H))
    loc = Vector((mid.x + 0.30 * k, mid.y - 0.05 * k,
                  lerp(mid.z, 0.05, ease(k / 0.5)) + 0.04 * math.sin(2 * math.pi * 1.3 * k) * min(1.0, k * 3)))
    rot = last.to_quaternion().slerp(Matrix.Rotation(rad(84.0), 4, "Y").to_quaternion(), ease(k / 0.7))
    return Matrix.Translation(loc) @ rot.to_matrix().to_4x4() @ grip_off


# ------------------------------------------------------------------ keying, checks
def frame_of(u):
    return int(round((u - U0) * RATE))


def key_hunt(rig, pawn):
    hunt = Hunt(rig)
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    SHIFT.clear()
    _, info = solve(hunt, U_DRAG - 1e-6, {}, 0.0)           # the bends the aim found at the bite, carried on
    CACHE["bite_fb"] = dict(info["used"])
    _, info = solve(hunt, U_SPLASH - 1e-6, {}, 0.0)         # where the carry leaves the root, for the fall
    CACHE["splash"] = info["O_design"].copy()
    prepare_shift(hunt, U1)
    frames = frame_of(U1)
    logs = []
    last = {}
    heads = {}
    phase = 0.0
    for f in range(frames + 1):
        u = U0 + f / RATE
        basis, info = solve(hunt, u, last, phase)
        phase += 2 * math.pi * info["q"].wave[1] / RATE
        last = info["targets"]
        for nm in ANIMATED:
            pb = rig.pose.bones[nm]
            pb.matrix_basis = basis.get(nm, Matrix.Identity(4))
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
        heads[f] = info["head"]
        logs.append((u, info))
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, frames
    rec = {"head": lambda u: heads[frame_of(u)]}
    rec["pawn_splash"] = pawn_matrix(U_SPLASH, rec)
    pawn.rotation_mode = "QUATERNION"
    for f in range(frames + 1):
        pawn.matrix_world = pawn_matrix(U0 + f / RATE, rec)
        pawn.keyframe_insert("location", frame=f)
        pawn.keyframe_insert("rotation_quaternion", frame=f)
    return frames, logs


def check(rig, frames, logs):
    sc = bpy.context.scene
    print("[hunt] Track 0 .. %.2f  Lock .. %.2f  Bite .. %.2f (the device's bite)  carried .. %.3f (the pawn's arc %.3f s:"
          " up %.2f m/s, across %.2f m/s)  in the water %.3f  rolled %.3f  let go %.3f  (device recovered %.2f)" %
          (U_LOCK, U_BITE, U_DRAG, U_SPLASH, T_ARC, V_UP, V_ACROSS.length, U_IN, U_ROLLED, U_LET_GO, U_RECOVERED))
    for u0 in (0.0, 0.3, U_LOCK, 0.85, U_BITE, U_DRAG, U_DRAG + 0.32, U_SPLASH, U_IN, U_ROLLED):
        u, info = logs[frame_of(u0)]
        O, P = info["O"], info["P"]
        print("[hunt at %.2f] root (%.2f, %.2f, %.2f)  head base (%.2f, %.2f, %.2f)  snout (%.2f, %.2f, %.2f)  pelvis z %.2f"
              "  tail tip z %.2f  neck / head up-bend %.0f / %.0f" %
              (u, O.x, O.y, O.z, P[1].x, P[1].y, P[1].z, P[0].x, P[0].y, P[0].z, P[5].z, P[14].z,
               info["used"].get(2, 0.0), info["used"].get(1, 0.0)))
    worst = max(((info["miss"], u) for u, info in logs if U_DRAG <= u <= U_SPLASH and not MISS), default=(0.0, 0.0))
    print("[hunt check] the jaws off the pawn's waist while carrying it: at most %.3f m (u %.2f)" % worst)
    speeds = sorted((((logs[i + 1][1]["O"] - logs[i][1]["O"]).length * RATE, logs[i][0]) for i in range(len(logs) - 1)),
                    reverse=True)
    print("[hunt check] the root's fastest (m/s at u): " + "  ".join("%.2f at %.3f" % s for s in speeds[:6]))
    ob = next(o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig)
    groups = {g.index: g.name for g in ob.vertex_groups}
    owner = np.array([groups.get(max(v.groups, key=lambda g: g.weight).group, "?") if len(v.groups) else "?"
                      for v in ob.data.vertices])
    deep, deep_u, hits = 0.0, 0.0, []
    reach = {}
    turn_was, turns = None, {}
    for f in range(0, frames + 1, 4):
        sc.frame_set(f)
        u, info = logs[f]
        now = {pb.name: (rig.matrix_world @ pb.matrix).to_quaternion() for pb in rig.pose.bones}
        if turn_was is not None and u > 0.0:
            for nm, qn in now.items():
                a = math.degrees(turn_was[nm].rotation_difference(qn).angle)
                w = min(a, 360.0 - a) * 30.0
                if w > turns.get(nm, (0.0, 0.0))[0]:
                    turns[nm] = (w, u)
            if OPT.get("turn_debug") and 0.6 <= u <= 1.7:
                tg = info["targets"]
                sh = {k: rig.matrix_world @ rig.pose.bones["upperarm_" + k].head for k in "lr"}
                print("[turn u %.3f] " % u + "  ".join(
                    "%s %.0f" % (nm, min(math.degrees(turn_was[nm].rotation_difference(now[nm]).angle),
                                         360 - math.degrees(turn_was[nm].rotation_difference(now[nm]).angle)) * 30.0)
                    for nm in ("upperarm_l", "forearm_l", "upperarm_r", "forearm_r", "shin_r")) +
                    "  | hand_l target-shoulder (%.2f %.2f %.2f) hand_r (%.2f %.2f %.2f) shoulder_l (%.2f %.2f %.2f) | modes %s %s" % (
                        *(tg["ik_hand_l"][0] - sh["l"]), *(tg["ik_hand_r"][0] - sh["r"]), *sh["l"], info["q"].hands, info["q"].feet))
        turn_was = now
        for nm, (p, d) in info["targets"].items():
            lower = ("forearm_" if "hand" in nm else "shin_") + nm[-1]
            tip = rig.matrix_world @ rig.pose.bones[lower].tail
            e = (tip - p).length
            if e > reach.get(nm, (0.0, 0.0))[0]:
                reach[nm] = (e, u)
        dg = bpy.context.evaluated_depsgraph_get()
        ev = ob.evaluated_get(dg)
        me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        ev.to_mesh_clear()
        co = co.reshape(-1, 3)
        mw = np.array(ob.matrix_world)
        co = co @ mw[:3, :3].T + mw[:3, 3]
        inside = ((co[:, 0] < -0.02) & (co[:, 0] > -BRIDGE_W) & (co[:, 2] < DECK_TOP - 0.02)
                  & (co[:, 2] > DECK_TOP - DECK_THICK))
        if inside.any():
            c = co[inside]
            depth = np.minimum(np.minimum(-c[:, 0], DECK_TOP - c[:, 2]), c[:, 2] - (DECK_TOP - DECK_THICK))
            dep = float(depth.max())
            parts = owner[np.nonzero(inside)[0][depth > 0.5 * dep]]
            names, counts = np.unique(parts, return_counts=True)
            hits.append((u, dep, "/".join(names[np.argsort(-counts)][:3])))
            if dep > deep:
                deep, deep_u = dep, u
    for nm, (e, u) in sorted(reach.items()):
        print("[hunt check] %s: the wrist / ankle off its IK target at most %.3f m (u %.2f)" % (nm, e, u))
    tops = sorted(((w, u, nm) for nm, (w, u) in turns.items()), reverse=True)[:6]
    print("[hunt check] the bones' fastest turns (deg/s at 30 a second, Unity's P37 at most 1,500): " +
          "  ".join("%s %.0f at %.2f" % (nm, w, u) for w, u, nm in tops))
    print("[hunt check] the body into the deck: %d of %d sampled frames, at most %.3f m deep (u %.2f)" %
          (len(hits), frames // 4 + 1, deep, deep_u))
    if hits:
        print("[hunt check] into the deck (u: depth m, the deepest parts' bones): " +
              "  ".join("%.2f: %.2f %s" % h for h in hits[:40]))
    pawn = bpy.data.objects["pawn"]
    off = 0.0
    for f in (range(frame_of(U_DRAG), frame_of(U_SPLASH) + 1, 4) if not MISS else ()):
        sc.frame_set(f)
        off = max(off, (pawn.matrix_world.to_translation() - shift_at(U0 + f / RATE)
                        - feet_on_arc(U0 + f / RATE - U_DRAG)).length)
    print("[hunt check] the pawn's feet off the device's arc while carried (tilted in the jaws): at most %.3f m" % off)


# ------------------------------------------------------------------ the scene and pictures
def stripes_material(name, a, b, n=8):
    im = bpy.data.images.new(name, 64 * n, 8)
    px = np.zeros((8, 64 * n, 4), np.float32)
    px[..., 3] = 1.0
    px[..., :3] = a
    for i in range(n):
        px[:, i * 64 + 58:i * 64 + 64, :3] = b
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


def box(name, x0, x1, y0, y1, z0, z1, mat, planks=False):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (x1 - x0, y1 - y0, z1 - z0)
    bpy.ops.object.transform_apply(scale=True)
    if planks:                                      # planks across the deck, 0.25 m each (8 to an image, 2 m)
        uv = ob.data.uv_layers.active
        for poly in ob.data.polygons:
            for li in poly.loop_indices:
                v = ob.matrix_world @ ob.data.vertices[ob.data.loops[li].vertex_index].co
                uv.data[li].uv = ((v.y + 12.0) / 2.0, 0.5)
    ob.data.materials.append(mat)
    return ob


def build_scene():
    box("water", -12.0, 16.0, -14.0, 14.0, -0.02, 0.0, S.image_material("water_mat", (0.22, 0.38, 0.40)))
    box("deck", -BRIDGE_W, 0.0, -9.0, 9.0, DECK_TOP - DECK_THICK, DECK_TOP,
        stripes_material("deck_mat", (0.55, 0.40, 0.25), (0.36, 0.25, 0.15)), planks=True)
    post = S.image_material("post_mat", (0.40, 0.29, 0.18))
    for y in (-6.0, -3.0, 3.0, 6.0):
        for x in (-0.18, -BRIDGE_W + 0.18):
            box("post", x - 0.12, x + 0.12, y - 0.12, y + 0.12, -0.3, DECK_TOP - DECK_THICK, post)


def render_video(path, step, f0, f1):
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end, sc.frame_step = f0, f1, step
    img = sc.render.image_settings
    if "media_type" in img.bl_rna.properties:
        img.media_type = "VIDEO"
    img.file_format = "FFMPEG"
    sc.render.ffmpeg.format = "MPEG4"
    sc.render.ffmpeg.codec = "H264"
    sc.render.ffmpeg.constant_rate_factor = "HIGH"
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    sc.render.filepath = path
    bpy.ops.render.render(animation=True)
    sc.frame_step = 1
    if "media_type" in img.bl_rna.properties:
        img.media_type = "IMAGE"
    img.file_format = "PNG"
    clip = bpy.data.movieclips.load(path)
    secs = clip.frame_duration / clip.fps
    print("[hunt video] %s: %d frames at %.1f fps = %.2f s" % (os.path.basename(path), clip.frame_duration, clip.fps, secs))
    bpy.data.movieclips.remove(clip)
    return secs


MOMENTS = (-0.4, 0.3, 0.85, U_BITE, U_DRAG, U_DRAG + 0.32, U_SPLASH + 0.08, U_IN + 0.3)
MISS_MOMENTS = (U_BITE, U_DRAG, U_DRAG + 0.12, U_DRAG + 0.35, U_DRAG + 0.65, U_BACK, U_BACK + 0.36, U_TURNED + 0.3)


def main():
    global MISS
    MISS = bool(OPT.get("miss"))
    tag = "_miss" if MISS else ""
    if OPT.get("deep"):
        set_depth(DEEP_IN)
        tag = "_deep" + tag
    bpy.ops.wm.open_mainfile(filepath=RIG_BLEND)
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = FPS, 1.0
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.endswith(" hi"):
            o.hide_render = True
    pawn = make_pawn()
    frames, logs = key_hunt(rig, pawn)
    check(rig, frames, logs)
    if not (OPT.get("stills") or OPT.get("video") or OPT.get("save")):
        return
    # no shadows: Workbench draws them as shadow volumes, and the mouth's open edges throw long dark streaks
    L.setup_workbench(1280, 720, "TEXTURE", shadows=False)
    build_scene()
    side = L.look_camera(Vector((0.8, 0.6, 0.6)), (0.85, -0.38, 0.38), lens=35, dist=7.0, name="side")
    game = L.look_camera(Vector((0.4, 0.2, 0.8)), (-0.45, 0.78, 0.44), lens=30, dist=7.5, name="game")
    if OPT.get("stills"):
        os.makedirs(os.path.join(STILLS, "work"), exist_ok=True)
        sc.camera = side
        sc.render.resolution_x, sc.render.resolution_y = 800, 500
        shots = []
        for i, u in enumerate(MISS_MOMENTS if MISS else MOMENTS):
            sc.frame_set(frame_of(u))
            shots.append(L.shoot(os.path.join(STILLS, "work", "croc_hunt%s_%d.png" % (tag, i))))
        L.sheet(shots, 4, os.path.join(STILLS, "croc_hunt%s_sheet.png" % tag))
        sc.camera = game
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        sc.frame_set(frame_of(U_BITE))
        L.shoot(os.path.join(STILLS, "croc_hunt%s_game_aim.png" % tag))
        sc.frame_set(frame_of(U_DRAG + 0.32))
        L.shoot(os.path.join(STILLS, "croc_hunt%s_game_%s.png" % (tag, "back" if MISS else "carry")))
    if OPT.get("video"):
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        sc.camera = side
        render_video(os.path.join(STILLS, "croc_hunt%s.mp4" % tag), 4, 0, frames)
        render_video(os.path.join(STILLS, "croc_hunt%s_slow.mp4" % tag), 1, frame_of(SLOW[0]), frame_of(SLOW[1]))
        sc.camera = game
        render_video(os.path.join(STILLS, "croc_hunt%s_game.mp4" % tag), 4, 0, frames)
    if OPT.get("save") and not MISS and not OPT.get("deep"):
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=HUNT_BLEND, copy=True)


if __name__ == "__main__":
    main()
