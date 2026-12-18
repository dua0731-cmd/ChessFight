"""fdy_clip_util.py - helpers every zone's clip module uses (split out of fdy_rig.py, R1080 12-13).

Keyed clips: _loop / _once / _with, BREATHE. Worked-out clips (R1080 12-13, "극 사실"): a clip set that takes the rig's
measures (fdy_rig.RigInfo: H, J joints in m, feet) can return {'seconds', 'loop', 'sample': f(t) -> pose} and fdy_rig
bakes it at every frame. The helpers here build such poses:

    foot_turn(yaw, pitch, s0)           a foot's whole turn (fdy_rig uses it for "ik" legs)
    ankle_on(info, side, pivot, point, pitch, yaw)
                                        where the ankle goes for a foot whose heel / toe ground point is `point`
    Gait(info, speed, cycle, ...)       a foot-planted cycle at a travel speed (a walk with duty >= 0.5, a jog / double
                                        time below): .pose(t) -> pose, .feet(t) -> each foot's state
    ease / smooth                       minimum-jerk easing, smoothstep
"""
import math


def _loop(seconds, poses):
    """A looping clip through the poses spread evenly, back to the first at the end."""
    n = len(poses)
    return {'seconds': seconds, 'loop': True, 'keys': [(seconds * i / n, p) for i, p in enumerate(poses)] + [(seconds, poses[0])]}


def _once(keys):
    return {'seconds': keys[-1][0], 'loop': False, 'keys': keys}


def _with(pose, **more):
    p = dict(pose)
    p.update({k.replace('_L', '.L').replace('_R', '.R'): v for k, v in more.items()})
    return p


BREATHE = {'chest': [-2, 0, 0], 'head': [1, 0, 0]}


# ---------------------------------------------------------------- worked-out clips

def _mu():
    from mathutils import Quaternion, Vector   # Blender's: these clips are only ever built inside Blender
    return Quaternion, Vector


def ease(s):
    """0..1 with no jump in speed or acceleration at the ends (minimum jerk)."""
    s = min(max(s, 0.0), 1.0)
    return s * s * s * (10 - 15 * s + 6 * s * s)


def smooth(s):
    """Unity's FlagDrillYardTimes.Ease: smoothstep."""
    s = min(max(s, 0.0), 1.0)
    return s * s * (3 - 2 * s)


def mix(a, b, k):
    return a + (b - a) * k


def foot_turn(yaw, pitch, s0):
    """A foot's turn from rest: its sole laid `pitch` degrees toe-up from flat (the rest sole was `s0` toe-up), then
    turned `yaw` degrees to the figure's left."""
    Quaternion, _ = _mu()
    return Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((1, 0, 0), -math.radians(pitch - s0))


def ankle_on(info, side, pivot, point, pitch, yaw):
    """The ankle of a foot whose `pivot` ('heel' or 'toe') ground point sits at `point`, the sole at `pitch` / `yaw`."""
    f = info.feet[side]
    return point + foot_turn(yaw, pitch, f['s0']) @ (f['ankle'] - f[pivot])


def sole_run(info, side, yaw):
    """Heel to toe of a flat foot turned `yaw` (the horizontal step from the heel's ground point to the toe's)."""
    f = info.feet[side]
    r = foot_turn(yaw, 0.0, f['s0']) @ (f['toe'] - f['heel'])
    r.z = 0.0
    return r


