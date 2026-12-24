"""The model-sheet orders for the pieces of the chosen wardrobe (B, "Mahogany and Crimson"): one object a picture, on a plain ground, for the 3D generator.

    python pieces.py <folder> [trial | first | second | third | sheets | views | <piece> ...]     writes <folder>/prompts/<piece>.txt and <folder>/jobs.json;
                                                                ../../RookRampartModels/concept/paint.py hands them to Codex

"trial" (also when nothing is named) is the three pieces of 2026-12-24. The user chose the same way for the rest that morning: "first" is its clothes, hats
and small machines (../PLAN.md 5.1), "second" the parts of the walls and of the big machines (5.2), "sheets" the materials of the big flat faces, "third"
what was still missing once everything stood in the grey box (5.4), "views" what the windows look out on.
The folder also needs ref/: hall.png and wall.png (the pictures the user chose from: B_hall, B_wall of orders.py) and finish.png (the same as in orders.py).
Every piece is ordered twice (_a, _b); the better one goes on. A trial of three pieces (the user, 2026-12-24: only a test first, made in 3D on the PC
itself): a tall piece of furniture, a robe on its stand, a small thing of gold and cloth. The picture decides most of a model, so: the whole object,
three-quarter view from slightly above, flat light, nothing thin, nothing loose, no pattern.
"""

import json
import math
import os
import sys

HEAD = """A model sheet picture for a 3D modeller: ONE single object of a palace room in a cheerful party game, alone on a {back} background.

Images 1 and 2 are finished pictures of the room, the royal robing room of a chess palace. The object is a part of exactly this room: same design, same materials, same colours.
Image 3 is another place in the same game. Use it for the finish and nothing else: how soft, big, clean and rounded every form is.

"""

# The 3D generator cuts the object out of its background first and takes pale faces for background too (../PLAN.md 3.1), so whatever has ivory cloth, porcelain
# or pearls on it is painted on blue-grey.
WHITE, SLATE = "pure white", "plain, even, medium blue-grey (#7F8FA3)"

LONG_LENS = "A very long lens, almost no perspective. The whole object is in the picture with a margin of a tenth of the picture all round.\n"
QUARTER = "CAMERA: from the front, turned about twenty-five degrees to the side, and from slightly above. " + LONG_LENS
FROM_ABOVE = "CAMERA: from the front, turned about twenty-five degrees to the side, and from above by about twenty-five degrees. " + LONG_LENS
NECK = "- At the top a plain ivory neck cap with one small round knob, as on the tailor's busts in image 1. No head, no crown, no hands.\n"
BARE = "It is one thick solid mass, closed underneath. No stand and no hanger: below the hem there is nothing.\n"
BOOTS = "- Below it two short, thick, straight black legs close together, in two plain black round-toed boots.\n"
OFF_BOOTS = "No stand and no hanger: below the boots there is nothing.\n"
CUSHION = """- One thick, plump, square cushion of crimson velvet with soft round corners and one short, thick, simple gold tassel at each of its four corners; it lies flat, and what lies on it has sunk into its middle a little.
"""
SHAFT = "- From the right a short, straight piece of a thick round golden shaft runs level into the side of the head, with one thick golden collar of two round rings where it meets it. The shaft is cut off straight.\n"
TASSEL = "- Under the head hangs one short, thick, simple golden tassel, one solid piece, not single threads.\n"
SIDEWAYS = "CAMERA: from the side, so that the shaft points to the right and a little toward the viewer, and from slightly above. " + LONG_LENS
GOLD = "the gold plain, warm and only a little shiny, about #D9A640"
VELVET = "the velvet one deep crimson, about #8C1730, matt and even"
IVORY = "the ivory cloth warm and matt, about #F0E6D8"
WOOD = "The wood is one warm red-brown, about #853427, with a very faint broad grain"
UPRIGHT = "CAMERA: from the front, turned about fifteen degrees to the side, and from the height of its middle. " + LONG_LENS
FLAT = (
    "CAMERA: from in front and above, looking down on it by about fifty degrees, so that its whole outline and the thickness of its near edge can be seen. "
    + LONG_LENS
)

