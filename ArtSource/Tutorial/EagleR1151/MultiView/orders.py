"""The orders for the eagle's missing views (dy, 12-24: the front picture is good, the one from above is not, draw the rest anew).
Each picture gets the original front view, one more reference and a rough 3D mock-up of the same eagle seen by that camera, so that the
views agree with one another. python orders.py writes order_<view>.txt and jobs.json; paint.py has Codex paint them."""

import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

EAGLE = """THE CHARACTER. Image 1 is the approved front view of one existing toy: a carved and painted wooden eagle. Draw the same eagle in the same pose at the same moment; only the camera has moved. Keep its design, colours and finish exactly: satin-varnished reddish walnut-brown wood with a fine grain on the body and the wings, pale cream wood on the head and on the tail, polished gold beak, feet, collar and medallion. Every feather is a broad, thick, rounded scallop carved in shallow relief and fused to the layer below it. Chunky, clean, friendly and proud, with crisp but soft-edged carving. No thin, loose, fluffy or spiky feathers anywhere.

THE POSE (fixed, the same in every view). The eagle stands on straight legs. Both wings are stretched straight out to its two sides in one flat upright plane, like the arms of a cross, with their broad feathered faces looking to the front and to the back. The head is upright and looks straight ahead. The tail is a fan of broad cream feathers that hangs down and back behind the legs. The left half is the mirror image of the right half.
"""

LAYOUT = """
THE LAYOUT. Image {guide} is a rough 3D mock-up of this same eagle, seen by exactly this camera. Trust it for where everything is: the outline, the heights, the sizes and the angle of the body, the wings, the legs and the tail. Do not copy its faults: the facets, the torn edges, the gaps, the dull surface, the yellow light. Shapes, feather rows, colours and finish come from Image 1{more}.
"""

RULES = """
RULES. One single picture with one single eagle. Pure white background (#FFFFFF), edge to edge. Soft, even studio light, the same as in Image 1. No shadow on the ground, no floor, no stand. No text, no letters, no numbers, no lines, no rulers, no arrows, no frame, no second view, no inset. Nothing cropped: the whole eagle is inside the picture with a little white space around it.
"""

