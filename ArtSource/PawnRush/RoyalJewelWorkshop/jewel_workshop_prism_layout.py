# -*- coding: utf-8 -*-
"""
R1123 2-8 royal jewel workshop - the prisms laid out so they read (the user 2026-12-20, with a shot of prism 1):

    "여기 빛 세 갈래로 되어 있는 부분 명확하게 구조를 설계해줘 지금 보면 한 보석에 3갈래로 나줘져 있는데 이 구조는
     유지를 해주고 지금 플레이어가 어디를 타야 할 지 이건 뭐지 라는 생각을 할 거 같아"

One crystal still splits its light in three; now every part points the way on. Prism 1 stands on the polishing strip's
north end (it was at the far west end of the wing, reached by walking away from where it leads), its three gold rings
in a row in front of it and its frames on the north shelf's lip straight ahead; prism 2 stands on the north shelf facing
west, its rings in a row in front of it and its frames on the crown stand's lip straight ahead. This works out what the
move costs in seconds (hand reckoning on top of jewel_workshop_rework.py and jewel_workshop_light_device.py, imported)
into jewel_workshop_prism_layout_numbers.txt.

    python -I -X utf8 jewel_workshop_prism_layout.py [out_dir]
"""
import io
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import jewel_workshop_rework as rw  # noqa: E402
import jewel_workshop_light_device as ld  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
POLISH_Y, SHELF_Y, STAND_Y = 13.2, 17.6, 20.0
LAND3 = (27.5, POLISH_Y, 106.4)

# The graybox's walk (its progress route, RoyalJewelWorkshopBuilder.Course.cs) before and after, on the level.
OLD_WALK = {
    "프리즘 1까지 (빛 3 착지 → 날개 서쪽 끝의 문)": [LAND3[::2], (27.5, 116.0), (6.3, 116.0)],
    "프리즘 2까지 (선반 착지 → 선반 북쪽 문)": [(24.0, 126.3), (28.0, 129.5), (28.0, 130.5)],
}
NEW_WALK = {
    "프리즘 1까지 (빛 3 착지 → 수정 옆 → 가운데 고리)": [LAND3[::2], (29.5, 111.5), (26.5, 116.5)],
    "프리즘 2까지 (선반 착지 → 수정 옆 → 가운데 고리)": [(26.5, 126.3), (21.5, 129.0), (18.5, 131.0)],
}
# The ridden branch (the middle one), start -> the frame's middle (the hop over the frame's wall is the same before and after).
OLD_RIDE = {"프리즘 1": ((6.3, POLISH_Y + 1.0, 116.0), (24.0, SHELF_Y + 1.2, 124.4)),
            "프리즘 2": ((28.0, SHELF_Y + 1.0, 130.5), (8.6, STAND_Y + 1.2, 130.0))}
NEW_RIDE = {"프리즘 1": ((26.5, POLISH_Y + 1.1, 116.5), (26.5, SHELF_Y + 1.2, 124.4)),
            "프리즘 2": ((18.5, SHELF_Y + 1.1, 131.0), (8.6, STAND_Y + 1.2, 131.0))}


def flat(points):
    return sum(math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(points, points[1:]))


def ride(d):
    return {k: rw.dist(a, b) for k, (a, b) in d.items()}


OLD_M = {k: flat(v) for k, v in OLD_WALK.items()}
NEW_M = {k: flat(v) for k, v in NEW_WALK.items()}
WALK_DELTA = (sum(NEW_M.values()) - sum(OLD_M.values())) / rw.RUN
OLD_RIDE_M, NEW_RIDE_M = ride(OLD_RIDE), ride(NEW_RIDE)
RIDE_DELTA = sum(m / rw.RIDE_V for m in NEW_RIDE_M.values()) - sum(m / rw.RIDE_V for m in OLD_RIDE_M.values())
TOTAL = ld.TOTAL + WALK_DELTA + RIDE_DELTA


def main(out_dir):
    out = ["R1123 2-8 왕실 세공실 — 프리즘 배치 다시 (jewel_workshop_prism_layout.py, 손계산)", ""]
    out.append("걷기 (그레이박스 진행 경로, 평지 %.1f m/s)" % rw.RUN)
    for k, m in OLD_M.items():
        out.append("  전: %s %.1f m" % (k, m))
    for k, m in NEW_M.items():
        out.append("  후: %s %.1f m" % (k, m))
    out.append("  걷기 %.1f m → %.1f m: %+.1f초" % (sum(OLD_M.values()), sum(NEW_M.values()), WALK_DELTA))
    out.append("타는 길 (가운데 갈래, 고리 → 틀 가운데)")
    for k in OLD_RIDE_M:
        out.append("  %s: %.1f m → %.1f m" % (k, OLD_RIDE_M[k], NEW_RIDE_M[k]))
    out.append("  %+.1f초 (%.0f m/s)" % (RIDE_DELTA, rw.RIDE_V))
    out.append("")
    out.append("보통 한 명: %.1f초 (연마 팔까지) → %.1f초 (프리즘 배치까지) — 목표 150 ~ 180초보다 %.1f초 짧다" % (ld.TOTAL, TOTAL, 150.0 - TOTAL))
    path = os.path.join(out_dir, "jewel_workshop_prism_layout_numbers.txt")
    with io.open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    print("\n".join(out))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else HERE)
