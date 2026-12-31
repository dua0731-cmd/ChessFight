"""The orders for the concept pictures of the ten mini-games in their section courts (ends of courses 1 and 2).

Each picture is painted over the game's own screenshot (Assets/Resources/Loading/CourseReveal), so a 3D artist can model
from it on the existing plan: nothing the players touch may move. Every game gets two versions, "a" calm and "b" festive.

python orders.py        writes prompts/<name>.txt and jobs.json beside this file (paint.py paints them on dy's PC)
"""

import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

HEAD = """PAINT-OVER OF A GAME SCREENSHOT, for the 3D artists of ChessFight, a light-hearted palace race of little living chess pieces. Image 1 is a screenshot of the TEMPORARY version of a {place}; it still looks like a mock-up. Paint the FINISHED version of exactly this {place}, as it will look in the game.

THE CAMERA AND THE PLAN ARE THOSE OF IMAGE 1: the same 16:9 framing and crop, the same high corner viewpoint, the same lens. Every wall, door, window, statue, lamp, step and carpet, and every thing the players use, stands at the same place with the same footprint, height, number and spacing. Laid over Image 1 the edges must coincide, because the artists model from this picture on the existing plan. Positions below are in percent of the width from the left (x) and of the height from the top (y). Floor that is free in Image 1 stays free and walkable: new things go only {where}.
"""

INDOORS = {"place": "room", "where": "on the walls, into the niches, on the ceiling or tight along a wall"}
OUTDOORS = {"place": "courtyard", "where": "on the walls, on the roofs, into the niches or tight along a wall"}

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
        HEAD.format(**INDOORS), LOOK_21, MAKING, RICH_21[version],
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

# --- 2-4, the court behind the banquet hall ---------------------------------------------------------------------------

LOOK_24 = """THE LOOK IS THAT OF IMAGE 2: two in-game views, one above the other, of the finished ROYAL BANQUET HALL, out of which the players have just come. The room of Image 1 is the king's reception hall behind it, in the same building, by the same builders. Take from Image 2 its materials, mouldings, colours and light: dark red-brown polished walnut panelling with slim gold mouldings; tall panels of cream-white marble in scalloped gold frames set into the walnut; carved gold capitals and scrolls; emerald green velvet with gold fringes; a polished floor of cream marble with bands of dark walnut-brown marble; arched windows with blue sky and white clouds. Do not copy its tables, its chandelier board, its thrones or its big guests. The bare cream block walls of Image 1 are the temporary thing and disappear completely.

THE LIGHT: clear late-morning daylight through the windows, warm white, with a gentle candle glow as a second light. Gold is bright, walnut a rich red-brown, marble a clean cream-white. No yellow wash over everything.
"""

ROOM_24 = """THE ROOM
- End wall (x 40 to 86, y 5 to 70): walnut panelling with slim gold mouldings and tall cream marble panels in gold frames, between the walnut columns with gold capitals that stand there now; the walnut cornice over the doors stays at its height.
- Royal door (x 52 to 58, y 42 to 61): stays navy blue with the gold sunburst in its arch and gold stars, closed, between its four walnut columns; above it the big half-round window with gold rays (x 49 to 63, y 20 to 38).
- The two team doors: a smaller arch on the left (x 40 to 45, y 45 to 56), {left}, and a larger one on the right (x 69 to 81, y 50 to 70), {right}; both cream marble arches with a gold keystone. Above them the teal banner (x 41 to 44, y 27 to 36) and the orange banner (x 72 to 80, y 19 to 34), heavy silk with a gold fringe and a white pawn.
- Left wall: arched windows (x 7 to 17, y 25 to 51 and x 36 to 40, y 28 to 48), white silk banners with gold chess pieces, the fireplace of cream marble with a small fire (x 24 to 33, y 45 to 56), over it the emerald tapestry in a gold frame, the sideboard with plates and candelabra (x 7 to 20, y 50 to 61).
- Right edge: the tall arched window (x 88 to 100, y 12 to 61) with blue sky.
- Ceiling (y 0 to 20): deep walnut coffers with slim gold lines{ceiling}.
- Two gold chandeliers with white candles (x 53 to 64, y 0 to 38, and x 24 to 30, y 10 to 38).
- The emerald carpet with small gold crowns and a gold border runs from the lower left corner to the royal door; bands of dark marble frame the cream marble floor on both sides of it.
"""

