# pg_fdy_rig.py - the flag drill yard's rig module as the gallery's people were made with: fdy_rig.py at R1088
# (31899d0a4, 2026-12-12), kept here unchanged (R1083 12-16). fdy_rig.py was rewritten for R1080 (12-14: other weights,
# no _loop / _once / BREATHE / make_actions any more), and pg_rig.py, pg_air_clips.py and pg_g6_clips.py are made on
# this one: pg_rig.py loads it as "fdy_rig" before the zones' clip modules import that name.
"""fdy_rig.py - rig a one-piece 3D toy figure (a TRELLIS kit FBX) and give it named action clips (CPU only).

    blender -b --factory-startup --python fdy_rig.py -- <model folder> [--clips <set>] [--frames 6] [--res 256]
            [--samples 8] [--debug 1] [--no-preview 1]

<model folder> is Models/<zone>/<asset>/ holding <asset>.fbx (the kit's: real size, foot at z 0, front at Blender -Y,
up +Z). Writes in that folder:
    <asset>_rigged.fbx      the mesh skinned to a 21-bone armature + one take per clip (Unity: Rig = Generic; the takes
                            come in as 'rig|rig|<clip>' - rename if wanted; tick Loop Time on the looping ones).
                            Kit FBX axes; textures stay the kit's (textures/ beside it).
    <asset>_motion.jpg      each clip as a row of frames (the motion preview), in the clips' order; then
                            python fdy_motion_sheet.py <model folder> writes its labelled copy <asset>_motion_sheet.jpg
    <asset>_rig_debug.jpg   (--debug 1) straight front and side at rest, every vertex coloured by the bone that moves it
    <asset>_rig.json        what was made: height, joints (m), clips (name, seconds, frames, loop), bones

The skeleton (L = the figure's own left = +X; the figure looks at -Y):
    root - hips - spine - chest - neck - head
    chest - shoulder.L/R - upper_arm.L/R - forearm.L/R - hand.L/R
    hips - thigh.L/R - shin.L/R - foot.L/R
    root - prop (takes only what a model's regions give it)

Joints default to toy-soldier proportions (a big head, short limbs) as fractions of the model's height H, measured off
the flag yard's royal guard. Each vertex is weighted by its distance from each bone in that bone's own thickness (a
capsule fit), so an arm hanging against the body keeps only the arm; boxes can force a part (a drum, a chair, a
trumpet) onto one bone.

Per model, the "rig" key of <asset>.json (all optional; positions as fractions of H: x its left, y back, z up; a sided
joint named without .L/.R is the left one, mirrored):
    "clips": "guard"                                the clip set (CLIP_SETS) - or --clips
    "joints": {"hip": [0.07, 0, 0.24], "wrist.R": [-0.1, -0.12, 0.4], ...}
    "radius": {"upper_arm": 0.045, ...}             bone thickness, fraction of H
    "regions": [{"box": [x0, x1, y0, y1, z0, z1], "bone": "chest"}, ...]   first match wins
    "frozen": ["thigh", "shin", "foot"]             bones that take no vertices (they go to the parent)
    "centre": [x, y]                                the body's middle when a prop makes the box lopsided

A clip is keyframed poses: rotations in degrees about the figure's axes (x its left, y back, z up), each applied at the
bone as its parent stood at rest - "upper_arm.L": [-90, 0, 0] lifts the left arm straight forward - and "root_loc"
(m). 30 frames a second. A pose leaves every bone it does not name at rest.
"""
import bpy
import json
import math
import os
import sys
from mathutils import Quaternion, Vector

FPS = 30

