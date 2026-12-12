"""Flag Drill Yard, zone 3 (the east band gallery, the reviewing stand with the sabre arches, the terrace, the king's
flagpole, the exit): every number the zone's rules use.

Copied by hand from the builder C# (Assets/Scripts/PawnRush/FlagDrillYardBuilder.cs EastGallery() / Stand(),
FlagDrillYardBuilder.Devices.cs SabreRows(), FlagDrillYardMovers.cs `FlagDrillYardTimes`). The C# wins: run
  python z3_layout.py --check
outside Blender to compare this file with it. Game frame: x east, y up, z north, metres; entry (0, 0, 0), exit
(0, 12, 136). Nothing here changes the game.
"""
import os
import re
import sys

# ---------------------------------------------------------------- heights and rails (FlagDrillYardBuilder)
BRIDGE_Y, EAST_Y, STAND_Y = 10.5, 11.0, 12.0
EXIT_Z, PARAPET, RAIL = 136.0, 1.2, 0.2

# ---------------------------------------------------------------- the east gallery (EastGallery())
BRIDGE_X, BRIDGE_Z0, BRIDGE_Z1 = 18.0, 48.0, 52.0
EAST_RAMP_X = 22.0                       # the bridge ramp E: x 18 -> 22, y 10.5 -> 11
EAST_X0, EAST_X1, EAST_Z0, EAST_WALK_Z0 = 18.0, 26.0, 46.0, 54.0
EAST_RAMP_Z0, EAST_RAMP_Z1, EAST_LAND_Z1 = 100.0, 106.5, 110.0
BAND_X, BAND_DRUM_X = 25.0, 24.55        # bandsmen at x 25, their drums on the west side (they face -x)
BAND_Z = [60.0, 66.0, 72.0, 78.0, 84.0, 90.0, 96.0]     # for (z = 60; z < 98; z += 6)

# ---------------------------------------------------------------- the reviewing stand and the terrace (Stand())
STAND_X, STAND_Z0, FORE_Z1, STAND_Z1 = 18.0, 106.0, 109.0, 128.0
AISLE_X, BALUSTRADE = 7.0, 2.4           # the officers' seats: x 7..18 either side, 2.4 m high, z 109..128
SEATED_DX = 2.2                          # seated officers at s * (AisleX + 2.2) on the seats
SEATED_Z = [111.0, 114.5, 118.0, 121.5, 125.0]          # for (z = ForeZ1 + 2; z < StandZ1 - 1; z += 3.5)
TERRACE_X, EXIT_HALF = 12.0, 6.0
EXIT_POST = (0.6, 4.5, 0.6)              # w, h, d of each exit post (x +-6, z 135.4..136)
EXIT_LINTEL_Y, EXIT_LINTEL = 4.8, (2 * 6.0 + 0.6, 0.6, 0.6)   # centre height over the deck; size (a picture)
KINGS_POLE = (-10.0, 132.0)
KINGS_POLE_D, KINGS_POLE_H, KINGS_FOOT_H = 1.2, 24.0, 0.8    # diameter 2R * .5 = 1.2 (YardKit takes a diameter)
KINGS_FOOT_W = 2 * 1.2                   # the foot block KingsPole +- KingsPoleR
TRUMPETERS = [(-4.5, 134.5), (4.5, 134.5)]

# ---------------------------------------------------------------- the sabre arches (FlagDrillYardTimes, SabreRows())
ARCH_ROWS_Z = [110.0, 113.0, 116.0, 119.0, 122.0, 125.0]
ARCH_X = [-3.0, 3.0]
ARCH_W, ROW_D, GUARD_H = 2.0, 1.0, 2.3
GUARD_X = [-5.5, 0.0, 5.5]               # (-AisleX + edge) / 2, 0, (AisleX - edge) / 2 with edge = -4
OFFICER_OUT = 0.3                        # officers at x0 - .3 and x1 + .3 of each arch
HAND_Y, BLADE_L, BLADE_T, RAISED_DEG = 1.3, 0.95, 0.05, 80.0

