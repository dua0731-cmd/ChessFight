"""Knight stables, zone 3 (the tack wall, the bucking-knight bridge, the gatehouse): every number the zone's rules use.

Copied by hand from the builder C# (Assets/Scripts/PawnRush/KnightStablesBuilder.cs, .Devices.cs, .Sheet.cs,
KnightStablesMovers.cs `KnightStablesTimes`). knight_stables_layout.py (the design twin) is older here: its bridge is
z 94..100, the C# 94..104 since the bridge was widened (user 12-10) - the C# wins.

Run outside Blender to check this file against the C#:
  python z3_layout.py --check
Game frame: x east, y up, z north, metres.
"""
import os
import re
import sys

# ---------------------------------------------------------------- heights
TOWER_Y = 11.5        # the tower's top, the bridge deck, the gatehouse's wall-walk
ROOF_Y = 7.0          # the forge ridge: the tack wall's foot
PARAPET = 1.2         # the tower's parapet

# ---------------------------------------------------------------- the tower and the tack wall (beat 5)
TOWER_X0, TOWER_X1, TOWER_Z0, TOWER_Z1 = 30.0, 40.0, 82.0, 94.0
TACK_X0, TACK_X1 = 33.0, 37.0
STRAP = 0.15          # a strap's depth off the face
TACK_COLS, TACK_ROWS = 3, 5
ROW_H = (TOWER_Y - ROOF_Y) / TACK_ROWS           # 0.9
RACK_Y = TOWER_Y + 2.1                           # the harness rack's beam (Sheet.cs)
BRIDGE_X1 = 38.0                                 # (the tower's north parapet stops at the bridge)

# ---------------------------------------------------------------- the bridge and the bucking knights (beat 6)
BRIDGE_X0, BRIDGE_Z0, BRIDGE_Z1 = 8.0, 94.0, 104.0
BOARD_H = 2.6
BRIDGE_WALL_T = 1.0
KN_WALL_H = 4.0
KN_BACK_X0, KN_BACK_X1, KN_BLOCK_X, KN_BACK_H, KN_BELLY_Y, KN_BACK_HALF_Z = -0.5, 0.5, 1.2, 1.9, 1.0, 1.3
KN_LENGTH, KN_HALF_W, KN_WIRE, KN_RUMP_GAP, KN_NOOK, KN_LINING, KN_DIVIDER_H = 2.6, 0.5, 0.6, 0.25, 1.5, 0.15, 2.6
KN_FLOOR_H, KN_STONE_H, KN_STONE_D, KN_STRAW_X0, KN_STRAW_X1 = 0.8, 0.4, 0.9, 8.9, 30.35
KN_WOOD_X, KN_WOOD_MID_X, KN_WOOD_HALF_Z, KN_WOOD_H, KN_WOOD_TOP = 1.2, 0.85, 0.72, 0.5, 1.0
KN_POST_GAP = 1.15
ROWS_X = [27.7, 23.5, 19.3, 15.1, 10.9]          # KnightStablesTimes.RowsX: each row's knights' front feet
LANES_Z = [97.15, 100.85]                        # KnightStablesTimes.LanesZ: the middle of each lane's back
PIERS_X = [12.0, 20.0, 28.0]
BUCK_DEG = 30.0                                  # KnightStablesBucking: the rump lifts about the front feet
NECK_PIVOT = (-0.35, KN_BACK_H - 0.1)            # the head pivot in the knight's own frame (x rump->head, y up)

# ---------------------------------------------------------------- the gatehouse
GATE_X0, GATE_X1, GATE_Z0, GATE_Z1, EXIT_HALF = -8.0, 8.0, 90.0, 106.0, 2.0
GATE_WALL_T, GATE_WALL_H = 0.8, 1.6
GATE_TOWER_R, GATE_TOWER_X, GATE_TOWER_ZS, GATE_TOWER_ZN = 3.0, 5.5, 93.0, 104.0
GATE_TOWER_TOP, GATE_FRAME_H, GATE_POST_Z0, GATE_POST_Z1 = 7.5, 4.6, 96.2, 100.8

# ---------------------------------------------------------------- the rules' own grid (not in the C#)
MERLON_PITCH = 2.0      # the C#'s Merlons() step
COURSE = 0.5            # stone course height for the walls' texture: 11.5, 4.0, 19.0 fall on it; the parapets' 1.2 and 1.6 do not

