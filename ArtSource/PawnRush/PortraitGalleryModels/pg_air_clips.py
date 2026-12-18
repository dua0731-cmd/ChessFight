"""G3 / G4 / G5's own motions on pg-floor's rig (pg-air, 2026-12-13; the user "기물에 리깅을 넣어서 자연스럽게
애니메이션을 넣어", then "기물 애니메이션을 다듬어서 더 사실적이게 움직이게"). pg_rig.py adds them to the bodies' base
clips (ZONE_CLIPS); by hand:

    blender -b --factory-startup --python pg_rig.py -- bishop_restorer rook_storekeeper knight_worker rook_worker

Poses are degrees about the figure's own axes added to the rest pose it was made in (arms bent forward holding):
x its left (+x tips a bone that points up forward, swings one that hangs down back: thigh -26 is a step forward),
y back (+y rolls the top toward its left), z up (+z turns its front toward its left). PortraitGalleryDressing.MotionAir.cs
plays them on the obstacle clock and lays the plank's balance and the brush on top in code.

  bucket_walk  the restorer's walk with a full bucket in each hand: shoulders pulled down, arms held off the body,
               a heavier step with more hip roll and the body over the foot that bears, the buckets swinging late
               (1 s = two steps of 0.35 m, the base walk's length, so PortraitGalleryPerson.Walk matches the metres)
  brush        painting the portrait below with the long brush, the whole arm: ready (arm up, weight back), the stroke
               down (chest and hips follow), lifting off with a turn of the wrist, a second short dab, back (2.5 s =
               the clock's stop at each end; the head follows late)
  pull         the store keeper hooking the rack and drawing it out of its bay: reach and hook (0.3 s, before it
               moves), plant the feet, lean back with the weight on the back leg while it slides (to 2.3 s), the jolt
               as it stops (pulled a step forward), settling (2.9 s; held)
  push         the same home: weight onto the front leg, leaning into the pole while it slides, the rebound as it
               stops, standing (2.9 s; held)
  raise        a crew's worker between boards: a breath out and a shake of the hands from the last one, then reaching
               up to the board on the beam (0.6 s = the warning; held)
  take         the board's weight arriving: the knees give, the back braces, up again (0.5 s = the lift; held)
  hold_up      holding it over the head while it swings over, adjusting the grip (0.8 s, looped)
  set_down     bringing it down onto its slot, letting go and the hands dropping with a shake (0.6 s = the lay; held)

R1083 12-16 (the user: "붓을 칠하는 동작 실제 손 위치" · "3번 째 사진 기물도 그냥 만세 하는 느낌이야 ... 목적과 역할을
부여해 더 실사 적인 애니메이션을 만들어"): the hands are put on what they hold in code (PortraitGalleryReach); these
clips give the body under them.
  paint_stop   the restorer at each end of the plank (2.5 s = the clock's stop; held): turning to the edge, bending to
               dip the brush in the bucket at her feet, up again and leaning out over the edge, two strokes down the
               portrait below (the body going down with each), upright again for the walk. The walk itself is the base
               walk now: the brush rides on her shoulder and the buckets stay at the plank's ends.
  raise .. set_down (the crews' workers, again): each works a hook pole (PortraitGalleryDressing.MotionAir places it on
               the board's edge): planting the feet and looking up to hook the board (raise), heaving it off the beam
               with the knees and the back (take), guiding it over with the weight going side to side (hold_up),
               easing it down and standing up as the hook comes off (set_down). No hands over the head, no shake.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "FlagDrillYard", "Rig"))
import fdy_rig as F   # noqa: E402,F401  (the form's home; the clips are built by hand below)


def _mix(*poses):
    """Poses added together (bone by bone, axis by axis)."""
    out = {}
    for p in poses:
        for b, v in p.items():
            o = out.get(b, [0, 0, 0])
            out[b] = [o[i] + v[i] for i in range(3)]
    return out


def _clip(seconds, keys, loop):
    return {"seconds": seconds, "loop": loop, "keys": keys}


def restorer_clips():
    # carrying: shoulders down, upper arms off the body, a little forward lean
    carry = {"shoulder.L": [0, 7, 0], "shoulder.R": [0, -7, 0], "upper_arm.L": [4, -9, 0], "upper_arm.R": [4, 9, 0],
             "forearm.L": [-6, 0, 0], "forearm.R": [-6, 0, 0], "chest": [4, 0, 0], "head": [-3, 0, 0]}

    def step(a, b, roll, swing):
        # foot `a` forward bearing, the body over it, the buckets swinging back from it a beat late
        return _mix(carry, {"thigh" + a: [-24, 0, 0], "shin" + a: [18, 0, 0], "foot" + a: [6, 0, 0],
                            "thigh" + b: [16, 0, 0], "shin" + b: [10, 0, 0], "foot" + b: [-10, 0, 0],
                            "hips": [0, roll, -4 * swing], "spine": [0, -roll * .5, 0], "chest": [0, -roll * .6, 5 * swing],
                            "upper_arm.L": [5 * swing, 0, 0], "upper_arm.R": [-5 * swing, 0, 0],
                            "head": [0, roll * .4, -2 * swing], "root_loc": [0, 0, -.015]})

    def passing(a, swing):
        # the free foot `a` passing under, the body up over the bearing leg
        return _mix(carry, {"thigh" + a: [-12, 0, 0], "shin" + a: [36, 0, 0], "hips": [0, 0, -2 * swing],
                            "chest": [2, 0, 2 * swing], "upper_arm.L": [-2 * swing, 0, 0], "upper_arm.R": [2 * swing, 0, 0],
                            "root_loc": [0, 0, .012]})

    walk = [(0.0, step(".L", ".R", 5, 1)), (0.25, passing(".R", 1)), (0.5, step(".R", ".L", -5, -1)),
            (0.75, passing(".L", -1)), (1.0, step(".L", ".R", 5, 1))]

    # the stroke: the right arm (the brush's) and the body behind it; the head reaches each pose a key late
    ready = {"upper_arm.R": [-52, 6, -6], "forearm.R": [26, 0, 0], "hand.R": [-12, 0, 0], "chest": [-5, 0, 8],
             "hips": [-2, 0, 4], "upper_arm.L": [-8, -12, 0], "thigh.R": [6, 0, 0], "shin.R": [6, 0, 0]}
    stroke = {"upper_arm.R": [-18, 8, -12], "forearm.R": [8, 0, 0], "hand.R": [14, 0, 0], "chest": [12, 0, -10],
              "spine": [4, 0, -4], "hips": [5, 0, -4], "upper_arm.L": [-14, -18, 0], "thigh.L": [-8, 0, 0],
              "shin.L": [14, 0, 0], "thigh.R": [-4, 0, 0], "shin.R": [10, 0, 0], "root_loc": [0, 0, -.03]}
    lift = {"upper_arm.R": [-42, 10, -8], "forearm.R": [22, 0, 0], "hand.R": [-20, 0, 0], "chest": [5, 0, -4],
            "hips": [2, 0, -2], "upper_arm.L": [-10, -14, 0], "root_loc": [0, 0, -.01]}
    dab = {"upper_arm.R": [-30, 8, -10], "forearm.R": [12, 0, 0], "hand.R": [10, 0, 0], "chest": [8, 0, -6],
           "hips": [3, 0, -2], "upper_arm.L": [-12, -16, 0], "root_loc": [0, 0, -.02]}

    def look(pitch, yaw):
        return {"head": [pitch, 0, yaw], "neck": [pitch * .3, 0, yaw * .3]}
    brush = [(0.0, _mix(ready, look(6, -4))), (0.35, _mix(ready, look(10, -6))),
             (0.95, _mix(stroke, look(8, -6))), (1.15, _mix(stroke, look(18, -12))),
             (1.45, _mix(lift, look(16, -10))), (1.75, _mix(ready, look(10, -6))),
             (2.0, _mix(dab, look(12, -8))), (2.25, _mix(lift, look(14, -9))), (2.5, _mix(ready, look(6, -4)))]
    # R1083 12-16: the stop at each end with the brush in both hands (the arms are put on the brush in code; these are
    # where they start from: forward and down, the elbows by the sides)
    hold = {"upper_arm.L": [-30, -4, 0], "upper_arm.R": [-30, 4, 0], "forearm.L": [24, 0, 0], "forearm.R": [24, 0, 0]}
    upright = _mix(hold, {"chest": [2, 0, 0], "head": [4, 0, 0]})
    turn_to = _mix(hold, {"chest": [5, 0, 4], "hips": [0, 0, 3], "head": [10, 0, 2], "thigh.R": [-6, 0, 0], "shin.R": [8, 0, 0]})
    dip = _mix(hold, {"hips": [6, 0, 0], "spine": [8, 0, 0], "chest": [12, 0, 0], "neck": [4, 0, 0], "head": [14, 0, 0],
                      "thigh.L": [-16, 0, 0], "thigh.R": [-22, 0, 0], "shin.L": [28, 0, 0], "shin.R": [34, 0, 0],
                      "foot.L": [-12, 0, 0], "foot.R": [-12, 0, 0], "root_loc": [0, 0, -.07]})
    stir = _mix(dip, {"chest": [2, 0, 3], "hips": [0, 0, -2]})
    rise = _mix(hold, {"spine": [4, 0, 0], "chest": [6, 0, 0], "head": [8, 0, 0], "root_loc": [0, 0, -.01]})
    # leaning out over the edge: the right leg forward and bent, the left behind, the body over the front foot
    lean = _mix(hold, {"hips": [5, 0, 0], "spine": [5, 0, 0], "chest": [9, 0, 0], "neck": [4, 0, 0], "head": [16, 0, 0],
                       "thigh.R": [-18, 0, 0], "shin.R": [22, 0, 0], "foot.R": [-4, 0, 0], "thigh.L": [8, 0, 0],
                       "shin.L": [6, 0, 0], "foot.L": [-8, 0, 0], "root_loc": [0, 0, -.04]})
    down = _mix(lean, {"hips": [3, 0, 0], "spine": [3, 0, 0], "chest": [5, 0, -3], "head": [5, 0, -2],
                       "thigh.R": [-6, 0, 0], "shin.R": [12, 0, 0], "thigh.L": [-4, 0, 0], "shin.L": [8, 0, 0],
                       "root_loc": [0, 0, -.03]})
    down2 = _mix(down, {"chest": [0, 0, 6], "head": [0, 0, 4], "hips": [0, 0, 2]})
    paint_stop = [(0.0, upright), (0.45, turn_to), (0.75, dip), (0.9, stir), (1.05, rise), (1.35, lean),
                  (1.62, down), (1.82, lean), (2.02, down2), (2.2, lean), (2.5, upright)]
    return {"bucket_walk": _clip(1.0, walk, True), "brush": _clip(2.5, brush, True),
            "paint_stop": _clip(2.5, paint_stop, False)}


def keeper_clips():
    # the hook pole in the right hand; the left hand steadies it lower down. The rack is in front of him.
    stand = {}
    reach = {"upper_arm.R": [-54, 0, 6], "forearm.R": [16, 0, 0], "upper_arm.L": [-40, -6, 0], "forearm.L": [24, 0, 0],
             "chest": [14, 0, 6], "spine": [4, 0, 0], "hips": [4, 0, 4], "head": [-6, 0, 4],
             "thigh.R": [-20, 0, 0], "shin.R": [18, 0, 0], "thigh.L": [8, 0, 0], "root_loc": [0, 0, -.03]}
    hooked = _mix(reach, {"hand.R": [12, 0, 0], "forearm.R": [10, 0, 0]})
    # braced: front (right) leg forward and bent, back (left) leg straight behind, the body leaning back
    brace = {"thigh.R": [-28, 0, 0], "shin.R": [26, 0, 0], "foot.R": [6, 0, 0], "thigh.L": [18, 0, 0], "shin.L": [4, 0, 0],
             "foot.L": [-14, 0, 0], "root_loc": [0, 0, -.05]}
    lean_back = _mix(brace, {"hips": [-8, 0, -4], "spine": [-6, 0, 0], "chest": [-12, 0, -6], "head": [10, 0, -2],
                             "upper_arm.R": [-38, 0, 0], "forearm.R": [42, 0, 0], "hand.R": [6, 0, 0],
                             "upper_arm.L": [-30, -4, 0], "forearm.L": [40, 0, 0]})
    heave = _mix(lean_back, {"chest": [-5, 0, -3], "spine": [-3, 0, 0], "upper_arm.R": [6, 0, 0], "root_loc": [0, 0, -.015]})
    jolt = _mix(brace, {"hips": [6, 0, 0], "spine": [5, 0, 0], "chest": [10, 0, 2], "head": [-8, 0, 0],
                        "upper_arm.R": [-50, 0, 2], "forearm.R": [22, 0, 0], "upper_arm.L": [-36, -4, 0], "forearm.L": [30, 0, 0]})
    drawn = {"upper_arm.R": [-30, 0, -4], "forearm.R": [40, 0, 0], "upper_arm.L": [-20, -4, 0], "forearm.L": [30, 0, 0],
             "chest": [-3, 0, -4], "head": [2, 0, -2], "thigh.R": [-8, 0, 0], "shin.R": [8, 0, 0]}
    pull = [(0.0, stand), (0.3, reach), (0.42, hooked), (0.65, _mix(hooked, brace, {"chest": [-4, 0, 0]})),
            (1.0, lean_back), (1.6, heave), (2.3, lean_back), (2.42, jolt), (2.62, _mix(drawn, {"chest": [-4, 0, 0]})),
            (2.9, drawn)]
    # pushing: weight forward onto the front leg, the back leg driving
    drive = {"thigh.R": [-30, 0, 0], "shin.R": [34, 0, 0], "foot.R": [8, 0, 0], "thigh.L": [24, 0, 0], "shin.L": [6, 0, 0],
             "foot.L": [-18, 0, 0], "root_loc": [0, 0, -.06]}
    lean_in = _mix(drive, {"hips": [10, 0, 2], "spine": [8, 0, 0], "chest": [16, 0, 4], "head": [-12, 0, 2],
                           "upper_arm.R": [-54, 0, 4], "forearm.R": [10, 0, 0], "upper_arm.L": [-48, -4, 0],
                           "forearm.L": [14, 0, 0]})
    shove = _mix(lean_in, {"chest": [4, 0, 2], "spine": [3, 0, 0], "upper_arm.R": [-4, 0, 0], "root_loc": [0, 0, -.015]})
    rebound = _mix(drive, {"hips": [-2, 0, 0], "chest": [-4, 0, -2], "head": [6, 0, 0], "upper_arm.R": [-44, 0, 0],
                           "forearm.R": [24, 0, 0], "upper_arm.L": [-34, -4, 0], "forearm.L": [24, 0, 0]})
    push = [(0.0, drawn), (0.3, _mix(drawn, drive, {"chest": [6, 0, 0], "hips": [4, 0, 0]})), (0.7, lean_in),
            (1.4, shove), (2.3, lean_in), (2.42, rebound), (2.65, _mix(stand, {"chest": [-3, 0, 0], "head": [3, 0, 0]})),
            (2.9, stand)]
    return {"pull": _clip(2.9, pull, False), "push": _clip(2.9, push, False)}


def worker_clips():
    # R1083 12-16 (the user: "그냥 만세 하는 느낌이야"): each worker works a hook pole held in both hands (put on it in code,
    # the pole's hook on the board's near edge); the clips give the body: the feet set apart (the right one back), the
    # arms forward and down by the sides as a start, the head up at the board.
    stance = {"thigh.R": [10, 0, 0], "shin.R": [6, 0, 0], "foot.R": [-6, 0, 0], "thigh.L": [-8, 0, 0], "shin.L": [8, 0, 0],
              "upper_arm.L": [-34, -4, 0], "upper_arm.R": [-34, 4, 0], "forearm.L": [28, 0, 0], "forearm.R": [28, 0, 0]}
    look_up = {"neck": [-6, 0, 0], "head": [-16, 0, 0], "chest": [-4, 0, 0]}
    ready = _mix(stance, {"head": [-6, 0, 0], "chest": [-2, 0, 0]})
    hook = _mix(stance, look_up, {"root_loc": [0, 0, .01]})
    # the heave: down into the knees and the hips, then up through them, the chest going back under the weight
    crouch = _mix(stance, look_up, {"thigh.L": [-16, 0, 0], "thigh.R": [-16, 0, 0], "shin.L": [30, 0, 0], "shin.R": [30, 0, 0],
                                    "foot.L": [-14, 0, 0], "foot.R": [-14, 0, 0], "hips": [8, 0, 0], "chest": [-2, 0, 0],
                                    "root_loc": [0, 0, -.07]})
    heave = _mix(stance, look_up, {"chest": [-8, 0, 0], "spine": [-4, 0, 0], "head": [-6, 0, 0], "foot.L": [-6, 0, 0],
                                   "foot.R": [-6, 0, 0], "root_loc": [0, 0, .02]})
    braced = _mix(stance, look_up, {"thigh.L": [-6, 0, 0], "thigh.R": [-6, 0, 0], "shin.L": [10, 0, 0], "shin.R": [10, 0, 0],
                                    "chest": [-4, 0, 0], "root_loc": [0, 0, -.02]})
    # guiding it over: the weight onto one foot and the other, the body turning a little after it
    guide_l = _mix(braced, {"hips": [0, 4, 4], "chest": [0, -2, 6], "head": [0, 0, 6], "thigh.L": [-6, 0, 0], "shin.L": [8, 0, 0]})
    guide_r = _mix(braced, {"hips": [0, -4, -4], "chest": [0, 2, -6], "head": [0, 0, -6], "thigh.R": [-6, 0, 0], "shin.R": [8, 0, 0]})
    # easing it down: the knees give as it goes, then up straight as the hook comes away
    ease = _mix(stance, {"thigh.L": [-12, 0, 0], "thigh.R": [-12, 0, 0], "shin.L": [20, 0, 0], "shin.R": [20, 0, 0],
                         "hips": [6, 0, 0], "chest": [4, 0, 0], "head": [-8, 0, 0], "root_loc": [0, 0, -.05]})
    free = _mix(ready, {"chest": [-3, 0, 0], "head": [-2, 0, 0]})
    return {
        "raise": _clip(0.6, [(0.0, free), (0.25, ready), (0.5, hook), (0.6, hook)], False),
        "take": _clip(0.5, [(0.0, hook), (0.14, crouch), (0.34, heave), (0.5, braced)], False),
        "hold_up": _clip(0.8, [(0.0, braced), (0.2, guide_l), (0.5, guide_r), (0.8, braced)], True),
        "set_down": _clip(0.6, [(0.0, braced), (0.25, ease), (0.45, _mix(ease, {"head": [4, 0, 0]})), (0.6, free)], False),
    }


def air_clips():
    out = {}
    out.update(restorer_clips())
    out.update(keeper_clips())
    out.update(worker_clips())
    return out
