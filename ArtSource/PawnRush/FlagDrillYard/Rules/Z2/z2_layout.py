"""Flag drill yard, zone 2 (the net tower and its yard, the west colour gallery, the crossbar bridge): every number the
zone's rules use.

Copied by hand from the builder C# (Assets/Scripts/PawnRush/FlagDrillYardBuilder.cs, .Devices.cs and
FlagDrillYardMovers.cs `FlagDrillYardTimes`). Read only: the C# wins; run the check after any C# change.

Run outside Blender to check this file against the C#:
  python z2_layout.py --check
Game frame: x east, y up, z north, metres. The section's entry is (0, 0, 0).
"""
import os
import re
import sys

# ---------------------------------------------------------------- levels (FlagDrillYardBuilder)
NET_Y1, NET_Y2 = 4.2, 8.4          # the net tower's lower and upper landings
GAL_NY, GAL_SY = 9.0, 10.0         # the west gallery's walk: north end (z 94), from z 50 south
BRIDGE_Y, SAFETY_Y = 10.5, 7.0     # the bridge's deck top, the safety nets
WALL, PARAPET, RAIL = 0.5, 1.2, 0.2

# ---------------------------------------------------------------- the net tower and its yard (beat 3)
TOWER_X0, TOWER_X1, TOWER_MID_X, TOWER_Z0, TOWER_Z1 = -27.0, -15.0, -19.0, 94.0, 104.0
NET_Z0, NET_Z1 = 95.0, 103.0
TOWER_RAMP_Z, TOWER_RAMP_X1 = 96.5, -21.4
YARD_X0, YARD_X1, YARD_Z1, FOREST_Z1 = -27.0, 18.0, 106.0, 94.0
COLOUR_ROOM = (TOWER_X0 + RAIL, -23.5, 99.5, TOWER_Z1 - RAIL, 3.2)   # x0, x1, z0, z1, height over the upper landing (NetTower())
COLOUR_ROOM_DOOR_X = -25.2
BENCH = ((-8.0, 0.45, 104.5), (4.0, 0.9, 1.0))                     # TowerYard(): centre, size
SERGEANT = (-12.0, 0.0, 104.0)                                     # TowerYard(): the drill sergeant
NET_INSTRUCTOR = (-13.2, 0.0, 104.4)                               # NetTower(): the whistle stand
SQUAD_OUT = 0.45                                                   # NetSquads(): a squad's feet off the net face
SQUAD_STEP = 0.8                                                   # NetSquads(): the three recruits' spacing along z

# ---------------------------------------------------------------- the west gallery (beat 4)
WEST_X0, WEST_X1, WEST_Z0, STORE_Z1 = -26.0, -18.0, 44.0, 48.0
WALK_X0, WALK_X1 = WEST_X0 + RAIL, WEST_X1 - RAIL
STORE_H_OVER = 3.0                                                 # the colour store rises 3 m over the walk (GalSY + 3)
GUARD_EDGES_IN = (-24.55, -19.45)                                  # ColourMarch(): the outer guards' inner edges
BANNERS_Z = (56.0, 65.0, 74.0, 83.0)                               # WestGallery(): z from 56 every 9 while < 92

# ---------------------------------------------------------------- the crossbar bridge and its safety nets (beat 5)
BRIDGE_X, BRIDGE_Z0, BRIDGE_Z1, BRIDGE_MAST_Z = 18.0, 48.0, 52.0, 50.0
NET_OUT, DECK_T, HOLE = 4.0, 0.5, 0.4
FIXED_X0 = [-18.0, -10.0, -4.0, 8.0, 14.0]
FIXED_X1 = [-14.0, -8.0, 4.0, 10.0, 18.0]
LADDER_X = [-16.0, -9.0, 3.0, 9.0]
NET_SPLIT_X = [-10.0, -4.0, 8.0]
GAL_RAMP_X = -21.0
HOISTER_OUT = 1.4                                                  # Crossbars(): a hoister's feet past the deck edge
MAST_R, MAST_H = 0.35, 16.0                                        # zone 1's masts (the bars ride the z 50 row)

# ---------------------------------------------------------------- the clock (FlagDrillYardTimes)
NET_COLS = 3
GUARD_ROWS_Z = [89.0, 83.0, 77.0, 71.0, 65.0, 59.0]
GUARDS_A_ROW = 6
GUARD_GAP, GUARD_H = 2.6, 2.3
COLOUR_X, GALLERY_IN = -22.0, 94.0
BAR_X0 = [-14.0, -8.0, 4.0, 10.0]
BAR_X1 = [-10.0, -4.0, 8.0, 14.0]
CANT = 12.0

