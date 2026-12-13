"""fdy_clips_z2.py - Z2 tower gallery / bridge people: colour bearer, climbing recruit.

Split out of fdy_rig.py (R1080, 12-13) so each zone's session edits its own clips; fdy_rig.py keeps the
skeleton, weights, export and CLIP_SETS. See fdy_rig.py's docstring for how a pose is written.

R1080 12-13 (user: "애니메이션을 극 사실 주의로"): the clips are no longer a few hand-set keys. Each is worked out frame by
frame from where the feet and hands must be in the world: a foot on the ground or a hand on the net stays put while C#
carries the body past it (the bearer south at 1.8 m/s, the climber up at 1.0 m/s), so nothing slides; legs and arms
reach their targets with two-bone IK (knee forward, elbow out) from the rest joints in the model's <asset>.json; the hips
ride as high as the stance legs allow (the bob of a real walk); the trunk counter-turns the pelvis and the head keeps
level. Poses are written as each bone's own rotation (fdy_rig's euler degrees), worked out from world deltas.

  gait_cycle(...)   a walk/march cycle at a travel speed, foot plant with heel strike and toe-off (any zone may use it)
  climb_cycle(...)  a net climb at a climb speed: hand over hand, feet on the net's rows
"""
import json
import math
import os

from fdy_clip_util import BREATHE, _loop, _once, _with  # noqa: F401

FPS = 30
HERE = os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- the skeleton (as fdy_rig.BONES; heads and tails)
CHAIN = [('root', None, 'root'), ('hips', 'root', 'pelvis'), ('spine', 'hips', 'waist'), ('chest', 'spine', 'chest'),
         ('neck', 'chest', 'neck'), ('head', 'neck', 'head'), ('prop', 'root', 'prop')]
for _s in ('.L', '.R'):
    CHAIN += [('shoulder' + _s, 'chest', 'clavicle' + _s), ('upper_arm' + _s, 'shoulder' + _s, 'shoulder' + _s),
              ('forearm' + _s, 'upper_arm' + _s, 'elbow' + _s), ('hand' + _s, 'forearm' + _s, 'wrist' + _s),
              ('thigh' + _s, 'hips', 'hip' + _s), ('shin' + _s, 'thigh' + _s, 'knee' + _s), ('foot' + _s, 'shin' + _s, 'ankle' + _s)]
PARENT = {b: p for b, p, _ in CHAIN}
HEAD = {b: j for b, _, j in CHAIN}
TAIL = {'upper_arm': 'elbow', 'forearm': 'wrist', 'hand': 'hand_tip', 'thigh': 'knee', 'shin': 'ankle', 'foot': 'toe'}


def _m():
    from mathutils import Matrix, Quaternion, Vector   # Blender's; the clips are only ever built inside Blender
    return Matrix, Quaternion, Vector


def rest_joints(asset, height, zone='Z2'):
    """The model's rest joints in metres (x its left, y back, z up; feet at z 0) from Models/<zone>/<asset>/<asset>.json,
    a sided joint without .L/.R being the left one, the right mirrored unless given (as fdy_rig.joints_for)."""
    _, _, Vector = _m()
    with open(os.path.join(HERE, '..', 'Models', zone, asset, asset + '.json'), encoding='utf-8') as f:
        given = json.load(f)['rig'].get('joints', {})
    j = {'root': (0, 0, 0), 'prop': (0, -0.15, 0.40)}
    for k, v in given.items():
        j[k if (k.endswith('.L') or k.endswith('.R') or k in ('pelvis', 'waist', 'chest', 'neck', 'head', 'head_top'))
          else k + '.L'] = v
    for k in list(j):
        if k.endswith('.L') and k[:-2] + '.R' not in j:
            x, y, z = j[k]
            j[k[:-2] + '.R'] = (-x, y, z)
    return {k: Vector(v) * height for k, v in j.items()}


