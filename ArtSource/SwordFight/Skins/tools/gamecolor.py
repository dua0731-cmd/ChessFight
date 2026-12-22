# Sword skins Set1: the painted surface (colour, metal, polish, how much it reflects) as the colour, metal and smoothness of
# Unity's Lit. Used by build_skin.py; needs numpy only.
import numpy as np
SHARE = .8          # how much of a white studio's reflection the game's surroundings are taken to give
MATT = 1.35         # how much brighter they light a matt surface than a mirror shows them (measured: game_check.py, painted / game)
def step(x, a, b): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
def linear(c): return np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)
def srgb(c): return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
def lit(albedo, metal, smooth, level):
    """albedo (sRGB) h x w x 3, the others h x w x 1; level is Principled's Specular IOR Level.
    Metal: a full mirror shows the arena's dark horizon and turns nearly black from the player's camera, so bright metal is made
    half a metal and less polished; half of it is then its own colour, lit like everything else.
    The rest: Lit reflects 4 % on everything that is no metal, the painted lacquer, leather and enamel about 1 %, and came out
    grey. So the colour is lowered until colour + reflection is what was painted; where a channel has too little to give
    (black, navy, deep glass), the surface becomes just so much of a metal that it has enough."""
    lin = linear(albedo); w = step(lin.max(-1, keepdims=True), .03, .14) * metal
    total = lin * (metal + MATT * (1 - metal)) + SHARE * .08 * level * (1 - metal)          # what the painted surface sends back
    m = np.maximum(metal * (1 - .5 * w), np.clip(1 - total.min(-1, keepdims=True) / (SHARE * .04), 0, 1))
    c = np.clip((total - SHARE * .04 * (1 - m)) / (m + MATT * .96 * (1 - m)), 0, 1); w = np.maximum(w, 1 - metal)
    return srgb(c).astype(np.float32), m.astype(np.float32), (smooth * (1 - w) + np.minimum(smooth, .60) * w).astype(np.float32)