# ---------------------------------------------------------------- the skeleton
# (name, parent, head joint, tail joint, thickness key)
BONES = [
    ('root', None, 'root', 'root_tip', 'root'),
    ('hips', 'root', 'pelvis', 'waist', 'hips'),
    ('spine', 'hips', 'waist', 'chest', 'spine'),
    ('chest', 'spine', 'chest', 'neck', 'chest'),
    ('neck', 'chest', 'neck', 'head', 'neck'),
    ('head', 'neck', 'head', 'head_top', 'head'),
    ('shoulder.L', 'chest', 'clavicle.L', 'shoulder.L', 'shoulder'),
    ('upper_arm.L', 'shoulder.L', 'shoulder.L', 'elbow.L', 'upper_arm'),
    ('forearm.L', 'upper_arm.L', 'elbow.L', 'wrist.L', 'forearm'),
    ('hand.L', 'forearm.L', 'wrist.L', 'hand_tip.L', 'hand'),
    ('thigh.L', 'hips', 'hip.L', 'knee.L', 'thigh'),
    ('shin.L', 'thigh.L', 'knee.L', 'ankle.L', 'shin'),
    ('foot.L', 'shin.L', 'ankle.L', 'toe.L', 'foot'),
    ('prop', 'root', 'prop', 'prop_tip', 'prop'),
]
BONES += [tuple(s.replace('.L', '.R') if isinstance(s, str) else s for s in b) for b in BONES if b[0].endswith('.L')]
PARENT = {b[0]: b[1] for b in BONES}

JOINTS = {
    'root': (0, 0, 0), 'root_tip': (0, 0.10, 0),
    'pelvis': (0, 0, 0.25), 'waist': (0, 0, 0.36), 'chest': (0, 0, 0.45), 'neck': (0, 0, 0.53),
    'head': (0, 0, 0.56), 'head_top': (0, 0, 1.0),
    'clavicle.L': (0.03, 0, 0.51), 'shoulder.L': (0.115, 0, 0.515), 'elbow.L': (0.145, 0, 0.42),
    'wrist.L': (0.16, 0, 0.335), 'hand_tip.L': (0.165, 0, 0.29),
    'hip.L': (0.065, 0, 0.24), 'knee.L': (0.065, 0, 0.13), 'ankle.L': (0.065, 0, 0.045), 'toe.L': (0.065, -0.09, 0.02),
    'prop': (0, -0.15, 0.40), 'prop_tip': (0, -0.15, 0.48),
}
RADIUS = {'root': 0.0, 'hips': 0.11, 'spine': 0.11, 'chest': 0.12, 'neck': 0.06, 'head': 0.14, 'shoulder': 0.05,
          'upper_arm': 0.045, 'forearm': 0.042, 'hand': 0.04, 'thigh': 0.05, 'shin': 0.045, 'foot': 0.05, 'prop': 0.0}
SHARP = 14.0         # how fast a bone's pull falls off past the nearest bone's (in thicknesses)

# ---------------------------------------------------------------- the clips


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


def guard_clips():
    """The royal guard (Z3 rows at the arches, Z2 row guards). Z2's middle guards step aside 1.3 m and back 0.8 m in
    0.4 s and step back in 0.4 s (FlagDrillYardTimes.GuardStep, RowGuard.Local): the object moves; these clips are the
    step itself, in place. 'present' is the hand salute held while the colours pass."""
    def step(lead, other, lean):
        return _once([(0.0, {}),
                      (0.13, {'thigh' + lead: [-30, 0, 0], 'shin' + lead: [45, 0, 0], 'hips': [0, lean * 4, 0], 'chest': [0, -lean * 3, 0]}),
                      (0.27, {'thigh' + other: [-30, 0, 0], 'shin' + other: [45, 0, 0], 'hips': [0, -lean * 3, 0], 'chest': [0, lean * 2, 0]}),
                      (0.4, {})])
    salute = {'upper_arm.R': [-80, 0, 50], 'forearm.R': [-95, 0, 0], 'chest': [-2, 0, 0]}
    return {
        'attention_idle': _loop(4.0, [{}, BREATHE]),
        'step_aside_left': step('.L', '.R', 1),       # toward its own left (Z2: the east guard, side +1)
        'step_aside_right': step('.R', '.L', -1),     # toward its own right (the west guard, side -1)
        'present_up': _once([(0.0, {}), (0.4, salute)]),
        'present_hold': _loop(3.0, [salute, _with(salute, chest=[-3, 0, 0], head=[1, 0, 0])]),
        'present_down': _once([(0.0, salute), (0.4, {})]),
    }


