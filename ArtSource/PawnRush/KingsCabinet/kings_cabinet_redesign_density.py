# King's cabinet redesign (R1126 follow-up, 2026-12-20): where the way has a device and where it is only running -
# the cabinet as built (structure B, the builder's numbers) against option A (the sketch's way).
#   python kings_cabinet_redesign_density.py kings_cabinet_redesign_options.json <out.svg|png>
import json, math, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle
for f in ('/usr/share/fonts/truetype/nanum/NanumSquareRoundR.ttf', '/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf'): font_manager.fontManager.addfont(f)
plt.rcParams['font.family'] = 'NanumSquareRound'
INK, PAPER = '#2b2622', '#fbf7ec'
DEV, RIDE, RUN = '#d9822b', '#7a5cc0', '#cfc8b8'

now = [('run', 3, ''), ('dev', 24, '순번 띠'), ('dev', 5, '쪽문'), ('run', 12, ''), ('dev', 7, '판 1\n+ 통'), ('run', 20, ''), ('dev', 7, '판 2\n+ 통'), ('run', 17, ''),
       ('dev', 6, '판 3\n+ 통'), ('run', 33, '잉크 수레 한 대\n(27초에 한 번 지나감)'), ('dev', 8, '잉크\n벽'), ('run', 65, '반달 회랑 · 대신 회랑'), ('ride', 7, '감개'), ('dev', 26, '바구니'), ('run', 19, '')]

d = json.load(open(sys.argv[1], encoding='utf-8'))['options'][0]
way = d['way']
def L(i, j): return sum(math.dist(way[k], way[k + 1]) for k in range(i, j))
nL = sum(1 for p in way[14:] if abs(p[1] - 6.6) > 1e-6 and p[1] <= 11) ; 
# indices as in kings_cabinet_redesign_options.py
iL0 = 14; iL1 = next(k for k in range(14, len(way)) if way[k][1] >= 11 - 1e-6); iW0 = way.index([21, 11, 30]); iT0 = way.index([-5, 17.6, 32]); iT1 = way.index([-6, 22, 52])
A = [('run', L(0, 1), ''), ('dev', L(1, 6), '이동식\n서가'), ('run', L(6, 7), ''), ('dev', L(7, 8), '접수\n롤러'), ('run', L(8, 9), ''), ('dev', L(9, 10), '주판\n다리'), ('run', L(10, 11), ''),
     ('dev', L(11, 12), '순번\n판'), ('run', L(12, iL0), ''), ('ride', L(iL0, iL1), '굴림 사다리'), ('run', L(iL1, iW0), ''), ('ride', L(iW0, iW0 + 1), '전표\n운반차'),
     ('run', L(iW0 + 1, iW0 + 3), ''), ('ride', L(iW0 + 3, iW0 + 4), '파터\n노스터'), ('run', L(iW0 + 4, iT0), ''), ('ride', L(iT0, iT1), '기송관 (유리 관에 실려)'), ('run', L(iT1, len(way) - 1), '')]

fig, ax = plt.subplots(figsize=(13.6, 5.2), facecolor=PAPER)
ax.set_facecolor(PAPER); ax.set_xlim(-2, 266); ax.set_ylim(-1.2, 9.6); ax.axis('off')
def strip(y, segs, title):
    x = 0; runs = [w for k, w, _ in segs if k == 'run']
    for k, w, name in segs:
        ax.add_patch(Rectangle((x, y), w, 1.5, fc={'dev': DEV, 'ride': RIDE, 'run': RUN}[k], ec=PAPER, lw=1.5))
        if k == 'run' and w >= 5: ax.text(x + w / 2, y + .75, f'{w:.0f} m', ha='center', va='center', fontsize=10.5, color=INK, fontweight='bold')
        if name: ax.text(x + w / 2, y - .2, name, ha='center', va='top', fontsize=8.6, color=INK, linespacing=1.15)
        x += w
    ax.text(0, y + 2.45, title, fontsize=13, fontweight='bold', color=INK, va='center')
    ax.text(0, y + 1.85, f'길 {x:.0f} m · 장치 없이 달리기만 하는 길 {sum(runs):.0f} m ({100 * sum(runs) / x:.0f} %) · 그중 가장 긴 것 {max(runs):.0f} m', fontsize=10.5, color=INK, va='center')
    return x
strip(5.3, now, '지금 지어진 집무실 (구조 B)')
strip(.9, A, '안 A — 둥근 등록청과 문서 탑')
for i, (c, n) in enumerate(((DEV, '장치 (발로 지나는 곳)'), (RIDE, '장치 (매달리거나 실려 가는 곳)'), (RUN, '장치 없이 달리기만 하는 길'))):
    ax.add_patch(Rectangle((150 + i * 0, 9.0 - i * .55), 4, .38, fc=c, ec='none')); ax.text(156, 9.19 - i * .55, n, fontsize=9.5, va='center', color=INK)
for x in range(0, 261, 50):
    ax.plot([x, x], [-.95, -.75], color=INK, lw=1); ax.text(x, -1.15, f'{x} m', ha='center', va='top', fontsize=8.5, color='#6b645a')
ax.plot([0, 259], [-.95, -.95], color=INK, lw=1)
fig.text(.012, .012, '길이는 설계 숫자다(지금 것은 빌더의 숫자, 안 A는 스케치). 지금 것의 잉크 수레 33 m는 수레가 27초에 한 번 지나가는 바닥이라 달리기만 하는 길로 셌다.', fontsize=8.6, color='#6b645a')
fig.subplots_adjust(left=.012, right=.988, top=.99, bottom=.06)
fig.savefig(sys.argv[2], dpi=130, facecolor=PAPER)
tot = lambda segs: (sum(w for _, w, _ in segs), sum(w for k, w, _ in segs if k == 'run'), max(w for k, w, _ in segs if k == 'run'), sum(1 for k, _, _ in segs if k != 'run'))
print('now', tot(now)); print('A', [round(v, 1) for v in tot(A)]); print([(n.replace('\n', ' '), round(w, 1)) for k, w, n in A])
