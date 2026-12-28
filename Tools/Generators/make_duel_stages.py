# The stages of the loading screens, made from nothing but numbers (no outside picture): the two lit ones behind the players (ours warm,
# theirs a blue evening), a plain wall and a chessboard floor seen as VersusStage's camera sees its pawns so that they stand on it; and
# the hall a Sword Fight piece is chosen in (PickHall), its floor seen by PickStage's camera, a leaning column of light behind.
#   python3 Tools/Generators/make_duel_stages.py Assets/Resources/Backdrops
import sys, numpy as np
from PIL import Image, ImageFilter
OUT, S = (1920, 1080), 2                 # drawn twice as large and shrunk
W, H = OUT[0] * S, OUT[1] * S
# VersusStage: field of view 24, eye 2.2 and aim .5 pawn heights up, a pawn 160 of 720 pixels tall
FOV, EYE, AIM = np.radians(24), 2.2, .5
DIST = 720 / (2 * np.tan(FOV / 2) * 160)
WALL, SQUARE = 5.4, .56                  # how far behind the pawns the wall stands, a square's side
def noise(w, h, sx, sy, seed):
    r = np.random.default_rng(seed)
    small = (r.random((max(2, int(h / sy) + 2), max(2, int(w / sx) + 2))) * 255).astype(np.uint8)
    return np.asarray(Image.fromarray(small).resize((w, h), Image.BICUBIC)).astype(np.float32) / 255
def wood(size, seed):                    # one long sheet of grain, read by the squares
    ring = noise(size, size, 26, 700, seed) * 2.2 + noise(size, size, 90, 900, seed + 1) * 2.6
    ring -= np.floor(ring)
    line = np.where(ring < .8, ring / .8, (1 - ring) / .2) ** 1.4
    return 1 - .11 * line + .10 * (noise(size, size, 3, 240, seed + 2) - .5)
def hexc(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255
def lin(c): return np.power(c, 2.2)
y, x = np.mgrid[0:H, 0:W].astype(np.float32)
f = H / 2 / np.tan(FOV / 2)
pitch = np.arctan((EYE - AIM) / DIST)
rx, ry, rz = (x + .5 - W / 2) / f, -(y + .5 - H / 2) / f, np.float32(1)
dy, dz = ry * np.cos(pitch) - rz * np.sin(pitch), rz * np.cos(pitch) + ry * np.sin(pitch)
reach = DIST + WALL                      # the wall, straight across
wall = (EYE + dy / dz * reach) > 0
t = np.where(wall, reach / dz, EYE / np.maximum(-dy, 1e-5))
px, pz, py = rx * t, dz * t, EYE + dy * t  # where the ray lands: across, away, up
grain = wood(1024, 3)
def stage(name, centre, light, dark, wall_in, wall_out, floor_gain, mirror):
    across, up = (px - centre) / 6.2, (py - 1.5) / 3.6
    d = np.sqrt(across ** 2 + np.where(up > 0, up * 1.05, up * .55) ** 2)
    k = np.exp(-(d * 1.45) ** 1.7)
    back = lin(hexc(wall_out)) + (lin(hexc(wall_in)) - lin(hexc(wall_out))) * k[..., None]
    back *= (1 - .55 * np.exp(-py / .22))[..., None] * (1 + .05 * (noise(W, H, 420, 420, 21) - .5))[..., None]
    i, j = np.floor(px / SQUARE).astype(int), np.floor((pz - DIST) / SQUARE + .5).astype(int)
    u, v = px / SQUARE - i, (pz - DIST) / SQUARE + .5 - j
    turn = ((i * 7 + j * 13) % 5) * 197
    a, b = ((v * 330 + turn) % 1024).astype(int), ((u * 330 + turn * 3) % 1024).astype(int)
    g = grain[a, b] * (1 + ((i * 31 + j * 17) % 7 - 3) * .022)
    pale = ((i + j) % 2 == 0)[..., None]
    floor = np.where(pale, lin(hexc(light)), lin(hexc(dark))) * (g ** 2)[..., None]
    seam = np.minimum(np.minimum(u, 1 - u) * f / pz * SQUARE, np.minimum(v, 1 - v) * f / pz * SQUARE * EYE / pz)
    floor *= np.clip(.55 + seam / (1.6 * S), .55, 1)[..., None]
    fall = np.exp(-((px - centre * .8) / 5.2) ** 2) * np.exp(-((pz - DIST - 1.2) / 5.2) ** 2)
    floor *= (.20 + floor_gain * fall)[..., None]
    shine = np.exp(-np.maximum(0, reach - pz) / 3.0) * mirror   # the wall's light on the polish, near it
    floor += lin(hexc(wall_in)) * (shine * np.exp(-((px - centre) / 4.4) ** 2))[..., None]
    floor *= (1 - .5 * np.exp(-(reach - pz) / .35))[..., None]
    c = np.where(wall[..., None], back, floor)
    c = np.power(np.clip(c, 0, 1), 1 / 2.2) * 255
    c += np.random.default_rng(9).normal(0, 2.0, (H, W, 1))
    Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).resize(OUT, Image.LANCZOS).save(f'{sys.argv[1]}/{name}.jpg', quality=88, subsampling=0)
