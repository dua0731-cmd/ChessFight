"""The game's own models as parts ready to place: name -> list of (P in metres, tri, corner normals, corner uvs, texture or colour)."""

import os
import re

import numpy as np

import fbxread
from paths import REPO
from paths import asset as get

A = "Assets/"
SRC = dict(
    ladder=(A + "Resources/KnightStables/Models/Z1/Z1_A11_stall_ladder/Z1_A11_stall_ladder.fbx", None),
    barrel=(A + "Resources/KnightStables/Models/Z1/Z1_A08_barrel/Z1_A08_barrel.fbx", None),
    crate=(A + "Resources/KnightStables/Models/Z1/Z1_A09_crate/Z1_A09_crate.fbx", None),
    butt=(A + "Resources/FlagDrillYard/Models/Z1/Z1_A05_archery_butt/Z1_A05_archery_butt.fbx", None),
    rack=(A + "Resources/FlagDrillYard/Models/Z1/Z1_A06_weapon_rack/Z1_A06_weapon_rack.fbx", None),
    rook=(A + "Art/Pieces/Rook/Rook_Rigged.fbx", A + "Art/Pieces/Rook/Rook_Albedo.png"),
    pawn=(A + "Art/Pawn/Pawn.fbx", A + "Art/Pawn/PawnAlbedo.jpg"),
    bush=(
        A + "Art/Tutorial/Models/TU_Bush.fbx",
        {"TU_Bark": A + "Art/Tutorial/Textures/TU_Bark_BaseColor.png", "TU_Leaves": A + "Art/Tutorial/Textures/TU_Leaves_BaseColor.png"},
    ),
    treeA=(
        A + "Art/Tutorial/Models/TU_TreeA.fbx",
        {"TU_Bark": A + "Art/Tutorial/Textures/TU_Bark_BaseColor.png", "TU_Leaves": A + "Art/Tutorial/Textures/TU_Leaves_BaseColor.png"},
    ),
    treeC=(
        A + "Art/Tutorial/Models/TU_TreeC.fbx",
        {"TU_Bark": A + "Art/Tutorial/Textures/TU_Bark_BaseColor.png", "TU_Leaves": A + "Art/Tutorial/Textures/TU_Leaves_BaseColor.png"},
    ),
)
_c, _s = {}, {}


def shells(o):
    """vertex -> number of the separate shell it belongs to (vertices in one place count as one)"""
    _, inv = np.unique(np.round(o["P"] / o["P"][:, 1].max(), 4), axis=0, return_inverse=True)
    inv = inv.ravel()
    par = np.arange(inv.max() + 1)

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a

    for a, b, c in inv[o["cp"][o["tri"]]]:
        ra, rb, rc = find(a), find(b), find(c)
        par[ra] = par[rb] = par[rc] = min(ra, rb, rc)
    return np.array([find(i) for i in range(len(par))])[inv]


def load(name):
    if name in _c:
        return _c[name]
    path, tx = SRC[name]
    obs = [o for o in fbxread.load(get(path)) if len(o["tri"]) and "LOD1" not in o["name"] and "LOD2" not in o["name"]]
    lo = np.min([o["P"].min(0) for o in obs], 0)
    hi = np.max([o["P"].max(0) for o in obs], 0)
    c = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    out = []
    for o in obs:
        for i, m in enumerate(o["mats"] or ["?"]):
            t = o["tri"][o["mat"] == i]
            if not len(t):
                continue
            if isinstance(tx, str):
                f = get(tx)
            elif isinstance(tx, dict):
                f = get(tx[m]) if m in tx else None
            else:
                p = os.path.join(os.path.dirname(path), re.sub(r"\.\d+$", "", m) + ".png")
                f = get(p) if os.path.exists(os.path.join(REPO, p)) else None
            out.append((o["P"][o["cp"][t]] - c, o["N"][t] if o["N"] is not None else None, o["UV"][t] if o["UV"] is not None else None, f, m))
            _s.setdefault(name, []).append(shells(o)[o["cp"][t[:, 0]]])
    _c[name] = (out, hi - lo)
    return _c[name]


if __name__ == "__main__":
    for n in SRC:
        p, s = load(n)
        print(n, s.round(2), [(len(x[0]), os.path.basename(x[3] or "-"), x[4]) for x in p])
