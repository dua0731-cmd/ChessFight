"""The model-sheet orders for the pieces of the chosen castle (A, "Rook Set"): one object a picture, on white, for Tripo to turn into 3D.

    python3 pieces.py <folder>     writes <folder>/prompts/<piece>.txt and <folder>/jobs.json; paint.py hands them to Codex

LAND, the cliffs and bushes round the castle, are for the PC's own 3D kit (make3d.py), not for Tripo.
The folder also needs ref/: castle_near.png and castle_far.png (the pictures dy chose from: A_wall, A_over_1) and finish.png (ref2_finish.png of orders.py).
Every piece is ordered twice (_a, _b); the better one goes on.
"""

import json
import os
import sys

HEAD = """A model sheet picture for a 3D modeller: ONE single object of a castle in a cheerful party game, alone on a pure white background.

Images 1 and 2 are finished pictures of the castle. The object is a part of exactly this castle: same design, same stone, same proportions.
Image 3 shows samples of the game's stone. Use it for the finish of the stone and nothing else.

"""

PIECE = {
    "tower": (
        "Square format, 1:1.",
        """THE OBJECT: one round tower, the one at the left edge of image 1 and at the front left of image 2. It is one giant chess rook, complete from its lowest foot ring to its tops.
From the bottom up:
- a foot of two fat round rings lying on each other, the lower one the widest part of the tower;
- a straight round body of exactly four level courses of very big smooth blocks. All four courses are equally high, each has nine or ten blocks round the tower, and the upright joints of one course stand over the middle of the blocks below;
- one fat round collar ring that stands out from the body all round;
- on the collar a low round parapet and six thick merlons, evenly spaced, with wide gaps between them; behind them a flat round floor of a few big slabs.
Proportions: the whole tower is one and a quarter times as high as its lowest ring is wide. It stands perfectly upright, and every ring and every course runs perfectly level round it.
CAMERA: from slightly above, so that the top of the floor behind the merlons can just be seen. A very long lens, almost no perspective. The whole tower is in the picture with a small margin all round.
""",
    ),
    "wall": (
        "Landscape format, 3:2.",
        """THE OBJECT: one slice of the long outer wall of image 1, taken out of the endless wall like one slice of a loaf, without ladders. It is twelve metres long, eight and a half metres high and one and a half metres thick, and it is perfectly straight and perfectly flat.
From the bottom up:
- one fat half-round roll along the foot, made of long rounded stones, standing out from the wall;
- exactly four level courses of very big smooth blocks. All four courses are equally high, about one and a quarter metres; the blocks are different in length, from one and a half to three metres, and the upright joints of one course stand over the middle of the blocks below;
- one fat half-round collar roll of long rounded stones, standing out from the wall as far as the foot;
- on the collar exactly three thick merlons, each one big smooth block, two metres and a half long, with gaps of one and a half metres between them and half a gap at both ends.
Every course and both rolls begin and end with a whole rounded stone, so that the two ends of the slice are upright and flush.
CAMERA: straight at the long front of the slice, turned only a little to the side and slightly above, so that the thin right end and the tops can just be seen. A very long lens, almost no perspective: the courses run almost level through the picture. The whole slice is in the picture with a small margin all round.
""",
    ),
    "gate": (
        "Landscape format, 3:2.",
        """THE OBJECT: the square gate block at the right of image 1 and at the front right of image 2, alone. It is a solid block of a building, fifteen metres wide, eight and a half metres high and twelve metres deep, with straight upright walls and square corners.
From the bottom up:
- two fat half-round rolls lying on each other along its foot, round all its sides, open only at the gateway;
- level courses of very big smooth blocks, each course about one and a quarter metres high; the corners are made of whole big blocks;
- in the middle of the front one wide round-headed gateway, seven metres wide and six metres high, framed by nine fat wedge-shaped stones; in it, half a metre back, a closed portcullis of thick dark iron bars with a plain dark wall behind it;
- one fat half-round collar roll along the top edge, round all its sides;
- a flat roof of big smooth stone slabs, level with the top of the collar. No merlons, nothing stands on the roof.
CAMERA: three quarters from the front left and from slightly above, so that the front, the left side and the roof can be seen. A very long lens, almost no perspective. The whole block is in the picture with a small margin all round.
""",
    ),
    "ladder": (
        "Square format, 1:1.",
        """THE OBJECT: one of the wooden siege ladders of image 1, alone. Two straight, thick, round wooden poles with blunt rounded ends, side by side and parallel, and exactly eleven thick round rungs between them, evenly spaced, the ends of every rung let into the poles. It is six and a half metres long and three quarters of a metre wide, chunky and strong. Warm brown wood with a broad soft grain, no metal, no rope.
CAMERA: the ladder stands upright. Seen from the front, turned a little to the side and slightly from above, so that the thickness of the poles can be seen. A very long lens, almost no perspective. The whole ladder is in the picture with a small margin above and below.
""",
    ),
}

TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game. {stuff}

LIGHT: soft white light from everywhere, as under a bright overcast sky. No sun and no cast shadows: every side is bright and shows its true colour, only the seams and the undersides are a little darker.

RULES
- Nothing else in the picture: no ground, no grass, no earth, no sky, no shadow on the ground, no other tower, wall, flag, ladder or person.
- No text, no numbers, no arrows, no frame, no second view of the object.
- No small bricks, no cracks, no stains, no moss, no grit. Not photorealistic.
"""
LAND_TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game. {stuff}

LIGHT: soft white light from everywhere, as under a bright overcast sky. No sun and no cast shadows: every side is bright and shows its true colour, only the grooves and the undersides are a little darker.

RULES
- Nothing else in the picture: no ground, no grass, no water, no sky, no shadow on the ground, no castle, no other rock, bush, tree or person.
- No text, no numbers, no arrows, no frame, no second view of the object.
- No stains, no moss, no grit. Not photorealistic.
"""
STONE = "The stone is a few very big blocks with generously rounded, soft edges and shallow seams that are really cut into it, and smooth faces with a faint hand-painted mottling. One warm sandstone colour on the whole object, about #EBCB9B."
WOOD = "Soft rounded edges, smooth faces, one warm brown, about #A5672F."

# Second round: the first pictures with one thing changed. name: (order, the picture it starts from, the picture that shows the thing, shape)
FIX = {
    "wall": (
        """Image 1 is a finished model sheet picture of a piece of castle wall. Make exactly this picture again: the same camera, the same size in the frame, the same foot roll, the same collar roll, the same three merlons, the same white background. Change only the blocks.

THE BLOCKS: today there are only three or four long blocks in a course. They are too long. Make SIX blocks in every one of the four courses, so that a block is only about TWICE as long as it is high. The blocks are not all alike: the shortest is one and a half times, the longest two and a half times as long as it is high. The upright joints of one course stand over the middle of the blocks below. The first and the last block of every course are whole blocks as well, no thin slivers at the ends.
THE ROLLS: five long rounded stones in each roll, no thin slivers at the ends.

Image 2 shows the whole castle: its wall has blocks of the right length. Image 3 is a tower of the same castle: take the colour of the stone from it, exactly.

The four courses stay equally high and perfectly level, the front stays perfectly flat. Soft light from everywhere, no cast shadows. No text, nothing else in the picture.
""",
        "out/wall_b.png",
        "ref/castle_near.png",
        "Landscape format, 3:2.",
    ),
    "gate": (
        """Image 1 is a finished model sheet picture of the square gate block of a castle. Make exactly this picture again: the same camera, the same arch and portcullis in the same size, the same two foot rolls, the same collar and flat roof, the same height, the same depth, the same white background. Change only this:

The front is a little too narrow. Make the walls to the left and to the right of the arch each about one and a half metres wider, by one more big block in every course, so that the front of the building is nearly TWICE as wide as it is high. The arch stays in the middle. Move the camera back a little so that the whole block still fits in the picture.

Image 2 shows the whole castle with this gate. Image 3 is a tower of the same castle: take the colour of the stone from it, exactly.

Soft light from everywhere, no cast shadows. No merlons, no text, nothing else in the picture.
""",
        "out/gate_a.png",
        "ref/castle_near.png",
        "Landscape format, 3:2.",
    ),
}

