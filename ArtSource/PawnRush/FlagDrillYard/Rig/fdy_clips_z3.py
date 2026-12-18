"""fdy_clips_z3.py - Z3 band stand / terrace people: guard (also Z2 row guards), officer, seated, drummer (also in Z1), trumpeter.

Split out of fdy_rig.py (R1080, 12-13) so each zone's session edits its own clips; fdy_rig.py keeps the
skeleton, weights, export and CLIP_SETS. See fdy_rig.py's docstring for how a pose is written.

R1080 12-13 (the user: "애니메이션 부터 다 극 사실 적으로 해"): every Z3 clip is written as a function of time and
sampled at every frame (30 a second), so the curves are the motion's own - a breath that fills in 1.6 s and empties in
2.4 s, a drum stroke that falls faster and faster onto the skin and rebounds, a head snapping to eyes right with a
hair of overshoot - instead of a few keys eased in and out by Blender. Arms that must reach a place (the fist where the
sabre is) are solved by a two-bone reach (_arm) from the model's own joints (Models/Z3/<asset>/<asset>.json "rig" over
fdy_rig.JOINTS), never by guessed angles: the old guessed salute swung the forearm through the chest. Nothing here
stretches a bone; the rig's weights decide how the skin follows. These are one-piece meshes with the arms modelled
against the body (core v2 check, 12-13): the clips keep each hand near where it is modelled - the guard honours with a
brace and eyes right instead of a hand salute, the officer raises the sabre by the wrist.
"""
import json
import math
import os

from mathutils import Quaternion, Vector

from fdy_clip_util import BREATHE, _loop, _once, _with  # noqa: F401

FPS = 30
MODELS = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Models', 'Z3'))
TAU = 2.0 * math.pi


# ---------------------------------------------------------------- time helpers

def _sample(seconds, pose_at, loop):
    """A clip keyed at every frame from pose_at(t). A loop's last key is its first, so it wraps without a seam."""
    n = max(1, round(seconds * FPS))
    keys = [(i / FPS, pose_at(i / FPS)) for i in range(n)]
    keys.append((n / FPS, pose_at(0.0) if loop else pose_at(seconds)))
    return {'seconds': n / FPS, 'loop': loop, 'keys': keys}


def _smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3.0 - 2.0 * u)


def _smoother(u):
    u = min(1.0, max(0.0, u))
    return u * u * u * (u * (u * 6.0 - 15.0) + 10.0)


def _breath(t, period=4.0, inhale=0.4):
    """0 (empty) .. 1 (full): in over `inhale` of the period, out over the rest - a slower, longer outbreath."""
    p = (t / period) % 1.0
    if p < inhale:
        return _smooth(p / inhale)
    return 1.0 - _smooth((p - inhale) / (1.0 - inhale))


def _wave(t, period, phase=0.0):
    return math.sin(TAU * t / period + phase)


def _add(*poses):
    """Poses summed bone by bone (small angles: the sum is the composition near enough); root_loc too."""
    out = {}
    for p in poses:
        for k, v in p.items():
            if k in out:
                out[k] = [a + b for a, b in zip(out[k], v)]
            else:
                out[k] = list(v)
    return out


def _lerp_pose(a, b, u):
    keys = set(a) | set(b)
    return {k: [x + (y - x) * u for x, y in zip(a.get(k, [0, 0, 0]), b.get(k, [0, 0, 0]))] for k in keys}


# ---------------------------------------------------------------- reach (two-bone) from the model's own joints

_JOINTS = {}


def _joints(asset):
    """The rig's joints of a Z3 model as fractions of its height, from the centre on the floor - exactly what fdy_rig
    builds the armature from (its JOINTS with the model's "rig" joints over them, the right side mirrored)."""
    if asset not in _JOINTS:
        import fdy_rig                                   # late: fdy_rig imports this module
        with open(os.path.join(MODELS, asset, asset + '.json'), encoding='utf-8') as f:
            cfg = json.load(f).get('rig', {})
        _JOINTS[asset] = fdy_rig.joints_for(1.0, cfg)
    return _JOINTS[asset]


def _deg(q):
    e = q.to_euler('XYZ')
    return [math.degrees(e.x), math.degrees(e.y), math.degrees(e.z)]