# ---------------------------------------------------------------- the people as the builder draws them (pictures)
PERSON_D, PERSON_BODY_H, HEAD_D = 0.5, 1.3, 0.38
BEARSKIN_D, BEARSKIN_H, BEARSKIN_Y = 0.46, 0.7, 1.95

# ---------------------------------------------------------------- the rules' own grid (not in the C#)
BAY_PITCH = 2.0          # R03: one balustrade bay (A06) every ~2 m, a post (A07) at every joint, corner and end
FLAG = 2.0               # R02: flagstone size

# The C# names of the constants above, to check this file against the builder.
CS_NAMES = {
    'BridgeY': BRIDGE_Y, 'EastY': EAST_Y, 'StandY': STAND_Y, 'ExitZ': EXIT_Z, 'Parapet': PARAPET, 'Rail': RAIL,
    'BridgeX': BRIDGE_X, 'BridgeZ0': BRIDGE_Z0, 'BridgeZ1': BRIDGE_Z1, 'EastRampX': EAST_RAMP_X,
    'EastX0': EAST_X0, 'EastX1': EAST_X1, 'EastZ0': EAST_Z0, 'EastWalkZ0': EAST_WALK_Z0,
    'EastRampZ0': EAST_RAMP_Z0, 'EastRampZ1': EAST_RAMP_Z1, 'EastLandZ1': EAST_LAND_Z1,
    'StandX': STAND_X, 'StandZ0': STAND_Z0, 'ForeZ1': FORE_Z1, 'StandZ1': STAND_Z1, 'AisleX': AISLE_X, 'Balustrade': BALUSTRADE,
    'TerraceX': TERRACE_X, 'ExitHalf': EXIT_HALF, 'GuardH': GUARD_H, 'KingsPoleH': KINGS_POLE_H,
    'ArchW': ARCH_W, 'RowD': ROW_D,
}


def check(repo):
    """Compare with the C# consts and arrays; returns the list of differences (empty = in step)."""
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
    for arr, here in (('ArchRowsZ', ARCH_ROWS_Z), ('ArchX', ARCH_X)):
        m = re.search(arr + r'\s*=\s*\{([^}]*)\}', src)
        cs = [float(t.strip().rstrip('f')) for t in m.group(1).split(',')] if m else None
        if cs != here:
            bad.append('%s: here %s, C# %s' % (arr, here, cs))
    m = re.search(r'KingsPole = new Vector2\((-?[\d.]+)f, (-?[\d.]+)f\)', src)
    if not m or (float(m.group(1)), float(m.group(2))) != KINGS_POLE:
        bad.append('KingsPole: here %s, C# %s' % (KINGS_POLE, m.groups() if m else None))
    m = re.search(r'KingsPoleR = (-?[\d.]+)f', src)
    if not m or abs(float(m.group(1)) * 2 * .5 - KINGS_POLE_D) > 1e-6:
        bad.append('KingsPoleR: diameter here %g, C# R %s' % (KINGS_POLE_D, m.group(1) if m else None))
    for text in ('Person(b.parent, "FDY trumpeter", V(-4.5f, StandY, 134.5f)', 'V(25f, EastY, z)', 'V(24.55f, EastY + .9f, z)',
                 'z < 98f; z += 6f', 's * (AisleX + 2.2f), StandY + Balustrade', 'z += 3.5f', 'deck + 1.3f', 'V(.95f, .05f, .05f)',
                 'x0 - .3f, x1 + .3f', 'StandY + 4.5f, ExitZ - .6f, ExitZ'):
        if text not in src:
            bad.append('not found in the C#: ' + text)
    return bad


