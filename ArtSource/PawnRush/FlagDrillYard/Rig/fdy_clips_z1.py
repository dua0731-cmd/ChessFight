"""fdy_clips_z1.py - Z1 parade ground / mast forest people: recruit, hoister, drill instructor.

Split out of fdy_rig.py (R1080, 12-13) so each zone's session edits its own clips; fdy_rig.py keeps the
skeleton, weights, export and CLIP_SETS. See fdy_rig.py's docstring for how a pose is written."""
import math

from fdy_clip_util import BREATHE, _loop, _once, _with  # noqa: F401


def recruit_clips(info):
    """Z1 recruits (A13) in the drill blocks (FlagDrillYardTimes ①): the block moves at March 2.1 m/s for Leg 9.6 s, then
    turns about on the spot in AboutTurn 0.6 s (eased, to the right). The object moves and turns; these clips are the body.

    R1080 12-13 (user: "몸은 앞에 있는데 걷는 동작이 뒤로 가고 있어서 이상해 ... 극 사실 주의로"): 2.1 m/s is more than these
    legs can walk (hip 0.49 m: a walk this fast would need steps of 0.84 m, the old clip's, so the feet slid) - toy legs
    that short run it, so the block goes at the double (구보): 'march' is a jog of 0.6 s a cycle (200 steps a minute,
    0.63 m a step, a short flight between steps), every foot planted where it lands while the block carries the body over
    it. 9.6 s is 16 cycles: FlagDrillYardPeople.DrillStep plays it from the clock, so every recruit of the parade is in
    step and each leg starts at the same point (left foot at mid-stance). 'about_turn' (0.6 s) turns on the spot as the
    block turns (FlagDrillYardPeople keeps each recruit on its own spot while it turns): plant the right foot under the
    body, pivot on it, swing the left round, and come out of it at the march's first pose facing back."""
    from fdy_clip_util import Gait, ankle_on, ease, mix, smooth
    from mathutils import Quaternion, Vector
    speed, cycle, T = 2.1, 0.6, 0.6
    g = Gait(info, speed, cycle, duty=0.36, phase=0.18, td=7.0, to=30.0, lift=0.12, reach=0.02, bob=0.016,
             width=0.85, toe_out=4.0, lean=7.0, hip_yaw=7.0, hip_roll=3.0, chest_turn=0.7, sway=0.008,
             arm=24.0, elbow=92.0, arm_out=0.2, arm_in=0.12, lag=0.04)
    p0 = g.pose(0.0)

    def turned(t):
        return 180.0 * smooth(t / T)                       # the block's turn so far (Unity yaw: to the right)

    def fig(pw, t):                                         # a point fixed in the world, seen from the turning body
        return Quaternion((0, 0, 1), math.radians(turned(t))) @ pw

    aL = Vector(p0['ik']['leg.L']['at'])
    yL = p0['ik']['leg.L']['yaw']
    aR = Vector(p0['ik']['leg.R']['at'])
    yR, pR = p0['ik']['leg.R']['yaw'], p0['ik']['leg.R']['pitch']
    t1, t2, t3, t4 = 0.12, 0.40, 0.13, 0.43                # right down .. up, left up .. down
    yaw_r = -72.0                                           # the right foot set turned in, under the body
    heel_r = Vector((-0.02, g.yc + 0.02, 0.0))
    ankle_r = ankle_on(info, '.R', 'heel', heel_r, 0.0, yaw_r)
    land_l = Quaternion((0, 0, 1), math.radians(-180.0)) @ aL   # where the left lands so it ends where the march starts

    def swing(a0, a1, y0, y1, q0, q1, s, lift):
        # off the ground first, across, then down: a foot never moves while it still touches
        e = ease(min(max((s - 0.12) / 0.76, 0.0), 1.0))
        a = a0.lerp(a1, e)
        a.z = mix(a0.z, a1.z, ease(s)) + lift * math.sin(math.pi * s) ** 0.8
        return a, mix(y0, y1, e), mix(q0, q1, e)

    def turn_pose(t):
        k = math.sin(math.pi * min(max(t / T, 0.0), 1.0))  # 0 at both ends (the march's pose), 1 mid-turn
        p = {}
        for b in ('hips', 'spine', 'chest'):
            p[b] = [x * (1 - k) for x in p0[b]]
        p['hips'][0] += 4.0 * k                             # a little sat into the turn
        p['root_loc'] = list(Vector(p0['root_loc']) * (1 - k) + Vector((0, 0, -0.03)) * k)
        ahead = turned(min(T, t + 0.1)) - turned(t)
        p['look'] = [1.0 + 2.0 * k, -0.6 * ahead]
        ik = {}
        # left: planted till t3, swung round, planted again from t4 (start and end points held where they are in the
        # world while the body turns over them, so neither end moves under a touching foot)
        if t < t3:
            ik['leg.L'] = {'at': list(fig(aL, t)), 'pitch': 0.0, 'yaw': yL + turned(t)}
        elif t < t4:
            a, y, q = swing(fig(aL, t), fig(land_l, t), yL + turned(t), yL - 180.0 + turned(t), 0.0, 0.0,
                            (t - t3) / (t4 - t3), 0.07)
            ik['leg.L'] = {'at': list(a), 'pitch': q, 'yaw': y}
        else:
            ik['leg.L'] = {'at': list(fig(land_l, t)), 'pitch': 0.0, 'yaw': yL - 180.0 + turned(t)}
        # right: in the air at 0 (the march's mid-swing), down under the body t1 .. t2, back to the march's swing
        if t < t1:
            s = t / t1
            b = fig(ankle_r, t)
            e = ease(min(s / 0.8, 1.0))                     # across first, then set down
            a = aR.lerp(b, e)
            a.z = mix(aR.z, b.z, ease(s))
            y, q = mix(yR, yaw_r + turned(t), e), mix(pR, 0.0, e)
            ik['leg.R'] = {'at': list(a), 'pitch': q, 'yaw': y}
        elif t < t2:
            ik['leg.R'] = {'at': list(fig(ankle_r, t)), 'pitch': 0.0, 'yaw': yaw_r + turned(t)}
        else:
            s = (t - t2) / (T - t2)
            a, y, q = swing(fig(ankle_r, t), aR, yaw_r + turned(t), yR, 0.0, pR, s, 0.04)
            ik['leg.R'] = {'at': list(a), 'pitch': q, 'yaw': y}
        p['ik'] = ik
        tuck = {'arm.L': {'upper': (0.2, -0.05, -1.0), 'lower': (0.04, -1.0, 0.15)},
                'arm.R': {'upper': (-0.2, -0.05, -1.0), 'lower': (-0.04, -1.0, 0.15)}}
        p['aim'] = {}
        for limb in ('arm.L', 'arm.R'):
            p['aim'][limb] = {part: tuple(Vector(p0['aim'][limb][part]).normalized().lerp(Vector(tuck[limb][part]).normalized(), k))
                              for part in ('upper', 'lower')}
        return p

    return {
        'march': {'seconds': cycle, 'loop': True, 'sample': g.pose, 'travel': speed},
        'about_turn': {'seconds': T, 'loop': False, 'sample': turn_pose, 'turn': turned},
    }


