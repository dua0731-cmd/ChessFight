"""The orders for the concept pictures of the ten mini-games in their section courts (ends of courses 1 and 2).

Each picture is painted over the game's own screenshot (Assets/Resources/Loading/CourseReveal), so a 3D artist can model
from it on the existing plan: nothing the players touch may move. Every game gets two versions, "a" calm and "b" festive.

python orders.py        writes prompts/<name>.txt and jobs.json beside this file (paint.py paints them on dy's PC)
"""

import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

HEAD = """PAINT-OVER OF A GAME SCREENSHOT, for the 3D artists of ChessFight, a light-hearted palace race of little living chess pieces. Image 1 is a screenshot of the TEMPORARY version of a room; it still looks like a mock-up. Paint the FINISHED version of exactly this room, as it will look in the game.

THE CAMERA AND THE PLAN ARE THOSE OF IMAGE 1: the same 16:9 framing and crop, the same high corner viewpoint, the same lens. Every wall, door, window, statue, lamp, step and carpet, and every thing the players use, stands at the same place with the same footprint, height, number and spacing. Laid over Image 1 the edges must coincide, because the artists model from this picture on the existing plan. Positions below are in percent of the width from the left (x) and of the height from the top (y). Floor that is free in Image 1 stays free and walkable: new things go only on the walls, into the niches, on the ceiling or tight along a wall.
"""

MAKING = """THE MAKING: a screenshot of a polished, stylised real-time 3D party game, like Image 2: chunky, clean, slightly rounded shapes, thick mouldings that read from far away, real materials, soft contact shadows. Bright, royal and a little funny. Not a photograph, not an oil painting, no outlines, no film grain.
"""

PAWNS = """THE PAWNS, few, for scale and fun: little living chess pawns like those in Image 2, one metre tall, cream white or charcoal grey; a perfectly smooth round ball head without any seam or facet, two small black oval eyes, faint cheeks, no mouth; a smooth body with one collar ring; black mitten hands and round black shoes; no clothes, no hats."""

NOT = """NOT ALLOWED: moving, resizing, adding or leaving out any door, window, statue, lamp, step or playing piece; furniture, plants or steps on the free floor; {stone}a yellow or brown cast over the picture; dark corners; cracks, dirt; text, letters, numbers, digits, HUD, borders, split pictures; crosses or other religious signs; human people; facets on the pawns' heads; a flat illustration or a photograph."""

# --- 2-1, the court behind the grand staircase -----------------------------------------------------------------------

LOOK_21 = """THE LOOK IS THAT OF IMAGE 2: two in-game views, one above the other, of the finished GRAND STAIRCASE HALL, out of which the players have just come. The room of Image 1 is the last room of the same building, by the same builders. Take from Image 2 its materials, mouldings, colours and light: polished white marble with sparse soft grey veins in large smooth slabs with hair-thin joints; white fluted pilasters with gold capitals; slim bright gold mouldings framing calm white fields; recessed scarlet-claret panels with a gold crown or a gold chess piece; white ribs and clear glass under a blue morning sky; a scarlet carpet with a gold border; a glossy white marble floor with inlaid bands of slate navy and gold. Do not copy its staircase, its hanging glass pads or its chains. The rough cream stone blocks, the brown ceiling panels and the yellow lamp light of Image 1 are the temporary things and disappear completely.

THE LIGHT: fresh white morning daylight from the ceiling and the windows, pale blue fill, soft clear shadows, gentle reflections on the polished floor. White marble reads as WHITE, never cream or yellow. The candles are lit but hardly colour the room.
"""

ROOM_21 = """THE ROOM
- End wall (x 36 to 100, y 10 to 62): smooth white marble slabs, divided by slim gold mouldings into a few large calm fields, with white fluted pilasters between the doors and one strong white cornice with a gold line at its present height (y 38 to 41).
- Royal door (x 51 to 59, y 40 to 61): stays navy blue with the gold sunburst in its arch and gold stars, closed, between its four white columns with gold crown capitals; above it the gold crown with rays (x 51 to 57, y 30 to 38) and the two gold urns.
- The two team doors: a smaller arch on the left (x 41 to 45, y 45 to 57), {left}, and a larger one on the right (x 69 to 81, y 50 to 69), {right}; both white marble arches with a gold keystone. Above them the teal banner (x 40 to 43, y 27 to 37) and the orange banner (x 72 to 79, y 16 to 36), heavy silk with a gold fringe and a white pawn.
- Right niche (x 91 to 100, y 47 to 76): the white marble statue of the armoured chess king leaning on his sword, in front of a claret lining; his crown ends in a ball.
- Left wall with its four arched windows (x 4 to 33, y 43 to 57): white marble, gold-capped pilasters between the windows, blue sky behind the panes.
- Two gold chandeliers with white candles and crystals (x 47 to 63, y 0 to 30, and x 22 to 31, y 18 to 36).
- The scarlet carpet with its gold border runs from the lower left corner to the royal door; two low white marble steps lie at the lower left. The other free floor is glossy white marble with fine sparse veins, not blotchy.
{ceiling}
"""

