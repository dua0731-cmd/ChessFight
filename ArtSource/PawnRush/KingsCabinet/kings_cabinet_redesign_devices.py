# King's cabinet redesign (R1126 follow-up, 2026-12-20): sketches of the machine ideas, for the proposal.
# Design sketches by hand - nothing here is built or timed.
#   python kings_cabinet_redesign_devices.py <out folder> [svg]     -> devices_1 .. 3 (.png, or .svg for the repo's Mockups)
import sys, os, math
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle, Circle, Polygon, FancyBboxPatch, FancyArrowPatch, Arc

for f in ('/usr/share/fonts/truetype/nanum/NanumSquareRoundR.ttf', '/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf'):
    if os.path.exists(f): font_manager.fontManager.addfont(f)
plt.rcParams['font.family'] = 'NanumSquareRound'

INK, PAPER = '#2b2622', '#fbf7ec'
SLATE, HOLD, CARRY, REST, SIGNAL = '#8fa3b0', '#e08a3c', '#8d6bc4', '#7fb77e', '#c8402f'
WOOD, BRASS, GLASS, FLOOR, VOID = '#c9a26b', '#c9a23a', '#bfe0ea', '#e9e3d3', '#3a3632'

def pawn(ax, x, y, h=1.75, white=True, lean=0, z=6):
    """A pawn standing at (x, y) (feet), h tall; lean in degrees (90: lying, diving)."""
    c = '#ffffff' if white else '#3b3b3b'
    a = math.radians(lean)
    def R(px, py): return (x + px * math.cos(a) + py * math.sin(a), y - px * math.sin(a) + py * math.cos(a))
    w = h * .36
    body = [R(-w, 0), R(w, 0), R(w * .45, h * .62), R(-w * .45, h * .62)]
    ax.add_patch(Polygon(body, closed=True, fc=c, ec=INK, lw=1.1, zorder=z))
    hx, hy = R(0, h * .8)
    ax.add_patch(Circle((hx, hy), h * .2, fc=c, ec=INK, lw=1.1, zorder=z))

def arrow(ax, p, q, c=INK, lw=1.6, style='-|>', rad=0, z=7, ls='-'):
    ax.add_patch(FancyArrowPatch(p, q, arrowstyle=style, mutation_scale=11, lw=lw, color=c, connectionstyle=f'arc3,rad={rad}', zorder=z, linestyle=ls))

def box(ax, x0, y0, w, h, fc, ec=INK, lw=1, z=3, r=0):
    if r: ax.add_patch(FancyBboxPatch((x0, y0), w, h, boxstyle=f'round,pad=0,rounding_size={r}', fc=fc, ec=ec, lw=lw, zorder=z))
    else: ax.add_patch(Rectangle((x0, y0), w, h, fc=fc, ec=ec, lw=lw, zorder=z))

def text(ax, x, y, s, size=9, c=INK, ha='center', va='center', bold=False, z=9, back=None):
    ax.text(x, y, s, fontsize=size, color=c, ha=ha, va=va, zorder=z, fontweight='bold' if bold else 'normal',
            bbox=None if back is None else dict(fc=back, ec='none', pad=2.5))

# ------------------------------------------------------------------ the sketches (each in a 30 x 15 m window)

