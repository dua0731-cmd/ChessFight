"""Puts the characters' new bodies into the game's FBX files.

    python Tools/CharacterSkins/make.py                    writes into Assets, from the repository's root or anywhere else
    python Tools/CharacterSkins/make.py --out <folder>     leaves Assets alone and writes the files there
    python Tools/CharacterSkins/make.py pawn               one piece only

Any Python with numpy (Blender's own too); the FBX files must be there, not their Git LFS pointers. Only the body's mesh and its hold
on the bones change: skeletons, bind poses, animation curves and props stay as they are, byte for byte. A file may be put through
again. Afterwards in Unity: ChessFight > Development > Ragdoll Lab > Bake Character Skins (PieceModelBaker.BakeSkins).
"""
import argparse
import os

import numpy as np

import bishop
import film
import king
import knight
import pawn
import queen
import rook
from fbxbody import body_of, put_body, put_bone, put_mark
from fbxfile import Scene
from normals import corner_normals

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets")
PAWN_FILMS = "CoverEyes", "FistPump", "HopDance", "March", "Tantrum"
BISHOP_FILMS = "Dance", "Fury", "Glide", "Spill", "Taunt"
KNIGHT_FILMS = "Dance", "Fury", "Hay", "Joust", "LJump"
ROOK_FILMS = "Crumble", "Dance", "Fury", "Slide", "Taunt"
QUEEN_FILMS = "Fluster", "Fury", "Spin", "Taunt", "Waltz"

# What a piece's arms turn about: how far out on its left and on its right, and how high. The models before these had it there
# (measured on their loose arms), and so the drawn hands stay where they were: Sword Fight's swords are held by them.
SHOULDERS = dict(King=(.13213, .13213, .72830), Queen=(.10757, .10757, .80310), Rook=(.18001, .17367, .50781),
                 Bishop=(.09099, .09099, .63460), Knight=(.11601, .10967, .50781))

# Pawn.fbx stays as it is: RagdollLabBuilder measures the ragdoll's joints and colliders on its separate parts.
PAWN_SKIN, PAWN_SKIN_ID = "Art/Pawn/PawnSkin.fbx", "7d0f3b52c6f94a0fb1a6e3c98d24175e"


def write(skin, source, target, change=None, bones=None):
    """The skin in a copy of an FBX file. change: what else is done to the file first; bones: other bones for some points."""
    scene = Scene(os.path.join(ASSETS, source))
    if change:
        change(scene)
    points = np.array(skin.points)
    put_body(scene, points, skin.faces, np.array(skin.stripes), bones or skin.weights, corner_normals(points, skin.faces, skin.limbs()))
    kept = untouched(Scene(os.path.join(ASSETS, source)), scene)
    os.makedirs(os.path.dirname(target), exist_ok=True)
    scene.write(target)
    print(f"{os.path.basename(target)}: {len(points)} points, {sum(len(f) - 2 for f in skin.faces)} triangles; "
          f"{kept} of its curves as they were")


def untouched(before, after):
    """Makes sure that nothing but the body changed; returns how many animation curves came through."""
    changed = [o for o in before.objects.children if o.id not in after.by_id or not o.same(after.by_id[o.id])]
    meshes = [body_of(before)[0].id]
    for ball in "ElbowLeft", "ElbowRight":       # the pawn's films: fitted to the thinner arm
        if before.model(ball):
            meshes += [g.id for g in before.under(before.model(ball), b"Geometry")]
    wrong = [f"{o.name.decode()} {o.label}" for o in changed if o.name not in (b"Deformer", b"Pose") and o.id not in meshes]
    if wrong:
        raise RuntimeError("this would change more than the body: " + ", ".join(wrong[:8]))
    return len(before.of(b"AnimationCurve"))


def film_bones(skin, renamed, faces):
    """The bones the emote films move a body by. renamed: bones that got a second one of their own; faces: the bone of each part of
    the face, which the films blink and squint with."""
    return [{faces[part]: 1.0} if part in faces else {renamed.get(bone, bone): w for bone, w in weights.items()}
            for part, weights in zip(skin.parts, skin.weights)]