# ---------------------------------------------------------------- the rules' own grid (not in the C#)
BAY = 2.0          # rails and balustrades: one bay every 2 m, a run's bays stretched or squeezed to fit it
POST_EVERY = 3     # a balustrade post (Z3_A07) at each run's ends and every 3 bays


def gal_y(z):
    """FlagDrillYardBuilder.GalY: the west gallery walk's height at z."""
    return GAL_SY if z <= 50.0 else GAL_NY + (GALLERY_IN - z) / (GALLERY_IN - 50.0) * (GAL_SY - GAL_NY)


def guard_edges():
    """ColourMarch(): the seven x edges of a row's six guard bodies."""
    return [WALK_X0, GUARD_EDGES_IN[0], COLOUR_X - GUARD_GAP / 2, COLOUR_X, COLOUR_X + GUARD_GAP / 2, GUARD_EDGES_IN[1], WALK_X1]


# The C# names of the constants above, to check this file against the builder.
CS_NAMES = {
    'NetY1': NET_Y1, 'NetY2': NET_Y2, 'GalNY': GAL_NY, 'GalSY': GAL_SY, 'BridgeY': BRIDGE_Y, 'SafetyY': SAFETY_Y,
    'Wall': WALL, 'Parapet': PARAPET, 'Rail': RAIL,
    'TowerX0': TOWER_X0, 'TowerX1': TOWER_X1, 'TowerMidX': TOWER_MID_X, 'TowerZ0': TOWER_Z0, 'TowerZ1': TOWER_Z1,
    'NetZ0': NET_Z0, 'NetZ1': NET_Z1, 'TowerRampZ': TOWER_RAMP_Z, 'TowerRampX1': TOWER_RAMP_X1,
    'YardX0': YARD_X0, 'YardX1': YARD_X1, 'YardZ1': YARD_Z1, 'ForestZ1': FOREST_Z1,
    'WestX0': WEST_X0, 'WestX1': WEST_X1, 'WestZ0': WEST_Z0, 'StoreZ1': STORE_Z1,
    'BridgeX': BRIDGE_X, 'BridgeZ0': BRIDGE_Z0, 'BridgeZ1': BRIDGE_Z1, 'BridgeMastZ': BRIDGE_MAST_Z,
    'NetOut': NET_OUT, 'DeckT': DECK_T, 'Hole': HOLE, 'GalRampX': GAL_RAMP_X, 'MastR': MAST_R, 'MastH': MAST_H,
    'GuardGap': GUARD_GAP, 'GuardH': GUARD_H, 'ColourX': COLOUR_X, 'GalleryIn': GALLERY_IN, 'Cant': CANT,
}
CS_ARRAYS = {'FixedX0': FIXED_X0, 'FixedX1': FIXED_X1, 'LadderX': LADDER_X, 'NetSplitX': NET_SPLIT_X,
             'GuardRowsZ': GUARD_ROWS_Z, 'BarX0': BAR_X0, 'BarX1': BAR_X1}
CS_INTS = {'NetCols': NET_COLS, 'GuardsARow': GUARDS_A_ROW}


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
    for k, v in list(CS_NAMES.items()) + list(CS_INTS.items()):
        if k not in found:
            bad.append('%s: not found in the C#' % k)
        elif abs(found[k] - v) > 1e-6:
            bad.append('%s: here %g, C# %g' % (k, v, found[k]))
    for k, here in CS_ARRAYS.items():
        m = re.search(r'\b' + k + r'\s*=\s*\{([^}]*)\}', src)
        cs = [float(t.strip().rstrip('f')) for t in m.group(1).split(',')] if m else None
        if cs != here:
            bad.append('%s: here %s, C# %s' % (k, here, cs))
    # numbers written inline in the C# (not named consts): look for them where this file says they are
    for what, pattern in (('colour room x1 -23.5, z0 99.5', r'TowerX0 \+ Rail, -23\.5f, NetY2, NetY2 \+ 3\.2f, 99\.5f'),
                          ('bench (-8, .45, 104.5) 4 x .9 x 1', r'V\(-8f, \.45f, 104\.5f\), V\(4f, \.9f, 1f\)'),
                          ('guard edges -24.55 / -19.45', r'-24\.55f.*-19\.45f'),
                          ('squad .45 off the net', r'faceX\[net\] \+ \.45f'),
                          ('hoister 1.4 past the edge', r'hw \+ 1\.4f')):
        if not re.search(pattern, src):
            bad.append('inline number moved: ' + what)
    return bad


if __name__ == '__main__':
    if '--check' in sys.argv:
        repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', '..'))
        diffs = check(repo)
        print('\n'.join(diffs) if diffs else 'z2_layout.py is in step with the C# (%d constants, %d arrays, inline numbers).'
              % (len(CS_NAMES) + len(CS_INTS), len(CS_ARRAYS)))
        sys.exit(1 if diffs else 0)
