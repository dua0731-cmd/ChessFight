# The King's cabinet as built in R1126 (structure B, mirrored): a plan drawn from the builder's numbers
# (KingsCabinetBuilder*.cs, KingsCabinetTimes), and a few checks that the way stands on floors.
# The numbers are copied by hand from the C# - when the builder changes, change them here.
import math, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle, Wedge, Circle, Polygon

for f in ('/usr/share/fonts/truetype/nanum/NanumSquareRoundR.ttf', '/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf'):
    font_manager.fontManager.addfont(f)
plt.rcParams['font.family'] = 'NanumSquareRound'

LoftY, UpperY, BenchY, SillY, KingY = 4.4, 8.8, 13.2, 17.6, 22.0
Step1, Step2 = LoftY / 3, LoftY * 2 / 3
FanX, FanZ, FanR, WayHalf = 21.0, 52.0, 14.0, 4.5
FanIn, FanOut = FanR - WayHalf, FanR + WayHalf
ReceptionX1, ReceptionZ1 = 13.5, FanZ - FanIn
StepBoxZ0 = FanZ - FanOut
ScribeX0, ScribeX1, ScribeZ0, ScribeZ1 = -20.0, FanX, FanZ + FanIn, FanZ + FanOut
InkWallX = -18.5
MoonX, MoonZ, MoonR = ScribeX0, 81.0, 15.0
MoonIn, MoonOut = MoonR - WayHalf, MoonR + WayHalf
NorthZ0, NorthZ1 = MoonZ + MoonIn, MoonZ + MoonOut
CounterZ1 = 30.4

def pol(cx, cz, r, a):
    return (cx + r * math.cos(math.radians(a)), cz + r * math.sin(math.radians(a)))

