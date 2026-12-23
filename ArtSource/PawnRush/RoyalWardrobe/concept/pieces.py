"""The model-sheet orders for the pieces of the chosen wardrobe (B, "Mahogany and Crimson"): one object a picture, on a plain ground, for the 3D generator.

    python pieces.py <folder> [trial | first | <piece> ...]     writes <folder>/prompts/<piece>.txt and <folder>/jobs.json;
                                                                ../../RookRampartModels/concept/paint.py hands them to Codex

"trial" (also when nothing is named) is the three pieces of 2026-12-24. "first" is the first nineteen of the rest (../PLAN.md 5.1): written while the user
decides how the rest is made, not painted yet.
The folder also needs ref/: hall.png and wall.png (the pictures the user chose from: B_hall, B_wall of orders.py) and finish.png (the same as in orders.py).
Every piece is ordered twice (_a, _b); the better one goes on. A trial of three pieces (the user, 2026-12-24: only a test first, made in 3D on the PC
itself): a tall piece of furniture, a robe on its stand, a small thing of gold and cloth. The picture decides most of a model, so: the whole object,
three-quarter view from slightly above, flat light, nothing thin, nothing loose, no pattern.
"""

import json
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

TAIL = """
FINISH: chunky, toy-like, stylized 3D as in a real-time party game: big clean shapes, softly rounded edges, smooth faces, clear joints between the parts. {stuff}

LIGHT: soft white light from everywhere, as under a bright overcast sky. No lamp, no sun and no cast shadows: every side is bright and shows its true colour, only the seams and the undersides are a little darker. No bright highlights on the gold.

RULES
- Nothing else in the picture: no floor, no wall, no room, no shadow on the ground, no other object, no person.
- No text, no numbers, no arrows, no frame, no second view of the object.
- No pores, no scratches, no carving, no pattern, no thin loose parts. Not photorealistic.
"""

if __name__ == "__main__":
    folder, names = sys.argv[1], sys.argv[2:] or ["trial"]
    everything = {**TRIAL, **FIRST}
    wanted = [n for name in names for n in {"trial": TRIAL, "first": FIRST}.get(name, [name])]
    os.makedirs(os.path.join(folder, "prompts"), exist_ok=True)
    jobs = {}
    for name in wanted:
        shape, text, stuff, *back = everything[name]
        with open(os.path.join(folder, "prompts", name + ".txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(HEAD.format(back=back[0] if back else WHITE) + text + TAIL.format(stuff=stuff))
        for take in "ab":
            jobs[f"{name}_{take}"] = {"prompt": f"prompts/{name}.txt", "refs": ["ref/hall.png", "ref/wall.png", "ref/finish.png"], "shape": shape}
    with open(os.path.join(folder, "jobs.json"), "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=1)