def stacks(ax):       # from above
    box(ax, 0, 0, 30, 15, FLOOR, ec='none', z=1)
    xs = [2.2, 5.0, 9.6, 12.4, 15.2, 19.8, 22.6, 25.4]
    for x in xs:
        box(ax, x, 3, 2.4, 9, WOOD)
        ax.add_patch(Circle((x + 1.2, 2.4), .55, fc=BRASS, ec=INK, lw=1, zorder=4))
    for x in (7.4, 17.6): text(ax, x + .9, 13.9, '열림', 8.5, '#3d8a45', bold=True)
    arrow(ax, (12.2, 7.5), (10.3, 7.5), SIGNAL); arrow(ax, (20.0, 7.5), (18.1, 7.5), SIGNAL)
    text(ax, 13.6, 13.9, '닫히는 중', 8.5, SIGNAL, bold=True)
    pawn(ax, 8.3, 5.2, 1.6); arrow(ax, (8.3, 7.4), (8.3, 11.4), lw=1.3)
    pawn(ax, 18.6, 8.2, 1.6, white=False); arrow(ax, (18.6, 10.3), (18.6, 13.0), lw=1.3)
    pawn(ax, 14.6, .2, 1.6, white=False, lean=35); text(ax, 21, 1.1, '끼이면 들어온 쪽으로 밀려 나온다', 8.5)
    text(ax, 3.3, 14.2, '위에서 본 모습', 8, '#6b645a', ha='left')
    text(ax, 3.4, 1.0, '놋쇠 손바퀴가 먼저 돈다', 8, '#6b645a', ha='left')

def rollers(ax):      # from the side
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    ax.plot([0, 30], [4, 4], color=INK, lw=3, zorder=3, solid_capstyle='butt')
    for x in (17.5, 21.5): ax.plot([x, x + 1.6], [4, 4], color=PAPER, lw=4.5, zorder=4)
    for x in (6.5,):
        ax.add_patch(Circle((x, 2.2), 1.6, fc=SLATE, ec=INK, lw=1.2, zorder=3)); ax.add_patch(Circle((x, 6.9), 1.9, fc=SLATE, ec=INK, lw=1.2, zorder=3))
        text(ax, x, 9.6, '롤러 틈 0.9 m', 8.5)
    pawn(ax, 3.6, 4.15, 1.6, lean=78); arrow(ax, (4.2, 4.6), (9.4, 4.6), lw=1.3); text(ax, 3.4, 6.6, '엎드려\n다이빙', 8.5)
    box(ax, 13.2, 9.4, 2.6, 3.6, SLATE); box(ax, 14.0, 6.2, 1.0, 3.2, BRASS); arrow(ax, (14.5, 6.0), (14.5, 4.5), SIGNAL)
    text(ax, 14.5, 13.8, '천공기', 8.5, bold=True)
    pawn(ax, 19.6, 5.6, 1.6, white=False); arrow(ax, (17.0, 5.0), (20.6, 5.2), rad=-.6, lw=1.3)
    text(ax, 21.5, 2.2, '뚫린 구멍이 띠와 함께 흘러온다', 8.5)
    arrow(ax, (25.5, 3.0), (29, 3.0), CARRY, lw=2.2); text(ax, 27, 1.6, '종이 띠', 8.5, CARRY, bold=True)
    text(ax, .6, 14.2, '옆에서 본 모습', 8, '#6b645a', ha='left')

def abacus(ax):       # from above
    box(ax, 0, 0, 30, 15, VOID, ec='none', z=1)
    box(ax, 0, 0, 30, 1.6, FLOOR, ec='none'); box(ax, 0, 13.4, 30, 1.6, FLOOR, ec='none')
    rows = [(3.0, [4, 9.5, 17, 24]), (5.4, [6.5, 13, 19, 25.5]), (7.8, [3, 10, 15.5, 22]), (10.2, [7, 12.5, 20, 26]), (12.4, [5, 11, 17.5, 23])]
    for i, (y, xs) in enumerate(rows):
        ax.plot([1, 29], [y, y], color=BRASS, lw=2.2, zorder=3)
        for x in xs: box(ax, x - 1.2, y - .8, 2.4, 1.6, HOLD if i % 2 else '#d9b56a', r=.5, z=4)
        d = 1 if i % 2 else -1
        arrow(ax, (27.2 if d > 0 else 2.8, y), (29.2 if d > 0 else .8, y), SIGNAL, lw=1.8)
    pawn(ax, 9.6, 2.5, 1.5); pawn(ax, 13.1, 4.9, 1.5, white=False)
    arrow(ax, (10.1, 4.2), (12.6, 5.2), rad=-.4, lw=1.3); arrow(ax, (13.4, 6.7), (15.3, 7.6), rad=-.4, lw=1.3)
    text(ax, 15, .8, '탑 쪽', 8, '#6b645a'); text(ax, 15, 14.2, '북벽 쪽', 8, '#6b645a')
    text(ax, 24.6, 6.6, '셈 지레가 칠 때마다\n알이 한 칸씩 옆으로', 8.5, '#ffffff', back=VOID, z=12)