def mirror_pose(p):
    """The same pose seen in a mirror across the figure's middle (left and right swapped)."""
    def side(name):
        return name.replace('.L', '.T').replace('.R', '.L').replace('.T', '.R')

    def vec(v):
        return [-v[0], v[1], v[2]]
    out = {}
    for k, v in p.items():
        if k == 'root_loc':
            out[k] = vec(v)
        elif k == 'look':
            out[k] = [v[0], -v[1]]
        elif k in ('ik', 'aim'):
            out[k] = {}
            for limb, d in v.items():
                m = {}
                for kk, vv in d.items():
                    if kk in ('at', 'pole', 'upper', 'lower'):
                        m[kk] = vec(vv)
                    elif kk == 'yaw':
                        m[kk] = -vv
                    elif kk == 'hand':
                        m[kk] = [vv[0], -vv[1], -vv[2]]
                    else:
                        m[kk] = vv
                out[k][side(limb)] = m
        else:
            out[side(k)] = [v[0], -v[1], -v[2]]
    return out


def hoister_clips(info):
    """Z1 hoisters (A14; Z2 borrows them) on the halyards (FlagDrillYardTimes ②): per aisle the crew's heave (Heave 0.6 s,
    the warning), then the haul (2.2 or 4.4 s, the rope taut), else the rope lies slack on the gravel.

    R1080 12-13 (user: "팔이 늘어나면서 이상해지고 ... 극 사실 주의로"): the old haul swung the arms by fixed angles from a
    rest with both fists at the chest, so the fists left the rope and the skin between them and the coat stretched. Now
    the work is done as a crew hauls with short arms: feet set fore and aft and dug in, both fists on the rope at belt
    height a little to the rope's side, arms nearly straight, and the pull comes from the legs and the back - the hips
    drop and go back, the body leans away from the load, then comes forward again while both hands slide up the rope to
    a new grip. Two heaves a 1.1 s loop (the crew's rhythm), so a 2.2 s haul is 2 loops and 4.4 s is 4.
    FlagDrillYardPeople.HalyardCrew plays them from the rope's clock and runs the drawn rope through the fists. Every
    clip comes twice, _R (the rope on the man's right) and _L (mirrored): a crew facing west has the rope on its right.
        slack_idle  4.0 s loop   at ease by the slack rope, breathing (also Z2's bridge crew)
        heave_R/L   0.6 s        the call: bend, take the rope, set the feet, sit back into the first pull
        haul_R/L    1.1 s loop   two heaves
        release_R/L 0.6 s        let the rope go and straighten up
    ('heave', 'haul', 'release' are the _R ones, as before.)

    R1080 12-17 (the user's Tripo A-pose remake, arms clear of the coat): the hands work the rope now. At ease the arms
    hang by the sides (hang_ik); on the call both hands go out and take the rope in front of the body, the left above
    and ahead, the right lower toward the right hip where the rope runs; each heave draws both fists down and back to
    the right hip as the body sits back, the reach slides them up and forward again for a new grip. The arms are two-bone
    solves to points in the figure's frame (the fists do not swim with the lean), so C#'s rope (HalyardCrew.Fist: the
    wrists) runs through real hands."""
    from fdy_clip_util import ankle_on, ease, hang_ik, mix
    from mathutils import Vector
    H = info.H
    k = H / 2.3                                             # the model's own size (the rules fit it at 2.3 m)

    def V(x, y, z):
        return Vector((x * k, y * k, z * k))

    # the grips on the rope (rope on the right): reach = up and forward, pull = down and back by the right hip
    reach = {'arm.L': {'at': list(V(0.02, -0.27, 1.13)), 'pole': [0.7, 0.4, -0.6]},
             'arm.R': {'at': list(V(-0.15, -0.29, 1.06)), 'pole': [-0.7, 0.4, -0.6]}}
    pull = {'arm.L': {'at': list(V(-0.04, -0.13, 1.00)), 'pole': [0.7, 0.5, -0.5]},
            'arm.R': {'at': list(V(-0.21, -0.03, 0.96)), 'pole': [-0.7, 0.6, -0.4]}}
    hang = {'arm.L': hang_ik(info, '.L'), 'arm.R': hang_ik(info, '.R')}

    def arms(a, b, s):
        return {limb: {kk: [mix(x, y, s) for x, y in zip(a[limb][kk], b[limb][kk])] for kk in a[limb]} for limb in a}

    # the stance, rope on the right: left foot forward, heel dug in (toe up), the right back and turned out
    ank_l = ankle_on(info, '.L', 'heel', V(0.10, -0.13, 0.0), 14.0, 6.0)
    ank_r = ankle_on(info, '.R', 'heel', V(-0.10, 0.20, 0.0), 0.0, -24.0)
    # at ease: feet under the hips
    idle_l = ankle_on(info, '.L', 'heel', V(0.075, 0.05, 0.0), 0.0, 6.0)
    idle_r = ankle_on(info, '.R', 'heel', V(-0.075, 0.05, 0.0), 0.0, -6.0)

    def haul_pose(b):
        """b 0 the reach (up and forward over the feet, both hands up the rope) .. 1 the full heave (sat back, leaning
        away from the load, the fists drawn down to the right hip)."""
        ik = {'leg.L': {'at': list(ank_l), 'pitch': 14.0, 'yaw': 6.0},
              'leg.R': {'at': list(ank_r), 'pitch': 0.0, 'yaw': -24.0}}
        ik.update(arms(reach, pull, b))
        return {'root_loc': list(V(0.0, mix(0.02, 0.11, b), mix(-0.05, -0.12, b))),
                'hips': [mix(-3.0, -16.0, b), 0.0, -mix(4.0, 8.0, b)],
                'spine': [mix(1.0, 3.0, b), 0.0, -2.0],
                'chest': [mix(4.0, 7.0, b), 0.0, -mix(3.0, 8.0, b)],
                'look': [mix(8.0, 0.0, b), 0.0],
                'ik': ik}

    def haul(t):
        """Two heaves in 1.1 s: each the reach (.35 of it) then the pull."""
        h = (t / 0.55) % 1.0
        b = 1.0 - ease(h / 0.35) if h < 0.35 else ease((h - 0.35) / 0.65)
        return haul_pose(b)

    def idle(t):
        w = math.sin(2 * math.pi * t / 4.0)
        return {'root_loc': list(V(0.006 * w, 0.0, -0.004 + 0.003 * math.sin(4 * math.pi * t / 4.0))),
                'hips': [0.0, 0.8 * w, 0.0],
                'chest': [-1.5 * math.sin(2 * math.pi * t / 4.0 + 1.0), -0.8 * w, 0.0],
                'look': [2.0, 4.0 * math.sin(2 * math.pi * t / 8.0)],
                'ik': dict({'leg.L': {'at': list(idle_l), 'pitch': 0.0, 'yaw': 6.0},
                            'leg.R': {'at': list(idle_r), 'pitch': 0.0, 'yaw': -6.0}}, **hang)}

    i0, h1 = idle(0.0), haul(0.0)

    def blend(a, b, s):
        out = {}
        for key in set(a) | set(b):
            va, vb = a.get(key), b.get(key)
            if key == 'ik':
                out[key] = {limb: {kk: ([mix(x, y, s) for x, y in zip(va[limb][kk], vb[limb][kk])]
                                        if isinstance(va[limb][kk], list) else mix(va[limb][kk], vb[limb][kk], s))
                                   for kk in va[limb]} for limb in va}
            else:
                va = va or [0.0] * len(vb)
                vb = vb or [0.0] * len(va)
                out[key] = [mix(x, y, s) for x, y in zip(va, vb)]
        return out

    def step(p, s, a0, a1, y0, y1, q0, q1, lift):
        """A foot lifted, carried and set down over s 0..1 (it leaves and lands; it never slides)."""
        e = ease(min(max((s - 0.1) / 0.8, 0.0), 1.0))
        a = a0.lerp(a1, e)
        a.z += lift * k * math.sin(math.pi * min(max(s, 0.0), 1.0)) ** 0.7
        return {'at': list(a), 'pitch': mix(q0, q1, e), 'yaw': mix(y0, y1, e)}

    def heave(t):
        """0.6 s, the call: the left foot steps forward and digs its heel in, the right slides back and turns out, the
        man sinks and sits back into the first pull (ends on the haul's first pose)."""
        s = t / 0.6
        low = haul_pose(0.3)
        low['root_loc'][2] -= 0.03 * k
        low['hips'][0] += 8.0
        p = blend(i0, low, ease(s / 0.5)) if s < 0.5 else blend(low, h1, ease((s - 0.5) / 0.5))
        p['ik'].update({'leg.L': step(p, s / 0.55, Vector(i0['ik']['leg.L']['at']), ank_l, 6.0, 6.0, 0.0, 14.0, 0.06),
                        'leg.R': step(p, (s - 0.3) / 0.5, Vector(i0['ik']['leg.R']['at']), ank_r, -6.0, -24.0, 0.0, 0.0,
                                      0.04)})
        return p

    def release(t):
        """0.6 s: the rope let go, the man straightens up and brings his feet back under him."""
        s = t / 0.6
        p = blend(h1, i0, ease(s))
        p['ik'].update({'leg.R': step(p, s / 0.5, ank_r, Vector(i0['ik']['leg.R']['at']), -24.0, -6.0, 0.0, 0.0, 0.04),
                        'leg.L': step(p, (s - 0.4) / 0.55, ank_l, Vector(i0['ik']['leg.L']['at']), 6.0, 6.0, 14.0, 0.0,
                                      0.05)})
        return p

    def m(f):
        return lambda t: mirror_pose(f(t))

    clips = {'slack_idle': {'seconds': 4.0, 'loop': True, 'sample': idle}}
    for name, f, sec, loop in (('heave', heave, 0.6, False), ('haul', haul, 1.1, True), ('release', release, 0.6, False)):
        clips[name + '_R'] = {'seconds': sec, 'loop': loop, 'sample': f}
        clips[name + '_L'] = {'seconds': sec, 'loop': loop, 'sample': m(f)}
        clips[name] = {'seconds': sec, 'loop': loop, 'sample': f}
    return clips


