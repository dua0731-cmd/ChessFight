"""The new bird in motion, moved by the game's own code (run.sh <folder> film first): python film.py <folder> <out> WxH <part> <first> <last> [step]
part: yard (a flight in the practice yard with a pawn on its back) or intro (the tutorial's opening). Then ffmpeg -framerate 24 -i <out>/%05d.jpg ..."""

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter1d

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import game
import pose2 as P
import rider as R
import scene2 as S
import shots

FPS = 24
# s; degrees round the bird (0 ahead of it, - its right side), how far above it, how far off (m), lens (mm), how much it aims at the head
KEYS = (
    (0.0, -26, 0.7, 6.0, 40, 0.15),
    (3.4, -32, 0.7, 6.2, 40, 0.15),
    (4.4, -60, 0.8, 6.6, 38, 0.1),
    (5.6, -70, 0.45, 7.4, 38, 0),
    (8.0, -80, 0.9, 7.2, 38, 0),
    (9.8, -50, 1.7, 7.4, 38, 0),
    (11.2, -24, 1.7, 7.4, 38, 0),
    (12.2, -58, 1.0, 7.2, 38, 0),
    (13.4, -80, 0.6, 7.0, 38, 0),
    (15.0, -104, 1.2, 7.2, 38, 0),
    (16.8, -152, 1.9, 7.2, 38, 0),
    (18.6, -78, 0.9, 7.6, 38, 0),
    (20.4, -44, 0.2, 7.6, 38, 0),
    (21.8, -36, 0.5, 6.8, 38, 0.1),
    (23.2, -28, 0.7, 6.2, 40, 0.15),
    (27.0, -22, 0.7, 5.9, 40, 0.15),
)
BOARD, THROWN = 3.8, 10.64  # s: the pawn gets on in the yard; it is thrown off in the opening
WORDS = dict(
    yard=(
        (0.6, 3.6, "인사하기"),
        (3.9, 5.7, "폰을 태우고 이륙"),
        (6.1, 8.3, "날갯짓"),
        (8.7, 11.0, "활공하며 선회"),
        (11.3, 13.0, "급강하하며 울음"),
        (13.3, 15.4, "다시 상승, 힘껏 박차기"),
        (15.8, 17.6, "크게 돌기"),
        (18.3, 21.9, "공중에 멈췄다가 착지"),
        (23.2, 27.0, "춤추기"),
    ),
    intro=(
        (8.9, 10.5, "튜토리얼 첫 장면: 너무 빠른 착지"),
        (10.7, 12.0, "배로 미끄러지기"),
        (12.3, 14.0, "어질어질"),
        (14.2, 15.7, "일어나서 털기"),
        (16.0, 18.2, "다시 날아오르기"),
    ),
)
WAY = R.WORLD.T  # Blender's axes -> Unity's world


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


class Yard:
    def __init__(self, folder):
        self.raw = json.load(open(os.path.join(folder, "film.json")))
        self.n = len(self.raw)
        at = np.array([R.WORLD @ self.raw[f"f{i}"]["bones"]["Body"][4:7] for i in range(self.n)])
        self.follow = np.column_stack([gaussian_filter1d(at[:, k], w, mode="nearest") for k, w in ((0, 3), (1, 3), (2, 7))])
        self.yaw = gaussian_filter1d([self.raw[f"f{i}"]["yaw"] for i in range(self.n)], 9, mode="nearest")
        self.landed = self.raw[f"f{self.n - 1}"]["landed"]

    def camera(self, i):
        t, a = i / FPS, np.radians(self.yaw[i])
        k = max(k for k in range(len(KEYS)) if KEYS[k][0] <= t)
        p, q = np.array(KEYS[k]), np.array(KEYS[min(k + 1, len(KEYS) - 1)])
        _, side, up, off, lens, head = p + (q - p) * smooth((t - p[0]) / max(q[0] - p[0], 1e-6))
        ahead, left = np.array([-np.sin(a), -np.cos(a), 0]), np.array([np.cos(a), -np.sin(a), 0])
        look = self.follow[i] + (ahead * 0.5 + [0, 0, 0.5]) * head + np.array([0, 0, 0.15]) * (1 - head)
        r = np.radians(side)
        eye = look + (ahead * np.cos(r) + left * np.sin(r)) * off + [0, 0, up]
        eye[2] = max(eye[2], 0.45)
        return eye, look, lens

    def pawn(self, i, fr, pawn):
        """The pawn beside it, getting on, on its back, getting off."""
        t, r = i / FPS, self.raw[f"f{i}"]["r"]
        body = shots.look(fr)
        seat = WAY @ fr["Body"][2] + body @ (shots.SEAT + [0, shots.OVER + r[4], 0])
        ahead = body[:, 2] * [1, 0, 1] / np.linalg.norm(body[:, 2] * [1, 0, 1])
        right = np.cross([0, 1.0, 0], ahead)
        foot = WAY @ fr["Body"][2] * [1, 0, 1]
        off = self.landed + 0.55
        spot = foot + (ahead * 1.6 - right * 0.9 if t < BOARD + 1 else ahead * 1.3 - right * 1.5) + [0, 0.256, 0]
        s = smooth((t - BOARD) / 0.55) if t < off else 1 - smooth((t - off) / 0.55)
        if s <= 0:
            return pawn.stand(spot, foot - spot)
        lift = 0.55 * np.sin(np.pi * s)
        return pawn.sit(body, seat + (spot - seat) * (1 - s) + [0, lift, 0], 30 + (r[0] - 30) * s, r[1] - 40 * np.sin(np.pi * s), 0, 0, t)