def flapboard(ax):    # from the front
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    box(ax, 0, 0, 30, 1.2, FLOOR, ec='none')
    for i in range(9):
        for j in range(7):
            x, y = 3 + i * 2.7, 1.6 + j * 1.75
            out = (i - j) in (1,)
            box(ax, x, y, 2.4, 1.5, '#3f3a36' if not out else HOLD, z=3)
            if out: box(ax, x - .1, y - .25, 2.6, .35, HOLD, z=5)
    for i, ch in enumerate('NO 0 4 2'.replace(' ', '')):
        text(ax, 4.2 + (i + 2) * 2.7, 12.85, ch, 12, '#f2ead8', bold=True)
    pawn(ax, 9.75, 4.85, 1.45); pawn(ax, 6.95, 1.6 + 1.5 - .15 - .1, 1.45, white=False)
    arrow(ax, (10.5, 6.6), (12.3, 7.6), rad=-.4, lw=1.3, c='#ffffff')
    arrow(ax, (20, 2.2), (24.5, 6.8), SIGNAL, lw=1.8); text(ax, 24.2, 3.4, '넘어가는 칸이\n비스듬히 올라간다', 8.5, '#f2ead8', back='#3f3a36', z=12)
    text(ax, .6, 14.2, '앞에서 본 모습', 8, '#6b645a', ha='left')

def ladders(ax):      # the wall unrolled
    box(ax, 0, 0, 30, 15, '#e6d3b0', ec='none', z=1)
    for i in range(15):
        for j in range(6): box(ax, .4 + i * 2, .6 + j * 2.1, 1.7, 1.7, '#d6bd8f', ec='#b59a6b', lw=.6, z=2)
    ax.plot([0, 30], [13.9, 13.9], color=INK, lw=2.5, zorder=3)
    box(ax, 0, 2.6, 5.5, .5, WOOD); box(ax, 23.5, 8.6, 6.5, .5, WOOD)
    text(ax, 2.7, 1.7, '아래 회랑 6.6', 8.5); text(ax, 26.7, 7.7, '위 회랑 11', 8.5)
    for x, k in ((8.5, 0), (17.5, 1)):
        for dx in (-.55, .55): ax.plot([x + dx, x + dx], [2.2, 13.9], color=HOLD, lw=2.4, zorder=4)
        for r in range(11): ax.plot([x - .55, x + .55], [3 + r, 3 + r], color=HOLD, lw=1.6, zorder=4)
        arrow(ax, (x + 1.2, 12.6), (x + 3.6, 12.6), CARRY, lw=2)
    pawn(ax, 8.5, 4.2, 1.5, z=8); pawn(ax, 17.5, 8.3, 1.5, white=False, z=8)
    arrow(ax, (9.6, 5.2), (16.4, 8.6), lw=1.2, ls='--')
    text(ax, 13, 1.2, '바닥이 끊긴 18 m', 8.5, SIGNAL, bold=True)
    text(ax, 26.8, 12.6, '끝에서 사다리는\n벽 속으로', 8.5)
    text(ax, .6, 14.6, '벽을 편 모습', 8, '#6b645a', ha='left')