# The rest of the map's things (12-24, dy: "괜찮아", run on to the end): wood, a roof, the knight on the crane. name: (shape, text, finish)
DEVICES = {
    "siege": (
        "Portrait format, 2:3.",
        """THE OBJECT: one wooden siege tower, the one behind the outer wall in image 2, alone and WITHOUT its wheels. It is a tall, narrow, square wooden box on four short legs, six metres wide, six metres deep and seventeen metres high, with perfectly upright walls and square corners.
From the bottom up:
- four thick upright corner beams that run from the ground to the top; under the walls they stand free for one metre and a half, with nothing but open space between them: no wheels, no axles;
- on the front, the left and the right side: closed walls of broad upright planks between the four thick corner beams, with four thick level beams across them, one at every floor, evenly spaced, and one big diagonal cross of beams in the lowest field; a few big round iron nail heads where the beams meet;
- on top a flat, slightly overhanging wooden roof of broad planks. Nothing stands on it.
The walls are plain and closed, without windows, doors or bridge.
CAMERA: three quarters from the front left and from slightly above, so that the front, the left side and the roof can be seen. A very long lens, almost no perspective. The whole tower is in the picture with a small margin all round.
""",
        "WOOD",
    ),
    "knight": (
        "Square format, 1:1.",
        """THE OBJECT: one giant wooden chess knight, carved from one big block of warm brown wood, complete with its round foot: the head and the strong curved neck of a friendly horse on a round chess foot with two fat rings. It is six metres high. It looks straight to the LEFT.
- a broad, flat, thick mane of five big rounded steps runs down the back of the neck from between the ears to the foot; it is painted in a lighter honey colour;
- two short thick upright ears, a big blunt muzzle, a simple closed eye like a carved half moon;
- one broad iron band with a thick iron ring round the upper neck, by which a crane carries it.
CAMERA: straight from the side, turned only a little, and from slightly above. A very long lens, almost no perspective. The whole knight is in the picture with a small margin all round.
""",
        "WOOD",
    ),
    "wheel": (
        "Square format, 1:1.",
        """THE OBJECT: one big wooden treadwheel of the crane, alone, a wheel in which a man could walk: two round wooden rims side by side, each made of fat curved beams, joined all round by broad flat treads, with eight thick spokes on each side that meet in a thick round hub. It is four metres high and one metre wide, chunky and strong, and stands perfectly upright. A few big round iron nail heads.
CAMERA: straight at the round side of the wheel, turned a little so that the treads can just be seen. A very long lens, almost no perspective. The whole wheel is in the picture with a small margin all round.
""",
        "WOOD",
    ),
    "planks": (
        "Landscape format, 3:2.",
        """THE OBJECT: one square wooden trapdoor, three metres long and three metres wide and a hand thick, lying flat: six broad thick planks side by side with generously rounded edges, and across them two broad dark iron straps with big round nail heads. Plain, without ring, handle or hole.
CAMERA: three quarters from above, so that the whole upper side and two edges can be seen. A very long lens, almost no perspective. The whole trapdoor is in the picture with a small margin all round.
""",
        "WOOD",
    ),
    "roof": (
        "Square format, 1:1.",
        """THE OBJECT: one of the two pointed blue tower roofs of image 2, alone, taken off its tower: a round cone, twelve and a half metres wide at the eaves and seven metres high, covered with seven rows of big rounded overlapping roof tiles in royal blue, about #2F55C8; the lowest row overhangs a little and has one fat round wooden ring under it. At the tip a short wooden post with a golden ball. No flag.
CAMERA: from the side and slightly from above. A very long lens, almost no perspective. The whole roof is in the picture with a small margin all round.
""",
        "The tiles are a few big, thick, soft-edged pieces with smooth faces and a faint hand-painted mottling.",
    ),
}

