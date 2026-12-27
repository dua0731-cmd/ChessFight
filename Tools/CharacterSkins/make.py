"""Corrects the characters' bodies in the game's FBX files, only where the user asked for it (R1171).

    python Tools/CharacterSkins/make.py                    writes into Assets, from the repository's root or anywhere else
    python Tools/CharacterSkins/make.py --out <folder>     leaves Assets alone and writes the files there
    python Tools/CharacterSkins/make.py queen rook         these pieces only

Any Python with numpy (Blender's own too); the FBX files must be there, not their Git LFS pointers. Skeletons, animation curves and
props stay as they are, byte for byte, and so does a body whose hold on the bones is all that changes. A file may be put through
again. Afterwards in Unity: ChessFight > Development > Ragdoll Lab > Bake Character Skins (PieceModelBaker.BakeSkins).
"""
import argparse
import os

import numpy as np

import bends
import bishop
import instead
import knight
import pawn
import rook
from fbxbody import Body, body_of
from fbxfile import Scene

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets")
FILMS = dict(Pawn=("CoverEyes", "FistPump", "HopDance", "March", "Tantrum"), Rook=("Crumble", "Dance", "Fury", "Slide", "Taunt"),
             Knight=("Dance", "Fury", "Hay", "Joust", "LJump"), Bishop=("Dance", "Fury", "Glide", "Spill", "Taunt"))


def shared(piece):
    """What a piece wears in Sword Fight, in the practice yard and in the menus."""
    return f"Art/Pieces/{piece}/{piece}_Rigged.fbx"


def rush(piece):
    """What it wears in Pawn Rush."""
    return f"Art/PawnRushRig/{piece}_Rigged_PawnRush.fbx"


def films(piece):
    """What it wears in its emotes: their films were made on the bends that these bodies have, so those stay."""
    return [f"Resources/Emotes/{piece}/{piece}Emote_{title}.fbx" for title in FILMS[piece]]


# ---------------------------------------------------------------- the pieces

def make_pawn(change):
    for path in rush("Pawn"), *films("Pawn"):
        change(path, pawn.no_legs, Body.write)


def make_rook(change):
    def face(body):
        rook.eyes(body)
        rook.wall(body)

    like = Body(Scene(os.path.join(ASSETS, shared("Rook"))))
    face(like)

    def rush_face(body):
        face(body)
        rook.as_shared(body, like)

    change(shared("Rook"), face, Body.write)
    change(rush("Rook"), rush_face, Body.write)
    for path in films("Rook"):                       # no film bends the tower between its hem and its battlements
        change(path, rook.eyes, Body.write_points)


def make_knight(change):
    def bend_and_mane(body):
        bends.bend(body, "Knight")
        knight.mane(body)

    for path in shared("Knight"), rush("Knight"):
        change(path, bend_and_mane, Body.write_hold)
    for path in films("Knight"):
        change(path, knight.mane, Body.write_hold)


def make_bishop(change):
    def match(body):
        bishop.shape(body)
        bends.bend(body, "Bishop")

    for path in shared("Bishop"), rush("Bishop"):
        change(path, match, Body.write)
    for path in films("Bishop"):
        change(path, lambda body: bishop.shape(body, emote=True), Body.write)


def make_queen(change):
    for path in shared("Queen"), rush("Queen"):
        change(path, lambda body: bends.bend(body, "Queen"), Body.write_hold)


def make_king(change):
    for path in shared("King"), rush("King"):
        change(path, lambda body: bends.bend(body, "King"), Body.write_hold)


PIECES = {"pawn": make_pawn, "rook": make_rook, "knight": make_knight, "bishop": make_bishop, "queen": make_queen, "king": make_king}


# ---------------------------------------------------------------- one file

def correct(path, change, write, out):
    source = os.path.join(ASSETS, path)
    scene, was = Scene(source), Scene(source)
    body = Body(scene)
    change(body)
    write(body)
    curves = untouched(was, scene, write is not Body.write_hold)
    target = os.path.join(out, path)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    scene.write(target)
    print(f"{os.path.basename(path)}: {told(Body(was), Body(scene))}; {curves} curves as they were")


def untouched(before, after, shape):
    """Makes sure that nothing but the body changed, and its shape only if that was meant. Returns how many animation curves came
    through."""
    changed = [o for o in before.objects.children if o.id not in after.by_id or not o.same(after.by_id[o.id])]
    wrong = [f"{o.name.decode()} {o.label}" for o in changed
             if o.name not in (b"Deformer", b"Pose") and not (shape and o.id == body_of(before)[0].id)]
    if wrong:
        raise RuntimeError("this would change more than the body: " + ", ".join(wrong[:8]))
    return len(before.of(b"AnimationCurve"))


def told(was, now):
    """In words, what is different."""
    if len(was.points) != len(now.points):
        size = lambda body: f"{len(body.points)} points, {sum(len(f) - 2 for f in body.faces)} triangles"
        return f"{size(was)}, now {size(now)}"
    moved = np.linalg.norm(now.points - was.points, axis=1)
    held = sum(any(abs(a.get(bone, 0) - b.get(bone, 0)) > .001 for bone in {**a, **b}) for a, b in zip(was.hold, now.hold))
    return f"{len(now.points)} points, {np.count_nonzero(moved > 1e-7)} moved by up to {1000 * moved.max():.1f} mm, {held} held otherwise"


if __name__ == "__main__":
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("pieces", nargs="*", choices=[*PIECES, []], help=f"{', '.join(PIECES)} (default: all)")
    ask.add_argument("--out", default=ASSETS, help="a folder to write to instead of Assets")
    ask.add_argument("--instead", type=int, choices=[*instead.CORNERS], help="another rook and bishop to look at (instead.py)")
    given = ask.parse_args()
    if given.instead:
        instead.take(given.instead)
    for piece in given.pieces or PIECES:
        PIECES[piece](lambda path, change, write: correct(path, change, write, given.out))
