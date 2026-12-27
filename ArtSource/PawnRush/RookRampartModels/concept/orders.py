"""The concept orders for the rook rampart: four castle designs, each painted twice (its wall close by, then the whole place from the air).

    python3 orders.py <folder>     writes <folder>/prompts/<design>_<view>.txt and <folder>/jobs.json; paint.py hands them to Codex

The folder also needs ref/: ref1_layout_wall.png and ref1_layout_over.png (../preview/greybox.py final wall over), ref2_finish.png (close cuts of the
game's castle stone, no building in them) and ref3_world.png (a corner of the carriage yard in the game).
"""

import json
import os
import sys

HEAD = """Concept art for one level of a cheerful, slightly silly party game with a chess theme.

Image 1 is the untextured blockout of the level. Keep its camera and its layout: everything in it stays where it is, as high and as wide as it is. Its shapes are only plain placeholders; their design is described below.
Image 2 shows samples of the game's own stone. Use it for the finish of the stone and nothing else.
Image 3 is a corner of another place in the same game. Use it for the rendering style, the sunlight and the sky, and nothing else.
{more}
Paint the finished level as ONE full-frame landscape picture, 3:2.
"""

SAME = "Image 4 is a finished picture of this same castle from close by. The castle in the new picture has exactly that design: the same walls, tops, towers, stone and colours.\n"

PLACE = dict(
    wall="""THE PLACE: the outer wall of a castle, seen from the meadow in front of it at the eye height of a small character. A low mound of packed earth lies along the foot of the wall. Six plain wooden ladders with rungs stand on it and lean on the wall, evenly spaced, each one ending in a gap between two merlons. At the left edge a big round tower stands where the wall bends. At the right a square gate block stands forward of the wall, with an iron portcullis on its front. Behind the wall rise two tall round gatehouse towers and the tops of two wooden siege towers. The wall is seven metres high, about five times as high as a character. The wall fills the picture; the meadow in front stays empty.
""",
    over="""THE PLACE: the whole castle on a spur of rock between two deep gorges, seen from the air at its front left corner. Three walls cross the spur one behind the other, each much higher than the one in front of it. In front: an empty meadow, the low outer wall with its bends and round towers, an earth mound with six wooden ladders, a square gate block with a portcullis. Between the first and the second wall: a lawn with two tall wooden siege towers on wheels. In the middle of the second wall: one huge square tower whose flat roof is a chessboard of nine by nine squares. Between the second and the third wall: a deep rocky ditch, spanned at the left by tall timber crane frames. In the third wall: a tall gatehouse with two round towers, and behind it a stone bridge to the plain palace wall at the back. At the left and the right smooth cliffs drop to a river; beyond the gorges lie low green hills.
""",
)

