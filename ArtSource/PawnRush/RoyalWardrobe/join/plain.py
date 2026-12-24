"""What has no model (yet): the grey box's own shapes, each in one plain colour of the picked concept. For a trial that is to be judged as a whole room before
every piece is made; a model that comes later hides its grey pieces and with them their plain colour (place.hidden).

COLOURS   sRGB, how polished, how much of it is metal in the game
of(name)  the colours of a grey piece: of its first material and of its second one; None: it keeps the grey box's own (the cues above all)
"""

import re

import tone as C

COLOURS = dict(
    gold=(C.STUFF["gold"], 0.55),
    crimson=(C.STUFF["crimson"], 0.08),
    wood=(C.STUFF["wood"], 0.38),
    ivory=(C.STUFF["ivory"], 0.12),
    black=(C.STUFF["black"], 0.14),
    pearl=((244, 236, 224), 0.6),
    steel=((158, 162, 168), 0.5),
)

# patterns that fit a whole name but for a number at its end; the first that fits counts
PLAIN = [
    ("Cue .*|RW perfume mist", None),
    ("RW hall maid", ("ivory", "black")),
    ("RW hall maid stool", "wood"),
    ("RW rack maid", "black"),
    ("RW rack maid head", "ivory"),
    ("RW garment rack body", "crimson"),
    ("RW rack rail", "gold"),
    ("RW hat box (rim|ribbon|bow)", "gold"),
    ("RW hat box [WE] ?\\d* (stand)", "wood"),
    ("RW hat box [WE] ?\\d* (foot)", "gold"),
    ("RW hat box [WE] ?\\d*( box)?", "crimson"),
    ("RW scepter (rib|ring|orb ring)", "gold"),
    ("RW scepter (shaft|orb|gem)", "crimson"),
    ("RW ring wall( \\d+)? cushion", "crimson"),
    ("RW ring wall( \\d+)? pearl", "pearl"),
    ("RW ring wall( \\d+)? wing [WE]", "wood"),
    ("RW ring .*", "gold"),
    ("RW staff (hub jewel|jewel|orb)", "crimson"),
    ("RW staff .*", "gold"),
    ("RW tiara gem", "crimson"),
    ("RW tiara pearl", "pearl"),
    ("RW tiara .*", "gold"),
    ("Climb ladder \\d-\\d", "crimson"),
    ("RW trunk (divider roll|end strap)", "gold"),
    ("RW trunk divider.*", "crimson"),
    ("RW earring ball", "crimson"),
    ("RW earring .*", "gold"),
    ("RW shears screw post", "wood"),
    ("RW shears screw head", "steel"),
    ("RW shears .*", "gold"),
    ("RW ironing board( nose| cover)", "ivory"),
    ("RW ironing board bar", "gold"),
    ("RW ironing board.*", "wood"),
    ("RW ridge body", "ivory"),
    ("RW iron (body|nose)", "black"),
    ("RW iron sole", "steel"),
    ("RW iron handle", "wood"),
    ("RW iron handle post", "gold"),
    ("RW robe rail \\d+ (bar|spoke|hub)", "gold"),
    ("RW hanger shelf", "crimson"),
    ("RW hanger .*", "gold"),
    ("RW cape (ermine|collar end|collar|hem)", "ivory"),
    ("RW cape clasp", "gold"),
    ("RW cape.*", "crimson"),
    ("RW gown (sash|bow|bow knot)", "crimson"),
    ("RW gown .*", "ivory"),
    ("RW perfume bottle", ("ivory", "gold")),
    ("RW perfume bulb", ("crimson", "gold")),
]
_all = [(re.compile("(?:%s)( \\d+)?" % p), c) for p, c in PLAIN]


def of(name):
    for p, c in _all:
        if p.fullmatch(name):
            return (c, c) if isinstance(c, str) else c
    return None