VIEWS = {
    "back": dict(
        head="Draw the exact BACK VIEW of the carved wooden toy eagle of Image 1, for a 3D modeller's turnaround.\n\n",
        camera="""
THE CAMERA. Straight behind the eagle, at the height of its middle, level. An orthographic view without any perspective. The eagle has the same size as in Image 1, and its outline is the mirror image of its outline in Image 1: the same wing span, the same straight upper edge of the wings, the same finger-like wing tips, the same head width, the feet at the same height.

WHAT THIS VIEW SHOWS.
- The back of the cream head. No face at all: no eye, no brow, no beak is visible from here. The head is covered with broad cream scallop feathers in four rows that point straight down, each row lying over the next; the lowest row ends in rounded scallops just over the collar.
- The thin gold collar comes out from under the lowest cream feathers and runs round the back of the neck as a shallow curve. The medallion hangs on the chest and cannot be seen.
- The back: a smooth, broad, rounded brown mass with three rows of broad scallop feathers, as on the back in Image 2.
- The wings show their other side, laid out as in Image 2 but in the outline of Image 1: a long smooth shoulder part with a scalloped edge, below it one row of broad scallop feathers, below that the long flight feathers; the outer ones reach past the rest as thick rounded fingers.
- The tail is nearest to the camera: the whole fan of nine broad cream feathers comes out from under the last brown scallops, spreads downward and to both sides, covers the thighs, and ends in a rounded scalloped edge a little above the feet. It is as wide as the fan in Image 1.
- Under the tail: the two gold lower legs and the feet from behind, each with one short thick back toe that points at the camera and the ends of the three front toes on both sides of it.
""",
        refs=("ref_front.jpg", "ref_above.jpg", "guide_back.jpg"), more=" and Image 2 (the same eagle seen from above; use it only for the feather rows of the head, the back, the wings and the tail, not for its pose or outline)", shape="Landscape format, 3:2."),
    "left": dict(
        head="Draw the exact SIDE VIEW (left profile) of the carved wooden toy eagle of Image 1, for a 3D modeller's turnaround.\n\n",
        camera="""
THE CAMERA. Straight at the eagle's left side, at the height of its middle, level. An orthographic view without any perspective. The beak points to the LEFT edge of the picture, the tail to the right.

WHAT THIS VIEW SHOWS.
- The head in pure profile, upright, looking to the left: one eye, dark brown with one white glint and a gold rim, under a strong carved cream brow; the thick, hooked gold beak with a small round nostril and a mouth line that turns up at its corner into a small confident smile, exactly the expression of Image 1. Broad cream feathers sweep back and down from the brow in three or four rows and end in rounded scallops all round the neck.
- Right under the cream feathers the thin gold collar goes round the neck. The round gold medallion hangs from it and lies against the chest, seen edge-on.
- The body leans forward like a standing eagle's: a full, round chest at the left, and a back that runs down to the right in one smooth slope to the tail. Rows of broad brown scallop feathers on the chest, the flank and the back.
- The near wing is stretched straight out TOWARDS THE CAMERA, so it is seen end-on, from its tip: it is only a narrow upright shape in front of the shoulder, as tall as in Image 3, made of the thick rounded ends of the flight feathers stacked one below the other like the ends of fingers, with the smooth shoulder part on top. The wing is NOT folded against the body and it does NOT spread to the left or to the right. The far wing is hidden exactly behind it.
- The near leg: brown feathered trousers down to the ankle, then a thick gold lower leg with carved rings, three thick front toes pointing to the left and one back toe pointing to the right, short rounded gold claws. The far leg is hidden exactly behind the near one.
- The tail: a thick cream fan seen from its side, one solid slab of layered broad feathers that points down and to the right.
""",
        refs=("ref_front.jpg", "ref_above.jpg", "guide_left.jpg"), more=" and Image 2 (the same eagle seen from above; use it only for the feather rows, not for its pose or outline)", shape="Square format, 1:1. The eagle fills about nine tenths of the picture's height."),
    "q34": dict(
        head="Draw a THREE-QUARTER FRONT VIEW of the carved wooden toy eagle of Image 1, for a 3D modeller.\n\n",
        camera="""
THE CAMERA. In front of the eagle, about 35 degrees round to its left side and about 18 degrees above it, far away with a long lens, so that there is almost no perspective.

WHAT THIS VIEW SHOWS. The same eagle as in Image 1, turned: the face with the same proud, friendly expression, both eyes, the hooked beak and its small smile, the collar with the medallion on the chest, both wings stretched straight out to its two sides in one plane with three rows of feathers, the feathered trousers, both gold feet, and the cream tail fan behind the legs.
""",
        refs=("ref_front.jpg", "ref_above.jpg", "guide_q34.jpg"), more=" and Image 2 (the same eagle seen from above; use it only for the feather rows, not for its pose or outline)", shape="Landscape format, 3:2."),
}

# The second round: the same bird in two parts, each as large as its picture, so that the face and the feathers come out finer in 3D.
STYLE = """THE STYLE. Exactly the finish of the attached pictures: a carved and painted wooden toy, satin-varnished reddish walnut-brown wood with a fine grain on the brown parts, pale cream wood on the head and the tail, polished gold on the beak, the feet, the collar and the medallion. Every feather is a broad, thick, rounded scallop carved in shallow relief and fused to the layer below it. Chunky, clean, crisp but soft-edged. No thin, loose, fluffy or spiky feathers.
"""

NO_WINGS = """
WITHOUT WINGS. This toy has no wings at all, as if it had never had any. {where} the body simply goes on: one smooth, rounded, closed flank with the same rows of broad brown scallop feathers as on the chest and the back. No stump, no hole, no socket, no peg, no cut mark, no gap.
"""

