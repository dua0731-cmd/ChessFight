"""The concept orders for the royal wardrobe: four looks of the hall, each painted twice (the chest lanes, then the robe chamber).

    python3 orders.py <folder>     writes <folder>/prompts/<look>_<view>.txt and <folder>/jobs.json

Painted by ../../RookRampartModels/concept/paint.py (copy it into the folder as run.py), _lanes first: the _chamber pictures take them as a reference.
The folder also needs ref/: ref1_layout_lanes.png (Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/46_hat_boxes_west.png), ref1_layout_chamber.png
(.../RoyalWardrobe_2026-12-14_maids/37_chamber_from_its_corner.png), ref2_finish.png and ref3_world.png (the rampart's).
"""

import json
import os
import sys

HEAD = """Concept art for one level of a cheerful, silly party game with a chess theme: the king's dressing hall, so big that a race is run over his furniture.

Image 1 is the untextured blockout of the level. Keep its camera and its layout: everything in it stays where it is, as high and as wide as it is. Its shapes are only plain placeholders; their design is described below. The small pink balls in it are signal lamps: paint each one as one round glowing green glass lamp.
Image 2 shows samples of the game's own surfaces: use it for how soft, big and rounded everything is, and nothing else.
Image 3 is a corner of another place in the same game. Use it for the rendering style, the painted wood and the daylight, and nothing else.
{more}
Paint the finished level as ONE full-frame landscape picture, 3:2.
"""

SAME = "Image 4 is a finished picture of another part of this same hall. The hall in the new picture has exactly that design: the same walls, wardrobes, colours and surfaces.\n"

PLACE = {
    "lanes": """THE PLACE: a very long, very high indoor hall, seen along its length from the edge of a stone platform. The two long walls are wardrobes three storeys high: closed cupboards below, two storeys of open bays with hanging clothes above. Over them runs a gallery with a railing, and over that a row of round-headed windows and curtained niches; the ceiling is plain, with rounded edges and a row of hanging lamps. In front of the viewer four round hat boxes on pillars stand in a line, like stepping stones, over a deep drop. They lead to a row of giant open jewellery chests on high plinths, their big round lids thrown back to the left. A second row of giant chests runs along the right, with a thick upright jewelled sceptre standing on the nearest one and another lying across to the next. Far down on the floor lie a few giant cushions. Far at the back, high up, is the bright open door where the race ends.
""",
    "chamber": """THE PLACE: the widest part of the same hall, seen from high up in one corner. In the middle stands a giant ironing board on crossed wooden legs; a gown is spread flat over it and lies in level pleats like low steps, and three giant flat irons slide over it. In front of it at the right a thick pole carries a big tilted ring, from which royal robes hang on hangers; a second pole with such a ring stands behind the board. Three giant maid dolls stand on tables round the board, taller than the wardrobes: each has a round ball head with two plain black oval eyes, a round collar and a bell-shaped dress, like a chess pawn, and holds a perfume bottle in both hands. The bundles of thin rods in the blockout are the perfume: paint each one as a soft puff of scent. At the lower edge of the blockout is the top of another doll's head; leave it out and show the floor. The hall's walls are wardrobes with a gallery, a railing and round-headed windows and niches above. At the back, high up, is the bright open door where the race ends.
""",
}

