"""pg_rig.py - the royal portrait gallery's people with bones and action clips (pg-floor, 2026-12-13; the user: "기물에
리깅을 넣어서 자연스럽게 애니메이션을 넣어"). The flag drill yard's way (ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py,
R1088): its 21-bone armature, its capsule weights and its pose keys are used as a module; this file only knows the
gallery's bodies (where their joints are) and the gallery's base clips. Never the banquet hall's dolls.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python pg_rig.py -- [body ...]
            [--clips <module>:<function>] [--frames 5] [--preview 0|1]

<body> is one or more of BODIES (default: all). For each it writes
    Assets/Resources/PortraitGallery/Models/People/pg_rig_<body>_rigged.fbx   the mesh skinned to the armature, one take
            per clip (Unity: Legacy, every clip looping - PawnRushEditor/PortraitGalleryModelImport.cs; play them with
            PortraitGalleryMotion, PortraitGalleryDressing.Motion.cs)
    stills/rig/<body>_rig_debug.jpg     front and side at rest, every vertex coloured by the bone that moves it
    stills/rig/<body>_motion.jpg        each clip a row of frames (with --preview 1, the default)
    stills/rig/<body>_rig.json          joints (m), clips (name, seconds, loop)

The clips: the base set GALLERY_CLIPS (idle, look, walk, carry_walk, lift, point, point_hold) for every body, plus a
zone's own: ZONE_CLIPS (below) names, per body, the modules:functions always added; --clips pg_g4_clips:storekeeper_clips
adds one more for this run only. Each imports that module from this folder and adds the dict its function returns (fdy_rig's form: {"name": {"seconds", "loop", "keys": [(t, pose), ...]}}; build them with fdy_rig._loop / _once /
_with). So the zone sessions write their own motions without changing this file. Rotations are in degrees about the
figure's own axes (x its left, y back, z up), at each bone as its parent stood at rest, added to the rest pose the model
was made in (arms forward holding, a lantern raised ...). 30 frames a second.

The figure looks at Blender -Y (as the Tripo people do), feet at the origin. Joints: fractions of the body's height H
(x its left, y back, z up), read off front and side renders with a line every 10 % (the bodies are chibi: the head is
the top 35 - 40 %).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "FlagDrillYard", "Rig"))
import pg_fdy_rig as F   # noqa: E402  (fdy_rig.py as of R1088; R1083 12-16: the R1080 one has another API)
sys.modules["fdy_rig"] = F   # the zones' clip modules' "import fdy_rig as F" get the same one
import pg_kit as k    # noqa: E402

PEOPLE = os.path.join(HERE, "people_src", "pg_people_split.blend")
ROOK = os.path.join(HERE, "people_src", "pg_people_rook_worker.blend")
STILLS = os.path.join(HERE, "stills", "rig")
ZONE = "People"

# A body: where it comes from, its slot, its joints (fractions of H; a sided joint without .L/.R is the left one,
# mirrored unless the .R is given) and the parts held in a hand (box in fractions of H -> bone).
CHIBI = {   # shared by every body unless it says otherwise
    "pelvis": [0, 0, .24], "waist": [0, 0, .36], "chest": [0, 0, .48], "neck": [0, 0, .6], "head": [0, 0, .63],
    "head_top": [0, 0, 1.0],
    "clavicle": [.03, 0, .58], "shoulder": [.11, 0, .59], "elbow": [.15, -.02, .48], "wrist": [.15, -.12, .43],
    "hand_tip": [.14, -.2, .43],
    "hip": [.06, 0, .2], "knee": [.06, -.01, .11], "ankle": [.06, 0, .045], "toe": [.06, -.09, .015],
}
# arms modelled against the chest (the workers): thinner arms and shoulders, so a raised arm leaves the chest and apron
ARMS_IN = {"shoulder": .03, "upper_arm": .03, "forearm": .03, "hand": .035}
# ... and their forearms and hands held out in front of the chest: what stands out past the chest's front goes with the
# forearm of its side (left = +x), not the chest (the chest's wide pull took them, and a raised arm left the hands behind)
FOREARMS_OUT = [{"box": [.0, .4, -.5, -.15, .36, .6], "bone": "forearm.L"},
                {"box": [-.4, .0, -.5, -.15, .36, .6], "bone": "forearm.R"}]


BODIES = {
    "knight_worker": {
        "src": (PEOPLE, "PG person knight worker"), "slot": "people",
        "joints": {"neck": [0, .02, .63], "head": [0, .02, .65], "chest": [0, 0, .5], "clavicle": [.03, 0, .61],
                   "shoulder": [.12, 0, .62], "elbow": [.15, -.04, .53], "wrist": [.14, -.19, .48], "hand_tip": [.13, -.28, .48]},
        "radius": ARMS_IN, "regions": FOREARMS_OUT,
        # R1083 12-16 (the user: "액자 나르는 기물 팔 모델이 늘어나 보이고"): the sleeves were the chest's and the forearms'
        # (one vertex on the left upper arm), so holding the frame's post tore them into sheets - the arms by bone heat
        "arms": "heat",
    },
    "bishop_keeper": {
        "src": (PEOPLE, "PG person bishop keeper"), "slot": "people", "coat": True,
        "joints": {"shoulder": [.14, 0, .6], "elbow": [.21, 0, .45], "wrist": [.22, -.02, .31], "hand_tip": [.22, -.03, .26],
                   # his right hand holds the lantern up by his shoulder, in front
                   "shoulder.R": [-.12, 0, .6], "elbow.R": [-.17, -.06, .5], "wrist.R": [-.19, -.2, .57], "hand_tip.R": [-.19, -.26, .6]},
        "regions": [{"box": [-.34, -.06, -.36, -.14, .18, .68], "bone": "hand.R"}],   # the lantern, handle to foot (not the coat)
        # v2: his left sleeve is one surface with the coat (it webbed when lifted past ~30 deg), so he "points" with the
        # lantern: held out and up toward the portrait, the hand keeping it hanging straight, the head looking up to it
        "point": {"upper_arm.R": [-26, 0, -4], "forearm.R": [-6, 0, 0], "hand.R": [14, 0, 0], "spine": [1, 0, 0],
                  "chest": [3, 0, -3], "neck": [-2, 0, 0], "head": [-7, 0, -4]},
    },
    "bishop_restorer": {
        "src": (PEOPLE, "PG person bishop restorer"), "slot": "people",
        "joints": {"shoulder": [.12, 0, .57], "elbow": [.16, -.02, .47], "wrist": [.13, -.14, .44], "hand_tip": [.11, -.2, .44]},
        # a paint pot in each hand
        "regions": [{"box": [.02, .3, -.4, -.06, .34, .56], "bone": "hand.L"}, {"box": [-.3, -.02, -.4, -.06, .34, .56], "bone": "hand.R"}],
        # (no ARMS_IN / FOREARMS_OUT: the pots already go with the hands, and the box took the bow at her chest - torn)
        # R1083 12-16 (the user: "페인트 칠하는 기물도 조금 이상해"): her brush's handle ran across the pot in her right
        # hand (the pots cannot come off: the Tripo surface has nothing behind them), so a mark at that pot's mouth, on
        # the hand - the brush goes in through it (PortraitGalleryAirBalance), held with the pot; and her sleeves by bone
        # heat, as the workers' (they tore at the shoulders)
        "marks": {"pot_mouth.R": ("hand.R", [-.045, -.124, .5])},
        "arms": "heat",
    },
    "rook_storekeeper": {
        "src": (PEOPLE, "PG person rook storekeeper"), "slot": "people",
        "joints": {"shoulder": [.12, 0, .57], "elbow": [.16, 0, .46], "wrist": [.15, -.04, .38], "hand_tip": [.14, -.06, .33],
                   # his right hand holds the hook pole upright beside him
                   "shoulder.R": [-.12, 0, .57], "elbow.R": [-.18, -.02, .48], "wrist.R": [-.22, -.04, .46], "hand_tip.R": [-.24, -.05, .44]},
        "regions": [{"box": [-.4, -.15, -.25, .25, 0, 1.05], "bone": "hand.R"}],   # the hook pole
        # his "point" is a nod that way (v2: the free left sleeve is one surface with the coat and slabbed when raised)
        "point": {"chest": [2, 0, 6], "neck": [2, 0, 4], "head": [7, 0, 8]},
    },
    "rook_worker": {
        "src": (ROOK, "PG person rook worker"), "slot": None,   # keeps its own "PG | people_rook"
        "joints": {"shoulder": [.12, 0, .58], "elbow": [.15, -.04, .48], "wrist": [.13, -.2, .43], "hand_tip": [.12, -.28, .43]},
        "radius": ARMS_IN, "regions": FOREARMS_OUT,
    },
    "servant": {
        "src": ("pg_g2_servant", None), "slot": None, "coat": True,   # assembled: keeper body, the worker's head (dark), a canvas roll
        "joints": {"neck": [0, .02, .62], "head": [0, .02, .64], "shoulder": [.14, 0, .6], "elbow": [.21, 0, .45],
                   "wrist": [.22, -.02, .31], "hand_tip": [.22, -.03, .26],
                   # the roll across his chest in his right hand
                   "shoulder.R": [-.12, 0, .6], "elbow.R": [-.16, -.08, .5], "wrist.R": [-.09, -.2, .53], "hand_tip.R": [-.04, -.22, .53]},
        "regions": [{"box": [-.4, .3, -.4, -.13, .44, .62], "bone": "hand.R"}],   # the canvas roll
        "point": {"chest": [2, 0, 6], "neck": [2, 0, 4], "head": [7, 0, 8]},   # his "point" is a nod that way (the keeper's
        # body: the left forearm is one surface with the coat and slabbed when raised)
    },
}

BREATHE = F.BREATHE

# The zones' own clips, always added to their body (so making a body again never drops them): body -> ["module:function",
# ...] in this folder. A zone session adds its line here when it adds clips (pg-top 12-13: the louvers' crank).
ZONE_CLIPS = {
    "servant": ["pg_g6_clips:crank_clips"],
    "bishop_restorer": ["pg_air_clips:air_clips"], "rook_storekeeper": ["pg_air_clips:air_clips"],   # pg-air 12-13
    "knight_worker": ["pg_air_clips:air_clips"], "rook_worker": ["pg_air_clips:air_clips"],
}


# ---------------------------------------------------------------- the base clips
# v2 (12-13, the user: "기물 애니메이션을 다듬어서 더 사실적이게 움직이게"): every clip is a function of its phase p (0 .. 1),
# sampled 15 times a second (Blender's curves smooth between), so each bone can run a little behind the one that drives it
# - the hips lead, the chest, arms, head and what the hands hold follow half a beat later; the weight moves over the
# standing foot; looking about, the head goes first and the body after; lifting and pointing wind up first and ease in
# and out.
TAU = 2 * math.pi
RATE = 15


def _cos(p):
    return math.cos(TAU * p)


def _sin(p):
    return math.sin(TAU * p)


def _ease(k):
    k = min(max(k, 0.0), 1.0)
    return k * k * (3 - 2 * k)


def _bump(p, centre, width):
    """1 at `centre`, 0 beyond +-width/2 (on the loop), smooth."""
    d = abs(((p - centre + .5) % 1.0) - .5)
    return math.cos(math.pi * d / width) ** 2 if d < width / 2 else 0.0


def _hold(p, keys):
    """A value that eases from hold to hold: keys [(p, value), ...] sorted, first at 0 and last at 1, looped."""
    p %= 1.0
    for (p0, v0), (p1, v1) in zip(keys, keys[1:]):
        if p0 <= p <= p1:
            return v0 + (v1 - v0) * _ease((p - p0) / max(p1 - p0, 1e-6))
    return keys[-1][1]


def _add(*poses):
    out = {}
    for pose in poses:
        for b, v in pose.items():
            w = out.get(b, [0, 0, 0])
            out[b] = [w[0] + v[0], w[1] + v[1], w[2] + v[2]]
    return out


def _scale(pose, k):
    return {b: [v[0] * k, v[1] * k, v[2] * k] for b, v in pose.items()}


def _sampled(seconds, f, loop=True):
    n = max(2, round(seconds * RATE))
    keys = [(seconds * i / n, _round(f(i / n))) for i in range(n)]
    keys.append((seconds, _round(f(0.0 if loop else 1.0))))
    return {"seconds": seconds, "loop": loop, "keys": keys}


def _round(pose):
    return {b: [round(c, 3) for c in v] for b, v in pose.items()}


def _breath(p, deep=1.0):
    """In over 40 % of the cycle, out slower: the chest lifts, the shoulders rise a little, the head floats after."""
    b = _ease(p / .4) if p < .4 else 1 - _ease((p - .4) / .6)
    lag = _ease((p - .08) / .4) if .08 <= p < .48 else (1 - _ease((p - .48) / .52) if p >= .48 else 0.0)
    return {"spine": [-.6 * deep * b, 0, 0], "chest": [-1.6 * deep * b, 0, 0],
            "shoulder.L": [0, -1.4 * deep * b, 0], "shoulder.R": [0, 1.4 * deep * b, 0],
            "upper_arm.L": [0, .8 * deep * lag, 0], "upper_arm.R": [0, -.8 * deep * lag, 0],
            "head": [.9 * deep * lag, 0, 0], "root_loc": [0, 0, .002 * deep * b]}


def _sway(p, side=1.0):
    """The weight drifting slowly onto one foot and back (once a cycle): the pelvis over it, the hip of the other leg
    dropping, the chest and head righting it a moment later."""
    w = _sin(p)
    w2 = _sin(p - .07)
    return {"root_loc": [.01 * side * w, 0, 0], "hips": [0, -1.8 * side * w, 0], "thigh.L": [0, 1.8 * side * w, 0],
            "thigh.R": [0, 1.8 * side * w, 0], "spine": [0, 1.0 * side * w2, 0], "chest": [0, .6 * side * w2, 0],
            "head": [0, .4 * side * _sin(p - .12), 0]}


def _legs(p, stride=1.0):
    """One stride (two steps) at phase p: left heel down at 0, right at .5. Hips: lowest at each heel strike, highest as
    the legs pass; turned toward the leg in front; dropping on the swinging side, the body over the standing foot. The
    foot stays flat on the ground while it carries (its angle undoes the leg's), heel first in, toes last out."""
    pose = {}
    for side, ph, sx in ((".L", p, 1.0), (".R", p + .5, -1.0)):
        q = ph % 1.0
        thigh = -24 * stride * _cos(q) - 4
        # the knee: soft as the heel takes the weight (q .08), bent high as the leg swings through (q .72), straight
        # ahead of the heel strike
        shin = 6 + 10 * _bump(q, .08, .22) + 48 * stride * _bump(q, .72, .5)
        stance = _hold(q, [(0, 1.0), (.44, 1.0), (.56, 0.0), (.9, 0.0), (1, 1.0)])   # carrying, eased over the change
        flat = -(thigh + shin)
        accent = -12 * _bump(q, .0, .14) + 24 * _bump(q, .5, .16)      # toes up at the heel strike, heel up at the push
        foot = flat * (.85 * stance + .35 * (1 - stance)) + accent
        pose["thigh" + side] = [thigh, 0, 0]
        pose["shin" + side] = [shin, 0, 0]
        pose["foot" + side] = [foot, 0, 0]
    turn = 6 * stride
    pose["hips"] = [2, -2.5 * _sin(p), -turn * _cos(p)]                    # the dip falls on the swinging leg's side
    pose["spine"] = [1.5, 1.2 * _sin(p - .05), turn * .5 * _cos(p - .04)]
    pose["chest"] = [1 + 1.2 * _cos(2 * (p - .08)), 1.4 * _sin(p - .1), turn * .85 * _cos(p - .08)]   # turns back against the hips
    pose["neck"] = [0, 0, -turn * .2 * _cos(p - .12)]
    pose["head"] = [-1.2 * _cos(2 * (p - .14)), -.8 * _sin(p - .16), -turn * .15 * _cos(p - .16)]   # steadied, a beat behind
    pose["root_loc"] = [.012 * _sin(p), 0, -.016 * stride * _cos(2 * p) - .006]   # over the left foot at .25, the right at .75
    return pose


def _arms_swing(p, amount):
    """The arms swing against the legs, the forearm and hand trailing the upper arm."""
    pose = {}
    for side, ph in ((".L", p), (".R", p + .5)):
        u = _cos(ph - .06)
        pose["upper_arm" + side] = [amount * u, 0, 0]
        pose["forearm" + side] = [-amount * .45 * max(0.0, -_cos(ph - .14)) - amount * .1, 0, 0]
        pose["hand" + side] = [amount * .25 * _cos(ph - .2), 0, 0]
    return pose


def _arms_carry(p):
    """Arms held (the hands keep what they carry): the load lags the body's bob, a little give at the elbows."""
    g = _cos(2 * (p - .14))
    return {"upper_arm.L": [1.2 * g, 0, 0], "upper_arm.R": [1.2 * g, 0, 0], "forearm.L": [-1.6 * g, 0, 0],
            "forearm.R": [-1.6 * g, 0, 0], "hand.L": [1.0 * _cos(2 * (p - .2)), 0, 0], "hand.R": [1.0 * _cos(2 * (p - .2)), 0, 0],
            "shoulder.L": [0, -.8 * g, 0], "shoulder.R": [0, .8 * g, 0]}


def _look(p):
    """Six seconds: right, a glance down, left, back; the eyes - the head - lead, the neck a beat after, the chest and
    hips last and least; the weight shifts toward the side looked at."""
    turns = [(0, 0), (.08, 0), (.17, 26), (.38, 26), (.45, 6), (.55, 6), (.64, -27), (.84, -27), (.93, 0), (1, 0)]
    pitch = [(0, 0), (.2, 0), (.27, 5), (.36, 3), (.45, -2), (.6, 0), (.7, 4), (.82, 2), (.93, 0), (1, 0)]
    h, n, c, w = _hold(p, turns), _hold(p - .025, turns), _hold(p - .06, turns), _hold(p - .1, turns)
    return {"head": [_hold(p, pitch), 0, h * .55], "neck": [0, 0, n * .3], "chest": [0, 0, c * .16], "spine": [0, 0, c * .08],
            "hips": [0, 0, w * .04], "root_loc": [-.0004 * w, 0, 0]}


def _windup(final, back=.18):
    """A wind-up for a reach: arm bones drawn the other way, the body leaning back off the target."""
    pose = {}
    for b, v in final.items():
        if b.startswith(("upper_arm", "forearm", "hand")):
            pose[b] = [-back * c for c in v]
        elif b in ("chest", "spine"):
            pose[b] = [-2.5, 0, -.4 * v[2]]   # leaning back a little
    return pose


def gallery_clips(point=None, swing=11.0):
    """Every body's base motions. The objects move (C# moves the person along its way); these are the body, in place.
    idle: four seconds of breath with a slow weight shift; look: six seconds looking about; walk: one second, two steps
    (short chibi legs: about 0.35 m a step at 0.7 m/s), arms swinging a little about the rest they were made in;
    carry_walk: the same legs with the arms held (the hands keep whatever they carry); lift: a small rise, a crouch and up
    (1.3 s) to take something off the floor; point: a wind-up and the arm out in front, overshooting and settling
    (0.6 s), point_hold its hold, breathing."""
    # the arms were made bent forward: the upper arm lifts and the forearm opens, so the hand ends out in front at the
    # shoulder's height (a body whose right hand holds something points with its free left one: BODIES "point")
    point = point or {"upper_arm.R": [-55, 0, -8], "forearm.R": [45, 0, 0], "hand.R": [5, 0, 0], "chest": [0, 0, -6], "head": [-3, 0, -6]}
    looks_at = {b: v for b, v in point.items() if b in ("head", "neck")}
    # (+x on the hips, spine, chest, neck and head bends the body forward; -x on a thigh or an arm swings it forward)
    crouch = {"hips": [6, 0, 0], "spine": [12, 0, 0], "chest": [14, 0, 0], "neck": [-4, 0, 0], "head": [6, 0, 0],
              "thigh.L": [-44, 0, 0], "thigh.R": [-44, 0, 0], "shin.L": [62, 0, 0], "shin.R": [62, 0, 0],
              "foot.L": [-18, 0, 0], "foot.R": [-18, 0, 0], "upper_arm.L": [-14, 0, 0], "upper_arm.R": [-14, 0, 0],
              "forearm.L": [14, 0, 0], "forearm.R": [14, 0, 0], "root_loc": [0, 0, -.05]}
    rise = {"spine": [-1.5, 0, 0], "chest": [-3, 0, 0], "head": [2, 0, 0], "root_loc": [0, 0, .008],
            "upper_arm.L": [4, 0, 0], "upper_arm.R": [4, 0, 0]}
    up_late = {"hips": [1, 0, 0], "spine": [4, 0, 0], "chest": [6, 0, 0], "head": [3, 0, 0], "thigh.L": [-8, 0, 0],
               "thigh.R": [-8, 0, 0], "shin.L": [12, 0, 0], "shin.R": [12, 0, 0], "foot.L": [-4, 0, 0], "foot.R": [-4, 0, 0],
               "upper_arm.L": [-6, 0, 0], "upper_arm.R": [-6, 0, 0], "forearm.L": [5, 0, 0], "forearm.R": [5, 0, 0],
               "root_loc": [0, 0, -.01]}
    settle = {"chest": [-1.2, 0, 0], "head": [-1, 0, 0], "upper_arm.L": [2, 0, 0], "upper_arm.R": [2, 0, 0]}
    return {
        "idle": _sampled(4.0, lambda p: _add(_breath(p), _sway(p))),
        "look": _sampled(6.0, lambda p: _add(_look(p), _breath((p * 2) % 1.0, .8))),
        "walk": _sampled(1.0, lambda p: _add(_legs(p), _arms_swing(p, swing))),
        "carry_walk": _sampled(1.0, lambda p: _add(_legs(p, .92), _arms_carry(p))),
        "lift": F._once([(0.0, {}), (0.14, rise), (0.5, _scale(crouch, .85)), (0.62, crouch), (0.78, crouch),
                         (1.05, up_late), (1.22, settle), (1.36, {})]),
        "point": F._once([(0.0, {}), (0.08, _scale(looks_at, .7)), (0.18, _add(_windup(point), _scale(looks_at, .9))),
                          (0.42, _scale(point, 1.08)), (0.6, point)]),
        "point_hold": _sampled(2.0, lambda p: _add(point, _breath(p, .7), {"forearm.R": [.8 * _sin(p - .1), 0, 0],
                                                                       "forearm.L": [.8 * _sin(p - .1), 0, 0]})),
    }


# ---------------------------------------------------------------- the bodies


def load_body(name, cfg):
    path, obj = cfg["src"]
    if path == "pg_g2_servant":
        import pg_g2_servant
        col = pg_g2_servant.build()
        parts = [o for o in col.all_objects if o.type == "MESH"]
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        with bpy.data.libraries.load(path) as (a, b):
            b.objects = [obj]
        src = b.objects[0]
        o = bpy.data.objects.new("body", src.data.copy())
        bpy.context.scene.collection.objects.link(o)
        if cfg["slot"]:
            o.data.materials.clear()
            o.data.materials.append(k.slot(cfg["slot"]))
        parts = [o]
    for o in parts:
        if o.name not in bpy.context.scene.collection.all_objects:
            bpy.context.scene.collection.objects.link(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.location = (0, 0, 0)   # the split file sets the four side by side; each mesh is about its own feet
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name = "pg_rig_" + name
    ob.data.name = ob.name
    return ob


# A long coat with the arms hanging against it (the keeper, and the servant on his body; v2 12-13): the arms' pull is
# made thinner, so the coat's sides beside them stay with the body (they rose like fins when an arm was lifted), and the
# skirt below the hands goes with the hips (it stretched after the hands).
COAT = {"radius": {"upper_arm": .032, "forearm": .03, "hand": .034},
        "regions": [{"box": [-.5, .5, -.15, .4, .1, .245], "bone": "hips"}]}


def add_marks(rig, H, centre, marks):
    """Bones that only mark a place on a bone (no vertices): name -> (parent bone, [x, y, z] in fractions of H about the
    body's middle). They go out with the FBX, so the game finds the place as the bone moves."""
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, at) in marks.items():
        e = rig.data.edit_bones.new(name)
        e.head = centre + Vector(at) * H
        e.tail = e.head + Vector((0, 0, .03))
        e.parent = rig.data.edit_bones[parent]
        e.use_deform = False
    bpy.ops.object.mode_set(mode="OBJECT")


ARM_BONES = ("shoulder", "upper_arm", "forearm", "hand")


def heat_arms(ob, rig):
    """The arms' weights from Blender's bone heat (it follows the surface: a sleeve goes with the arm inside it, not with
    the chest it lies against), the rest of the body keeping the capsules' (F.weigh) in what the arms leave."""
    names = {g.index: g.name for g in ob.vertex_groups}
    cap = [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in ob.data.vertices]
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    ob.parent = None
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    names = {g.index: g.name for g in ob.vertex_groups}
    heat = [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in ob.data.vertices]
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)
    ob.parent = None
    ob.matrix_parent_inverse.identity()
    for g in list(ob.vertex_groups):
        ob.vertex_groups.remove(g)
    groups = {b[0]: ob.vertex_groups.new(name=b[0]) for b in F.BONES}
    is_arm = lambda n: n.split(".")[0] in ARM_BONES
    weights = []
    for c, h in zip(cap, heat):
        arm = {n: w for n, w in h.items() if is_arm(n) and n in groups}
        a = min(1.0, sum(arm.values()))
        rest = {n: w for n, w in c.items() if not is_arm(n)} or {n: w for n, w in h.items() if not is_arm(n) and n in groups} \
            or {"chest": 1.0}
        t = sum(rest.values())
        out = dict(arm)
        for n, w in rest.items():
            out[n] = out.get(n, 0.0) + (1.0 - a) * w / t
        weights.append(out)
    # the figurine's surface is in loose pieces whose edges meet (vertices in one place) and the heat does not cross
    # from one to the next, so the pieces opened along those edges when an arm moved: vertices in one place share
    # their weights
    places = {}
    for i, v in enumerate(ob.data.vertices):
        places.setdefault(tuple(round(x * 2000) for x in v.co), []).append(i)
    print("heat_arms: %d places with more than one vertex" % sum(1 for x in places.values() if len(x) > 1))
    for same in places.values():
        if len(same) < 2:
            continue
        mean = {}
        for i in same:
            for n, w in weights[i].items():
                mean[n] = mean.get(n, 0.0) + w / len(same)
        for i in same:
            weights[i] = mean
    for i, out in enumerate(weights):
        for n, w in out.items():
            if w > .005:
                groups[n].add([i], w, "REPLACE")
    mod = ob.modifiers.new("rig", "ARMATURE")
    mod.object = rig
    ob.parent = rig


