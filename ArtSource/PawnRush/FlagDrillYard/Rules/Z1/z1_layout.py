"""Flag drill yard, zone 1 (the barracks gate, the parade ground, under the mast forest): every number the zone's rules use.

Copied by hand from the builder C# (Assets/Scripts/PawnRush/FlagDrillYardBuilder.cs, .Devices.cs, FlagDrillYardMovers.cs
`FlagDrillYardTimes`). Read, never changed from here: the C# wins.

Run outside Blender to check this file against the C#:
  python z1_layout.py --check
Game frame: x east, y up, z north, metres; the entry (0, 0, 0) at the barracks gate.
"""
import os
import re
import sys

# ---------------------------------------------------------------- the gate and the parade ground (1)
ROOM_X, WING_X, GATE_HALF, GATE_Z1, BARRACKS_H = 40.0, 50.0, 6.0, 6.0, 8.0
ARCADE_X, ARCADE_ROOF = 36.0, 4.5
PARADE_Z0, PARADE_Z1, FILL_Z0, TARGETS_X1, TARGETS_Z1 = 6.0, 30.0, 30.0, -18.0, 44.0
BAND_X0, BAND_Z1, FILL_TOP = 18.0, 46.0, 2.5
INSTRUCTOR = (-35.2, 18.0)          # (x, z) on the west wing's balcony
BALCONY_Y = 4.5
WALL = 0.5                          # the arcade's end walls

# the builder's pictures (literals in Barracks() / Parade(), not consts)
GATE_ARCH_Y, GATE_ARCH_H, GATE_ARCH_D = 6.6, 1.2, 1.2      # the lintel's centre height, its height and depth
GATE_POST_W = 0.6
PILLARS_Z = [9.0, 15.0, 21.0, 27.0]
BUTTS_X, BUTT_Z, BUTT_D = [-36.0, -31.0, -26.0], 42.5, 1.8
RACK = (-22.0, 33.0)
DRUMS_X, DRUM_Z, DRUMMER_Z = [24.0, 28.0, 32.0, 36.0], 38.0, 39.4

# ---------------------------------------------------------------- the mast forest (2)
FOREST_X, FOREST_Z0, FOREST_Z1, LOCKER_X, LOCKER_H = 18.0, 34.0, 94.0, 12.0, 2.2
MAST_X = [-12.0, -6.0, 6.0, 12.0]
MAST_Z = [40.0, 50.0, 60.0, 70.0, 80.0, 90.0]
MAST_R, MAST_H = 0.35, 16.0
LOCKER_PITCH, LOCKER_OUT = 5.0, 0.9           # the flag lockers: from ForestZ0 + 3 every 5 m, 0.9 out from the rail

# ---------------------------------------------------------------- FlagDrillYardTimes (the drill blocks and the halyards)
LANES_Z = [12.0, 18.0, 24.0]
LANE_DIR = [1, -1, 1]
LANE_AT = [0.0, 4.0, 8.0]
BLOCK, BLOCK_GAP, MARCH, ABOUT, ABOUT_TURN = 3.6, 12.0, 2.1, 10.2, 0.6
REACH = (ABOUT - ABOUT_TURN) * MARCH            # 20.16 m a leg
AISLE_X0, AISLE_X1 = [-12.0, -6.0, 6.0], [-6.0, 6.0, 12.0]
ROPE_LOW, ROPE_HIGH = 0.4, 1.0

# ---------------------------------------------------------------- the rules' own grid (not in the C#)
MERLON_PITCH = 2.0      # as the knight stables' Merlons() (the merlon model is theirs, Models/Z1/Z1_A14_merlon)
COURSE = 0.5            # stone course height for the walls' texture


def rope_low_x(row, aisle):
    """FlagDrillYardTimes.RopeLowX: the block's end alternates row by row."""
    return AISLE_X0[aisle] if (row + aisle) % 2 == 0 else AISLE_X1[aisle]


def rope_high_x(row, aisle):
    return AISLE_X1[aisle] if (row + aisle) % 2 == 0 else AISLE_X0[aisle]


def halyards():
    """The 18 halyards as HalyardRows() lays them: (row, aisle, z, x0 at the block, x1 at the hands, dir)."""
    out = []
    for r, z in enumerate(MAST_Z):
        for a in range(3):
            lo, hi = rope_low_x(r, a), rope_high_x(r, a)
            d = 1.0 if hi > lo else -1.0
            out.append((r, a, z, lo + d * MAST_R, hi - d * MAST_R, d))
    return out


def drill_blocks(visible_only=True):
    """The drill blocks DrillBlocks() builds (k -8 .. 8, only those that ever show), at t = 0 (offset LaneAt): (lane, k, x, z,
    heading +1 east / -1 west). visible_only drops the ones that at t = 0 stand inside the wings (|x| - Block/2 > RoomX)."""
    out = []
    for l, z in enumerate(LANES_Z):
        lo = LANE_AT[l] + min(0.0, LANE_DIR[l] * REACH)
        hi = LANE_AT[l] + max(0.0, LANE_DIR[l] * REACH)
        for k in range(-8, 9):
            x = k * BLOCK_GAP
            if x + hi + BLOCK / 2 < -ROOM_X - 2 or x + lo - BLOCK / 2 > ROOM_X + 2:
                continue
            at = x + LANE_AT[l]
            if visible_only and abs(at) - BLOCK / 2 > ROOM_X:
                continue
            out.append((l, k, at, z, LANE_DIR[l]))
    return out


