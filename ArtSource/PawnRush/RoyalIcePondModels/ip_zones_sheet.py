"""R1120 step 6 (12-21): the zone proposal drawn over the grey box seen from above (stills/zones/overview_grey.png, the
validation's ip_01_overview). Writes stills/zones/ip_zones.svg. Pixel frame read off that picture: the pond's middle at
(800, 465), about 6.4 px a metre, north up.

    "<Blender 5.2 python.exe>" -I ip_zones_sheet.py
"""
import base64, math, os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "stills", "zones")
CX, CY, PX = 800.0, 465.0, 6.4


def pt(r, deg):
    a = math.radians(deg)
    return CX + r * PX * math.cos(a), CY - r * PX * math.sin(a)


def wedge(r0, r1, a0, a1, n=48):
    outer = [pt(r1, a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    inner = [pt(r0, a1 - (a1 - a0) * i / n) for i in range(n + 1)] if r0 > 0 else [(CX, CY)]
    return "M" + " L".join("%.1f,%.1f" % p for p in outer + inner) + " Z"


def disc(r):
    return wedge(0, r, 0, 360, 96)


ZONES = [
    # (id, colour, paths, label, label at, lines)
    ("Z1", "#e0703a", [wedge(20, 46, 205, 335), "M665,700 L935,700 L935,892 L665,892 Z"],
     "Z1 둑 · 남쪽 (이 채팅, 기반 겸)", (560, 640),
     ["입구(확정) · 썰매 언덕 · 활강로 — A01 · A04", "얼음 띠 · 얼음 톱 · 레일 — A06", "둑 고리벽 · 눈 비탈 전체(벽 기준 ip_walls)"]),
    ("Z2", "#3a8fe0", [wedge(20, 46, 95, 205), disc(20)],
     "Z2 가운데 · 서쪽", (430, 250),
     ["회전 틀 · 풍차 · 돛대 — A07", "스케이트 마당 · 떠도는 조각 · 잔교 문 — A09", "정자 섬 — A03의 정자"]),
    ("Z3", "#4caf50", [wedge(20, 58, -25, 95), "M745,28 L950,28 L950,205 L745,205 Z"],
     "Z3 동쪽 · 북쪽", (1050, 600),
     ["빙판 다리 · 뿌리개 · 모래 수레 — A03의 다리 · A08", "동쪽 둑 길 · 빙고(얼음 창고) — A02", "북쪽 마당 · 활강대 탑 — A05"]),
]


def main():
    png = base64.b64encode(open(os.path.join(OUT, "overview_grey.png"), "rb").read()).decode()
    o = ['<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1060" viewBox="0 0 1600 1060" '
         'font-family="Malgun Gothic, Noto Sans KR, sans-serif">',
         '<rect width="1600" height="1060" fill="#fbf6ea"/>',
         '<image href="data:image/png;base64,%s" x="0" y="0" width="1600" height="900"/>' % png,
         '<path d="%s %s" fill="#c9a227" fill-opacity=".18" fill-rule="evenodd" stroke="#c9a227" stroke-width="3" '
         'stroke-dasharray="10 6"/>' % (disc(62), disc(54))]
    for zid, colr, paths, label, (lx, ly), lines in ZONES:
        for d in paths:
            o.append('<path d="%s" fill="%s" fill-opacity=".30" stroke="%s" stroke-width="3"/>' % (d, colr, colr))
        o.append('<rect x="%d" y="%d" width="330" height="%d" rx="8" fill="#ffffff" fill-opacity=".92" stroke="%s" '
                 'stroke-width="2"/>' % (lx - 10, ly - 26, 34 + 20 * len(lines), colr))
        o.append('<text x="%d" y="%d" font-size="18" font-weight="bold" fill="%s">%s</text>' % (lx, ly, colr, label))
        for i, t in enumerate(lines):
            o.append('<text x="%d" y="%d" font-size="13.5" fill="#2b2622">%s</text>' % (lx, ly + 22 + 20 * i, t))
    o.append('<rect x="1180" y="60" width="380" height="86" rx="8" fill="#ffffff" fill-opacity=".92" stroke="#c9a227" '
             'stroke-width="2"/>')
    o.append('<text x="1190" y="86" font-size="18" font-weight="bold" fill="#a8861a">Z4 둑 바깥 장터 (점선 띠)</text>')
    o.append('<text x="1190" y="108" font-size="13.5" fill="#2b2622">크리스마스 노점 · 소품 · 전나무 — A10 · A11 · A09</text>')
    o.append('<text x="1190" y="128" font-size="13.5" fill="#2b2622">판정 없는 그림만 · Z1 ~ Z3 뒤에 또는 함께</text>')
    o.append('<text x="30" y="935" font-size="20" font-weight="bold" fill="#2b2622">1-6 왕실 얼음 연못 — 6단계 구역 안 '
             '(R1120, 12-21) · 회색 상자를 위에서 본 사진 위에</text>')
    notes = ["공통 파일(ip_kit · ip_walls · ip_unity_materials · RoyalIcePondDressing.cs · 재질 칸 표)은 Z1(기반)만 고친다. "
             "다른 구역은 메시지로 부탁한다.",
             "구역마다 자기 Blender 스크립트 · RoyalIcePondDressing.Z1 ~ Z3.cs · stills/z1 ~ z3/RESULTS.md. 부품마다 시트 칸 | 렌더 → 사용자 '확정'.",
             "경계: 둑 고리벽은 전부 Z1. 빙고가 둑에 박힌 면과 탑 마당 벽은 Z3. 빙판 다리가 정자에 닿는 끝은 Z3, 정자는 Z2.",
             "북 = 위, 동 = 오른쪽. 남쪽 입구에서 들어와 썰매로 내려가 띠를 시계 반대로 돌아 정자 → 다리 → 빙고 → 탑."]
    for i, t in enumerate(notes):
        o.append('<text x="30" y="%d" font-size="14" fill="#2b2622">%s</text>' % (965 + 22 * i, t))
    o.append('</svg>')
    open(os.path.join(OUT, "ip_zones.svg"), "w", encoding="utf-8").write("\n".join(o))
    print("IP_ZONES", os.path.join(OUT, "ip_zones.svg"))


if __name__ == "__main__":
    main()