# The land round the castle (12-25): what the higher walls look out on. For the PC's own 3D kit (Tools/local-3d-kit), no credits. name: (shape, text)
LAND_HEAD = """A model sheet picture for a 3D modeller: ONE single piece of the landscape of a cheerful party game, alone on a pure white background.

Image 1 is a finished picture of the place, a castle on a rock between two gorges. The object is a part of exactly this landscape: same design, same colours, same soft hand-painted finish.

"""
CLIFF = """THE OBJECT: one slice of the rock cliff at the left edge of image 1, between the lawn and the river, taken out of the endless cliff like one slice of a loaf. It is thirty metres long, twenty metres high and seven metres thick, a heavy, massive block.
{}
- between the columns deep, soft, upright grooves; every column is one simple chunky block with a few big flat faces;
- all the columns end in ONE level flat top at the same height, bare rock without any grass;
- the foot is cut off straight and level, the two ends are cut off straight and upright, the back is one plain flat face.
CAMERA: three quarters from the front left and from slightly above, so that the long front, the thin left end and the flat top can be seen. A very long lens, almost no perspective. The whole slice is in the picture with a small margin all round.
"""
BUSH = """THE OBJECT: {} They are the bushes on the hills of image 1.
Every bush is one solid, dense, smooth mass of foliage, a big soft ball that is a little flat at its foot, with a surface of broad, soft, rounded lumps. No single leaves, no twigs, no trunk, no gaps to look through, no flowers.
CAMERA: from the side and from slightly above. A very long lens, almost no perspective. The whole group is in the picture with a small margin all round.
"""
ROCK = "The rock is a few very big planes with softly rounded edges and smooth faces with a faint hand-painted mottling, one warm taupe brown on the whole object, about #94735C. No layers, no cracks, no small stones."
LEAVES = "One fresh deep green on the whole object, about #4F8F3A, a little lighter on the upper sides."
LAND = {
    "cliff1": (
        "Landscape format, 3:2.",
        CLIFF.format(
            """- a row of exactly seven big upright columns of rock stands shoulder to shoulder, of clearly different widths, the narrowest three and the widest six metres wide; some stand a metre further forward than their neighbours; they lean back a little towards the top;
- in front of the foot of the third and the fourth column two lower, shorter blocks lean against them, the taller one half as high as the cliff;"""
        ),
        ROCK,
    ),
    "cliff2": (
        "Landscape format, 3:2.",
        CLIFF.format(
            """- a row of exactly five very broad upright columns of rock stands shoulder to shoulder, five to eight metres wide; the second and the fifth stand two metres further forward than the others; they lean back a little towards the top;
- in front of the foot of the fourth column one single big sloping block leans against it, a third as high as the cliff;"""
        ),
        ROCK,
    ),
    "cliff3": (
        "Landscape format, 3:2.",
        CLIFF.format(
            """- a row of exactly eight upright columns of rock stands shoulder to shoulder, of clearly different widths, three to five metres wide, stepping forward and back; they lean back a little towards the top;
- at two thirds of the height the third, the sixth and the seventh column have a broad ledge: below it they stand a metre and a half further forward;"""
        ),
        ROCK,
    ),
    "bush1": (
        "Landscape format, 3:2.",
        BUSH.format("one long group of five round bushes grown together, nine metres long, four metres deep and four and a half metres high: the highest a little left of the middle, the others lower and lower towards both ends."),
        LEAVES,
    ),
    "bush2": (
        "Square format, 1:1.",
        BUSH.format("one big round bush, five metres wide and four metres high, with two small ones, two metres high, grown to its left and in front of its right side."),
        LEAVES,
    ),
}