def carrier(ax):      # from the side
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    box(ax, 0, 0, 5, 7.5, WOOD); box(ax, 25, 0, 5, 7.5, SLATE); box(ax, 5, 0, 20, .8, VOID, ec='none')
    text(ax, 2.5, 3.6, '벽 회랑'); text(ax, 27.5, 3.6, '문서 탑', c='#ffffff')
    ax.plot([2.5, 26.5], [12.2, 12.2], color=INK, lw=1.6, zorder=3)
    box(ax, 1.0, 9.4, .5, 3.6, BRASS); ax.plot([1.25, 3.2], [12.6, 10.6], color=BRASS, lw=3, zorder=4); text(ax, 2.6, 13.9, '용수철 지레', 8.5)
    box(ax, 26.3, 11.2, .6, 2, SIGNAL); text(ax, 26.6, 13.9, '멈춤쇠', 8.5)
    for x, w in ((12.5, True),):
        box(ax, x - .9, 11.6, 1.8, 1.0, CARRY, r=.2, z=5); ax.plot([x, x], [11.6, 10.3], color=INK, lw=1.4, zorder=5)
        ax.add_patch(Arc((x, 10.0), 1.0, .7, theta1=0, theta2=360, color=INK, lw=1.4, zorder=5))
        pawn(ax, x - .1, 7.9, 1.6, z=6)
    arrow(ax, (14.2, 12.9), (21, 12.9), CARRY, lw=2.2)
    pawn(ax, 24.2, 8.6, 1.5, white=False, lean=-25); arrow(ax, (22.6, 10.0), (25.6, 8.0), rad=-.35, lw=1.3)
    pawn(ax, 8, 2.6, 1.5, white=False, lean=160); text(ax, 15, 2.4, '놓치면 11 m 아래로 (되살아남)', 8.5, SIGNAL)
    text(ax, 5.6, 8.9, '뛰어서\n손잡이를 잡는다', 8.5, ha='left')
    text(ax, .6, 14.6, '옆에서 본 모습', 8, '#6b645a', ha='left')

def paternoster(ax):  # from the side
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    box(ax, 10, 0, 10, 15, '#d8dde0', ec=INK)
    ax.plot([15, 15], [0, 15], color=INK, lw=1)
    for k in range(5):
        y = .4 + k * 3.0
        box(ax, 10.5, y, 4, 2.4, CARRY, r=.2, z=4); box(ax, 15.5, 14.6 - 2.4 - k * 3.0 - .4, 4, 2.4, '#b6a1d8', r=.2, z=4)
    arrow(ax, (9.2, 4.5), (9.2, 9.5), CARRY, lw=2.2); arrow(ax, (20.8, 9.5), (20.8, 4.5), '#8a78aa', lw=2.2)
    box(ax, 0, 3.3, 10, .5, WOOD); box(ax, 0, 12.3, 10, .5, WOOD)
    text(ax, 3.2, 2.5, '탑 허리 11', 8.5); text(ax, 3.2, 11.5, '탑 꼭대기 17.6', 8.5)
    pawn(ax, 12.0, 6.65, 1.5, z=7); pawn(ax, 13.3, 6.65, 1.5, white=False, z=7)
    pawn(ax, 7.6, 3.8, 1.5); arrow(ax, (8.3, 4.6), (10.8, 4.2), lw=1.3)
    arrow(ax, (10.4, 13.2), (7.6, 13.2), lw=1.3); text(ax, 5.6, 14.1, '바닥이 맞는 2초에 내린다', 8.5)
    arrow(ax, (12.5, 14.4), (17.5, 14.4), SIGNAL, rad=-.6, lw=1.6); text(ax, 25.4, 13.6, '못 내리면\n위로 넘어가\n한 바퀴', 8.5, SIGNAL)
    text(ax, 25.3, 5.0, '칸마다 두 명\n(셋째는 밀려난다)', 8.5)