# floors: (name, kind, data, height, colour)
FLOORS = [
    ('청원 마당', 'rect', (-24, 24, 0, 30), 0, '#e9e6df'),
    ('접수청', 'rect', (-24, 24, CounterZ1, 33.3), 0, '#e9e6df'),
    ('접수청', 'rect', (-24, ReceptionX1, CounterZ1, ReceptionZ1), 0, '#e9e6df'),
    ('분류청 첫 단', 'rect', (ReceptionX1, FanX, StepBoxZ0, ReceptionZ1), Step1, '#f3d9a4'),
    ('분류청 첫 단', 'ring', (FanX, FanZ, FanIn, FanOut, 270, 360), Step1, '#f3d9a4'),
    ('분류청 둘째 단', 'ring', (FanX, FanZ, FanIn, FanOut, 0, 90), Step2, '#eebf73'),
    ('등록 · 필경청', 'rect', (InkWallX + .15, ScribeX1, ScribeZ0, ScribeZ1), LoftY, '#e3a857'),
    ('잉크 벽 위', 'rect', (ScribeX0, InkWallX, ScribeZ0, ScribeZ1), UpperY, '#c98a5a'),
    ('반달 회랑', 'ring', (MoonX, MoonZ, MoonIn, MoonOut, 90, 270), UpperY, '#c98a5a'),
    ('대신 회랑', 'rect', (MoonX, 0, NorthZ0, NorthZ1), UpperY, '#c98a5a'),
    ('칸막이 위', 'rect', (0, 4, 92, 104), BenchY, '#b56f6f'),
    ('턱', 'rect', (4, 10, 92, 102), BenchY, '#b56f6f'),
    ('창턱', 'rect', (21, 29, 92, 99), SillY, '#a05a7a'),
    ('국왕의 방', 'rect', (6, 32, 104, 112), KingY, '#8c4a8c'),
]
for zq in (93.5, 96, 98.5, 101): FLOORS.append(('턱의 널', 'rect', (10, 12, zq - .75, zq + .75), BenchY, '#8a6f4e'))
for xq in (22.5, 25, 27.5): FLOORS.append(('창턱의 널', 'rect', (xq - .75, xq + .75, 99, 101), SillY, '#8a6f4e'))
# things that stand on a floor and are not walked on: (name, rect, top)
SOLIDS = [
    ('우편 자루', (-24, -10, 35.5, ReceptionZ1), 2.2),
    ('접수대', (-24, ReceptionX1, ReceptionZ1, ReceptionZ1 + .6), 1.4),
    ('분류대 1', (ReceptionX1 - .8, ReceptionX1, StepBoxZ0 + .5, ReceptionZ1 - .5), 1.1),
    ('분류대 2', (FanX + FanIn, FanX + FanOut, FanZ - .8, FanZ), Step1 + 1.1),
    ('분류대 3', (FanX, FanX + .8, ScribeZ0, ScribeZ1), Step2 + 1.1),
    ('첫 단 북쪽 분류대', (ReceptionX1, FanX, ReceptionZ1 - .6, ReceptionZ1), Step1 + 1.1),
    ('필경 책상', (-8, 14, 68.2, ScribeZ1), LoftY + 1.2),
]
SHUT = [  # shut masses (to the ceiling or 12 m)
    ('창구 건물', (-40, -24, 30, ScribeZ0)), ('동쪽 날개', (24, 40, 30, 33.3)),
    ('서가', (-8, ScribeX1, ScribeZ1, 75)), ('문서고', (4, 40, 75, 88)), ('문서고', (ScribeX1, 40, ScribeZ1 + .6, 75)),
    ('칸막이', (0, 4, 75, 92)), ('대신 집무실', (-40, 0, NorthZ1, 112)), ('', (0, 6, 104, 112)),
    ('비서실', (30, 40, 88, 104)), ('', (32, 40, 104, 112)),
    ('', (34.8, 40, 33.3, 38.2)), ('', (34.8, 40, 65.8, ScribeZ1 + .6)), ('', (-40, -34.6, ScribeZ0, 66.4)), ('', (-40, -34.6, 95.6, NorthZ1)),
]
KILL = [
    ('접수실 (닫힘)', (-24, ReceptionX1, ReceptionZ1 + .7, ScribeZ0)), ('', (ReceptionX1, FanX, ReceptionZ1 + .4, ScribeZ0)),
    ('어전 회의실 (어두운 아래)', (-40, 0, ScribeZ1 + .1, NorthZ1)), ('', (-40, MoonX - .1, ScribeZ0 + .1, ScribeZ1 + .1)),
    ('문서 우물', (4, 30, 88, 104)),
]
BoardAt = [(9.5, 0, 38), (34.457, Step1, 48.141), (24.387, Step2, 65.584)]
BoardYaw = [90, 1.0, 273.85]
LandAt = [(16.5, Step1, 38), (34.584, Step2, 55.387), (18.2, LoftY, 66)]
BoardW, BoardD, TableD = 2.0, 1.4, 3.0
BinNear, BinFar, BinHalf, BinRim = 1.6, 3.6, 1.2, .55
InkRail = [(15, 66), (-17.5, 66)]
ReelX, ReelZ, BenchLandZ = [-3.3, -2.0, -.7], 96.8, 100.2
ReelFrame = (0 - 98.0, 94.0)
def from_reel(x, z):
    return (ReelFrame[0] + z, ReelFrame[1] - x)

def in_ring(x, z, cx, cz, rin, rout, a0, a1):
    r = math.hypot(x - cx, z - cz)
    if r < rin - 1e-6 or r > rout + 1e-6: return False
    a = math.degrees(math.atan2(z - cz, x - cx)) % 360
    for k in (-360, 0, 360):
        if a0 - 1e-6 <= a + k <= a1 + 1e-6: return True
    return False

def floor_at(x, z):
    best = None
    for name, kind, d, h, _ in FLOORS:
        ok = (d[0] <= x <= d[1] and d[2] <= z <= d[3]) if kind == 'rect' else in_ring(x, z, *d)
        if ok and (best is None or h > best[1]): best = (name, h)
    return best

def solid_at(x, z):
    for name, d, top in SOLIDS:
        if d[0] <= x <= d[1] and d[2] <= z <= d[3]: return name
    for name, d in SHUT:
        if d[0] < x < d[1] and d[2] < z < d[3]: return name or '막음'
    if math.hypot(x - FanX, z - FanZ) < FanIn: return '분류 원통'
    return None

def yaw_vec(yaw, lx, lz):
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    return (lx * c + lz * s, -lx * s + lz * c)

def board_side(k):
    dx, dz = yaw_vec(BoardYaw[k], -(BoardW * .5 + .7), 0)
    return (BoardAt[k][0] + dx, BoardAt[k][2] + dz)

def bin_corners(k):
    out = []
    for lx, lz in ((-(BinHalf + BinRim - .075), -BinNear), (BinHalf + BinRim - .075, -BinNear), (BinHalf + BinRim - .075, -BinFar), (-(BinHalf + BinRim - .075), -BinFar)):
        dx, dz = yaw_vec(BoardYaw[k], lx, lz)
        out.append((BoardAt[k][0] + dx, BoardAt[k][2] + dz))
    return out