def instructor_clips(info):
    """The Z1 drill instructor (A15; Z2 and the knight stables borrow him) on the balcony (FlagDrillYardTimes.Instructor,
    DrillInstructor): 0 the white flag up while the blocks march (0 .. 8.6 s), 1 the red one up for the warning (8.6 ..
    9.6 s), 2 the about turn (9.6 .. 10.2 s). The model holds a pole high in its right fist (the white) and one out low in
    its left (the red). 'drill_cycle' is the whole 10.2 s round; FlagDrillYardPeople plays it from the clock (t mod 10.2).

    R1080 12-13 ("극 사실"): the right pole beats the recruits' step - a short drop of the fist on every left heel strike
    of the march (0.6 s a pace, the recruits' clip) - while he breathes, shifts his weight and watches the parade below
    (head down, turning slowly with the blocks). At the warning the left arm swings the red pole up overhead and holds it,
    chest out, chin up (the call); on the about turn both poles chop down forward together (the word of command) and come
    back to the carry by 10.2. The poles stay upright in his fists ("hold") whatever the arms do, except in the chop."""
    from fdy_clip_util import ease, mix
    from mathutils import Vector
    J, feet = info.J, info.feet
    rest = {s: ((J['elbow' + s] - J['shoulder' + s]).normalized(), (J['wrist' + s] - J['elbow' + s]).normalized())
            for s in ('.L', '.R')}
    # the red pole up: the upper arm only a little over level, the forearm straight up (R1080 12-13: lifted 25 degrees the
    # upper arm drew the sleeve's underside, fused to his flank, down to the waist like a sheet)
    up_l = (Vector((0.95, -0.12, 0.12)).normalized(), Vector((0.05, -0.1, 1.0)).normalized())
    chop_l = (Vector((0.25, -0.8, -0.45)).normalized(), Vector((0.1, -1.0, -0.15)).normalized())
    chop_r = (Vector((-0.25, -0.8, -0.35)).normalized(), Vector((-0.1, -1.0, -0.05)).normalized())
    legs = {'leg' + s: {'at': list(J['ankle' + s]), 'pitch': feet[s]['s0'], 'yaw': 0.0} for s in ('.L', '.R')}

    def arm(r0, r1, w):
        return {'upper': tuple(r0[0].lerp(r1[0], w).normalized()), 'lower': tuple(r0[1].lerp(r1[1], w).normalized())}

    def beat(u):
        """1 on each left heel strike of the march (u 0.492 + 0.6 n), a smooth bump; nothing after 8.6."""
        if u > 8.7:
            return 0.0
        ph = ((u - 0.492) / 0.6) % 1.0
        d = ph if ph < 0.5 else ph - 1.0
        return math.exp(-(d / 0.13) ** 2) * (1.0 - ease((u - 8.45) / 0.25))

    def pose(t):
        u = t % 10.2
        v = beat(u)
        warn = ease((u - 8.6) / 0.25) if u < 9.6 else 1.0 - ease((u - 9.6) / 0.12)
        chop = ease((u - 9.6) / 0.15) if u < 9.9 else 1.0 - ease((u - 9.9) / 0.3)
        if u < 9.6:
            chop = 0.0
        shout = warn * (1.0 - ease((u - 9.0) / 0.4)) if u < 9.6 else 0.0
        breath = math.sin(2 * math.pi * u / 3.4)
        sway = math.sin(2 * math.pi * u / 10.2)
        p = {'root_loc': [0.008 * sway, 0.0, -0.004 * chop],
             'hips': [2.0 * chop, 0.6 * sway, 0.0],
             'spine': [-1.0 * warn + 3.0 * chop, 0.0, 0.0],
             'chest': [-1.2 * breath - 3.0 * warn + 6.0 * chop + 1.5 * v, -0.6 * sway, 2.0 * warn],
             'look': [mix(mix(5.0, -6.0, shout), 10.0, chop), mix(10.0 * sway, 0.0, max(warn, chop))],
             'ik': dict(legs)}
        lift = warn * (1.0 - chop)
        p['aim'] = {'arm.L': arm(rest['.L'], up_l, lift) if chop == 0.0 else arm(up_l if u < 9.9 else rest['.L'], chop_l, chop),
                    'arm.R': arm(rest['.R'], chop_r, chop)}
        if chop == 0.0:                                     # the beat: the fist drops a little on the accent
            p['aim']['arm.R'] = arm(rest['.R'], (Vector((-0.55, -0.2, -0.05)).normalized(),
                                                 Vector((-0.35, -0.5, 0.75)).normalized()), 0.12 * v)
        p['hold'] = {'hand.L': [70.0 * chop, 0.0, 0.0], 'hand.R': [8.0 * v + 70.0 * chop, 0.0, 0.0]}
        return p

    return {'drill_cycle': {'seconds': 10.2, 'loop': True, 'sample': pose}}