def _swing(a, b):
    return a.rotation_difference(b)


def _arm(J, side, wrist, pole, hand_dir=None, shrug=0.0):
    """The pose that puts the wrist of arm `side` ('.L'/'.R') at `wrist` (fractions, the chest at rest), the elbow
    bending toward `pole`, the hand (wrist to fingertip) along `hand_dir` (or the forearm's line), the shoulder girdle
    raised `shrug` degrees. Returns {shoulder, upper_arm, forearm, hand} eulers as fdy_rig reads them."""
    C, S, E, W, T = (J[k + side] for k in ('clavicle', 'shoulder', 'elbow', 'wrist', 'hand_tip'))
    wrist = Vector(wrist)
    out_dir = 1.0 if side == '.L' else -1.0
    Ds = Quaternion((0.0, 1.0, 0.0), math.radians(-shrug * out_dir))       # raises the shoulder end of the clavicle
    S2 = C + Ds @ (S - C)
    a, b = (E - S).length, (W - E).length
    v = wrist - S2
    d = min(max(v.length, abs(a - b) + 1e-4), a + b - 1e-4)
    n = v.normalized()
    p = Vector(pole)
    m = (p - n * p.dot(n))
    m = m.normalized() if m.length > 1e-6 else Vector((out_dir, 0, -1)).normalized()
    ca = (a * a + d * d - b * b) / (2 * a * d)
    E2 = S2 + (n * ca + m * math.sqrt(max(0.0, 1 - ca * ca))) * a
    W2 = S2 + n * d
    Du = _swing(Ds @ (E - S), E2 - S2) @ Ds
    Df = _swing(Du @ (W - E), W2 - E2) @ Du
    h = Vector(hand_dir) if hand_dir is not None else (W2 - E2)
    Dh = _swing(Df @ (T - W), h) @ Df
    return {'shoulder' + side: _deg(Ds), 'upper_arm' + side: _deg(Ds.inverted() @ Du),
            'forearm' + side: _deg(Du.inverted() @ Df), 'hand' + side: _deg(Df.inverted() @ Dh)}


def _bezier(p0, p1, p2, u):
    p0, p1, p2 = Vector(p0), Vector(p1), Vector(p2)
    return p0 * (1 - u) ** 2 + p1 * 2 * u * (1 - u) + p2 * u * u


# ---------------------------------------------------------------- standing still for real

def _stand(t, sway=1.0, breath_deg=1.1, seed=0.0):
    """A person standing still: the breath (chest and the top of the spine lift, the shoulders rise a hair, the head
    keeps level), and the slow sway of a body balanced over its ankles - the whole figure leans a few tenths of a degree
    about the feet (the root, on the floor), the head counters half of it. Periods divide 12 s."""
    b = _breath(t)
    rx = sway * (0.30 * _wave(t, 6.0, seed) + 0.12 * _wave(t, 4.0, 1.0 + seed))      # front-back (x lean)
    ry = sway * (0.22 * _wave(t, 12.0, 0.5 + seed) + 0.08 * _wave(t, 3.0, 2.0 + seed))  # side to side
    return {'root': [rx, ry, 0.0],
            'spine': [-0.35 * breath_deg * b, 0, 0],
            'chest': [-breath_deg * b, 0, 0],
            'shoulder.L': [0, -0.7 * b, 0], 'shoulder.R': [0, 0.7 * b, 0],
            'neck': [0.4 * breath_deg * b - 0.3 * rx, -0.3 * ry, 0],
            'head': [0.6 * breath_deg * b - 0.2 * rx, -0.2 * ry, 0.6 * sway * _wave(t, 12.0, 2.0 + seed)]}


# ---------------------------------------------------------------- the royal guard (Z3_A01; Z2's row guards)