GROUND_HEAD = """A seamless, tileable square ground texture for a cheerful party game, seen exactly straight from above and filling the whole picture edge to edge.

Image 1 is a finished picture of the place it belongs to: take the ground from there, its colour and its calm. Image 2 shows samples of the game's own surfaces, only for the finish.

"""
GROUND = {
    "grass": """THE GROUND: the short, thick, healthy lawn of image 1, about three metres across. Soft little tufts of broad, blunt blades lying in all directions, hand-painted, with slow, faint changes between a fresh yellow-green and a slightly deeper green. Average colour about #7DB52E. No flowers, no clover, no stones, no bare spots, no path.
""",
    "earth": """THE GROUND: the smooth trodden earth of the bank under the ladders in image 1, about three metres across. Warm orange brown, average colour about #C98A4F, firm and dry, with a few very soft broad dents and here and there one small flat pebble pressed into it. No cracks, no gravel, no grass, no leaves, no footprints.
""",
    "slabs": """THE GROUND: the walk on top of the castle's walls, about four metres across. Big smooth stone slabs, about one metre each and all a little different in size, laid tight in straight courses, with generously rounded edges and shallow narrow seams. The same warm sandstone as the walls of image 1, average colour about #E3C493, smooth, with a faint hand-painted mottling. No cracks, no moss, no small stones, no pattern.
""",
    # The walls' tops (12-25, dy: rammed stone, not a pattern of bricks): two kinds, the better one goes on; several takes, because paving.py joins them
    "packed": """THE GROUND: the walk on top of the castle's walls, about four metres across. It is not laid of cut slabs: it is rubble stone packed tight into pale lime mortar, rammed level and trodden smooth by two hundred years of feet. Broad, flat-topped, irregular stones of clearly different sizes, from twenty to seventy centimetres, with small chips wedged between them; the mortar shows only as narrow seams, flush with the stones. Every outline is different, with blunt, worn corners; nothing is rectangular and nothing lies in rows. Stones and mortar are the same warm sandstone as the walls of image 1, average colour about #E3C493, and nearly equally light: the seams are only a little darker and the stones differ only faintly from one another. Smooth faces with a faint hand-painted mottling. No bricks, no courses, no grid, no round cobbles, no pebbles, no honeycomb, no black gaps, no cracks, no moss, no grass.
""",
    "rammed": """THE GROUND: the walk on top of the castle's walls, about four metres across: a floor of broken stone and lime mortar, rammed hard and level and trodden smooth by two hundred years of feet. Most of it is one calm, firm, pale surface. In it show the worn flat tops of irregular stones of clearly different sizes, from a hand to half a metre, singly and in loose groups, level with the mortar, only a little lighter or darker than it, with soft, half-buried edges. The same warm sandstone as the walls of image 1, average colour about #E3C493, with a faint hand-painted mottling. No bricks, no courses, no grid, no round cobbles, no spots, no holes, no cracks, no moss, no grass.
""",
}
GROUND_TAIL = """
LIGHT: perfectly even soft light, no shadows, no highlights, no darker or lighter corner: the left edge fits onto the right edge and the top onto the bottom without a visible seam.
Stylized, soft and hand-painted, as in a real-time party game. Not photorealistic. No objects, no text, no frame.
"""

