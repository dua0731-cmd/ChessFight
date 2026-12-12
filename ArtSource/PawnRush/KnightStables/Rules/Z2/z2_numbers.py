"""Zone 2 of the knight stables (the training ring, the forge stair, the forge roof): every number the rules use.

Copied by hand from the grey box the game builds today (R1064 and the sheet pass), NOT from ../../knight_stables_layout.py,
whose v0.1 numbers differ (forge stair 3 m wide there / 3.5 m here, catwalk z 46-81 / 44-82, a 30 degree roof / the west
slope at 60 degrees). Each name says where it comes from:
  KSB  = Assets/Scripts/PawnRush/KnightStablesBuilder.cs (+ .Devices.cs, .Sheet.cs)
  KST  = KnightStablesTimes (Assets/Scripts/PawnRush/KnightStablesMovers.cs)
Change a number here when the C# changes, then re-run z2_rules.py. Game frame: x east, y up, z north (metres).
"""
import math

# ---------------------------------------------------------------- heights (KSB)
ROOF_Y, EAVE_Y, DITCH_Y = 7.0, 4.1, -2.5
PARAPET = 1.2

# ---------------------------------------------------------------- the yard and the ring, beat 3 (KSB)
RING_X, RING_Z, RING_R, FENCE_H = 0.0, 50.0, 20.0, 1.6
GATE_N, GATE_SE = 110.0, -45.0                      # degrees, the two gates in the fence
# The fence runs over these two arcs (KSB Ring(): Arc(GateN + 20, 360 + GateSE - 5), Arc(GateSE + 5, GateN - 5)),
# in pieces of at most 8 degrees, and skips a piece whose middle is within 0.6 m of the ditch.
FENCE_ARCS = [(GATE_N + 20.0, 360.0 + GATE_SE - 5.0), (GATE_SE + 5.0, GATE_N - 5.0)]
FENCE_STEP_DEG = 8.0
DITCH_X0, DITCH_X1, DITCH_Z0, DITCH_Z1 = -30.0, 30.0, 47.0, 53.5
DITCH_RAMP_X0, DITCH_RAMP_X1, DITCH_RAMP_W = -14.0, -6.0, 2.5   # up the north side, from x -6 (deep end) to -14 (top)
DITCH_POST_STEP = 2.4                               # KSB "KS ditch plank" every 2.4 m from x -29
PAD = 5.0
KN_STEP, KN_TOP, KN_STEP_D, KN_TOP_D, KN_NECK_D = 0.5, 1.0, 3.6, 2.6, 0.7
KN_ART_MAX_D = KN_NECK_D + 0.45                     # the knight's foot and band stay inside this (KSB ChessKnight)
PAD_NORTH = [(-6.0, 56.5), (0.0, 56.5), (6.0, 56.5)]     # KST PadNorth: the knights stand here between rides
PAD_SOUTH = [(0.0, 44.5), (6.0, 44.5), (12.0, 44.5)]     # KST PadSouth
TRAINER = (-12.0, 58.0)
TRAINER_STAND = (1.6, 1.2)                          # KSB "KS trainer's stand": 1.6 square, 1.2 high (a held block)
FLAG_POLE_D, FLAG_POLE_H = 0.1, 3.8                 # KSB Flag(); the cloth is Unity code
YARD = (-30.0, 30.0, 18.0, 82.0)                    # KSB ground "KS yard south/north" (x0, x1, z0, z1), the ditch cut out

# ---------------------------------------------------------------- the east wing: the forge stair and its roof, beat 4 (KSB)
EAST_X0, EAST_X1, WING_Z0, WING_Z1 = 30.0, 40.0, 18.0, 82.0
STAIR_X0, STAIR_X1, STAIR_Z0, STAIR_Z1 = 26.5, 30.0, 24.0, 44.0
STAIR_RAIL_X, STAIR_RAIL_H = STAIR_X0 - 0.1, 1.1
CAT_X0, CAT_X1, CAT_Z0, CAT_Z1 = 34.0, 36.0, 44.0, 82.0
LAND_X0, LAND_Z0, LAND_Z1 = 26.5, 44.0, 47.0
DECK_T = 0.4                                        # KSB Deck(..., .4)
GUTTER_X1 = CAT_X0 - (ROOF_Y - EAVE_Y) / math.tan(math.radians(60.0))   # 32.33: the west roof at 60 degrees
LIP = 1.0
GUTTER_WALLS = [44.0, 56.5, 65.5]
RIDGE_CAP = (CAT_X0, CAT_X1, ROOF_Y - 1.0, ROOF_Y + 0.8, WING_Z0, CAT_Z0)   # x0, x1, y0, y1, z0, z1
CHIM_X, CHIM_W, CHIM_TOP = 36.8, 1.4, 9.5
CHIMNEY_Z = [52.0, 61.0, 70.0]                      # KST ChimneyZ
LADDER_W = 1.0                                      # KSB sweep's ladder: z +-0.5 at each chimney, gutter -> catwalk
FORGE_DOOR = (EAST_X0, 62.0, 2.4, 2.8)              # x of the face, z, width, height (KSB "KS forge door")
ANVIL = (28.6, 64.0, 0.6, 0.9, 1.1)                 # x, z, width (x), height, length (z) (KSB "KS forge anvil")
TROUGH = (-24.0, 30.0, 3.0, 0.9, 1.0)               # KSB "KS yard trough" (zone 1's asset Z1_A06)


def roof_east_y(x):
    """The east slope's height at x (ridge 7 at x 36, eaves 4.1 at x 40)."""
    return ROOF_Y - (ROOF_Y - EAVE_Y) * (x - CAT_X1) / (EAST_X1 - CAT_X1)


# ---------------------------------------------------------------- the assets (pictures in Docs/PawnRush/ConceptArt/
# KnightStablesAssets/Z2_ring_forge): name -> list of (foot x, foot y, foot z, facing (dx, dz), box (w, h, d))
# The box is the size to fit the model to (the judgment box where there is one); the facing is the model's front.
def asset_places():
    chim_foot = roof_east_y(CHIM_X + CHIM_W * 0.5)        # the roof's lowest point under the stack: 5.9
    return {
        'Z2_A01_training_chess_knight': [(x, KN_TOP, z, (0.0, -1.0), (0.7, 2.73, 1.9)) for x, z in PAD_NORTH],
        'Z2_A02_forge_chimney': [(CHIM_X, chim_foot, z, (-1.0, 0.0), (CHIM_W, CHIM_TOP + 0.84 - chim_foot, CHIM_W))
                                 for z in CHIMNEY_Z],
        # box = (width across the front, height, depth along the front): the anvil faces -x, so its 1.1 m length runs across
        'Z2_A03_anvil_on_stump': [(ANVIL[0], 0.0, ANVIL[1], (-1.0, 0.0), (ANVIL[4], ANVIL[3], ANVIL[2]))],
        'Z2_A04_trainer_stand': [(TRAINER[0], 0.0, TRAINER[1], (0.0, -1.0), (TRAINER_STAND[0], TRAINER_STAND[1], TRAINER_STAND[0]))],
        'Z2_A05_forge_doorway': [(FORGE_DOOR[0] - 0.3, 0.0, FORGE_DOOR[1], (-1.0, 0.0), (4.0, 3.6, 0.6))],
        'Z1_A06_water_trough': [(TROUGH[0], 0.0, TROUGH[1], (0.0, -1.0), (TROUGH[2], TROUGH[3], TROUGH[4]))],
    }
