"""The Royal Chapel, 2026-12-25: the font as it is and with two walls of water, from above (R1131, proposal 3.17).

    python chapel_whirl_sheet.py <out.svg> [<out for the chat>]

By the game's own measures (RoyalChapelRules.Font.cs). A sketch to choose from, nothing of it built.
"""
import math
import sys

K, CY = 7.0, 178
INK, DIM = "#2b2723", "#6b645c"
out = []


def at(cx, a, r):
    return cx + K * r * math.sin(math.radians(a)), CY - K * r * math.cos(math.radians(a))


def path(pts, stroke, sw, fill="none", dash="", head=False):
    d = "M" + "L".join("%.1f %.1f" % p for p in pts)
    out.append('<path d="%s" fill="%s" stroke="%s" stroke-width="%s" stroke-linejoin="round" stroke-linecap="round"%s%s/>' % (d, fill, stroke, sw, ' stroke-dasharray="%s"' % dash if dash else "", ' marker-end="url(#arrow)"' if head else ""))


def circle(p, r, fill, stroke="#8b8276", sw=.8):
    out.append('<circle cx="%.1f" cy="%.1f" r="%.1f" fill="%s" stroke="%s" stroke-width="%s"/>' % (p[0], p[1], r * K, fill, stroke, sw))


def arc(cx, r, a0, a1, n=24):
    return [at(cx, a0 + (a1 - a0) * i / n, r) for i in range(n + 1)]


def text(x, y, s, cls="ts", fill=DIM):
    out.append('<text class="%s" x="%.1f" y="%.1f" text-anchor="middle" style="fill:%s">%s</text>' % (cls, x, y, fill, s))


def plan(cx, new):
    path([at(cx, 22.5 + 45 * i, 20.9 / math.cos(math.radians(22.5))) for i in range(8)] + [at(cx, 22.5, 20.9 / math.cos(math.radians(22.5)))], "#a99b84", 1.2, "#efe8da")
    circle((cx, CY), 15.9, "#cfe8f5", "#5aa9d6")
    for s in (-1, 1):                                                       # the stairs of water, the landings at their feet
        path(arc(cx, 16.1, s * 85, s * 18) + arc(cx, 19.4, s * 18, s * 85), "#5aa9d6", .8, "#e2f1f9")
        path(arc(cx, 15.6, s * 101, s * 85) + arc(cx, 19.4, s * 85, s * 101), "#2b8a57", 1.2, "#cfe6d6")
    path([(cx - 45, CY + 109), (cx + 45, CY + 109), (cx + 45, CY + 146), (cx - 45, CY + 146)], "#a99b84", 1, "#dfd5c1")
    outer, middle, inner = [12 + 24 * i for i in range(15)], [3 + 36 * i for i in range(10)], [53 + 72 * i for i in range(5)]
    for a in outer: circle(at(cx, a, 13.1), 1.5, "#fffaf0")
    for a in middle: circle(at(cx, a, 8.7), 1.5, "#f7e6bd")
    for a in inner: circle(at(cx, a, 4.3), 1.5, "#f3cf8a")
    circle((cx, CY), 1.6, "#ffffff", "#b1852f", 1.4)
    if new:
        for s in (-1, 1):                                                   # the walls of water, from the court's wall to over the inner ring's edge
            path([at(cx, s * 125, 6.3), at(cx, s * 125, 20.4)], "#1f78b4", 7)
            path([at(cx, s * 125, 6.5), at(cx, s * 125, 20.2)], "#a9dcf5", 2.5, dash="2 5")
        way = [at(cx, 176, 15.6), at(cx, 156, 13.1), at(cx, 147, 8.7), at(cx, 125, 4.3), at(cx, 75, 8.7), at(cx, 84, 13.1), at(cx, 92, 16.6)]
        other = [at(cx, 184, 15.6), at(cx, 204, 13.1), at(cx, 219, 8.7), at(cx, 197, 4.3), at(cx, 269, 4.3), at(cx, 291, 8.7), at(cx, 276, 13.1), at(cx, 268, 16.6)]
        path(other, "#c8402c", 1.6, dash="4 4", head=True)
    else:
        way = [at(cx, 172, 15.6), at(cx, 156, 13.1), at(cx, 132, 13.1), at(cx, 108, 13.1), at(cx, 95, 16.4)]
    path(way, "#c8402c", 2.4, head=True)
    for p in way[1:-1]: circle(p, .32, "#c8402c", "#c8402c")
    text(cx, CY + 132, "입구 발코니", fill=INK)
    text(cx, CY - 134, "예배당의 세 문", fill=INK)
    # which way the outer ring turns
    path(arc(cx, 10.95, 28, -28), "#2f3f74", 1.6, head=True)
    if new: path(arc(cx, 10.95, -28, 28), "#2f3f74", 1.6, head=True)


plan(170, False)
plan(510, True)
text(170, 352, "지금", "th", INK)
text(170, 371, "바깥 조개 셋 → 오른쪽 층계")
text(510, 352, "바꾼 뒤", "th", INK)
text(510, 371, "물벽을 피해 안쪽 고리로, 도는 방향은 번갈아")
body = "\n".join(out)
head = '<title>세례반을 위에서 본 그림, 지금과 바꾼 뒤</title><desc>빨간 줄은 폰이 뛰는 길, 파란 굵은 선은 물벽이다. 지금은 바깥 고리만 타고 오른쪽 층계에 닿고, 바꾼 뒤에는 바깥, 가운데, 안쪽 고리를 거쳐 양쪽 층계로 간다.</desc>'
size = 'viewBox="0 0 680 400" role="img"'
open(sys.argv[1], "w", encoding="utf-8", newline="\n").write(
    '<svg xmlns="http://www.w3.org/2000/svg" width="1360" height="800" %s>%s<style>text{font-family:"Malgun Gothic","Noto Sans KR",sans-serif}.ts{font-size:12px}.th{font-size:14px;font-weight:700}</style>'
    '<defs><marker id="arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="5" markerHeight="5" orient="auto"><path d="M1 1L9 5L1 9" fill="none" stroke="context-stroke" stroke-width="2"/></marker></defs>'
    '<rect width="680" height="400" fill="#fbf8f2"/>\n%s\n</svg>\n' % (size, head, body))
if len(sys.argv) > 2:
    b = body.replace('style="fill:%s"' % INK, "").replace('style="fill:%s"' % DIM, "")
    # what lies on the court keeps its own ink; the two captions below follow the chat's
    b = "\n".join(l.replace('class="ts"', 'class="ts" style="fill:%s"' % INK) if ("발코니" in l or "세 문" in l) else l for l in b.split("\n"))
    open(sys.argv[2], "w", encoding="utf-8").write('<svg width="100%%" %s>%s\n%s\n</svg>' % (size, head, b))