CEILING_21 = {
    "a": "- Ceiling: the round vault keeps its curve, its wide ribs and its long skylight, but the ribs are white marble edged with a slim gold line, the panels between them are white plaster coffers with one small gold crown rosette each, and the skylight shows a clear blue morning sky.",
    "b": "- Ceiling: the round vault keeps its curve and its wide ribs, but between them it is now clear glass in a fine white lattice, like the vault in Image 2, with a blue morning sky and a few small white clouds behind it. The sun through it draws a soft lattice shadow on the end wall.",
}

RICH_21 = {
    "a": "HOW RICH: the calm version. Large quiet white surfaces, gold only as slim lines, claret only in two or three small panels. The playing pieces are what catches the eye.\n",
    "b": "HOW RICH: the festive version. Between the pilasters of the end wall and of the left wall sit tall recessed claret panels, each with one big gold crown or gold chess piece in relief; small white marble knights' heads stand on the cornice over the pilasters; swags of red and blush roses hang under the cornice. Still clear and tidy, and nothing new on the walkable floor.\n",
}


def court_21(version, game, left, right):
    return "\n".join([
        HEAD, LOOK_21, MAKING, RICH_21[version],
        ROOM_21.format(left=left, right=right, ceiling=CEILING_21[version]),
        game, "", PAWNS, "", NOT.format(stone="cream, brown or yellow stone; "),
    ])


H_GAME = """THE GAME OF THIS ROOM: CHECKMATE DRIVE. Two chess boards are let into the floor, one for each team, and the pawns drive a running toy king into a corner.
- The boards (right: x 25 to 100, y 62 to 100; left: x 13 to 49, y 53 to 74), now patches of wood. Finished: the same number and size of squares, {squares}; every square is one polished slab, with a hair-thin gold line between the squares; around each board a border as wide as a hand of slate-navy marble between two gold lines. Flush with the floor, no raised frame.
- Three pillars on each board (right: x 46-53 y 70-86, x 61-66 y 61-71, x 75-83 y 69-86; left: x 26-30 y 56-65, x 32-35 y 51-58, x 39-43 y 53-59), now plain stone cubes, two pawns high. Finished: {pillars}. The same square footprint and the same height as the cubes.
- The dark stumps along the carpet and behind the boards: slim white marble posts with a gold ball on top, the same places and number, half a pawn high{rope}.
- The two long purple trays beside the carpet (x 30-44 y 62-70 and x 35-50 y 65-76): long low benches of white marble with gold feet and a tufted claret velvet cushion, the same length and height, empty.
- At play: on the right board a wind-up toy KING of ivory with a gold crown and a gold key in his back, as tall as a pawn, runs away in comic panic; three charcoal pawns drive him towards a pillar, and the squares around each of these pawns glow softly orange. On the left board two cream pawns chase an ebony toy king with a gold crown; their squares glow softly teal."""

B_GAME = """THE GAME OF THIS ROOM: PLANK BRIDGES. The hall's floor is open for repair, and each team lays its own planks over the beams to reach its door.
- The two pits (right: x 35 to 100, y 64 to 100; left: x 20 to 46, y 54 to 71), now black holes of dark rubble. Finished: {pit}. The same outline and depth. One must see at a glance that one can fall in, but it is never black. The cut edge shows how thick the white marble floor is, with a slim brass strip along it.
- The wooden beams across the pits, the same number at the same places: clean square beams of light oak with brass shoes and bolts at the ends, resting in small pockets cut into the marble edge.
- The wooden towers standing in the pits (five on the right, three on the left): tidy scaffold towers of light oak with cross braces, brass corner plates and a flat oak top, the same footprint and height.
- The stacks of planks: two on the left (x 20-26 y 66-73 and x 13-17 y 56-61) of pale maple with teal painted ends, one on the right (x 27-35 y 75-87) of dark walnut with golden yellow painted ends; the same size, neatly piled on two white marble sleepers.
- The two trestles (x 19-24 y 79-90 and x 9-11 y 57-61) and the small things along the end wall become the tools of the king's own masons, at the same places: oak trestles with a brass vice, a gold-rimmed bucket of white plaster, a folded dust sheet with a gold hem, a small chest with brass corners. Nothing else on the floor.
- At play: on the right two charcoal pawns carry one dark plank together over their heads towards the pit while a third pushes a plank into place across two beams; on the left one cream pawn balances over three laid planks with its arms spread, and another runs from the stack with a plank."""

