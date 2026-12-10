using System.Collections.Generic;

namespace ChessFight.Network
{
    // The Royal Wardrobe's one way, its checkpoints and its beats (R967; laid out anew in R1027, R1028 and R1055). The route
    // runs over real floors so the HUD's progress line and the section checks agree: up the wardrobe terraces along their
    // middle line, over their steps' edges (a pawn climbs a ladder inside a wardrobe, which the seed chooses - the line is the
    // same for every seed), along the top gallery to the west pearl way and on its inner string's tops to the clasp
    // platform, to the slide's mouth and down its middle line, over the merge floor to rail 1, on the robes where a hanging
    // pawn's middle is (the hem + RouteOnRobe) round rail 1 and rail 2, and over the west landing to the gate. The fall
    // onto the dress is a way off the route (its own beat and checkpoint).
    public static partial class RoyalWardrobeRules
    {
        public const double RouteOnRobe = 1.2, RouteRailStep = 30;
        public static readonly double[] RouteX = RoutePoints(0), RouteY = RoutePoints(1), RouteZ = RoutePoints(2);
        public static readonly int[] RouteLeg = RouteBeats();

        // The points in order, and the beat of the leg each one starts (the last one starts none).
        static List<double[]> Route(out List<int> beats)
        {
            var p = new List<double[]>();
            var b = new List<int>();
            beats = b;
            void Add(double x, double y, double z, int beat)
            {
                p.Add(new[] { x, y, z });
                b.Add(beat);
            }
            double first = NeckZ0 + PearlLip + PearlFlat / 2, last = NeckZ1 - PearlLip - PearlFlat / 2, wx = StrandX(0, 0);
            Add(EntryX, Ground, 0, BeatDoorway);
            Add(StartX, Ground, StartZ, BeatDoorway);
            // Over the terraces' steps: the line clears each step's edge.
            Add(0, Ground, TerraceZ0 - 1, BeatTerraces);
            Add(0, TopY, TopZ0 - 1.5, BeatTerraces);
            Add(0, TopY, TopZ1 - 0.5, BeatTerraces);
            Add(wx, TopY, TopZ1 - 0.5, BeatPearls);
            Add(wx, WayY, first, BeatPearls);
            Add(wx, WayY, last, BeatClasp);
            Add(wx, ClaspY, ClaspZ0 + 1, BeatClasp);
            Add(SlideCX + SlideRadius, ClaspY, ClaspZ1 - 0.5, BeatClasp);
            for (int deg = 0; deg <= 90; deg += 15)
                Add(SlideX(deg, SlideRadius), SlideTop(deg, SlideRadius), SlideZ(deg, SlideRadius), deg < 90 ? BeatSlide : BeatMerge);
            for (double deg = 0; deg <= 180 + 1e-9; deg += RouteRailStep) Add(RailPointX(1, deg), Hem(1, deg) + RouteOnRobe, RailPointZ(deg), BeatRails);
            for (double deg = 0; deg >= -180 - 1e-9; deg -= RouteRailStep)
                Add(RailPointX(2, deg), Hem(2, deg) + RouteOnRobe, RailPointZ(deg), deg > -180 ? BeatRails : BeatWest);
            Add(WestX1 - 1, WestY, RailZ, BeatWest);
            Add(GateX, WestY, HallZ1 - 4, BeatGate);
            Add(GateX, WestY, HallZ1, BeatGate);
            return p;
        }

        static double[] RoutePoints(int axis)
        {
            var points = Route(out _);
            var a = new double[points.Count];
            for (int i = 0; i < a.Length; i++) a[i] = points[i][axis];
            return a;
        }

        static int[] RouteBeats()
        {
            Route(out var beats);
            beats.RemoveAt(beats.Count - 1);
            return beats.ToArray();
        }