TRIAL = {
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

# The first nineteen of the rest: clothes, hats and small machines. The sizes are the game's (PLAN.md 5.1). Portrait, landscape or square as the piece is.
FIRST = {
    "gown": (
        "Portrait format, 2:3.",
        """THE OBJECT: the queen's state gown, one of the white ball gowns of image 2, alone. It is three and a half metres high.
- A short, smooth, close-fitting bodice, and at each shoulder one big round puffed sleeve like a soft ball. No arms.
- One broad smooth sash of crimson velvet lies across the bodice from one shoulder to the opposite hip.
- From a narrow waist the skirt opens into one big, full, heavy bell with seven or eight big soft upright folds. Its hem is one thick rounded edge, level all round.
"""
        + NECK
        + BARE
        + QUARTER,
        f"The whole gown is ivory: {IVORY}; {VELVET}.",
        SLATE,
    ),
    "robe": (
        "Portrait format, 2:3.",
        """THE OBJECT: the bishop's state robe, one of the long ivory robes with a golden band of images 1 and 2, alone. It is three and a half metres high.
- One long, plain, heavy robe like a narrow smooth bell from the shoulders to the hem, with a few big soft upright folds. No sleeves, no arms.
- One thick, round, turned-down golden collar. From it one very broad plain golden band runs down the middle of the front to the hem.
"""
        + NECK
        + BARE
        + QUARTER,
        f"The robe is ivory: {IVORY}; {GOLD}.",
        SLATE,
    ),
    "uniform": (
        "Portrait format, 2:3.",
        """THE OBJECT: the knight's parade uniform, one of the black uniforms with golden shoulders of images 1 and 2, alone. It is three and a half metres high.
- A black double-breasted coat, narrow at the waist and a little wider at the hem, which ends halfway down; on its front two rows of three big round gold buttons and a short standing collar.
- On each shoulder one thick golden epaulette: a rounded plate whose fringe is one solid rounded roll, not single threads.
- One broad smooth crimson sash across the chest from one shoulder to the opposite hip.
- Two straight thick black sleeves hang down, a little away from the body, each with one broad golden cuff.
"""
        + BOOTS
        + NECK
        + OFF_BOOTS
        + QUARTER,
        f"The coat is near black, about #2B2930, matt and even; {GOLD}; the sash one deep crimson, about #8C1730.",
        SLATE,
    ),
    "coat": (
        "Portrait format, 2:3.",
        """THE OBJECT: the rook's state coat, one of the red coats with white battlements of image 2, alone. It is three and a half metres high.
- One thick, straight, smooth coat of crimson velvet, as round and plain as a small tower, a little wider at the foot. No sleeves, no arms, no buttons.
- At the shoulders one broad thick ivory band goes all round and stands out in front of the velvet; its lower edge is cut into broad blunt battlements like those of a chess rook.
- At the hem a second ivory band just like it, its upper edge cut into the same broad battlements.
"""
        + BOOTS
        + NECK
        + OFF_BOOTS
        + QUARTER,
        f"The coat is crimson: {VELVET}; {IVORY}; the boots near black, about #2B2930.",
        SLATE,
    ),
    "pearl_crown": (
        "Square format, 1:1.",
        "THE OBJECT: the queen's crown on its cushion, the one with the white pearls at the upper right of the middle bay of image 2, alone. Together they are one metre and a half high.\n"
        + CUSHION
        + """- On it one plain gold crown, about two thirds as wide as the cushion: a broad smooth ring with one thick round edge along its foot, and on it eight short, thick, rounded points all round, every one with one big round white pearl on its tip. No cross. The crown is open at the top; its inside is plain gold as well.
"""
        + FROM_ABOVE,
        f"On the cushion {VELVET}; {GOLD}; the pearls smooth and white, about #F5F1EA.",
        SLATE,
    ),
    "mitre": (
        "Portrait format, 2:3.",
        "THE OBJECT: the bishop's mitre on its cushion, the one at the top of the middle bay of image 2, alone. Together they are one metre and eighty centimetres high.\n"
        + CUSHION
        + """- On it one bishop's mitre: two tall, thick, softly bulging ivory leaves, one in front and one behind, joined at the sides, each rising to one blunt point. One broad plain golden band runs round its foot, one broad golden band up the middle of the front leaf, and one thick golden edge along the rim of both leaves.
"""
        + FROM_ABOVE,
        f"On the cushion {VELVET}; {IVORY}; {GOLD}.",
        SLATE,
    ),
    "helmet": (
        "Portrait format, 2:3.",
        """THE OBJECT: the knight's parade helmet on its stand, the one with the golden horse's head at the upper left of image 1, alone. It is two metres high.
- The stand: one thick round flat black foot and one short thick black post.
- On it a round closed helmet of plain grey steel with one thick golden edge round the neck; its visor is shut and has three short broad dark slots.
- Over the top and the back of the helmet lies one noble golden horse's head, as calm and proud as the knight of a fine chess set: a long straight nose, two upright ears, the mouth shut, and a short thick mane of five rounded blocks down to the back of the neck.
"""
        + QUARTER,
        f"On the horse's head {GOLD}; the steel plain and matt, about #9AA0A6; the stand near black, about #2B2930.",
        WHITE,
    ),
    "hat_box": (
        "Square format, 1:1.",
        """THE OBJECT: one round hat box, the big one in the middle at the front of image 1, alone and without the post it stands on. It is one metre and sixty centimetres wide and one metre high.
- A plain drum with straight upright sides, covered with crimson velvet.
- A lid of the same velvet, perfectly flat and level on top, with nothing on it.
- One thick plain golden ring round the edge of the lid, level with its top, and one round the foot of the box.
- On the front, just under the golden ring, one plain oval golden knob.
The box is shut and stands straight. It is perfectly round.
"""
        + FROM_ABOVE,
        f"Box and lid are crimson: {VELVET}; {GOLD}.",
        WHITE,
    ),
    "great_crown": (
        "Landscape format, 3:2.",
        """THE OBJECT: one giant royal crown, alone, in the same design as the golden crowns round the tops of the pillars in images 1 and 2. It is six metres wide and three metres high: a person can stand inside it.
- One broad, thick, smooth golden ring, a little more than half as high as the whole crown, with one thick rounded edge along its foot and one along its top.
- On the ring stand eight short, thick, blunt points at even distances all round, every one with one round golden ball on its tip. No cross.
- Round the middle of the ring, under the gaps between the points, eight big round crimson stones, each in a plain thick golden setting.
- The crown is an open ring: there is nothing in it and nothing under it, no cap, no cushion, no bows across. Its inside is a plain smooth golden wall.
"""
        + FROM_ABOVE,
        f"All of it is gold: {GOLD}; the stones smooth and deep crimson, about #8C1730.",
        WHITE,
    ),
    "tiara": (
        "Landscape format, 3:2.",
        """THE OBJECT: one giant royal tiara that stands upright on its foot, alone. It is four metres wide, two metres and twenty centimetres high and only about forty centimetres thick: one thick flat plate of plain gold with rounded edges, straight and not curved, the same in front and behind.
- Its foot is one straight thick bar from end to end.
- Over the foot it rises in clear steps from both ends to the middle: at either end one long low part, a little less than a quarter of the whole width and less than a quarter of the whole height; next to it one narrow shoulder, half as high as the whole; and in the middle one broad tall part, a third of the whole width. The low ends are flat and level on top; the shoulders and the middle part have softly rounded tops.
- One big round white pearl sits on the top of the middle part, a smaller one on each shoulder, and none on the low ends.
- In the middle part one big oval crimson stone in a plain thick golden setting, on each shoulder one small round one.
CAMERA: from the front, turned about twenty degrees to the side, and from slightly above. """
        + LONG_LENS,
        f"All of it is gold: {GOLD}; the stones smooth and deep crimson, about #8C1730; the pearls smooth and white, about #F5F1EA.",
        SLATE,
    ),
    "earring": (
        "Portrait format, 2:3.",
        """THE OBJECT: one giant drop of a royal earring, alone, as it hangs. It is one metre wide and one metre and seventy centimetres high.
- One big, perfectly round ball of deep crimson stone, smooth and solid, not see-through.
- Over it a plain golden cap like a small bell, which holds the upper third of the ball.
- On the cap one short thick golden post, and on that one thick, round, closed golden ring.
- At the lowest point of the ball one small round golden knob.
"""
        + QUARTER,
        f"The stone is deep crimson, about #8C1730; {GOLD}.",
        WHITE,
    ),
    "staff_orb": (
        "Portrait format, 2:3.",
        """THE OBJECT: one end of the queen's great staff, alone. The staff lies level, like the hand of a clock. This end is one metre and eighty centimetres high.
- The head is one big, perfectly round ball of deep crimson enamel, half as high as the whole object, with one broad plain golden band round its middle and one from side to side over its top.
"""
        + SHAFT
        + """- On the top of the ball stands one thick, plain, upright golden cross with short blunt arms.
"""
        + TASSEL
        + SIDEWAYS,
        f"The enamel is deep crimson, about #8C1730, smooth and solid; {GOLD}.",
        WHITE,
    ),
    "staff_crown": (
        "Portrait format, 2:3.",
        """THE OBJECT: the other end of the queen's great staff, alone. The staff lies level, like the hand of a clock. This end is one metre and eighty centimetres high.
- The head is one big, perfectly round, crimson stone, a little less than half as high as the whole object, in a plain thick golden setting.
"""
        + SHAFT
        + """- On the top of the stone sits one small golden crown: a broad smooth ring with five thick, blunt, upright points.
"""
        + TASSEL
        + SIDEWAYS,
        f"The stone is deep crimson, about #8C1730, smooth and solid; {GOLD}.",
        WHITE,
    ),
    "iron": (
        "Landscape format, 3:2.",
        """THE OBJECT: one giant old royal flat iron, alone. It is five metres long, two metres and sixty centimetres wide and three metres high to the top of its handle.
- Seen from above its sides are straight and parallel along four fifths of its length; only then it narrows to one short, broad, blunt point at BOTH ends. The two ends are exactly alike: it has no back.
- At the bottom one thick plate of polished grey steel.
- On it one heavy, plain, nearly black body with the same outline and upright sides, a little less than three quarters as high as the whole iron, flat on top, with one broad plain golden band round its foot.
- On the top stand two short thick golden posts, and on them, along the iron, lies one thick round handle of red-brown mahogany with one golden ring at either end.
No cable, no holes, no steam, no dial.
"""
        + QUARTER,
        f"The steel is plain, about #A7ACB2; the body near black, about #2B2930; {GOLD}; the wood red-brown, about #853427.",
        WHITE,
    ),
    "scent_bottle": (
        "Portrait format, 2:3.",
        """THE OBJECT: one giant royal scent bottle, alone. It is three metres and a half high.
- A tall flask of smooth, solid ivory porcelain, not see-through, with eight broad flat upright sides and rounded shoulders that draw in to a short thick neck.
- One broad plain golden band round its foot and one round its shoulders.
- On the neck one thick round golden head with one small golden ball on top. From the head one thick, straight golden nozzle points level forward, a little farther than the belly of the flask reaches, and is a little wider at its mouth.
No hose, no rubber ball, no label.
CAMERA: from the side, so that the nozzle points to the left and a little toward the viewer, and from slightly above. """
        + LONG_LENS,
        f"The porcelain is a warm ivory, about #F0E6D8, smooth and only a little shiny; {GOLD}.",
        SLATE,
    ),
    "scent_bulb": (
        "Portrait format, 2:3.",
        """THE OBJECT: the squeeze bulb of a giant royal scent bottle, alone, as it hangs. It is one metre and thirty centimetres wide and two metres and twenty centimetres high.
- One plump, smooth, egg-shaped ball covered with crimson velvet.
- On its upper end one thick plain golden cap with one short thick golden stub.
- From its lower end hangs one short, thick, simple golden tassel, one solid piece, not single threads.
"""
        + QUARTER,
        f"The ball is crimson: {VELVET}; {GOLD}.",
        WHITE,
    ),
    "rack": (
        "Landscape format, 3:2.",
        """THE OBJECT: one low rolling clothes trolley of the robing room, alone. It is one metre and ninety centimetres long, one metre and sixty centimetres high and eighty centimetres deep.
- At the bottom one thick board of red-brown mahogany on four thick, plain, round golden wheels.
- At either end one thick mahogany post, and across them at the top one thick round golden rail.
- On the rail, from post to post, hang six short royal robes pressed so close together that they are one solid block: crimson, ivory, black, crimson, ivory, black. Each is one thick rounded slab; their hems end just above the board, all at one height.
No gaps, no hangers standing out.
"""
        + QUARTER,
        f"On the crimson robes {VELVET}; {IVORY}; the black cloth about #2B2930; {GOLD}; the wood red-brown, about #853427.",
        SLATE,
    ),
    "floor_cushion": (
        "Square format, 1:1.",
        """THE OBJECT: one big round floor cushion, the one at the front right of image 1, alone. It is three metres and twenty centimetres wide and ninety centimetres high.
- One plump, round, flat-bottomed cushion of crimson velvet, with one round golden button sunk into the middle of its top and a few big soft folds that run to it.
- Round its widest line one thick plain golden cord, and on the front two short, thick, simple golden tassels hanging from it.
"""
        + FROM_ABOVE,
        f"The cushion is crimson: {VELVET}; {GOLD}.",
        WHITE,
    ),
    "curtain": (
        "Portrait format, 2:3.",
        """THE OBJECT: the drawn curtains of the arched niche over the balcony in image 2, alone, without the wall and without the gown. They are five metres and twenty centimetres wide, seven metres and forty centimetres high and half a metre deep.
- At the top one half-round head of crimson velvet, its big soft folds spread like a fan. Along its lower edge hang three broad swags of golden cloth, with one round golden knob at either end of each.
- Under it, left and right, one heavy crimson curtain. Each is drawn to its own side, is held a third of the way up by one thick golden band, and falls from there straight to the floor. Each is one thick mass with four or five big soft folds.
- Between the two curtains the opening is empty: the plain background shows through it.
No arch of stone, no wall, no window, no dress.
CAMERA: straight from the front, at the height of the middle. """
        + LONG_LENS,
        f"The curtains are crimson: {VELVET}; the golden cloth matt and warm, about #D9A640.",
        WHITE,
    ),
}

# The second lot: the parts the walls, the ceiling and the big machines are built of (PLAN.md 5.2). Rules put them in their places, straighten them and lengthen
# their plain stretches, so every part has a plain stretch, and nothing on it says where it stands.
SECOND = {
    "door": (
        "Portrait format, 2:3.",
        """THE OBJECT: one single cupboard door of the lowest storey of image 2, alone: taken off, shut and upright. It is two metres wide, four metres high and thirty centimetres thick, all of thick polished red-brown mahogany.
- One broad flat frame with softly rounded edges goes all round it, on every side as wide as a sixth of the door.
- Inside the frame one deep plain step all round, and in the middle one big, plain, flat panel that rises again as high as the frame.
- On the right side of the frame, at half the door's height, one big, plain, round golden knob on a short thick neck.
No hinges, no keyhole, no second door. Its back is plain and flat.
"""
        + QUARTER,
        f"{WOOD}; {GOLD}.",
    ),
    "pillar": (
        "Portrait format, 2:3.",
        """THE OBJECT: one short pillar in the design of the big square mahogany pillars of images 1 and 2, alone, without the golden crown. It is one metre and a half wide and deep and four metres and a half high, all of thick polished red-brown mahogany.
- At the foot one square base of two broad plain steps.
- On it one thick, plain, square shaft, perfectly straight and upright, everywhere equally wide, its four edges softly rounded, its four faces flat and empty.
- At the top one square head of two broad plain steps, each standing out a little farther than the one below it, and flat on top.
No crown, no gold, no panels, no carving.
"""
        + QUARTER,
        f"{WOOD}.",
    ),
    "baluster": (
        "Portrait format, 2:3.",
        """THE OBJECT: one single baluster of the balcony railing of image 2, alone, without the rail. It is ninety centimetres high and thirty-five centimetres wide: one thick piece of polished red-brown mahogany, perfectly round seen from above, shaped like the body of a chess pawn.
- At the foot one thick, flat, round disc.
- On it one full round belly, widest a third of the way up, which draws in to one short thick neck.
- Round the neck one thick round ring, and at the top one thick, flat, round disc like the one at the foot.
Nothing on it is thin. No rail, no floor, no second baluster.
"""
        + QUARTER,
        f"{WOOD}.",
    ),
    "newel": (
        "Portrait format, 2:3.",
        """THE OBJECT: one post of the balcony railing of image 2, alone: the thick square one with the ball on top that stands over every pillar. It is one metre and eighty centimetres high and sixty centimetres wide, all of thick polished red-brown mahogany.
- One thick, plain, square post with softly rounded edges and flat empty faces, with one plain broader step round its foot.
- On it one thick, plain, square cap that stands out a little on all four sides.
- On the cap one short, thick, round neck, and on that one big, smooth, perfectly round mahogany ball, nearly as wide as the post.
No railing, no balusters, no gold.
"""
        + QUARTER,
        f"{WOOD}.",
    ),
    "beam": (
        "Landscape format, 3:2.",
        """THE OBJECT: one straight piece of the heavy mahogany beam that runs under the balcony, over the wardrobes, in image 2, alone, cut off straight and flat at both ends. It is three metres long, one metre and a half high and one metre and twenty centimetres deep, all of thick polished red-brown mahogany.
- The lower half is one broad, plain, flat, upright board.
- Over it lie two thick plain boards, one on the other, each with a softly rounded front edge. Each stands out in front a good deal farther than what is below it. The upper one is flat and level on top.
Its profile is the same from end to end, and its back is one flat upright face. No crown, no balusters, no gold.
CAMERA: from the front, turned about thirty-five degrees to the side, so that the profile can be seen at the cut end, and from the height of its middle. """
        + LONG_LENS,
        f"{WOOD}.",
    ),
    "window": (
        "Portrait format, 2:3.",
        """THE OBJECT: the mahogany frame of the big arched window in the middle of image 2, alone, without the glass and without the ivory stone round it. It is five metres and twenty centimetres wide, seven metres and forty centimetres high and half a metre deep.
- One thick outer frame with softly rounded edges: straight at the foot and at both sides, one full half circle at the top.
- One level bar across it where the half circle begins. Below that bar two upright bars and two level bars, which make nine equal fields.
- In the half circle one smaller half circle on the middle of the level bar, and three short straight bars from it to the outer frame, like the spokes of half a wheel.
- All bars are square, straight and equally thick, each half as thick as the outer frame.
- Every field between the bars is an empty hole: the plain background shows through it. No glass, no sky, no trees.
"""
        + UPRIGHT,
        f"{WOOD}.",
    ),
    "arch": (
        "Portrait format, 2:3.",
        """THE OBJECT: the ivory stone surround of the big arched window in the middle of image 2, alone, without the window in it. It is six metres and sixty centimetres wide, eight metres and twenty centimetres high and seventy centimetres deep.
- Left and right one broad, flat, plain, upright strip of ivory stone, with one thick, plain, square block at its foot and one where the arch begins.
- On them one broad, flat, plain arch, a full half circle, as wide as the strips.
- In the middle of the arch, at its top, one thick plain keystone like a wedge, which stands out a little in front and above.
- Inside it there is nothing: one single big opening from the ground up to the arch, through which the plain background shows. No sill, no bar across the foot, no window, no curtain, no wall.
"""
        + UPRIGHT,
        "The stone is one warm ivory, about #EBDCC8, matt and even.",
        SLATE,
    ),
    "rosette": (
        "Square format, 1:1.",
        """THE OBJECT: one golden flower of the ceiling of images 1 and 2, alone, turned to the viewer. It is one metre and a half wide and forty centimetres thick.
- One thick, round, golden disc with a rounded edge.
- On it one open flower of eight broad, plump, rounded petals, all alike, that fill the disc to its edge. The grooves between the petals are broad and shallow.
- In the middle one big, round, golden button.
Its back is flat.
CAMERA: from the front, turned about twenty degrees to the side and a little from above. """
        + LONG_LENS,
        f"All of it is gold: {GOLD}.",
    ),
    "chandelier_stem": (
        "Portrait format, 2:3.",
        """THE OBJECT: the middle stem of one of the golden chandeliers of images 1 and 2, alone, WITHOUT its arms, its candles and its chain. It is three metres high and ninety centimetres wide, all of plain gold and perfectly round seen from above. From the top down:
- one thick, closed, round ring to hang it by;
- one thick, smooth, upright stem with two thick round collars;
- one big, smooth, round body like a flattened ball, the widest part, with one broad plain band round its widest line;
- under it one smaller round knob, and at the lowest point one small ball.
No arms, no holes for arms, no cups, no candles.
CAMERA: from the front, at the height of its middle. """
        + LONG_LENS,
        f"All of it is gold: {GOLD}.",
    ),
    "chandelier_arm": (
        "Square format, 1:1.",
        """THE OBJECT: one single arm of one of the golden chandeliers of images 1 and 2, alone, with its candle. It is one metre and a half long and one metre and a half high.
- One thick, smooth, round golden arm, everywhere equally thick. At the left it begins level and is cut off straight; it sinks in one soft, broad bow and rises at the right until it stands upright.
- On its upright end one broad, thick, round golden dish with a rounded edge, and on the dish one short, thick golden cup.
- In the cup stands one thick, smooth, plain ivory candle with a rounded top, a third as high as the whole object. No wick, no flame, no light, no wax running down.
No second arm, no stem.
CAMERA: exactly from the side, so that the whole bow of the arm can be seen, and from slightly above. """
        + LONG_LENS,
        f"On the arm, the dish and the cup {GOLD}; the candle a warm ivory, about #F0E6D8, matt.",
        SLATE,
    ),
    "chest": (
        "Square format, 1:1.",
        """THE OBJECT: one giant open jewelry chest on its base, the one in the middle at the front of image 1, alone, completely EMPTY and WITHOUT its lid. It is seven metres wide, ten metres long and eight metres and a half high.
- The lower half is its base: one plain block of mahogany, a little narrower and shorter than the chest that stands on it, with one thick plain step round its foot and one round its top.
- The upper half is the chest: one long, straight-sided box with thick walls of polished red-brown mahogany.
- Along the whole upper edge of its walls lies one broad, thick, plain golden rim.
- Broad, flat, plain golden bands run straight down the outside of the walls from the rim to the foot of the box: three on each long side, two on each short side.
- It is open at the top and lined with smooth, plain ivory cloth. Its inner floor is flat and empty and lies high: the walls stand only a little over it, by a seventh of the whole height.
- In the middle of each short side the wall is cut down to that inner floor: one straight opening, nearly half as wide as the side. The golden rim runs down both edges of it.
No lid, no hinges, no lock, no feet, no jewels, nothing in it.
CAMERA: from one of its short sides, turned about thirty-five degrees, and from above by about twenty-five degrees, so that one short side, one long side and the inner floor can be seen. """
        + LONG_LENS,
        f"{WOOD}; {GOLD}; {IVORY}.",
        SLATE,
    ),
    "chest_lid": (
        "Landscape format, 3:2.",
        """THE OBJECT: the lid of one of the giant jewelry chests of image 1, one of the crimson lids with the golden edge that stand open at the left, alone and turned upside down: it lies on its round back like a cradle, its open side up. It is nine metres long, seven metres wide and two metres and a half deep.
- It is one long half barrel with thick walls. Its two ends are closed by flat, upright, half-round walls.
- Outside it is covered with crimson velvet, with two broad, plain golden bands across its round back.
- All along its edge, which lies level at the top, goes one broad, thick, plain golden rim.
- Inside it is lined with smooth ivory satin: one deep, plain, empty hollow.
No hinges, no lock, no feet, nothing in it.
CAMERA: from one of its long sides, turned about twenty-five degrees, and from above by about thirty degrees, so that its round outside and its hollow inside can both be seen. """
        + LONG_LENS,
        f"Outside {VELVET}; {GOLD}; inside {IVORY}.",
        SLATE,
    ),
    "lattice": (
        "Landscape format, 3:2.",
        """THE OBJECT: one low partition from the inside of the big travelling trunk at the right of image 1, alone. It is five metres wide, one metre and thirty centimetres high and thirty centimetres thick, and one can look through it.
- At the top one thick, round, straight golden rod from end to end, with one round golden knob at either end.
- From it hang six broad, thick, straight straps of crimson leather at even distances, one of them at either end.
- Two such straps run level across them from end to end, one along the foot and one halfway up. Where two straps cross sits one flat round golden stud.
- Between the straps are square empty holes, twice as wide as a strap: the plain background shows through them.
No buckles, no cloth, no trunk.
"""
        + UPRIGHT,
        f"The leather is one deep crimson, about #8C1730, matt and even; {GOLD}.",
    ),
    "ring": (
        "Square format, 1:1.",
        """THE OBJECT: one giant golden ring, a royal finger ring that stands upright on its edge, alone. It is two metres and a half high, and its band is forty centimetres broad.
- One plain, thick, perfectly round golden band, smooth inside and softly rounded outside. Its round hole is three quarters as wide as the whole ring, and the plain background shows through it.
- Into the outside of the band eight round crimson stones are sunk at even distances all round, level with the gold: none of them stands out.
- At its highest point sits one low, plain, round golden cup, a seventh as wide as the ring, and empty.
No big stone, no claws, no cushion.
CAMERA: from the front, turned about thirty-five degrees to the side, so that the hole and the outside of the band can both be seen, and from slightly above. """
        + LONG_LENS,
        f"On the band and the cup {GOLD}; the stones smooth and deep crimson, about #8C1730.",
    ),
    "scepter_head": (
        "Landscape format, 3:2.",
        """THE OBJECT: the thick end of a giant royal scepter, like the golden and crimson scepter that lies on the chest at the right of image 1, alone. It lies perfectly level, is four metres long and two metres thick.
- At its left end one big, smooth, perfectly round ball of crimson enamel, with one broad, flat, plain golden band that runs round it from top to bottom, over its outermost point.
- Beside the ball one thick golden collar of two round rings.
- From the collar to the right one straight round shaft, three quarters as thick as the ball and everywhere equally thick: crimson enamel with six straight, broad, flat golden ribs along it at even distances all round. At the right it is cut off straight.
No knob, no cross, no crown, no pearls.
"""
        + SIDEWAYS,
        f"The enamel is deep crimson, about #8C1730, smooth and solid; {GOLD}.",
    ),
    "scepter_shaft": (
        "Landscape format, 3:2.",
        """THE OBJECT: one straight piece from the middle of a giant royal scepter, like the golden and crimson scepter that lies on the chest at the right of image 1, alone. It lies perfectly level, is four metres long and one metre and a half thick, perfectly round and everywhere equally thick.
- It is of crimson enamel, with six straight, broad, flat golden ribs along its whole length at even distances all round.
- Round its middle one broad, plain golden sleeve, a quarter as long as the whole piece, that stands out only a little. Into the sleeve six big oval crimson stones are sunk all round, level with the gold.
- At either end one thick golden ring that stands out only a little. Both ends are cut off straight and flat.
No ball, no knob, no crown, no pearls.
CAMERA: from the side, turned about twenty-five degrees, so that one of its cut ends can be seen, and from slightly above. """
        + LONG_LENS,
        f"The enamel and the stones are deep crimson, about #8C1730, smooth and solid; {GOLD}.",
    ),
    "shear_blade": (
        "Landscape format, 3:2.",
        """Image 4 is the exact outline of the object, seen straight from above. Keep to its proportions.

THE OBJECT: one single blade of a giant pair of royal tailor's shears, alone, WITHOUT its handle, without the screw and without the second blade. It lies flat. It is five metres long, one metre and thirty centimetres wide and forty centimetres thick: one thick, heavy, simple plate of polished grey steel, level on top.
- The long side at the bottom of image 4 is the cutting edge: perfectly straight, with one broad, flat, shallow bevel along it from end to end.
- The long side at the top of image 4 is the back: thick and softly rounded, with one broad, plain golden band along it from end to end, level with the steel.
- The left end is cut off straight. The right end is broad and blunt with softly rounded corners: it is NOT a point.
No hole, no writing, no pattern.
"""
        + FLAT,
        f"The steel is plain and only a little shiny, about #A7ACB2; {GOLD}.",
    ),
    "shear_handle": (
        "Landscape format, 3:2.",
        """Image 4 is the exact outline of the object, seen straight from above. Keep to its proportions: the white spot in it is a hole.

THE OBJECT: one single handle of a giant pair of royal tailor's shears, alone, WITHOUT its blade, without the screw and without the second handle. It lies flat. It is six metres long, two metres and sixty centimetres wide and forty centimetres thick: one thick, heavy, smooth plate of plain gold, everywhere equally thick, level on top, with softly rounded edges.
- From the left one straight broad arm that grows wider to the right. Its left end is cut off straight.
- At the right it becomes one big oval finger loop: one very thick, smooth, flat ring round one oval hole. The plain background shows through the hole.
No stones, no pattern, no cloth.
"""
        + FLAT,
        f"All of it is gold: {GOLD}.",
    ),
    "shear_screw": (
        "Square format, 1:1.",
        """THE OBJECT: the round plate over the screw of a giant pair of royal tailor's shears, alone. It lies flat. It is six metres wide, half a metre thick and perfectly round, like a low stage.
- One thick, flat, round golden plate with one thick rounded edge.
- In its top one broad ring of crimson enamel, halfway between the edge and the middle, level with the gold.
- In the middle one low, broad, round screw head of polished grey steel, a fifth as wide as the plate, with one broad straight slot across it.
The whole top is flat and level: nothing on it stands up. No blades, no handles.
"""
        + FROM_ABOVE,
        f"On the plate {GOLD}; the enamel deep crimson, about #8C1730; the steel plain, about #A7ACB2.",
    ),
    "hanger": (
        "Landscape format, 3:2.",
        """THE OBJECT: one single clothes hanger of the golden rails of image 2, alone. It is one metre and sixty centimetres wide, one metre and ten centimetres high and twenty centimetres thick.
- One thick, smooth, softly bent shoulder bar of polished red-brown mahogany that falls a little to both sides, with one thick rounded golden cap at either end.
- On its middle one thick golden collar, and from that one thick, smooth, round golden hook rises and bends over to one side, open like the hook of a question mark.
No lower bar, no clothes, no rail.
CAMERA: from the front, turned about fifteen degrees to the side, and from slightly above. """
        + LONG_LENS,
        f"{WOOD}; {GOLD}.",
    ),
    "rail_hub": (
        "Portrait format, 2:3.",
        """THE OBJECT: the head of the tall golden post that carries one giant round clothes rail, alone and cut off below. It is four metres high and two metres and forty centimetres wide, all of plain gold.
- One thick, straight, smooth, round post, nearly half as thick as the whole object is wide. At the foot it is cut off straight.
- Not far under its top one broad, round hub, a little thicker than the post, between two thick round rings.
- From the hub four short, thick, round golden stubs go out level in four directions, like a cross. Each is cut off straight.
- On the top of the post one short thick neck and one big, smooth, round golden ball.
No rail, no hooks, no chains, no clothes.
"""
        + QUARTER,
        f"All of it is gold: {GOLD}.",
    ),
    "closet": (
        "Landscape format, 3:2.",
        """THE OBJECT: the wide, low, open doorway of a built-in mahogany closet, in the design of the wardrobe wall of image 2, alone. It is five metres and twenty centimetres wide, two metres and a half high and forty centimetres deep.
- Left and right one thick, plain, square mahogany post with one broader plain step at its foot.
- Across them one straight, plain mahogany board, a little less high than the posts are wide, with a softly rounded front edge that stands out a little in front of the posts.
- Along the inner edge of both posts and of the board one thick, plain, round golden moulding.
- Between the posts there is nothing: one single wide opening down to the ground, through which the plain background shows. No doors, no crown, no back wall, no floor, no clothes.
"""
        + UPRIGHT,
        f"{WOOD}; {GOLD}.",
    ),
    "ladder": (
        "Square format, 1:1.",
        """THE OBJECT: one short, wide wooden ladder that stands upright, alone. It is two metres and forty centimetres wide, just as high, and twenty-five centimetres thick.
- Left and right one thick, plain, square post of polished red-brown mahogany with softly rounded edges, cut off flat at the top and at the foot.
- Between them five straight, very thick, round golden rungs at even distances, the lowest just over the foot and the highest just under the top.
- Between the rungs there is nothing: the plain background shows through.
"""
        + UPRIGHT,
        f"{WOOD}; {GOLD}.",
    ),
    "stand": (
        "Portrait format, 2:3.",
        """THE OBJECT: one turned mahogany stand, the one that carries the big hat box in the middle at the front of image 1, alone, WITHOUT the hat box. It is three metres high and one metre and thirty centimetres wide at the foot, perfectly round seen from above, all of thick polished red-brown mahogany.
- At the foot one broad, thick, round base of two plain steps.
- On it one thick, straight, smooth, round post, everywhere equally thick, with one thick round collar near its foot and one near its top.
- On top one thick, flat, round plate, nearly as wide as the base and level on top. Nothing stands on it.
"""
        + QUARTER,
        f"{WOOD}.",
    ),
    "lamp_post": (
        "Portrait format, 2:3.",
        """THE OBJECT: one short golden lamp post of image 1, one of those that carry a green ball, alone and WITHOUT the ball. It is one metre and twenty centimetres high and forty-five centimetres wide, all of plain gold and perfectly round seen from above.
- At the foot one thick round base of two plain steps.
- On it one thick, smooth, round post with one thick round ring round its middle.
- On top one broad, thick, round golden dish with a rounded edge, hollow like a shallow bowl and empty.
No ball, no lamp, no light, no stones.
"""
        + QUARTER,
        f"All of it is gold: {GOLD}.",
    ),
}

# What was still missing once the parts stood in the grey box (PLAN.md 5.4). The maids are people, but of the plainest kind: a pawn in a dress; the user wants no
# Tripo in this room, so they are tried in local 3D like the rest.
THIRD = {
    "maid": (
        "Portrait format, 2:3.",
        """THE OBJECT: one of the two tall maids at the far end of image 1, alone. She is a calm, dignified maid of the palace, made as plainly as one big smooth chess pawn, and sixteen metres high.
- One big, smooth, perfectly round white head like a ball, with two plain upright oval black eyes and nothing else: no mouth, no nose, no hair, no ears. On top of it one low white frilled maid's band of a few thick round scallops, from side to side.
- Under the head one thick round white collar of big soft scallops.
- One long, plain, near-black dress: a narrow waist, and from it one full smooth bell down to the ground with a few big soft upright folds. No feet to be seen. At each shoulder one round puffed black sleeve.
- In front one broad white apron from the collar to just above the hem, with one thick scalloped edge.
- Two short thick arms in black sleeves, each with one broad white cuff and one hand like a plain white ball. Both arms are bent and held well away from the body, so that there is air between the arms and the dress. The one hand is stretched out far in front of the middle of her chest, as if it carried a tall bottle on its palm; the other is held out beside it, a little lower, half as far to the front and well out to the side. Both hands are EMPTY.
She stands upright and still. One solid piece, flat underneath.
"""
        + QUARTER,
        "The dress is near black, about #2B2930, matt and even; head, collar, apron, cuffs and hands a warm white, about #F0E6D8. No gold, no red.",
        SLATE,
    ),
    "wrinkle": (
        "Landscape format, 3:2.",
        """THE OBJECT: one single soft wrinkle of a heavy ivory satin cloth, alone: one long, low, thick fold that lies on the ground like a small smooth hill. It is two metres long, eighty centimetres wide and forty-five centimetres high.
- Seen from its end it is one broad round hill: it rises softly from the ground on both long sides to one rounded top that runs level from end to end.
- Along it, from end to end, run two or three big, soft, shallow creases that wander a little, as when a cloth has been pushed together by hand.
- Both short ends are cut off straight, upright and flat. Its underside is flat. It is one solid mass: no thin edge of cloth, nothing round it.
"""
        + FROM_ABOVE,
        f"All of it is ivory: {IVORY}.",
        SLATE,
    ),
    "dress": (
        "Portrait format, 2:3.",
        """THE OBJECT: the queen's state gown of image 2, taken off and laid out flat on its back, alone. It is eighteen metres wide and twenty-two metres long, and as flat as a carpet: one thick smooth cloth with softly rounded edges.
- At the top of the picture the bodice, short, smooth and close, a quarter of the whole length: a wide scooped neckline, and at each shoulder one big round puffed sleeve spread out to its side, gathered at its end by one plain golden band.
- One broad smooth sash of crimson velvet lies across the bodice from one shoulder to the opposite hip.
- From the narrow waist the skirt opens at once to the full width and then runs straight down to the bottom of the picture: it takes three quarters of the whole length and is as broad at the top as at the hem. It is smooth and almost plain: only eight very shallow, broad, soft folds fan out from the waist to the hem.
- Along the straight level hem one broad plain golden band.
No person in it, no stand, no hanger, no table under it, no pattern, no lace.
CAMERA: exactly from straight above, the hem level at the bottom, the neckline at the top. No perspective at all. The whole gown is in the picture with a margin of a twentieth of the picture all round.
""",
        f"The whole gown is ivory: {IVORY}; the sash one deep crimson, about #8C1730; {GOLD}.",
        SLATE,
    ),
}

# What covers the big flat faces: one material fills a picture from edge to edge, and rules cut seamless tiles out of it.
SHEETS = {
    "sheet_mahogany": "polished red-brown mahogany, one warm red-brown, about #853427, with a very faint, broad, soft grain that runs level from the left edge to the right. The picture shows two metres by two metres of one big board, without a joint.",
    "sheet_velvet": "crimson velvet, one deep crimson, about #8C1730, matt, with a very soft, faint, broad mottling where the pile lies a little this way and that. No folds, no buttons. The picture shows two metres by two metres.",
    "sheet_satin": "smooth ivory cloth, the lining of the open chests in image 1, one warm ivory, about #F0E6D8, matt, with a very soft, faint, broad mottling. No folds, no buttons, no threads. The picture shows two metres by two metres.",
    "sheet_plaster": "the plain ivory wall between the windows of image 2, one warm ivory, about #E6D8C3, matt, with a very soft, faint, broad mottling, as of smooth plaster painted by hand. The picture shows four metres by four metres.",
    "sheet_marble_cream": "the light stone of the chequered floor of image 1: smooth cream marble, about #EADCCB, only a little shiny, with a few very faint, soft, broad veins that are only a little darker. The picture shows four metres by four metres of one big slab, without a joint.",
    "sheet_marble_red": "the dark stone of the chequered floor of image 1: smooth red-brown marble, about #7A2A2C, only a little shiny, with a few very faint, soft, broad veins that are only a little lighter. The picture shows four metres by four metres of one big slab, without a joint.",
}

SHEET_HEAD = """A flat material sheet for a palace room in a cheerful party game: ONE single material fills the whole picture from edge to edge, seen exactly straight from the front.

Images 1 and 2 are finished pictures of the room. The material belongs to exactly this room: same colour, same finish.
Image 3 is another place in the same game. Use it for the finish and nothing else: how soft and clean every surface is.

THE MATERIAL: """

TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game: big clean shapes, softly rounded edges, smooth faces, clear joints between the parts. {stuff}

LIGHT: soft white light from everywhere, as under a bright overcast sky. No lamp, no sun and no cast shadows: every side is bright and shows its true colour, only the seams and the undersides are a little darker. No bright highlights on the gold.

RULES
- Nothing else in the picture: no floor, no wall, no room, no shadow on the ground, no other object, no person.
- No text, no numbers, no arrows, no frame, no second view of the object.
- No pores, no scratches, no carving, no pattern, no thin loose parts. Not photorealistic.
"""

SHEET_TAIL = """

LIGHT: perfectly even from edge to edge: no lamp, no bright middle, no dark corners, no shadows, no reflections.

RULES
- Nothing but the material: no object, no edge, no joint, no frame, no border, no text.
- Nothing that catches the eye, so that nobody sees it repeat: no knot, no stain, no single strong line.
- Soft, calm, broad shapes as in a stylized 3D game. Not a photograph, no noise, no fine lines.
"""

VIEWS = {
    "view_park": "On the left a group of three or four big round trees rises to a third of the picture; toward the right the trees get lower and farther away. Three big, soft, round white clouds, the biggest one on the right in the upper half.",
    "view_lake": "A low, even row of round trees, and in front of it, only at the very bottom, one narrow calm strip of light blue water. Four soft round white clouds of different sizes, most of them on the left.",
}

VIEW_HEAD = """A background picture for a cheerful party game: what can be seen through the big arched window in the middle of image 2, alone, WITHOUT the window: no frame, no bars, no wall, no curtain.

Images 1 and 2 are finished pictures of the room it belongs to. Same style, same colours, the same kind of sky and trees as behind the windows of image 2.
Image 3 is another place in the same game. Use it for the finish and nothing else: how soft, big, clean and rounded every form is.

THE PICTURE: a clear, bright morning over the park of the palace, seen straight ahead from an upper floor.
- The sky fills the upper three quarters: one clean, light, warm blue, a little paler toward the bottom.
- At the bottom a soft hedge of big, round, plain tree tops in light fresh green, in two or three rows, the farther ones paler.
- """

VIEW_TAIL = """

RULES
- Big, simple, soft shapes as in a stylized 3D game. No single leaves, no trunks, no haze, no rays of light, no sun in the picture.
- Nothing else: no castle, no houses, no people, no birds, no flowers, no text, no frame, no border.
- Bright and even from edge to edge; the left and the right edge as calm as the rest, because the picture is cut into pieces and hung behind many windows.
"""

# The two arms of the shears must fit the shape the game judges, so their orders come with that shape: the outlines of RoyalWardrobeRules.Shears.cs, (along the
# arm, away from the seam) in metres; "hole" is cut out of the rest.
OUTLINES = {
    "shear_blade": {"parts": [[(2.7, 0.03), (2.7, 1.3), (7.6, 1.0), (7.6, 0.03)]]},
    "shear_handle": {
        "parts": [[(2.7, 0.05), (2.7, 1.05), (5.7, 1.85), (6.9, 0.05)], ("oval", 6.9, 1.35, 1.7, 1.3)],
        "hole": ("oval", 6.9, 1.35, 0.85, 0.5),
    },
}


def outline(path, parts, hole=None):
    """A flat black picture of a shape on white, its seam side down."""
    from PIL import Image, ImageDraw

    def points(part):
        if part[0] != "oval":
            return part
        _, x, y, a, b = part
        return [(x + a * math.cos(t * math.pi / 60), y + b * math.sin(t * math.pi / 60)) for t in range(120)]

    drawn = [points(p) for p in parts]
    xs, ys = [x for p in drawn for x, _ in p], [y for p in drawn for _, y in p]
    wide, high = 1536, 1024
    scale = min(wide * 0.8 / (max(xs) - min(xs)), high * 0.8 / (max(ys) - min(ys)))
    left, foot = wide / 2 - scale * (max(xs) + min(xs)) / 2, high / 2 + scale * (max(ys) + min(ys)) / 2
    picture = Image.new("RGB", (wide * 2, high * 2), "white")
    pen = ImageDraw.Draw(picture)
    for shape, colour in [(p, "black") for p in drawn] + ([(points(hole), "white")] if hole else []):
        pen.polygon([(2 * (left + scale * x), 2 * (foot - scale * y)) for x, y in shape], fill=colour)
    picture.resize((wide, high)).save(path)


if __name__ == "__main__":
    folder, names = sys.argv[1], sys.argv[2:] or ["trial"]
    lots = {"trial": TRIAL, "first": FIRST, "second": SECOND, "third": THIRD, "sheets": SHEETS, "views": VIEWS}
    everything = {**TRIAL, **FIRST, **SECOND, **THIRD}
    for sub in ("prompts", "ref"):
        os.makedirs(os.path.join(folder, sub), exist_ok=True)
    jobs = {}
    for name in [n for lot in names for n in lots.get(lot, [lot])]:
        refs = ["ref/hall.png", "ref/wall.png", "ref/finish.png"]
        if name in SHEETS:
            shape, order = "Square format, 1:1.", SHEET_HEAD + SHEETS[name] + SHEET_TAIL
        elif name in VIEWS:
            shape, order = "Landscape format, 3:2.", VIEW_HEAD + VIEWS[name] + VIEW_TAIL
        else:
            shape, text, stuff, *back = everything[name]
            order = HEAD.format(back=back[0] if back else WHITE) + text + TAIL.format(stuff=stuff)
        if name in OUTLINES:
            refs.append(f"ref/{name}.png")
            outline(os.path.join(folder, refs[-1]), **OUTLINES[name])
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(order)
        for take in "ab":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}.txt", "refs": refs, "shape": shape}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
