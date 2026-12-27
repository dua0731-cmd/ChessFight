"""rm_bake_elephant_clips.py - the elephant's tested motion (rm_motion_elephant.py) baked into Unity clips (R1121, 12-22).

    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python rm_bake_elephant_clips.py

Writes Elephant_anim.fbx: the mesh and the rig as Elephant_rig.fbx has them (its export settings) plus eight takes, all in
place (HuntingElephant walks and turns the body; 12-22 the device changed - the user: "코끼리는 4마리로 줄이고 플레이어를
따라가는 추적을 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야"):
  AN_Elephant_Idle   12 s loop: a breath every 6 s, the weight shifting, the ears fanning (twice and once), the trunk
                     hanging and swaying with its end curled (a sniff at 5 s), the tail swinging
  AN_Elephant_Walk   one stride (STRIDE 2.2 m, PERIOD 1.83 s at 1.2 m/s), a loop: the lateral sequence (LH > LF > RH > RF a
                     quarter apart, duty fore .70 / hind .67), each planted foot sliding back under the body at exactly the
                     walking speed (ElephantMotion samples it by the metres walked / STRIDE, so it stays put on the floor at
                     any pace) and swung forward leaving and meeting the floor at rest; the body bobbing 30 mm twice a
                     stride, rolling, the shoulder blades swinging, the head nodding; alert (ears spread, trunk half up)
  AN_Elephant_Turn   one turning cycle on the spot, a loop: TURN deg to its left a cycle (sampled by the degrees turned /
                     TURN, backwards for the right), each planted foot swept round the middle by exactly that turn, stepped
                     round in the same order; the head straight (it plays both ways)
  AN_Elephant_Graze  6 s loop (12-22, the user: "계속 자연스럽게 움직이다가"): grazing where it stands - the head down, the
                     trunk reaching to the floor ahead and sweeping side to side, its tip curling round a tuft, curled
                     back up to the mouth, chewing, the trunk hanging again; the ears fanning, the tail swinging
  AN_Elephant_WalkTurnL / _WalkTurnR   one stride like the walk, the body going round a curve (KAPPA deg a metre to its
                     left / right: TurnWalk 22 deg/s at WalkV 1.2, the device's most while it walks): each foot planted on
                     the floor where the curve takes it (the metres walked and the degrees turned together, its sole turned
                     with it), swung from lift-off to the next planting leaving and meeting the floor at rest; sampled by
                     the metres walked like the walk, shared with it by how much of the curve it walks (12-22 the walking
                     turn had both clips mixed and its feet slid 0.56 m/s)
  AN_Elephant_Grab   once, from the reach (the device's Lock): the reach (LockT .6: head down 13 deg, forequarters forward),
                     the lift (LiftT 1.1: head up with the catch), held before its eyes (StareT .35, mouth a little open),
                     the unwind (PullT .35), the trumpet (mouth open, trunk up, ears out) and settling (HoldT ends at 4 s)
  AN_Elephant_Miss   once: the same reach; then nobody in the coil: the head up over the big empty loop held out before
                     its eyes, tilted to one side and then the other (a puzzled look), the mouth a little open, the ears
                     sinking, a slow flap as it lets go (EmptyT 2.3)
The trunk round the one caught (or the air) is not in a clip: ElephantMotion fits it to the device's coil each frame
('길 따라 맞추기', rm_motion_elephant.coil_path / fit_path). The legs' IK is baked: the keys are the deform bones' visual
pose (rm_bake_eg_lib). Then both FBX are read back.
"""
import math
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv
sys.argv = _argv[:_argv.index("--")] if "--" in _argv else _argv
import rm_motion_elephant as M               # noqa: E402
sys.argv = _argv
import rm_bake_eg_lib as E                   # noqa: E402
C = E.C

import bpy                                   # noqa: E402
from mathutils import Matrix, Vector         # noqa: E402