def tubes(ax):        # a diagram
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    box(ax, 0, 3, 9, .5, SLATE); text(ax, 4.5, 2.1, '탑 꼭대기 17.6', 8.5)
    box(ax, 23, 11, 7, .5, SIGNAL); text(ax, 26.5, 12.4, '국왕의 방 22', 9, bold=True)
    box(ax, 20, .6, 9.4, 2.2, '#d8dde0', r=.3); text(ax, 24.7, 1.7, '반려함 (탑 허리로)', 8.5)
    import numpy as np
    def tube(pts, c):
        t = np.linspace(0, 1, 60); n = len(pts) - 1
        xs = sum(math.comb(n, i) * (1 - t) ** (n - i) * t ** i * pts[i][0] for i in range(n + 1))
        ys = sum(math.comb(n, i) * (1 - t) ** (n - i) * t ** i * pts[i][1] for i in range(n + 1))
        ax.plot(xs, ys, color=INK, lw=7.5, zorder=3, solid_capstyle='round'); ax.plot(xs, ys, color=c, lw=5.5, zorder=4, solid_capstyle='round')
        return xs, ys
    tube([(8.5, 4.6), (14, 13.5), (18, 0), (24, 11.5)], GLASS)
    xs, ys = tube([(8.5, 6.2), (16, 2), (15, 16), (22, 2.2)], GLASS)
    tube([(8.5, 7.8), (12, 14), (20, 12), (26, 2.6)], GLASS)
    for y in (4.6, 6.2, 7.8): ax.add_patch(Circle((8.3, y), .75, fc=BRASS, ec=INK, lw=1.1, zorder=6))
    pawn(ax, 3.2, 3.5, 1.6); pawn(ax, 5.2, 3.5, 1.6, white=False)
    pawn(ax, xs[30] - .2, ys[30] - .7, 1.2, lean=60, z=8)
    text(ax, 4.6, 9.6, '입구 셋,\n맞는 관은 하나', 8.5)
    text(ax, 15.2, 13.9, '유리 관이라 누가 어디로 가는지 다 보인다', 8.5)

def autopen(ax):      # from above
    box(ax, 0, 0, 30, 15, VOID, ec='none', z=1)
    box(ax, 0, 0, 4, 15, FLOOR, ec='none'); box(ax, 26, 0, 4, 15, FLOOR, ec='none')
    import numpy as np
    t = np.linspace(0, 1, 200)
    xs = 5 + 20 * t; ys = 7.5 + 3.6 * np.sin(t * 4 * math.pi) * (1 - .3 * t) + 1.2 * np.sin(t * 9 * math.pi)
    ax.plot(xs[:120], ys[:120], color='#f2ead8', lw=2.2, zorder=3)
    ax.plot(xs[120:], ys[120:], color='#f2ead8', lw=1.2, zorder=3, ls=':')
    px, py = xs[120], ys[120]
    ax.plot([15, 11, px], [14.6, 11.2, py], color=BRASS, lw=3.2, zorder=4); ax.plot([15, 19, px], [14.6, 10.6, py], color=BRASS, lw=3.2, zorder=4)
    ax.add_patch(Circle((px, py), .7, fc=CARRY, ec=INK, lw=1.2, zorder=6)); pawn(ax, px + .1, py - 2.3, 1.5, z=7)
    text(ax, 15, 1.2, '펜이 서명을 그리는 길 그대로 허공을 건넌다', 8.5, '#f2ead8')
    text(ax, 28, 7.5, '끝 획에서\n놓는다', 8.5)
    text(ax, 2, 7.5, '펜대 고리를\n잡는다', 8.5)