def guard_clips(info):
    """The royal guard (Z3 rows at the arches, Z2 row guards). Z2's middle guards step aside 1.3 m and back 0.8 m in
    0.4 s and step back in 0.4 s (FlagDrillYardTimes.GuardStep, RowGuard.Local): the object moves; these clips are the
    step itself, in place. 'present' is the honour while the colours pass.

    R1080 12-13: attention is alive (breath, ankle sway, the head steady). The side step shifts the weight first, the
    lead foot lifts and goes out, lands, the other closes to it.

    R1080 12-17 (the user's Tripo A-pose remake, arms clear of the jacket; the user picked the guard for the hand
    salute): the arms are laid by the sides by a two-bone solve (fdy_clip_util.hang_ik - the model stands with them 35
    degrees out), and 'present' is the hand salute: the brace and eyes right as before, while the right hand goes the
    long way up - out to the side and up, the elbow level with the shoulder - to the front of the bearskin's rim by the
    right eye, held while the colours pass, and cut down the short way to the seam."""
    from fdy_clip_util import hang_ik
    J = _joints('Z3_A01_royal_guard')
    H = info.H
    EYES = -28.0                                                    # eyes right: the head's turn (z; + is to its left)
    # R1080 12-17 (the user: "애니메이션 동작을 좀 더 사실적으로"): at attention the arms hang straight, the fists by the
    # trouser seams (8 degrees out just clears the jacket's skirt), and the guard stands very still (sway halved)
    hang = {'arm.L': hang_ik(info, '.L', out=8.5, fwd=0.03, bend=6.0), 'arm.R': hang_ik(info, '.R', out=8.5, fwd=0.03, bend=6.0)}
    seam = {'arm.L': hang_ik(info, '.L', out=8.0, fwd=0.02, bend=4.0),
            'arm.R': hang_ik(info, '.R', out=8.0, fwd=0.02, bend=4.0)}
    SALUTE = Vector((-0.128, -0.118, 0.602)) * H                     # the right wrist at the salute: the fingers at the
    #                                                                 bearskin's rim over the right eye (fractions of H)
    WIDE = Vector((-0.300, -0.030, 0.500)) * H                       # the way up passes out to the side
    SALUTE_POLE = [-1.0, 0.25, 0.15]

    def arms(p, which):
        p = dict(p)
        p['ik'] = {k: dict(v) for k, v in which.items()}
        return p

    def salute_r(u, up=True):
        """The right arm from the seam (u 0) to the salute (u 1): up the long way (out and up), down the short way."""
        a = Vector(seam['arm.R']['at'])
        ctrl = WIDE if up else (a + SALUTE) * 0.5 + Vector((-0.02, -0.04, 0.0)) * H
        w = _bezier(a, ctrl, SALUTE, min(1.0, u))
        if u > 1.0:                                             # the snap's overshoot: a hair up and in past the rim
            w = w + Vector((0.006, -0.004, 0.010)) * H * (u - 1.0) / 0.06
        pole = [x + (y - x) * min(1.0, u) for x, y in zip(seam['arm.R']['pole'], SALUTE_POLE)]
        return {'at': list(w), 'pole': pole}

    def attention(t):
        return arms(_stand(t, sway=0.5, breath_deg=0.8, seed=0.0), hang)

    def braced(k, eyes):
        """The honour on top of attention: k 0..1 how braced (chest up and out, chin in, the arms pressed to the
        seams), eyes 0..1 how far the head has turned to the right - the neck a third, the head two thirds."""
        return {'spine': [-0.8 * k, 0, 0], 'chest': [-1.8 * k, 0, 0],
                'neck': [0.9 * k, 0, EYES * eyes / 3.0], 'head': [0.9 * k, 0, EYES * eyes * 2.0 / 3.0],
                'shoulder.L': [0, 0.8 * k, 0], 'shoulder.R': [0, -0.8 * k, 0],
                'upper_arm.L': [0, 0.6 * k, 0], 'upper_arm.R': [0, -0.6 * k, 0]}

    def up(t):
        k = _smoother(min(1.0, t / 0.16))                           # the brace: one sharp beat
        u = min(1.0, max(0.0, (t - 0.06) / 0.22))
        eyes = 1.0 - (1.0 - u) ** 3                                 # the head snaps round, slowing in
        eyes += 0.06 * math.sin(math.pi * min(1.0, max(0.0, (t - 0.26) / 0.14)))   # a hair past, back
        # the hand up the long way, quick out of the seam and slowing into the rim (0.30 s), a hair past it, settled
        v = min(1.0, max(0.0, (t - 0.02) / 0.30))
        s = 1.0 - (1.0 - v) ** 3
        s += 0.06 * math.sin(math.pi * min(1.0, max(0.0, (t - 0.30) / 0.10)))
        p = arms(_add(_stand(t, sway=0.3, breath_deg=0.6), braced(k, eyes)), seam)
        p['ik']['arm.L'] = {kk: [x + (y - x) * k for x, y in zip(hang['arm.L'][kk], seam['arm.L'][kk])]
                            for kk in ('at', 'pole')}
        p['ik']['arm.R'] = salute_r(s)
        return p

    def hold(t):
        # held still and braced; the eyes follow the colours a little (a slow drift right and back, one per loop)
        drift = 0.08 * (1.0 - math.cos(2.0 * math.pi * t / 3.0)) / 2.0
        p = arms(_add(_stand(t, sway=0.25, breath_deg=0.5), braced(1.0, 1.0 + drift)), seam)
        p['ik']['arm.R'] = salute_r(1.0)
        return p

    def down(t):
        u = min(1.0, t / 0.22)
        eyes = 1.0 - (u * u * (3.0 - 2.0 * u))                      # front again, cut away
        k = 1.0 - _smoother(min(1.0, max(0.0, (t - 0.12) / 0.28)))   # the brace eases after the head is front
        p = arms(_add(_stand(t, sway=0.3, breath_deg=0.8), braced(k, eyes)), seam)
        p['ik']['arm.R'] = salute_r(1.0 - _smoother(min(1.0, t / 0.24)), up=False)   # cut down the short way
        p['ik']['arm.L'] = {kk: [x + (y - x) * (1.0 - k) for x, y in zip(seam['arm.L'][kk], hang['arm.L'][kk])]
                            for kk in ('at', 'pole')}
        if t >= 0.24:                                                 # and the right relaxes from the seam as the left
            p['ik']['arm.R'] = {kk: [x + (y - x) * (1.0 - k) for x, y in zip(seam['arm.R'][kk], hang['arm.R'][kk])]
                                for kk in ('at', 'pole')}
        return p

    def step(side):
        """side +1: toward its own left (lead .L); -1 toward its right (lead .R)."""
        lead, trail = ('.L', '.R') if side > 0 else ('.R', '.L')

        def at(t):
            u = t / 0.4
            shift = math.sin(math.pi * min(1.0, u / 0.35)) if u < 0.35 else 0.0       # weight onto the trail foot
            lift = math.sin(math.pi * min(1.0, max(0.0, (u - 0.08) / 0.42)))         # lead foot up and out
            close = math.sin(math.pi * min(1.0, max(0.0, (u - 0.46) / 0.40)))        # trail foot up and in
            land = math.exp(-((u - 0.52) / 0.07) ** 2) + 0.7 * math.exp(-((u - 0.88) / 0.06) ** 2)
            abd = -side * 10.0                                                       # ry that takes a leg out to `side`
            p = {'hips': [0, -side * 3.0 * shift + side * 2.0 * close, 0],
                 'spine': [0, side * 2.0 * shift, 0],
                 'chest': [1.0 * land, side * 1.5 * lift - side * 1.0 * close, 0],
                 'head': [-0.8 * land, -side * 1.5 * lift, 0],
                 'thigh' + lead: [-14 * lift, abd * lift, 0], 'shin' + lead: [26 * lift, 0, 0], 'foot' + lead: [-12 * lift, 0, 0],
                 'thigh' + trail: [-10 * close, -abd * 0.4 * close, 0], 'shin' + trail: [20 * close, 0, 0],
                 'foot' + trail: [-10 * close, 0, 0]}
            q = arms(_add(_stand(t, sway=0.2), p), hang)
            for arm in ('arm.L', 'arm.R'):                          # the arms swing a hair against the step
                q['ik'][arm]['at'] = [q['ik'][arm]['at'][0] - side * 0.012 * H * lift] + q['ik'][arm]['at'][1:]
            return q
        return at

    clips = {
        'attention_idle': _sample(12.0, attention, True),
        'step_aside_left': _sample(0.4, step(1), False),           # toward its own left (Z2: the east guard, side +1)
        'step_aside_right': _sample(0.4, step(-1), False),         # toward its own right (the west guard, side -1)
        'present_up': _sample(0.4, up, False),
        'present_hold': _sample(3.0, hold, True),
        'present_down': _sample(0.4, down, False),
    }
    march = _guard_march(J)
    if march:
        clips['march'] = march
    return clips


