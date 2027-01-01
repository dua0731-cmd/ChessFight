"""The orders for the concept pictures of the ten mini-games in their section courts (ends of courses 1 and 2).

THE ORDERS IN USE ARE IN places.py (2027-01-01): a grey box of each place (greybox.py) painted over, the way the wardrobe was made. The
paint-overs of the game's screenshots below came before them and are not to be used.

Each of the older pictures is painted over the game's own screenshot (Assets/Resources/Loading/CourseReveal), so a 3D artist can model
from it on the existing plan: nothing the players touch may move. Every game gets two versions, "a" calm and "b" festive.

python orders.py        writes prompts/<name>.txt and jobs.json beside this file (paint.py paints them on dy's PC)
"""

import json
import os

from castle import CASTLES
from grounds import GROUNDS
from places import PLACES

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

# --- the one place to be made first: the court at the end of 1-1, the royal water garden -----------------------------
# dy, 2027-01-01: every map has a mini-game place of its own and one of the mini-games comes up in it at random, so "미니게임에
# 맞춰서 디자인을 생각하면 안 되지". The place belongs to its map; only the machines change with the game. (The sleeping king's
# rooms I1 to I4 before this are dropped: commits 2963aaf6 and 8a79008d.)
# First the place with the game it was photographed with (C), then the same finished picture with the other games put in.

LOOK_G = """THE LOOK IS THAT OF IMAGE 2: three in-game views of the finished ROYAL WATER GARDEN, out of which the players have just run. The courtyard of Image 1 is the last place of that same garden, before the closed gate of the palace, and must look as if the same hands had built it: rose-beige stone in thick blocks with soft worn edges, no two of quite the same tone; round towers with pointed royal blue roofs, gold rims and gold balls; round-topped green trees with thick twisting trunks, full of pink and white blossom; climbing roses; white stone balusters and stone vases overflowing with roses; royal blue silk with a gold crown; inlays of royal blue and white stone with gold; deep blue water; a purple and gold gondola. Do not copy the birds, the black iron fence, the stepping pads in the water or the thin pale blue line.

THIS PLACE SERVES MANY GAMES: different mini-games come up in the same courtyard, and their machines are carried in and out. So the courtyard itself is a GARDEN COURT BEFORE THE PALACE. Its walls, floor, plants and water tell of the garden and the palace, never of the game that happens to stand in it.

KEEP IT SIMPLE: thick, slightly toy-like shapes with soft round edges, few details and each of them big, real materials (stone, silk, painted wood, brushed gold, wet water). Big calm surfaces, no thin filigree, no rows of tiny ornaments. It must never look like a photograph or a sales picture of a real palace; it is a charming place for little chess pieces in a funny game.
"""

LIGHT_G = """THE LIGHT: a clear, sunny morning, deep blue sky with a few big white clouds, warm sun on the stone, soft lilac-blue shadows, fresh clean colours. No yellow or brown cast, no grey haze.
"""

ROOM_G = """THE COURTYARD
- The palace front (x 28 to 100, y 0 to 75) keeps its towers, battlements, windows, balcony and doors at their places. Finished: every stone block a little different in tone, soft worn edges, white corner stones; roofs of thick round royal blue slates with gold rims; navy window panes that mirror a little sky; ivy and climbing roses growing up the feet of the towers.
- Royal door (x 52 to 59, y 42 to 59), closed: dark oak with gold bands under a white stone arch, and on the arch the big gold crown crest of the garden gate in Image 2. Above it the balcony with its three arched windows (x 50 to 59, y 29 to 39), roses hanging over its edge. The orange banner (x 72 to 79, y 14 to 22) and the teal banner (x 40 to 42, y 25 to 29): silk with a gold fringe and a white pawn.
- Left: the garden wall with its arcade of round arches and white balusters (x 0 to 36, y 44 to 62). Climbing roses on its piers, stone vases with roses on top. Through the arches one looks out on the garden: blue water, a purple and gold gondola, cypresses and blossoming trees on the far bank. Over the wall rise a few blossoming trees.
- The royal blue carpet with a gold border runs from the lower left to the two low stone posts with a gold crown (x 38 to 45, y 63 to 69).
- The free floor: large pale rose and cream stone slabs with soft edges, neatly laid in a calm pattern, each a little different in tone; along the foot of the walls one broad border of royal blue and white stone with a thin gold line. No other ornament in the floor, because any game may stand on it.
{rich}"""