FBX_RIG = os.path.join(HERE, "Elephant_rig.fbx")
FBX_OUT = os.path.join(HERE, "Elephant_anim.fbx")
IDLE = 12.0
FEET = ("ik_hand_l", "ik_hand_r", "ik_foot_l", "ik_foot_r")
HANG = [(3.0 * i / 10, 0.0) for i in range(11)]
# the walk and the turn (rm_motion_elephant's research; RoyalMenagerieTimes WalkV, Stride, TurnStand)
WALK = M.PERIOD                              # one stride's seconds at V_WALK
OFFSET = {"ik_foot_l": 0.0, "ik_hand_l": .25, "ik_foot_r": .5, "ik_hand_r": .75}   # footfalls, a quarter apart
TURN = 60.0                                  # degrees to its left a turning cycle
TURN_T = 1.2                                 # its seconds at TurnStand 50 deg/s (the clip is sampled by degrees)
GRAZE = 6.0                                  # the grazing loop's seconds
KAPPA = 22.0 / M.V_WALK                      # deg a metre the walking turn goes round (RoyalMenagerieTimes TurnWalk / WalkV)
# the catch's beats from the reach (RoyalMenagerieTimes LockT, LiftT, StareT, PullT, HoldT, EmptyT)
LOCK, LIFT, STARE, PULL, HOLD, EMPTY = .45, 1.1, .35, .35, 3.4, 2.3   # 12-22: LockT 0.6 -> 0.45 (the coil after them)
TG, TT = LOCK, LOCK + LIFT
TS = TT + STARE
TP = TS + PULL
GRAB = LOCK + HOLD + .4                      # 4.4 s: to the end of the blend out
MISS = LOCK + EMPTY + .4                     # 3.3 s


def wave(t, period, ph=0.0):
    return math.sin(2 * math.pi * t / period + ph)


def loop_bump(t, centre, width, period):
    """A bump at `centre` (width either side) that repeats every `period`: a loop's ends meet."""
    d = (t - centre + period / 2) % period - period / 2
    return M.bump((d + width) / (2 * width))


def root(sk, move, sink, roll=0.0):
    sk.basis["root"] = sk.rest["root"].inverted() @ Matrix.Translation(move + Vector((0, 0, -sink))) @ sk.rest["root"]
    sk.local("hips", y=-roll)
    sk.fk()


def trunk(sk, shape, w_up):
    for i, n in enumerate(M.TRUNK):
        sk.local(n, x=M.lerp(shape[i][0], M.UP_SHAPE[i], w_up), z=shape[i][1] * (1 - w_up))
    sk.fk()


def feet(sk, lifts, ahead=None):
    """The IK targets where they stand at rest, each lifted by its own amount and moved `ahead[n]` m forward (-y)."""
    sk.fk()
    ahead = ahead or {}
    for n in FEET:
        r = sk.rest[n]
        lift = lifts.get(n, 0.0)
        fore = "hand" in n
        pitch = (M.PITCH_FORE if fore else M.PITCH_HIND) * .6 * (lift / (M.LIFT_FORE if fore else M.LIFT_HIND))
        D = Matrix.Translation(r.translation + Vector((0, -ahead.get(n, 0.0), lift))) @ (r @ Matrix.Rotation(math.radians(pitch), 4, "X")).to_3x3().to_4x4()
        sk.basis[n] = sk.frame(n).inverted() @ D
    sk.fk()


def pose_idle(sk, t):
    sk.reset()
    breath = .5 * (1 - math.cos(2 * math.pi * t / 6.0))
    shift = wave(t, IDLE)
    root(sk, Vector((.025 * shift, 0, 0)), .012 * breath, roll=1.2 * shift)
    sk.local("spine_02", x=-.8 * breath)
    sk.local("spine_03", x=.5 * breath)
    sk.fk()
    pitch = 1.5 * wave(t, IDLE, 1.0) + 1.0 * loop_bump(t, 5.4, .9, IDLE)          # a nod down to sniff
    look = 5.0 * wave(t, IDLE, .5)
    sk.local("neck_01", x=pitch * .4, world_yaw=look * .4)
    sk.fk()
    sk.local("head", x=pitch * .6, world_yaw=look * .6)
    sk.fk()
    sniff = loop_bump(t, 5.6, 1.1, IDLE)
    shape = []
    for i in range(11):
        k = i / 10
        x = 3.0 * k + 2.0 * wave(t, 4.0, i * .2) * k - 18.0 * sniff * k * k
        z = 3.0 * wave(t, 6.0, -.3 * i) * (.3 + .7 * k)
        shape.append((x, z))
    trunk(sk, shape, 0.0)
    for s, lag in (("l", 0.0), ("r", .12)):
        fan = loop_bump(t, 2.0 + lag, .35, IDLE) + loop_bump(t, 2.75 + lag, .35, IDLE) + .8 * loop_bump(t, 8.6 + lag, .4, IDLE)
        sk.local("ear_01_" + s, x=-22.0 * fan + 1.5 * wave(t, 4.0, 1.0 if s == "l" else 2.0))
        sk.local("ear_02_" + s, x=-12.0 * fan)
    # the swish: 12 deg a bone at a 1.0 s sway (12-22: 18 deg at 0.7 s whipped the tail's end 10 m/s and snapped it 444 m/s2
    # between two frames in Play, P38)
    swish = loop_bump(t, 9.6, .9, IDLE)
    for i, n in enumerate(M.TAIL):
        sk.local(n, x=(-4.0 * swish if i == 0 else 0.0), z=6.0 * wave(t, 3.0, -.5 * i) + 12.0 * swish * wave(t, 1.0, -.6 * i))
    sk.fk()
    feet(sk, {})
    sk.apply()


