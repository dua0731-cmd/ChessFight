"""The concept orders for the royal wardrobe, second round: four palace designs of the same hall, each painted twice (the hall, then its wardrobe wall).

    python3 orders.py <folder>     writes <folder>/prompts/<design>_<view>.txt and <folder>/jobs.json

The first round (2026-12-23, joke clothes and joke rooms) was a misreading and is dropped: this is the hall of a chess palace in which the clothes of the
king and the great people of his court are kept, and it has to look like exactly that.
Painted by ../../RookRampartModels/concept/paint.py (copy it into the folder as run.py), _hall first: the _wall pictures take them as a reference.
The folder also needs ref/:
  layout_hall.png   Docs/PawnRush/Checks/RoyalWardrobe_2026-12-15_lanes/46_hat_boxes_west.png
  layout_wall.png   Docs/PawnRush/Checks/RoyalWardrobe_2026-12-13_hall/23_west_wall_straight_on.png, cut to (130, 195, 1130, 862)
  finish.png        the picked picture of the rook rampart (its concept A, the wall close by)
  palace.jpg        Assets/Resources/Loading/CourseReveal/Late_MG_G_RoyalProcession.jpg
"""

import json
import os
import sys

HEAD = """Concept art for one level of a cheerful party game with a chess theme: THE ROYAL WARDROBE, the great hall of a chess palace in which the robes of state of the king, the queen and the high people of their court are kept. It has to look like the real thing: a grand, orderly, believable palace room, and a feast of beautiful clothes. The hall is so big that small characters run a race over its furniture.

Image 1 is the untextured blockout of the level. Keep its camera and its layout: everything in it stays where it is, as high and as wide as it is. Its shapes are only plain placeholders; their design is described below.
Image 2 is a finished picture of another place in the same game. Use it for the rendering style and nothing else: how soft, big, clean and rounded every form is, how plain the colours are.
Image 3 is a state room of the same palace as it is in the game. {palace}
{more}
Paint the finished level as ONE full-frame landscape picture, 3:2.
"""

SAME = "Image 4 is a finished picture of this same hall. The hall in the new picture has exactly that design: the same wardrobes, pillars, curtains, clothes, colours and surfaces.\n"
OTHER = "Use it for how marble, gold, velvet and the round chess emblems look in this palace; not for its layout or its colours."

PLACE = {
    "hall": """THE PLACE: the whole hall, very long and very high, seen along its length from the edge of a stone platform. The two long walls are built-in wardrobes, three storeys high: closed cupboards below, two storeys of open bays full of clothes above, with broad pillars between the bays. Over them runs a gallery with a balustrade; over that, round-headed windows and curtained niches with dressed tailor's dummies by turns; then the ceiling with a row of chandeliers. In front of the viewer four big round hat boxes on pillars stand in a line, like stepping stones, over a deep drop. They lead to a row of giant open jewel chests on high plinths, their big round lids thrown back to the left. A second row of giant jewel chests runs along the right; on the nearest stands a thick upright jewelled sceptre, and another lies across to the next chest. Far down on the floor lie a few giant velvet cushions. The small pink balls in the blockout are signal lamps: paint each one as one round glowing green glass lamp in a gold ring. Far at the back, high up, is the tall bright open door of the hall.
""",
    "wall": """THE PLACE: a piece of the hall's long wall, seen straight from the front, so that the clothes can be looked at. At the lower edge, the tops of the closed cupboards. Above them two storeys of open bays between broad pillars. In every bay clothes hang on hangers side by side, four in a row, as in the blockout; only the upper storey of the middle bay is a shelf with two hat stands, a pile of folded cloth and big round hat boxes. Over the bays runs a gallery with a balustrade; over it, two curtained round-headed niches, in each a headless tailor's dummy in a state gown, and between them a tall round-headed window.
Where the blockout has a pleated cape, hang one of the king's mantles or a bishop's cope; where it has a gown, one of the queen's gowns; where it has a coat with trousers, a knight's or a rook's dress uniform. On the two hat stands of the middle bay show the king's crown and the queen's coronet; between them, instead of the folded cloth, a bishop's mitre on a cushion.
""",
}

CLOTHES = """THE CLOTHES are the heart of the hall: big, simple, beautifully cut, hung in good order on broad hangers, kept by rank.
- The king's: long heavy mantles with a broad white ermine collar; coats with two rows of gold buttons; plain gold crowns with a small cross on top, each on a cushion.
- The queen's: wide bell-shaped ball gowns with puffed sleeves and a broad sash; coronets set with round pearls.
- The bishops': long straight copes with one broad gold band down the front; tall pointed mitres with a slit.
- The knights': short dress uniforms with gold epaulettes and a broad sash, hung on open hangers whose hook and empty collar are in plain sight, like every other piece of clothing here. Nothing is worn above a collar: no helmets, no armour, no heads.
- The rooks': square-cut coats whose collars are cut like battlements; round flat-topped hats like a tower's crown.
Boots and shoes stand in pairs below them, hat boxes and folded cloth lie on the shelves.

"""

