"""rm_pouch_shape.py - the pouch's shape at rest, in numbers (R1121, 2026-12-25): what rm_kangaroo_pouch.py draws, what
rm_roo_check.py measures against and what the judged pouch (RoyalMenagerieKangarooTable.cs) is fitted to. The kangaroo's own
frame (+x its left, it faces -Y, z up, metres). Plain numpy.
"""
import math

import numpy as np

CY, HALF_X, BACK_Y, FRONT_Y = -.40, .70, .06, -.94     # the rim's middle line: its plan's middle, half width, ends
RIM_R = .075                     # the rolled rim's radius
RIM_FRONT, RIM_SIDE, RIM_BACK = 1.47, 1.66, 1.97       # the rim's middle line's height, ahead, at the sides, at the belly
FLOOR = 1.05                     # its floor, inside
WALL = .045                      # its thickness
BULGE = 1.05                     # how far the sack swells under its rim
POWER = 2.5                      # its plan: an ellipse squared off a little
LINING = .93                     # the lining's plan against the rim's
SEAT = (0.0, -.42, FLOOR)        # where a rider's feet are


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def plan(phi, k=1.0):
    """The rim's middle line at angle phi (0 straight ahead, + toward its left), scaled k about its middle."""
    c, s = math.cos(phi), math.sin(phi)
    b = (CY - FRONT_Y) if c > 0 else (BACK_Y - CY)
    r = (abs(s / HALF_X) ** POWER + abs(c / b) ** POWER) ** (-1 / POWER)
    return r * s * k, CY - r * c * k


def off_ahead(phi):
    """Degrees from straight ahead, 0 .. 180."""
    return abs(math.degrees((phi + math.pi) % (2 * math.pi) - math.pi))


def rim_height(phi):
    a = off_ahead(phi)
    if a <= 90:
        return RIM_FRONT + (RIM_SIDE - RIM_FRONT) * float(smooth((a - 15) / 75))
    return RIM_SIDE + (RIM_BACK - RIM_SIDE) * float(smooth((a - 90) / 70))


def bowl(h):
    """The lining's plan (against the rim's) at h of the way up from the floor."""
    return LINING * (1 - (1 - np.clip(h, 0, 1)) ** 3.4) ** .5


def depth(q):
    """How deep points q (.., 3) are inside the lining, below the rim's top there (m, 0 outside)."""
    x, y, z = q[..., 0], q[..., 1] - CY, q[..., 2]
    b = np.where(y < 0, CY - FRONT_Y, BACK_Y - CY)
    k = ((np.abs(x) / HALF_X) ** POWER + (np.abs(y) / b) ** POWER) ** (1 / POWER)
    a = np.degrees(np.arctan2(np.abs(x), -y))
    top = np.where(a <= 90, RIM_FRONT + (RIM_SIDE - RIM_FRONT) * smooth((a - 15) / 75), RIM_SIDE + (RIM_BACK - RIM_SIDE) * smooth((a - 90) / 70))
    h = (z - FLOOR) / (top - FLOOR)
    size = np.sqrt(x * x + y * y) / np.maximum(k, 1e-6)
    side = (bowl(h) - k) * size
    return np.where((h > 0) & (z < top), np.maximum(np.minimum(np.minimum(side, z - FLOOR), top - z), 0), 0)