KEEP = """
KEEP EVERYTHING ELSE exactly as it is in Image 1: the same outline, the same proportions, the same position of every part, the same size in the picture, the same straight-on camera without perspective. {what}
"""

ONE_WING = """THE PART. Only ONE WING of the eagle in Image 2, taken off the body, alone in the picture: the eagle's left wing, stretched out straight and flat. It is one thick carved slab with a gently rounded front and back: three layers, a long smooth shoulder part with a scalloped edge on top, one row of broad scallop feathers under it, and the long flight feathers under those; the outer five flight feathers reach past the rest as thick rounded fingers. Its root, where the body was, ends in a smooth, closed, rounded shoulder of the same brown wood, like the end of a thick rounded paddle: no hole, no peg, no cut surface.
"""

PARTS = {
    "body_front": dict(
        text="Repaint Image 1 as a clean, finished picture. Image 1 is the approved front view of a carved wooden toy eagle, enlarged, from which the two wings have been cut away roughly. Image 2 shows the same eagle turned, for the forms.\n\n"
        + STYLE + NO_WINGS.format(where="Where the wings were cut off, on both sides of the chest between the collar and the trousers,")
        + KEEP.format(what="Above all the FACE must stay the very same face: the same strong carved brows, the same dark brown eyes with one white glint and a gold rim, the same thick hooked gold beak with its two small nostrils and the mouth line that turns up at both corners into a small confident smile, the same cream feathers around it. The same gold collar and medallion, the same scallop rows on the chest, the same trousers, the same gold feet with three front toes each, the same cream tail fan behind the legs, as wide as it is there."),
        refs=("ref_body_front.jpg", "ref_q34.jpg"), shape="Square format, 1:1. The eagle fills about nine tenths of the picture's height."),
    "body_left": dict(
        text="Repaint Image 1 without its wing. Image 1 is the left side view of a carved wooden toy eagle; the wing is stretched towards the camera and is seen from its tip as a narrow upright stack of rounded blocks in front of the shoulder. Take this stack of blocks away completely. Image 2 shows the same eagle turned, for the forms.\n\n"
        + STYLE + NO_WINGS.format(where="Where the stack of blocks was,")
        + KEEP.format(what="The same head in profile with the same eye, brow and smiling hooked beak, the same cream feathers, the same gold collar, which now is seen whole from the chest to the nape, the medallion seen edge-on on the chest, the same sloping back, the same trousers, leg and foot, the same cream tail."),
        refs=("ref_left.jpg", "ref_q34.jpg"), shape="Square format, 1:1. The eagle fills about nine tenths of the picture's height."),
    "body_back": dict(
        text="Repaint Image 1 as a clean, finished picture. Image 1 is the back view of a carved wooden toy eagle, enlarged, from which the two wings have been cut away roughly. Image 2 is the left side view of the same eagle, for the forms (ignore the wing in it).\n\n"
        + STYLE + NO_WINGS.format(where="Where the wings were cut off, on both sides of the back between the collar and the tail,")
        + KEEP.format(what="The back of the cream head with its rows of scallops and no face at all, the gold collar, the scallop rows on the back, the whole cream tail fan in front of the legs, and under it the two gold feet from behind, each with one thick back toe that has a short pointed claw."),
        refs=("ref_body_back.jpg", "ref_left.jpg"), shape="Square format, 1:1. The eagle fills about nine tenths of the picture's height."),
    "wing_front": dict(
        text="Repaint Image 1 as a clean, finished picture: one wing of a carved wooden toy eagle seen straight from the FRONT.\n\n" + ONE_WING
        + "\nTHE CAMERA. Straight in front of the wing's broad face, level, without perspective. The rounded shoulder end is at the LEFT, the finger-like tips are at the RIGHT, the straight thick upper edge is at the top. Keep the outline, the proportions, the number, the place and the direction of all feathers exactly as in Image 1; only close and round off the cut end at the left.\n\n" + STYLE,
        refs=("ref_wing_front.jpg", "ref_q34.jpg"), shape="Landscape format, 3:2. The wing fills nine tenths of the picture's width."),
    "wing_back": dict(
        text="Repaint Image 1 as a clean, finished picture: one wing of a carved wooden toy eagle seen straight from BEHIND.\n\n" + ONE_WING
        + "\nTHE CAMERA. Straight behind the wing's broad face, level, without perspective. The rounded shoulder end is at the RIGHT, the finger-like tips are at the LEFT, the straight thick upper edge is at the top. Keep the outline, the proportions, the number, the place and the direction of all feathers exactly as in Image 1; only close and round off the cut end at the right.\n\n" + STYLE,
        refs=("ref_wing_back.jpg", "ref_q34.jpg"), shape="Landscape format, 3:2. The wing fills nine tenths of the picture's width."),
    "wing_tip": dict(
        text="Draw one wing of a carved wooden toy eagle seen END-ON, FROM ITS TIP, for a 3D modeller's turnaround.\n\n" + ONE_WING.replace("Image 2", "Image 3")
        + "\nTHE CAMERA. Image 1 is the same wing seen straight from the front; the camera now stands to the right of Image 1 and looks along the wing from its tip toward its shoulder, level, without perspective. The wing's front face is at the LEFT edge of what one sees, its back face at the RIGHT edge, its thick upper edge on top.\n\nWHAT THIS VIEW SHOWS. Only a narrow, upright shape, about five times as tall as it is thick: the rounded ends of the outer flight feathers, one below the other like the ends of flat boards standing on edge, the topmost feather highest, each a little further back than the one above it, and behind them, a little wider, the smooth rounded shoulder part. In Image 2 the same stack of feather ends can be seen in front of the eagle's shoulder; draw it alone, about a third thinner than it is there, and with rounded, not square, feather ends.\n\n" + STYLE,
        refs=("ref_wing_front.jpg", "ref_left.jpg", "ref_q34.jpg"), shape="Portrait format, 2:3. The wing fills about eight tenths of the picture's height."),
    # dy, 12-24: "근데 날개는 깃털 하나하나 해야 하는 거 아니야? 그래야 자연스러운 거 아니야?" The flight feathers are to move one by one, so
    # they are drawn (and come out in 3D) fanned apart; the rig closes them again to the approved wing.
    "wing_open": dict(
        text="Repaint Image 1 with its flight feathers FANNED OPEN. Image 1 is one wing of a carved wooden toy eagle seen straight from the front, its shoulder end at the left, its finger-like tips at the right. Image 2 shows the whole eagle it belongs to, for the forms and the finish.\n\n"
        "WHAT CHANGES. The long flight feathers of the lowest layer are spread like the fingers of an open hand, as an eagle spreads them when it soars. There are ten of them. Between each two neighbours there is now a clear, clean gap of pure white background, a narrow wedge that begins at the scalloped edge of the feather row above them and gets wider toward the tips. The gaps are widest between the outer six feathers and narrow, but still open and white, between the inner four. No flight feather touches or overlaps another one anywhere outside the row above it. The topmost feather goes on straight to the right in line with the upper edge of the wing; each next one points a little further down, the innermost one straight down.\n\n"
        "WHAT STAYS. The two upper layers exactly as in Image 1: the long smooth shoulder part with its scalloped lower edge and, under it, the one row of broad scallop feathers; both cover the roots of the flight feathers. Each flight feather keeps its length, its width and its form: one thick, solid, smooth board of wood with parallel sides, a rounded tip and one shallow line along its middle. The shoulder end at the left is a smooth, closed, rounded end of the same brown wood: no hole, no peg, no cut surface.\n\n"
        "THE CAMERA. As in Image 1: straight in front of the wing's broad face, level, without perspective.\n\n" + STYLE,
        refs=("ref_wing_front.jpg", "ref_q34.jpg"), shape="Landscape format, 3:2. The wing fills nine tenths of the picture's width."),
    # The second round of the spread wing: with the closed shoulder of the picked wing_front, and then the same wing from behind.
    "fan_front": dict(
        text="Repaint Image 1 with its flight feathers FANNED OPEN. Image 1 is one wing of a carved wooden toy eagle seen straight from the front, its rounded shoulder end at the left, its finger-like tips at the right. Image 2 shows the same wing with the feathers already spread: take the way they are spread from it, and nothing else.\n\n"
        "WHAT CHANGES. The long flight feathers of the lowest layer are spread like the fingers of an open hand. There are exactly ELEVEN of them. Between each two neighbours there is a clear, clean gap of pure white background, a narrow wedge that begins right at the scalloped edge of the feather row above them and gets wider toward the tips. EVERY gap is open all the way up to that scalloped edge, also the one between the two topmost feathers. No flight feather touches or overlaps another one. The topmost feather goes on straight to the right in line with the upper edge of the wing; each next one points a little further down, the innermost one straight down.\n\n"
        "WHAT STAYS. Everything above the flight feathers exactly as in Image 1: the ROUNDED, CLOSED, smooth shoulder end at the left (not cut off flat, no upright strip, no edge), the long smooth shoulder part with its scalloped lower edge and, under it, the one row of six broad scallop feathers, which covers the roots of all flight feathers. Each flight feather is one thick, solid, smooth board of wood with parallel sides and a rounded tip, of the same reddish brown and with the grain running along it.\n\n"
        "THE CAMERA. As in Image 1: straight in front of the wing's broad face, level, without perspective.\n\n" + STYLE,
        refs=("ref_closed_front.png", "ref_open_front.png"), shape="Landscape format, 3:2. The wing fills nine tenths of the picture's width."),
    "fan_back": dict(
        text="Draw the BACK of the wing in Image 1, for a 3D modeller's turnaround. Image 1 is one wing of a carved wooden toy eagle seen straight from the front, with its flight feathers spread like the fingers of an open hand. Image 2 is its exact outline seen from behind: Image 1 turned over like a page, left and right exchanged. Image 3 is the back of the same wing with its feathers closed, for the forms of the upper layers and the finish.\n\n"
        "THE PICTURE. The same wing seen straight from BEHIND. Its outline is exactly the outline of Image 2, feather for feather, gap for gap: the rounded shoulder end at the RIGHT, the topmost feather pointing to the LEFT, the innermost one straight down at the right. The number, the length, the width, the direction and the place of the flight feathers are exactly those of Image 2, with the same clean white gaps between them. The upper layers look as in Image 3: the long smooth shoulder part with its scalloped lower edge and under it one row of broad scallop feathers which covers the roots of the flight feathers.\n\n"
        "THE CAMERA. Straight behind the wing's broad face, level, without perspective.\n\n" + STYLE,
        refs=("ref_fan_front.png", "guide_fan_back.png", "ref_closed_back.png"), shape="Landscape format, 3:2. The wing fills nine tenths of the picture's width."),
}


def part(name):
    return PARTS[name]["text"] + RULES.replace("One single picture with one single eagle.", "One single picture with one single object.").replace("the whole eagle is inside", "the whole object is inside")


TAKES = {"back": 3, "left": 3, "q34": 2, "body_front": 3, "body_left": 2, "body_back": 2, "wing_front": 2, "wing_back": 2, "wing_tip": 2, "wing_open": 3, "fan_front": 3, "fan_back": 2}


def order(view):
    if view in PARTS:
        return part(view)
    d = VIEWS[view]
    return d["head"] + EAGLE + d["camera"] + LAYOUT.format(guide=len(d["refs"]), more=d["more"]) + RULES


if __name__ == "__main__":
    jobs = {}
    for view, n in TAKES.items():
        d = PARTS.get(view) or VIEWS[view]
        with open(os.path.join(HERE, f"order_{view}.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(order(view))
        for i in range(n):
            jobs[f"{view}_{'abc'[i]}"] = dict(prompt=f"order_{view}.txt", refs=list(d["refs"]), shape=d["shape"])
    with open(os.path.join(HERE, "jobs.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(jobs, f, indent=1)
    print(" ".join(jobs))