ROOM_24E = """THE ROOM (this camera stands closer than usual; the bookcase towers hide part of the walls)
- End wall (x 31 to 92, y 0 to 62): walnut panelling with slim gold mouldings and tall cream marble panels in gold frames, between the walnut columns with gold capitals that stand there now.
- Royal door (x 49 to 54, y 34 to 56, half hidden): navy blue with a gold sunburst, between walnut columns; above it the big half-round window with gold rays (x 45 to 63, y 8 to 31) and a gold urn on the cornice.
- The teal banner (x 33 to 37, y 15 to 28) and the orange banner (x 77 to 86, y 13 to 26), heavy silk with a gold fringe and a white pawn; the two small team arches of cream marble under them.
- Left: the emerald tapestry in a gold frame (x 8 to 18, y 15 to 36), gold capitals, white silk banners, a narrow arched window (x 26 to 30, y 16 to 37). Right edge: the tall arched window (x 94 to 100, y 15 to 58) with blue sky.
- Ceiling (y 0 to 12): deep walnut coffers with slim gold lines{ceiling}.
- Two gold chandeliers with white candles (x 12 to 21, y 0 to 35, and x 73 to 89, y 0 to 43).
- The emerald carpet with small gold crowns and a gold border runs from the lower middle to the royal door; the rest of the floor is polished cream marble with bands of dark marble beside the carpet.
"""

CEILING_24 = {"a": "", "b": ", a gold crown rosette in the middle of each"}

RICH_24 = {
    "a": "HOW RICH: the calm version. Walnut below, large quiet cream marble fields above, gold only as slim lines and capitals, green only in the carpet, the tapestry and two drapes. The playing pieces are what catches the eye.\n",
    "b": "HOW RICH: the festive version, as splendid as the banquet hall itself: scalloped gold frames on every marble panel, heavy emerald velvet drapes with gold tassels beside each window, gold wall lamps with candles between the panels, carved gold chess pieces over the doors. Still clear and tidy, and nothing new on the walkable floor.\n",
}


def court_24(version, game, left, right, room=ROOM_24):
    return "\n".join([
        HEAD.format(**INDOORS), LOOK_24, MAKING, RICH_24[version],
        room.format(left=left, right=right, ceiling=CEILING_24[version]),
        game, "", PAWNS, "", NOT.format(stone="bare block walls; "),
    ])


E_GAME = """THE GAME OF THIS ROOM: RING THE BELLS. The pawns climb towers of stacked bookcases and ring the bell on top of each.
- The towers (the big ones: x 0-7 y 24-66, x 6-19 y 25-75, x 18-32 y 29-87, x 29-35 y 24-57, x 36-49 y 35-100, x 51-60 y 26-72, x 71-92 y 31-100, and the small far ones): each is three bookcases stacked, every one smaller than the one below, so that a ledge to stand on runs round it at every storey. They keep their number, places, footprints, three storeys, heights and ledges. Finished: {case}
- The books: thick leather volumes with gold spines in claret, emerald, navy and cream, some leaning, some lying; here and there a small globe, a rolled map or a little chess piece between them. Nothing glows inside the shelves.
- On top of every tower stands {bell}, in the place and size of the present hand bell.
- At play: two cream pawns climb the big tower in front (x 36-49), one hanging with both mittens from the edge of a ledge, one on top swinging the bell with all its might; a charcoal pawn stands on the first ledge of the right tower and jumps for the next edge."""

