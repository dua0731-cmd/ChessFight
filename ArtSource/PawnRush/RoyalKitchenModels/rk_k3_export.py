"""Royal kitchen K3 (rk-north, R1097) into Unity (the user, 12-14: "오키 유니티에 넣어"): the lightened blends
(rk_k3_*_lite.blend, rk_lighten.py lite k3) and their far copies to FBX with rk_kit.export.

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python rk_k3_export.py

Writes Assets/Resources/RoyalKitchen/Models/K3/<model>.fbx and Models/K3/LOD/<model>_LOD1.fbx:
  K3_hearth    chimney breast, firebox, mantel, corbels, pot shelf and pots, spit forks, fire dogs, crank (section frame)
  K3_roast     one roast on its spit in the spit's own frame (the builder's "RK roast <n> front/back" turns it; all ten
               roasts are this one mesh)
  K3_vault     the vault shell, ribs, lunettes, corbels (section frame)
  K3_columns   the nine columns (section frame; the builder has no column, so no collider stands there - hung or not as
               the user decides)
  K3_serving   pot stair, serving gallery faces, rails, counter, lift, exit arch and doors (section frame)
  K3_walls     the north wall and the north end of the west wall (section frame)
  K3_cooks     the eleven cooks from rk_k3_cooks.blend as they are (placeholders for the user's Tripo pieces; no LOD)
Section frame = the builder's kitchen coordinates (Blender (x, y, z) = Unity (x, z, y), the kitchen floor at 0).
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import rk_kit as k   # noqa: E402

# blend -> [(model, object names or a name prefix ending in '*', pivot object or None)]
PLAN = {
    "rk_k3_hearth_lite.blend": [
        ("K3_hearth", ["K3 chimney breast", "K3 corbels", "K3 fire dogs", "K3 firebox", "K3 hearth east cheek",
                       "K3 landing pier", "K3 mantel", "K3 pot shelf", "K3 shelf pots", "K3 spit crank",
                       "K3 spit forks"], None),
        ("K3_roast", None, "roast"),
    ],
    "rk_k3_vault_lite.blend": [
        ("K3_vault", ["K3 vault", "K3 vault ribs", "K3 vault lunettes", "K3 vault corbels"], None),
        ("K3_columns", "K3 column *", None),
    ],
    "rk_k3_serving_lite.blend": [
        ("K3_serving", "K3 *", None),
    ],
    "rk_k3_walls_lite.blend": [
        ("K3_walls", "K3 *", None),
    ],
    "rk_k3_cooks.blend": [
        ("K3_cooks", "K3 cook *", None),
    ],
}


def _near_objects():
    """The scene's drawn meshes (not the far copies)."""
    far = bpy.data.collections.get("k3 LOD1")
    skip = set(far.all_objects) if far else set()
    return [o for o in bpy.context.scene.objects if o.type == "MESH" and o not in skip and not o.name.endswith("_LOD1")]


def _unturned_roast():
    """A roast hanging pale side down (the stills turn two of them over): its frame is the spit's rest frame."""
    for o in sorted(_near_objects(), key=lambda o: o.name):
        if o.name.startswith("K3 roast ") and abs(o.matrix_world.to_euler().x) < 1e-3:
            return o
    raise RuntimeError("no unturned roast")


def run():
    written = []
    for blend, models in PLAN.items():
        bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, blend))
        near = _near_objects()
        for model, names, pivot in models:
            if pivot == "roast":
                ob = _unturned_roast()
                obs, piv = [ob], ob.matrix_world.copy()
            else:
                if isinstance(names, str):
                    obs = [o for o in near if o.name.startswith(names[:-1])]
                else:
                    obs = [o for o in near if o.name in names]
                    missing = set(names) - {o.name for o in obs}
                    if missing:
                        raise RuntimeError("%s: missing %s" % (model, sorted(missing)))
                piv = None
            col = bpy.data.collections.new("export " + model)
            bpy.context.scene.collection.children.link(col)
            for o in obs:
                col.objects.link(o)
            out = k.export(col.name, model, "K3", pivot=piv, lod=True)
            written += out
            print("[k3 export] %s: %d objects, %d tris -> %s" % (model, len(obs), k.tris(obs), ", ".join(out)),
                  flush=True)
    print("[k3 export] %d files" % len(written))


if __name__ == "__main__":
    run()