def seals(ax):        # from the side
    box(ax, 0, 0, 30, 15, PAPER, ec='none', z=1)
    ax.plot([0, 30], [4, 4], color=INK, lw=3, zorder=3)
    box(ax, 3, 10, 3, 3, BRASS, r=.4); ax.plot([4.5, 4.5], [10, 6.4], color=SIGNAL, lw=2, ls=':', zorder=4); text(ax, 4.5, 13.8, '밀랍 솥', 8.5)
    ax.add_patch(Circle((4.5, 4.9), .9, fc=SIGNAL, ec=INK, lw=1, zorder=4)); ax.add_patch(Circle((9, 4.9), .9, fc=SIGNAL, ec=INK, lw=1, zorder=4))
    box(ax, 12, 8.6, 3.2, 4.4, SLATE); box(ax, 12.6, 5.6, 2.0, 3.0, BRASS); arrow(ax, (13.6, 5.4), (13.6, 4.5), SIGNAL); text(ax, 13.6, 13.8, '옥새 누름틀', 8.5, bold=True)
    for x in (17.5, 22, 26.5): box(ax, x - 1.3, 4.05, 2.6, .5, HOLD, r=.15, z=4)
    pawn(ax, 17.5, 4.6, 1.6); pawn(ax, 22, 4.6, 1.6, white=False); arrow(ax, (18.4, 6.2), (21.2, 6.2), rad=-.5, lw=1.3)
    text(ax, 7, 7.2, '굳기 전에는\n끈적여 느려진다', 8.5); text(ax, 22.5, 2.2, '찍힌 봉랍만 딛고 건넌다 (띠 밑은 허공)', 8.5)
    arrow(ax, (25.5, 9.5), (29, 9.5), CARRY, lw=2.2)

IDEAS = [
    ('1. 이동식 서가', '서가가 통로를 여닫는다', stacks, ['움직이는 것: 레일 위의 문서 서가 (놋쇠 손바퀴와 사슬)', '폰이 하는 것: 열릴 통로를 읽고 그 앞에 서서 달려 지나간다', '실패하면: 서가 사이에 끼어 들어온 쪽으로 밀려 나온다']),
    ('2. 접수 롤러', '청원서 띠에 실려 기계 속을 지난다', rollers, ['움직이는 것: 흐르는 종이 띠, 맞물린 롤러, 날짜 구멍을 뚫는 천공기', '폰이 하는 것: 롤러 틈은 엎드려 다이빙, 흘러오는 구멍은 점프', '실패하면: 롤러에 걸리면 뒤로 밀리고, 구멍에 빠지면 띠 들머리로']),
    ('3. 주판 다리', '셈하는 주판알을 딛고 건넌다', abacus, ['움직이는 것: 가로대에 꿴 주판알 (셈 지레가 한 칸씩 민다)', '폰이 하는 것: 알에서 알로 뛰고, 알이 밀릴 때 같이 실려 간다', '실패하면: 2.2 m 아래 바닥에 떨어져 걸어서 되돌아온다']),
    ('4. 순번판 오르기', '넘어가는 순번판의 칸을 밟고 오른다', flapboard, ['움직이는 것: 북벽의 큰 순번판 (숫자가 바뀔 때 칸이 넘어간다)', '폰이 하는 것: 잠깐 내민 칸을 박자에 맞춰 뛰어 오른다 (4.4 m)', '실패하면: 판 밑으로 떨어져 다시 오른다']),
    ('5. 굴림 사다리', '굴러가는 사다리를 타고 벽을 건너며 오른다', ladders, ['움직이는 것: 카드 서랍 벽의 레일 사다리 (끝없는 줄이 끈다)', '폰이 하는 것: 사다리에 매달려 실려 가는 동안 4.4 m를 오른다', '실패하면: 늦게 오르면 사다리가 벽 속으로 들어가며 떨어진다']),
    ('6. 전표 운반차', '줄 위를 쏘아지는 운반차에 매달려 탑으로', carrier, ['움직이는 것: 줄에 달린 놋쇠 운반차 (용수철 지레가 쏜다)', '폰이 하는 것: 쏘는 순간 뛰어 손잡이를 잡고, 탑 앞에서 놓는다', '실패하면: 못 잡으면 다음 차를 기다리고, 중간에 놓치면 되살아난다']),
    ('7. 파터노스터', '쉬지 않고 도는 칸막이 승강기', paternoster, ['움직이는 것: 사슬에 달려 한쪽은 오르고 한쪽은 내려가는 칸', '폰이 하는 것: 지나가는 칸에 올라타고, 바닥이 맞을 때 내린다', '실패하면: 못 내리면 위로 넘어가 한 바퀴 돌아 내려온다']),
    ('8. 기송관 세 갈래', '따라붙는 구간: 맞는 관 하나를 찾는다', tubes, ['움직이는 것: 공기로 빨아들이는 유리 관 셋 (뒤엉켜 있다)', '폰이 하는 것: 입구를 골라 들어간다. 먼저 간 사람이 틀려 가며 찾는다', '실패하면: 반려함으로 뱉어져 탑 허리부터 다시 (12초쯤)']),
    ('예비 가. 자동 서명기', '서명하는 펜에 매달려 허공을 건넌다', autopen, ['움직이는 것: 국왕의 서명을 그리는 팬터그래프 펜', '폰이 하는 것: 펜대 고리에 매달려 실려 가다 끝 획에서 놓는다', '걸리는 점: 대연회장 왈츠 · 샹들리에의 매달려 실려 가기와 가깝다']),
    ('예비 나. 봉랍 누름틀', '찍혀 굳은 봉랍만 딛고 건넌다', seals, ['움직이는 것: 밀랍 솥, 옥새 누름틀, 봉랍을 싣고 가는 띠', '폰이 하는 것: 누름틀이 찍은 뒤의 봉랍을 골라 딛는다', '걸리는 점: 왕의 서재의 결재 도장과 소재가 겹친다']),
]