# the way: (beat, x, y, z, flight) - flight: reached in the air (a board's throw, a scroll, a basket)
WAY = []
def P(beat, x, y, z, flight=False): WAY.append((beat, x, y, z, flight))
hatch = -22 + 4 * 8
P('1 순번 띠', 0, 0, 0); P('1 순번 띠', 0, 0, 3); P('1 순번 띠', hatch, 0, 27)
P('2 창구 쪽문', hatch, 0, 28.5); P('2 창구 쪽문', hatch, 0, CounterZ1 + 1.5)
P('3 분류판', BoardAt[0][0], 0, BoardAt[0][2]); P('3 분류판', *LandAt[0], True)
step1 = [(LandAt[0][0] + 1, LandAt[0][2])] + [pol(FanX, FanZ, 11, a) for a in (285, 305, 325)] + [board_side(1)]
for x, z in step1: P('3 분류판', x, Step1, z)
P('3 분류판', BoardAt[1][0], Step1, BoardAt[1][2]); P('3 분류판', *LandAt[1], True)
step2 = [(LandAt[1][0], LandAt[1][2] + 1)] + [pol(FanX, FanZ, 11, a) for a in (30, 48, 62)] + [board_side(2)]
for x, z in step2: P('3 분류판', x, Step2, z)
P('3 분류판', BoardAt[2][0], Step2, BoardAt[2][2]); P('3 분류판', *LandAt[2], True)
P('4 잉크 수레', InkRail[0][0], LoftY, InkRail[0][1]); P('4 잉크 수레', InkWallX + .85, LoftY, InkRail[1][1]); P('4 잉크 수레', InkWallX - .7, UpperY, InkRail[1][1], True)
moon = []
a = 262.0
while a >= 98 - .01:
    moon.append(pol(MoonX, MoonZ, MoonR, a)); a -= 16.4
for x, z in moon: P('5 공고 두루마리', x, UpperY, z)
under = from_reel(ReelX[1], ReelZ - .45); setdown = from_reel(ReelX[1], BenchLandZ)
P('5 공고 두루마리', MoonX + 2, UpperY, under[1]); P('5 공고 두루마리', under[0], UpperY, under[1]); P('5 공고 두루마리', setdown[0], BenchY, setdown[1], True)
P('6 부서 바구니', 6, BenchY, 97.5); P('6 부서 바구니', 11, BenchY, 96, True); P('6 부서 바구니', 21.5, SillY, 95.5, True); P('6 부서 바구니', 25, SillY, 100, True)
P('7 국왕의 방', 25, KingY, 104.6, True); P('7 국왕의 방', 14, KingY, 109); P('7 국왕의 방', 12, KingY, 112)

CHECKPOINTS = [  # number, at, yaw, width, cover (x0, x1, z0, z1)
    (0, (0, 0, 1), 0, 10, None), (1, (0, 0, 32), 0, 10, (-24, 24, CounterZ1, 33.1)),
    (2, (17.5, LoftY, 66), 270, 6, (14, ScribeX1, ScribeZ0, ScribeZ1)), (3, (-21.5, UpperY, 66), 270, 6, (-23, InkWallX, ScribeZ0, ScribeZ1)),
    (4, (-18, UpperY, 96), 90, 6, (MoonX, -14, NorthZ0, NorthZ1)), (5, (6, BenchY, 97), 90, 6, (3, 10, 92, 102)),
    (6, (24, SillY, 95.5), 0, 6, (21, 29, 92, 99)), (7, (20, KingY, 106.5), 0, 6, (6, 32, 104, 112)),
]
def spots(cp):
    n, at, yaw, width, _ = cp
    gap = min(2.0, (width - 1) / 5.0)
    out = []
    for i in range(6):
        dx, dz = yaw_vec(yaw, (i - 2.5) * gap, 0)
        out.append((at[0] + dx, at[2] + dz))
    return out