# ---------------------------------------------------------------- the assets (pictures in Docs/PawnRush/ConceptArt/
# FlagDrillYardAssets/Z3_band_stand_terrace): name -> list of (foot x, foot y, foot z, facing (dx, dz), box (w, h, d)).
# The box is what the model is fitted to; the facing is the model's front. Balustrade bays and posts are placed by
# the R03 rule in z3_rules.py, not listed here.
def asset_places():
    guards, officers, seated = [], [], []
    for z in ARCH_ROWS_Z:
        for x in GUARD_X:
            guards.append((x, STAND_Y, z, (0.0, -1.0), (0.6, GUARD_H, 0.5)))        # they face the stand's way in (south)
        for ax in ARCH_X:
            x0, x1 = ax - ARCH_W / 2, ax + ARCH_W / 2
            officers.append((x0 - OFFICER_OUT, STAND_Y, z, (1.0, 0.0), (0.6, 1.9, 0.5)))    # each looks into its arch
            officers.append((x1 + OFFICER_OUT, STAND_Y, z, (-1.0, 0.0), (0.6, 1.9, 0.5)))
    for s in (-1.0, 1.0):
        for z in SEATED_Z:
            seated.append((s * (AISLE_X + SEATED_DX), STAND_Y + BALUSTRADE, z, (-s, 0.0), (0.7, 1.45, 0.8)))   # facing the aisle
    pole_x, pole_z = KINGS_POLE
    return {
        'Z3_A01_royal_guard': guards,
        'Z3_A02_sabre_officer': officers,
        'Z3_A03_seated_officer': seated,
        'Z3_A04_band_drummer': [(BAND_X, EAST_Y, z, (-1.0, 0.0), (0.7, 1.9, 0.6)) for z in BAND_Z],
        'Z3_A05_trumpeter': [(x, STAND_Y, z, (0.0, -1.0), (0.6, 1.9, 0.7)) for x, z in TRUMPETERS],
        'Z3_A08_exit_gateway': [(0.0, STAND_Y, EXIT_Z - 0.3, (0.0, -1.0), (2 * EXIT_HALF + 1.2, 5.1, 0.8))],
        'Z3_A09_kings_pole_foot': [(pole_x, STAND_Y, pole_z, (0.0, -1.0), (KINGS_FOOT_W, 2.8, KINGS_FOOT_W))],
        'Z3_A10_kings_pole_finial': [(pole_x, STAND_Y + KINGS_POLE_H - 0.6, pole_z, (0.0, -1.0), (1.3, 2.6, 1.3))],
    }


