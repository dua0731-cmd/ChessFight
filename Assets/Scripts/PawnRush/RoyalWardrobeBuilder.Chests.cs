using System;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's course 2, the two lanes of jewelry chests (R1057, the user's plan of 12-11; the sizes and the
    // timing are RoyalWardrobeRules.Chests.cs). From the fork a board leads onto either lane's first chest; each lane is
    // three open chests on stone pedestals, long side along the way, their barrel lids thrown open toward the hall's walls,
    // with hat boxes to jump from the first to the second (HatBoxes) and a rolling scepter from the second to the third
    // (Scepter) - R1101, the user's of 12-15:
    //   west   Rings (zigzag through four gates, a ring that turns over in each), StaffChest (no floor: along its walls past
    //          the turning staff), CrownChest
    //   east   Tiaras, Earrings, Trunk
    //
    // A chest (Carcass) is its pedestal, its two long walls and its lid; its floor, with whatever it has to leave open, and
    // its end walls belong to the chest's own function. Everything solid is NoClimb. What stands between the follow camera
    // and its pawn - a gate's fence, an end wall, the trunk's walls - is looked through (CameraSeeThrough).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string ScepterShaft = "RW scepter shaft", ScepterOrb = "RW scepter orb", Crown = "RW crown",
                                Staff = "RW staff", StaffTouch = "RW staff touch", StaffSpindle = "RW staff spindle", StaffWall = "Climb staff wall",
                                StaffTray = "RW staff tray", StaffLedge = "RW staff ledge", StaffPit = "RW kill volume (staff pit)", WallRidge = "RW wall ridge",
                                CrownBand = "RW crown band", EarringPole = "RW earring pole", EarringBall = "RW earring ball", TiaraBody = "RW tiara body",
                                Trunk = "RW trunk", TrunkShell = "RW trunk shell", TrunkLid = "RW trunk lid", TrunkDoorS = "RW trunk door S",
                                TrunkDoorN = "RW trunk door N", TrunkRoom = "RW trunk room";

            public static string Lane(int lane) => lane == R.LaneWest ? "W" : "E";
            public static string Chest(int lane, int chest) => "RW chest " + Lane(lane) + (chest + 1);
            // The board from the gallery onto a lane's first chest.
            public static string Board(int lane) => "RW lane board " + Lane(lane);
            // A lane's hat box `pad` (0 the first after its first chest), and its scepter.
            public static string Pad(int lane, int pad) => "RW hat box " + Lane(lane) + (pad + 1);
            public static string Scepter(int lane) => "RW scepter " + Lane(lane);
            // A ring's WardrobeMover root; the fence beside its opening (the solid one cannot see).
            public static string Ring(int i) => "RW ring " + (i + 1);
            public static string RingWall(int i) => "RW ring wall " + (i + 1);
            public static string Tiara(int i) => "RW tiara " + (i + 1);
            public static string Earring(int i) => "RW earring " + (i + 1);
            public static string EarringChain(int i) => "RW earring chain " + (i + 1);
            public static string Divider(int i) => "RW trunk divider " + (i + 1);
        }

        const float EndThick = .4f, PedestalIn = .3f, BoardThick = .3f, LidApex = 2.4f, LidLean = 105f, SlotCatch = 1.3f, OrbPit = .95f,
                    WingOut = .8f, FenceBase = .45f, DividerTall = 1.3f, CrownLead = 1.2f;
        // The staff chest's hook rows: how far over the chests' floors, how far out of the wall, how far apart. The rod a
        // trunk divider's lattice hangs from.
        const float HookOver = .55f, HookProud = .08f, HookPitch = .55f, DividerRod = .16f;
        const int LidPlanks = 9;

        static void Chests(CourseBuilder b, WardrobeRound round)
        {
            float y = F(R.ChestY), inside = F(R.ChestIn);
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                float mid = F(R.LaneMid(lane));
                // From the gallery onto the first chest, as wide as the chest is inside.
                FloorNC(b, Names.Board(lane), mid - inside, mid + inside, y - SlabDeep, y, F(R.TopZ1), F(R.ForkZ1));
                for (int chest = 0; chest < R.ChestsPerLane; chest++) Carcass(b, lane, chest);
                HatBoxes(b, lane);
                Scepter(b, lane);
            }
            Rings(b, round);
            StaffChest(b);
            CrownChest(b);
            Tiaras(b);
            Earrings(b);
            Trunk(b, round);
        }

        static readonly int[] Sides = { R.SideWest, R.SideEast };

        // ------------------------------------------------------------------ a chest

        static bool IsTrunk(int lane, int chest) => lane == R.LaneEast && chest == 2;
        static bool IsStaffChest(int lane, int chest) => lane == R.LaneWest && chest == 1;

        // How far its walls rise over its floor.
        static float RimOf(int lane, int chest) => F(IsTrunk(lane, chest) ? R.TrunkTall : lane == R.LaneEast && chest == 1 ? R.RimLow : R.ChestRim);

        // What every chest has: the stone it stands on, its two long walls with their straps and lock, and its lid thrown
        // open toward the hall's wall (pictures). The big trunk's walls over its floor, its lock and its lid move: its own.
        static void Carcass(CourseBuilder b, int lane, int chest)
        {
            string name = Names.Chest(lane, chest);
            int side = R.LaneSide(lane);
            bool trunk = IsTrunk(lane, chest);
            float mid = F(R.LaneMid(lane)), half = F(R.ChestHalf), inside = F(R.ChestIn), y = F(R.ChestY), foot = F(R.ChestFoot), ground = F(R.Ground),
                  z0 = F(R.ChestZ0[lane][chest]), z1 = F(R.ChestZ1[lane][chest]), zc = (z0 + z1) * .5f, top = trunk ? y : y + RimOf(lane, chest);
            Block(b, name + " pedestal", mid - half + PedestalIn, mid + half - PedestalIn, ground, foot, z0 + PedestalIn, z1 - PedestalIn);
            Picture(b, name + " pedestal base", V(mid - half - .1f, ground, z0 - .1f), V(mid + half + .1f, ground + .6f, z1 + .1f));
            Picture(b, name + " pedestal cap", V(mid - half + .1f, foot - .4f, z0 + .1f), V(mid + half - .1f, foot, z1 - .1f));
            if (IsStaffChest(lane, chest)) StaffWalls(b, name, mid, foot, top, z0, z1);
            else
            {
                Block(b, name + " side W", mid - half, mid - inside, foot, top, z0, z1);
                Block(b, name + " side E", mid + inside, mid + half, foot, top, z0, z1);
            }
            int straps = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 3.5f));
            for (int i = 0; i < straps; i++)
            {
                float z = z0 + (z1 - z0) * (i + .5f) / straps;
                Picture(b, name + " strap", V(mid - half - .06f, foot, z - .2f), V(mid - half, top, z + .2f));
                Picture(b, name + " strap", V(mid + half, foot, z - .2f), V(mid + half + .06f, top, z + .2f));
            }
            if (trunk) return;
            float lockX = mid - side * half;
            Part(b.parent, name + " lock", V(lockX - side * .07f, top - .45f, zc), V(.14f, 1f, .9f), Solid.None);
            var lid = Root(b, name + " lid", V(mid + side * half, top, zc));
            lid.localRotation = Quaternion.Euler(0f, 0f, -side * LidLean);
            Lid(lid, side, z1 - z0);
        }

        // A barrel lid (pictures) in its hinge's frame: shut, it lies from the hinge (the origin, along z) to the other long
        // wall, its planks over a half-round LidApex high, its ends closed.
        static void Lid(Transform root, int side, float length)
        {
            float half = F(R.ChestHalf);
            var arch = new Vector2[LidPlanks + 1];
            for (int i = 0; i <= LidPlanks; i++)
            {
                float a = Mathf.PI * i / LidPlanks;
                arch[i] = new Vector2(-side * half * (1f - Mathf.Cos(a)), LidApex * Mathf.Sin(a));
            }
            for (int i = 0; i < LidPlanks; i++)
            {
                Vector2 p = arch[i], d = arch[i + 1] - p, m = p + d * .5f;
                var turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                YardKit.Box(root, "RW lid plank", V(m.x, m.y, 0f), V(d.magnitude + .06f, .18f, length), Grey, Solid.None, turn);
                foreach (int s in Sides)
                    YardKit.Box(root, "RW lid strap", V(m.x, m.y, s * length * .3f), V(d.magnitude + .1f, .3f, .5f), Grey, Solid.None, turn);
            }
            foreach (int s in Sides) Cloth(root, "RW lid end", arch, s * (length * .5f - .1f) - .1f, s * (length * .5f - .1f) + .1f);
        }

        // An end wall of a chest, open `open` either side of its middle, from its floor (or `from`) up to its rim; on the staff
        // chest with a ridge on top. The staff chest's south end is drawn as a balustrade (R1126): from the last hat box one
        // sees the tray, the pit and the staff turning over it before stepping in; what stops a pawn is the same two blocks.
        static void EndWall(CourseBuilder b, int lane, int chest, bool north, float open, float from = float.NaN)
        {
            string name = Names.Chest(lane, chest) + (north ? " end N" : " end S");
            float mid = F(R.LaneMid(lane)), inside = F(R.ChestIn), y = F(R.ChestY), rim = y + RimOf(lane, chest), y0 = float.IsNaN(from) ? y : from;
            float z0 = north ? F(R.ChestZ1[lane][chest]) - EndThick : F(R.ChestZ0[lane][chest]);
            if (IsStaffChest(lane, chest) && !north)
            {
                Unseen(Block(b, name + " W", mid - inside, mid - open, y0, rim, z0, z0 + EndThick));
                Unseen(Block(b, name + " E", mid + open, mid + inside, y0, rim, z0, z0 + EndThick));
                Balustrade(b, name + " W", mid - inside, mid - open, y0, rim, z0, z0 + EndThick);
                Balustrade(b, name + " E", mid + open, mid + inside, y0, rim, z0, z0 + EndThick);
            }
            else
            {
                LookThrough(Block(b, name + " W", mid - inside, mid - open, y0, rim, z0, z0 + EndThick));
                LookThrough(Block(b, name + " E", mid + open, mid + inside, y0, rim, z0, z0 + EndThick));
            }
            if (!IsStaffChest(lane, chest)) return;
            foreach (int s in Sides)
                Ridge(b, name + " " + Names.Side(s), Mathf.Min(mid + s * open, mid + s * inside), Mathf.Max(mid + s * open, mid + s * inside), rim, z0, z0 + EndThick);
        }

        // The staff chest's long walls (R1101): climbed on their inner faces only - a climbable skin there, between the end
        // walls; NoClimb behind it, at its ends and on the outside -, a ridge nobody stands on along their tops.
        static void StaffWalls(CourseBuilder b, string name, float mid, float foot, float top, float z0, float z1)
        {
            float half = F(R.ChestHalf), inside = F(R.ChestIn), skin = .1f;
            foreach (int s in Sides)
            {
                string side = " " + Names.Side(s);
                float face = mid + s * inside, back = face + s * skin, outer = mid + s * half;
                Block(b, name + " side" + side, Mathf.Min(back, outer), Mathf.Max(back, outer), foot, top, z0, z1);
                foreach (float a in new[] { z0, z1 - EndThick })
                    Block(b, name + " side" + side + " end", Mathf.Min(face, back), Mathf.Max(face, back), foot, top, a, a + EndThick);
                b.Box(Names.StaffWall + side, V(Mathf.Min(face, back), foot, z0 + EndThick), V(Mathf.Max(face, back), top, z1 - EndThick), Grey, false, true);
                // A row of robe hooks along the face that is climbed (pictures, R1126): it tells from the tray that the way
                // is along the wall. HookProud of the wall, so the staff's heads (StaffReach from the middle) pass clear.
                float hookY = F(R.ChestY) + HookOver;
                b.Box("RW staff wall hook rail", V(Mathf.Min(face, face - s * HookProud * .5f), hookY - .04f, z0 + EndThick + .2f),
                      V(Mathf.Max(face, face - s * HookProud * .5f), hookY + .04f, z1 - EndThick - .2f), Grey, false, false);
                int hooks = Mathf.RoundToInt((z1 - z0 - EndThick * 2f - .8f) / HookPitch);
                for (int i = 0; i <= hooks; i++)
                    YardKit.Box(b.parent, "RW staff wall hook", V(face - s * HookProud * .5f, hookY - .08f, z0 + EndThick + .4f + (z1 - z0 - EndThick * 2f - .8f) * i / hooks),
                                V(HookProud, .2f, .08f), Grey, Solid.None);
                Ridge(b, name + side, Mathf.Min(face, outer), Mathf.Max(face, outer), top, z0, z1);
            }
        }

        // A ridge along a wall's top, WallRidge high, steeper than anyone stands on (NoClimb): over x0..x1 and z0..z1, along
        // the longer of the two.
        static void Ridge(CourseBuilder b, string name, float x0, float x1, float y, float z0, float z1)
        {
            float peak = y + F(R.WallRidge);
            Vector3[] c;
            if (x1 - x0 < z1 - z0)
            {
                float xm = (x0 + x1) * .5f;
                c = new[] { V(x0, y, z0), V(x1, y, z0), V(xm, peak, z0), V(x0, y, z1), V(x1, y, z1), V(xm, peak, z1) };
            }
            else
            {
                float zm = (z0 + z1) * .5f;
                c = new[] { V(x0, y, z0), V(x0, y, z1), V(x0, peak, zm), V(x1, y, z0), V(x1, y, z1), V(x1, peak, zm) };
            }
            var points = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            var inside = Vector3.zero;
            foreach (var p in c) inside += p / 6f;
            Face(points, triangles, inside, c[0], c[1], c[2]);
            Face(points, triangles, inside, c[3], c[4], c[5]);
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                Face(points, triangles, inside, c[i], c[j], c[j + 3]);
                Face(points, triangles, inside, c[i], c[j + 3], c[i + 3]);
            }
            Hull(b.parent, Names.WallRidge + " (" + name + ")", points, triangles, b.kit.wallNoClimb, Solid.NoClimb);
        }

        // A chest's floor, from its foot up, over a stretch of it: the whole width inside, or from `from` to `to` of its middle.
        static void ChestFloor(CourseBuilder b, int lane, int chest, string what, float z0, float z1, float from = float.NaN, float to = float.NaN)
        {
            float mid = F(R.LaneMid(lane)), inside = F(R.ChestIn);
            FloorNC(b, Names.Chest(lane, chest) + " floor" + what, float.IsNaN(from) ? mid - inside : mid + from, float.IsNaN(to) ? mid + inside : mid + to,
                    F(R.ChestFoot), F(R.ChestY), z0, z1);
        }

        // ------------------------------------------------------------------ west 1: the ring chest

        // Four gates across the chest, each a fence from one side with its opening at the other: pearl strings from a low
        // cushion up to a bar, so one sees past them (the solid in them is not seen). In the opening a ring turns over on its
        // pins; under it the floor is open.
        static void Rings(CourseBuilder b, WardrobeRound round)
        {
            Func<int> seed = () => round.Seed;
            var frame = b.parent;
            const int lane = R.LaneWest;
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), foot = F(R.ChestFoot), inside = F(R.ChestIn), slot = F(R.RingSlot), thick = F(R.RingWallThick),
                  tall = F(R.RingWallTall), door = F(R.RingDoor), from = F(R.ChestZ0[lane][0]);
            for (int i = 0; i < R.RingCount; i++)
            {
                int n = i, side = R.RingSide(i);   // copied: the lambdas keep their own
                float x = F(R.RingX(n)), z = F(R.RingZ[n]), edge = x - side * door, far = mid - side * inside, near = mid + side * inside;
                ChestFloor(b, lane, 0, " " + n, from, z - slot);
                ChestFloor(b, lane, 0, " by slot " + (n + 1), z - slot, z + slot, Mathf.Min(edge, far) - mid, Mathf.Max(edge, far) - mid);
                b.Trigger<KillVolume>("RW kill volume (ring slot " + (n + 1) + ")", V(Mathf.Min(edge, near), foot, z - slot),
                                      V(Mathf.Max(edge, near), y - SlotCatch, z + slot));
                from = z + slot;

                // The fence, and the wings that shut the rims either side.
                float f0 = Mathf.Min(edge, far), f1 = Mathf.Max(edge, far);
                string wall = Names.RingWall(n);
                Unseen(Block(b, wall, f0, f1, y, y + tall, z - thick * .5f, z + thick * .5f));
                Picture(b, wall + " cushion", V(f0, y, z - thick * .5f), V(f1, y + FenceBase, z + thick * .5f));
                Picture(b, wall + " bar", V(f0, y + tall - .14f, z - .07f), V(f1, y + tall, z + .07f));
                for (float u = f0 + .3f; u < f1 - .1f; u += .5f)
                    for (float h = FenceBase + .2f; h < tall - .2f; h += .3f)
                        YardKit.Ball(frame, "RW ring wall pearl", V(u, y + h, z), .2f, Grey, Solid.None);
                LookThrough(Block(b, wall + " post", Mathf.Min(edge, edge - side * .25f), Mathf.Max(edge, edge - side * .25f), y, y + tall, z - .2f, z + .2f));
                foreach (int s in Sides)
                {
                    float w = mid + s * inside;
                    LookThrough(Block(b, wall + " wing " + Names.Side(s), Mathf.Min(w, w + s * WingOut), Mathf.Max(w, w + s * WingOut), y, y + tall, z - .2f, z + .2f));
                }
                Lamp(frame, "Cue ring post " + (n + 1), V(edge - side * .12f, y + tall + .25f, z), .36f, t => R.RingCue(n, t, seed()));

                // The ring, on its pins; its gem shows how fast it turns and where its top is.
                var ring = Root(b, Names.Ring(n), V(x, y + F(R.RingRise), z));
                var mover = ring.gameObject.AddComponent<WardrobeMover>();
                mover.Configure(null, t => Quaternion.Euler(F(R.RingFace(n, t, seed())), 0f, 0f));
                mover.FollowSeed(seed);
                float outer = F(R.RingOuter), inner = F(R.RingInner), deep = F(R.RingDeep), middle = (outer + inner) * .5f;
                YardKit.Ring(ring, "RW ring band", Vector3.zero, Vector3.forward, middle, outer - inner, deep, 28, Grey, Solid.None);
                foreach (int s in Sides)
                    YardKit.Cylinder(ring, "RW ring pin", V(s * (outer + .05f), 0f, 0f), Vector3.right, .16f, .24f, Grey, Solid.None);
                Part(ring, "RW ring setting", V(0f, outer + .03f, 0f), V(.34f, .16f, .34f), Solid.None);
                Lamp(ring, "Cue ring " + (n + 1), V(0f, outer + .16f, 0f), .34f, t => R.RingCue(n, t, seed()));
                // What it catches: a little inside its band's picture, so a near miss is a miss.
                TouchRing(ring, "RW ring touch", Vector3.zero, Vector3.forward, middle, outer - inner - .06f, deep - .08f, 14);
                ring.gameObject.AddComponent<WardrobeTouch>().Configure(
                    hips => frame.TransformDirection(frame.InverseTransformPoint(hips).z >= z ? Vector3.forward : Vector3.back),
                    t => F(R.RingPush[R.RingPace(n, t, seed())]), t => F(R.RingDown[R.RingPace(n, t, seed())]));
            }
            ChestFloor(b, lane, 0, " " + R.RingCount, from, F(R.ChestZ1[lane][0]));
            EndWall(b, lane, 0, true, F(R.LaneBoard) * .5f);
        }

        // Trigger boxes round `axis` (a hoop's shape), for WardrobeTouch on the root.
        static void TouchRing(Transform root, string name, Vector3 center, Vector3 axis, float radius, float band, float depth, int segments)
        {
            var group = new GameObject(name).transform;
            group.SetParent(root, false);
            group.localPosition = center;
            group.localRotation = Quaternion.FromToRotation(Vector3.forward, axis);
            float step = 360f / segments, chord = 2f * radius * Mathf.Tan(step * .5f * Mathf.Deg2Rad);
            for (int i = 0; i < segments; i++)
            {
                var turn = Quaternion.AngleAxis(i * step, Vector3.forward);
                var part = Zone(group, name + " " + i, turn * (Vector3.up * radius), V(chord, band, depth));
                part.transform.localRotation = turn;
            }
        }

        // ------------------------------------------------------------------ between the first chest and the second: the hat boxes

        // Round hat boxes on stands (R1101): the lid walked on, the box under it, a stand narrower than both down to the hall's
        // floor - whoever misses a lid falls past it all.
        static void HatBoxes(CourseBuilder b, int lane)
        {
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), r = F(R.PadRadius), ground = F(R.Ground), lid = .22f, box = .8f;
            for (int k = 0; k < R.PadCount; k++)
            {
                float z = F(R.PadZ(lane, k));
                string name = Names.Pad(lane, k);
                Round(b, name, mid, z, r, y, lid);
                b.Cylinder(name + " box", V(mid, y - lid - box, z), r * 2f - .16f, box, b.kit.wallNoClimb, true, true);
                b.Cylinder(name + " stand", V(mid, ground, z), .5f, y - lid - box - ground, b.kit.wallNoClimb, true, true);
                b.Cylinder(name + " foot", V(mid, ground, z), 1.3f, .3f, Grey, false);
                // Pictures: the lid's rim over the box, a ribbon round the box, its bow on the box's side away from the way.
                YardKit.Ring(b.parent, "RW hat box rim", V(mid, y - lid * .5f, z), Vector3.up, r - .02f, .06f, lid + .04f, 28, Grey, Solid.None);
                YardKit.Ring(b.parent, "RW hat box ribbon", V(mid, y - lid - box * .5f, z), Vector3.up, r - .1f, .05f, .16f, 28, Grey, Solid.None);
                int out1 = R.LaneSide(lane);
                YardKit.Ball(b.parent, "RW hat box bow", V(mid + out1 * (r - .05f), y - lid - box * .5f, z), .26f, Grey, Solid.None);
                foreach (int s in Sides)
                    YardKit.Ball(b.parent, "RW hat box bow", V(mid + out1 * (r - .05f), y - lid - box * .5f + .12f, z + s * .2f), .22f, Grey, Solid.None);
            }
        }

        // ------------------------------------------------------------------ west 2: the staff chest

        // No floor between the tray and the ledge (R1101, the user's of 12-15): the way is along a long wall's inner face,
        // past the queen's staff that turns over the pit on its spindle (a music box's). The staff is pictures and the triggers
        // that drive off whoever touches it - nothing solid that could press a climber against the wall.
        static void StaffChest(CourseBuilder b)
        {
            const int lane = R.LaneWest;
            var frame = b.parent;
            string name = Names.Chest(lane, 1);
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), foot = F(R.ChestFoot), inside = F(R.ChestIn), tray = y - F(R.TraySink),
                  z0 = F(R.ChestZ0[lane][1]), t1 = F(R.TrayZ1), p1 = F(R.PitZ1), zc = F(R.StaffZ);
            // The tray, a step down from the last hat box, and the south end wall from it up; the ledge to the scepter.
            FloorNC(b, Names.StaffTray, mid - inside, mid + inside, foot, tray, z0, t1);
            EndWall(b, lane, 1, false, F(R.LaneBoard) * .5f, tray);
            ChestFloor(b, lane, 1, " ledge", p1, F(R.ScepterFloorZ1(lane)));
            // Whoever falls into the pit.
            b.Trigger<KillVolume>(Names.StaffPit, V(mid - inside, foot, t1), V(mid + inside, y - F(R.PitCatch), p1));

            // The spindle, up from the pedestal to the hub.
            float hubLow = F(R.StaffY) - .3f;
            YardKit.Cylinder(frame, Names.StaffSpindle, V(mid, (foot + hubLow) * .5f, zc), Vector3.up, .44f, hubLow - foot, Grey, Solid.NoClimb);
            YardKit.Cylinder(frame, "RW staff spindle collar", V(mid, hubLow - .15f, zc), Vector3.up, .7f, .12f, Grey, Solid.None);

            // The staff: its north head the orb and cross, its south head a crown of points; a tassel under each.
            var staff = Root(b, Names.Staff, V(mid, F(R.StaffY), zc));
            staff.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.Euler(0f, F(R.StaffAngle(t)), 0f));
            float reach = F(R.StaffReach), head = F(R.StaffHead), low = F(R.StaffLow) - (y - F(R.StaffY)), high = F(R.StaffHigh) + (y - F(R.StaffY)),
                  shaft = F(R.StaffShaft), inner = reach - head;
            YardKit.Cylinder(staff, "RW staff hub", Vector3.zero, Vector3.up, .8f, .4f, Grey, Solid.None);
            YardKit.Ball(staff, "RW staff hub jewel", V(0f, .3f, 0f), .36f, Grey, Solid.None);
            YardKit.Cylinder(staff, "RW staff shaft", Vector3.zero, Vector3.forward, shaft, inner * 2f + .2f, Grey, Solid.None);
            for (int k = -3; k <= 3; k++)
                if (k != 0)
                    YardKit.Ring(staff, "RW staff band", V(0f, 0f, k * inner / 3.4f), Vector3.forward, shaft * .5f + .02f, .06f, .14f, 16, Grey, Solid.None);
            foreach (int e in Sides)
            {
                float at = e * (reach - head * .5f);
                YardKit.Ring(staff, "RW staff collar", V(0f, 0f, e * (inner + .05f)), Vector3.forward, shaft * .5f + .05f, .1f, .16f, 16, Grey, Solid.None);
                if (e > 0)
                {
                    // The orb, its band and the cross on it.
                    YardKit.Ball(staff, "RW staff orb", V(0f, 0f, at), head, Grey, Solid.None);
                    YardKit.Ring(staff, "RW staff orb band", V(0f, 0f, at), Vector3.right, head * .5f + .01f, .06f, .12f, 24, Grey, Solid.None);
                    Part(staff, "RW staff cross", V(0f, (head * .5f + high) * .5f, at), V(.12f, high - head * .5f, .12f), Solid.None);
                    Part(staff, "RW staff cross", V(0f, high - .2f, at), V(.12f, .12f, .44f), Solid.None);
                }
                else
                {
                    // A crown of points on a jewel.
                    YardKit.Ball(staff, "RW staff jewel", V(0f, 0f, at), head * .8f, Grey, Solid.None);
                    YardKit.Cylinder(staff, "RW staff crown", V(0f, head * .42f, at), Vector3.up, head * .8f, .16f, Grey, Solid.None);
                    foreach (float u in new[] { -.26f, 0f, .26f })
                        YardKit.Cone(staff, "RW staff point", V(u, head * .45f, at), u == 0f ? .32f : .24f, high - head * .45f - (u == 0f ? 0f : .15f), Grey);
                }
                // The tassel, its end a little over the tray, which the south head passes over (its box goes lower).
                float tail = F(R.TraySink) - .06f - (y - F(R.StaffY)), cord = .08f;
                YardKit.Cylinder(staff, "RW staff tassel cord", V(0f, -(head * .5f + cord * .5f), at), Vector3.up, .1f, cord, Grey, Solid.None);
                YardKit.Cylinder(staff, "RW staff tassel", V(0f, (-tail - (head * .5f + cord)) * .5f, at), Vector3.up, .36f, tail - head * .5f - cord, Grey, Solid.None);
                // What drives off: the head, from StaffLow under the floors to StaffHigh over them.
                Zone(staff, Names.StaffTouch + " head", V(0f, (high - low) * .5f, at), V(F(R.StaffWide), high + low, head));
            }
            Zone(staff, Names.StaffTouch + " shaft", Vector3.zero, V(shaft + .16f, shaft + .16f, inner * 2f));
            Zone(staff, Names.StaffTouch + " hub", Vector3.zero, V(.9f, .8f, .9f));
            // Off the way it turns: along its sweep where whoever it touches is - climbers too, whose bodies are kinematic
            // (WardrobeTouch's overlap; PITFALLS #149).
            staff.gameObject.AddComponent<WardrobeTouch>().Configure(hips =>
            {
                var off = frame.InverseTransformPoint(hips) - V(mid, 0f, zc);
                var sweep = V(off.z, 0f, -off.x);
                return frame.TransformDirection(sweep.sqrMagnitude > 1e-4f ? sweep : Vector3.forward);
            }, t => F(R.StaffPush), t => F(R.StaffDown), overlap: true);
        }

        // ------------------------------------------------------------------ west 3, east 3: the scepters

        // From the second chest to the third of either lane: the second's floor notched round the shaft's end, the third's
        // south end round the orb, and the scepter that rolls over the drop between them.
        static void Scepter(CourseBuilder b, int lane)
        {
            string chest = Names.Chest(lane, 1), next = Names.Chest(lane, 2);
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), foot = F(R.ChestFoot), inside = F(R.ChestIn), radius = F(R.ScepterRadius), notch = F(R.ScepterNotch);
            float z1 = F(R.ChestZ1[lane][1]), end = F(R.ScepterFloorZ1(lane));
            ChestFloor(b, lane, 1, " W", end, z1, -inside, -notch);
            ChestFloor(b, lane, 1, " E", end, z1, notch, inside);
            Block(b, chest + " notch", mid - notch, mid + notch, foot, F(R.ScepterY) - radius - .1f, end, z1);
            EndWall(b, lane, 1, true, notch);
            // The third chest's south end, notched round the orb: the floor beside it, and its corners filled in. (The east's
            // is the big trunk's porch, which has no walls.)
            float t0 = F(R.ChestZ0[lane][2]), orb = F(R.OrbZ(lane)), t1 = F(R.OrbFloorZ0(lane)), reach = t1 - orb;
            ChestFloor(b, lane, 2, " W", t0, t1, -inside, -OrbPit);
            ChestFloor(b, lane, 2, " E", t0, t1, OrbPit, inside);
            Block(b, next + " notch", mid - OrbPit, mid + OrbPit, foot, F(R.ScepterY - R.OrbRadius) - .1f, t0, t1);
            foreach (int s in Sides)
            {
                Corner(b, next, mid, orb, s, OrbPit, .45f, reach, .45f);
                Corner(b, next, mid, orb, s, OrbPit, -.45f, -reach, .62f);
            }
            if (!IsTrunk(lane, 2)) EndWall(b, lane, 2, false, OrbPit);

            float s0 = F(R.ScepterZ0(lane)), s1 = F(R.ScepterZ1(lane)), zc = (s0 + s1) * .5f, length = s1 - s0;
            var scepter = Root(b, Names.Scepter(lane), V(mid, F(R.ScepterY), zc));
            scepter.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.Euler(0f, 0f, F(R.ScepterRoll(lane, t))));
            Walkable(YardKit.Cylinder(scepter, Names.ScepterShaft, Vector3.zero, Vector3.forward, radius * 2f, length, Grey, Solid.NoClimb));
            Walkable(YardKit.Ball(scepter, Names.ScepterOrb, V(0f, 0f, orb - zc), F(R.OrbRadius) * 2f, Grey, Solid.NoClimb));
            // Ribs along it, rings round it and gems on it: they show which way it rolls.
            for (int k = 0; k < 6; k++)
            {
                var turn = Quaternion.Euler(0f, 0f, 60f * k);
                YardKit.Box(scepter, "RW scepter rib", turn * V(0f, radius - .01f, 0f), V(.12f, .07f, length), Grey, Solid.None, turn);
                for (int g = 0; g < 4; g++)
                    YardKit.Ball(scepter, "RW scepter gem", turn * V(0f, radius, -length * .5f + length * (g + (k % 2 == 0 ? .35f : .85f)) / 4f), .2f, Grey, Solid.None);
            }
            for (int g = 0; g <= 3; g++)
                YardKit.Ring(scepter, "RW scepter ring", V(0f, 0f, -length * .5f + .6f + (length - 1.2f) * g / 3f), Vector3.forward, radius, .08f, .3f, 20, Grey, Solid.None);
            YardKit.Ring(scepter, "RW scepter orb ring", V(0f, 0f, orb - zc), Vector3.forward, F(R.OrbRadius) - .01f, .08f, .3f, 24, Grey, Solid.None);
            // The gems that blink before it turns back: at both its ends.
            foreach (int s in Sides)
            {
                string where = Names.Lane(lane) + Names.Side(s);
                Lamp(b.parent, "Cue scepter S" + where, V(mid + s * 1.3f, y + F(R.ChestRim) + .25f, z1 - EndThick * .5f), .4f, t => R.ScepterCueAt(lane, t));
                Lamp(b.parent, "Cue scepter N" + where, V(mid + s * 1.5f, y + F(IsTrunk(lane, 2) ? R.TrunkTall : R.ChestRim) + .25f, IsTrunk(lane, 2) ? F(R.TrunkZ0) + EndThick * .5f : t0 + EndThick * .5f), .4f,
                     t => R.ScepterCueAt(lane, t));
            }
        }

        // A corner of the pit round the scepter's orb, filled in level with the floor: from the pit's side at `z0` of the orb's
        // middle to its end at `z1`, as far in as `x1` there.
        static void Corner(CourseBuilder b, string chest, float mid, float orb, int side, float x0, float z0, float z1, float x1)
        {
            var outline = new[] { new Vector2(mid + side * x0, orb + z0), new Vector2(mid + side * x0, orb + z1), new Vector2(mid + side * x1, orb + z1) };
            Walkable(Prism(b.parent, chest + " floor corner", outline, F(R.ChestY) - SlabDeep, F(R.ChestY), Grey, Solid.NoClimb));
        }

        // ------------------------------------------------------------------ west 3: the crown

        static void CrownChest(CourseBuilder b)
        {
            const int lane = R.LaneWest;
            var frame = b.parent;
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), z = F(R.CrownZ), outer = F(R.CrownOuter), band = F(R.CrownBand), tall = F(R.CrownTall), middle = outer - band * .5f;
            ChestFloor(b, lane, 2, "", F(R.OrbFloorZ0(lane)), F(R.ChestZ1[lane][2]));
            EndWall(b, lane, 2, true, F(R.LaneBoard) * .5f);

            var crown = Root(b, Names.Crown, V(mid, y, z));
            var mover = crown.gameObject.AddComponent<WardrobeMover>();
            mover.Configure(t => V(0f, F(R.CrownHeight(t)), 0f));
            mover.SeeThroughAlways();
            YardKit.Ring(crown, Names.CrownBand, V(0f, tall * .5f, 0f), Vector3.up, middle, band, tall, 24, Grey, Solid.NoClimb);
            var solids = crown.GetComponentsInChildren<Collider>(true);
            foreach (var part in solids) SeeThrough(part.gameObject);
            // Pictures: its rims, its points with a pearl on each, its gems, and the chain it hangs on.
            YardKit.Ring(crown, "RW crown rim", V(0f, .16f, 0f), Vector3.up, middle, band + .14f, .32f, 24, Grey, Solid.None);
            YardKit.Ring(crown, "RW crown rim", V(0f, tall - .12f, 0f), Vector3.up, middle, band + .1f, .24f, 24, Grey, Solid.None);
            for (int k = 0; k < 8; k++)
            {
                var out8 = Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward;
                YardKit.Cone(crown, "RW crown point", out8 * middle + Vector3.up * tall, .8f, 1.2f, Grey);
                YardKit.Ball(crown, "RW crown pearl", out8 * middle + Vector3.up * (tall + 1.25f), .34f, Grey, Solid.None);
                YardKit.Ball(crown, "RW crown gem", Quaternion.Euler(0f, 22.5f, 0f) * out8 * (outer + .02f) + Vector3.up * (tall * .52f), .5f, Grey, Solid.None);
                if (k % 2 == 0)
                    YardKit.Slab(crown, "RW crown stay", out8 * middle + Vector3.up * tall, Vector3.up * (tall + 3f), .08f, .08f, Grey, Solid.None);
            }
            YardKit.Cylinder(crown, "RW crown chain", Vector3.up * (tall + 3f + 11f), Vector3.up, .16f, 22f, Grey, Solid.None);
            // Under its rim as it comes down: in or out, the nearer way.
            TouchRing(crown, "RW crown touch", V(0f, .1f - CrownLead * .5f, 0f), Vector3.up, middle, band + .2f, CrownLead + .2f, 20);
            crown.gameObject.AddComponent<WardrobeTouch>().Configure(hips =>
            {
                var at = frame.InverseTransformPoint(hips);
                var off = V(at.x - mid, 0f, at.z - z);
                return frame.TransformDirection(off.magnitude < middle ? -off : off);
            }, t => F(R.CrownPush), null, t => R.CrownBites(t), solids);
            foreach (int s in Sides)
                Lamp(frame, "Cue crown " + Names.Side(s), V(mid + s * 2.5f, y + F(R.ChestRim) + .3f, F(R.ChestZ0[lane][2]) + EndThick * .5f), .5f, t => R.CrownCueAt(t));
        }

        // ------------------------------------------------------------------ east 1: the tiaras

        static void Tiaras(CourseBuilder b)
        {
            const int lane = R.LaneEast;
            var frame = b.parent;
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), half = F(R.TiaraWide) * .5f, end = F(R.TiaraEnd), shoulder = F(R.TiaraShoulder), thick = F(R.TiaraThick),
                  low = F(R.TiaraLow), tall = F(R.TiaraMid), high = F(R.TiaraHigh), core = half - end - shoulder;
            ChestFloor(b, lane, 0, "", F(R.ChestZ0[lane][0]), F(R.ChestZ1[lane][0]));
            EndWall(b, lane, 0, true, F(R.LaneBoard) * .5f);
            for (int i = 0; i < R.TiaraCount; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                float z = F(R.TiaraZ[n]);
                var tiara = Root(b, Names.Tiara(n), V(mid, y, z));
                tiara.gameObject.AddComponent<WardrobeMover>().Configure(t => V(F(R.TiaraX(n, t)), 0f, 0f));
                SeeThrough(Part(tiara, Names.TiaraBody, V(0f, high * .5f, 0f), V(core * 2f, high, thick), Solid.NoClimb));
                foreach (int s in Sides)
                {
                    SeeThrough(Part(tiara, Names.TiaraBody + " shoulder", V(s * (core + shoulder * .5f), tall * .5f, 0f), V(shoulder, tall, thick), Solid.NoClimb));
                    SeeThrough(Part(tiara, Names.TiaraBody + " end", V(s * (half - end * .5f), low * .5f, 0f), V(end, low, thick), Solid.NoClimb));
                    // Pearls along its low ends and points on its shoulders (pictures).
                    for (int k = 0; k < 3; k++)
                        YardKit.Ball(tiara, "RW tiara pearl", V(s * (half - .15f - .3f * k), low, 0f), .18f, Grey, Solid.None);
                    YardKit.Cone(tiara, "RW tiara point", V(s * (core + shoulder * .5f), tall, 0f), .4f, .5f, Grey);
                    YardKit.Ball(tiara, "RW tiara pearl", V(s * (core + shoulder * .5f), tall + .55f, 0f), .22f, Grey, Solid.None);
                    YardKit.Cone(tiara, "RW tiara point", V(s * core * .6f, high, 0f), .45f, .5f, Grey);
                    YardKit.Ball(tiara, "RW tiara pearl", V(s * core * .6f, high + .55f, 0f), .2f, Grey, Solid.None);
                }
                YardKit.Cone(tiara, "RW tiara point", V(0f, high, 0f), .6f, .9f, Grey);
                YardKit.Ball(tiara, "RW tiara pearl", V(0f, high + .98f, 0f), .3f, Grey, Solid.None);
                YardKit.Ball(tiara, "RW tiara gem", V(0f, high * .6f, 0f), .7f, Grey, Solid.None);
                // Its two tips: whoever one comes at is driven out of its way, before it or behind it, and let through it.
                foreach (int s in Sides)
                    Zone(tiara, "RW tiara tip", V(s * (half + .1f), low * .5f, 0f), V(.2f, low, thick + .3f));
                var solids = Array.FindAll(tiara.GetComponentsInChildren<Collider>(true), c => !c.isTrigger);
                tiara.gameObject.AddComponent<WardrobeTouch>().Configure(hips =>
                {
                    var at = frame.InverseTransformPoint(hips);
                    double t = ObstacleClock.Now;
                    float over = at.x - mid - F(R.TiaraX(n, t)), speed = F((R.TiaraX(n, t + .02) - R.TiaraX(n, t - .02)) / .04);
                    if (over * speed <= 0f) return Vector3.zero;   // that tip is going away from them
                    return frame.TransformDirection(at.z >= z ? Vector3.forward : Vector3.back);
                }, t => F(R.TiaraPush), null, null, solids);
            }
        }

        // ------------------------------------------------------------------ east 2: the earrings

        static void Earrings(CourseBuilder b)
        {
            const int lane = R.LaneEast;
            const float hubWide = .8f, hubHigh = .3f, hangs = .95f;
            float mid = F(R.LaneMid(lane)), y = F(R.ChestY), z = F(R.EarringZ), pole = F(R.PoleRadius) * 2f, tall = F(R.PoleTall), rise = F(R.EarringRise),
                  ball = F(R.EarringBall) * 2f;
            // Up to the scepter's notch (Scepter: the notch and the north end wall).
            ChestFloor(b, lane, 1, "", F(R.ChestZ0[lane][1]), F(R.ScepterFloorZ1(lane)));
            EndWall(b, lane, 1, false, F(R.LaneBoard) * .5f);
            YardKit.Cylinder(b.parent, Names.EarringPole, V(mid, y + tall * .5f, z), Vector3.up, pole, tall, Grey, Solid.NoClimb).AddComponent<CameraSeeThrough>();
            YardKit.Ball(b.parent, "RW earring pole knob", V(mid, y + tall + .3f, z), .8f, Grey, Solid.None);
            Lamp(b.parent, "Cue earrings", V(mid, y + tall + .95f, z), .6f, t => R.EarringCueAt(t));
            // What turns at the top: four arms.
            var hub = Root(b, "RW earring arms", V(mid, y + tall - hubHigh, z));
            hub.gameObject.AddComponent<WardrobeMover>().Configure(null, t => Quaternion.Euler(0f, F(R.EarringAngle(0, t)), 0f));
            YardKit.Cylinder(hub, "RW earring hub", Vector3.zero, Vector3.up, 1.1f, .3f, Grey, Solid.None);
            for (int i = 0; i < R.EarringCount; i++)
                YardKit.Box(hub, "RW earring arm", Quaternion.Euler(0f, 360f * i / R.EarringCount, 0f) * V(0f, 0f, hubWide * .5f), V(.16f, .16f, hubWide), Grey, Solid.None,
                            Quaternion.Euler(0f, 360f * i / R.EarringCount, 0f));
            for (int i = 0; i < R.EarringCount; i++)
            {
                int n = i;   // copied: the lambdas keep their own
                // The drop: a round jewel under a cap.
                var drop = Root(b, Names.Earring(n), V(mid, y + rise, z));
                drop.gameObject.AddComponent<WardrobeMover>().Configure(t => Out(n, t) * F(R.EarringReach(t)), t => Quaternion.Euler(0f, F(R.EarringAngle(n, t)), 0f));
                var jewel = YardKit.Ball(drop, Names.EarringBall, Vector3.zero, ball, Grey, Solid.NoClimb);
                SeeThrough(jewel);
                // A box in the jewel's heart that nothing touches: YardImpact lets whoever it knocks down through its `solid`
                // box and what is named beside it - the jewel -, so the jewel does not bat them on along its swing (12-13: it
                // did, and nobody went over the rim).
                var core = Unseen(Part(drop, Names.EarringBall + " core", Vector3.zero, V(.2f, .2f, .2f), Solid.NoClimb));
                YardKit.Cone(drop, "RW earring cap", V(0f, ball * .36f, 0f), ball * .75f, hangs - ball * .36f, Grey);
                var shell = new GameObject(Names.Hit(Names.Earring(n)));
                shell.transform.SetParent(drop, false);
                var round = shell.AddComponent<SphereCollider>();
                round.isTrigger = true;
                round.radius = ball * .5f + .12f;
                var hit = shell.AddComponent<YardImpact>();
                hit.body = YardImpact.Body.Ball;
                hit.knockbackForce = 1.2f;
                hit.speedScale = .6f;
                hit.maxPush = 5f;
                // Out from the pole (the drop's own +z) more than along its swing: a fast one throws over the low rim.
                hit.lane = drop;
                hit.alongShare = F(R.EarringOut);
                hit.lift = F(R.EarringLift);
                hit.minSpeed = .3f;
                hit.knockdownSpeed = 3f;
                hit.knockdownSeconds = .7f;
                hit.cooldown = .9f;
                hit.staggerCooldown = .6f;
                hit.replaceSpeed = true;
                hit.solid = core.GetComponent<BoxCollider>();
                hit.alsoSolid = new[] { jewel.GetComponent<Collider>() };
                // Its chain, from the arm's end to its cap, as long as that is now.
                var chain = Root(b, Names.EarringChain(n), V(mid, y, z));
                float top = tall - hubHigh, low = rise + hangs;
                chain.gameObject.AddComponent<WardrobeMover>().Configure(
                    t => Out(n, t) * ((hubWide + F(R.EarringReach(t))) * .5f) + Vector3.up * ((top + low) * .5f),
                    t => Quaternion.LookRotation(Out(n, t) * (F(R.EarringReach(t)) - hubWide) + Vector3.up * (low - top), Vector3.up),
                    null, t => V(1f, 1f, V(0f, low - top, F(R.EarringReach(t)) - hubWide).magnitude));
                Part(chain, "RW earring chain link", Vector3.zero, V(.09f, .09f, 1f), Solid.None);
            }
        }

        // The way a drop is out from the pole.
        static Vector3 Out(int drop, double t)
        {
            float a = F(R.EarringAngle(drop, t)) * Mathf.Deg2Rad;
            return V(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        // ------------------------------------------------------------------ east 3: the big trunk

        // What holds people is still - its walls, its dividers and, while it is shut, its doors, none of them seen -, so nobody
        // is crushed as it shakes; what is seen of it shakes (pictures): the walls, the dividers, and the lid with a board for
        // either doorway. The lid has no solid: the view stays outside, on a trunk that rattles.
        static void Trunk(CourseBuilder b, WardrobeRound round)
        {
            Func<int> seed = () => round.Seed;
            const int lane = R.LaneEast;
            int side = R.LaneSide(lane);
            float mid = F(R.LaneMid(lane)), half = F(R.ChestHalf), inside = F(R.ChestIn), y = F(R.ChestY), tall = F(R.TrunkTall), top = y + tall, door = F(R.TrunkDoor),
                  wall = F(R.TrunkWall), z0 = F(R.TrunkZ0), z1 = F(R.TrunkZ1), zc = (z0 + z1) * .5f, length = z1 - z0, gap = F(R.DividerGap), thick = F(R.DividerThick);
            // The porch from beside the scepter's orb to the trunk (R1101), and the trunk's floor.
            ChestFloor(b, lane, 2, " porch", F(R.OrbFloorZ0(lane)), z0);
            ChestFloor(b, lane, 2, "", z0, z1);

            string name = Names.Chest(lane, 2);
            Unseen(Block(b, name + " wall W", mid - half, mid - inside, y, top, z0, z1));
            Unseen(Block(b, name + " wall E", mid + inside, mid + half, y, top, z0, z1));
            foreach (int s in Sides)
            {
                float a = Mathf.Min(mid + s * door, mid + s * inside), c = Mathf.Max(mid + s * door, mid + s * inside);
                Unseen(Block(b, name + " end S " + Names.Side(s), a, c, y, top, z0, z0 + wall));
                Unseen(Block(b, name + " end N " + Names.Side(s), a, c, y, top, z1 - wall, z1));
            }

            // What is seen of it, shaking.
            var shell = Root(b, Names.TrunkShell, V(mid, y, zc));
            var mover = shell.gameObject.AddComponent<WardrobeMover>();
            mover.Configure(t => TrunkShake(t, seed()));
            mover.FollowSeed(seed);
            foreach (int s in Sides)
            {
                float outer = s * (half + inside) * .5f;
                Part(shell, "RW trunk wall", V(outer, tall * .5f, 0f), V(half - inside, tall, length), Solid.None);
                // The south end stands whole; the north end is whole as high as the dividers and a strap lattice over that
                // (R1126): the landing shows from inside the trunk. Its top strap is where the lid shuts on, as before.
                Part(shell, "RW trunk end", V(s * (door + inside) * .5f, tall * .5f, -(length - wall) * .5f), V(inside - door, tall, wall), Solid.None);
                Part(shell, "RW trunk end", V(s * (door + inside) * .5f, DividerTall * .5f, (length - wall) * .5f), V(inside - door, DividerTall, wall), Solid.None);
                Lattice(shell, "RW trunk end strap", V(s * (door + inside) * .5f, (DividerTall + tall) * .5f, (length - wall) * .5f), V(inside - door, tall - DividerTall, wall));
                for (int k = 0; k < 4; k++)
                    Part(shell, "RW trunk strap", V(s * (half + .04f), tall * .5f, length * ((k + .5f) / 4f - .5f)), V(.08f, tall, .5f), Solid.None);
            }
            Part(shell, "RW trunk lock", V(-side * (half + .1f), tall - .6f, 0f), V(.2f, 1.2f, 1.4f), Solid.None);
            for (int d = 0; d < R.DividerZ.Length; d++)
            {
                // From the side away from its gap to the gap.
                float from = mid - R.DividerSide(d) * inside, to = mid + R.DividerSide(d) * (inside - gap), zd = F(R.DividerZ[d]);
                float a = Mathf.Min(from, to), c = Mathf.Max(from, to);
                Unseen(Block(b, Names.Divider(d), a, c, y, y + DividerTall, zd - thick * .5f, zd + thick * .5f));
                // Drawn as a strap lattice hung from a rod (R1126; a board with a roll on it before): the next room and its
                // gap show through it. What stops a pawn is the same unseen block.
                Lattice(shell, "RW trunk divider strap", V((a + c) * .5f - mid, DividerTall * .5f, zd - zc), V(c - a, DividerTall, thick));
                YardKit.Cylinder(shell, "RW trunk divider roll", V((a + c) * .5f - mid, DividerTall, zd - zc), Vector3.right, DividerRod, c - a, Grey, Solid.None);
            }

            // The lid, hinged on the trunk's outer wall, with a board for either doorway.
            var lid = Root(b, Names.TrunkLid, V(mid + side * half, top, zc));
            var lidMover = lid.gameObject.AddComponent<WardrobeMover>();
            lidMover.Configure(t => TrunkShake(t, seed()), t => Quaternion.Euler(0f, 0f, -side * LidLean * (1f - F(R.TrunkLid(t)))));
            lidMover.FollowSeed(seed);
            Lid(lid, side, length);
            for (int e = -1; e <= 1; e += 2)
                Part(lid, "RW trunk door board", V(-side * half, -tall * .5f, e * (length - wall) * .5f), V(door * 2f - .06f, tall, wall - .1f), Solid.None);

            // The doors, there only while it is shut; and what shuts them, shoves and moves people.
            var doors = new[]
            {
                Door(b, Names.TrunkDoorS, mid - door, mid + door, y, top, z0, z0 + wall),
                Door(b, Names.TrunkDoorN, mid - door, mid + door, y, top, z1 - wall, z1),
            };
            var root = Root(b, Names.Trunk, Vector3.zero);
            var room = Zone(root, Names.TrunkRoom, V(mid, y + tall * .5f + .2f, zc), V(inside * 2f, tall + .8f, length));
            root.gameObject.AddComponent<WardrobeTrunk>().Configure(room, doors, seed);
            foreach (int s in Sides)
                for (int e = -1; e <= 1; e += 2)
                    Lamp(shell, "Cue trunk " + (e < 0 ? "S" : "N") + Names.Side(s), V(s * (door + .35f), tall + .2f, e * (length - wall) * .5f), .5f, t => R.TrunkCueAt(t));
        }

        static Vector3 TrunkShake(double t, int seed) => V(F(R.TrunkShakeX(t, seed)), 0f, F(R.TrunkShakeZ(t, seed)));

        // A solid nobody sees, switched off until it is needed.
        static BoxCollider Door(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var door = Unseen(Block(b, name, x0, x1, y0, y1, z0, z1)).GetComponent<BoxCollider>();
            door.enabled = false;
            return door;
        }

        // ------------------------------------------------------------------ solids one sees past

        // A still solid the follow camera looks through.
        static GameObject LookThrough(GameObject part)
        {
            part.AddComponent<CameraSeeThrough>();
            return part;
        }

        // A solid nobody sees, and the camera neither.
        static GameObject Unseen(GameObject part)
        {
            var renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = false;
            return LookThrough(part);
        }

        // A flat piece (a picture): `outline` its corners seen from the front (x across, y up) and convex, from z0 to z1.
        static GameObject Cloth(Transform parent, string name, Vector2[] outline, float z0, float z1)
        {
            var go = Prism(parent, name, outline, -z1, -z0, Grey, Solid.None);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            return go;
        }
    }
}