RICH_G = {
    "a": "- HOW RICH: the calm version. Architecture and floor stay quiet; flowers only on the arcade, the balcony and the feet of the towers.\n",
    "b": "- HOW RICH: the garden in full bloom. Also: under the tall windows of the palace front stone window boxes overflowing with pink and white roses; on the two big round towers one long royal blue silk banner with a gold crown each; in front of the piers of the left arcade, tight against the wall, clipped box trees in the shape of chess pieces in white stone tubs; garlands of small royal blue and gold pennants high between the battlements. Still clear and tidy, and nothing new on the walkable floor.\n",
}

MACHINES_C = C_GAME.format(
    bridge="thick oak planks in a rounded frame of royal blue painted wood with gold rivets, and in the middle one big gold crown",
    winch="a sturdy oak drum with brass cogs and a crank between two thick cheeks of white stone, each topped like a chess rook")


def garden(version):
    return "\n".join([
        HEAD.format(**OUTDOORS), LOOK_G, LIGHT_G, ROOM_G.format(rich=RICH_G[version]), MACHINES_C, "",
        PAWNS.replace("like those in Image 2, ", ""), "", NOT.format(stone="") + " No arrows.",
    ])


# The same place with another game in it: a correction of the finished picture, never a new painting.
SWAP = """CORRECTION OF A FINISHED PICTURE, for the 3D artists of ChessFight, a light-hearted palace race of little living chess pieces. Image 1 is the FINISHED picture of the garden court before the palace. Different mini-games come up in this same court, and only their machines change. Paint exactly the same picture once more, {task}.

WHAT STAYS, stroke for stroke: the camera and the framing, the sky, the light, the palace front with its towers, roofs, windows, balcony, doors, banners and flowers, the garden wall with its arcade and the garden behind it, every plant, the colour of the stone, the pattern of the floor. Laid over Image 1 all of this must coincide.

WHAT GOES: the whole drawbridge game. The moat with its stone rim and its water is gone, and the same floor slabs run on without a break right up to the foot of the palace wall, with the same border along it. The two raised drawbridges, the four small battlemented towers with their lanterns and chains, the two winches, the ropes with their knots, the blocks, the rails and the gold strokes in the floor, the low stone barrier with the gold ornament at the end of the blue carpet and the two lion heads with their water are gone, and so are the pawns that stood there. Where the drawbridges hid them, the two team doors show again: round white stone arches with a gold keystone, a large one on the right (x 68 to 82, y 51 to 74) and a small one on the left (x 40 to 46, y 45 to 57).
{comes}
NOT ALLOWED: any other change of the place; furniture, plants or steps on the free floor; a yellow or brown cast over the picture; text, letters, numbers, digits, HUD, borders, split pictures; crosses or other religious signs; human people; facets on the pawns' heads; a flat illustration or a photograph."""

COMES = """
WHAT COMES: the machines of another game. Image 2 is a screenshot by the VERY SAME CAMERA in another courtyard: take from it ONLY where the machines stand, how big they are and how many there are; nothing of its stone, its buildings, its floor or its colours. The machines must look as if the workshop that made the winches in Image 1 had made them too: oak, royal blue painted wood, brass and gold, white stone, the same thick rounded shapes.
{game}

{pawns}
"""

MACHINES_D = D_GAME.replace("THE GAME OF THIS COURTYARD: THE CAPSTANS. ", "- ").format(
    capstan="a sturdy oak drum topped like a chess rook, two broad brass bands, turned oak bars with gold caps, on a flat round base of white stone",
    frame="a strong oak beam on two thick white stone brackets, with royal blue painted straps and gold rivets, carrying one big spoked brass pulley wheel")