def pose_graze(sk, t):
    """Grazing where it stands (a loop of GRAZE s): reach down, sweep, curl round a tuft, up to the mouth, chew."""
    sk.reset()
    t = t % GRAZE
    breath = .5 * (1 - math.cos(2 * math.pi * t / 3.0))
    reach = M.keyed(t, [(0, 0), (.9, 1), (2.6, 1), (3.1, .5), (3.6, 0), (GRAZE, 0)])
    lift = M.keyed(t, [(0, 0), (2.7, 0), (3.5, 1), (4.3, 1), (5.1, 0), (GRAZE, 0)])
    sweep = M.bump((t - .9) / 1.8)
    grip = M.bump((t - 2.35) / .7)
    chew = M.bump((t - 3.5) / 2.2)
    root(sk, Vector((0, -.04 * reach, 0)), .01 * breath + .03 * reach, roll=.8 * math.sin(2 * math.pi * t / GRAZE))
    sk.local("spine_03", x=1.5 * reach)
    sk.fk()
    pitch = 9.0 * reach - 4.0 * lift
    look = 6.0 * math.sin(2 * math.pi * (t - .9) / 1.8) * sweep
    sk.local("neck_01", x=pitch * .4, world_yaw=look * .4)
    sk.fk()
    sk.local("head", x=pitch * .6, world_yaw=look * .6)
    sk.local("jaw", x=5.0 * chew * .5 * (1 - math.cos(2 * math.pi * 2.2 * (t - 3.5))))
    sk.fk()
    shape = []
    for i in range(11):
        k = i / 10
        x = 3.0 * k + reach * (-10.0 * (1 - k) + 8.0 * k) - 22.0 * grip * k ** 3 + lift * (-8.0 * (1 - k) + 52.0 * k * k)
        z = 11.0 * math.sin(2 * math.pi * (t - .9) / 1.8 - .25 * i) * sweep * (.2 + .8 * k)
        shape.append((x, z))
    trunk(sk, shape, 0.0)
    for s_, lag in (("l", 0.0), ("r", .15)):
        fan = loop_bump(t, 1.4 + lag, .35, GRAZE) + loop_bump(t, 4.6 + lag, .4, GRAZE)
        sk.local("ear_01_" + s_, x=-18.0 * fan + 1.5 * wave(t, 3.0, 1.0 if s_ == "l" else 2.0))
        sk.local("ear_02_" + s_, x=-10.0 * fan)
    for i, n in enumerate(M.TAIL):
        sk.local(n, x=0.0, z=7.0 * wave(t, 3.0, -.5 * i))
    sk.fk()
    feet(sk, {})
    sk.apply()


def cycle_foot(n, ph, sweep):
    """A foot in a cycle at phase `ph` (0..1): its offset along the sweep (+ ahead, `sweep` the stance's whole travel)
    and its lift 0..1 and swing share (None planted). The stance slides it back evenly (the body's own motion); the
    swing is a Hermite curve that leaves and meets the floor at the stance's speed, so its floor speed is 0 at both."""
    d = M.DUTY[n]
    f = (ph - OFFSET[n]) % 1.0
    if f < d:
        return sweep * (.5 - f / d), 0.0, None
    u = (f - d) / (1 - d)
    m = -sweep * (1 - d) / d
    h00, h10, h01, h11 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u, -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
    return -sweep * .5 * h00 + m * h10 + sweep * .5 * h01 + m * h11, M.bump(u), u