def officer_clips():
    """The sabre officers of the Z3 arches (FlagDrillYardArches.PosePicture, FlagDrillYardTimes): each holds two sabres,
    one a hand - the front (south, the way in) and the back. The C# blades pivot at the hand (1.3 m) and swing 0 (level,
    crossed) .. 80 degrees (raised); the arm follows them. Raise 0.4 s (an honour arch's back pair); the inspection's
    front pair comes down when it shuts (Settle 0.25 s), holds 3.5 s (Held) and goes back up over 0.8 s (LetOut). A west
    officer (looking east) has the front sabre in its right hand, an east one in its left: _W and _E."""
    # the model is built with both fists forward at the chest: that rest is the level (crossed) hold; raised lifts the
    # fist to the head's height in front (the blade then stands up from it)
    level = lambda a: {'upper_arm' + a: [-8, 0, 0]}
    raised = lambda a: {'upper_arm' + a: [-42, 0, 0], 'forearm' + a: [-30, 0, 0], 'hand' + a: [-15, 0, 0]}
    clips = {}
    for side, front, back in (('W', '.R', '.L'), ('E', '.L', '.R')):
        stand = dict(raised(front), **level(back))          # as built: front pair raised, back pair crossed
        honour = dict(raised(front), **raised(back))
        inspect = dict(level(front), **level(back))
        clips.update({
            'hold_' + side: _loop(4.0, [stand, _with(stand, chest=[-2, 0, 0])]),
            'honour_raise_' + side: _once([(0.0, stand), (0.4, honour)]),
            'honour_hold_' + side: _loop(4.0, [honour, _with(honour, chest=[-2, 0, 0])]),
            'inspect_cross_' + side: _once([(0.0, stand), (0.25, inspect)]),
            'inspect_hold_' + side: _loop(3.5, [inspect, _with(inspect, chest=[-2, 0, 0])]),
            'let_out_' + side: _once([(0.0, inspect), (0.8, stand)]),
        })
    return clips


def seated_clips():
    """The seated officers (Z3 stand seats): no device of theirs in C#; a calm watch - looking along the aisle both ways,
    a tap of the hand on the knee - and a nod (for whoever passes)."""
    look = lambda yaw, pitch=0: {'head': [pitch, 0, yaw], 'neck': [0, 0, yaw * 0.3]}
    tap = {'hand.R': [-25, 0, 0], 'forearm.R': [-10, 0, 0]}
    return {
        'seated_idle': _loop(6.0, [{}, look(20), dict(look(20), **tap), look(0, 4), look(-20), _with(look(-20, -3), chest=[-2, 0, 0])]),
        'seated_nod': _once([(0.0, {}), (0.3, look(0, 14)), (0.6, {})]),
    }


def drummer_clips():
    """The band's drummers (Z3 gallery, Z1 drum stand): no C# beat - a march stroke, left and right in turn; the clip is
    one second with two strokes, so its speed sets the tempo (1 = 120 strokes a minute)."""
    # the model is built with the sticks over the drum: that rest is the stroke's middle; a stroke lifts the forearm
    # and cocks the wrist, then drops the stick tip onto the head
    up = lambda a: {'forearm' + a: [-14, 0, 0], 'hand' + a: [-22, 0, 0]}
    hit = lambda a: {'forearm' + a: [6, 0, 0], 'hand' + a: [10, 0, 0]}
    a = dict(up('.L'), **hit('.R'))
    a['chest'] = [0, 0, 2]
    b = dict(hit('.L'), **up('.R'))
    b['chest'] = [0, 0, -2]
    still = {}
    return {
        'drum_march': _loop(1.0, [a, b]),
        'drum_rest': _loop(4.0, [still, _with(still, chest=[-2, 0, 0])]),
    }


def trumpeter_clips():
    """The trumpeters at the exit: no C# call of theirs - a fanfare sway (2.4 s) and a quiet stand."""
    # the trumpet is weighted to the head and the hands to the arms: only the chest turns, so they stay together
    play = {'chest': [-8, 0, 0]}
    breath = {'chest': [3, 0, 0]}
    return {
        'trumpet_play': _loop(2.4, [play, _with(play, chest=[-8, 0, 4]), breath, _with(play, chest=[-7, 0, -4])]),
        'trumpet_idle': _loop(4.0, [{}, {'chest': [-2, 0, 0]}]),
    }