GUARD_H = 2.301          # Z3_A01's height (m): the gait works in metres
ESCORT_PACE = 1.8        # FlagDrillYardTimes.ColourPace: the colour party's escorts (Z2) march south with the bearer
ESCORT_CYCLE = 0.6       # two steps, as the bearer's (fdy_clips_z2.BEARER_CYCLE): the escorts keep step with it


def _guard_march(J):
    """The escorts' march (Z2's request 12-13: they were standing still while C# carried them at 1.8 m/s). Z2's
    gait_cycle plants each foot where it strikes while the object carries the body past it (no foot slides), heel strike
    to toe-off, the hips riding the stance legs; in step with the colour bearer (0.6 s, left heel at 0). The arms swing
    straight from the shoulder against the legs, a little behind them (12-17: 40 forward, 25 back)."""
    try:
        from fdy_clips_z2 import gait_cycle, _frames_loop, _m
    except ImportError:
        return None
    Jm = {k: v * GUARD_H for k, v in J.items()}
    _ua = J['elbow.L'] - J['shoulder.L']
    DOWN = math.degrees(math.atan2(_ua.x, -_ua.z))                 # the rest upper arm's angle out from straight down

    def arms(t, D, body, root):
        _, Q, _ = _m()
        ph = TAU * (t / ESCORT_CYCLE - 0.04)                      # the arms a little behind the legs
        for side, sign in (('.L', 1.0), ('.R', -1.0)):
            # R1080 12-17 ("좀 더 사실적으로"): the Guards' swing - the arm straight from the shoulder, forward to the belt
            # (40 degrees), back 25; the forward fist passes a little in front of the body
            c = math.cos(ph)                                      # + : the left arm back (the left heel strikes)
            ang = c * (32.5 - 7.5 * c)                            # 25 back at c 1, 40 forward at c -1, smooth between
            back = sign * ang
            fwd = max(0.0, -c)
            # the A-pose model's arms rest DOWN degrees out from the sides: laid to 10 out, closer in as they come forward
            ua = D['chest'] @ Q((1, 0, 0), math.radians(back)) @ Q((0, 1, 0), math.radians((DOWN - 10.0 + 5.0 * fwd) * sign))
            D['upper_arm' + side] = ua
            D['forearm' + side] = ua @ Q((1, 0, 0), math.radians(-4.0 - 4.0 * fwd))
            D['hand' + side] = D['forearm' + side]

    frames, rep = gait_cycle(Jm, ESCORT_PACE, ESCORT_CYCLE, duty=0.48, heel=8.0, toe=20.0, lift=0.07, sway=0.01,
                             yaw=2.5, roll=2.0, lean=-1.0, knee_slack=0.99, arms=arms, heel_back=0.15)
    print('fdy_clips_z3 march:', rep)
    return _frames_loop(frames, ESCORT_CYCLE)


