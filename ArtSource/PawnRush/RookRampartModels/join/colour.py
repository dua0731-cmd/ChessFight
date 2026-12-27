"""The generated pieces' colours brought to the ones dy asked for (12-24: "살짝 더 흰색이나 회색에 가까웠으면 좋겠어. 지금은 너무 노란색이야"): the pictures' own light and dark
stay, only the hue and the strength of the colour change. No picture is painted here."""

import numpy as np
from ground import linear, srgb8

LUM = np.array([0.2126, 0.7152, 0.0722], np.float32)
STONE = "DDD4C0"  # what the stones' middle becomes: white leaning to grey, a breath of ivory (the round's light and grade bring back more of it)
FLOOR = "CEC6B3"  # the floors': the same stone a step darker, as where people walk; under the open sky it shines the brightest of all
WOOD = "AC7452"  # every timber's: as bright and as orange beside the stone as in the concept, so that a ladder stands out from its wall
MANE = "E3A97C"  # the great knight's mane: in the game's light the honey it was ordered in; its block was ordered in every timber's brown
ROOF = "3C66B0"  # the gatehouse's shingles: the banners' blue, a little quieter than in the concept
ROOK = "8391B5"  # the garrison's own rooks, which move (drill rooks, defenders, the crane's): the blue of the roofs in stone, so that what moves is told from what stands
BOARD = ("ECE8DE", "654B39")  # the drill square's light and dark slabs
IRON = 0.11  # from where on a spot of the gate has too much blue against its red to be stone: its iron, and the dark plate behind the portcullis
ROCK, LEAF = "977661", "4C703E"  # the cliffs round the castle and the bushes beyond the river: the concept's, taken back through the game's light and grade
KEEP = 0.22  # how much of a spot's own difference in hue stays
SEAMS = 0.5  # how dark the seams between the stones stay (a power of their own dark). The game lays its shade over the painted one: in Unity they came out
# half as bright as the concept's (12-25)
# the hue of a seam against its stone's: a third as brown as the concept's (1.22, 0.92, 0.72), as our stone is greyer: more of it looks orange
BROWN = np.array([1.08, 0.975, 0.9], np.float32)


def of(code):
    return linear(np.array([int(code[i : i + 2], 16) for i in (0, 2, 4)], np.float32))


def toward(pic, code, keep=KEEP, contrast=1.0, seams=1.0, brown=False, iron=None):
    """pic: (h, w, 3) sRGB bytes -> the same with its middle at `code`. seams: SEAMS for what is laid of stones; brown: with the concept's hue in the seams;
    iron: IRON for a piece that has some: it stays as dark as it is"""
    c = linear(pic)
    lum = c @ LUM
    used = lum > 0.004  # the empty ground of the picture
    mid = np.median(lum[used])
    hue = c / np.maximum(lum, 1e-5)[..., None]
    own = np.median(hue[used], 0)
    to = of(code)
    k = (np.maximum(lum, 1e-5) / mid) ** contrast
    hue = (1 + keep * (hue / own - 1)).clip(0.6, 1.6)
    if seams < 1:
        stone = used * (np.clip((iron - c[..., 2] / np.maximum(c[..., 0], 1e-5)) / 0.03, 0, 1) if iron else 1.0)  # the empty ground stays black (light.whole)
        if brown:
            deep = (stone * np.clip((1 - k) / 0.5, 0, 1))[..., None]
            hue = hue * (1 - deep) + BROWN * (LUM @ to) / (LUM @ (BROWN * to)) * deep
        k = np.where(k < 1, k ** (1 - (1 - seams) * stone), k)
    return srgb8(to * k[..., None] * hue)


def calmer(pic, keep=0.63, light=1.0):
    """less strong colours (keep: how much of their strength stays), iron stays grey"""
    c = linear(pic)
    lum = (c @ LUM)[..., None]
    return srgb8((lum + (c - lum) * keep) * light)


def shingles(pic, code=ROOF):
    """the blue of a roof brought to one quieter blue, its timber to every timber's brown"""
    c = pic.astype(np.float32)
    blue = (c[..., 2] - c[..., 0]) / np.maximum(c.max(-1), 1)
    k = np.clip((blue - 0.1) / 0.2, 0, 1)[..., None]
    lum = linear(pic) @ LUM
    mid = np.median(lum[(blue > 0.3) & (lum > 0.004)])
    slate = srgb8(of(code) * (lum / mid)[..., None])
    return (timber(pic, contrast=0.4) * (1 - k) + slate * k + 0.5).astype(np.uint8)  # the ring under its eaves carries patches of painted light


def eaves(pic, relief):
    """a roof's normal picture without its relief where the colour picture shows wood: the ring under the eaves is a smooth roll, its relief was only patches"""
    k = relief.shape[0]
    c = pic[: pic.shape[0] // k * k].reshape(k, pic.shape[0] // k, k, pic.shape[1] // k, 3).mean((1, 3))
    strong = (c.max(-1) - c.min(-1)) / np.maximum(c.max(-1), 1)
    wood = (np.clip((strong - 0.3) / 0.25, 0, 1) * (c[..., 0] > c[..., 2]))[..., None]
    return (relief * (1 - wood) + np.float32([128, 128, 255]) * wood + 0.5).astype(np.uint8)


def carved(pic, mane=MANE):
    """the great knight: the brown block and its honey mane, each brought to its own; told apart by their hue"""
    c = linear(pic)
    k = np.clip((c[..., 1] / np.maximum(c[..., 0], 1e-5) - 0.24) / 0.04, 0, 1)
    return (timber(pic, only=k < 0.5) * (1 - k[..., None]) + timber(pic, mane, only=k > 0.5) * k[..., None] + 0.5).astype(np.uint8)


def timber(pic, code=WOOD, contrast=1.0, only=True):
    """wood brought to one brown, the iron on it left grey: told apart by how strong the colour is (blue shingles are no wood). only: the spots whose middle
    becomes `code`"""
    c = pic.astype(np.float32)
    strong = (c.max(-1) - c.min(-1)) / np.maximum(c.max(-1), 1)
    k = np.clip((strong - 0.3) / 0.25, 0, 1)[..., None]
    wood = (strong > 0.55) & (c[..., 0] > c[..., 2]) & only
    lum = linear(pic) @ LUM
    mid = np.median(lum[wood & (lum > 0.004)])
    brown = srgb8(of(code) * ((lum / mid) ** contrast)[..., None])
    return (calmer(pic, 0.5) * (1 - k) + brown * k + 0.5).astype(np.uint8)
