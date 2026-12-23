"""The model-sheet orders for the first pieces of the chosen wardrobe (B, "Mahogany and Crimson"): one object a picture, on white, for the 3D generator.

    python pieces.py <folder>     writes <folder>/prompts/<piece>.txt and <folder>/jobs.json; ../../RookRampartModels/concept/paint.py hands them to Codex

The folder also needs ref/: hall.png and wall.png (the pictures the user chose from: B_hall, B_wall of orders.py) and finish.png (the same as in orders.py).
Every piece is ordered twice (_a, _b); the better one goes on. A trial of three pieces (the user, 2026-12-24: only a test first, made in 3D on the PC
itself): a tall piece of furniture, a robe on its stand, a small thing of gold and cloth. The picture decides most of a model, so: the whole object,
three-quarter view from slightly above, flat light, nothing thin, nothing loose, no pattern.
"""

import json
import os
import sys

HEAD = """A model sheet picture for a 3D modeller: ONE single object of a palace room in a cheerful party game, alone on a pure white background.

Images 1 and 2 are finished pictures of the room, the royal robing room of a chess palace. The object is a part of exactly this room: same design, same materials, same colours.
Image 3 is another place in the same game. Use it for the finish and nothing else: how soft, big, clean and rounded every form is.

"""

PIECE = {
    "wardrobe": (
        "Portrait format, 2:3.",
        """THE OBJECT: one single bay of the built-in wardrobe wall of image 2, taken out of the wall and standing alone like one tall cabinet, and completely EMPTY. It is ten metres wide, fifteen metres high and two metres deep, and everything on it is thick, heavy polished red-brown mahogany.
From the bottom up:
- one thick plain plinth;
- a closed cupboard, about a third of the whole height: four tall doors side by side, each one thick frame round one broad plain raised panel; four big round gold knobs, one on each door, the two knobs of a pair of doors next to each other;
- a thick board over the doors that stands out in front;
- a deep open storey, lined at the back and at the sides with smooth plain ivory; high up in it one straight thick gold rail from side to side;
- a thick shelf board;
- a second deep open storey, a little lower than the first, lined with the same smooth plain ivory, with nothing in it;
- a heavy top beam of two broad plain steps.
At the left and at the right end one thick square plain pillar frames the bay from the floor to the top beam and stands out in front of it. Round the top of each pillar sits one big plain gold crown with short thick blunt points, as in image 2.
Both open storeys are empty: no clothes, no hangers, no boxes, no cushions.
CAMERA: from the front, turned about twenty-five degrees to the side, and from slightly above, so that the front and the right side can be seen. A very long lens, almost no perspective: the uprights stay upright. The whole bay is in the picture with a margin of a tenth of the picture all round.
""",
        "The wood is one warm red-brown, about #853427, with a very faint broad grain; the lining ivory, about #E6D8C3; the gold plain and warm, about #D9A640.",
    ),
    "mantle": (
        "Portrait format, 2:3.",
        """THE OBJECT: the king's state mantle at the front left of image 1, on its stand, alone. It is four and a half metres high.
- The stand: one thick round flat black foot and one short thick black post.
- On it a straight black coat like a narrow bell, from the neck to just above the foot, with two rows of four big round gold buttons down the front and one broad gold hem. No sleeves, no arms, no legs.
- Over the coat, open at the front, the long heavy mantle of crimson velvet, down to just above the foot. It is one thick, smooth, solid bell-shaped mass with a few big soft upright folds; its two front edges stand well away from each other, so that the coat between them can be seen from top to bottom.
- A very broad round collar of white ermine lies over both shoulders. A broad white ermine border runs from the collar down both front edges and along the whole hem. The ermine is a few big, soft, smooth, rounded bulges, not single hairs, with a few big black drop-shaped marks at even distances.
- At the top a plain ivory neck cap with one small round knob. No head, no crown.
CAMERA: from the front, turned about twenty-five degrees to the side, and from slightly above. A very long lens, almost no perspective. The whole object is in the picture with a margin of a tenth of the picture all round.
""",
        "The velvet is one deep crimson, about #8C1730, matt and even; the ermine a warm white, about #F0E6D8; the coat near black, about #2B2930; the gold plain and warm, about #D9A640.",
    ),
    "crown": (
        "Square format, 1:1.",
        """THE OBJECT: the king's crown on its cushion, the one at the upper left of the middle bay of image 2, alone. Together they are one metre and a half high.
- One thick, plump, square cushion of crimson velvet with soft round corners and one short, thick, simple gold tassel at each of its four corners; it lies flat, and the crown has sunk into its middle a little.
- On it one plain gold crown, about two thirds as wide as the cushion: a broad smooth ring with one thick round edge along its foot, and on it eight short, thick, blunt points all round, every one with a small round ball on its tip. On the front point stands one thick, plain, upright gold cross. The crown is open at the top; its inside is plain gold as well.
CAMERA: from the front, turned about twenty-five degrees to the side, and from above by about twenty degrees, so that a little of the inside of the crown and the top of the cushion can be seen. A very long lens, almost no perspective. The whole object is in the picture with a margin of a tenth of the picture all round.
""",
        "The velvet is one deep crimson, about #8C1730, matt and even; the gold plain, warm and only a little shiny, about #D9A640. No jewels, no pearls.",
    ),
}

TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game: big clean shapes, softly rounded edges, smooth faces, clear joints between the parts. {stuff}

LIGHT: soft white light from everywhere, as under a bright overcast sky. No lamp, no sun and no cast shadows: every side is bright and shows its true colour, only the seams and the undersides are a little darker. No bright highlights on the gold.

RULES
- Nothing else in the picture: no floor, no wall, no room, no shadow on the ground, no other object, no person.
- No text, no numbers, no arrows, no frame, no second view of the object.
- No pores, no scratches, no carving, no pattern, no thin loose parts. Not photorealistic.
"""

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for name, (shape, text, stuff) in PIECE.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(HEAD + text + TAIL.format(stuff=stuff))
        for take in "ab":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}.txt", "refs": ["ref/hall.png", "ref/wall.png", "ref/finish.png"], "shape": shape}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