def check():
    bad = 0
    def fail(msg):
        nonlocal bad
        bad += 1; print('FAIL  ' + msg)
    prev = None; length = 0.0; by_beat = {}
    for beat, x, y, z, flight in WAY:
        f = floor_at(x, z)
        if f is None or abs(f[1] - y) > .02: fail(f'way point ({x:.2f}, {y:.2f}, {z:.2f}) {beat}: floor there is {f}')
        s = solid_at(x, z)
        if s: fail(f'way point ({x:.2f}, {z:.2f}) {beat} is inside {s}')
        if prev is not None:
            d = math.dist((prev[0], prev[1], prev[2]), (x, y, z)); length += d; by_beat[beat] = by_beat.get(beat, 0) + d
            if not flight and abs(prev[1] - y) < .02:
                # walked: every half metre of the segment stands on the same floor and in no solid
                n = max(1, int(d / .5))
                for i in range(1, n):
                    qx, qz = prev[0] + (x - prev[0]) * i / n, prev[2] + (z - prev[2]) * i / n
                    if beat in ('1 순번 띠', '2 창구 쪽문'): continue   # the queue and the hatch (the counter wall) are devices
                    g = floor_at(qx, qz)
                    if g is None or abs(g[1] - y) > .02: fail(f'walk {beat} ({qx:.2f}, {qz:.2f}) at {y:.2f}: floor there is {g}')
                    s = solid_at(qx, qz)
                    if s: fail(f'walk {beat} ({qx:.2f}, {qz:.2f}) goes through {s}')
                    for k in range(3):
                        if k == 0 and beat != '3 분류판': continue
                        c = bin_corners(k); cx = sum(p[0] for p in c) / 4; cz = sum(p[1] for p in c) / 4
                        lx, lz = yaw_vec(-BoardYaw[k], qx - cx, qz - cz)
                        if abs(lx) < BinHalf + BinRim and abs(lz) < 1.0 and abs(BoardAt[k][1] - y) < .1: fail(f'walk ({qx:.2f}, {qz:.2f}) goes through bin {k + 1}')
        prev = (x, y, z)
    for k in range(3):
        f = floor_at(BoardAt[k][0], BoardAt[k][2])
        if f is None or abs(f[1] - BoardAt[k][1]) > .02: fail(f'board {k + 1} floor {f}')
        for cx, cz in bin_corners(k):
            g = floor_at(cx, cz)
            if g is None or abs(g[1] - BoardAt[k][1]) > .02: fail(f'bin {k + 1} corner ({cx:.2f}, {cz:.2f}) floor {g}')
            if solid_at(cx, cz): fail(f'bin {k + 1} corner in {solid_at(cx, cz)}')
        for a in range(0, 360, 30):
            tx, tz = BoardAt[k][0] + TableD / 2 * math.cos(math.radians(a)), BoardAt[k][2] + TableD / 2 * math.sin(math.radians(a))
            g = floor_at(tx, tz)
            if g is None or abs(g[1] - BoardAt[k][1]) > .02 or solid_at(tx, tz): fail(f'board {k + 1} turntable edge ({tx:.2f}, {tz:.2f}) floor {g} solid {solid_at(tx, tz)}')
        for side in (-1, 1):
            dx, dz = yaw_vec(BoardYaw[k], side, 0)
            lx, lz = LandAt[k][0] + dx, LandAt[k][2] + dz
            g = floor_at(lx, lz)
            if g is None or abs(g[1] - LandAt[k][1]) > .02 or solid_at(lx, lz): fail(f'board {k + 1} landing side {side} ({lx:.2f}, {lz:.2f}) floor {g} solid {solid_at(lx, lz)}')
        dx, dz = LandAt[k][0] - BoardAt[k][0], LandAt[k][2] - BoardAt[k][2]
        yaw = math.degrees(math.atan2(dx, dz)) % 360
        if abs((yaw - BoardYaw[k] + 180) % 360 - 180) > .2: fail(f'board {k + 1} faces {BoardYaw[k]} but its landing is at {yaw:.2f}')
        print(f'board {k + 1}: throw {math.hypot(dx, dz):.2f} m, up {LandAt[k][1] - BoardAt[k][1] - .3:.2f} m from its top')
    for cp in CHECKPOINTS:
        for sx, sz in spots(cp):
            g = floor_at(sx, sz)
            if g is None or abs(g[1] - cp[1][1]) > .02 or solid_at(sx, sz): fail(f'checkpoint {cp[0]} spot ({sx:.2f}, {sz:.2f}) floor {g} solid {solid_at(sx, sz)}')
    for name, d in KILL:
        for x in [d[0] + .05 + i * (d[1] - d[0] - .1) / 40 for i in range(41)]:
            for z in [d[2] + .05 + j * (d[3] - d[2] - .1) / 40 for j in range(41)]:
                g = floor_at(x, z)
                if g is not None and g[1] < 1.6 and not solid_at(x, z): fail(f'kill floor {name} holds floor {g} at ({x:.1f}, {z:.1f})'); break
            else: continue
            break
    for i, rx in enumerate(ReelX):
        ux, uz = from_reel(rx, ReelZ - .45); lx, lz = from_reel(rx, BenchLandZ)
        g, h = floor_at(ux, uz), floor_at(lx, lz)
        if g is None or abs(g[1] - UpperY) > .02: fail(f'reel {i + 1} stand ({ux:.2f}, {uz:.2f}) floor {g}')
        if h is None or abs(h[1] - BenchY) > .02: fail(f'reel {i + 1} landing ({lx:.2f}, {lz:.2f}) floor {h}')
    print(f'way length {length:.1f} m: ' + ', '.join(f'{k} {v:.0f}' for k, v in by_beat.items()))
    print('checks: ' + ('all pass' if bad == 0 else f'{bad} FAIL'))
    return bad, length

