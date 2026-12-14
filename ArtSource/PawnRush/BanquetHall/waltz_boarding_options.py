"""R1026 waltz boarding sketch (user 12-08: entrance unclear, boards by dropping down, spinning is hard).
Side section through the boarding gap (x = BoardX, looking west: z to the right, y up) - now vs. the boarding stair -
and the queen's top seen from above with the shoulder rail. Numbers from GrandBanquetHallBuilder / BanquetWaltz."""
import sys

S = 38.0
DAIS_Y, DAIS_Z, STAGE_Y, BALC_Z0, BALC_Y = 10.4, 56.0, 7.4, 60.58, 16.0
QZ, QR = 53.7, 1.3          # the queen standing still in front of the dais: middle z, gown radius
LAND_Y, LIP_Z = 7.5, 55.4   # the boarding landing and its lip (0.4 m from the gown at the stop)

out = []
def add(s): out.append(s)

def panel(ox, oy, title, now):
    Z0, Y1 = 50.0, 14.0
    X = lambda z: ox + (z - Z0) * S
    Y = lambda y: oy + (Y1 - y) * S
    def rect(z0, y0, z1, y1, fill, stroke="none", extra=""):
        add(f'<rect x="{X(z0):.1f}" y="{Y(y1):.1f}" width="{(z1-z0)*S:.1f}" height="{(y1-y0)*S:.1f}" fill="{fill}" stroke="{stroke}" {extra}/>')
    add(f'<text x="{ox}" y="{oy-14}" font-size="20" font-weight="bold">{title}</text>')
    rect(50, -0.3, 62, 0, "#7a2a2a")                           # the dance floor (falls end here)
    add(f'<text x="{X(50.2):.1f}" y="{Y(0)+30:.1f}" font-size="13" fill="#7a2a2a">무도장 바닥 = 낙사</text>')
    # queen
    rect(QZ - QR, 0, QZ + QR, STAGE_Y, "#e9d2ef", "#8a5a9a")
    add(f'<circle cx="{X(QZ):.1f}" cy="{Y(STAGE_Y + .6):.1f}" r="{.6*S:.1f}" fill="#f3e3c8" stroke="#8a5a9a"/>')
    rect(QZ - .37, STAGE_Y + 1.2, QZ + .37, STAGE_Y + 1.7, "#d4a72c")
    add(f'<text x="{X(QZ):.1f}" y="{Y(3.5):.1f}" font-size="15" text-anchor="middle">여왕</text>')
    add(f'<text x="{X(QZ):.1f}" y="{Y(3.0):.1f}" font-size="12" text-anchor="middle">(멈춘 순간)</text>')
    if now:
        rect(DAIS_Z, 0, 62, DAIS_Y, "#c9a77a", "#8a6a3a")
        add(f'<line x1="{X(DAIS_Z):.1f}" y1="{Y(DAIS_Y):.1f}" x2="{X(DAIS_Z):.1f}" y2="{Y(DAIS_Y+1.1):.1f}" stroke="#8a6a3a" stroke-dasharray="4 3"/>')
        add(f'<text x="{X(58.8):.1f}" y="{Y(5):.1f}" font-size="15" text-anchor="middle">단(회랑)</text>')
        pawn(X(56.6), Y(DAIS_Y))
        add(f'<path d="M{X(56.3):.1f},{Y(DAIS_Y+1.6):.1f} Q{X(54.8):.1f},{Y(DAIS_Y+2.4):.1f} {X(54.2):.1f},{Y(STAGE_Y+.2):.1f}" fill="none" stroke="#c0392b" stroke-width="3" marker-end="url(#a)"/>')
        add(f'<text x="{X(57.4):.1f}" y="{Y(12.6):.1f}" font-size="15" fill="#c0392b">난간 틈에서 3 m 뛰어내려</text>')
        add(f'<text x="{X(57.4):.1f}" y="{Y(12.1):.1f}" font-size="15" fill="#c0392b">도는 드레스에 붙기(우클릭)</text>')
    else:
        # dais behind the landing: stair comes down from the east (drawn ghosted behind), landing at queen-top height
        rect(DAIS_Z, 0, 62, LAND_Y, "#c9a77a", "#8a6a3a")
        rect(57.9, LAND_Y, 62, DAIS_Y, "#c9a77a", "#8a6a3a")
        for k in range(10):
            y = LAND_Y + (k + 1) * .29
            rect(56.3, y - .29, 57.9, y, "none", "#b08a5a", 'stroke-dasharray="3 2"')
        rect(LIP_Z, LAND_Y - .25, DAIS_Z, LAND_Y, "#d4a72c")
        rect(DAIS_Z, LAND_Y, 57.9, LAND_Y + .04, "#b22a2a")       # red carpet
        # gold arch over the landing
        add(f'<path d="M{X(56.1):.1f},{Y(LAND_Y):.1f} L{X(56.1):.1f},{Y(LAND_Y+3.2):.1f} Q{X(57.0):.1f},{Y(LAND_Y+4.3):.1f} {X(57.9):.1f},{Y(LAND_Y+3.2):.1f}" fill="none" stroke="#d4a72c" stroke-width="5"/>')
        add(f'<text x="{X(57.0):.1f}" y="{Y(LAND_Y+4.6):.1f}" font-size="14" text-anchor="middle" fill="#8a6a1a">여왕 타는 곳</text>')
        add(f'<text x="{X(59.9):.1f}" y="{Y(DAIS_Y+.4):.1f}" font-size="13" text-anchor="middle">회랑 10.4 m</text>')
        add(f'<text x="{X(59.9):.1f}" y="{Y(8.9):.1f}" font-size="13" text-anchor="middle">← 옆(동쪽)에서</text>')
        add(f'<text x="{X(59.9):.1f}" y="{Y(8.4):.1f}" font-size="13" text-anchor="middle">계단 10단으로 내려옴</text>')
        pawn(X(56.9), Y(LAND_Y))
        add(f'<path d="M{X(56.4):.1f},{Y(LAND_Y+1.3):.1f} Q{X(55.3):.1f},{Y(LAND_Y+1.9):.1f} {X(54.4):.1f},{Y(LAND_Y+.5):.1f}" fill="none" stroke="#1e8449" stroke-width="3" marker-end="url(#g)"/>')
        add(f'<text x="{X(50.3):.1f}" y="{Y(12.6):.1f}" font-size="15" fill="#1e8449">여왕 어깨와 같은 높이(7.5 m)에서</text>')
        add(f'<text x="{X(50.3):.1f}" y="{Y(12.1):.1f}" font-size="15" fill="#1e8449">0.4 m 틈을 건너 탄다</text>')
        # shoulder rail
        rect(QZ - QR, STAGE_Y, QZ - QR + .12, STAGE_Y + .35, "#d4a72c")
        rect(QZ + QR - .12, STAGE_Y, QZ + QR, STAGE_Y + .35, "#d4a72c")
    add(f'<text x="{X(QZ):.1f}" y="{Y(-1.5):.1f}" font-size="12" text-anchor="middle">z {QZ}</text>')
    add(f'<text x="{X(DAIS_Z):.1f}" y="{Y(-1.5):.1f}" font-size="12" text-anchor="middle">단 앞면 z 56</text>')