G_GAME = """THE GAME OF THIS ROOM: THE KING'S PROCESSION. Each team pulls its king's litter along a winding road in the floor to its door, and drags the rooks that stand in the way into small rook houses beside the road.
- The road (right: from the lower edge at x 52-66 up and round between the stone blocks to the right door; left: the small one, x 14-43 y 55-64), now a patchwork of odd tiles with a purple edge. Finished: {road}. The same course, width and squares, flush with the floor; at each turn a round gold inlay with a chevron.
- The stone blocks (right: x 44-55 y 64-88, x 59-68 y 57-72, x 83-94 y 64-88; left: x 25-31 y 53-65, x 32-37 y 48-56, x 38-44 y 50-59), two pawns high, are the ROOK HOUSES, some seen from the back and some from their open arch. Finished: {house}. The same footprint, height and arch.
- At play: on the right road the king's LITTER, an open golden sedan chair with a claret velvet cushion on two short runners, in it a small round ivory king with a gold crown, waving; two charcoal pawns pull it with thick ropes over their shoulders. Further along the road stands a big ivory chess rook, a pawn and a half high, and another charcoal pawn drags it towards the open arch of a rook house. On the left two cream pawns pull the same litter with an ebony king."""

I_GAME = """THE GAME OF THIS ROOM: GUARD THE SLEEPING KING. The king sleeps in his bed in the middle of a chess board; chess pieces threaten him along lines of squares, and the pawns push rolling shields into these lines.
- The boards (right: x 25 to 100, y 60 to 100; left: x 13 to 49, y 53 to 73), now dull grey-green squares. Finished: the same number and size of squares, {squares}, polished, with a hair-thin gold line between the squares and a border as wide as a hand between two gold lines, flush with the floor. The brown squares of the threatened lines (right: x 48-63 y 66-87, x 56-61 y 65-74, x 71-100 y 82-93, and the small ones on the left) are deep claret marble; the dark bars on them are slim brass rails, flush with the floor.
- The two beds (right x 64-72 y 55-74, left x 37-42 y 48-58): {bed}. The same size and place. In the bed sleeps the small round king with a gold crown over his nightcap.
- The things that look like purple armchairs (right: x 47-52 y 66-76, x 56-59 y 58-65, x 94-100 y 76-88; left: x 32-35 y 57-64, x 46-49 y 54-60, x 32-35 y 51-56) are the ROLLING SHIELDS: one big upright claret shield with a gold rim and a gold crown, on a small walnut cart with four brass wheels standing on its rail; the same size and places.
- At play: at the far end of two lines stand the attackers, glossy chess pieces a pawn and a half high: a rook and a knight, ebony on the right, ivory on the left. Two charcoal pawns lean with all their weight against a rolling shield on the right, another tugs at the knight; on the left a cream pawn pushes a shield."""

J_GAME = """THE GAME OF THIS ROOM: THE KNIGHT'S WAY. The floor is a pair of washing pools; round tubs stand in the water a knight's move apart, and the pawns fly from tub to tub with the spring pad in the middle of each lid.
- The pools (right: x 26 to 100, y 64 to 100; left: x 13 to 50, y 54 to 76), now flat turquoise sheets. Finished: basins of the royal laundry, lined with small white and emerald tiles, with a rounded cream marble rim at the present edge; clear turquoise water with soft ripples, light patterns on the bottom, patches of white foam and a few big soap bubbles in the air. Along the foot of the end wall three gold lion heads pour water into the pool.
- The round tubs, all of them, with the same number, places, diameter and height (about fourteen on the right, seventeen small ones on the left): {tub}. In the middle of each lid the brass rose stays as a polished gold spring pad.
- The low cream steps beside the carpet at the lower left stay: smooth cream marble with a dark band.
- High under the ceiling, far above the pawns' heads, clothes lines run between the walnut columns of the left and the end wall with white sheets, towels with a gold hem and one pair of the king's long underpants with small crowns.
- At play: on the right a charcoal pawn flies high through the air over a gap with a burst of water drops and bubbles under it, another crouches on a gold pad; on two far tubs stand ivory toy chess pieces, a knight and a bishop, waiting to be caught; on the left a cream pawn has just landed on a tub."""