def place_feet(sk, offsets):
    """Each IK target at rest moved `ahead` m forward (-y), turned `yaw` deg about the middle (+ left), lifted, its sole
    pitched in the swing."""
    sk.fk()
    for n, (ahead, yaw, lift, u) in offsets.items():
        r = sk.rest[n]
        fore = "hand" in n
        pitch = (M.PITCH_FORE if fore else M.PITCH_HIND) * (math.sin(math.pi * u) if u is not None else 0.0)
        spot = M.rot_z(yaw) @ (r.translation + Vector((0, -ahead, 0)))
        spot.z = r.translation.z + (M.LIFT_FORE if fore else M.LIFT_HIND) * lift
        D = Matrix.Translation(spot) @ (M.rot_z(yaw) @ r @ Matrix.Rotation(math.radians(pitch), 4, "X")).to_3x3().to_4x4()
        sk.basis[n] = sk.frame(n).inverted() @ D
    sk.fk()


# how far the walk's, the walking turn's and the turn's trunk is raised toward the trumpet's (0 hangs as at rest): low, so
# standing <-> walking or turning leaves the trunk where it was (12-22 Play: 0.4 / 0.3 against the idle's 0, its tip
# jumped 15 - 19 m/s as an elephant stopped to turn back); the raised trunk after someone is Unity's alert layer
W_UP = .1
# how low the body goes (m) walking, turning on the spot and in the walking turn: low enough that every leg reaches its
# foot with some bend left (12-22: at 0.10 / 0.06 / 0.10 the legs reached 99.6 % / 101 % / 104.6 % of their length - a
# straight leg short of its foot by up to 6.5 cm in the walking turn: the planted foot dragged 0.8 m/s and the elbow
# snapped 0.9 -> 5.4 m/s in a frame as the foot came back within reach, the P38 kick in Play. At 0.13 / 0.15 / 0.22 the
# most is 98 % / 97 % / 98 %, no gap, planted feet still, the sharpest elbow or knee 116 / 130 / 84 m/s2 a 1/50 s)
WALK_CROUCH, TURN_CROUCH, WALKTURN_CROUCH = .13, .15, .22


def moving_body(sk, ph, lifts, aheads, crouch, alert, w_up, nod=2.0, sway=5.0):
    """The walk's and the turn's body (rm_motion_elephant Poser.body / head / trunk / ears_tail), periodic in `ph`."""
    fore = lifts["ik_hand_l"] + lifts["ik_hand_r"]
    sink = crouch + M.BOB * .5 * (1 - math.cos(2 * math.pi * fore))
    roll = 1.5 * (lifts["ik_hand_l"] + .6 * lifts["ik_foot_l"] - lifts["ik_hand_r"] - .6 * lifts["ik_foot_r"])
    root(sk, Vector((0, 0, 0)), sink, roll=roll)
    for s in ("l", "r"):
        sk.local("shoulder_" + s, x=-M.SCAPULA * max(-1.0, min(1.0, aheads["ik_hand_" + s] / .75)))
    sk.fk()
    pitch = -3.0 * alert + nod * math.sin(4 * math.pi * ph + math.pi)
    sk.local("neck_01", x=pitch * .4)
    sk.fk()
    sk.local("head", x=pitch * .6)
    sk.fk()
    shape = []
    for i in range(11):
        k = i / 10
        shape.append((3.0 * k + 1.5 * math.sin(2 * math.pi * ph + i * .2) * k, (sway + 2.0) * math.sin(2 * math.pi * ph - .3 * i) * (.3 + .7 * k)))
    trunk(sk, shape, w_up)
    for s in ("l", "r"):
        jig = 2.5 * math.sin(2 * math.pi * ph * 2 + (0 if s == "l" else math.pi))
        sk.local("ear_01_" + s, x=M.EAR_ALERT * alert + jig)
        sk.local("ear_02_" + s, x=-14.0 * alert + jig)
    for i, n in enumerate(M.TAIL):
        sk.local(n, x=-4.0 if i == 0 else 0.0, z=6.0 * math.sin(2 * math.pi * ph - .5 * i))
    sk.fk()