# ---------------------------------------------------------------- the sabre officer (Z3_A02)

# Where the officer's fists go (fractions of its height, the right hand; the left mirrors): level = the sabre crossed
# at the arch, the arm out in front; raised = the sabre up for the arch of honour, the fist above the eyes in front.
# The fists are modelled fused to the chest (one-piece TRELLIS mesh): any reach away shows the unmodelled chest under
# them, so the sabre is carried as drill carries it - the hilt kept by the body, the blade raised by the wrist. Level =
# the fist where it is modelled, raised = 4.5 cm up and 2 cm out (the right fist; the left mirrored; fractions of H).
OFFICER_LEVEL_W = (-0.150, -0.100, 0.500)
OFFICER_RAISED_W = (-0.152, -0.112, 0.524)


def _officer_arm(J, side, u):
    """The officer's arm `side` from level (u 0) to raised (u 1): the fist lifts a hand's breadth by the chest, the
    wrist turning the blade from pointing ahead to standing up (the hilt does not travel: R1080 12-13 core v2 check)."""
    m = 1.0 if side == '.L' else -1.0
    lw = Vector((-OFFICER_LEVEL_W[0] * m, OFFICER_LEVEL_W[1], OFFICER_LEVEL_W[2]))
    rw = Vector((-OFFICER_RAISED_W[0] * m, OFFICER_RAISED_W[1], OFFICER_RAISED_W[2]))
    ctrl = (lw + rw) * 0.5 + Vector((0.0, -0.012, 0.0))             # a little out in front on the way
    w = _bezier(lw, ctrl, rw, u)
    hd = Vector((0.0, -1.0, 0.0)).lerp(Vector((0.0, -0.55, 0.84)), u).normalized()
    pole = Vector((m, 0.3, -1.0))
    return _arm(J, side, w, pole, hd, shrug=2.0 * u)