# Real stone (12-25, dy after the first pictures of the new floor: "지금 돌 재질이 너무 스타일라이즈야. 기존의 도개교나 마차뜰 바닥 한번 볼래? ... 그런 게 방향이
# 맞아"): the surfaces the castle's stones and floors get, ordered as a photographed stone and not as a painted one. ref/game_rough.jpg and ref/game_flat.jpg
# are the game's own drawbridge and carriage yard. Each is ordered three times, and what is taken gets a height map made of it (HEIGHT).
SURFACE_HEAD = """The base colour map of a photo-scanned stone material for a game engine: one seamless, tileable square of a real surface, seen exactly straight on and filling the whole picture edge to edge.

Images 1 and 2 are screenshots of stone that is already in the game. They show the direction only: real, worn stone with a surface one could feel. They are coarse and blurred; yours is much finer and richer. Do not take over their yellow colour, their shadows or their joints.

"""
SURFACE = {
    "face": """THE SURFACE: the weathered face of one single huge block of limestone in a castle wall, about one and a half metres across, dressed by hand with a pick two hundred years ago. A fine sandy grain covers all of it. Over that lie shallow, uneven hollows and low broad rises, from the size of a palm to the size of a plate, left by the tool and all different. Small pits and pinholes of clearly different sizes are scattered in loose groups, with wide calm places between them. Here and there a chipped spot, two or three short hairline cracks, faint rain stains, a little dust in the hollows. It is one continuous stone: no joints, no bricks, no block edges.
COLOUR: pale ivory grey limestone, average about #D6CCBA, very low saturation. The rises are a little paler, the hollows and pits a little darker and warmer; nothing is pure white and nothing is black.
""",
    "worn": """THE SURFACE: the top of one single huge limestone flagstone in an old castle, about two metres across, worn almost flat by two hundred years of feet. A fine dense grain, very shallow broad unevenness, many faint short scratches in all directions, small pits filled with pale dust, singly and in loose groups, a few shell-shaped fossil marks no bigger than a thumb, two or three long hairline cracks, soft cloudy differences of tone. It is one continuous stone: no joints, no tiles, no edges.
COLOUR: pale ivory grey limestone, average about #DAD1C1, very low saturation, the pits and cracks darker and warmer; nothing is pure white and nothing is black.
""",
    "brown": """THE SURFACE: the top of one single huge slab of dark brown stone in the floor of an old castle, about two metres across, worn almost flat by two hundred years of feet. A fine dense grain, very shallow broad unevenness, many faint short scratches in all directions, small pits, singly and in loose groups, two or three long hairline cracks with thin pale veins beside them, soft cloudy differences of tone. It is one continuous stone, not wood and not leather: no joints, no tiles, no edges, no planks.
COLOUR: dull chestnut brown stone, average about #70503F, low saturation, the scratches and the most worn places paler and dusty, the pits and cracks darker.
""",
    "walk": """THE SURFACE: the walk on top of a medieval castle wall, about three and a half metres across: a floor of broken limestone packed into lime mortar, rammed hard and level and trodden for two hundred years. The flat, worn tops of irregular stones of clearly different sizes, from a hand to half a metre, lie close together and level. Between them is rough, sandy lime mortar with gravel and small chips in it, a few millimetres lower than the stones. The stones have worn blunt corners, a fine grain, small pits, scratches and a few hairline cracks; dust lies in the low places. Nothing is rectangular, nothing lies in rows, no two stones are alike. No bricks, no cobbles, no round pebbles, no crazy-paving pattern of equal pieces, no wide dark gaps.
COLOUR: pale ivory grey limestone, average about #D2C8B6, very low saturation; the mortar is a little darker and warmer than the stones, and the stones differ a little from one another; nothing is pure white and nothing is black.
""",
}
SURFACE_TAIL = """
LIGHT: this is a colour map and not a picture of a lit wall: perfectly even, diffuse light from everywhere, no direction, no cast shadows, no highlights, no darker or lighter corner. The left edge fits onto the right edge and the top onto the bottom without a visible seam.
Photorealistic and sharp down to the single grain of sand. No brush strokes, no painted look, no outlines, no airbrushed softness. No moss, no plants, no writing, no objects, no frame.
"""
HEIGHT = """Image 1 is the colour map of a stone surface. Make its height map, as a game engine uses it for relief: the same square, with every stone, pit, crack, hollow, rise, chip and scratch of image 1 at exactly the same place, in exactly the same size and outline, but showing only how high the surface lies there.
Greyscale only. The highest places are nearly white, the average surface is middle grey, the deepest pits and cracks are nearly black, with smooth continuous shades between them; a broad hollow is a broad soft darker area, a broad rise a broad soft lighter one. Differences of colour that are not relief, such as stains, do not appear.
No light, no shadows, no highlights, no outlines, no text, no frame.
"""