def draw(path, length):
    fig, ax = plt.subplots(figsize=(11, 14.2), dpi=110)
    ax.set_facecolor('#ffffff')
    ax.add_patch(Rectangle((-40.5, 30), 81, 82.5, fc='#f4f2ee', ec='#444', lw=1.6, zorder=0))
    for name, d in KILL:
        ax.add_patch(Rectangle((d[0], d[2]), d[1] - d[0], d[3] - d[2], fc='#2b2a33', ec='none', zorder=1))
    for name, kind, d, h, col in FLOORS:
        if kind == 'rect': ax.add_patch(Rectangle((d[0], d[2]), d[1] - d[0], d[3] - d[2], fc=col, ec='#555', lw=.6, zorder=2 + h / 10))
        else: ax.add_patch(Wedge((d[0], d[1]), d[3], d[4], d[5], width=d[3] - d[2], fc=col, ec='#555', lw=.6, zorder=2 + h / 10))
    ax.add_patch(Circle((FanX, FanZ), FanIn, fc='#b9a98c', ec='#555', lw=.8, zorder=3))
    for name, d in SHUT:
        ax.add_patch(Rectangle((d[0], d[2]), d[1] - d[0], d[3] - d[2], fc='#c9c5bd', ec='#777', lw=.5, hatch='///', zorder=4))
    for name, d, top in SOLIDS:
        ax.add_patch(Rectangle((d[0], d[2]), d[1] - d[0], d[3] - d[2], fc='#8a6f4e', ec='#444', lw=.5, zorder=5))
    ax.add_patch(Wedge((FanX, FanZ), FanOut + .4, 270, 90, width=.4, fc='#444', ec='none', zorder=6))
    ax.add_patch(Wedge((MoonX, MoonZ), MoonOut + .4, 90, 270, width=.4, fc='#444', ec='none', zorder=6))
    ax.add_patch(Rectangle((-24, 30), 48, .4, fc='#444', ec='none', zorder=6))
    for i in range(12):
        ax.add_patch(Rectangle((-22 + 4 * i - .5, 30), 1, .4, fc='#a99ce8', ec='none', zorder=7))
    for zq in (5, 9, 13, 17, 21, 25): ax.plot([-24, 24], [zq, zq], color='#8e1f2c', lw=1.2, zorder=3)
    for k in range(3):
        ax.add_patch(Circle((BoardAt[k][0], BoardAt[k][2]), TableD / 2, fc='#55565c', ec='none', zorder=8))
        ax.add_patch(Polygon(bin_corners(k), closed=True, fc='#e0943a', ec='#444', lw=.6, zorder=8))
        ax.annotate('', xy=(LandAt[k][0], LandAt[k][2]), xytext=(BoardAt[k][0], BoardAt[k][2]), arrowprops=dict(arrowstyle='->', color='#7a5cd6', lw=2.2), zorder=12)
    ax.plot([InkRail[0][0], InkRail[1][0]], [InkRail[0][1], InkRail[1][1]], color='#292433', lw=5, alpha=.55, zorder=8, solid_capstyle='butt')
    ax.add_patch(Rectangle((InkWallX, ScribeZ0), .15, 9, fc='#e0943a', ec='none', zorder=9))
    for rx in ReelX:
        ux, uz = from_reel(rx, ReelZ); ax.add_patch(Circle((ux, uz), .45, fc='#efe3c2', ec='#444', lw=.6, zorder=9))
    for zq in (93.5, 96, 98.5, 101): ax.add_patch(Rectangle((12.1, zq - .75), 1.5, 1.5, fc='#a99ce8', ec='#444', lw=.5, zorder=9))
    for xq in (22.5, 25, 27.5): ax.add_patch(Rectangle((xq - .75, 101.1), 1.5, 1.5, fc='#a99ce8', ec='#444', lw=.5, zorder=9))
    xs = [p[1] for p in WAY]; zs = [p[3] for p in WAY]
    ax.plot(xs, zs, color='#c8102e', lw=2.2, zorder=11)
    ax.plot(xs, zs, 'o', color='#c8102e', ms=2.5, zorder=11)
    for cp in CHECKPOINTS:
        ax.plot([cp[1][0]], [cp[1][2]], marker='s', ms=11, mfc='#ffffff', mec='#1b6e3c', mew=1.6, zorder=13)
        ax.text(cp[1][0], cp[1][2], str(cp[0]), ha='center', va='center', fontsize=8, color='#1b6e3c', zorder=14, fontweight='bold')
    def T(x, z, s, size=9, col='#222', **kw): ax.text(x, z, s, ha='center', va='center', fontsize=size, color=col, zorder=15, **kw)
    T(0, 15, '청원 마당 0 m\n① 순번 띠', 10); T(-8, 28.6, '② 창구 쪽문 열둘', 8.5)
    T(-3, 33, '접수청 0 m', 9); T(-17, 39, '우편 자루', 8, '#fff')
    T(-5, 52.5, '접수실 (접수대 너머로 보임, 못 들어감)', 9, '#fff')
    T(21, 52, '분류 원통\n3 m', 9); T(17.2, 36, '첫 단 1.5 m', 8.5); T(33.5, 40, '첫 단', 8.5); T(34, 61.5, '둘째 단\n2.9 m', 8.5)
    T(3, 38, '③ 판 1', 8.5, '#5a3fc0'); T(37.3, 50, '③ 판 2', 8.5, '#5a3fc0'); T(30.5, 69.2, '③ 판 3', 8.5, '#5a3fc0')
    T(5, 63.3, '등록 · 필경청 4.4 m   ④ 잉크 수레 레일', 9.5); T(3, 69.4, '필경 책상', 8, '#fff')
    T(-13.5, 63.2, '잉크 벽 (4.4 m 오름)', 8, '#8a4a00'); T(-11, 81, '어전 회의실\n(어두운 아래, 떨어지면 되돌아감)', 9, '#fff')
    T(-30.5, 81, '반달 회랑\n8.8 m', 10); T(-10, 98.6, '대신 회랑 8.8 m', 9.5); T(-3.2, 93.2, '⑤ 두루마리', 8.5)
    T(2, 101.5, '칸막이\n위 13.2', 7); T(7, 103.2, '턱 13.2', 8, '#fff'); T(18, 96, '⑥ 부서 바구니\n(문서 우물)', 9, '#fff'); T(25, 94, '창턱 17.6', 8)
    T(21, 108.5, '⑦ 국왕의 방 22 m', 10, '#fff'); T(12, 113.6, '출구', 10, '#c8102e'); T(0, -1.6, '입구', 10, '#c8102e')
    T(22, 81.5, '문서고 (막음)', 9); T(-20, 106.5, '대신 집무실 (막음)', 9); T(-32, 46, '창구 건물\n(막음)', 9); T(35, 96, '비서실', 8)
    ax.set_xlim(-43, 43); ax.set_ylim(-4, 116); ax.set_aspect('equal'); ax.axis('off')
    ax.set_title(f'국왕 집무실 B안, 저장소에 지은 모양 (동서를 뒤집어 우물과 국왕의 방을 제자리에 둠) · 길 {length:.0f} m\n빨간 선 = 길, 보라 화살표 = 판이 던지는 곳, 초록 네모 = 체크포인트, 검은 바닥 = 떨어지면 되돌아가는 곳', fontsize=11)
    fig.savefig(path, bbox_inches='tight')

if __name__ == '__main__':
    bad, length = check()
    if len(sys.argv) > 1: draw(sys.argv[1], length)
    sys.exit(1 if bad else 0)
