"""Where every model stands, read off the grey box's own objects and meshes by their names. Frame: the pieces' (x east, y up, z toward the viewer who looks
north).

hall(grey)    the room itself: (model, position, yaw, flipped)
course(grey)  the way and its machines (course.ROWS): (model, the grey object it hangs on (None: the section), its place in there: turn (3, 3), position (3,)),
              and world(...) puts them where the grey box starts
hidden(grey)  the grey objects whose pictures the models replace
"""

import re

import numpy as np

FITS = {"9.314": "9314", "8.564": "8564", "7.5": "7500", "7.336": "7336", "7.125": "7125", "13.5": "13500", "0.75": "750", "1": "1000", "2.05": "2050"}
BAYS = {"7.814": "wide", "7.064": "corner", "6": "step", "5.625": "north"}


def pick(i, side, n):
    """a number below n that differs from the neighbours' and from the one across the hall"""
    return (i * 3 + side * 5 + i // 4) % n


def hall(grey):
    out, count = [], {}
    for o in grey.objects:
        if o["mesh"] < 0 or not o["path"].startswith("RW hall") or "maid" in o["name"]:
            continue
        name = grey.meshes[o["mesh"]][0]
        m = o["m"]
        at = np.array([m[0, 3], m[1, 3], -m[2, 3]])
        yaw = 180 - np.degrees(np.arctan2(m[0, 2], m[2, 2]))
        w = re.findall(r"[0-9.]+", name)
        kind = re.sub(r"[ 0-9.]+$", "", name).replace("RW hall ", "")
        side = 1 if at[0] > 0 else 0
        i = count[(kind, side)] = count.get((kind, side), -1) + 1
        chamber = at[2] < -120.5  # the wider room at the hall's end
        put = lambda model, at=at, yaw=yaw, flip=False: out.append((model, at, yaw, flip))  # noqa: E731, B023
        back = np.zeros(3)
        if kind in ("wardrobe bay", "pier"):
            a = np.radians(yaw)
            z = np.array([np.sin(a), 0, np.cos(a)])  # out of the wall
            if at[2] < -186:  # the north wall has the next section right behind it
                back = z * 0.85
        if kind == "wardrobe bay":
            shelves, chests = w[2] == "0", w[1] == "0.35"  # chests: beside the jewel chests the concept has alcoves instead of shelves
            narrow = "narrow_" if float(w[0]) < 6.5 else ""
            if shelves and chests:
                put("bay_wide_alcove", at + back)
                put("alcove_%d" % (1 + pick(i, side, 4)), at + back)
                continue
            put("bay_%s%s" % (BAYS[w[0]], "_hats" if shelves else ""), at + back)
            put("low_%s%d" % (narrow, 1 + pick(i, side, 2 if narrow else 6)), at + back)
            put(("hats_%s%d" if shelves else "high_%s%d") % (narrow, 1 + pick(i, side, 2 if narrow else 4)), at + back)
        elif kind == "panelled bay":
            put("closed_" + {"7.814": "wide", "5.836": "side", "6": "south"}[w[0]])
        elif kind == "pier":
            put("pier_" + w[0].replace("0.", "").strip("."), at + back)
        elif kind == "balcony":
            put(("balcony_" if w[1] == "1" else "ledge_") + FITS[w[0]])
        elif kind == "upper bay":
            f, k = FITS.get(w[0], w[0]), w[1]
            if k == "3":
                put("rose")
            elif k in "02":  # claret curtains: hat boxes behind them in the hall, clothes in the chamber
                put("curtain_%s_%d" % (f, 1 + (i + side) % 2 + 2 * chamber))
            else:
                put("window_" + f)
        elif kind == "entablature":
            put("cornice_750")
        elif kind == "ceiling bay":
            put("ceiling_%s_%s" % ("hall" if w[1] == "10.5" else "chamber", w[0].replace(".", "")))
        elif kind == "beam":
            put("beam_" + ("hall" if w[0] == "10.5" else "chamber"))
        elif kind == "cove":
            put("cove_" + "%d" % round(float(w[0]) * 1000))
        elif kind == "bull's eye":
            put("eye")
        elif kind in ("runner", "cube", "gate crown"):  # the concept has no carpet; the two floors are the model `floor`; the gate's frame brings its own crown
            continue
        elif kind == "portal":
            put("portal")
            put("under_gate", np.array([0, 0, at[2]]))
        else:  # strip, pilaster, rib, chandelier, chamber arch, entry head, gate crown, floor thing
            put(kind.replace(" ", "_") + ("_" + w[0] if kind == "floor thing" else ""))
    return out + [(n, np.zeros(3), 0.0, False) for n in ("floor", "skin", "roof")]


F = np.diag([1.0, 1, -1])


def anchors(grey):
    """{path or path#n: object}: n counts the objects of one path from 0"""
    count, out = {}, {}
    for o in grey.objects:
        i = count[o["path"]] = count.get(o["path"], -1) + 1
        out["%s#%d" % (o["path"], i)] = o
        out.setdefault(o["path"], o)
    return out


def turned(yaw, flip):
    a = np.radians(yaw)
    m = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    return m @ np.diag([-1.0, 1, 1]) if flip else m


def course(grey):
    import course as C

    there = anchors(grey)
    return [(r.model, there[r.anchor] if r.anchor else None, turned(r.yaw, r.flip), np.array(r.at, float)) for r in C.ROWS]


def world(o, turn, at):
    """(3 x 3, position) in the section, in the pieces' frame"""
    if o is None:
        return turn, at
    a, t = F @ o["m"][:, :3] @ F, F @ o["m"][:, 3]
    return a @ turn, a @ at + t


SHELL = "RW wall [A-Z-]+( step| chamber)?|RW entrance lintel|RW gate lintel|RW roof( chamber)?"  # behind the wardrobes; the hall's `skin` is instead of it


def hidden(grey, has=lambda model: True):
    """the paths' numbers in grey.objects of what the models replace; has(model): whether there is one"""
    import course as C

    want = re.compile("(?:%s)( \\d+)?" % "|".join("(?:%s)" % h for h in [SHELL] + [h for r in C.ROWS if has(r.model) for h in r.hides]))
    out = set()
    for i, o in enumerate(grey.objects):
        mine = o["path"].startswith("RW hall") and "maid" not in o["name"]  # the hall's own pieces are all replaced but for its maids
        if o["mesh"] >= 0 and (mine or want.fullmatch(o["name"])):
            out.add(i)
    return out