COURT_24 = {
    "E_a": court_24("a", E_GAME.format(
        case="carved walnut cases with rounded corner posts, gold corner caps, a slim gold line round every shelf, and a flat top of green desk leather with a tooled gold border.",
        bell="a golden bell in the shape of a chess pawn with a turned walnut handle, on a small claret cushion"),
        "", "", ROOM_24E),
    "E_b": court_24("b", E_GAME.format(
        case="like a tall cake of three different cases: the lowest of dark walnut, the middle one lacquered emerald green, the top one lacquered cream, all with rounded corner posts, carved gold corner caps and gold lines, and a flat top of claret desk leather with a tooled gold border; small lamps with green glass shades are fixed to some corner posts.",
        bell="a golden bell in the shape of a chess pawn, hanging in a small gold arch with a crown on top"),
        "", "", ROOM_24E),
    "G_a": court_24("a", G_GAME.format(
        road="square slabs of cream marble and claret marble in turn, with a slim raised-looking brass line along both edges",
        house="a small sentry house of cream marble with walnut corner posts, a slim gold band, square battlements on top like a chess rook, and claret lining inside the arch"),
        "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "G_b": court_24("b", G_GAME.format(
        road="a festive claret velvet runner with a broad gold border and a gold crown woven into every square",
        house="a small sentry house shaped like a chess rook, of dark walnut with gold battlements, gold corner bands, an emerald silk pennant on each side and claret velvet curtains tied back in the arch"),
        "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "I_a": court_24("a", I_GAME.format(
        squares="cream marble and soft sage-green marble",
        bed="a small four-poster of carved walnut with gold knobs, a claret velvet canopy with a gold fringe, a white pillow and a claret quilt with small gold crowns"),
        "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "I_b": court_24("b", I_GAME.format(
        squares="light oak and dark walnut parquet, each square laid as a small star",
        bed="a small four-poster of white lacquer and gold with twisted posts, a round claret velvet canopy crowned by a big gold crown, claret curtains tied back with gold cords, a fat white pillow and a claret quilt with small gold crowns"),
        "a closed teal lacquer door", "a closed double door in orange lacquer with two big gold rings"),
    "J_a": court_24("a", J_GAME.format(
        tub="oak wash tubs with three bright copper hoops and a flat oak lid with a cream ring"),
        "an open passage into a bright white corridor", "a closed oak door with gold bands"),
    "J_b": court_24("b", J_GAME.format(
        tub="wash tubs of white porcelain with a thick gold rim, one emerald band with small gold crowns and a flat white lid with a gold ring"),
        "an open passage into a bright white corridor", "a closed oak door with gold bands"),
}

# --- 1-1 and 1-2, the courts before the palace gate -------------------------------------------------------------------

LIGHT_1 = """THE LIGHT: a clear, sunny morning, blue sky with a few big white clouds, crisp soft-edged shadows, bright clean colours; no yellow or brown cast.
"""

LOOK_11 = """THE LOOK: the storybook palace of Image 1, finished. Image 2 shows three cut-outs of the finished ROYAL WATER GARDEN, through which the players have just run: rose-beige stone, blue slate roofs with gold trims, round stone pads with a blue crown inlay and gold clamps, white balusters, a purple and gold gondola, deep blue water, flowering trees, blue silk with gold. Everything in the new picture belongs to that garden. Do not copy the birds or the iron fence.
"""

LOOK_12 = """THE LOOK: the storybook palace of Image 1, finished: golden sandstone with white stone edges, blue slate roofs with gold trims, dark oak and iron. Image 2 shows three cut-outs of the water garden next door; take from it only the level of finish of the playing things there: stone inlays in royal blue, gold clamps and rims, rounded edges.
"""

ROOM_11 = """THE COURTYARD
- The palace front (x 26 to 100, y 0 to 75) keeps its towers, battlements, windows, balcony and doors at their places. Finished: every stone block a little different in tone, soft bevels, white corner stones, roofs of small round slates with gold ridges, navy window panes with a hint of reflected sky.
- Royal door (x 51 to 60, y 41 to 62): dark oak with gold bands under a white arch with a gold keystone and a gold crown. The orange banner (x 72 to 79, y 14 to 22) and the teal banner (x 40 to 42, y 25 to 30), silk with a gold fringe and a white pawn.
- Left: the garden wall with its arcade of round arches, white balusters and climbing roses (x 0 to 36, y 43 to 62), trees behind it.
- The royal blue carpet with a gold border runs from the lower left to the two low stone bridge heads with a gold crown (x 38 to 45, y 63 to 69).
- The free floor: pale rose and cream stone slabs, neatly laid{floor}.
"""