def officer_clips():
    """The sabre officers of the Z3 arches (FlagDrillYardArches.PosePicture, FlagDrillYardTimes): each holds two sabres,
    one a hand - the front (south, the way in) and the back. A west officer (looking east) has the front sabre in its
    right hand, an east one in its left.

    R1080 12-13: the blade is no longer a picture beside the officer - FlagDrillYardDressing.Z3 pins each C# blade to
    the hand that holds it, and drives the arm from the blade's own angle: 'arm_R' / 'arm_L' are one-second sweeps from
    level (0 s, the sabre crossed at the arch) to raised (1 s, the arch of honour) that C# samples at angle / 80 on a
    layer of their own over 'officer_idle' (breath and sway; the arms are on the sweep). 'hold_W' / 'hold_E' (the
    resting arch: front raised, back crossed) stay for a still picture."""
    J = _joints('Z3_A02_sabre_officer')

    def idle(t):
        return _stand(t, sway=0.8, seed=1.3)

    def sweep(side):
        def at(t):
            u = _smoother(min(1.0, max(0.0, t)))
            return _officer_arm(J, side, u)
        return at

    def hold(front, back):
        def at(t):
            return _add(idle(t), _officer_arm(J, front, 1.0), _officer_arm(J, back, 0.0))
        return at

    return {
        'officer_idle': _sample(12.0, idle, True),
        'arm_R': _sample(1.0, sweep('.R'), False),
        'arm_L': _sample(1.0, sweep('.L'), False),
        'hold_W': _sample(12.0, hold('.R', '.L'), True),
        'hold_E': _sample(12.0, hold('.L', '.R'), True),
    }


# ---------------------------------------------------------------- the seated officer (Z3_A03)

def seated_clips():
    """The seated officers (Z3 stand seats): no device of theirs in C#; a calm watch, the weight in the chair.

    R1080 12-13: the hips and legs are the chair's (frozen); the breath moves the chest against the back; the head looks
    along the aisle one way, holds, the other way - the neck taking a third of each turn, the eyes leading - and the
    right hand lifts from the knee for two taps; a slow settle of the shoulders back into the chair once a loop."""
    def look_at(t):
        # 0..12 s: ahead, to its right and hold, back, to its left and hold, ahead
        keys = [(0.0, 0.0, 0.0), (2.0, 0.0, 0.0), (2.9, 16.0, -1.0), (5.0, 16.0, -1.5), (5.8, 0.0, 0.0), (7.5, 0.0, 1.0),
                (8.4, -14.0, -0.5), (10.4, -14.0, 0.5), (11.3, 0.0, 0.0), (12.0, 0.0, 0.0)]
        for (t0, y0, p0), (t1, y1, p1) in zip(keys, keys[1:]):
            if t0 <= t <= t1:
                u = _smoother((t - t0) / (t1 - t0)) if t1 > t0 else 1.0
                return y0 + (y1 - y0) * u, p0 + (p1 - p0) * u
        return 0.0, 0.0

    def at(t):
        b = _breath(t, 4.0, 0.38)
        yaw, pitch = look_at(t)
        tap = 0.0
        for c in (3.3, 3.75):                                       # two taps of the fingers on the knee
            tap += math.exp(-((t - c) / 0.11) ** 2)
        settle = math.exp(-((t - 9.5) / 0.9) ** 2)
        return {'chest': [-1.2 * b + 1.5 * settle, 0, 0.25 * yaw * 0.1],
                'shoulder.L': [0, -0.6 * b - 1.0 * settle, 0], 'shoulder.R': [0, 0.6 * b + 1.0 * settle, 0],
                'neck': [0.4 * b + 0.3 * pitch, 0, yaw * 0.33],
                'head': [0.6 * b - 1.0 * settle + 0.7 * pitch, 0, yaw * 0.67],
                'forearm.R': [-6.0 * tap, 0, 0], 'hand.R': [-14.0 * tap, 0, 0]}

    def nod(t):
        u = t / 0.7
        k = math.sin(math.pi * min(1.0, u / 0.55)) if u < 0.55 else -0.25 * math.sin(math.pi * (u - 0.55) / 0.45)
        return {'neck': [3.0 * k, 0, 0], 'head': [9.0 * k, 0, 0], 'chest': [1.0 * k, 0, 0]}

    return {
        'seated_idle': _sample(12.0, at, True),
        'seated_nod': _sample(0.7, nod, False),
    }