F_GAME = """THE GAME OF THIS ROOM: THE CLOCKWORK HUNT. Wind-up toy pawns march out along tracks in the ballroom floor, and the players dive at them in the short moment in which they glow.
- The tracks: all the zigzag strips on the floor (on the right four long ones, x 31-58 y 66-87, x 39-66 y 70-100, x 62-78 y 76-100, x 88-95 y 84-100, and three short ones, x 60-65 y 65-69, x 69-74 y 69-74, x 82-87 y 74-81; on the left the same set, small, x 15-46 y 55-70), now wooden mats. Finished: {track}. Flush with the floor, the same length, width and number.
- The toy pawns on the tracks: about half of the tracks carry one, as tall as a pawn but clearly a TOY: glossy porcelain on a round gold base with small wheels and a big gold winding key in its back, ivory with gold lines on the right, ebony with gold lines on the left. Two of them glow softly in warm gold.
- The two long purple trays beside the carpet (x 22-50 y 59-73 and x 27-57 y 62-82): long low display benches of white marble with a claret velvet top and a row of round gold rings, the same length and height; two or three caught toy pawns already stand in the rings.
- At play: a charcoal pawn dives flat through the air at a glowing ivory toy on the right, two more charcoal pawns run between the tracks; on the left two cream pawns chase the ebony toys.{wall}"""

COURT_21 = {
    "H_a": court_21("a", H_GAME.format(
        squares="white marble and deep claret marble",
        pillars="short sturdy chess ROOKS of white marble: a square tower with cut corners, a stepped foot, a slim gold band and square battlements on top, one claret panel with a gold crown on each side",
        rope=""), "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "H_b": court_21("b", H_GAME.format(
        squares="white marble and slate-navy marble, with one small inlaid gold star in every navy square",
        pillars="short sturdy chess ROOKS of white marble: a square tower with cut corners, a stepped foot, gold battlements on top, and a small claret silk banner with a gold crown on each side",
        rope=", joined by a low claret velvet rope with gold ends"), "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "B_a": court_21("a", B_GAME.format(
        pit="a clean cut through the marble floor into a vaulted cellar of pale stone, lit softly by brass lanterns, where statues of chess pieces wait under white dust sheets in cool blue shade"),
        "an open passage into a bright white corridor", "an open passage into a bright white corridor"),
    "B_b": court_21("b", B_GAME.format(
        pit="a clean cut through the marble floor into the palace's clockwork room below: big slow brass gears and shining steel shafts between pale stone walls, softly lit from below in warm gold"),
        "an open passage into a bright white corridor", "an open passage into a bright white corridor"),
    "F_a": court_21("a", F_GAME.format(
        track="tracks of a giant music box let into the marble: a band of slate-navy enamel with gold chevrons pointing along it, between two slim brass rails, with a round brass plate at its start",
        wall=""), "a mirror door in a gold frame", "a mirror door in a wide gold frame"),
    "F_b": court_21("b", F_GAME.format(
        track="tracks of a giant music box let into the marble: a band of scarlet enamel with cream chevrons pointing along it, between two broad polished brass rails with rows of little gold studs, with a round brass plate shaped like a gear at its start",
        wall="\n- On the walls: two of the claret panels of the end wall show a big gold winding key instead of a crown, and tall mirrors in gold frames hang between the windows of the left wall."),
        "a mirror door in a gold frame", "a mirror door in a wide gold frame"),
}

# --- the list --------------------------------------------------------------------------------------------------------

SHAPE = "Landscape widescreen format, 16:9."
NOW = {
    "H": "Late_MG_H_KingsChessHall", "B": "Mid_MG_B_RepairWing", "F": "Mid_MG_F_ClockworkBallroom",
}
LOOK = {"H": "look21", "B": "look21", "F": "look21"}
ORDERS = {**COURT_21}


def main():
    os.makedirs(os.path.join(HERE, "prompts"), exist_ok=True)
    jobs = {}
    for name, text in ORDERS.items():
        with open(os.path.join(HERE, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(text.strip() + "\n")
        jobs[name] = {"prompt": f"prompts/{name}.txt", "refs": [f"ref/{NOW[name[0]]}.jpg", f"ref/{LOOK[name[0]]}.jpg"], "shape": SHAPE}
        print(name, len(text))
    with open(os.path.join(HERE, "jobs.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(jobs, f, indent=1)
        f.write("\n")


if __name__ == "__main__":
    main()