stage('DuelWarm', -2.2, 'D9A062', '6E361A', 'F0AE66', '44240F', .98, .20)
stage('DuelNight', 2.2, 'A98C80', '43303A', '66668E', '1A1928', .80, .34)

# ---- the hall of the pick: PickStage's camera (eye 15 back and 3.4 up, aimed 1.58 up, its axis at 640, 341 of the 1280 x 720 stage)
FOCAL, AXIS, BACK, UP, AT = 2069 * W / 1280, (640 * W / 1280, 341 * W / 1280), 15., 3.4, 1.58
FAR, TILE = 15.6, 1.27                   # how far behind the piece the wall stands, a square's side
px1 = W / 1920                           # the mock-up's pixel
def ramp(at, *stops):
    keys = [k for k, _ in stops]
    return np.stack([np.interp(at, keys, [lin(hexc(c))[i] for _, c in stops]) for i in range(3)], -1)
def over(under, colour, alpha): return under + (lin(hexc(colour)) - under) * alpha[..., None]
def lean_mask(x0, x1, soft=.8):          # a band whose sides lean as every plate does: x0 to x1 at the top, 190 further left at the foot
    slide = 190 * (y / H)
    return np.clip((x / px1 - (x0 - slide)) / soft + .5, 0, 1) * np.clip(((x1 - slide) - x / px1) / soft + .5, 0, 1)
def pick_hall():
    v = y / H
    d = np.sqrt(((x / W - .5) / .7) ** 2 + ((v - .34) / .9) ** 2)
    c = ramp(d, (0, 'A05A22'), (.58, '4A260F'), (1, '241207'))
    column = ramp(v, (0, 'FFD98A'), (.24, 'F0A63A'), (.48, 'B8641F'), (.8, '5A2E10'))
    m = lean_mask(640, 1470)[..., None]
    c = c + (column - c) * m
    c = over(c, 'FFE9B8', lean_mask(610, 626))
    c = over(c, 'FFE9B8', lean_mask(1484, 1492) * .7)
    tilt = np.arctan((UP - AT) / BACK)
    rx, ry = (x + .5 - AXIS[0]) / FOCAL, -(y + .5 - AXIS[1]) / FOCAL
    dy, dz = ry * np.cos(tilt) - np.sin(tilt), np.cos(tilt) + ry * np.sin(tilt)
    t = UP / np.maximum(-dy, 1e-5)
    fx, fz = rx * t, dz * t - BACK
    on = (dy < 0) & (fz < FAR)
    i, j = np.floor(fx / TILE).astype(int), np.floor(fz / TILE + .5).astype(int)
    u, w = fx / TILE - i, fz / TILE + .5 - j
    turn = ((i * 7 + j * 13) % 5) * 197
    a, b = ((w * 520 + turn) % 1024).astype(int), ((u * 520 + turn * 3) % 1024).astype(int)
    g = grain[a, b] * (1 + ((i * 31 + j * 17) % 7 - 3) * .022)
    floor = np.where(((i + j) % 2 == 0)[..., None], lin(hexc('D8A25E')), lin(hexc('7E4020'))) * (g ** 2)[..., None]
    depth = np.maximum(fz + BACK, 1)
    seam = np.minimum(np.minimum(u, 1 - u) * FOCAL / depth * TILE, np.minimum(w, 1 - w) * FOCAL / depth * TILE * UP / depth)
    floor *= np.clip(.55 + seam / (1.6 * S), .55, 1)[..., None]
    pool = np.exp(-(fx / 3.6) ** 2 - ((fz + .4) / 3.4) ** 2)
    floor *= (.20 + .95 * pool)[..., None]
    lit = lean_mask(640, 1470, 60) * np.interp(v, (.33, .34, .74, 1), (0, .50, .20, 0))    # the column's light, lying on the floor
    floor = floor * (1 + 1.5 * lit)[..., None] + lin(hexc('FFB24E')) * (lit * .16)[..., None]
    c = np.where(on[..., None], floor, c)
    glow = np.exp(-((x / px1 - 960) / 620) ** 2 - ((y / px1 - 478) / 95) ** 2)
    c = over(c, 'FFC468', glow * .40)                                                     # where the wall meets the floor
    dark = '1E0E05'
    c = over(c, dark, np.interp(x / W, (0, .22, .34, .66, .76, 1), (.66, .30, 0, 0, .60, .86)))
    c = over(c, dark, np.interp(v, (.62, .92, 1), (0, .84, .92)))
    c = np.power(np.clip(c, 0, 1), 1 / 2.2) * 255 + np.random.default_rng(5).normal(0, 1.6, (H, W, 1))
    Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).resize(OUT, Image.LANCZOS).save(f'{sys.argv[1]}/PickHall.jpg', quality=88, subsampling=0)
pick_hall()