class Intro:
    def __init__(self, folder):
        self.raw = json.load(open(os.path.join(folder, "intro.json")))
        self.n = len(self.raw)
        self.at = np.array([R.WORLD @ self.raw[f"i{i}"]["bones"]["Body"][4:7] for i in range(self.n)])
        self.follow = np.column_stack([gaussian_filter1d(self.at[:, k], 4, mode="nearest") for k in range(3)])

    def camera(self, i):
        t = i / FPS
        eye = np.array([-5.6, -3.6, 1.7])
        look = self.follow[i] + [0, 0, 0.25]
        look[2] = max(look[2], 0.55)
        return eye, look, 30 + 14 * smooth((16.0 - t) / 0.8)

    def pawn(self, i, fr, pawn):
        t = i / FPS
        lean, arms, flail, look, drop = self.raw[f"i{i}"]["r"]
        if t < THROWN:
            body = shots.look(fr)
            return pawn.sit(body, WAY @ fr["Body"][2] + body @ (shots.SEAT + [0, shots.OVER + drop, 0]), lean, arms, flail, look, t)
        # (thrown as the game throws it, 3 m/s ahead and 5.5 up; how it tumbles is only drawn)
        b = self.raw[f"i{int(np.ceil(THROWN * FPS))}"]["bones"]["Body"]
        s, fall = t - THROWN, 1.36
        from_ = np.array(b[4:7]) + [0, 0.45, -0.3]
        k = min(s, fall)
        at = from_ + [0, 5.5 * k - 4.905 * k * k, 3.0 * k]
        up = smooth((s - 2.1) / 0.5)
        at[1] = max(at[1], 0.0) if s < fall else -0.24 + 0.496 * up
        return pawn.stand(at, [0, 0, 1.0] if s < 3.2 else [0.25, 0, -1.0], 450 * smooth(k / fall * 0.93 + 0.05) if s < fall else 90 * (1 - up))


def main():
    folder, out, size, part = sys.argv[1], sys.argv[2], tuple(int(x) for x in sys.argv[3].split("x")), sys.argv[4]
    first, last, step = int(sys.argv[5]), int(sys.argv[6]), int(sys.argv[7]) if len(sys.argv) > 7 else 1
    os.makedirs(out, exist_ok=True)
    story, letter = (Yard(folder), "f") if part == "yard" else (Intro(folder), "i")
    pawn, sheets = R.Pawn(), R.Sheets(S.D.Sheets(os.environ.get("EAGLE_SHEET", "/tmp/b/sheet")))
    font = ImageFont.truetype(os.environ["EAGLE_FONT"], size[1] // 17) if "EAGLE_FONT" in os.environ else None
    poses = game.Poses(os.path.join(folder, ("film" if part == "yard" else "intro") + ".json"))
    for i in range(first, min(last + 1, story.n), step):
        fr = poses[letter + str(i)]
        mesh = sheets.joined(P.skin(fr), pawn, story.pawn(i, fr, pawn))
        eye, look, lens = story.camera(i)
        im = Image.fromarray(S.D.picture(size, (eye, look, lens), *mesh, sheets, S.D.Light(floor=0.0)))
        for a, b, words in WORDS[part]:
            if font and a <= i / FPS < b:
                ImageDraw.Draw(im).text((size[0] / 2, size[1] * 0.935), words, font=font, anchor="ms", fill=(255, 250, 240), stroke_width=3, stroke_fill=(70, 40, 25))
        im.save(os.path.join(out, f"{letter}{i:05d}.jpg"), quality=93)


if __name__ == "__main__":
    main()
