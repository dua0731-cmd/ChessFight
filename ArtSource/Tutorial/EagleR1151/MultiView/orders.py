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

TAKES = {"back": 3, "left": 3, "q34": 2}


def order(view):
    d = VIEWS[view]
    return d["head"] + EAGLE + d["camera"] + LAYOUT.format(guide=len(d["refs"]), more=d["more"]) + RULES


if __name__ == "__main__":
    jobs = {}
    for view, n in TAKES.items():
        with open(os.path.join(HERE, f"order_{view}.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(order(view))
        for i in range(n):
            jobs[f"{view}_{'abc'[i]}"] = dict(prompt=f"order_{view}.txt", refs=list(VIEWS[view]["refs"]), shape=VIEWS[view]["shape"])
    with open(os.path.join(HERE, "jobs.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(jobs, f, indent=1)
    print(" ".join(jobs))
