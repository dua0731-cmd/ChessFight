"""The film's frames (run.sh first): python film.py <folder> WxH first last [step]   then: ffmpeg -framerate 24 -i <folder>/f%04d.jpg out.mp4"""

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter1d

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import work
import pictures as P
import pose as Q
import quick
from compare import turns
from shapes import V, turn

# s; degrees round the bird (0 ahead of it, - its right side), how far above it, how far off (m), lens (mm), how much it aims at the head
KEYS = (
    (0.0, -30, 0.45, 4.6, 40, 0.3),
    (3.8, -36, 0.40, 4.8, 40, 0.3),
    (5.0, -62, 0.35, 6.6, 38, 0),
    (6.6, -78, 0.8, 6.4, 37, 0),
    (8.0, -52, 1.3, 6.6, 37, 0),
    (9.4, -14, 1.5, 6.4, 37, 0),
    (10.6, -50, 1.0, 6.4, 37, 0),
    (11.6, -76, 0.5, 5.6, 40, 0.2),
    (12.8, -62, 0.6, 6.4, 37, 0),
    (14.0, -38, 0.45, 4.6, 50, 0.6),
    (14.8, -36, 0.30, 3.4, 66, 1),
    (20.2, -33, 0.25, 3.4, 66, 1),
    (21.2, -46, 0.8, 6.0, 38, 0),
    (22.8, -40, 0.6, 5.2, 38, 0.2),
    (25.0, -34, 0.42, 4.6, 40, 0.3),
)
WORDS = (
    (0.9, 3.7, "감정표현에 인사로 답하기"),
    (4.2, 5.6, "웅크렸다 이륙"),
    (5.9, 7.9, "날갯짓"),
    (8.3, 10.5, "활공하며 선회"),
    (10.8, 12.5, "급강하하며 울음"),
    (12.7, 14.1, "날개를 펴고 다시 상승"),
    (14.5, 15.6, "평소 표정"),
    (15.8, 17.2, "못마땅함"),
    (17.4, 18.8, "기쁨"),
    (19.0, 20.3, "윙크"),
    (20.7, 22.5, "다리를 뻗어 착지"),
    (23.0, 25.0, "날개를 접고 앉기"),
)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def camera(t, body, heading):
    """(eye, at, lens) for the bird at `body`, flying along `heading` (degrees)."""
    i = max(k for k in range(len(KEYS)) if KEYS[k][0] <= t)
    a, b = np.array(KEYS[i]), np.array(KEYS[min(i + 1, len(KEYS) - 1)])
    _, side, up, off, lens, head = a + (b - a) * smooth((t - a[0]) / max(b[0] - a[0], 1e-6))
    ahead, left = turn(Q.UP, heading) @ Q.FWD, turn(Q.UP, heading) @ Q.LEFT
    at = body + (ahead * 0.72 + V(0, 0, 0.42)) * head + V(0, 0, 0.12) * (1 - head)
    r = np.radians(side)
    return at + (ahead * np.cos(r) + left * np.sin(r)) * off + V(0, 0, up), at, lens


def main():
    out, size = sys.argv[1], tuple(int(x) for x in sys.argv[2].split("x"))
    first, last, step = int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]) if len(sys.argv) > 5 else 1
    os.makedirs(out, exist_ok=True)
    frames = json.load(open(work.at("gamepose/film.json")))
    v, f, uv, nn, _, _, W = P.load()
    sheets, light = quick.Sheets(), quick.Light(floor=0.0)
    font = os.environ.get("EAGLE_FONT")
    font = ImageFont.truetype(font, size[1] // 18) if font else None
    # (the camera goes along evenly: no jolt of a beat in it)
    places = np.array([V(-q["at"][0], -q["at"][2], q["at"][1]) for q in frames])
    follow = np.column_stack([gaussian_filter1d(places[:, k], w, mode="nearest") for k, w in ((0, 3), (1, 3), (2, 7))])
    headings = gaussian_filter1d([-q["turn"][0] for q in frames], 9, mode="nearest")
    for i, q in enumerate(frames[: last + 1]):
        if i < first or (i - first) % step:
            continue
        D, B = turns({"f": q["bones"]}, "f")
        body = turn(Q.UP, -q["turn"][0]) @ turn(np.cross(Q.FWD, -Q.UP), q["turn"][1]) @ turn(np.cross(Q.LEFT, -Q.UP), q["turn"][2])
        v2, n2 = P.bend(v, f, nn, W, {k: body @ d for k, d in D.items()}, {k: body @ p + places[i] for k, p in B.items()})
        eye, aim, lens = camera(q["t"], follow[i], headings[i])
        eye[2] = max(eye[2], 0.35)
        im = Image.fromarray(quick.picture(size, (eye, aim, lens), v2, f, uv, n2, sheets, light))
        for a, b, words in WORDS:
            if font and a <= q["t"] < b:
                ImageDraw.Draw(im).text(
                    (size[0] / 2, size[1] * 0.93), words, font=font, anchor="ms", fill=(255, 250, 240), stroke_width=3, stroke_fill=(70, 40, 25)
                )
        im.save(os.path.join(out, f"f{i:04d}.jpg"), quality=93)


if __name__ == "__main__":
    main()