# ---------------------------------------------------------------- the band drummer (Z3_A04; also Z1's drum stand)

DRUM_BEAT = 0.5          # 120 strokes a minute at speed 1: one stroke a beat, the hands in turn


def drummer_clips():
    """The band's drummers (Z3 gallery, Z1 drum stand): no C# beat. 'drum_march' is two bars of 4/4 at 120 (4 s, eight
    strokes, left on the beats 1 3 5 7, right on 2 4 6 8, the first of each bar accented), so speed 1 = 120 strokes a
    minute as before.

    R1080 12-13: each stick's tip falls faster and faster onto the skin, lands on the beat (the model's tips rest 2 cm
    above the head: the stroke takes them 8 degrees past rest, onto it), rebounds at once and is carried back up for the
    next - the wrist does most of it, the forearm a third; the accent is lifted higher. The body takes the beat: a small
    give in the chest and a nod a frame after each stroke, the weight easing side to side with the hands, and the
    breath under it all."""
    J = _joints('Z3_A04_band_drummer')

    def stick_axis(side):
        d = (J['hand_tip' + side] - J['wrist' + side]).normalized()
        return d.cross(Vector((0, 0, 1))).normalized()            # turning about it by + lifts the tip

    axes = {s: stick_axis(s) for s in ('.L', '.R')}

    def height(phase, accent):
        """0 = the tip on the skin, 1 = up for the next stroke; phase 0 = the stroke, 1 = the next one of this hand."""
        if phase < 0.04:
            return 0.0
        if phase < 0.45:
            u = (phase - 0.04) / 0.41
            return (1.0 - (1.0 - u) ** 2) * (1.0 if not accent else 1.0)
        if phase < 0.62:
            return 1.0
        u = (phase - 0.62) / 0.38
        return 1.0 - u ** 2.2

    def stroke_pose(side, t, first):
        # this hand strikes every 2 beats from `first`
        period = 2 * DRUM_BEAT
        since = (t - first) % 4.0
        k = int(since // period)                 # which of its four strokes in the two bars we are after
        phase = (since % period) / period
        nxt = (k + 1) % 4                         # the stroke we are rising toward
        accent = (side == '.L' and nxt in (0, 2))  # the left's strokes on beats 1 and 5 are the accents
        h = height(phase, accent)
        up = 30.0 if accent else 22.0
        hit = 7.0
        ang = -hit + h * (up + hit)
        w = Quaternion(axes[side], math.radians(0.68 * ang))
        f = Quaternion(axes[side], math.radians(0.32 * ang))
        return {'hand' + side: _deg(w), 'forearm' + side: _deg(f)}

    def march(t):
        beat = (t / DRUM_BEAT) % 1.0
        give = math.exp(-((beat - 0.06) / 0.07) ** 2)             # the stroke's jolt, just after the beat
        n = int((t % 4.0) // DRUM_BEAT)
        lr = 1.0 if n % 2 == 0 else -1.0                           # left stroke on even beats
        sway = math.sin(math.pi * (t % (2 * DRUM_BEAT)) / DRUM_BEAT)  # the weight easing toward the striking hand
        body = {'chest': [0.9 * give, 0, 0.5 * lr * give],
                'neck': [0.5 * math.exp(-((beat - 0.12) / 0.08) ** 2), 0, 0],
                'head': [0.8 * math.exp(-((beat - 0.14) / 0.08) ** 2), 0, 0],
                'spine': [0, 0.7 * sway, 0], 'hips': [0, -0.4 * sway, 0]}
        return _add(_stand(t, sway=0.5, breath_deg=0.8, seed=2.1), body,
                    stroke_pose('.L', t, 0.0), stroke_pose('.R', t, DRUM_BEAT))

    def rest(t):
        return _stand(t, sway=0.9, seed=2.1)

    return {
        'drum_march': _sample(4.0, march, True),
        'drum_rest': _sample(12.0, rest, True),
    }


# ---------------------------------------------------------------- the trumpeter (Z3_A05)

def trumpeter_clips():
    """The trumpeters at the exit: no C# call of theirs. The trumpet is on the head (at the lips) and the hands on the
    arms, so the arms and head keep still on the chest and all the playing is in the body under them.

    R1080 12-13: 'trumpet_play' is a call of two phrases (8 s): a quick breath through the corners of the mouth (the
    chest lifts, the bell dips), the first phrase with the notes' attacks felt in the chest and the bell lifting on the
    long note, a catch breath, the second phrase climbing to a high held note - the body leans back, the bell up -
    and the release. 'trumpet_idle' holds the trumpet at the lips and breathes."""
    notes1 = [0.75, 1.0, 1.25, 1.5, 2.0]          # attacks (s)
    notes2 = [4.1, 4.35, 4.6, 4.85, 5.1, 5.6]

    def lift_at(t):
        # the bell's lift (degrees back) over the call
        keys = [(0.0, 0.0), (0.35, -1.0), (0.7, 1.0), (2.0, 1.5), (3.2, 3.5), (3.6, 0.5), (3.95, 0.0), (4.1, 1.0),
                (5.6, 3.0), (7.2, 6.0), (7.55, 1.0), (8.0, 0.0)]
        for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
            if t0 <= t <= t1:
                return v0 + (v1 - v0) * _smoother((t - t0) / (t1 - t0))
        return 0.0

    breaths = [(0.35, 0.22, 3.59), (3.75, 0.16, 8.13)]   # (full at, taking, the next one starts): quick in, out slowly

    def breath_at(t):
        if t < breaths[0][0] - breaths[0][1]:
            t += 8.0                                          # before the first breath: the end of the last one
        for c, w, nxt in breaths:
            if c - w <= t < nxt:
                if t < c:
                    return 0.15 + 0.85 * _smooth((t - (c - w)) / w)
                return 1.0 - 0.85 * _smooth((t - c) / (nxt - c))
        return 0.15

    def play(t):
        lift = lift_at(t)
        b = breath_at(t)
        attack = sum(math.exp(-((t - a) / 0.05) ** 2) for a in notes1 + notes2)
        rx = 0.18 * _wave(t, 8.0, 0.4)
        return {'root': [rx, 0.15 * _wave(t, 4.0, 1.1), 0],
                'spine': [-0.45 * lift - 0.4 * b, 0, 0.0],
                'chest': [-0.55 * lift - 1.2 * b + 0.6 * attack, 0, 0.6 * _wave(t, 8.0, 0.2)],
                'neck': [-0.2 * rx, 0, 0], 'head': [0.0, 0, 0],
                'thigh.L': [-1.0 * b, 0, 0], 'shin.L': [2.0 * b, 0, 0], 'foot.L': [-1.0 * b, 0, 0],
                'thigh.R': [-1.0 * b, 0, 0], 'shin.R': [2.0 * b, 0, 0], 'foot.R': [-1.0 * b, 0, 0]}

    def idle(t):
        b = _breath(t, 4.0, 0.38)
        return {'root': [0.25 * _wave(t, 6.0, 0.3), 0.18 * _wave(t, 12.0, 1.0), 0],
                'spine': [-0.4 * b, 0, 0], 'chest': [-1.0 * b, 0, 0]}

    return {
        'trumpet_play': _sample(8.0, play, True),
        'trumpet_idle': _sample(12.0, idle, True),
    }
