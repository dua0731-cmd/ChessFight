"""Knight stables zone 3, R1072 (12-13): rig a zone-3 person with the flag yard's rig and give it in-place clips.

    blender -b --factory-startup --python z3_r1072_rig.py -- people/<asset> [fdy_rig's options]

The skeleton, weights, export and preview pictures are ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py's (not changed);
this file only adds the stables' clip sets to its CLIP_SETS and runs it, so the flag yard's files stay that zone's own.
The model's <asset>.json "rig" key names the set ("clips": "groom") and its joints.

The groom (KS groom, on the wing-end tower over the tack wall; the C#'s TackWall moves the pole and the straps, the man
only stands there): 'idle' is what KnightStablesDressing plays, a 9 s loop - he breathes, his weight shifts, he looks
along the wall and down at it, and once a loop beckons the runners on with his right hand; 'work' is the sheet's pose
(both forearms held forward, hands open) with a small give; 'wave' is the beckon alone. In place: C# never moves him.
"""
import math
import os
import sys

RIG = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', 'FlagDrillYard', 'Rig'))
sys.path.insert(0, RIG)
import fdy_rig  # noqa: E402

FPS = 30
TAU = 2 * math.pi


def _sample(seconds, pose_at):
    n = max(1, round(seconds * FPS))
    keys = [(i / FPS, pose_at(i / FPS)) for i in range(n)] + [(n / FPS, pose_at(0.0))]
    return {'seconds': n / FPS, 'loop': True, 'keys': keys}


def _bump(t, a, b, ramp):
    """0 outside a..b, 1 inside, eased over `ramp` seconds at each end."""
    if t <= a or t >= b:
        return 0.0
    u = min((t - a) / ramp, (b - t) / ramp, 1.0)
    return u * u * (3 - 2 * u)


def _add(*poses):
    out = {}
    for p in poses:
        for k, v in p.items():
            if k in out:
                out[k] = [x + y for x, y in zip(out[k], v)]
            else:
                out[k] = list(v)
    return out


def _scale(pose, k):
    return {b: [c * k for c in v] for b, v in pose.items()}


# the arms a little closer to the body than the A-ish rest, elbows soft (y about the figure's back axis: + brings the
# left arm in, - the right)
STAND = {'upper_arm.L': [4, 9, 0], 'upper_arm.R': [4, -9, 0], 'forearm.L': [-14, 0, 0], 'forearm.R': [-14, 0, 0]}
# the sheet's pose: forearms forward at the waist, hands open
WORK = {'upper_arm.L': [-12, 10, 0], 'upper_arm.R': [-12, -10, 0], 'forearm.L': [-62, 0, 10], 'forearm.R': [-62, 0, -10],
        'hand.L': [-10, 0, 0], 'hand.R': [-10, 0, 0]}


def groom_clips():
    def breath(t, period=4.5):
        b = math.sin(TAU * t / period)
        return {'chest': [-1.6 * b, 0, 0], 'neck': [0.6 * b, 0, 0], 'upper_arm.L': [0, -1.0 * b, 0], 'upper_arm.R': [0, 1.0 * b, 0]}

    def beckon(t, t0):
        """The right arm comes up forward and the hand waves twice toward him, from t0 for 2.2 s."""
        k = _bump(t, t0, t0 + 2.2, 0.45)
        if k == 0:
            return {}
        w = math.sin(TAU * 1.6 * (t - t0))
        return _scale({'upper_arm.R': [-48, -14, 0], 'forearm.R': [-38 - 26 * w, 0, 0], 'hand.R': [-20 - 15 * w, 0, 0],
                       'chest': [0, 0, -4], 'head': [-2, 0, -6]}, k)

    def idle(t):
        sway = math.sin(TAU * t / 9.0)
        look = (18 * _bump(t, 0.8, 3.0, 0.7) - 22 * _bump(t, 5.6, 7.8, 0.7))        # along the wall, one way then the other
        down = 6 + 5 * _bump(t, 1.2, 2.6, 0.5)
        return _add(STAND, breath(t), beckon(t, 3.3),
                    {'hips': [0, 1.5 * sway, 0], 'spine': [0, -1.0 * sway, 0], 'chest': [0, -0.6 * sway, 0],
                     'head': [down, 0, look]})

    def work(t):
        g = math.sin(TAU * t / 2.0)
        return _add(WORK, breath(t, 3.0), {'forearm.L': [-6 * g, 0, 0], 'forearm.R': [6 * g, 0, 0], 'head': [5, 0, 0]})

    def wave(t):
        return _add(STAND, breath(t), beckon(t, 0.1))

    return {'idle': _sample(9.0, idle), 'work': _sample(4.0, work), 'wave': _sample(2.4, wave)}