def sheet(ideas, path, title):
    rows = (len(ideas) + 1) // 2
    fig = plt.figure(figsize=(13.6, 1.0 + rows * 5.15), facecolor=PAPER)
    fig.text(.03, 1 - .42 / (1.0 + rows * 5.15), title, fontsize=15, fontweight='bold', color=INK, va='center')
    fig.text(.97, 1 - .42 / (1.0 + rows * 5.15), '설계를 그린 스케치다 (지은 것도, 달려 본 것도 아니다). 흰 폰 · 검은 폰 = 두 팀, 폰의 키 1.75 m.', fontsize=9, color='#6b645a', va='center', ha='right')
    H = 1.0 + rows * 5.15
    for k, (name, one, draw, facts) in enumerate(ideas):
        r, c = divmod(k, 2)
        left, top = .03 + c * .485, 1 - (1.0 + r * 5.15) / H
        ax = fig.add_axes([left, top - 3.35 / H, .455, 3.0 / H]); ax.set_xlim(0, 30); ax.set_ylim(0, 15); ax.set_aspect('auto'); ax.axis('off')
        draw(ax)
        ax.add_patch(Rectangle((0, 0), 30, 15, fc='none', ec='#b8ae9c', lw=1.2, zorder=20))
        fig.text(left, top - .12 / H, name, fontsize=13, fontweight='bold', color=INK, va='top')
        fig.text(left + .455, top - .16 / H, one, fontsize=10.5, color=SIGNAL, va='top', ha='right')
        for i, f in enumerate(facts): fig.text(left, top - (3.6 + i * .33) / H, f, fontsize=9.6, color=INK, va='top')
    fig.savefig(path, dpi=130, facecolor=PAPER)
    plt.close(fig)
    print('drawn', path)

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    svg = len(sys.argv) > 2 and sys.argv[2] == 'svg'
    os.makedirs(out, exist_ok=True)
    name = (lambda k: f'R1126_KingsCabinet_Redesign_Devices_{k}.svg') if svg else (lambda k: f'devices_{k}.png')
    sheet(IDEAS[:4], os.path.join(out, name(1)), '새 기계 장치 후보 1 ~ 4: 바닥과 북벽')
    sheet(IDEAS[4:8], os.path.join(out, name(2)), '새 기계 장치 후보 5 ~ 8: 벽과 문서 탑')
    sheet(IDEAS[8:], os.path.join(out, name(3)), '예비 장치 둘 (위 여덟 가운데 바꾸고 싶은 것이 있을 때)')