# The C# names of the constants above, to check this file against the builder.
CS_NAMES = {
    'TowerY': TOWER_Y, 'RoofY': ROOF_Y, 'Parapet': PARAPET,
    'TowerX0': TOWER_X0, 'TowerX1': TOWER_X1, 'TowerZ0': TOWER_Z0, 'TowerZ1': TOWER_Z1, 'TackX0': TACK_X0, 'TackX1': TACK_X1, 'Strap': STRAP,
    'BridgeX0': BRIDGE_X0, 'BridgeX1': BRIDGE_X1, 'BridgeZ0': BRIDGE_Z0, 'BridgeZ1': BRIDGE_Z1, 'BoardH': BOARD_H,
    'KnBackX0': KN_BACK_X0, 'KnBackX1': KN_BACK_X1, 'KnBlockX': KN_BLOCK_X, 'KnBackH': KN_BACK_H, 'KnBellyY': KN_BELLY_Y, 'KnBackHalfZ': KN_BACK_HALF_Z,
    'KnLength': KN_LENGTH, 'KnHalfW': KN_HALF_W, 'KnWire': KN_WIRE, 'KnRumpGap': KN_RUMP_GAP, 'KnNook': KN_NOOK, 'KnLining': KN_LINING, 'KnDividerH': KN_DIVIDER_H,
    'KnFloorH': KN_FLOOR_H, 'KnStoneH': KN_STONE_H, 'KnStoneD': KN_STONE_D, 'KnStrawX0': KN_STRAW_X0, 'KnStrawX1': KN_STRAW_X1, 'KnWallH': KN_WALL_H,
    'KnWoodX': KN_WOOD_X, 'KnWoodMidX': KN_WOOD_MID_X, 'KnWoodHalfZ': KN_WOOD_HALF_Z, 'KnWoodH': KN_WOOD_H, 'KnWoodTop': KN_WOOD_TOP,
    'GateX0': GATE_X0, 'GateX1': GATE_X1, 'GateZ0': GATE_Z0, 'GateZ1': GATE_Z1, 'ExitHalf': EXIT_HALF,
    'BridgeWallT': BRIDGE_WALL_T, 'GateWallT': GATE_WALL_T, 'GateWallH': GATE_WALL_H, 'GateTowerR': GATE_TOWER_R, 'GateTowerX': GATE_TOWER_X,
    'GateTowerZS': GATE_TOWER_ZS, 'GateTowerZN': GATE_TOWER_ZN, 'GateTowerTop': GATE_TOWER_TOP, 'GateFrameH': GATE_FRAME_H,
    'GatePostZ0': GATE_POST_Z0, 'GatePostZ1': GATE_POST_Z1, 'KnPostGap': KN_POST_GAP,
}


def check(repo):
    """Compare with the C# consts; returns the list of differences (empty = in step)."""
    src = ''
    for name in ('KnightStablesBuilder.cs', 'KnightStablesMovers.cs'):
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
    for name, arr, here in (('RowsX', 'RowsX', ROWS_X), ('LanesZ', 'LanesZ', LANES_Z)):
        m = re.search(arr + r'\s*=\s*\{([^}]*)\}', src)
        cs = [float(t.strip().rstrip('f')) for t in m.group(1).split(',')] if m else None
        if cs != here:
            bad.append('%s: here %s, C# %s' % (name, here, cs))
    for k, v in (('TackCols', TACK_COLS), ('TackRows', TACK_ROWS)):
        if found.get(k) != v:
            bad.append('%s: here %s, C# %s' % (k, v, found.get(k)))
    return bad


def course_report():
    """Heights the stone texture's courses should divide (section 4-3 of the hand-over)."""
    out = []
    for name, h in (('tower', TOWER_Y), ('tower parapet', PARAPET), ('bridge wall over the deck', KN_WALL_H),
                    ('gatehouse parapet', GATE_WALL_H), ('gate tower', TOWER_Y + GATE_TOWER_TOP)):
        n = h / COURSE
        out.append('%-26s %5.2f m = %5.2f courses%s' % (name, h, n, '' if abs(n - round(n)) < 1e-6 else '  <- the top course is cut'))
    return out


if __name__ == '__main__':
    if '--check' in sys.argv:
        repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', '..'))
        diffs = check(repo)
        print('\n'.join(diffs) if diffs else 'z3_layout.py is in step with the C# (%d constants, RowsX, LanesZ).' % len(CS_NAMES))
        print('\n'.join(course_report()))
        sys.exit(1 if diffs else 0)