def bearer_clips():
    """Z2's colour bearer (the colour party, ColourParties): every 8 s a party leaves the colour room and marches south
    at 1.8 m/s (FlagDrillYardTimes.ColourPace); the object moves, the clip is the march in place - one second, two
    steps (0.9 m a step at that pace). The pole is pinned to the chest with the hands, so only the legs and a little
    hip roll move: the colours stay upright."""
    step = lambda a, b, roll: {'thigh' + a: [-28, 0, 0], 'shin' + a: [30, 0, 0], 'thigh' + b: [14, 0, 0],
                               'hips': [0, roll, 0], 'chest': [0, -roll, 0]}
    passing = lambda a: {'thigh' + a: [-12, 0, 0], 'shin' + a: [28, 0, 0]}
    return {
        'colour_march': _loop(1.0, [step('.L', '.R', 2), passing('.R'), step('.R', '.L', -2), passing('.L')]),
        'colour_halt': _loop(4.0, [{}, {'chest': [-1.5, 0, 0]}]),
    }


def climber_clips():
    """Z2's net recruits (RecruitNets, FlagDrillYardTimes.Squad): at each whistle a squad grips the foot of a column
    (0.8 s, the warning), then climbs the 4.2 m net at 1.0 m/s; the object moves up, the clip is the climb in place -
    one second, a pull with each hand (0.5 m each). The model is built mid-climb (arms up by the head, its right knee
    up): 'climb' swaps the legs and the reaching hand about that; 'grip' is the crouch at the foot."""
    reach_l = {'upper_arm.L': [0, -22, 0], 'forearm.L': [0, -10, 0], 'upper_arm.R': [0, -18, 0], 'forearm.R': [0, 12, 0]}
    reach_r = {'upper_arm.R': [0, 22, 0], 'forearm.R': [0, 10, 0], 'upper_arm.L': [0, 18, 0], 'forearm.L': [0, -12, 0]}
    legs_swapped = {'thigh.R': [40, 0, 0], 'shin.R': [-25, 0, 0], 'thigh.L': [-45, 0, 0], 'shin.L': [55, 0, 0]}
    a = dict(reach_l, **legs_swapped)
    a['hips'] = [0, 0, 4]
    b = dict(reach_r)
    b['hips'] = [0, 0, -4]
    crouch = {'hips': [6, 0, 0], 'chest': [-6, 0, 0], 'thigh.L': [-10, 0, 0], 'shin.L': [14, 0, 0]}
    return {
        'climb': _loop(1.0, [b, a]),
        'grip': _loop(0.8, [{}, crouch]),
    }


def recruit_clips():
    """Z1 recruits (A13) in the drill blocks (FlagDrillYardTimes ①): the block moves at March 2.1 m/s for Leg 9.6 s, then
    turns about on the spot in AboutTurn 0.6 s. The object moves and turns; these clips are the body, in place. The
    model is built mid-stride - right foot forward, left arm forward - so that rest is the stride; 'march' is 0.8 s (two
    steps of 0.84 m), so a leg is exactly 12 loops and the about turn always starts from the rest stride."""
    # absolute thighs at rest: right about -30 (forward), left about +35 (back); poses are added to that rest. The
    # passing poses lift the swinging knee to about 70 degrees: the parade's high step
    swing_l = {'thigh.L': [-105, 0, 0], 'shin.L': [95, 0, 0], 'thigh.R': [30, 0, 0],
               'upper_arm.L': [30, 0, 0], 'upper_arm.R': [-30, 0, 0]}
    other = {'thigh.L': [-65, 0, 0], 'thigh.R': [65, 0, 0], 'shin.R': [10, 0, 0],
             'upper_arm.L': [65, 0, 0], 'upper_arm.R': [-65, 0, 0], 'forearm.R': [-15, 0, 0], 'chest': [0, 0, -3]}
    swing_r = {'thigh.R': [-40, 0, 0], 'shin.R': [95, 0, 0], 'thigh.L': [-35, 0, 0],
               'upper_arm.L': [30, 0, 0], 'upper_arm.R': [-30, 0, 0]}
    rest = {'chest': [0, 0, 3], 'forearm.L': [-10, 0, 0]}
    together = {'thigh.L': [-35, 0, 0], 'thigh.R': [30, 0, 0], 'upper_arm.L': [30, 0, 0], 'upper_arm.R': [-30, 0, 0]}
    return {
        'march': _loop(0.8, [rest, swing_l, other, swing_r]),
        'about_turn': _once([(0.0, rest),
                             (0.15, _with(together, thigh_R=[-10, 0, 0], shin_R=[50, 0, 0])),
                             (0.3, together),
                             (0.45, _with(together, thigh_L=[-75, 0, 0], shin_L=[50, 0, 0])),
                             (0.6, rest)]),
    }


