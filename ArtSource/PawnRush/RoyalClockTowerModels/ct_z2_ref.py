"""Royal clock tower Z2 (ct-lower, R1098): the grey box of the lower tower, read off the builder's constants
(RoyalClockTowerBuilder GroundFloor / Stair / MachineRoom / OilStore, .Devices Pendulum / Drums / Oiler,
RoyalClockTowerTimes), as a see-through reference in Blender ("Z2 ref").

    "C:\\Program Files\\Blender Foundation\\Blender 5.2\\blender.exe" -b --factory-startup --python ct_z2_ref.py

The constants below are the builder's (C# names kept); every model of the zone takes its sizes from here. Builder frame:
x east, y up, z north; Blender (x, y, z) = Unity (x, z, y).
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

# RoyalClockTowerBuilder
SandY, MachineY, DeckY, LoftY, BeamY, NetY, TopY, BridgeY = -1.5, 7.5, 10.0, 13.5, 18.5, 19.0, 22.0, 8.0
Rail, Wall, WallTop, Deep = 1.2, .5, 23.2, -2.5
X0, X1, Z0, Z1 = -16.0, 16.0, 18.0, 54.0
DoorX0, DoorX1, DoorH = 2.0, 6.0, 4.0
PitZ0, PitZ1, CausewayX, CausewayHalf = 24.0, 48.0, 3.0, .8
WeightWallHalf, WeightWallTop, SlotZ0, SlotZ1 = .4, 7.0, 35.5, 36.5
FlightFootX, LandingAX0, LandingAX1, LandingAY = -14.0, -2.75, -WeightWallHalf, 3.75
Flight1Z1, Flight2Z0, Flight2Z1 = 20.0, 20.2, 22.2
P0X0, P0X1, P0Z1 = -6.5, -3.5, 20.2
ShaftX1, P1X0, P1X1, P1Z0, BearingHalf = -2.0, -10.0, -3.0, 51.4, .6
FloorSlotX, FloorSlotZ0, FloorSlotZ1 = 1.2, 35.4, 36.6
StoreX1, StoreZ0, Ladder = -10.0, 44.0, .15
LoftStairX1, LoftStairFootZ, LoftStairHeadZ, LoftHeadZ0 = -14.6, 54.0, 39.0, 37.5
FrameZ1 = 40.6
PersonH = 1.8

# RoyalClockTowerTimes
PivotX, PivotY, PivotZ, Rod, BobR, BobT, Swing = 0.0, 8.0, 36.0, 6.4, 1.8, .5, 45.0
Drums = 3
DrumX, DrumY, DrumD, DrumL, DrumGap, Bearing, DrumZ0 = -6.0, 8.5, 3.0, 8.0, .8, 1.2, 21.0
Wind, RollV = 4.0, 1.8
LadderFaceX, LadderHalf, OilerOnLadderX, OilerOnRoofX = -9.85, .4, -9.45, -10.9
LadderZ = (52.0, 53.4)


def DrumStart(i):
    return DrumZ0 + i * (DrumL + 2 * DrumGap + Bearing)     # 21, 31.8, 42.6


def BearingStart(i):
    return DrumStart(i) + DrumL + DrumGap                    # 29.8, 40.6


def DrumMid(i):
    return DrumStart(i) + DrumL * .5


def crank_z(i):
    """The crank runs by the drum's south end, its pinion on the crown wheel there (Drums: zc = CrankZ = DrumStart -
    CrankBack; 12-16 - before, 2 m into the drum, its pinion met nothing)."""
    return DrumStart(i) - CrankBack


# (12-16, RoyalClockTowerTimes) the weight's running block: its rope comes off the drum's coils (west side, at RopeR, RopeEnd
# in from the drum's end by a cross beam - rope_z), down round the sheave on the weight (SheaveR, SheaveUp over the weight's
# middle) and up to the clock barrel (ClockR, at ClockY) on a shaft over that cross beam (clock_beam_z); the weight's middle
# at its lowest WeightY, WeightRise up (half the rope a wind takes in). The crank's pinion (PinionTeeth) runs on a crown
# wheel (CrownTeeth, pitch radius CrownR) on the drum's south end, its axis CrankBack south of the drum's end
RopeR, RopeEnd, SheaveR, SheaveUp, ClockR, ClockY, WeightY = DrumD * .5 + .065, .7, .3, 2.1, .4, 8.68, .2
WindIn = Wind * RollV * RopeR / (DrumD * .5)
WeightRise = WindIn * .5
SheaveX = DrumX - RopeR - SheaveR
ClockRopeX = SheaveX - SheaveR
ClockX = ClockRopeX - ClockR


def rope_z(i):
    return DrumStart(i) + DrumL - RopeEnd if i < Drums - 1 else DrumStart(i) + RopeEnd


def clock_beam_z(i):
    return BearingStart(min(i, Drums - 2)) + Bearing * .5


CrownR, CrankBack, CrownTeeth, PinionTeeth = 1.1, .465, 48, 12


# The people's spots (left empty: the user brings them from Tripo) - Blender coords of their feet, with a radius kept clear.
def people():
    out = [((ShaftX1 + 1.7, crank_z(i), MachineY), "clockmaker %d" % (i + 1)) for i in range(Drums)]
    out.append(((11.5, 36.0, MachineY), "clockmaker at the escapement"))
    out.append(((OilerOnLadderX, LadderZ[0], DeckY), "oiler (ladder 1 foot)"))
    out.append(((OilerOnRoofX, LadderZ[0], LoftY), "oiler (on the store's roof)"))
    return out


# ------------------------------------------------------------------ the reference boxes (Unity x0..x1, y0..y1, z0..z1)

def boxes():
    b = []
    add = lambda name, x0, x1, y0, y1, z0, z1, kind="solid": b.append((name, (x0, x1, y0, y1, z0, z1), kind))
    # GroundFloor
    add("ground floor (south)", X0, X1, Deep, 0, Z0, PitZ0, "floor")
    add("ground floor (north)", X0, X1, Deep, 0, PitZ1, Z1, "floor")
    add("sand pit", X0, X1, Deep, SandY, PitZ0, PitZ1, "sand")
    for x in (CausewayX, -CausewayX):
        add("causeway", x - CausewayHalf, x + CausewayHalf, SandY, 0, PitZ0, PitZ1, "floor")
    add("weight wall (south)", -WeightWallHalf, WeightWallHalf, SandY, WeightWallTop, Z0, SlotZ0)
    add("weight wall (north)", -WeightWallHalf, WeightWallHalf, SandY, WeightWallTop, SlotZ1, PitZ1)
    # Stair: landings, platforms (flights are slopes: see flights())
    add("landing A", LandingAX0, LandingAX1, LandingAY - .4, LandingAY, Z0, Flight2Z1, "floor")
    add("landing A rail", LandingAX0, LandingAX1, LandingAY, LandingAY + Rail, Flight2Z1 - .15, Flight2Z1)
    add("machine room landing", X0, FlightFootX, MachineY - .4, MachineY, Z0, Flight2Z1, "floor")
    add("machine room landing rail", X0, FlightFootX, MachineY, MachineY + Rail, Flight2Z1 - .15, Flight2Z1)
    add("south platform", P0X0, P0X1, DeckY - .5, DeckY, Z0, P0Z1, "floor")
    add("south platform east rail", P0X1 - .15, P0X1, DeckY, DeckY + Rail, Z0, P0Z1)
    add("south platform north rail", DrumX + DrumD * .5, P0X1, DeckY, DeckY + Rail, P0Z1 - .15, P0Z1)
    # MachineRoom
    for i in range(Drums - 1):
        z0 = BearingStart(i)
        add("bearing block", DrumX - BearingHalf, DrumX + BearingHalf, DeckY - 1.5, DeckY, z0, z0 + Bearing, "floor")
    add("north platform", P1X0, P1X1, 0, DeckY, P1Z0, Z1)
    add("clockmakers' floor (south)", ShaftX1, X1, MachineY - .5, MachineY, Z0, FloorSlotZ0, "floor")
    add("clockmakers' floor (north)", ShaftX1, X1, MachineY - .5, MachineY, FloorSlotZ1, Z1, "floor")
    add("clockmakers' floor (w of slot)", ShaftX1, -FloorSlotX, MachineY - .5, MachineY, FloorSlotZ0, FloorSlotZ1, "floor")
    add("clockmakers' floor (e of slot)", FloorSlotX, X1, MachineY - .5, MachineY, FloorSlotZ0, FloorSlotZ1, "floor")
    add("clockmakers' rail", ShaftX1, ShaftX1 + .3, MachineY, MachineY + Rail, Z0, Z1)
    for x in (1.5, 9.6):
        for z in (28.0, 43.6):
            add("escapement frame post", x, x + .4, MachineY, MachineY + 4, z, z + .4)
    # OilStore
    add("oil store", X0, StoreX1, SandY, LoftY, StoreZ0, Z1)
    for z in LadderZ:
        add("oiler's ladder (held)", StoreX1, StoreX1 + Ladder, DeckY, LoftY, z - LadderHalf, z + LadderHalf, "held")
    add("loft stair head", X0, LoftStairX1, BeamY - .4, BeamY, LoftHeadZ0, LoftStairHeadZ, "floor")
    add("loft stair head rail", X0, LoftStairX1, BeamY, BeamY + Rail, LoftHeadZ0, LoftHeadZ0 + .15)
    return b


def flights():
    """The stair's slopes: (name, from (Unity), to (Unity), width) - the middle of each foot and head."""
    z1, z2, z3 = (Z0 + Flight1Z1) * .5, (Flight2Z0 + Flight2Z1) * .5, (Z0 + P0Z1) * .5
    x = (X0 + LoftStairX1) * .5
    return [("flight 1", (FlightFootX, 0, z1), (LandingAX0, LandingAY, z1), Flight1Z1 - Z0),
            ("flight 2", (LandingAX0, LandingAY, z2), (FlightFootX, MachineY, z2), Flight2Z1 - Flight2Z0),
            ("flight 3", (FlightFootX, MachineY, z3), (P0X0, DeckY, z3), P0Z1 - Z0),
            ("loft stair", (x, LoftY, LoftStairFootZ), (x, BeamY, LoftStairHeadZ), LoftStairX1 - X0)]


