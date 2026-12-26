"""The shade things throw on the floor they stand on: for every spot of the walked floors how much of the room over it can be seen from there, near by. The bounced
light (bounce.py) knows only every metre of the room, the lamps hang high: without this the tables, the pillars and the cupboards would float over the floor.

    python contact.py         <work>/game/contact.npz, and <work>/game/look/contact.jpg to look at; about a minute

One picture for the whole section, seen from above: its red is the floor of the hall and of the robe chamber, its green the lanes, one storey complex up. What moves
(DRIVEN) is left out: its shade would stay behind.
"""

import multiprocessing as mp
import sys

import numpy as np
import quicklook as Q
from embreex import rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh
from grey import Grey
from PIL import Image
from scipy.ndimage import gaussian_filter
from where import out

SIZE = (512, 2048)  # points along x and to the north
WIDE, LONG = 48.0, 192.0  # metres; x from -WIDE / 2, north from 0
LEVELS = ((0.0, 9.0), (7.2, 3.0))  # a floor's height, how far away something still shades it: down in the hall stand giants' tables
RAYS = 64
# what the devices move, and what hangs on it
DRIVEN = ("pile", "rack", "ring", "staff", "scepter", "crown", "tiara", "earring", "trunk_lid", "shear_arm", "hanger", "ride_", "perfume", "bulb", "iron", "roof_door", "signal")
CORES = 4

_all = {}


def _seen(job):
    """how much is free over these places, all of them on one floor"""
    at, reach, seed = job
    if "tree" not in _all:
        _all["tree"] = rtcs.EmbreeScene()
        _all["mesh"] = TriangleMesh(_all["tree"], _all["P"])
    r = np.random.default_rng(seed)
    n = len(at)
    k = (np.arange(RAYS) + r.random((n, RAYS))) / RAYS
    turn = 2 * np.pi * (np.arange(RAYS) * 0.6180340 + r.random((n, 1)))
    flat = np.sqrt(k)
    d = np.stack([np.cos(turn) * flat, np.sqrt(1 - k), np.sin(turn) * flat], -1).astype(np.float32).reshape(-1, 3)
    o = np.repeat(at.astype(np.float32), RAYS, 0)
    far = _all["tree"].run(o, d, dists=np.full(len(o), reach, np.float32), query="DISTANCE")
    shut = np.clip(1 - far / reach, 0, 1) ** 1.2
    return 1 - shut.reshape(n, RAYS).mean(1)


def main():
    P = Q.scene(Grey(), np.zeros(3), far=True, keep=lambda name, at: not name.startswith(DRIVEN))[0]
    _all["P"] = P.astype(np.float32)
    x = (np.arange(SIZE[0]) + 0.5) / SIZE[0] * WIDE - WIDE / 2
    north = (np.arange(SIZE[1]) + 0.5) / SIZE[1] * LONG
    maps = []
    with mp.get_context("fork").Pool(CORES) as pool:
        for y, reach in LEVELS:
            at = np.stack(np.broadcast_arrays(x[None], y + 0.04, -north[:, None]), -1).reshape(-1, 3)
            free = np.concatenate(pool.map(_seen, [(p, reach, k) for k, p in enumerate(np.array_split(at, 128))], 1))
            maps.append(gaussian_filter(free.reshape(SIZE[1], SIZE[0]).astype(np.float32), 0.8))
            print("floor at %.1f: %.2f of the room over it seen on the average" % (y, maps[-1].mean()), flush=True)
    np.savez(out("contact.npz"), seen=np.stack(maps, -1))
    look = np.concatenate([np.rot90(m, -1)[:, ::-1] for m in maps])
    Image.fromarray((look * 255).astype(np.uint8)).save(out("look/contact.jpg"), quality=88)


if __name__ == "__main__":
    sys.exit(main())