def pose_walk(sk, t):
    """One stride in place, phase t / WALK: what the device's metres walked / STRIDE sample."""
    sk.reset()
    ph = t / WALK
    feet_at = {n: cycle_foot(n, ph, M.STRIDE * M.DUTY[n]) for n in FEET}
    lifts = {n: feet_at[n][1] for n in FEET}
    aheads = {n: feet_at[n][0] for n in FEET}
    moving_body(sk, ph, lifts, aheads, WALK_CROUCH, 1.0, W_UP)
    place_feet(sk, {n: (feet_at[n][0], 0.0, feet_at[n][1], feet_at[n][2]) for n in FEET})
    sk.apply()


def curve_planted(r, sigma, kappa):
    """A foot planted at rest spot `r` (xy) when the body is in the middle of its stance, seen from the body `sigma` m of
    walking later along a curve of `kappa` rad a metre to its left: the floor point in the body's own frame."""
    a = kappa * sigma
    if abs(kappa) < 1e-9:
        x, y = 0.0, -sigma
    else:
        x, y = (1 - math.cos(a)) / kappa, -math.sin(a) / kappa
    dx, dy = r.x - x, r.y - y
    c, s = math.cos(-a), math.sin(-a)
    return Vector((c * dx - s * dy, s * dx + c * dy)), -math.degrees(a)


def pose_walkturn(sk, t, side):
    """One stride of the walking turn in place, phase t / WALK (sampled by the metres walked, like the walk)."""
    sk.reset()
    ph = t / WALK
    kappa = side * math.radians(KAPPA)
    spots, lifts, aheads = {}, {}, {}
    for n in FEET:
        d = M.DUTY[n]
        S, L = M.STRIDE * d, M.STRIDE * (1 - d)
        r = sk.rest[n].translation
        f = (ph - OFFSET[n]) % 1.0
        if f < d:
            p, yaw = curve_planted(r, S * (f / d - .5), kappa)
            spots[n] = (p, yaw, 0.0, None)
        else:
            u = (f - d) / (1 - d)
            p0, y0 = curve_planted(r, S * .5, kappa)
            p1, y1 = curve_planted(r, -S * .5, kappa)
            e = 1e-4
            m0 = (curve_planted(r, S * .5 + e, kappa)[0] - curve_planted(r, S * .5 - e, kappa)[0]) * (L / (2 * e))
            m1 = (curve_planted(r, -S * .5 + e, kappa)[0] - curve_planted(r, -S * .5 - e, kappa)[0]) * (L / (2 * e))
            h00, h10, h01, h11 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u, -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
            p = p0 * h00 + m0 * h10 + p1 * h01 + m1 * h11
            spots[n] = (p, M.lerp(y0, y1, M.smooth(u)), M.bump(u), u)
        lifts[n] = spots[n][2]
        aheads[n] = -(spots[n][0].y - r.y)
    moving_body(sk, ph, lifts, aheads, WALKTURN_CROUCH, 1.0, W_UP)
    sk.fk()
    for n, (p, yaw, lift, u) in spots.items():
        r = sk.rest[n]
        fore = "hand" in n
        pitch = (M.PITCH_FORE if fore else M.PITCH_HIND) * (math.sin(math.pi * u) if u is not None else 0.0)
        spot = Vector((p.x, p.y, r.translation.z + (M.LIFT_FORE if fore else M.LIFT_HIND) * lift))
        D = Matrix.Translation(spot) @ (M.rot_z(yaw) @ r @ Matrix.Rotation(math.radians(pitch), 4, "X")).to_3x3().to_4x4()
        sk.basis[n] = sk.frame(n).inverted() @ D
    sk.fk()
    sk.apply()