def rail_runs():
    """R03: every balustrade run as (name, (xa, ya, za), (xb, yb, zb), walk (dx, dz)): a and b lie on the judgment
    block's face toward the walk, at the foot of the bays; walk points from that face into where the player is. The
    rule keeps the art behind that face (2 cm proud at most), so the rails never move the way. From the C# parapet
    blocks (0.2 thick); sloped runs follow the ramps. The officers' seats (R04) are a 2.4 m block: their bays dress the
    block's upper 1.2 m from inside its faces."""
    E0, E1 = EAST_X0 + RAIL, EAST_X1 - RAIL
    S1 = STAND_Y + PARAPET
    return [
        # the east gallery (EastGallery()): south end over the bridge ramp (10.5 -> 11) and the landing
        ('gallery S ramp', (EAST_X0, BRIDGE_Y, EAST_Z0 + RAIL), (EAST_RAMP_X, EAST_Y, EAST_Z0 + RAIL), (0.0, 1.0)),
        ('gallery S', (EAST_RAMP_X, EAST_Y, EAST_Z0 + RAIL), (EAST_X1, EAST_Y, EAST_Z0 + RAIL), (0.0, 1.0)),
        ('gallery W south of the bridge', (E0, BRIDGE_Y, EAST_Z0), (E0, BRIDGE_Y, BRIDGE_Z0), (1.0, 0.0)),
        ('gallery W', (E0, EAST_Y, BRIDGE_Z1), (E0, EAST_Y, EAST_RAMP_Z0), (1.0, 0.0)),
        ('gallery E', (E1, EAST_Y, EAST_Z0), (E1, EAST_Y, EAST_RAMP_Z0), (-1.0, 0.0)),
        ('stand ramp W', (E0, EAST_Y, EAST_RAMP_Z0), (E0, STAND_Y, EAST_RAMP_Z1), (1.0, 0.0)),
        ('stand ramp E', (E1, EAST_Y, EAST_RAMP_Z0), (E1, STAND_Y, EAST_RAMP_Z1), (-1.0, 0.0)),
        ('stand platform E', (E1, STAND_Y, EAST_RAMP_Z1), (E1, STAND_Y, EAST_LAND_Z1), (-1.0, 0.0)),
        ('stand platform N', (EAST_X0, STAND_Y, EAST_LAND_Z1 - RAIL), (EAST_X1, STAND_Y, EAST_LAND_Z1 - RAIL), (0.0, -1.0)),
        # the stand's forecourt (Stand())
        ('stand S', (-STAND_X, STAND_Y, STAND_Z0 + RAIL), (STAND_X, STAND_Y, STAND_Z0 + RAIL), (0.0, 1.0)),
        ('stand W', (-STAND_X + RAIL, STAND_Y, STAND_Z0), (-STAND_X + RAIL, STAND_Y, FORE_Z1), (1.0, 0.0)),
        # the officers' seats (R04): the block's faces; the walk is outside the block
        ('seats W aisle', (-AISLE_X, S1, FORE_Z1), (-AISLE_X, S1, STAND_Z1), (1.0, 0.0)),
        ('seats E aisle', (AISLE_X, S1, FORE_Z1), (AISLE_X, S1, STAND_Z1), (-1.0, 0.0)),
        ('seats W front', (-STAND_X, S1, FORE_Z1), (-AISLE_X, S1, FORE_Z1), (0.0, -1.0)),
        ('seats E front', (AISLE_X, S1, FORE_Z1), (STAND_X, S1, FORE_Z1), (0.0, -1.0)),
        ('seats W back', (-STAND_X, S1, STAND_Z1), (-AISLE_X, S1, STAND_Z1), (0.0, 1.0)),
        ('seats E back', (AISLE_X, S1, STAND_Z1), (STAND_X, S1, STAND_Z1), (0.0, 1.0)),
        ('seats W outer', (-STAND_X, S1, FORE_Z1), (-STAND_X, S1, STAND_Z1), (-1.0, 0.0)),
        ('seats E outer', (STAND_X, S1, FORE_Z1), (STAND_X, S1, STAND_Z1), (1.0, 0.0)),
        # the terrace: west, east, and the north side but the exit's 12 m
        ('terrace W', (-TERRACE_X + RAIL, STAND_Y, STAND_Z1), (-TERRACE_X + RAIL, STAND_Y, EXIT_Z), (1.0, 0.0)),
        ('terrace E', (TERRACE_X - RAIL, STAND_Y, STAND_Z1), (TERRACE_X - RAIL, STAND_Y, EXIT_Z), (-1.0, 0.0)),
        ('terrace N W', (-TERRACE_X, STAND_Y, EXIT_Z - RAIL), (-EXIT_HALF - 0.3, STAND_Y, EXIT_Z - RAIL), (0.0, -1.0)),
        ('terrace N E', (EXIT_HALF + 0.3, STAND_Y, EXIT_Z - RAIL), (TERRACE_X, STAND_Y, EXIT_Z - RAIL), (0.0, -1.0)),
    ]


if __name__ == '__main__':
    if '--check' in sys.argv:
        repo = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', '..', '..'))
        diffs = check(repo)
        print('\n'.join(diffs) if diffs else 'z3_layout.py is in step with the C# (%d constants, ArchRowsZ, ArchX, KingsPole, people).' % len(CS_NAMES))
        sys.exit(1 if diffs else 0)
