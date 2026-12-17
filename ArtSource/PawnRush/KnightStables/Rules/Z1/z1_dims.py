"""Knight stables, zone 1 (the forecourt, the stall aisle, the hay bale stair, the loft, the ramp): its numbers.

The numbers live in one place, the grey box's C# (Assets/Scripts/PawnRush/KnightStablesBuilder.cs and the times in
KnightStablesMovers.cs's KnightStablesTimes). This module reads their `const` / `static readonly` declarations at run
time, so the rules never keep a copy that can drift. Pure Python (no Blender): `python z1_dims.py` prints the zone's
numbers and checks that every name the rules use was found.

Frames: the C# section frame is x east, y up, z north, metres, the entry at (0, 0, 0). Blender's is X east, Y north,
Z up, so a C# point (x, y, z) is the Blender point (x, z, y) - see `bl()`.
"""
import math
import os
import re
import sys
from types import SimpleNamespace

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', '..'))
SCRIPTS = os.path.join(REPO, 'Assets', 'Scripts', 'PawnRush')
BUILDER_FILES = ['KnightStablesBuilder.cs', 'KnightStablesBuilder.Devices.cs', 'KnightStablesBuilder.Sheet.cs']
TIMES_FILE = 'KnightStablesMovers.cs'

DECL = re.compile(r'\b(?:const|static\s+readonly)\s+(?:float|int|Vector2)(?:\s*\[\s*\])?\s+(.*?);', re.S)


def _strip_comments(text):
    return re.sub(r'//[^\n]*', '', text)


def _split_top(body):
    """Split `A = 1f, B = { 2f, 3f }, C = f(x, y)` at the commas outside brackets."""
    parts, depth, cur = [], 0, ''
    for ch in body:
        if ch in '({[':
            depth += 1
        elif ch in ')}]':
            depth -= 1
        if ch == ',' and depth == 0:
            parts.append(cur)
            cur = ''
        else:
            cur += ch
    if cur.strip():
        parts.append(cur)
    return parts


def _to_python(expr):
    e = expr.strip()
    e = re.sub(r'new\s+Vector2\s*\(', '(', e)
    e = re.sub(r'(\d+\.\d*|\.\d+|\d+)f\b', r'\1', e)
    e = e.replace('Mathf.Deg2Rad', '(math.pi / 180.0)').replace('Mathf.Rad2Deg', '(180.0 / math.pi)')
    e = e.replace('Mathf.Tan', 'math.tan').replace('Mathf.Sqrt', 'math.sqrt').replace('Mathf.Abs', 'abs')
    e = e.replace('{', '[').replace('}', ']')
    return e


def _read(paths, names, extra=None):
    """Evaluate the declarations of `paths` in order into `names` (a dict); returns the names that would not evaluate."""
    failed = []
    for path in paths:
        with open(path, encoding='utf-8') as f:
            text = _strip_comments(f.read())
        for m in DECL.finditer(text):
            for part in _split_top(m.group(1)):
                if '=' not in part:
                    continue
                name, expr = part.split('=', 1)
                name = name.strip()
                if not re.match(r'^[A-Za-z_]\w*$', name):
                    continue
                scope = dict(names)
                scope['math'] = math
                if extra:
                    scope.update(extra)
                try:
                    names[name] = eval(_to_python(expr), {'__builtins__': {'abs': abs}}, scope)
                except Exception:
                    failed.append(name)
    return failed


def load():
    times = {}
    t_failed = _read([os.path.join(SCRIPTS, TIMES_FILE)], times)
    builder = {}
    b_failed = _read([os.path.join(SCRIPTS, f) for f in BUILDER_FILES], builder, {'T': SimpleNamespace(**times)})
    return SimpleNamespace(**builder), SimpleNamespace(**times), b_failed + ['T.' + n for n in t_failed]


C, T, FAILED = load()

# The names zone 1's rules read (a missing one means the C# changed: rename here, never copy a number in).
USED = ['LandingY', 'LoftY', 'Wall', 'CourtX', 'CourtZ0', 'BarX0', 'BarX1', 'BarZ0', 'BarZ1', 'BarEave', 'AisleZ0', 'AisleZ1',
        'DoorX', 'AisleEndX', 'HalfDoor', 'StallRoofBack', 'StallRoofEave', 'StallRoofOver', 'StallRoofT', 'WestX0', 'WestX1',
        'WingZ0', 'WingZ1', 'WingTop', 'InX0', 'InX1', 'Pile1Z', 'Pile2Z', 'Pile1N', 'Pile2N', 'LandingZ0', 'LoftZ0',
        'StackCutX', 'StackCutY', 'WalkX0', 'WalkX1', 'StackZ0', 'DoorZ0', 'DoorZ1', 'LoftFloor', 'StallHay', 'LadderHole',
        'PitHalf', 'PitX0', 'PitX1', 'LadderX', 'RampTopX', 'RampFootX', 'WingEave', 'WingRidge', 'WingOver', 'WingRoofT',
        'WingTrussZ']
USED_T = ['NeckX', 'NeckSide', 'NeckReach', 'NeckLow', 'NeckHigh', 'NeckWide', 'BaleH', 'BaleD', 'HatchZ', 'HatchL', 'SweepL']

# ---------------------------------------------------------------- zone 1's own choices (not in the C#: art only)
BALE_L = 1.5                 # A01's length: the stair's 9 m columns take six
PANEL_W = 1.5                # A03's width: a half-door run takes round(length / 1.5) panels, stretched to fit
MERLON_STEP = 2.0            # as KnightStablesBuilder.Merlons
GATE_W, GATE_H, GATE_D = 7.6, 6.2, .9   # A15 as drawn (opening 6 x 4.5)

# The forecourt's and the stall aisle's props as the C# places them (KnightStablesBuilder.Forecourt, .Sheet): these sit in
# method bodies, not in declarations, so they are copied here - keep them in step with the C#.
TROUGH = (-9.0, 1.0)          # x, z; 1 x 0.9 x 3 along z
MOUNTING_BLOCK = (9.0, 2.0)   # 1.2 x 0.8 x 1.2
BARREL = (-11.2, 3.1)
CRATE = (11.2, -0.9)
CALM_S = [-36.5, -26.0, -16.0, -6.0]   # x of the calm knights in the south stalls (z 6.9, facing north)
CALM_N = [-21.0, -11.0, -1.0]          # in the north stalls (z 15.1, facing south)
PARTITION_S = [-33.5, -28.5, -23.5, -18.5, -13.5, -8.5]
PARTITION_N = [-28.5, -23.5, -18.5, -13.5, -8.5, -3.5]
RACK_S = [-36.5, -31.0, -26.0, -21.0, -16.0, -11.0, -5.75]   # .Sheet: the stalls' back-wall hay racks, y 1.7
RACK_N = [-29.5, -26.0, -21.0, -16.0, -11.0, -6.0, 0.0]
RAMP_POSTS = [-26.0, -20.0, -15.0]


def bl(x, y, z):
    """C# section point -> Blender point."""
    return (x, z, y)


def report():
    missing = [n for n in USED if not hasattr(C, n)] + ['T.' + n for n in USED_T if not hasattr(T, n)]
    print('repo:', REPO)
    print('read failed (not used by zone 1 unless listed as missing):', ', '.join(FAILED) or '-')
    print('missing:', ', '.join(missing) or '-')
    for n in USED:
        print('  %-16s %s' % (n, getattr(C, n, '?')))
    for n in USED_T:
        print('  T.%-14s %s' % (n, getattr(T, n, '?')))
    return not missing


if __name__ == '__main__':
    sys.exit(0 if report() else 1)