class Body:
    """Forward kinematics on the rest joints: world deltas in, fdy_rig poses out."""

    def __init__(self, J):
        self.J = J
        _, self.Q, self.V = _m()

    def rest_dir(self, bone):
        base, side = (bone.split('.') + [''])[:2]
        side = '.' + side if side else ''
        return (self.J[TAIL[base] + side] - self.J[HEAD[bone]]).normalized()

    def length(self, bone):
        base, side = (bone.split('.') + [''])[:2]
        return (self.J[TAIL[base] + '.' + side] - self.J[HEAD[bone]]).length

    def place(self, D, root_loc):
        """Each bone's head in the world for the world deltas D (missing = its parent's)."""
        P, full = {}, {}
        for b, p, j in CHAIN:
            d = D.get(b, full.get(p, self.Q()))
            full[b] = d
            P[b] = (self.J[j] + root_loc) if p is None else P[p] + full[p] @ (self.J[j] - self.J[HEAD[p]])
        return P, full

    def pose(self, D, root_loc):
        """fdy_rig's pose: each bone's own rotation (euler deg about the figure's axes) = parent delta^-1 @ its delta."""
        _, full = self.place(D, root_loc)
        out = {}
        for b, p, _ in CHAIN:
            w = full[b] if p is None else full[p].inverted() @ full[b]
            e = w.to_euler('XYZ')
            deg = [round(math.degrees(a), 3) for a in e]
            if any(abs(a) > 1e-3 for a in deg):
                out[b] = deg
        if root_loc.length > 1e-6:
            out['root_loc'] = [round(c, 5) for c in root_loc]
        return out

    def two_bone(self, D, root_loc, upper, lower, target, pole):
        """Sets D[upper], D[lower] so the lower bone's tail reaches `target` (world), the joint bending toward `pole`
        (a world direction). Returns how far the target was out of reach (m, 0 when reached)."""
        V = self.V
        P, full = self.place(D, root_loc)
        s = P[upper]
        a, b = self.length(upper), self.length(lower)
        d = target - s
        L = d.length
        miss = max(0.0, L - (a + b) * 0.999)
        L = min(max(L, abs(a - b) + 1e-4), (a + b) * 0.999)
        n = d.normalized()
        along = (a * a - b * b + L * L) / (2 * L)
        h = math.sqrt(max(a * a - along * along, 0.0))
        pp = V(pole) - n * V(pole).dot(n)
        pp = pp.normalized() if pp.length > 1e-6 else V((0, -1, 0))
        elbow = s + n * along + pp * h
        up = self._aim(full, upper, elbow - s, pp)
        D[upper] = up
        D[lower] = (up @ self.rest_dir(lower)).rotation_difference((s + n * L - elbow).normalized()) @ up
        return miss

    def _aim(self, full, bone, direction, bend):
        """A delta turning the bone onto `direction` with its bend plane facing `bend`: the rest bend (the child's rest
        direction against the bone's) is carried along, so a model built with a bent elbow or knee keeps its twist."""
        V = self.V
        r = self.rest_dir(bone)
        q = r.rotation_difference(direction.normalized())
        # twist about the new direction so the rest bend's side (forward for knees: -y; for arms the side away from the
        # body) points at `bend`
        base = bone.split('.')[0]
        side = 1.0 if bone.endswith('.L') else -1.0
        rest_bend = V((0, -1, 0)) if base == 'thigh' else V((side, 0, -0.3))
        rb = q @ rest_bend
        dn = direction.normalized()
        rb = rb - dn * rb.dot(dn)
        tb = bend - dn * bend.dot(dn)
        if rb.length > 1e-6 and tb.length > 1e-6:
            q = rb.normalized().rotation_difference(tb.normalized()) @ q
        return q


def _ease(s):
    """0..1 smoothly (minimum jerk)."""
    s = min(max(s, 0.0), 1.0)
    return s * s * s * (10 - 15 * s + 6 * s * s)


def _smooth_loop(vals, width):
    n = len(vals)
    return [sum(vals[(i + k) % n] for k in range(-width, width + 1)) / (2 * width + 1) for i in range(n)]


# ---------------------------------------------------------------- walking