class Gait:
    """A cycle of two steps, left foot first, for a body carried forward (-y) at `speed` m/s by its object.

    Each foot is down for `duty` of the cycle: it lands on its heel `td` degrees toe-up, lies flat, rolls over the ball and
    leaves on its toe `to` degrees down; while down its heel (then its ball) stays put in the world - it moves back under
    the body at exactly `speed` - so nothing slides. In the air it kicks up behind (`lift` m at most), swings through,
    reaches a little long and pulls back onto the next heel strike. The hips sit lowest at mid-stance and highest in the
    air (`bob` m, as low as the stance leg needs), sway over the planted foot, turn the swinging leg's side forward and
    drop the other side; the chest turns against them, the arms swing against the legs with a lag, and the head stays
    level. `phase` is the left foot's place in its cycle at t 0 (0 = its heel strike).
    """

    def __init__(self, info, speed, cycle, duty=0.36, phase=0.0, td=8.0, to=32.0, lift=0.14, reach=0.025, bob=0.017,
                 width=0.9, toe_out=5.0, lean=6.0, hip_yaw=7.0, hip_roll=3.0, chest_turn=0.7, sway=0.008, arm=26.0,
                 elbow=88.0, arm_out=0.16, arm_in=0.2, lag=0.04, slack=0.95):
        _, Vector = _mu()
        self.info, self.speed, self.cycle, self.duty, self.phase = info, speed, cycle, duty, phase
        self.td, self.to, self.lift, self.reach, self.bob = td, to, lift, reach, bob
        self.toe_out, self.lean, self.hip_yaw, self.hip_roll, self.chest_turn = toe_out, lean, hip_yaw, hip_roll, chest_turn
        self.sway, self.arm, self.elbow, self.arm_out, self.arm_in, self.lag = sway, arm, elbow, arm_out, arm_in, lag
        J = info.J
        self.span = speed * cycle * duty                     # how far the body passes over a planted foot
        self.x = {s: J['hip' + s].x * width for s in ('.L', '.R')}
        self.yc = (J['hip.L'].y + J['hip.R'].y) / 2 - 0.01   # the stance is centred a little ahead of the hips
        self.leg = {s: info.length('thigh' + s) + info.length('shin' + s) for s in ('.L', '.R')}
        self.slack = slack
        # the hips' height over a cycle: the bob, held down wherever a planted leg could not reach
        n = 120
        tops = []
        for i in range(n):
            t = cycle * i / n
            z = self._bob(t)
            for s in ('.L', '.R'):
                a, _, _, down = self.foot(s, t)
                if not down:
                    continue
                hip = J['hip' + s] + Vector((self._sway(t), 0, 0))
                dxy = (a - hip).xy.length
                reach = self.leg[s] * slack
                z = min(z, a.z + math.sqrt(max(reach * reach - dxy * dxy, 0.0)) - hip.z)
            tops.append(z)
        sm = [sum(tops[(i + k) % n] for k in (-2, -1, 0, 1, 2)) / 5 for i in range(n)]
        self.zt = [min(a, b) for a, b in zip(sm, tops)]
        self.zn = n

    # where each foot is
    def ph(self, side, t):
        return (t / self.cycle + self.phase + (0.0 if side == '.L' else 0.5)) % 1.0

    def yaw_of(self, side):
        return self.toe_out if side == '.L' else -self.toe_out

    def stance(self, side, sig):
        """(ankle, pitch, yaw) at `sig` 0..1 through the stance, in the body's frame."""
        _, Vector = _mu()
        yaw = self.yaw_of(side)
        heel_y = self.yc - self.span / 2 + self.span * sig
        x = self.x[side]
        if sig < 0.15:
            pitch = self.td * (1 - ease(sig / 0.15))
            return ankle_on(self.info, side, 'heel', Vector((x, heel_y, 0)), pitch, yaw), pitch, yaw
        if sig < 0.45:
            return ankle_on(self.info, side, 'heel', Vector((x, heel_y, 0)), 0.0, yaw), 0.0, yaw
        pitch = -self.to * ease((sig - 0.45) / 0.55) ** 1.2
        toe = Vector((x, heel_y, 0)) + sole_run(self.info, side, yaw)
        return ankle_on(self.info, side, 'toe', toe, pitch, yaw), pitch, yaw

    def foot(self, side, t):
        """(ankle, pitch, yaw, down) at t."""
        _, Vector = _mu()
        p = self.ph(side, t)
        if p < self.duty:
            a, pitch, yaw = self.stance(side, p / self.duty)
            return a, pitch, yaw, True
        s = (p - self.duty) / (1 - self.duty)
        a0, p0, yaw = self.stance(side, 1.0)
        a1, p1, _ = self.stance(side, 0.0)
        far = a1.y - self.reach
        y = mix(a0.y, far, ease(min(1.0, s / 0.85))) + self.reach * ease(max(0.0, (s - 0.85) / 0.15))
        z = mix(a0.z, a1.z, s) + self.lift * math.sin(math.pi * s ** 0.8) ** 1.3
        if s < 0.7:
            pitch = mix(p0, p1 + 6.0, ease(s / 0.7))
        else:
            pitch = mix(p1 + 6.0, p1, ease((s - 0.7) / 0.3))
        return Vector((a0.x, y, z)), pitch, yaw, False

    # the body
    def _bob(self, t):
        # lowest at each mid-stance, highest in the air between
        mid = self.duty / 2
        return -self.bob - self.bob * math.cos(4 * math.pi * (t / self.cycle + self.phase - mid))

    def _sway(self, t):
        return self.sway * math.cos(2 * math.pi * (t / self.cycle + self.phase - self.duty / 2))

    def root(self, t):
        _, Vector = _mu()
        u = (t / self.cycle) % 1.0 * self.zn
        i = int(u)
        k = u - i
        z = mix(self.zt[i % self.zn], self.zt[(i + 1) % self.zn], k)
        return Vector((self._sway(t), 0.0, z))

    def pose(self, t, arms=True):
        _, Vector = _mu()
        pl = self.ph('.L', t)
        c = math.cos(2 * math.pi * pl)                       # +1 at the left heel strike (left leg forward)
        mid = math.cos(2 * math.pi * (pl - self.duty / 2))   # +1 at left mid-stance
        hy = -self.hip_yaw * c                               # the left hip comes forward with the left leg
        sh = self.chest_turn * self.hip_yaw * c              # the shoulders turn back against it
        land = math.cos(2 * math.pi * (2 * pl - self.duty))  # +1 at each mid-stance (the landing's give)
        p = {'root_loc': list(self.root(t)),
             'hips': [self.lean * 0.5, -self.hip_roll * mid, hy],
             'spine': [self.lean * 0.25 + 0.8 * land, 0.0, 0.0],
             'chest': [self.lean * 0.25 + 0.6 * land, self.hip_roll * 0.5 * mid, sh - hy],
             'look': [1.0, 0.0],
             'ik': {}}
        for s in ('.L', '.R'):
            a, pitch, yaw, _ = self.foot(s, t)
            p['ik']['leg' + s] = {'at': list(a), 'pitch': pitch, 'yaw': yaw}
        if arms:
            p['aim'] = self.arms(t)
        return p

    def arms(self, t):
        """The arms swing against the legs (the right forward with the left leg), elbows bent, a little behind the legs."""
        pl = self.ph('.L', t)
        sw = math.cos(2 * math.pi * (pl - self.lag))
        out = {}
        for s, sign in (('.L', -1.0), ('.R', 1.0)):
            side = 1.0 if s == '.L' else -1.0
            a = math.radians(self.arm * sign * sw)            # + forward
            e = math.radians(self.elbow + 10.0 * sign * sw)   # more bent in front
            u = (side * self.arm_out, -math.sin(a), -math.cos(a))
            fwd = max(0.0, math.sin(a + e))
            v = (side * (self.arm_out * 0.3 - self.arm_in * fwd), -math.sin(a + e), -math.cos(a + e))
            out['arm' + s] = {'upper': u, 'lower': v}
        return out