def pawn(cx, base):
    add(f'<g fill="#f6f1e6" stroke="#333" stroke-width="1.5"><rect x="{cx-11:.1f}" y="{base-10:.1f}" width="22" height="10"/>'
        f'<rect x="{cx-6:.1f}" y="{base-34:.1f}" width="12" height="24"/><circle cx="{cx:.1f}" cy="{base-42:.1f}" r="9"/></g>')

def top(ox, oy):
    s = 70.0
    add(f'<text x="{ox-110}" y="{oy-150}" font-size="20" font-weight="bold">여왕 어깨 (위에서)</text>')
    add(f'<circle cx="{ox}" cy="{oy}" r="{QR*s}" fill="#e9d2ef" stroke="#8a5a9a" stroke-width="2"/>')
    add(f'<circle cx="{ox}" cy="{oy}" r="{(QR-.06)*s}" fill="none" stroke="#d4a72c" stroke-width="8"/>')
    add(f'<circle cx="{ox}" cy="{oy}" r="{.6*s}" fill="#f3e3c8" stroke="#8a5a9a"/>')
    add(f'<text x="{ox}" y="{oy+5}" font-size="13" text-anchor="middle">머리</text>')
    pawn(ox + .95 * s, oy + 14)
    add(f'<path d="M{ox-1.6*s:.1f},{oy-.4*s:.1f} A{1.65*s:.1f},{1.65*s:.1f} 0 0 1 {ox+.4*s:.1f},{oy-1.6*s:.1f}" fill="none" stroke="#555" stroke-width="2.5" marker-end="url(#k)"/>')
    lines = ["어깨 둘레에 낮은 금 테(35 cm)", "돌아도 밖으로 밀려 떨어지지 않음", "탈 때 · 내릴 때 테를 살짝 뛰어넘음"]
    for i, t in enumerate(lines):
        add(f'<text x="{ox-140}" y="{oy+1.75*s+22+i*20:.0f}" font-size="14">{t}</text>')

W, H = 1360, 700
add(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" font-family="WenQuanYi Zen Hei, sans-serif">')
add('<defs>' + ''.join(f'<marker id="{i}" markerWidth="10" markerHeight="10" refX="8" refY="5" orient="auto"><path d="M0,0 L10,5 L0,10 z" fill="{c}"/></marker>'
    for i, c in (("a", "#c0392b"), ("g", "#1e8449"), ("k", "#555"))) + '</defs>')
add(f'<rect width="{W}" height="{H}" fill="#fbf8f2"/>')
panel(30, 70, "지금: 내려가며 탄다", True)
panel(520, 70, "바꾼 안: 같은 높이에서 건너 탄다", False)
top(1180, 300)
add(f'<text x="30" y="{H-14}" font-size="13" fill="#666">대연회장 왈츠 탑승 자리 · 옆 단면(서쪽을 보고, 오른쪽이 북쪽 단) · 숫자는 빌더 값 · 손계산, 아무도 달려 보지 않음</text>')
add('</svg>')
open(sys.argv[1], "w").write("\n".join(out))