def gait_cycle(J, speed, cycle, duty=0.6, heel=14.0, toe=24.0, lift=0.10, sway=0.012, yaw=3.0, roll=2.5,
               lean=-1.0, knee_slack=0.97, arms=None, trunk=None, heel_back=None):
    """One walk cycle (two steps, left heel strike at 0) for a body carried forward (-y) at `speed` m/s by its object:
    poses at every frame of `cycle` s. Each stance foot stays where it struck (heel strike, foot flat, roll over the ball
    to toe-off); the swing foot clears the ground by `lift` m; the hips ride as high as the stance legs allow (at most
    `knee_slack` of the leg straight), so the body dips at each double support; the pelvis turns (`yaw` deg) and drops
    (`roll` deg) toward the swing leg and the chest turns back; the head stays level. `arms(t, D)` / `trunk(t, D)` may add
    world deltas for the upper body. Returns (frames, report)."""
    Matrix, Q, V = _m()
    body = Body(J)
    n = max(2, round(cycle * FPS))
    dt = cycle / n
    hip = {s: J['hip' + s] for s in ('.L', '.R')}
    leg = {s: body.length('thigh' + s) + body.length('shin' + s) for s in ('.L', '.R')}
    ankle_h = J['ankle.L'].z
    heel_y = heel_back if heel_back is not None else 0.35 * ankle_h   # the heel's ground point behind the ankle (m)
    ball_y = 0.72 * (J['toe.L'].y - J['ankle.L'].y)   # the ball's ground point in front of it
    S = speed * cycle * duty                   # how far the body passes over a planted foot
    stride = speed * cycle

    def foot(side, t):
        """(ankle position relative to the body at rest-height frame, foot pitch deg: + toe up) at time t."""
        ph = ((t / cycle) + (0.0 if side == '.L' else 0.5)) % 1.0
        x = J['ankle' + side].x
        body_y = -speed * t
        if ph < duty:                          # stance: the footprint (ankle over a flat foot) fixed in the world
            s = ph / duty
            strike_t = t - ph * cycle
            fy = -speed * strike_t - S / 2 + 0.03   # struck a little ahead of the hip
            if s < 0.14:
                pitch = heel * (1 - _ease(s / 0.14))
                piv = V((x, fy + heel_y, 0.0))
                off = V((0, -heel_y, ankle_h))
            elif s < 0.55:
                pitch, piv, off = 0.0, V((x, fy, 0.0)), V((0, 0, ankle_h))
            else:
                pitch = -toe * _ease((s - 0.55) / 0.45) ** 1.3
                piv = V((x, fy + ball_y, 0.0))
                off = V((0, -ball_y, ankle_h))
            r = Q((1, 0, 0), math.radians(-pitch))
            a = piv + r @ off
            return V((a.x, a.y - body_y, a.z)), pitch
        s = (ph - duty) / (1 - duty)           # swing: from toe-off to the next heel strike
        A0, p0 = foot_at(side, t - s * (1 - duty) * cycle - 1e-6, x)
        A1, p1 = foot_at(side, t + (1 - s) * (1 - duty) * cycle + 1e-6, x)
        e = _ease(s)
        y = A0.y + (A1.y - A0.y) * e
        z = A0.z + (A1.z - A0.z) * s + lift * math.sin(math.pi * min(1.0, s * 1.15)) ** 1.5
        pitch = p0 + (p1 - p0) * _ease(min(1.0, s * 1.4))
        return V((x, y - body_y, z)), pitch

    def foot_at(side, t, x):
        a, p = foot(side, t)
        return V((a.x, a.y - speed * t, a.z)), p

    frames = []
    feet = [{s: foot(s, i * dt) for s in ('.L', '.R')} for i in range(n)]
    # the hips: as high as every planted foot lets them, smoothed
    top = []
    for i in range(n):
        ph = (i * dt / cycle) % 1.0
        cap = hip['.L'].z
        for s in ('.L', '.R'):
            if ((i * dt / cycle) + (0.0 if s == '.L' else 0.5)) % 1.0 >= duty:
                continue                           # only a planted foot holds the hips down
            a, _ = feet[i][s]
            dy = a.y - hip[s].y
            reach = leg[s] * knee_slack
            cap = min(cap, a.z + math.sqrt(max(reach * reach - dy * dy, 0.0)))
        top.append(cap)
    hz = [min(a, b) for a, b in zip(_smooth_loop(top, 2), top)]
    worst = 0.0
    for i in range(n):
        t = i * dt
        ph = t / cycle * 2 * math.pi
        D = {}
        drop = hz[i] - hip['.L'].z
        root = V((sway * math.cos(ph - 0.3 * 2 * math.pi), 0.0, drop))
        # pelvis: turns its swing side forward, drops its swing side; left swing is about phase 0.8
        swing_l = math.sin(ph - 0.3 * 2 * math.pi)           # +1 at left mid-swing ... -1 at right mid-swing
        D['hips'] = Q((0, 0, 1), math.radians(-yaw * swing_l)) @ Q((0, 1, 0), math.radians(roll * swing_l))
        bounce = math.cos(2 * ph)                             # twice a cycle: + at each heel strike
        D['spine'] = Q((1, 0, 0), math.radians(lean))
        D['chest'] = Q((0, 0, 1), math.radians(yaw * 0.6 * swing_l)) @ Q((1, 0, 0), math.radians(lean + 0.6 * bounce))
        D['neck'] = D['chest']
        D['head'] = Q((1, 0, 0), math.radians(-0.4 * bounce))
        if trunk:
            trunk(t, D)
        for s in ('.L', '.R'):
            a, pitch = feet[i][s]
            worst = max(worst, body.two_bone(D, root, 'thigh' + s, 'shin' + s, a, V((0, -1, 0.15))))
            D['foot' + s] = Q((1, 0, 0), math.radians(-pitch))
        if arms:
            arms(t, D, body, root)
        frames.append(body.pose(D, root))
    return frames, {'cycle': cycle, 'stride_m': stride, 'step_m': stride / 2, 'stance_travel_m': S,
                    'hip_drop_m': [round(min(hz) - hip['.L'].z, 3), round(max(hz) - hip['.L'].z, 3)],
                    'out_of_reach_m': round(worst, 4)}