def own(*limbs):
    """These bones on both sides, and the names of the ones that take their place in a film (the game goes by a name's end)."""
    return {side + limb: "Skin" + side + limb for limb in limbs for side in ("Left", "Right")}


def make_pawn(place):
    write(pawn.build(), "Art/Pawn/Pawn.fbx", place(PAWN_SKIN))
    if not os.path.exists(place(PAWN_SKIN) + ".meta"):
        with open(os.path.join(ASSETS, "Art/Pawn/Pawn.fbx.meta"), encoding="utf-8") as like:
            lines = [f"guid: {PAWN_SKIN_ID}\n" if line.startswith("guid:") else line for line in like]
        with open(place(PAWN_SKIN) + ".meta", "w", encoding="utf-8", newline="\n") as meta:
            meta.writelines(lines)
    rush = "Art/PawnRushRig/Pawn_Rigged_PawnRush.fbx"
    write(pawn.build(pawn_rush=True), rush, place(rush))
    skin = pawn.build(film=True)
    bones = film_bones(skin, own("Arm", "ForeArm"),
                       {"eyeL": "EyeL", "glintL": "EyeL", "eyeR": "EyeR", "glintR": "EyeR"})
    for name in PAWN_FILMS:
        path = f"Resources/Emotes/Pawn/PawnEmote_{name}.fbx"
        write(skin, path, place(path), film.pawn_arms, bones)


def marks(scene, name, piece):
    """What the arms turn about, where the hands begin and what the boots turn about."""
    left, right, high = SHOULDERS[name]
    for side, mirror, out in (("Left", 1, left), ("Right", -1, right)):
        for mark, at in (("Shoulder", (out, .01367, high)), ("Wrist", piece.WRIST), ("Foot", piece.FOOT)):
            put_mark(scene, f"Mark{side}{mark}", np.array(at) * [mirror, 1, 1])


def make_piece(place, name, piece, films=(), renamed={}, faces={}, still=None, moving=None):
    """A piece's body in its two files, and its films. renamed, faces: see film_bones, a face part named without its side; still, moving: what
    else its files and its films need."""
    def change(scene):
        marks(scene, name, piece)
        if still:
            still(scene)

    shared, rush = f"Art/Pieces/{name}/{name}_Rigged.fbx", f"Art/PawnRushRig/{name}_Rigged_PawnRush.fbx"
    for path in shared, rush:
        write(piece.build(), path, place(path), change)
    if not films:
        return
    skin = piece.build(film=True)
    bones = film_bones(skin, renamed, {part + side: bone + side for part, bone in faces.items() for side in "LR"})
    for title in films:
        path = f"Resources/Emotes/{name}/{name}Emote_{title}.fbx"
        write(skin, path, place(path), moving, bones)


def make_bishop(place):
    make_piece(place, "Bishop", bishop, BISHOP_FILMS, own("Arm", "Hand"), dict(eye="Eye", glint="Star", cheek="Cheek"),
               moving=film.bishop_hands)


def make_knight(place):
    def mane(scene):
        for k, (root, tip) in enumerate(knight.MANE):
            put_bone(scene, f"Mane{k + 1}", "Head", root, tip)

    make_piece(place, "Knight", knight, KNIGHT_FILMS, {}, dict(eye="Eye", glint="Eye", brow="Brow", cheek="Cheek"), mane, mane)


def make_rook(place):
    make_piece(place, "Rook", rook, ROOK_FILMS, {}, dict(eye="Eye", glint="Eye", cheek="Cheek"))


def make_queen(place):
    make_piece(place, "Queen", queen, QUEEN_FILMS, {}, dict(eye="Eye", star="Star", brow="Lash", lash="Lash", tip="Lash"))


def make_king(place):
    make_piece(place, "King", king)          # it has no emote films


PIECES = {"pawn": make_pawn, "bishop": make_bishop, "knight": make_knight, "rook": make_rook, "queen": make_queen, "king": make_king}

if __name__ == "__main__":
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("pieces", nargs="*", choices=[*PIECES, []], help=f"{', '.join(PIECES)} (default: all)")
    ask.add_argument("--out", help="a folder to write to instead of Assets")
    given = ask.parse_args()
    for piece in given.pieces or PIECES:
        PIECES[piece](lambda path: os.path.join(given.out or ASSETS, path))
