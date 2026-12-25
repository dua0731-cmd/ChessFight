"""The game's poses (EagleBody, by the harness) against pose.py's: the worst turn (degrees) and place (mm) of any bone. The eyes and the crest move by
themselves in the game, so they always differ a little."""

import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import work
import carved_gen as G
import pose as Q

Q.use(G)
MIRROR = np.diag([-1.0, 1, 1])
ALIVE = ("Eye", "Crest")


def turns(poses, name):
    """{bone: turn}, {bone: place} of one of the harness' poses in Blender's axes, before the body's own turn."""
    D, P = {}, {}
    for k, q in poses[name].items():
        D[k] = MIRROR @ Q.mat(np.array([q[3], q[0], q[1], q[2]])) @ MIRROR
        P[k] = MIRROR @ np.array(q[4:7])
    return D, P


def main():
    poses = json.load(open(work.at("gamepose/out.json")))

    def base():
        b = Q.Bird()
        Q.glide(b, 0)
        Q.legs(b, "tucked")
        b["tailSpread"], b["tailCup"], b["toes"] = 3.4, 2.0, 35
        return b

    def flexed(b, load):
        for s in "LR":
            b["flex" + s] = {n: -load * (5 + 20 * G.share(q[2])) for n, q in Q.FLIGHT.items()}

    def check(name, b):
        (D, P), (E, R) = turns(poses, name), Q.solve(b)
        both = [k for k in D if k in E and k != "Body"]
        turn = {k: np.degrees(np.arccos(np.clip((np.trace(D[k].T @ E[k]) - 1) / 2, -1, 1))) for k in both if not k.startswith(ALIVE)}
        off = {k: np.linalg.norm(P[k] - R[k]) * 1000 for k in both}
        a, c = max(turn, key=turn.get), max(off, key=off.get)
        print(f"{name:8s} turn {turn[a]:.3f} ({a}), place {off[c]:.2f} mm ({c})")

    b = base()
    flexed(b, -0.22)
    check("glide", b)
    for p in (10, 28, 45, 65, 85):
        b = base()
        Q.beat(b, p * 0.01, 1, 6, 31)
        flexed(b, b["load"])
        b["tailSpread"] = 1.2
        check(f"beat{p}", b)
    for x in (30, 60, 100):
        b = base()
        Q.fold(b, x * 0.01)
        drawn = float(Q.smooth(0, 0.85, x * 0.01))
        flexed(b, -0.22 * (1 - drawn))
        b["tailSpread"] = 3.4 + (2 - 3.4) * drawn
        check(f"fold{x}", b)
    b = base()
    flexed(b, -0.22)
    b.update(neckYaw=-40, neckPitch=25, headYaw=12, headPitch=8, headRoll=9, tailPitch=-20, tailYaw=-9, tailRoll=-11, jaw=12, crest=9, breath=3)
    b["tailSpread"] = 3.4 + 0.11 * 20
    check("neck", b)


if __name__ == "__main__":
    main()