def lockers():
    """The flag lockers: (side, x, z)."""
    out = []
    for s in (-1.0, 1.0):
        z = FOREST_Z0 + 3.0
        while z < FOREST_Z1 - 2.0:
            out.append((s, s * (LOCKER_X + LOCKER_OUT), z))
            z += LOCKER_PITCH
    return out


# The C# names of the constants above, to check this file against the builder.
CS_NAMES = {
    'RoomX': ROOM_X, 'WingX': WING_X, 'GateHalf': GATE_HALF, 'GateZ1': GATE_Z1, 'BarracksH': BARRACKS_H, 'ArcadeX': ARCADE_X,
    'ArcadeRoof': ARCADE_ROOF, 'ParadeZ0': PARADE_Z0, 'ParadeZ1': PARADE_Z1, 'FillZ0': FILL_Z0, 'TargetsX1': TARGETS_X1,
    'TargetsZ1': TARGETS_Z1, 'BandX0': BAND_X0, 'BandZ1': BAND_Z1, 'FillTop': FILL_TOP, 'BalconyY': BALCONY_Y, 'Wall': WALL,
    'ForestX': FOREST_X, 'ForestZ0': FOREST_Z0, 'ForestZ1': FOREST_Z1, 'LockerX': LOCKER_X, 'LockerH': LOCKER_H,
    'MastR': MAST_R, 'MastH': MAST_H,
    'Block': BLOCK, 'BlockGap': BLOCK_GAP, 'March': MARCH, 'About': ABOUT, 'AboutTurn': ABOUT_TURN,
    'RopeLow': ROPE_LOW, 'RopeHigh': ROPE_HIGH,
}
CS_ARRAYS = {'MastX': MAST_X, 'MastZ': MAST_Z, 'LanesZ': LANES_Z, 'LaneDir': LANE_DIR, 'LaneAt': LANE_AT,
             'AisleX0': AISLE_X0, 'AisleX1': AISLE_X1}
CS_LITERALS = ('new[] { -36f, -31f, -26f }', 'new[] { 24f, 28f, 32f, 36f }', 'new[] { 9f, 15f, 21f, 27f }', 'V(-22f, FillTop + .7f, 33f)',
               'V(x, FillTop + 1f, 42.5f)', 'V(x, FillTop + .4f, 38f)', 'V(x, FillTop, 39.4f)', 'z = ForestZ0 + 3f; z < ForestZ1 - 2f; z += 5f',
               'V(x + s * .9f, .6f, z)', 'V(0f, 6.6f, GateZ1 - .6f)')


def check(repo):
    """Compare with the C# consts; returns the list of differences (empty = in step)."""
    src = ''
    for name in ('FlagDrillYardBuilder.cs', 'FlagDrillYardBuilder.Devices.cs', 'FlagDrillYardMovers.cs'):
        with open(os.path.join(repo, 'Assets', 'Scripts', 'PawnRush', name), encoding='utf-8') as f:
            src += f.read()
    found = {}
    for decl in re.findall(r'public const (?:float|int) ([^;]+);', src):
        for m in re.finditer(r'(\w+)\s*=\s*(-?[\d.]+)f?\s*(?:,|$)', decl):
            found[m.group(1)] = float(m.group(2))
    bad = []
    for k, v in CS_NAMES.items():
        if k not in found:
            bad.append('%s: not found in the C#' % k)
        elif abs(found[k] - v) > 1e-6:
            bad.append('%s: here %g, C# %g' % (k, v, found[k]))
    for k, here in CS_ARRAYS.items():
        m = re.search(r'\b' + k + r'\s*=\s*\{([^}]*)\}', src)
        cs = [float(t.strip().rstrip('f')) for t in m.group(1).split(',')] if m else None
        if cs is None or [float(v) for v in here] != cs:
            bad.append('%s: here %s, C# %s' % (k, here, cs))
    m = re.search(r'Instructor\s*=\s*new Vector2\(([-\d.]+)f,\s*([-\d.]+)f\)', src)
    if not m or (float(m.group(1)), float(m.group(2))) != INSTRUCTOR:
        bad.append('Instructor: here %s, C# %s' % (INSTRUCTOR, m.groups() if m else None))
    for lit in CS_LITERALS:        # the pictures' literals this file copies
        if lit not in src:
            bad.append('literal not found in the C#: %s' % lit)
    return bad


def course_report():
    out = []
    for name, h in (('barracks / wings', BARRACKS_H), ('arcade storey', BARRACKS_H - ARCADE_ROOF), ('fill platforms', FILL_TOP),
                    ('locker rail', LOCKER_H)):
        n = h / COURSE
        out.append('%-20s %5.2f m = %5.2f courses%s' % (name, h, n, '' if abs(n - round(n)) < 1e-6 else '  <- the top course is cut'))
    return out


if __name__ == '__main__':
    if '--check' in sys.argv:
        repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', '..'))
        diffs = check(repo)
        print('\n'.join(diffs) if diffs else 'z1_layout.py is in step with the C# (%d constants, %d arrays, Instructor, %d literals).'
              % (len(CS_NAMES), len(CS_ARRAYS), len(CS_LITERALS)))
        blocks = drill_blocks()
        print('drill blocks shown at t = 0: %d (%s per lane) -> %d recruits; built: %d' % (
            len(blocks), [sum(1 for b in blocks if b[0] == l) for l in range(3)], 9 * len(blocks), len(drill_blocks(False))))
        print('halyards %d, lockers %d, masts %d' % (len(halyards()), len(lockers()), len(MAST_X) * len(MAST_Z)))
        print('\n'.join(course_report()))
        sys.exit(1 if diffs else 0)