def joints(cfg):
    j = dict(CHIBI)
    j.update(cfg.get("joints", {}))
    out = {"joints": j, "regions": list(cfg.get("regions", []))}
    radius = {}
    if cfg.get("coat"):
        out["regions"] += COAT["regions"]   # after the body's own (a held thing's box wins)
        radius.update(COAT["radius"])
    radius.update(cfg.get("radius", {}))   # a body's own (arms modelled against the chest: thinner, so a raised arm
    if radius:                             # leaves the chest and apron behind)
        out["radius"] = radius
    return out


def rig_one(name, extra, frames, preview):
    cfg = BODIES[name]
    mesh_ob = load_body(name, cfg)
    bpy.context.scene.render.fps = F.FPS
    vs = [v.co for v in mesh_ob.data.vertices]
    H = max(v.z for v in vs)
    # the body's middle: across, the head's (70 - 95 % of H: nothing held is up there); front to back, the feet's (the
    # lowest 3 cm) - a lantern, a pole or pots in the hands would pull the torso's either way
    across = sorted(v.x for v in vs if .7 * H < v.z < .95 * H)
    depth = sorted(v.y for v in vs if v.z < .03)
    centre = Vector((across[len(across) // 2], (depth[0] + depth[-1]) / 2, 0))
    rc = joints(cfg)
    J = F.joints_for(H, rc)
    rig = F.build_armature(J, centre)
    rig.name = "rig"
    F.weigh(mesh_ob, rig, J, H, rc, centre)
    if cfg.get("arms") == "heat":
        heat_arms(mesh_ob, rig)
    if cfg.get("marks"):
        add_marks(rig, H, centre, cfg["marks"])
    clips = gallery_clips(cfg.get("point"), 3.0 if cfg.get("coat") else 11.0)   # a coat's sleeves tear past a small swing
    for ref in ZONE_CLIPS.get(name, []):
        mod, fn = ref.split(":")
        clips.update(getattr(__import__(mod), fn)())
    clips.update(extra)
    made = F.make_actions(rig, clips)
    os.makedirs(STILLS, exist_ok=True)
    tmp = os.path.join(bpy.app.tempdir or STILLS, "pg_rig_" + name)
    os.makedirs(tmp, exist_ok=True)
    F.setup_render(256, 8)
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
    bpy.context.view_layer.update()
    F.debug_picture(mesh_ob, H, os.path.join(STILLS, name + "_rig_debug.jpg"), tmp)   # Cycles: the bone colours glow
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"   # the motion rows only check the poses: fast and flat
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "MATERIAL"
    sc.display.shading.show_cavity = True
    if preview:
        F.motion_picture(rig, made, H, frames, os.path.join(STILLS, name + "_motion.jpg"), tmp)
    rel = export(rig, mesh_ob, name)
    report = {"body": name, "height_m": round(H, 3), "fps": F.FPS, "clips": made, "bones": [b[0] for b in F.BONES],
              "joints_m": {kk: [round(c, 3) for c in v + centre] for kk, v in J.items()}, "fbx": rel,
              "made_by": "ArtSource/PawnRush/PortraitGalleryModels/pg_rig.py", "unity": "not yet seen in Unity"}
    with open(os.path.join(STILLS, name + "_rig.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, indent=1)
    print("[pg_rig]", name, "H %.2f" % H, "tris", sum(len(p.vertices) - 2 for p in mesh_ob.data.polygons), "->", rel,
          "clips:", ", ".join(c["name"] for c in made))


def export(rig, mesh_ob, name):
    """fdy_rig's export (Legacy-ready: armature + mesh, every action baked as a take) to Models/People, with a .meta of
    pg_kit's stable GUID so the file keeps its id however often it is made again."""
    for rel in (k.RES_REL, k.OUT_REL, k.OUT_REL + "/" + ZONE):
        if not os.path.exists(os.path.join(k.ROOT, rel + ".meta")):
            os.makedirs(os.path.join(k.ROOT, rel), exist_ok=True)
            k._write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\n%s" % (k._guid(rel), k.FOLDER_META))
    tm = mesh_ob.modifiers.new("triangulate", "TRIANGULATE")
    tm.quad_method = tm.ngon_method = "BEAUTY"
    tm.keep_custom_normals = True
    bpy.ops.object.select_all(action="DESELECT")
    mesh_ob.select_set(True)
    bpy.context.view_layer.objects.active = mesh_ob
    # the triangulate goes before the armature (the export applies modifiers in their order)
    bpy.ops.object.modifier_move_to_index(modifier="triangulate", index=0)
    rel = "%s/%s/pg_rig_%s_rigged.fbx" % (k.OUT_REL, ZONE, name)
    F.export(rig, mesh_ob, os.path.join(k.ROOT, rel))
    mesh_ob.modifiers.remove(tm)
    if not os.path.exists(os.path.join(k.ROOT, rel + ".meta")):
        with open(k.FBX_META_TEMPLATE, encoding="utf-8") as f:
            lines = f.read().split("\n")
        lines[1] = "guid: " + k._guid(rel)
        k._write(rel + ".meta", "\n".join(lines))
    return rel


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names, extra, frames, preview = [], {}, 5, True
    i = 0
    while i < len(a):
        if a[i] == "--clips":
            mod, fn = a[i + 1].split(":")
            extra.update(getattr(__import__(mod), fn)())
            i += 2
        elif a[i] == "--frames":
            frames = int(a[i + 1]); i += 2
        elif a[i] == "--preview":
            preview = a[i + 1] != "0"; i += 2
        else:
            names.append(a[i]); i += 1
    for n in names or list(BODIES):
        if n not in BODIES:
            raise SystemExit("pg_rig: no body %r (one of %s)" % (n, ", ".join(BODIES)))
        rig_one(n, extra, frames, preview)


if __name__ == "__main__":
    main()