def _frames_loop(frames, cycle):
    """fdy_rig clip from per-frame poses (the first again at the end)."""
    n = len(frames)
    return {'seconds': cycle, 'loop': True, 'keys': [(cycle * i / n, p) for i, p in enumerate(frames)] + [(cycle, frames[0])]}


# ---------------------------------------------------------------- the colour bearer

BEARER = ('Z2_A08_colour_bearer', 3.799)
COLOUR_PACE = 1.8           # FlagDrillYardTimes.ColourPace
BEARER_CYCLE = 0.6          # s for two steps: 0.54 m a step at 1.8 m/s on legs of 0.57 m (a quick toy-soldier march)


def bearer_clips():
    """Z2's colour bearer (the colour party, ColourParties): every 8 s a party leaves the colour room and marches south
    at 1.8 m/s (FlagDrillYardTimes.ColourPace); the object moves, the clip is the march in place. The colours' weight
    sits in the arms: the hands stay on the pole (both on the chest bone with it), the trunk leans back a little against
    it and the pole nods forward after each heel strike. 'colour_halt' is the party at a standstill (the colours at the
    carry, breathing) for wherever it stands still."""
    J = rest_joints(*BEARER)

    def trunk(t, D):
        Matrix, Q, V = _m()
        ph = t / BEARER_CYCLE * 2 * math.pi
        # the pole's inertia: after each heel strike the colours nod forward and the arms take it back (lagged)
        nod = math.cos(2 * ph - 0.9)
        D['chest'] = D['chest'] @ Q((1, 0, 0), math.radians(0.9 * nod))
        D['neck'] = D['chest']

    frames, rep = gait_cycle(J, COLOUR_PACE, BEARER_CYCLE, duty=0.58, heel=7.0, toe=22.0, lift=0.075, sway=0.01,
                             yaw=2.5, roll=2.0, lean=-1.5, knee_slack=0.975, trunk=trunk,
                             heel_back=0.15)
    print('fdy_clips_z2 colour_march:', rep)
    halt = [{}, _with(BREATHE, chest=[-1.5, 0, 0], root_loc=[0, 0, -0.004])]
    return {
        'colour_march': dict(_frames_loop(frames, BEARER_CYCLE), travel=COLOUR_PACE),   # travel: the core's slip measure
        'colour_halt': _loop(4.0, halt),
    }


# ---------------------------------------------------------------- the climbing recruit

CLIMBER = ('Z2_A09_recruit_climbing', 1.70)
CLIMB_SPEED = 1.0           # FlagDrillYardTimes.SquadUp
NET_ROW = 0.6               # the net's rows are 0.6 m apart (FlagDrillYardBuilder.NetFace)
NET_Y = -0.38               # the net's face in front of the recruit (squad at the face + 0.45, mesh at + 0.065)
CLIMB_CYCLE = 2 * NET_ROW / CLIMB_SPEED   # a hand moves up two rows a cycle, the hands a row apart: 1.2 s
HAND_TOP = 1.42             # where a hand closes on the net, over the recruit's feet (m)
NET_ROW0 = 0.5              # the net's first row over its foot
# The left hand closes at clip time 0; on a row when the squad's height h = CLIMB_H0 (+ 1.2 m each cycle): the dressing
# plays 'climb' at time (h - CLIMB_H0) / CLIMB_SPEED, so FlagDrillYardDressing.Z2's Z2ClimbH0 must equal this (0.20).
FIST_UP = 0.08              # the fist's middle over the wrist (the hand bone points up while gripping)
CLIMB_H0 = (NET_ROW0 - HAND_TOP - FIST_UP) % (CLIMB_SPEED * CLIMB_CYCLE)
FOOT_TOP = 0.56             # where a foot is set on the net


HAND_SPREAD = 0.85      # the hands' width on the net as a share of the rest wrists' (12-13: 0.25 m smeared the sleeves)