# A stylized floor with real relief (12-25 18:01, dy: "성위 바닥만 이제 그림 텍스처가 아니라 PBR? 근데 그림체는 스타일라이즈인 그런 느낌으로"; the photographed stone above was
# too real for every stone of the castle and went): the three painted pictures of the rammed floor made over into the maps of a material, stone for stone
STYLE = """Image 1 is a hand-painted floor in a cheerful party game, seen exactly straight from above: pale lime mortar, rammed hard and level, with the worn flat tops of irregular stones in it. Make the {map} of a STYLIZED PBR material out of it, as a modern stylized game uses it: the same square, with every stone of image 1 at exactly the same place, in exactly the same size and outline.

{text}
The left edge fits onto the right edge and the top onto the bottom without a visible seam. No objects, no text, no frame.
"""
MAPS = {
    "base": (
        "BASE COLOUR MAP",
        """Relief, light and gloss come from other maps of this material, so nothing of them is painted here. Take away the painted light and dark rims of the stones, the painted shadows beside them, all brush strokes and all cloudy watercolour mottling.
What stays is clean, calm colour. Every stone has one even tone of its own, softly but clearly different from its neighbours: some a little lighter, some a little warmer, some a little greyer. Its rim is rubbed a little lighter, and its face has two or three broad, softly meeting planes of nearly the same tone. The mortar is one even tone, a little darker and warmer than the stones, with a few small, clean chips of stone in it.
COLOUR: pale ivory grey limestone, average about #D2C8B6, very low saturation; nothing is pure white and nothing is black.
LIGHT: none. Perfectly even, no direction, no shadows, no highlights, no darker or lighter corner.
Stylized: clear, simple shapes and few details. Not photorealistic: no grain, no pores, no scratches, no cracks. Not a painting: no brush strokes, no canvas, no smears, no stains.""",
    ),
    "height": (
        "HEIGHT MAP",
        """It shows only how high the surface lies. Greyscale only: white is high, black is low, with smooth, continuous shades between them.
- The stones stand highest, light grey to nearly white. Each is a flat-topped stone, carved by hand as for a stylized game: a clear, even, rounded bevel runs along its whole outline, and its top is made of two or three broad, slightly tilted planes that meet softly; it is never a dome and never quite flat. Every stone lies a little higher or lower than its neighbours, and a few have a blunt, chipped corner.
- The mortar lies clearly lower, an even middle grey with slow, shallow waves and a few small, low chips of stone in it.
- A narrow, soft groove runs round every stone where it meets the mortar. It is the lowest place, dark grey.
Differences of colour in image 1 are not relief and do not appear. No noise, no grain, no pores, no brush strokes, no cloudy mottling. No light from any side, no cast shadows, no highlights, no drawn outlines.""",
    ),
}

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for name, (shape, text) in PIECE.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(HEAD + text + TAIL.format(stuff=WOOD if name == "ladder" else STONE))
        for take in "ab":
            jobs[f"{name}_{take}"] = {
                "prompt": f"prompts/{name}.txt",
                "refs": ["ref/castle_near.png", "ref/castle_far.png", "ref/finish.png"],
                "shape": shape,
            }
    for name, (text, start, shows, shape) in FIX.items():
        with open(os.path.join(folder, "prompts", name + "_fix.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        for take in "de":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}_fix.txt", "refs": [start, shows, "out/tower_c.png"], "shape": shape}
    for name, text in GROUND.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(GROUND_HEAD + text + GROUND_TAIL)
        for take in ("_a", "_b", "_c") if name in ("packed", "rammed") else ("",):
            jobs[name + take] = {"prompt": f"prompts/{name}.txt", "refs": ["ref/castle_near.png", "ref/finish.png"], "shape": "Square format, 1:1."}
    for name, text in SURFACE.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(SURFACE_HEAD + text + SURFACE_TAIL)
        for take in "abc":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}.txt", "refs": ["ref/game_rough.jpg", "ref/game_flat.jpg"], "shape": "Square format, 1:1."}
            jobs[f"{name}_{take}_height"] = {"prompt": "prompts/height.txt", "refs": [f"out/{name}_{take}.png"], "shape": "Square format, 1:1."}
    with open(os.path.join(folder, "prompts", "height.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(HEIGHT)
    for kind, (called, text) in MAPS.items():
        with open(os.path.join(folder, "prompts", f"style_{kind}.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(STYLE.format(map=called, text=text))
        for take in "abc":
            jobs[f"rammed_{take}_{kind}"] = {"prompt": f"prompts/style_{kind}.txt", "refs": [f"out/rammed_{take}.png"], "shape": "Square format, 1:1."}
    for name, (shape, text, stuff) in DEVICES.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(HEAD.replace("same stone, ", "same wood and stone, ") + text + TAIL.format(stuff=WOOD if stuff == "WOOD" else stuff))
        for take in "ab":
            jobs[f"{name}_{take}"] = {
                "prompt": f"prompts/{name}.txt",
                "refs": ["ref/castle_near.png", "ref/castle_far.png", "ref/finish.png"],
                "shape": shape,
            }
    for name, (shape, text, stuff) in LAND.items():
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(LAND_HEAD + text + LAND_TAIL.format(stuff=stuff))
        for take in "ab":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}.txt", "refs": ["ref/castle_far.png"], "shape": shape}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
