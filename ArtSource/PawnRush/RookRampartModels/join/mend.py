"""Puts right what the first bake left wrong in the wall and the tower, without baking them again (12-25; prepare.py does the same from now on).

    python3 mend.py <folder of the pickles> <the generated wall's .glb> <the tower's .glb>          then pieces.py, export.py

1. the wall's rows begin and end at real grooves, not at the slice's own short corner stones (wall.between_grooves);
2. its merlons and rolls and the tower's crown are an even net over the generated ones, round where they are round (net.py);
3. the far copies of the wall and the tower: a stone's flat face is told by the generated surface itself, so that no slanting shade lies on it;
4. the boards and the siege tower: their flat faces look straight ahead, so that no shade lies on a floor like clouds (light.straightened).
"""

import os
import pickle
import sys

import devices as D
import light
import numpy as np
import prepare as M

if __name__ == "__main__":
    for name in ("wall", "tower"):
        path = os.path.join(sys.argv[1], name + ".pkl")
        d = pickle.load(open(path, "rb"))
        if d.get("mended"):
            print(name, "is mended already")
            continue
        relief = light.whole(*d["pics"])[1]
        if name == "wall":
            d["parts"], d["far"] = M.laid(d["parts"], M.wall(sys.argv[2], tris=None, **M.MODELS["wall"]), relief)
            for k in ("foot", "courses", "collar"):
                print("  ", k, *[np.round(np.diff(r.joints), 2).tolist() for r in d["parts"][k]])
        else:
            d["parts"], d["far"] = M.crowned(d["parts"], M.tower(sys.argv[3], tris=None, **M.MODELS["tower"]), relief)
        d["mended"] = True
        with open(path, "wb") as f:
            pickle.dump(d, f)
        print(name, "mended", flush=True)
    for name in ("planks", "siege"):
        path = os.path.join(sys.argv[1], name + ".pkl")
        d = pickle.load(open(path, "rb"))
        if d.get("straight"):
            print(name, "is straight already")
            continue
        with open(path, "wb") as f:
            pickle.dump(D.straight(d), f)
        print(name, "straightened", flush=True)