def build_ref(alpha=.25):
    """The reference boxes as see-through objects in "Z2 ref" (not rendered unless asked)."""
    import bpy, bmesh
    from mathutils import Vector
    import ct_z2_common as z
    col = z.collection("ref")
    mats = {}
    colours = {"solid": (.35, .4, .55, 1), "floor": (.6, .6, .6, 1), "sand": (.8, .7, .4, 1), "held": (1, .5, .1, 1)}
    for kind, c in colours.items():
        m = bpy.data.materials.new("Z2 ref " + kind)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        p.inputs["Base Color"].default_value = c
        p.inputs["Alpha"].default_value = alpha
        m.blend_method = "BLEND" if hasattr(m, "blend_method") else None
        mats[kind] = m
    for name, (x0, x1, y0, y1, z0, z1), kind in boxes():
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        bmesh.ops.scale(bm, vec=(x1 - x0, z1 - z0, y1 - y0), verts=bm.verts)
        bmesh.ops.translate(bm, vec=((x0 + x1) / 2, (z0 + z1) / 2, (y0 + y1) / 2), verts=bm.verts)
        me = bpy.data.meshes.new("ref " + name)
        bm.to_mesh(me)
        ob = bpy.data.objects.new("ref " + name, me)
        me.materials.append(mats[kind])
        col.objects.link(ob)
    import math
    from mathutils import Matrix
    for name, a, b, w in flights():
        A, B = z.U(*a), z.U(*b)
        d = B - A
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        bmesh.ops.scale(bm, vec=(w, d.length, .4), verts=bm.verts)
        bmesh.ops.translate(bm, vec=(0, 0, -.2), verts=bm.verts)
        me = bpy.data.meshes.new("ref " + name)
        bm.to_mesh(me)
        ob = bpy.data.objects.new("ref " + name, me)
        q = d.to_track_quat("Y", "Z")
        ob.matrix_world = Matrix.Translation((A + B) / 2) @ q.to_matrix().to_4x4()
        me.materials.append(mats["floor"])
        col.objects.link(ob)
    return col


if __name__ == "__main__":
    import ct_z2_common as z
    z.clear_scene()
    build_ref()
    z.save("ct_z2_ref.blend")