# ---------------------------------------------------------------- A-pose figures (R1080 12-17)

def hang_wrist(info, side, out=13.0, fwd=0.05, bend=10.0):
    """Where the wrist of an arm let hang by the side goes (m, the figure's frame), for a figure modelled in an A-pose
    (the user's Tripo remakes, 12-17: the arms 30 - 40 degrees out at rest): the upper arm `out` degrees from straight
    down, a hair forward, the elbow giving `bend` degrees forward. With 'pole' behind (hang_ik) the two-bone solve
    lays the arm there whatever the rest pose was."""
    Q, V = _mu()
    J = info.J
    S, E, W = J['shoulder' + side], J['elbow' + side], J['wrist' + side]
    a, b = (E - S).length, (W - E).length
    s = 1.0 if side == '.L' else -1.0
    o = math.radians(out)
    u = V((s * math.sin(o), -fwd, -math.cos(o))).normalized()
    ob = math.radians(max(0.0, out - 3.0))
    lo = V((s * math.sin(ob), -fwd - math.sin(math.radians(bend)), -math.cos(ob))).normalized()
    return S + u * a + lo * b


def hang_ik(info, side, out=13.0, fwd=0.05, bend=10.0, shift=(0.0, 0.0, 0.0)):
    """An 'ik' arm entry for an arm let hang (hang_wrist), moved by `shift` (m), the elbow behind."""
    _, V = _mu()
    s = 1.0 if side == '.L' else -1.0
    w = hang_wrist(info, side, out, fwd, bend) + V(shift)
    return {'at': list(w), 'pole': [s * 0.25, 1.0, -0.1]}