ROOM_12 = """THE COURTYARD
- The palace front (x 28 to 100, y 0 to 75) keeps its towers, battlements, windows, balcony and doors at their places. Finished: every stone block a little different in tone, soft bevels, white corner stones, roofs of small round slates with gold ridges, navy window panes with a hint of reflected sky.
- Royal door (about x 52 to 60, y 38 to 62): dark red oak with gold bands under a white arch with a gold keystone. The orange banner over the right team door and the teal banner over the left one, silk with a gold fringe and a white pawn.
- Left: the royal coach house (x 0 to 38, y 17 to 62) with its blue roof, clock turret, two hoists and five arches; in the arches finished green and gold royal coaches, tack on the wall, straw.
- The royal blue carpet with a gold border at the place where it lies now.
- The free floor: warm sandstone slabs, neatly laid, with the shallow wheel tracks of the coaches at the left{floor}.
"""

RICH_1 = {
    "a": "HOW RICH: the calm version. The architecture stays quiet; the playing pieces are what catches the eye.\n",
    "b": "HOW RICH: the festive version, the day of the king's festival: long blue silk banners with a gold crown on the towers, garlands of small blue and gold pennants high between the battlements, flower swags with roses under the windows, topiary in the shape of chess pieces in the arches of the left wall. Still clear and tidy, and nothing new on the walkable floor.\n",
}


def court_1(look, room, version, game, floor):
    return "\n".join([
        HEAD.format(**OUTDOORS), look, LIGHT_1, MAKING.replace(", like Image 2", ""), RICH_1[version],
        room.format(floor=floor), game, "", PAWNS.replace("like those in Image 2, ", ""), "", NOT.format(stone="") + " No arrows but the ones named above.",
    ])


C_GAME = """THE GAME OF THIS COURTYARD: THE DRAWBRIDGES. A moat separates the terrace from the palace; each team hauls on the rope of its winch until its drawbridge comes down.
- The moat (from x 29 y 56 to the lower right corner): the same course and width, deep clear turquoise water with soft ripples, lily pads and a smooth white stone rim; two stone lion heads in the far bank pour water into it.
- The two raised drawbridges (right x 65-77 y 50-77, left x 36-40 y 45-58), now bare boards: {bridge}. The same size, still raised. Heavy chains with round links run to the four small battlemented towers with warm lanterns, which stay where they are.
- The two winches (front x 18-30 y 73-93, back x 13-22 y 61-77): {winch}. The same size and place.
- The rope from each winch to its block at the moat (right x 46-53 y 66-74, left x 35-39 y 59-64): a thick twisted cream rope; the blocks are carved oak with gold clamps; the loose end with three fat knots lies on the floor as now.
- The dark twin rails in the floor: slim brass rails, flush, in a band of white stone. The yellow strokes beside them: short gold inlays, the same places.
- At play: three charcoal pawns in a row haul backwards on the knotted end of the front rope, heels dug in, one falling over; two cream pawns haul at the back one."""

A_GAME = """THE GAME OF THIS COURTYARD: PAINT THE CHESS BOARD. A big board of slabs lies in the court; a pawn paints a square of its team by standing on it.
- The board (x 18 to 73, y 57 to 100), 8 by 8 squares, now flat dark sheets with dots. Finished: {board}. The same size, place and number of squares, flush with the floor.
- About a third of the squares are already painted, mixed over the board: {paint}. The unpainted ones stay slate.
- The right team door (x 70 to 83, y 51 to 72): oak with dark bands and a big gold bar; the left one (x 41 to 46, y 46 to 57) stands open to a bright corridor.
- At play: four cream pawns and three charcoal pawns stand or run on the board, each with paint on its shoes; round the feet of two of them fresh paint is just spreading over the slab; one pawn slips on wet paint and lands on its bottom."""