MACHINES_A = A_GAME.replace("THE GAME OF THIS COURTYARD: PAINT THE CHESS BOARD. ", "- ").replace("(x 18 to 73, y 57 to 100)", "(where it lies in Image 2)").replace(
    "- The right team door (x 70 to 83, y 51 to 72): oak with dark bands and a big gold bar; the left one (x 41 to 46, y 46 to 57) stands open to a bright corridor.",
    "- The right team door: oak with gold bands and a big gold bar, closed; the left one stands open to a bright corridor.").format(
    board="thick slabs of stone with soft bevelled edges, pale blue-grey on the light squares and slate blue on the dark ones, each with four small round inlaid buttons, in a frame of white stone with a slim gold line",
    paint="the light squares with thick glossy cream-white paint, the dark ones with thick glossy blue-black paint, with a soft wavy brushed edge and a few splashes")


def swap(game=None, carpet=""):
    if game is None:
        return SWAP.format(task="with NO game in it: the court stands empty and open", comes="\nNOTHING COMES: the floor is free from wall to wall, sunlit, and the royal blue carpet with its gold border runs on straight to the royal door.\n")
    return SWAP.format(task="with ANOTHER GAME in it", comes=COMES.format(game=f"{game}\n- The royal blue carpet with its gold border: {carpet}.", pawns=PAWNS.replace("like those in Image 2, ", "as in Image 1, ")))


NOW_C = "ref/Early_MG_C_MoatDrawbridge.jpg"
MASTER = "out/W2x.png"   # the finished picture the swaps start from
# name -> (order, pictures); every name can be painted twice (x = the second take)
GARDEN = {
    "W1": (garden("a"), [NOW_C, "ref/look11.jpg"]),
    "W2": (garden("b"), [NOW_C, "ref/look11.jpg"]),
    "WD": (swap(MACHINES_D, "it runs on straight from the lower left to the royal door, as in Image 2"), [MASTER, "ref/Early_MG_D_PortcullisCourt.jpg"]),
    "WA": (swap(MACHINES_A, "it runs from the lower left only to the nearest corner of the board, as in Image 2"), [MASTER, "ref/A_same_camera.jpg"]),
    "W0": (swap(), [MASTER]),
}

# --- the list --------------------------------------------------------------------------------------------------------

SHAPE = "Landscape widescreen format, 16:9."
NOW = {
    "A": "Early_MG_A_ParadeCourt", "C": "Early_MG_C_MoatDrawbridge", "D": "Early_MG_D_PortcullisCourt",
    "B": "Mid_MG_B_RepairWing", "F": "Mid_MG_F_ClockworkBallroom", "H": "Late_MG_H_KingsChessHall",
    "E": "Mid_MG_E_RoyalLibrary", "G": "Late_MG_G_RoyalProcession", "I": "Late_MG_I_KingsBedchamber", "J": "Mid_MG_J_PalaceLaundry",
}
LOOK = {**dict.fromkeys("BFH", "look21"), **dict.fromkeys("EGIJ", "look24"), **dict.fromkeys("ACD", "look11")}
ORDERS = {**COURT_21, **COURT_24, **COURT_1}


def main():
    os.makedirs(os.path.join(HERE, "prompts"), exist_ok=True)
    jobs = {}

    def write(name, text):
        with open(os.path.join(HERE, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(text.strip() + "\n")
        print(name, len(text))

    for name, (text, refs) in {**PLACES, **CASTLES, **GROUNDS}.items():  # the places from their grey boxes, the castles, the grounds: two takes each
        write(name, text)
        jobs[name] = jobs[name + "x"] = {"prompt": f"prompts/{name}.txt", "refs": refs, "shape": SHAPE}
    for name, (text, refs) in GARDEN.items():
        write(name, text)
        jobs[name] = jobs[name + "x"] = {"prompt": f"prompts/{name}.txt", "refs": refs, "shape": SHAPE}
    for name, text in ORDERS.items():
        write(name, text)
        jobs[name] = {"prompt": f"prompts/{name}.txt", "refs": [f"ref/{NOW[name[0]]}.jpg", f"ref/{LOOK[name[0]]}.jpg"], "shape": SHAPE}
    with open(os.path.join(HERE, "jobs.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(jobs, f, indent=1)
        f.write("\n")


if __name__ == "__main__":
    main()