def hoister_clips():
    """Z1 hoisters (A14; Z2 borrows them) on the halyards (FlagDrillYardTimes ②): per aisle the crew's heave (Heave 0.6 s,
    the warning) then the haul (2.2 or 4.4 s, the rope taut), else slack. The model holds the rope in both fists at the
    chest: that rest is the grip. 'haul' is hand over hand, 1.1 s a pull pair, so 2.2 s = 2 and 4.4 s = 4."""
    set_ = {'hips': [-10, 0, 0], 'chest': [-8, 0, 0], 'thigh.L': [-24, 0, 0], 'thigh.R': [-24, 0, 0],
            'shin.L': [34, 0, 0], 'shin.R': [34, 0, 0], 'head': [8, 0, 0]}
    reach = lambda a: {'upper_arm' + a: [-45, 0, 0], 'forearm' + a: [-15, 0, 0]}
    pull = lambda a: {'upper_arm' + a: [25, 0, 0], 'forearm' + a: [25, 0, 0]}
    a = dict(set_, **reach('.L'), **pull('.R'))
    a['chest'] = [-12, 0, 8]
    b = dict(set_, **reach('.R'), **pull('.L'))
    b['chest'] = [-12, 0, -8]
    return {
        'slack_idle': _loop(4.0, [{}, BREATHE]),
        'heave': _once([(0.0, {}), (0.35, _with(set_, chest=[-9, 0, 0])), (0.6, set_)]),
        'haul': _loop(1.1, [set_, a, set_, b]),
        'release': _once([(0.0, set_), (0.5, {})]),
    }


def instructor_clips():
    """The Z1 drill instructor (A15; Z2 borrows him) on the balcony (FlagDrillYardTimes.Instructor, DrillInstructor):
    0 the white flag up while the blocks march (0 .. 8.6 s), 1 the red one up for the warning (8.6 .. 9.6 s), 2 the about
    turn (9.6 .. 10.2 s). The model holds a pole high in its right hand and one out low in its left: the right is the
    'white', the left goes up for the 'red'. The C# flags are separate objects (DrillInstructor raises them); these are
    the man. 'drill_cycle' is the whole 10.2 s round, in step with the clock (t mod 10.2)."""
    beat = {'upper_arm.R': [-10, 0, 0], 'forearm.R': [-6, 0, 0], 'chest': [-2, 0, 0]}
    # raising the left arm about the figure's y tips its pole inward: the forearm and fist turn back so it stays upright
    warn = {'upper_arm.L': [0, -70, 0], 'forearm.L': [0, 35, 0], 'hand.L': [0, 35, 0], 'chest': [0, 0, 4], 'head': [-4, 0, 0]}
    sweep = {'upper_arm.L': [-25, -40, 0], 'forearm.L': [0, 20, 0], 'hand.L': [0, 20, 0], 'upper_arm.R': [-25, -25, 0],
             'chest': [8, 0, 0], 'head': [6, 0, 0]}
    cycle = []
    for i in range(10):                                   # 10 beats over the 8.6 s march
        t = 8.6 * i / 10
        cycle += [(t, {}), (t + 0.43, beat)]
    cycle += [(8.6, {}), (8.9, warn), (9.35, _with(warn, chest=[0, 0, -4])), (9.6, warn), (9.9, sweep), (10.2, {})]
    return {
        'signal_march': _loop(0.86, [{}, beat]),
        'signal_warn': _once([(0.0, {}), (0.3, warn), (0.65, _with(warn, chest=[0, 0, -4])), (1.0, warn)]),
        'signal_about': _once([(0.0, warn), (0.3, sweep), (0.6, {})]),
        'drill_cycle': {'seconds': 10.2, 'loop': True, 'keys': cycle},
    }


CLIP_SETS = {'guard': guard_clips, 'officer': officer_clips, 'seated': seated_clips, 'drummer': drummer_clips,
             'trumpeter': trumpeter_clips, 'bearer': bearer_clips, 'climber': climber_clips,
             'recruit': recruit_clips, 'hoister': hoister_clips, 'instructor': instructor_clips}

# ---------------------------------------------------------------- building