LOOK = {
    "A": """THE LOOK, "Grave Hall, Silly Clothes": the most dignified room of the palace, and everything the king keeps in it is ridiculous.
- The room itself is plain, calm and noble: tall wardrobes of smooth dark walnut with a few broad panels, plain cream walls above, bottle-green curtains, a plain railing, simple round white glass lamps.
- The king's clothes hang in it in neat rows, like uniforms: long white underpants with big red hearts, thick striped stockings, a yellow bathrobe with huge spots, a nightcap with a pompom, rabbit slippers in pairs on their own green velvet cushions. Under every piece is a small plain brass plate.
- The open chests are walnut too, lined with green velvet. The hat boxes are cream with one green ribbon. The maid dolls are in strict black dresses with white aprons and white caps, and look very serious.
- The gown on the ironing board is one giant pair of white underpants with red hearts.
- Colours: dark walnut, cream and bottle green for the room; red, yellow and sky blue only on the clothes.
""",
    "B": """THE LOOK, "Piled Wardrobes": the king has never thrown a wardrobe away.
- The two long walls are nothing but old wardrobes, cupboards, chests of drawers and trunks, all different, stacked straight on and beside each other up to the gallery like building blocks: fat ones, narrow ones, tall ones, round-topped ones. Each is one simple smooth shape in its own flat painted colour: mustard, teal, brick red, cream, sky blue, moss green. Stubby feet, big round knobs.
- They are much too full. Doors bulge and are held shut by one belt or one rope; out of a crack hangs a sleeve, a trouser leg or a long scarf.
- Above the pile everything is calm: plain warm white walls, plain round-headed windows, a plain wooden railing.
- The open chests, the hat boxes and the ironing board are painted furniture of the same kind, each in one colour. The hanging lamps are round paper lamps in cream. The maid dolls wear plain aprons over dresses in the same colours.
- Colours: many cheerful colours, but each piece only one, and never two alike side by side.
""",
    "C": """THE LOOK, "Sewn Room": the whole hall looks as if the king's tailor had sewn it.
- The walls and the fronts of the wardrobes are padded cloth panels in cream linen and denim blue, each with one big covered button in its middle; thick tomato-red thread runs in long even stitches along every seam.
- The pillars between the bays are giant wooden thread spools wound with mustard-yellow thread. The gallery's railing is a row of giant dressmaker's pins with round red heads. A yellow tape measure without any figures runs along the walls as a border.
- The ceiling is one big sheet of cream cloth, stretched like a tent and hemmed with red stitches. The hanging lamps are big thimbles.
- The open chests are padded sewing boxes, the hat boxes are covered buttons on spools, the cushions on the floor are pincushions like fat tomatoes. The maid dolls are rag dolls with button eyes and patchwork aprons.
- Colours: cream linen, denim blue, mustard yellow and tomato red.
""",
    "D": """THE LOOK, "Palace in Pyjamas": it is early morning, the king is not dressed yet, and his whole dressing hall still wears its nightclothes.
- Every wardrobe wears pyjamas: broad stripes in sky blue and cream, a soft turned-down collar along its top and one row of big round butter-yellow buttons down its middle. Its open bays hold striped nightshirts, folded blankets and plump pillows.
- On the top of every pillar sits a floppy striped nightcap with a fat yellow pompom. The hanging lamps wear nightcaps as lampshades. The curtains are thick quilts, tied back with dressing-gown cords.
- The walls above are plain cream, the railing and the floor are plain warm light wood.
- The open chests are lined with white fluffy blankets, the hat boxes are round pillows with a button in the middle, the irons are plain and round. The maid dolls wear long nightshirts and nightcaps and have half-closed sleepy eyes.
- Colours: sky blue, cream, butter yellow and light wood.
""",
}

TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game: few, big, simple shapes with generously rounded, soft edges, smooth surfaces with a faint hand-painted mottling, sturdy and slightly naive proportions. Everything that is stood on, the box lids, the chest floors and the board, is plain and easy to read.

LIGHT: a bright, cheerful morning. Daylight falls in through the high windows from the left; the whole hall is light and clear, the shadows are soft and never dark.

RULES
- No characters, no people, no animals, no chess pieces standing about. The giant maid dolls named above are the only figures.
- No text, no letters, no numbers, no logo, no frame.
- Not photorealistic, not gloomy, not candle-lit. No fog, no light beams, no sparkles.
- No gold trim, no carved ornament, no crystal, no marble pattern, no statues, no pictures on the walls, no heaps of small things. Nothing that is not named above. If in doubt, leave it out.
- Do not copy the houses or walls of images 2 and 3.
"""

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for d, text in LOOK.items():
        for v, place in PLACE.items():
            with open(os.path.join(folder, "prompts", f"{d}_{v}.txt"), "w", encoding="utf-8", newline="\n") as f:
                f.write(HEAD.format(more=SAME if v == "chamber" else "") + "\n" + place + "\n" + text + TAIL)
            jobs[f"{d}_{v}"] = {
                "prompt": f"prompts/{d}_{v}.txt",
                "refs": [f"ref/ref1_layout_{v}.png", "ref/ref2_finish.png", "ref/ref3_world.png"] + ([f"out/{d}_lanes.png"] if v == "chamber" else []),
            }
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
