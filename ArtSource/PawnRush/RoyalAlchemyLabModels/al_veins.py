"""Royal alchemy lab (R1122): the cracks of the still's belly as lines, for the light that soaks into them (2026-12-29, the user:
"연금술실 처럼 멋있게 빨려 들어가면 좋겠어"). blender -b --factory-startup --python al_veins.py [-- <Unity root>]

What the still drinks lands on a few corners of al_crack.py's net ("L"), and runs through its cracks from there: each line ("V") is one
crack, each of its points knows how far the way there is (0 at a landing, 1 at the last crack reached). RoyalAlchemyLabDressing.Draught.cs
reads Models/Still/veins.txt: x, height, z round the hall's middle, the skin's normal the same way, the share of the way.
"""
import heapq, math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import al_still as A                # noqa: E402
sys.path.insert(0, os.path.join(HERE, "..", "CarriageYardModels", "textures"))
import rcy_unity_materials as ru    # noqa: E402

WANTED = (-36, -12, 11, 34, 57, 80, 102, 125, 148, 171, 194, 217)     # bearings (degrees): the entry's side has the stem's pipe
UP = .125                                                             # over the plates' tops (al_crack.UPPER + .03)


def main():
    root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.abspath(os.path.join(HERE, "..", "..", ".."))
    d = A.crack()
    knots, wide = np.array(d.knots), d.wide
    bearing = np.degrees(knots[:, 0] / 7.5)
    used = {v for k, e in d.edges.items() if not e["rim"] for v in k}
    land = []
    for w in WANTED:
        off = np.abs((bearing - w + 180) % 360 - 180) * .13 + np.abs(knots[:, 1] - 2.5) * 1.0
        land.append(min((i for i in range(len(knots)) if i in used and i not in land and 1.2 < knots[i][1] < 4.2), key=lambda i: off[i]))
    paths, near = {}, {}
    for (a, b), e in d.edges.items():
        if e["rim"]:
            continue
        p = knots[a] + e["path"]
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        paths[a, b] = p, run
        near.setdefault(a, []).append((b, run[-1]))
        near.setdefault(b, []).append((a, run[-1]))
    far = dict.fromkeys(land, 0.0)
    todo = [(0.0, i) for i in land]
    while todo:
        l, a = heapq.heappop(todo)
        if l > far[a]:
            continue
        for b, w in near[a]:
            if l + w < far.get(b, 1e9):
                far[b] = l + w
                heapq.heappush(todo, (l + w, b))
    rows, top = [], max(far.values())
    say = lambda p, n: "%.3f %.3f %.3f %.3f %.3f %.3f" % (p[0], p[2], p[1], n[0], n[2], n[1])
    for i in land:
        p, n, *_ = d.on(knots[i], UP)
        rows.append("L " + say(p, n))
    points = 0
    for (a, b), (p, run) in sorted(paths.items()):
        if a not in far or b not in far:
            continue
        keep = sorted({*range(0, len(p), 2), len(p) - 1})
        rows.append("V %d" % len(keep))
        for i in keep:
            q, n, *_ = d.on(p[i], UP)
            rows.append(say(q, n) + " %.4f" % (min(far[a] + run[i], far[b] + run[-1] - run[i]) / top))
        points += len(keep)
    rel = "Assets/Resources/RoyalAlchemyLab/Models/Still/veins.txt"
    os.makedirs(os.path.dirname(os.path.join(root, rel)), exist_ok=True)
    with open(os.path.join(root, rel), "w", newline="\n") as f:
        f.write("\n".join(rows) + "\n")
    ru.ROOT = root
    ru.write(rel + ".meta", "fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % ru.guid(rel))
    print("AL_VEINS", len(land), "landings", len(paths), "cracks", points, "points, the longest way %.1f m" % top)
    for i in land:
        print("AL_LAND %.0f deg, r %.2f, height %.2f" % (bearing[i] % 360, math.hypot(*(d.on(knots[i], UP)[0][:2] - np.array((A.CX, A.CY)))), d.on(knots[i], UP)[0][2]))


main()