def climb_cycle(J, speed, cycle, hand_top, foot_top, net_y, grip=0.55, foot_grip=0.48, lean=0.10):
    """A net climb: the body carried up at `speed` by its object; each hand closes on the net at `hand_top`, stays on its
    row while the body rises past it (pulling down to the waist) for `grip` of the cycle, then lets go, comes off the net
    and reaches up past the head to the next free row; the left hand closes at 0, the right half a cycle later. Each foot
    is set on a row at `foot_top` (knee up), pushes the body up to a straight leg, and is lifted to the next; the right
    foot moves with the left hand (a crawl's diagonal pairs). The hips hang toward the net by `lean` m. Returns frames."""
    Matrix, Q, V = _m()
    body = Body(J)
    n = max(2, round(cycle * FPS))
    dt = cycle / n
    frames = []
    worst = 0.0

    def limb(t, start, top, hold, away, reach_lift):
        """(z over the feet, y off the net) of a hand or foot: on the net from `start` for `hold` of the cycle."""
        ph = ((t - start) / cycle) % 1.0
        if ph < hold:
            return top - speed * ph * cycle, 0.0
        s = (ph - hold) / (1 - hold)
        low = top - speed * hold * cycle
        e = _ease(s)
        return low + (top - low) * e + reach_lift * math.sin(math.pi * s), away * math.sin(math.pi * s) ** 0.7

    for i in range(n):
        t = i * dt
        ph = t / cycle * 2 * math.pi
        D = {}
        surge = 0.012 * math.cos(2 * ph)
        root = V((0.012 * math.sin(ph), -lean, surge))
        D['hips'] = Q((0, 0, 1), math.radians(3.0 * math.sin(ph)))
        D['spine'] = Q((1, 0, 0), math.radians(4.0))
        D['chest'] = Q((1, 0, 0), math.radians(6.0)) @ Q((0, 0, 1), math.radians(-4.0 * math.sin(ph)))
        D['neck'] = D['chest']
        D['head'] = Q((1, 0, 0), math.radians(-12.0))         # looks up the net
        for s, start in (('.L', 0.0), ('.R', cycle * 0.5)):
            z, off = limb(t, start, hand_top, grip, 0.12, 0.04)
            sx = 1.0 if s == '.L' else -1.0
            # hands about as wide as the mesh's own (its rest wrists): narrower crossed the sleeves over the shoulders
            target = V((sx * J['wrist.L'].x * HAND_SPREAD, net_y + 0.12 + off, z))
            worst = max(worst, body.two_bone(D, root, 'upper_arm' + s, 'forearm' + s, target, V((sx, 0.3, -0.6))))
            # the fist upright on the row (the hand bone as built: pointing up), knuckles to the net
            D['hand' + s] = Q()
        for s, start in (('.R', cycle * 0.95), ('.L', cycle * 0.45)):   # each foot set just before its diagonal hand
            z, off = limb(t, start, foot_top, foot_grip, 0.10, 0.06)
            x = J['ankle' + s].x * 1.15
            target = V((x, net_y + 0.2 + off, z + J['ankle.L'].z * 0.6))
            worst = max(worst, body.two_bone(D, root, 'thigh' + s, 'shin' + s, target, V((0.35 if s == '.L' else -0.35, -1, 0.2))))
            D['foot' + s] = Q()
        frames.append(body.pose(D, root))
    return frames, {'cycle': cycle, 'out_of_reach_m': round(worst, 4)}


def climber_clips():
    """Z2's net recruits (RecruitNets, FlagDrillYardTimes.Squad): at each whistle a squad grips the foot of a column
    (0.8 s, the warning), then climbs the 4.2 m net at 1.0 m/s; the object moves up. 'climb' is the climb in place (1.2 s:
    two rows a hand, a hand every row; FlagDrillYardDressing.Z2 sets its time from the squad's height so the hands close
    on the rows); 'grip' (0.8 s, once) is the warning: from the model's built pose to both hands on the net, a foot on the
    first row, the weight sunk onto the hands - its last pose is the climb's first."""
    J = rest_joints(*CLIMBER)
    frames, rep = climb_cycle(J, CLIMB_SPEED, CLIMB_CYCLE, HAND_TOP, FOOT_TOP, NET_Y)
    print('fdy_clips_z2 climb:', rep)
    start = frames[round(((-CLIMB_H0 / CLIMB_SPEED) % CLIMB_CYCLE) * FPS) % len(frames)]   # the climb's pose at h = 0
    sink = dict(start)
    sink['root_loc'] = [c + d for c, d in zip(start.get('root_loc', [0, 0, 0]), [0, 0.02, -0.035])]
    return {
        'climb': _frames_loop(frames, CLIMB_CYCLE),
        'grip': _once([(0.0, {}), (0.35, start), (0.6, sink), (0.8, start)]),
    }