# The horse masters (KS horse master x2, at the gatehouse end of the bridge, from the user's Tripo models via
# z3_r1072_masters.py): their rest is Tripo's A-pose (arms about 40 degrees out), so the stance brings the arms down
# along the coat. 'idle' is what the dressing plays (8 s): breath, weight, a look east along the bridge at the runners
# coming and back west to the gate; the man then points the way out (his right arm, west = the figure's right as he
# faces south, at the north post), the woman waves them on with her raised left hand. 'point' / 'cheer' are the gestures alone.
M_STAND = {'upper_arm.L': [3, 30, 0], 'upper_arm.R': [3, -30, 0], 'forearm.L': [-10, 4, 0], 'forearm.R': [-10, -4, 0],
           'hand.L': [0, 6, 0], 'hand.R': [0, -6, 0]}


def _master_base(t, period):
    b = math.sin(TAU * t / 4.0)
    sway = math.sin(TAU * t / period)
    look = 28 * _bump(t, 0.6, 2.8, 0.7) - 18 * _bump(t, 3.4, 6.6, 0.7)     # + to the left = east, the runners' way in
    return {'chest': [-1.5 * b, 0, 0], 'neck': [0.5 * b, 0, 0], 'upper_arm.L': [0, -1.0 * b, 0], 'upper_arm.R': [0, 1.0 * b, 0],
            'hips': [0, 1.4 * sway, 0], 'spine': [0, -0.9 * sway, 0], 'head': [3, 0, look]}


def _point(t, t0, length=2.6):
    """The right arm comes up and points out to the figure's right (the gate, west), held, then down."""
    k = _bump(t, t0, t0 + length, 0.55)
    if k == 0:
        return {}
    j = math.sin(TAU * 1.2 * (t - t0))
    return _scale({'upper_arm.R': [-55, 32 + 2 * j, -38], 'forearm.R': [-12, 0, 0], 'hand.R': [-6, 0, 0],
                   'chest': [0, 0, -8], 'head': [0, 0, -30]}, k)


def _cheer(t, t0, length=2.6):
    """The left upper arm comes up forward to the shoulder, the forearm stands up and waves side to side (come on!) -
    kept under the shoulder line: raised higher, the Tripo shell's armpit pulls long strips out of the jacket's side."""
    k = _bump(t, t0, t0 + length, 0.5)
    if k == 0:
        return {}
    w = math.sin(TAU * 1.8 * (t - t0))
    return _scale({'upper_arm.L': [-55, -12, 10], 'forearm.L': [-95, 0, 18 * w], 'hand.L': [-10, 0, 10 * w],
                   'chest': [0, 0, 4], 'head': [-3, 0, 12]}, k)


def master_man_clips():
    def idle(t):
        return _add(M_STAND, _master_base(t, 8.0), _point(t, 4.4))

    def point(t):
        return _add(M_STAND, _master_base(0.0, 8.0), _point(t, 0.1, 2.8))

    return {'idle': _sample(8.0, idle), 'point': _sample(3.0, point)}


def master_woman_clips():
    def idle(t):
        return _add(M_STAND, _master_base(t + 2.0, 8.0), _cheer(t, 4.0))

    def cheer(t):
        return _add(M_STAND, _master_base(0.0, 8.0), _cheer(t, 0.1, 2.8))

    return {'idle': _sample(8.0, idle), 'cheer': _sample(3.0, cheer)}


fdy_rig.CLIP_SETS['groom'] = groom_clips
fdy_rig.CLIP_SETS['master_man'] = master_man_clips
fdy_rig.CLIP_SETS['master_woman'] = master_woman_clips

if __name__ == '__main__':
    fdy_rig.main()