LOOK = {
    "A": """THE DESIGN, "White Marble": the hall belongs to the palace's own suite of state rooms.
- Architecture: white marble. Between the bays stand big round half-columns with a plain gold foot and a plain gold capital; over every bay sits one round gold medallion with a chess piece in plain relief. The balustrade is white marble. The ceiling is a white barrel vault with broad plain ribs.
- Wardrobes: the open bays are lined with deep royal purple velvet; the cupboards below have smooth white doors, each with one broad gold frame and one round gold knob.
- Curtains of royal purple velvet, tied back with thick gold cord. The chandeliers are broad gold rings with a crown of white candle lamps.
- Floor: polished navy blue marble with a white border. The jewel chests are white with broad gold edges and lined with purple velvet; the hat boxes are white with a purple ribbon.
- The clothes: purple, white, navy blue and gold.
- Colours in all: white, royal purple, navy blue, gold.
""",
    "B": """THE DESIGN, "Mahogany and Crimson": the oldest and most stately room of the palace, the old kings' robing room.
- Architecture: everything built of polished red-brown mahogany. Between the bays stand thick square wooden pillars, each topped by one big plain gold crown. The balusters of the gallery are turned like chess pawns. The ceiling is dark wood in large deep square coffers with one gold rosette in each; the wall above the gallery is plain warm white plaster.
- Wardrobes: the open bays are lined with smooth ivory silk, so that every piece of clothing stands out; the cupboards below have broad raised panels and gold knobs.
- Heavy curtains of crimson velvet with a broad gold hem. The chandeliers are brass, with a few big simple arms.
- Floor: a chequer of cream and red-brown marble with one long crimson carpet. The jewel chests are mahogany with broad gold straps and lined with ivory silk; the hat boxes are crimson with a gold edge.
- The clothes: crimson, ivory, black and gold.
- Colours in all: mahogany, crimson, ivory, gold.
""",
    "C": """THE DESIGN, "Glass Vault": the lightest room of the palace, built like a royal winter garden.
- Architecture: slender white pillars that open at the top into round white arches; they carry one long barrel vault of clear glass between white ribs, with the blue sky and white clouds above it. The walls are a clear powder blue. The balustrade is white. Between the bays, on every pillar, one round silver medallion with a chess piece in plain relief.
- Wardrobes: tall white frames with rounded tops and slim silver edges, lined with powder blue silk; the cupboards below are powder blue with round silver knobs. In the niches of the gallery stand tall round-topped mirrors in silver frames behind the dressed dummies.
- Light white curtains with a broad blue hem. The chandeliers are silver rings with a few big clear glass drops.
- Floor: white marble with pale blue squares. The jewel chests are powder blue with broad silver bands and lined with white silk; the hat boxes are white with a blue ribbon.
- The clothes: royal blue, white, silver grey and a soft lemon yellow; the king's mantles are the strongest blue in the picture.
- Colours in all: white, powder blue, silver, royal blue.
""",
    "D": """THE DESIGN, "The White Court and the Black Court": two courts live in this palace, and the hall is shared between them like a chessboard. The long wall on the left keeps the clothes of the White court, the long wall on the right those of the Black court.
- Architecture: both walls have exactly the same design; the left one is ivory white, the right one is ebony black, both with slim gold lines. Between the bays stand tall round pillars turned like a chess queen: a foot of two rings, a smooth slender shaft, a collar, and a plain crown under the gallery; white on the left, black on the right. The ceiling is a plain ivory vault with one row of big gold bosses.
- Wardrobes: the open bays on both sides are lined with deep emerald green velvet; the cupboards below are plain ivory and plain ebony with round gold knobs.
- Curtains of emerald green velvet, tied back with gold cord. The chandeliers are broad gold rings with white candle lamps.
- Floor: one giant chessboard of cream and charcoal squares. The jewel chests of the left row are ivory with gold edges, those of the right row ebony with gold edges, all lined with cream velvet; the hat boxes are ivory with a black ribbon.
- The clothes of the White court: white, cream and gold; of the Black court: black, deep red and gold.
- Colours in all: ivory, ebony, emerald green, gold.
""",
}
ONLY_WHITE = "This piece of wall is on the left side: it belongs to the White court and is ivory white throughout, with white pillars and white, cream and gold clothes.\n"

TAIL = """
FINISH: stylized 3D as in a real-time party game: few, big, simple shapes with generously rounded, soft edges, sturdy proportions, smooth surfaces with a faint hand-painted mottling. Real materials, simply told: polished stone, polished wood, soft heavy velvet with a few big folds, dull gold.

ORNAMENT: rich but calm. As much gold, velvet and moulding as a palace room needs, in few, large, clear pieces, and always the same few pieces again. No fine carving, no scrollwork, no pattern on pattern, no heaps of small things. The tops of the hat boxes, the lids and the chest floors are plain and easy to read.

LIGHT AND COLOUR: a bright, clear morning. Daylight falls in from the left through the high windows; the whole hall is light, the shadows are soft and never dark. Neutral white balance: white is really white. No yellow, beige or orange cast over the picture, no glow, no haze, no light beams, no sparkles.

RULES
- Dignified and believable: nothing silly, no joke objects, nothing out of place.
- No characters, no people, no animals. The tailor's dummies have no heads. Far at the back of the hall two or three giant maids may stand as in the blockout: figures turned like chess pawns, with a plain ball head, two black oval eyes and a bell-shaped dress with a white apron.
- No text, no letters, no numbers, no logo, no frame.
- Not photorealistic, not gloomy, not like an advertisement for a mobile game.
- Do not copy the buildings of images 2 and 3.
"""

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for d, text in LOOK.items():
        for v, place in PLACE.items():
            head = HEAD.format(
                palace=OTHER if d != "A" else "This hall belongs to the same suite of rooms: the same white marble, gold, velvet and round chess emblems.",
                more=SAME if v == "wall" else "",
            )
            with open(os.path.join(folder, "prompts", f"{d}_{v}.txt"), "w", encoding="utf-8", newline="\n") as f:
                f.write(head + "\n" + place + (ONLY_WHITE if (d, v) == ("D", "wall") else "") + "\n" + CLOTHES + text + TAIL)
            refs = [f"ref/layout_{v}.png", "ref/finish.png", "ref/palace.jpg"] + ([f"out/{d}_hall.png"] if v == "wall" else [])
            jobs[f"{d}_{v}"] = {"prompt": f"prompts/{d}_{v}.txt", "refs": refs}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