DESIGN = dict(
    A="""THE DESIGN, "Rook Set": the castle looks like the chess rooks it belongs to.
- Every round tower is one giant chess rook: a foot of two fat round rings, stacked like the base of a chess piece; a plain body that narrows a little toward a waist; one fat round collar; then a wide cup-shaped crown with six thick merlons that lean slightly outward.
- The long walls have the same profile: a fat half-round roll along the foot; a plain face of big blocks, only four courses high; a round collar moulding just below the top; thick merlons that get wider toward their tops, like the teeth of a rook's crown. Higher walls repeat this storey by storey, with one round moulding between two storeys.
- The square gate block and the huge square tower have the same foot rings and the same collar.
- The two tallest towers, at the back, wear plain pointed hats of royal blue tiles.
- One accent colour only: royal blue, on those two hats and on a few small pennants.
""",
    B="""THE DESIGN, "Arches": the castle is built like a chain of stone bridges.
- Every long wall is a row of large round-headed arches, one beside the other, all alike. Each arch is a deep niche, closed at the back with smooth blocks that lie in soft shade, framed by seven fat wedge-shaped stones, and it stands on short stout piers whose feet spread outward.
- Above the big arches a row of small round arches carries the top of the wall, and every merlon has a round top, like a loaf of bread.
- The outer wall has one tier of big arches, the second wall two tiers, the back wall three, so that the castle climbs like an aqueduct.
- Every round tower is a drum wrapped in the same tall arches, under a low smooth dome of sea-green tiles. The huge square tower has two tiers of the arches on every side. The gate block is one single wide arch with the portcullis in it.
- Ivy hangs from two or three of the arches. From one arch at the foot of the tallest walls a waterfall drops into the gorge.
- Two accent colours only: sea green on the domes, fresh green ivy.
""",
    C="""THE DESIGN, "Chessboard": everything is square, as if the castle were folded out of a chessboard.
- Every wall is stacked from huge square blocks, all of one size, about two metres, laid exactly like a chessboard: pale cream and toasted honey sandstone by turns. The honey squares stand forward by a hand's breadth, so that the wall reads like a soft stone waffle.
- Every merlon is one big cube, pale and honey by turns.
- The round towers of the blockout are eight-sided towers stacked from the same squares, with flat tops and cube merlons. The two tallest, at the back, have plain eight-sided pointed roofs of crimson tiles.
- The gate block and the huge square tower are chequered boxes made of the same squares.
- The lawns are mown in large light green and dark green squares. A few hedges are clipped into cubes.
- One accent colour only: crimson, on the two roofs and on a few small square flags.
""",
    D="""THE DESIGN, "Practice Castle": this castle is stormed for practice every single morning, so it has been made comfortable to fall off.
- The walls are plain rows of big blocks with a sloping foot.
- Every merlon wears a thick quilted cover, tied on with rope like a tea cosy, in broad red and cream stripes.
- One long row of fat straw mattresses in plain cream canvas lies along the foot of the wall. Big cushions of the same canvas are strapped with rope to the corners of the gate block and around the round towers at the height where people bump into them.
- At even steps stout round timber props lean against the walls, and one long timber beam runs along every wall below its top and holds the ropes. In two or three places a hole in the stone is patched with thick planks.
- The round towers are fat plain drums. The two tallest, at the back, wear wide thatched roofs like straw hats.
- Two accent colours only: the red and cream stripes, and golden straw.
""",
)

STONE = "one warm sandstone colour, about #F1D3A7 in the sun and #B98F63 in the shade"
STONE_C = "two close sandstone colours, pale cream about #F6E0BD and toasted honey about #DDAE70"

TAIL = """FINISH: chunky, toy-like, stylized 3D as in a real-time party game. The stone is a few very big blocks with generously rounded, soft edges and shallow seams, and smooth faces with a faint hand-painted mottling; {stone}. Sturdy, simple, slightly naive proportions. Wood: thick beams with a broad soft grain. Grass: short, clean and bright.

LIGHT: a bright, cheerful morning. A warm sun from the front left lights the faces of the walls. A deep blue sky with a few puffy white clouds. Clear shadows with soft edges.

RULES
- No characters, no chess pieces standing about, no people, no animals.
- No text, no letters, no logo, no frame.
- No small bricks, no cracks, no stains, no grit. Not photorealistic, not epic, nothing gloomy. No fog, no light beams, no sunset.
- No gold trim, no statues, no shields, no lanterns, no barrels, no crates. Nothing that is not named above. If in doubt, leave it out.
- Do not copy the houses, walls or battlements of images 2 and 3. The design of this castle is the one described here.
"""

if __name__ == "__main__":
    folder = sys.argv[1]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for d, text in DESIGN.items():
        for v, place in PLACE.items():
            order = HEAD.format(more=SAME if v == "over" else "") + "\n" + place + "\n" + text + "\n" + TAIL.format(stone=STONE_C if d == "C" else STONE)
            jobs[f"{d}_{v}"] = dict(
                prompt=f"prompts/{d}_{v}.txt",
                refs=[f"ref/ref1_layout_{v}.png", "ref/ref2_finish.png", "ref/ref3_world.png"] + ([f"out/{d}_wall.png"] if v == "over" else []),
            )
            with open(os.path.join(folder, "prompts", f"{d}_{v}.txt"), "w", encoding="utf-8", newline="\n") as f:
                f.write(order)
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
