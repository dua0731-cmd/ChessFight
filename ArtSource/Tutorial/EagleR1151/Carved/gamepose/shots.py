"""What the game's own code poses, in pictures (run.sh first):
  python shots.py out.jpg WxH columns name:view ... [-g] [-y] [-f]
name: stand, greet1, dance2, dive, climb, brake0, bank, take0-26 (the leap), off0-30 and up0-60 (the tutorial's opening), m_angry ... (<work>/gamepose/meta.txt
lists them all); view: a name of VIEWS. -g on the ground; -y in the yard's evening light; -f flat and at once, what the game would not draw in pink.
"""

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import work
import holes
import pictures as P
import pose as Q
import yard
from compare import turns
from shapes import V, turn

VIEWS = {
    "bk": ((-1.9, 3.6, 1.5), (0, 0.1, 0.1), 45),
    "bkL": ((2.2, 3.4, 1.3), (0, 0.1, 0.1), 45),
    "sd": ((-4.2, 0.3, 0.5), (0, 0.1, 0), 45),
    "sdL": ((4.2, 0.3, 0.5), (0, 0.1, 0), 45),
    "side": ((-5.4, -1.2, 0.9), (0, 0, 0.1), 38),
    "sideL": ((5.4, -1.2, 0.9), (0, 0, 0.1), 38),
    "front": ((-1.9, -5.2, 0.9), (0, 0, 0.12), 38),
    "three": ((-3.6, -4.0, 1.3), (0, 0, 0.1), 38),
    "back": ((-2.6, 4.8, 1.9), (0, 0, 0.1), 38),
    "top": ((-1.5, -1.5, 6.2), (0, 0, 0), 38),
    "below": ((-2.6, -4.4, -2.2), (0, 0, 0), 38),
    "near": ((-1.9, -2.6, 0.95), (-0.02, -0.62, 0.55), 48),
    "nearL": ((1.9, -2.6, 0.95), (0.02, -0.62, 0.55), 48),
    "feet": ((-2.6, -2.2, -0.5), (0, 0.1, -0.65), 60),
}
GROUND = -0.84


class Game:
    """The harness' poses."""

    def __init__(self):
        self.poses = json.load(open(work.at("gamepose/out.json")))
        rows = (line.split() for line in open(work.at("gamepose/meta.txt")) if line.strip())
        self.meta = {r[0]: [float(x) for x in r[1:]] for r in rows}

    def bones(self, name, ahead=False):
        """({bone: turn}, {bone: place}) in the world; ahead: it goes forward by as much as the game moves it."""
        lift, pitch, roll, fwd = (self.meta.get(name, [0, 0, 0]) + [0])[:4]
        body = turn(np.cross(Q.FWD, -Q.UP), pitch) @ turn(np.cross(Q.LEFT, -Q.UP), roll)
        D, at = turns(self.poses, name)
        return {k: body @ d for k, d in D.items()}, {k: body @ p + V(0, -fwd if ahead else 0, lift) for k, p in at.items()}


def flat(size, view, v, f, colours):
    """A picture without Blender: the sheet's colours, one light."""
    eye, at, lens = view
    T, _ = holes.view(v, f, eye, at, lens, *size)
    p = v[f]
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    light = 0.42 + 0.58 * np.clip(n @ np.array([-0.35, -0.55, 0.76]) * 0.5 + 0.5, 0, 1)
    a = np.full(T.shape + (3,), (206, 218, 232), np.uint8)
    a[T >= 0] = np.clip(colours * 1.2 * light[:, None], 0, 255)[T[T >= 0]]
    a[T <= -2] = (255, 0, 200)
    return Image.fromarray(a)


def main():
    out, size, columns = sys.argv[1], tuple(int(x) for x in sys.argv[2].split("x")), int(sys.argv[3])
    items, ground, evening, quick = [a for a in sys.argv[4:] if a[0] != "-"], "-g" in sys.argv, "-y" in sys.argv, "-f" in sys.argv
    v, f, uv, nn, _, _, W = P.load()
    game, pictures, last, o = Game(), [], None, None
    if quick:
        sheet = np.asarray(Image.open(os.path.join(work.SHEET, "TU_EagleCarved_BaseColor.png")).convert("RGB"))
        u = np.clip((np.array([0, 1]) + uv.mean(1) * [1, -1]) * len(sheet), 0, len(sheet) - 1).astype(int)
        colours = sheet[u[:, 1], u[:, 0]].astype(float)
        if ground:
            m = len(v)
            f = np.concatenate([f, [(m, m + 2, m + 3), (m, m + 3, m + 1)]])
            colours = np.concatenate([colours, [(120, 130, 145)] * 2])
    else:
        P.reset()
        material = P.material()
        if evening:
            yard.yard(size, 24, floor=GROUND if ground else -2.2)
        else:
            P.studio(size, 12)
            if ground:
                P.bpy.ops.mesh.primitive_plane_add(size=2.4, location=(0, 0, GROUND))
                P.bpy.context.object.data.materials.append(P.plain("stone", (0.75, 0.68, 0.6)))
    for a in items:
        name, view = a.split(":")
        if name != last:
            D, at = game.bones(name)
            v2, n2 = P.bend(v, f[: len(uv)], nn, W, D, at)
            last = name
            if quick and ground:
                v2 = np.concatenate([v2, [(x, y, GROUND) for x in (-1.2, 1.2) for y in (-1.2, 1.2)]])
            if not quick:
                if o:
                    P.bpy.data.objects.remove(o)
                o = P.show(v2, f, uv, n2, [material])
        if quick:
            im = flat(size, VIEWS[view], v2, f, colours)
        elif evening:
            yard.camera(*VIEWS[view])
            im = Image.fromarray(yard.grade(yard.shoot()))
        else:
            P.camera(*VIEWS[view])
            P.shoot(work.at("_shot.png"))
            im = Image.open(work.at("_shot.png")).convert("RGB")
        ImageDraw.Draw(im).text((8, 6), a, fill=(30, 40, 60))
        pictures.append(im)
    P.board(pictures, columns, out)


if __name__ == "__main__":
    main()