D_GAME = """THE GAME OF THIS COURTYARD: THE CAPSTANS. Each team turns a capstan by its bars; the chain runs over a pulley on the wall and lifts the team's portcullis.
- The two capstans (front x 53-73 y 74-94, back x 25-35 y 55-61), six bars each: {capstan}. The same size, place and number of bars. Round the front one the yellow marks on the floor become a ring of flat brass chevrons let into the slabs, all pointing the same way round.
- The two pulley frames on the wall (right x 67-85 y 23-44, left x 38-45 y 30-41): {frame}. The same size and place.
- The chain from each capstan up to its pulley: heavy dark steel with round links, tight.
- The portcullis in the right arch (x 71 to 79, y 54 to 69): blue-black iron with round rivets and gold points, half raised; the left one the same, small.
- At play: three charcoal pawns lean with all their weight into the bars of the front capstan, one more is dragged along by its mittens; two cream pawns push the back one."""

COURT_1 = {
    "C_a": court_1(LOOK_11, ROOM_11, "a", C_GAME.format(
        bridge="thick oak planks in a rounded frame of dark iron with gold rivets, and in the middle a big gold crown on a royal blue shield",
        winch="a sturdy oak drum with brass cogs and a crank between two cheeks of white stone carved as chess rooks"), ""),
    "C_b": court_1(LOOK_11, ROOM_11, "b", C_GAME.format(
        bridge="royal blue lacquered planks in a rounded gold frame, with a big gold crown and gold rays in relief",
        winch="a sturdy blue and gold drum with brass cogs and a crank between two cheeks of white stone carved as chess knights' heads"),
        "; in the middle of the front terrace a large flat inlay of a compass star in blue and white stone with a thin gold ring"),
    "A_a": court_1(LOOK_12, ROOM_12, "a", A_GAME.format(
        board="thick slabs of blue-grey slate with bevelled edges and four round inlaid buttons each, ivory on the light squares and ebony on the dark ones, in a frame of white stone with a slim gold line",
        paint="the light squares with thick glossy cream-white paint, the dark ones with thick glossy blue-black paint, with a soft wavy brushed edge and a few splashes"), ""),
    "A_b": court_1(LOOK_12, ROOM_12, "b", A_GAME.format(
        board="thick slabs of royal blue and pale stone in turn, with bevelled edges and four round inlaid gold buttons each, in a broad frame of white stone with a gold line and a gold crown inlaid at each corner",
        paint="the pale squares with thick glossy cream-white paint and a gold crown shining through, the blue ones with thick glossy black paint and a gold crown shining through, with a soft wavy brushed edge and a few splashes"), ""),
    "D_a": court_1(LOOK_12, ROOM_12, "a", D_GAME.format(
        capstan="an oak drum in the shape of a chess rook with battlements on top, two broad brass bands and turned oak bars with brass caps and leather grips, on a round base of white stone",
        frame="a strong oak beam on two white stone brackets, carrying a big spoked brass pulley wheel, with dark iron straps"), ""),
    "D_b": court_1(LOOK_12, ROOM_12, "b", D_GAME.format(
        capstan="a royal blue lacquered drum in the shape of a chess rook with gold battlements, gold bands and turned oak bars with gold caps and claret leather grips, on a round base of white stone with a blue inlay",
        frame="a carved oak beam on two white stone brackets shaped as knights' heads, carrying a big spoked gold pulley wheel, under a small blue slate roof with a gold ridge"), ""),
}

# --- the one game to be made first (dy, 2027-01-01): I, the sleeping king, in the manner of the royal wardrobe ----------
# I1 and I2, by candle light in the evening, were painted from commit 2963aaf6. dy's standing word is that it is always
# morning in the courses and that the dark mood belongs to the wardrobe alone, so I3 and I4 are the same room by day.

LOOK_W = """THE LOOK IS THAT OF IMAGE 2: two paintings, one above the other, of the ROYAL WARDROBE, the best loved place of this game. The new picture must look as if the same team had built this room right after it. Take from Image 2 its SHAPES AND MATERIALS: thick, simple, slightly toy-like shapes with soft round edges; few details, and each of them big; deep red-brown polished mahogany with fat turned posts and round knobs; heavy soft claret velvet, tufted with buttons or trimmed with cream fur and gold embroidery; warm brushed gold; cream stone with a faint grain; a polished floor with soft reflections; rich, clean colours. But Image 2 is a closed store room at night, and this room has tall windows and lies in the MORNING SUN: take NOTHING of its darkness. Do not copy its maids, clothes, irons, jewel cases, tiaras or hoops.

KEEP IT SIMPLE. The number of small lines stays LOW: big calm surfaces, a few thick mouldings, no thin filigree, no busy marble veins, no rows of tiny ornaments. It must never look like a photograph or a sales picture of a real luxury interior; it is a charming room for little chess pieces in a funny game.
"""

