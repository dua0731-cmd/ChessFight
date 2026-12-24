"""The knight: the game's own outline, head and face; its arms and boots grow out of the body, and its mane sways on bones of its own
(dy, 2026-12-24)."""
import json
import os

import numpy as np

import pawn
from skin import BODY, CORNERS, LEFT, LIMB, RIGHT, Skin, blend, boot_ring, by_height, circle, ramp

HEAD = os.path.join(os.path.dirname(os.path.abspath(__file__)), "knight_head.json")
ROUNDER = .9975      # the game's knight has twenty sides under the neck, this one thirty-two

# height, half width, depth in front and behind: the game's knight, ring by ring
OUTLINE = np.array([
    (.1262, .2324, .2474, .2485), (.1310, .2852, .3075, .3075), (.1350, .3018, .3258, .3258), (.1492, .3121, .3367, .3367),
    (.2600, .2821, .3052, .3023), (.3090, .2316, .2537, .2474), (.3680, .2236, .2462, .2388), (.4066, .1887, .2142, .2021),
    (.5046, .1670, .1880, .1625), (.5630, .1542, .1626, .1560), (.6120, .1430, .1311, .1552)])
UNDER = [0, .1465, .2400], [.1200, .1236, .1262]
SKIRT = [.1262, .1310, .1350, .1492, .1860, .2230, .2600, .3090, .3380, .3680, .4066]
ARM_RINGS = [.4500, .4790, .5080, .5370, .5660]
NECK = [.5900]

SHARED = [
    (.262, dict(Hips=1)), (.309, dict(Spine=.83, Hips=.17)), (.368, dict(Spine=.51, Spine1=.49)), (.407, dict(Spine1=1)),
    (.505, dict(Spine2=1)), (.562, dict(Spine2=.62, Head=.38)), (.605, dict(Head=.82, Spine2=.18)), (.645, dict(Head=1))]
PAWN_RUSH = [
    (.129, dict(Hips=1)), (.154, dict(Hips=.94, Spine=.06)), (.260, dict(Hips=.74, Spine=.23, Spine1=.03)),
    (.309, dict(Spine=.47, Hips=.36, Spine1=.17)), (.368, dict(Spine1=.44, Spine=.42, Hips=.10, Head=.04)),
    (.407, dict(Spine1=.48, Head=.21, Spine=.16, Spine2=.15)), (.505, dict(Head=.57, Spine2=.43)), (.562, dict(Head=1))]

SHOULDER = np.array([.1140, .0140, .5080])           # what the arm turns about, inside the body
WRIST = np.array([.2230, .0135, .5080])
FOOT = np.array([.1480, 0, .0660])
OPENING, ARM = (.0610, .0560), .0495                 # the arm's opening (half width, half height) and its radius there
HAND, HAND_WIDE, HAND_ROUND = np.array([.3155, .0135, .5080]), .0785, .0805
CUFF = [(.2222, .0576), (.2270, .0600), (.2450, .0600), (.2500, .0575), (.2522, .0500)]

# the mane, tuft by tuft from the brow down: where each is rooted in the neck and where it points
MANE = [((0, .045, 1.150), (0, .186, 1.227)), ((0, .105, 1.120), (0, .290, 1.135)), ((0, .155, 1.020), (0, .351, .981)),
        ((0, .165, .880), (0, .364, .801)), ((0, .125, .610), (0, .264, .567))]


def outline(z):
    return [float(np.interp(z, OUTLINE[:, 0], OUTLINE[:, k])) * ROUNDER for k in (1, 2, 3)]


def under(r):
    return float(np.interp(r, *UNDER))


def wall(across, up):
    """The body's side round the arm: a distance around it and up from the arm's middle."""
    z = SHOULDER[2] + up
    wide, _, back = outline(z)
    a = np.arcsin(SHOULDER[1] / back) + across / wide
    return np.array([wide * np.cos(a), (back if a > 0 else outline(z)[1]) * np.sin(a), z])


def root_ring(f):
    """The arm's root: 0 on the body, 1 on the arm, a quarter round between them."""
    turn = f * np.pi / 2
    half, high = OPENING
    out = []
    for c, s in zip(np.cos(CORNERS), np.sin(CORNERS)):
        lift = np.hypot((half - ARM) * c, (high - ARM) * s) * (1 - np.cos(turn)) + .002 * f
        out.append(wall((half + (ARM - half) * np.sin(turn)) * c, (high + (ARM - high) * np.sin(turn)) * s) + [lift, 0, 0])
    return np.array(out)


def build(pawn_rush=False, mane=True):
    """mane: its tufts hang on Mane1 to Mane5 (else on the head, as stiff as they were)."""
    table = PAWN_RUSH if pawn_rush else SHARED
    weights = lambda z: by_height(table, z)
    skin = Skin()
    rows = [(under(r), r, r) for r in (.046, *pawn.LEG_RINGS)] + [(z, *outline(z)) for z in SKIRT]
    arms = len(rows)
    rows += [(z, *outline(z)) for z in ARM_RINGS + NECK]
    rims = skin.body(rows, weights, (1, arms), UNDER[1][0])
    for side in (LEFT, RIGHT):
        _arm(skin, rims[arms, side], side, weights)
    opening = boot_ring(0, .0290, .0715, .0755, 2.0, .1465)
    opening[:, 2] = [under(np.hypot(x, y)) for x, y in opening[:, :2]]
    for side in (LEFT, RIGHT):
        skin.move_rim(rims[1, side], opening, side)
        skin.boot(rims[1, side], pawn.BOOT, side)
    _head(skin, rims["top"], weights, mane)
    return skin.finish()


def _arm(skin, rim, side, weights):
    skin.move_rim(rim, root_ring(0), side, weights)
    chest, arm, hand = weights(SHOULDER[2]), {"*Arm": 1.0}, {"*Hand": 1.0}
    rings = [(root_ring(f), blend(chest, arm, share), BODY) for f, share in zip(pawn.ROOT, pawn.ROOT_SHARE)]
    at = lambda x: SHOULDER * [0, 1, 1] + [x, 0, 0]
    rings += [(circle(at(.1960), .0498), arm, BODY), (circle(at(.2120), .0506), blend(arm, hand, .3), BODY),
              (circle(at(.2215), .0512), hand, BODY)]
    rings += [(circle(at(x), r), hand, LIMB) for x, r in CUFF]
    for turn in np.radians((47, 62, 78, 94, 110, 126, 142, 157, 169)):
        rings.append((circle(HAND - [HAND_WIDE * np.cos(turn), 0, 0], HAND_ROUND * np.sin(turn)), hand, LIMB))
    skin.tube(rim, rings, (HAND + [HAND_WIDE, 0, 0], hand, LIMB), side, "arm")


def _head(skin, neck, weights, mane):
    """The game's own head, as it was modelled: only what holds it changes."""
    with open(HEAD, encoding="utf-8") as file:
        parts = json.load(file)
    for name, part in parts.items():
        tuft = int(name[4:]) - 1 if name.startswith("tuft") else None
        ids = []
        for p in part["points"]:
            hold = weights(p[2])
            if tuft is not None and mane:
                root, tip = np.array(MANE[tuft])
                share = float(ramp(.02, .62, (p - root) @ (tip - root) / ((tip - root) @ (tip - root))))
                hold = blend(hold, {f"Mane{tuft + 1}": 1.0}, share)
            ids.append(skin.point(p, hold, name))
        for face in part["faces"]:
            skin.face([ids[k] for k in face], part["stripe"])
        if name == "head":
            skin.join(neck, ids[:20])
