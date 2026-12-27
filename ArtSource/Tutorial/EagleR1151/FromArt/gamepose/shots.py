"""What the game's own code poses, in pictures (run.sh first): python shots.py <folder> out.jpg WxH columns name:view ...
A name is one of poses.json's (stand, greet1, dive, land0 ...) or film/f120, intro/i200; a view one of VIEWS, seen from beside the bird's middle and turned with
its heading. A bird on the ground has the ground under it; name+ has the pawn on its back."""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import game
import pose2 as P
import rider as R
import scene2 as S

VIEWS = {  # the eye and what it looks at from the bird's middle (x its left, y back, z up), the zoom
    "front": ((3.0, -6.0, 1.0), (0, 0, 0), 50),
    "frontR": ((-3.0, -6.0, 1.0), (0, 0, 0), 50),
    "ahead": ((0.3, -7.0, 0.5), (0, 0, 0), 50),
    "side": ((7.5, 0.2, 0.4), (0, 0, 0), 50),
    "sideR": ((-7.5, 0.2, 0.4), (0, 0, 0), 50),
    "back": ((2.6, 6.2, 2.0), (0, 0, 0), 50),
    "backR": ((-2.6, 6.2, 2.0), (0, 0, 0), 50),
    "top": ((0.6, 1.2, 7.4), (0, 0, 0), 50),
    "below": ((2.4, -4.6, -4.4), (0, 0, 0), 50),
    "legs": ((5.0, -2.2, -0.6), (0, 0, -0.45), 90),
    "legsB": ((2.2, 5.0, -1.0), (0, 0, -0.4), 90),
    "near": ((2.6, -4.8, 1.0), (0, -0.3, 0.3), 80),
    "nearR": ((-2.6, -4.8, 1.0), (0, -0.3, 0.3), 80),
    "seat": ((4.2, 1.6, 2.4), (0, 0.2, 0.7), 80),
    "seatB": ((-0.8, 4.4, 2.2), (0, 0.2, 0.7), 80),
}
LOADED = {}
SEAT, OVER = np.array([0, 0.36, -0.28]), 0.1  # EagleBody.SeatLocal, and what Seat() adds along its up


def poses(folder, name):
    file, _, n = name.rpartition("/")
    file = file or "poses"
    if file not in LOADED:
        LOADED[file] = game.Poses(os.path.join(folder, file + ".json"))
    return LOADED[file][n]


def look(fr):
    """EagleBody.Body, as a matrix in Unity's world (right, up, forward)."""
    up, ahead = R.WORLD.T @ fr["Body"][1] @ np.array([0, 0, 1.0]), R.WORLD.T @ fr["Body"][1] @ np.array([0, -1.0, 0])
    return np.stack([np.cross(up, ahead), up, ahead], 1)


def ridden(fr, pawn, sheets, lean=14.0, arms=-72.0, flail=0.0, turned=0.0, drop=0.0, time=0.0, off=(0, 0, 0)):
    """The bird's mesh with the pawn on its back."""
    body = look(fr)
    seat = R.WORLD.T @ fr["Body"][2] + body @ (SEAT + [0, OVER + drop, 0]) + off
    return sheets.joined(P.skin(fr), pawn, pawn.sit(body, seat, lean, arms, flail, turned, time))


def picture(folder, name, view, size, sheets, floor=None, pawn=None):
    fr = poses(folder, name)
    at, body = fr["Body"][2], fr["Body"][1]
    ahead = body @ np.array([0, -1.0, 0])
    a = np.arctan2(ahead[0], -ahead[1])
    turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    eye, middle, zoom = VIEWS[view]
    return S.view(ridden(fr, pawn, sheets) if pawn else P.skin(fr), at + turn @ np.array(eye), at + turn @ np.array(middle, float), zoom, size, floor, sheets)


def main():
    folder, out, size, columns = sys.argv[1], sys.argv[2], tuple(int(x) for x in sys.argv[3].split("x")), int(sys.argv[4])
    sheets, ims = S.D.Sheets(os.environ.get("EAGLE_SHEET", "/tmp/b/sheet")), []
    pawn = R.Pawn() if any("+" in x for x in sys.argv[5:]) else None
    both = R.Sheets(sheets) if pawn else None
    for it in sys.argv[5:]:
        name, view = it.split(":")
        rides, name = "+" in name, name.replace("+", "")
        ground = 0.0 if poses(folder, name)["Body"][2][2] > 0.3 else None
        im = Image.fromarray(picture(folder, name, view, size, both if rides else sheets, ground, pawn if rides else None))
        ImageDraw.Draw(im).text((8, 6), it, fill=(30, 40, 60))
        ims.append(np.asarray(im))
    S.sheet(ims, columns, out)


if __name__ == "__main__":
    main()