        // CP0..CP6 (the round makes them 400..406 in slot 4): the ground point, the way a respawn faces (degrees from +z toward
        // +x), the width its six spots spread over, and the floor its trigger covers (x0..x1, z0..z1).
        //   0 the doorway   1 the top gallery (its spots between the two roof doors there)   2 the clasp platform
        //   3 the dress (a fall from the pearls; its spots between two ridges, in the dress's west half by its way off and
        //     west of where the figure-eight iron ever reaches)
        //   4 the merge floor (its spots north of the slide's run-out, facing rail 1)   5 the hat-box island
        //   6 the west landing (past the robes: nobody climbs them again)
        public static readonly double[] CheckpointX = { EntryX, 0, 0, -12.5, MergeX0 + 3, (MidX0 + MidX1) / 2, GateX };
        public static readonly double[] CheckpointY = { Ground, TopY, ClaspY, Ground, Ground, MidY, WestY };
        public static readonly double[] CheckpointZ = { StartZ, TopZ0 + 1.6, ClaspZ0 + 2, RidgeZ0 + RidgePitch * 5.5, RailZ + 5.9, (MidZ0 + MidZ1) / 2, RailZ };
        public static readonly double[] CheckpointYaw = { 0, 0, 0, 0, 270, 270, 0 };
        public static readonly double[] CheckpointWidth = { 10, 4, 10, 4, 4, 5, 7 };
        public static readonly double[] CheckpointFloorX0 = { -DoorwayHalf, -TerraceHalf, -ClaspHalf, DressX0, MergeX0, MidX0, WestX0 };
        public static readonly double[] CheckpointFloorX1 = { DoorwayHalf, TerraceHalf, ClaspHalf, DressX1, MergeX1, MidX1, WestX1 };
        public static readonly double[] CheckpointFloorZ0 = { 0, TopZ0, ClaspZ0, DressZ0, MergeZ0, MidZ0, WestZ0 };
        public static readonly double[] CheckpointFloorZ1 = { DoorwayZ1, TopZ1, ClaspZ1, DressZ1, MergeZ1, MidZ1, WestZ1 };

        // ------------------------------------------------------------------ the beats (HUD and CSV), first match wins

        // The west landing and the gate come before the robes, whose box runs on under the landing (the floor a robe drops
        // a pawn onto).
        public const int BeatDoorway = 0, BeatTerraces = 1, BeatPearls = 2, BeatClasp = 3, BeatDress = 4, BeatMerge = 5, BeatSlide = 6,
                         BeatWest = 7, BeatGate = 8, BeatRails = 9;
        public static readonly string[] BeatLabel =
        {
            "문간", "① 옷장 속으로", "② 진주 목걸이 길", "걸쇠 단", "③ 다림판", "합류", "미끄럼틀", "서쪽 승강장", "성문", "④ 예복 걸이",
        };
        public static readonly double[] BeatX0 = { -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, MergeX0, -HallHalf, HallWestX, HallWestX, HallWestX },
                                        BeatX1 = { HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, SlideFootX, NorthX1, WestX1, WestX1, MergeX0 },
                                        BeatY0 = { -1, -1, 5, 5, -1, -1, -1, 5, 5, -1 },
                                        BeatY1 = { 6, TopY + 2.5, ShellTop, ShellTop, 5, 3, ClaspY + 2, ShellTop, ShellTop, ShellTop },
                                        BeatZ0 = { -1, TerraceZ0, NeckZ0, ClaspZ0, DressZ0, NorthZ0, ClaspZ1, NorthZ0, WestTongueZ1, NorthZ0 },
                                        BeatZ1 = { TerraceZ0, NeckZ0, ClaspZ0, ClaspZ1, DressZ1, HallZ1, HallZ1, WestTongueZ1, HallZ1 + 1, HallZ1 };

        public static double RouteLength
        {
            get
            {
                double sum = 0;
                for (int i = 1; i < RouteX.Length; i++)
                {
                    double dx = RouteX[i] - RouteX[i - 1], dy = RouteY[i] - RouteY[i - 1], dz = RouteZ[i] - RouteZ[i - 1];
                    sum += System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                }
                return sum;
            }
        }

        // The beat a section-frame point is in (the first box that holds it), or -1: PawnRushSection.BeatAt in double.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatLabel.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }
    }
}