LIGHT_W = """THE LIGHT: A BRIGHT LATE MORNING. It is always morning in this game; the king simply sleeps in. Clear fresh daylight floods in through the tall windows between the opened curtains, lays long pale sun patches with the shadow of the window bars on the floor and fills the whole room: walls, floor and ceiling are clearly LIT, at least as bright as in Image 1. The candles still burn, but only as small warm sparkles, and hardly colour the room. Shadows are soft and lilac-blue, never brown, never black. White is white and cream is cream: no orange or yellow cast, no evening, no night, no room lit by lamps alone.
"""

ROOM_W = """THE ROOM: the king's bedchamber. Its walls, columns, arches, windows and ceiling beams stand where they stand in Image 1.
- Walls, now bare cream blocks with drawn joints: {walls}.
- Columns, cornices, door frames and window frames: polished mahogany, thick and rounded, with plain gold capitals.
- Windows (left wall x 7 to 17, y 25 to 51, and x 36 to 40, y 28 to 48; right edge x 88 to 100, y 12 to 61): heavy claret velvet curtains, tied well back to both sides with gold cords; behind the panes a bright pale-blue morning sky with small white clouds.
- Royal door (x 52 to 58, y 42 to 61): ink-blue with a simple gold sunburst in its arch, closed; above it the half-round window with a few thick gold rays (x 49 to 63, y 20 to 38). The two team arches: the small one on the left (x 40 to 45, y 45 to 56) with a teal door, the large one on the right (x 69 to 81, y 50 to 70) with an orange door with two big gold rings; over them the teal banner (x 41 to 44, y 27 to 36) and the orange banner (x 72 to 80, y 19 to 34) with a white pawn.
- Left wall: the banners with gold chess pieces, the fireplace with a small fire (x 24 to 33, y 45 to 56), over it one big simple picture of a crown asleep on a cushion, the sideboard with two candelabra and three plates (x 7 to 20, y 50 to 61).
- Ceiling (y 0 to 20): the deep mahogany beams of Image 1, simple and thick, with WHITE coffers between them, bright with daylight.
- Two gold chandeliers with candles (x 53 to 64, y 0 to 38, and x 24 to 30, y 10 to 38), the round simple kind of Image 2.
- The long carpet from the lower left corner to the royal door: {carpet}. Beside it cream stone with one dark band, as now.
"""

I_FIRST = """THE GAME OF THIS ROOM: GUARD THE SLEEPING KING. On each of the two boards a little king sleeps in his bed in the middle of the squares. Chess pieces of the other side threaten him along the lines of the board, and the pawns roll shields into these lines so that he can sleep on.
- The boards (right: x 25 to 100, y 60 to 100; left: x 13 to 49, y 53 to 73): the same number and size of squares, {squares}, close to each other in brightness so that the pieces stand out; every square one smooth slab with soft edges; flush with the floor. The brown squares stay where they are and become walnut; the dark bars on them become flat brass rails let into the floor.
- The two BEDS (right x 64-72 y 55-74, left x 37-42 y 48-58), the stars of the picture: a short plump four-poster on a round mahogany base with one broad gold ring; four fat turned posts with gold balls; a soft domed canopy of claret velvet with a gold fringe and one gold crown on top; a fat cream pillow and a tufted claret quilt with a cream fur edge. The same size and place. In it, tucked in up to the collar, a little turned chess KING lies on his back, his eyes closed in two happy little curves; he wears a floppy nightcap with one round white pompom, pulled over his small gold crown so that its gold points peep out below; no fur on the cap. Right: an ebony king with an orange cap; left: an ivory king with a teal cap. Both are fast asleep.
- The six SHIELD CARTS, which look like purple armchairs now (right: x 47-52 y 66-76, x 56-59 y 58-65, x 94-100 y 76-88; left: x 32-35 y 57-64, x 46-49 y 54-60, x 32-35 y 51-56): a low mahogany cart on four fat brass wheels that stand on the rail; upright on it one big broad SHIELD, as tall as a pawn, round at the shoulders and softly pointed at the foot: tufted claret velvet in a thick rounded gold rim with one big gold crown in the middle. It is a shield, not a chair: no seat, no arms, no push bar. Behind it on the cart stands one small plain chess piece of the bed's own colour, its head showing over the shield. The same size and places.
- The ATTACKERS, new in the picture, big glossy chess pieces, half again as tall as a pawn, plain turned shapes with a grim little frown. Right board, ivory: a rook (x 38, y 83), a bishop (x 60, y 90) and a knight (x 82, y 88). Left board, ebony: a rook (x 18, y 63) and a bishop (x 22, y 58).
- There are exactly THREE soft red beams of light, low over the squares, each a straight line. First: from the ivory rook to the nearest shield (x 49, y 73), where it ENDS on the velvet with a few sparks; behind the shield there is no beam. Second: from the ivory bishop up to the foot of the right bed (x 66, y 73), a line that is still open. Third: from the ebony rook to the nearest shield (x 33, y 61), where it ends in the same way. The knight and the ebony bishop send no beam.
- At play: a charcoal pawn leans with all its weight against the side of the front cart on the right (x 49, y 73) and rolls it along its rail; another charcoal pawn has its arms round the foot of the ivory knight and drags it away; on the left one cream pawn pushes the cart at x 33, y 61, another tiptoes past the bed with a mitten before its face."""


