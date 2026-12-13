"""Royal kitchen K3 (rk-north, R1097): the whole north zone put together for one picture from concept C's viewpoint.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k3_zone.py

Builds rk_k3_hearth, rk_k3_serving, rk_k3_cooks, rk_k3_vault and rk_k3_walls into one scene (nothing new modelled here).
Picture-only extras, not saved with any part: a plain flagstone floor plane (the floor is not K3's) and still lights under
the vault (the kitchen's lights are Unity's). Concept C is drawn mirrored against the builder (its hearth on the left, the
pot stair and the exit on the right); the builder's kitchen has the exit in the west, so the picture looks from the
south-east to set the same pieces in the same depth order (hearth far, pot stair and gallery to the side, the exit high
in the corner). Writes rk_k3_zone.blend and stills/k3/final/zone_concept_view.png (+ a compare with concept C).
"""
import os, sys

import bpy
import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rk_k3_common as k3   # noqa: E402
from rk_k3_common import *  # noqa: E402,F401,F403
import rk_k3_hearth as hearth   # noqa: E402
import rk_k3_serving as serving   # noqa: E402
import rk_k3_cooks as cooks   # noqa: E402
import rk_k3_vault as vault   # noqa: E402
import rk_k3_walls as walls   # noqa: E402

FINAL = os.path.join(HERE, "stills", "k3", "final")


def picture_extras():
    col = k3.collection("K3 picture only")
    bm = bmesh.new()
    plate(bm, RoomX0, RoomX1, 60.0, RoomZ1, -.3, 0.0, 0)
    ob = k3.obj("K3 picture floor", bm, col, ["flagstone"], smooth_angle=None)
    k3.uvs(ob, salt=90)
    for i, (x, y) in enumerate([(-20, 80), (8, 80), (36, 80), (-20, 100), (8, 98), (36, 100), (-30, 104)]):
        li = bpy.data.lights.new("K3 still light %d" % i, "POINT")
        li.energy = 40000.0
        li.shadow_soft_size = 3.0
        li.color = (1.0, .82, .6)
        lo = bpy.data.objects.new(li.name, li)
        lo.location = (x, y, 19.0)
        col.objects.link(lo)
    return col


def main():
    k3.fresh()
    hearth.build()
    serving.build()
    cooks.build()
    vault.build()
    walls.build()
    tri = sum(k.tris([o]) for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith("K3 picture"))
    print("[k3 zone] %d objects, %d tris (instances counted)" % (len(bpy.data.objects), tri))
    k3.save("rk_k3_zone")
    picture_extras()
    os.makedirs(FINAL, exist_ok=True)
    png = k3.render(os.path.join(FINAL, "zone_concept_view.png"), (2.0, 100.0, 9.0), 13, 12, 63, lens=24, w=1536, h=1024)
    k3.compare(os.path.join(HERE, "..", "..", "..", "Docs", "PawnRush", "ConceptArt", "RoyalKitchenConcept",
                            "RK_C_old_cellar.png"), png, os.path.join(FINAL, "zone_concept_compare.png"))


if __name__ == "__main__":
    main()