def pose_turn(sk, t):
    """One turning cycle in place, phase t / TURN_T: each planted foot swept round the middle by the turn (TURN deg to the
    left a cycle), stepped round in the walk's order; the device samples it by its degrees turned / TURN."""
    sk.reset()
    ph = t / TURN_T
    feet_at = {n: cycle_foot(n, ph, TURN * M.DUTY[n]) for n in FEET}
    lifts = {n: feet_at[n][1] for n in FEET}
    moving_body(sk, ph, lifts, {n: 0.0 for n in FEET}, TURN_CROUCH, .6, W_UP, nod=1.0, sway=2.0)
    # the turn sweeps a planted foot clockwise round the middle as the body turns left: its yaw falls with the stance
    place_feet(sk, {n: (0.0, feet_at[n][0], feet_at[n][1], feet_at[n][2]) for n in FEET})
    sk.apply()


def pose_catch(sk, t, miss=False):
    """From the reach: the grab and what follows (the trunk itself is fitted in Unity)."""
    sk.reset()
    sm = M.smooth
    lunge = sm(t / .45) * (1 - sm((t - TG) / .45))
    root(sk, Vector((0, -.12 * lunge, 0)), .05 + .05 * lunge)
    sk.local("spine_03", x=3.0 * sm(t / .4) * (1 - sm((t - TT) / .4)))
    sk.fk()
    if not miss:
        pitch = M.keyed(t, [(0, -3), (TG - .25, 13), (TG + .1, 12), (TT, -5), (TS, -6), (TS + .2, 5), (TP + .15, -8),
                            (TP + .5, -14), (TP + 1.0, -12), (LOCK + HOLD, -2), (GRAB, -2)])
        tilt, gape = 0.0, 0.0
        # the trunk up over 0.55 s (12-22: over 0.3 s its tip swung up 16 m/s - a jump in the frame check, P38)
        trumpet = sm((t - (TP + .15)) / .55) * (1 - sm((t - (TP + 1.2)) / .5))
        jaw = 15.0 * trumpet + 4.0 * M.bump((t - TT) / (TS - TT))
        alert = 1 - sm((t - TT) / .5)
        flap = M.bump((t - TS) / 1.2)
        ear1 = M.EAR_ALERT * alert - 26.0 * flap - 24.0 * trumpet
        ear2 = -14.0 * alert - 14.0 * M.bump((t - TS - .12) / 1.2) - 10.0 * trumpet
        excite = sm(t / .4) * (1 - sm((t - (TP + .8)) / .8))
    else:
        # the head up over the big empty loop held out before its eyes (Unity winds it: ElephantMotion EmptyR / EmptyWrap),
        # tilted to one side, then the other (a puzzled look), the mouth a little open: a blank look; the ears sinking; a
        # slow flap as it lets go
        end = LOCK + EMPTY
        pitch = M.keyed(t, [(0, -3), (TG - .25, 13), (TG + .05, 12), (TG + .5, 6), (TG + 1.4, 7), (TG + 1.7, 5), (end - .3, 2), (end, 0), (MISS, 0)])
        tilt = M.keyed(t, [(0, 0), (TG + .4, 0), (TG + .75, 20), (TG + 1.1, 20), (TG + 1.4, -13), (TG + 1.75, -13), (end - .1, 0), (MISS, 0)])
        gape = 4.0 * M.bump((t - (TG + .25)) / 1.4)
        trumpet = 0.0
        jaw = gape
        droop = sm((t - (TG + .1)) / .5) * (1 - sm((t - (end - .5)) / .5))
        flap = .8 * M.bump((t - (end - .7)) / .6)
        ear1 = M.EAR_ALERT * (1 - sm((t - TG) / .5)) + 14.0 * droop - 26.0 * flap
        ear2 = -14.0 * (1 - sm((t - TG) / .5)) + 8.0 * droop - 10.0 * flap
        excite = sm(t / .4) * (1 - sm((t - TG) / .6))
    sk.local("neck_01", x=pitch * .4)
    sk.fk()
    sk.local("head", x=pitch * .6, y=tilt)
    sk.local("jaw", x=jaw)
    sk.fk()
    trunk(sk, HANG, trumpet)
    for s in ("l", "r"):
        sk.local("ear_01_" + s, x=ear1)
        sk.local("ear_02_" + s, x=ear2)
    for i, n in enumerate(M.TAIL):
        sk.local(n, x=(-14.0 if i == 0 else -3.0) * excite, z=(6.0 + 6.0 * excite) * math.sin(2 * math.pi * 1.2 * t - .5 * i))
    sk.fk()
    feet(sk, {})
    sk.apply()