def first(walls, carpet, squares):
    return "\n".join([
        HEAD.format(**INDOORS), LOOK_W, LIGHT_W, ROOM_W.format(walls=walls, carpet=carpet),
        I_FIRST.format(squares=squares), "", PAWNS.replace("like those in Image 2, ", "as in Image 2, "), "",
        NOT.format(stone="bare block walls; evening or night; ").replace("a yellow or brown cast", "a yellow, orange or brown cast"),
    ])


FIRST = {
    "I3": first(
        "smooth warm white panels, each in one thick mahogany frame with a single gold line, over a plain mahogany wainscot",
        "emerald green velvet pile with a few small gold crowns and a gold border",
        "cream stone and soft sage-green stone"),
    "I4": first(
        "royal blue lacquered panels with thick rounded edges and a single gold line, the colour of the cupboards in Image 2 but seen in full daylight, over a plain mahogany wainscot",
        "claret velvet pile with a few small gold crowns and a gold border",
        "cream stone and soft slate-blue stone"),
}

# --- the list --------------------------------------------------------------------------------------------------------

SHAPE = "Landscape widescreen format, 16:9."
NOW = {
    "A": "Early_MG_A_ParadeCourt", "C": "Early_MG_C_MoatDrawbridge", "D": "Early_MG_D_PortcullisCourt",
    "B": "Mid_MG_B_RepairWing", "F": "Mid_MG_F_ClockworkBallroom", "H": "Late_MG_H_KingsChessHall",
    "E": "Mid_MG_E_RoyalLibrary", "G": "Late_MG_G_RoyalProcession", "I": "Late_MG_I_KingsBedchamber", "J": "Mid_MG_J_PalaceLaundry",
}
LOOK = {**dict.fromkeys("BFH", "look21"), **dict.fromkeys("EGIJ", "look24"), **dict.fromkeys("ACD", "look11")}
ORDERS = {**FIRST, **COURT_21, **COURT_24, **COURT_1}


def main():
    os.makedirs(os.path.join(HERE, "prompts"), exist_ok=True)
    jobs = {}
    for name, text in ORDERS.items():
        with open(os.path.join(HERE, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(text.strip() + "\n")
        look = "look_wardrobe" if name in FIRST else LOOK[name[0]]
        job = {"prompt": f"prompts/{name}.txt", "refs": [f"ref/{NOW[name[0]]}.jpg", f"ref/{look}.jpg"], "shape": SHAPE}
        jobs[name] = job
        if name in FIRST:  # two takes, the better one is shown
            jobs[name + "x"] = job
        print(name, len(text))
    with open(os.path.join(HERE, "jobs.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(jobs, f, indent=1)
        f.write("\n")


if __name__ == "__main__":
    main()