def args():
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    o = {'folder': a[0] if a else '', 'clips': '', 'frames': '6', 'res': '256', 'samples': '8', 'debug': '1',
         'no-preview': '0'}
    for i in range(1, len(a) - 1, 2):
        o[a[i].lstrip('-')] = a[i + 1]
    return o


def import_model(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    parts = [o for o in new if o.type == 'MESH']
    for o in new:
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.name = 'body'
    return ob


def joints_for(H, cfg):
    j = {k: Vector(v) for k, v in JOINTS.items()}
    given = {}
    for k, v in cfg.get('joints', {}).items():
        if k in j or k.endswith('.L') or k.endswith('.R'):
            given[k] = Vector(v)
        else:
            given[k + '.L'] = Vector(v)
    j.update(given)
    for k in list(j):                       # the right side mirrors the left unless given
        if k.endswith('.L') and k[:-2] + '.R' not in given:
            v = j[k]
            j[k[:-2] + '.R'] = Vector((-v.x, v.y, v.z))
    return {k: v * H for k, v in j.items()}


def build_armature(J, centre):
    arm = bpy.data.armatures.new('rig')
    ob = bpy.data.objects.new('rig', arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for name, parent, a, b, _ in BONES:
        e = arm.edit_bones.new(name)
        e.head = J[a] + centre
        e.tail = J[b] + centre
        if (e.tail - e.head).length < 1e-3:
            e.tail = e.head + Vector((0, 0, 0.05))
        e.roll = 0.0
        if parent:
            e.parent = eb[parent]
        eb[name] = e
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob


def seg_dist(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


def weigh(mesh_ob, rig, J, H, cfg, centre):
    radius = dict(RADIUS)
    radius.update(cfg.get('radius', {}))
    frozen = set(cfg.get('frozen', []))
    is_frozen = lambda n: n in frozen or n.split('.')[0] in frozen
    def keeper(n):                          # a frozen bone's vertices go to its nearest moving parent (root at last)
        while n and is_frozen(n):
            n = PARENT[n]
        return n or 'root'
    segs = [(name, J[a] + centre, J[b] + centre, radius.get(rk, 0.0) * H) for name, _, a, b, rk in BONES
            if radius.get(rk, 0.0) > 0]
    groups = {b[0]: mesh_ob.vertex_groups.new(name=b[0]) for b in BONES}
    regions = cfg.get('regions', [])
    for v in mesh_ob.data.vertices:
        p = v.co
        q = (p - centre) / H
        forced = next((r['bone'] for r in regions
                       if r['box'][0] <= q.x <= r['box'][1] and r['box'][2] <= q.y <= r['box'][3] and r['box'][4] <= q.z <= r['box'][5]), None)
        if forced:
            groups[keeper(forced)].add([v.index], 1.0, 'REPLACE')
            continue
        scores = sorted((seg_dist(p, a, b) / r, n) for n, a, b, r in segs)
        best = scores[0][0]
        pulls = {}
        for sc, n in scores[:3]:
            k = keeper(n)
            pulls[k] = pulls.get(k, 0.0) + math.exp(-SHARP * (sc - best))
        tot = sum(pulls.values())
        for n, w in pulls.items():
            if w / tot > 0.02:
                groups[n].add([v.index], w / tot, 'REPLACE')
    mod = mesh_ob.modifiers.new('rig', 'ARMATURE')
    mod.object = rig
    mesh_ob.parent = rig


def pose_quat(rest_q, euler_deg):
    """A rotation about the figure's axes, applied at the bone as its parent stood at rest, as the pose bone's own
    (local) rotation."""
    rx, ry, rz = (math.radians(a) for a in euler_deg)
    world = Quaternion((0, 0, 1), rz) @ Quaternion((0, 1, 0), ry) @ Quaternion((1, 0, 0), rx)
    return rest_q.inverted() @ world @ rest_q


def make_actions(rig, clips):
    rest = {pb.name: pb.bone.matrix_local.to_quaternion() for pb in rig.pose.bones}
    made = []
    rig.animation_data_create()
    for name, clip in clips.items():
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        rig.animation_data.action = act
        for t, pose in clip['keys']:
            f = 1 + round(t * FPS)
            for pb in rig.pose.bones:
                pb.rotation_mode = 'QUATERNION'
                pb.rotation_quaternion = pose_quat(rest[pb.name], pose.get(pb.name, [0, 0, 0]))
                pb.keyframe_insert('rotation_quaternion', frame=f)
                if pb.name == 'root':
                    pb.location = Vector(pose.get('root_loc', [0, 0, 0]))
                    pb.keyframe_insert('location', frame=f)
        made.append({'name': name, 'seconds': clip['seconds'], 'frames': 1 + round(clip['seconds'] * FPS), 'loop': clip['loop']})
    return made


# ---------------------------------------------------------------- export and pictures

def export(rig, mesh_ob, path):
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    mesh_ob.select_set(True)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, path_mode='RELATIVE', mesh_smooth_type='FACE')


def setup_render(res, samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.image_settings.file_format = 'PNG'
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('w')
    w.use_nodes = True
    bg = w.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (0.93, 0.93, 0.95, 1)
    bg.inputs['Strength'].default_value = 0.9
    sc.world = w
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy = 3.0
    so = bpy.data.objects.new('sun', sun)
    so.rotation_euler = (math.radians(50), 0, math.radians(-35))
    sc.collection.objects.link(so)


def camera(H, view):
    cam = bpy.data.cameras.new('cam')
    cam.type = 'ORTHO'
    cam.ortho_scale = H * 1.08
    ob = bpy.data.objects.new('cam', cam)
    bpy.context.scene.collection.objects.link(ob)
    d = {'front': Vector((0.55, -1.25, 0.25)), 'side': Vector((1.0, 0, 0.0)), 'straight': Vector((0, -1.0, 0.0))}[view]
    tgt = Vector((0, 0, H * 0.5))
    ob.location = tgt + d.normalized() * H * 3
    ob.rotation_euler = (tgt - ob.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = ob
    return ob


def grid(paths, cols, out):
    """Tile PNGs into one JPEG with numpy (Blender's own Python has no PIL)."""
    import numpy as np
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = imgs[0].shape[:2]
    rows = (len(imgs) + cols - 1) // cols
    big = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for i, a in enumerate(imgs):
        r, c = divmod(i, cols)
        big[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = a
    out_im = bpy.data.images.new('grid', cols * w, rows * h, alpha=False)
    out_im.pixels = big.ravel()
    out_im.filepath_raw = out
    out_im.file_format = 'JPEG'
    out_im.save()
    bpy.data.images.remove(out_im)


def hsv(h, s, v):
    i = int(h * 6) % 6
    f = h * 6 - int(h * 6)
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    return [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)][i]


def debug_picture(mesh_ob, H, out, tmp):
    """Every vertex coloured by its strongest bone, straight from the front and from its left side, at rest."""
    fixed = {'root': (0.1, 0.1, 0.1), 'hips': (0.2, 0.3, 0.9), 'spine': (0.1, 0.7, 0.9), 'chest': (0.9, 0.3, 0.8),
             'neck': (0.95, 0.95, 0.95), 'head': (0.95, 0.75, 0.45), 'prop': (0.5, 0.5, 0.5)}
    limb = {'shoulder': 0.0, 'upper_arm': 0.08, 'forearm': 0.16, 'hand': 0.5, 'thigh': 0.3, 'shin': 0.38, 'foot': 0.6}
    palette = {}
    for b in BONES:
        n = b[0]
        if n in fixed:
            palette[n] = fixed[n]
        else:
            base, side = n.split('.')
            palette[n] = hsv(limb[base], 0.9, 1.0 if side == 'L' else 0.55)
    me = mesh_ob.data
    attr = me.color_attributes.new('bone', 'FLOAT_COLOR', 'POINT')
    names = {g.index: g.name for g in mesh_ob.vertex_groups}
    for v in me.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        c = palette[names[best.group]] if best else (0.1, 0.1, 0.1)
        attr.data[v.index].color = (*c, 1.0)
    mat = bpy.data.materials.new('bone_colours')
    mat.use_nodes = True
    nt = mat.node_tree
    a = nt.nodes.new('ShaderNodeAttribute')
    a.attribute_name = 'bone'
    em = nt.nodes.new('ShaderNodeEmission')
    nt.links.new(a.outputs['Color'], em.inputs['Color'])
    nt.links.new(em.outputs['Emission'], nt.nodes['Material Output'].inputs['Surface'])
    saved = [s.material for s in mesh_ob.material_slots]
    me.materials.clear()
    me.materials.append(mat)
    shots = []
    sc = bpy.context.scene
    res = sc.render.resolution_x
    sc.render.resolution_x = sc.render.resolution_y = res * 2
    for view in ('straight', 'side'):
        cam = camera(H, view)
        p = os.path.join(tmp, 'debug_%s.png' % view)
        bpy.context.scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        shots.append(p)
        bpy.data.objects.remove(cam)
    grid(shots, 2, out)
    sc.render.resolution_x = sc.render.resolution_y = res
    me.materials.clear()
    for m in saved:
        me.materials.append(m)
    me.color_attributes.remove(me.color_attributes['bone'])
    bpy.data.materials.remove(mat)


def motion_picture(rig, made, H, frames, out, tmp):
    cam = camera(H, 'front')
    shots = []
    for clip in made:
        rig.animation_data.action = bpy.data.actions[clip['name']]
        n = clip['frames']
        for k in range(frames):
            span = frames if clip['loop'] else max(frames - 1, 1)     # a loop's last frame is its first
            bpy.context.scene.frame_set(1 + round((n - 1) * k / span))
            p = os.path.join(tmp, '%s_%02d.png' % (clip['name'], k))
            bpy.context.scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            shots.append(p)
    grid(shots, frames, out)
    bpy.data.objects.remove(cam)


def main():
    o = args()
    folder = os.path.abspath(o['folder'])
    asset = os.path.basename(folder.rstrip('\\/'))
    jp = os.path.join(folder, asset + '.json')
    cfg = {}
    if os.path.isfile(jp):
        with open(jp, encoding='utf-8') as f:
            cfg = json.load(f).get('rig', {})
    clip_set = o['clips'] or cfg.get('clips', '')
    if clip_set not in CLIP_SETS:
        raise SystemExit('fdy_rig: no clip set %r (one of %s): give --clips or "rig": {"clips": ...} in %s'
                         % (clip_set, ', '.join(CLIP_SETS), jp))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    src = os.path.join(folder, asset + '.fbx')
    if not os.path.isfile(src):             # Z1 keeps the kit's name (<asset>_trellis.fbx): take the folder's own model
        src = os.path.join(folder, sorted(f for f in os.listdir(folder)
                                          if f.lower().endswith('.fbx') and not f.endswith('_rigged.fbx'))[0])
    mesh_ob = import_model(src)
    vs = [v.co for v in mesh_ob.data.vertices]
    H = max(v.z for v in vs) - min(v.z for v in vs)
    centre = Vector(((max(v.x for v in vs) + min(v.x for v in vs)) / 2, (max(v.y for v in vs) + min(v.y for v in vs)) / 2,
                     min(v.z for v in vs)))
    if 'centre' in cfg:
        centre = Vector((cfg['centre'][0] * H, cfg['centre'][1] * H, centre.z))
    J = joints_for(H, cfg)
    rig = build_armature(J, centre)
    weigh(mesh_ob, rig, J, H, cfg, centre)
    made = make_actions(rig, CLIP_SETS[clip_set]())
    tmp = os.path.join(bpy.app.tempdir or folder, 'fdy_rig_' + asset)
    os.makedirs(tmp, exist_ok=True)
    setup_render(int(o['res']), int(o['samples']))
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion()
    bpy.context.view_layer.update()
    if o['debug'] == '1':
        debug_picture(mesh_ob, H, os.path.join(folder, asset + '_rig_debug.jpg'), tmp)
    if o['no-preview'] != '1':
        motion_picture(rig, made, H, int(o['frames']), os.path.join(folder, asset + '_motion.jpg'), tmp)
    export(rig, mesh_ob, os.path.join(folder, asset + '_rigged.fbx'))
    report = {'asset': asset, 'height_m': round(H, 3), 'clip_set': clip_set, 'fps': FPS, 'clips': made,
              'bones': [b[0] for b in BONES], 'joints_m': {k: [round(c, 3) for c in v + centre] for k, v in J.items()},
              'made_by': 'ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py', 'unity': 'not yet seen in Unity'}
    with open(os.path.join(folder, asset + '_rig.json'), 'w', encoding='utf-8') as f:
        json.dump(report, f, indent=1)
    print('fdy_rig:', asset, 'H %.2f' % H, 'clips:', ', '.join(c['name'] for c in made))


if __name__ == '__main__':
    main()