def ik_gap(rig):
    """The most a leg's IK chain end stands off its target (m, armature space): the steps stay within the legs' reach."""
    bpy.context.view_layer.update()
    worst = 0.0
    for pb in rig.pose.bones:
        for c in pb.constraints:
            if c.type == "IK" and c.subtarget:
                worst = max(worst, (pb.tail - rig.pose.bones[c.subtarget].head).length)
    return worst


def main():
    rig, low = E.open_rig(os.path.join(HERE, "rm_anim_elephant.blend"), "Elephant")
    sk = M.Skel(rig)
    names = E.deform_bones(rig)
    plan = [("AN_Elephant_Idle", IDLE, True, pose_idle), ("AN_Elephant_Graze", GRAZE, True, pose_graze),
            ("AN_Elephant_Walk", WALK, True, pose_walk),
            ("AN_Elephant_Turn", TURN_T, True, pose_turn),
            ("AN_Elephant_WalkTurnL", WALK, True, lambda sk, t: pose_walkturn(sk, t, 1.0)),
            ("AN_Elephant_WalkTurnR", WALK, True, lambda sk, t: pose_walkturn(sk, t, -1.0)),
            ("AN_Elephant_Grab", GRAB, False, pose_catch),
            ("AN_Elephant_Miss", MISS, False, lambda sk, t: pose_catch(sk, t, miss=True))]
    got = {}
    for name, length, loop, fn in plan:
        frames = C.frames_for(length)
        span = length if loop else (frames[-1] / C.FPS)
        gaps = [0.0]

        def pose(f, fn=fn, frames=frames, span=span, gaps=gaps):
            fn(sk, span * f / frames[-1])
            gaps[0] = max(gaps[0], ik_gap(rig))
        got[name] = (frames, loop, E.collect(rig, names, pose, frames))
        E.log("%s: %d frames posed, a leg's IK end off its target at most %.4f m" % (name, len(frames), gaps[0]))
    slide_check(sk)
    E.mute_constraints(rig)
    clips = [{"name": name, "frames": frames, "loop": loop, "bones": names, "basis": (lambda f, p=poses: p[f])}
             for name, (frames, loop, poses) in got.items()]
    C.bake(rig, clips)
    E.export_like_rig(rig, low, FBX_OUT)
    C.verify(FBX_RIG, FBX_OUT, clips, root="root")


def slide_check(sk):
    """The IK targets' floor speed with the body carried on (walk: V_WALK forward; turn: TURN / TURN_T deg/s left) while
    planted: 0 by construction - logged as a check of the plan (the legs' own reach is ik_gap's)."""
    worst = {"walk": 0.0, "turn": 0.0, "walkturn": 0.0}
    dt = 1.0 / 240
    for kind, length, fn in (("walk", WALK, pose_walk), ("turn", TURN_T, pose_turn), ("walkturn", WALK, lambda sk, t: pose_walkturn(sk, t, 1.0))):
        prev = None
        t = 0.0
        while t <= length:
            fn(sk, t)
            pts = {}
            for n in FEET:
                p = sk.M[n].translation.copy()
                # carried by the body: forward (-y) by the walk, turned left about the middle by the turn
                if kind == "walk":
                    p = p + Vector((0, -M.V_WALK * t, 0))
                elif kind == "walkturn":
                    # carried round the curve: the body KAPPA deg a metre to its left after V_WALK * t m
                    k = math.radians(KAPPA)
                    s = M.V_WALK * t
                    q = M.rot_z(math.degrees(k * s)) @ p
                    p = q + Vector(((1 - math.cos(k * s)) / k, -math.sin(k * s) / k, 0))
                else:
                    p = M.rot_z(TURN * t / TURN_T) @ p
                pts[n] = p
            if prev:
                for n in FEET:
                    if pts[n].z < sk.rest[n].translation.z + .005 and prev[n].z < sk.rest[n].translation.z + .005:
                        v = (pts[n] - prev[n]).xy.length / dt          # over the floor (the lift is not a slide)
                        worst[kind] = max(worst[kind], v)
            prev = pts
            t += dt
    E.log("a planted IK target's floor speed at most: walk %.4f m/s, turn %.4f m/s, walking turn %.4f m/s" % (worst["walk"], worst["turn"], worst["walkturn"]))


main()
