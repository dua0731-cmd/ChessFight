using System.Collections.Generic;

namespace ChessFight.Network
{
    // The Royal Wardrobe's way, its checkpoints and its beats (R967; laid out anew in R1027, R1028, R1055, R1057, R1060 and R1062). The
    // route is one for both teams and measures how far along a player is: up the wardrobe terraces along their middle line,
    // over their steps' edges (a pawn climbs a ladder inside a wardrobe, which the seed chooses - the line is the same for
    // every seed), across the fork, straight down the middle of the hall between the two lanes of chests - a drop but where they
    // meet (Meets.cs), and as far from the one lane as from the other, so whichever a player chose their place along it is
    // right -, over the landing,
    // along the seam of the two pairs of shears (whoever rides an arm out over the drop is as far along as they have come
    // north), over the cutting table, straight over the first robe rail (whoever rides a robe is as far along as they have
    // come north, on whichever side of the rail they hang), down the middle of the ironing board, over the second rail and
    // into the gate.
    public static partial class RoyalWardrobeRules
    {
        public static readonly double[] RouteX, RouteY, RouteZ;
        public static readonly int[] RouteLeg;
        // Worked out once every table of the other files is there (a partial class's field initializers run file by file, in no
        // order one may count on).
        static RoyalWardrobeRules()
        {
            RouteX = RoutePoints(0);
            RouteY = RoutePoints(1);
            RouteZ = RoutePoints(2);
            RouteLeg = RouteBeats();
            BeatX0 = Beats(i => i == BeatTray ? -VanityRadius : i == BeatCushion ? -CushionRadius : i >= BeatChest0 + 3 && i < BeatChest0 + 6 ? 0 : i >= BeatRail0 ? -WideHalf : -HallHalf);
            BeatX1 = Beats(i => i == BeatTray ? VanityRadius : i == BeatCushion ? CushionRadius : i >= BeatChest0 && i < BeatChest0 + 3 ? 0 : i >= BeatRail0 ? WideHalf : HallHalf);
            BeatY0 = Beats(i => i == BeatFork ? 5 : -1);
            BeatY1 = Beats(i => i == BeatDoorway ? 6 : i == BeatTerraces ? TopY + 2.5 : ShellTop);
            BeatZ0 = Beats(i => BeatZ(i, false));
            BeatZ1 = Beats(i => BeatZ(i, true));
        }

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
            Add(EntryX, Ground, 0, BeatDoorway);
            Add(StartX, Ground, StartZ, BeatDoorway);
            // Over the terraces' steps: the line clears each step's edge.
            Add(0, Ground, TerraceZ0 - 1, BeatTerraces);
            Add(0, TopY, TopZ0 - 1.5, BeatTerraces);
            Add(0, TopY, TopZ0 + 0.5, BeatFork);
            Add(0, TopY, TopZ1 - 0.5, BeatLane);
            Add(0, ChestY, LandZ0 + 1, BeatLanding);
            Add(0, ShearY, LandZ1, BeatShears);
            Add(0, ShearY, TableZ0, BeatTable);
            for (int rail = 0; rail < RailCount; rail++)
            {
                int beat = BeatRail0 + 2 * rail;
                Add(0, RestY(rail), RestZ1(rail), beat);
                Add(0, RestY(rail + 1), RestZ0(rail + 1) + 0.5, rail < RailCount - 1 ? beat + 1 : BeatGate);
            }
            Add(GateX, ExitY, HallZ1, BeatGate);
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

        // CP0..CP8 (the round makes them 400..408 in slot 4): the ground point, the way a respawn faces (degrees from +z toward
        // +x), the width its six spots spread over, and the floor its trigger covers (x0..x1, z0..z1).
        //   0 the doorway   1 the fork on the top gallery (its spots between the two roof doors there): whoever falls off a first
        //   chest comes back here   2 the tray where the lanes meet (R1202): whoever falls off a second chest or a scepter comes
        //   back here   3 the cushion, where they meet again: whoever falls off a third chest comes back here   4 the landing:
        //   whoever falls off the shears comes back here   5 the cutting table   6 the ironing board's south end: whoever an iron
        //   throws off the board comes back here   7 the board's nose: whoever falls off the second rail comes back here   8 the
        //   last platform, before the gate
        // (6 and 7 stand clear of the king's robe, whose fur and collar are solid (R1154): on the bare board before its near edge and
        // after its far one, RoyalWardrobeBuilder.RobeTrim.cs.)
        public const int CheckpointFork = 1, CheckpointTray = 2, CheckpointCushion = 3, CheckpointLanding = 4, CheckpointTable = 5, CheckpointBoard = 6,
                         CheckpointNose = 7, CheckpointLast = 8;
        public static readonly double[] CheckpointX = { EntryX, 0, 0, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointY = { Ground, TopY, ChestY, ChestY, ChestY, RestY(0), BoardY, BoardY, RestY(RailCount) };
        public static readonly double[] CheckpointZ =
        {
            StartZ, TopZ0 + 1.6, VanityZ - 1.9, CushionZ + 0.3, (LandZ0 + LandZ1) / 2, RestZ0(0) + 3, BoardZ0 + 0.7, BoardZ1 - 0.75, RestZ0(RailCount) + 3,
        };
        public static readonly double[] CheckpointYaw = { 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointWidth = { 10, 5, 6, 4, 10, 10, 10, 6, 10 };
        public static readonly double[] CheckpointFloorX0 = { -DoorwayHalf, -TerraceHalf, -VanityRadius, -CushionRadius, -LandHalf, -TableHalf, -BoardHalf, -NoseHalf, -RestHalf };
        public static readonly double[] CheckpointFloorX1 = { DoorwayHalf, TerraceHalf, VanityRadius, CushionRadius, LandHalf, TableHalf, BoardHalf, NoseHalf, RestHalf };
        public static readonly double[] CheckpointFloorZ0 = { 0, TopZ0, VanityZ - VanityRadius, CushionZ - CushionRadius, LandZ0, RestZ0(0), BoardZ0, NoseZ0 + 0.6, RestZ0(RailCount) };
        public static readonly double[] CheckpointFloorZ1 = { DoorwayZ1, TopZ1, VanityZ + VanityRadius, CushionZ + CushionRadius, LandZ1, RestZ1(0), FieldZ0, BoardZ1, RestZ1(RailCount) };

        // ------------------------------------------------------------------ the beats (HUD and CSV), first match wins

        // The tray and the cushion where the lanes meet are their own; between them and the chests the hat boxes (or the
        // scepter) belong to the chest before. BeatLane, the whole of both lanes, is
        // what the route's leg between them is called; no place in them is left to its box.
        public const int BeatDoorway = 0, BeatTerraces = 1, BeatFork = 2, BeatTray = 3, BeatCushion = 4, BeatChest0 = 5, BeatLane = 11, BeatLanding = 12, BeatShears = 13,
                         BeatTable = 14, BeatRail0 = 15, BeatBoard = 16, BeatGate = 18;
        public static readonly string[] BeatLabel =
        {
            "문간", "① 옷장 속으로", "갈림길", "가운데 화장대 쟁반", "가운데 보석 방석", "왼쪽 ① 반지 상자", "왼쪽 ② 지팡이 상자", "왼쪽 ③ 왕관 상자", "오른쪽 ① 티아라 상자", "오른쪽 ② 귀걸이 상자",
            "오른쪽 ③ 큰 상자", "② 장신구 상자 길", "승강장", "③ 재단 가위", "재단대", "④ 예복 걸이 1", "⑤ 다림판", "⑥ 예복 걸이 2", "성문",
        };
        public static readonly double[] BeatX0, BeatX1, BeatY0, BeatY1, BeatZ0, BeatZ1;
        // What the signs at the fork call each lane.
        public static readonly string[] LaneLabel = { "왼쪽 — 박자 길", "오른쪽 — 부대끼는 길" },
                                        LaneHint = { "반지 · 지팡이 · 왕관", "티아라 · 귀걸이 · 큰 상자" };

        static double[] Beats(System.Func<int, double> edge)
        {
            var a = new double[BeatLabel.Length];
            for (int i = 0; i < a.Length; i++) a[i] = edge(i);
            return a;
        }

        // Where a beat begins and ends along the way.
        static double BeatZ(int beat, bool end)
        {
            if (beat == BeatDoorway) return end ? TerraceZ0 : -1;
            if (beat == BeatTerraces) return end ? TopZ0 : TerraceZ0;
            if (beat == BeatFork) return end ? TopZ1 : TopZ0;
            if (beat == BeatTray) return end ? VanityZ + VanityRadius : VanityZ - VanityRadius;
            if (beat == BeatCushion) return end ? CushionZ + CushionRadius : CushionZ - CushionRadius;
            if (beat == BeatLane) return end ? LandZ0 : TopZ1;
            if (beat == BeatLanding) return end ? LandZ1 : LandZ0;
            if (beat == BeatShears) return end ? TableZ0 : LandZ1;
            if (beat == BeatTable) return end ? TableZ1 : TableZ0;
            if (beat == BeatGate) return end ? HallZ1 + 1 : RestZ0(RailCount);
            if (beat < BeatLane)
            {
                int lane = (beat - BeatChest0) / ChestsPerLane, chest = (beat - BeatChest0) % ChestsPerLane;
                if (end) return chest < ChestsPerLane - 1 ? ChestZ0[lane][chest + 1] : LandZ0;
                return chest > 0 ? ChestZ0[lane][chest] : TopZ1;
            }
            int k = (beat - BeatRail0) / 2;
            if ((beat - BeatRail0) % 2 == 0) return end ? RestZ0(k + 1) : RestZ1(k);
            return end ? RestZ1(k + 1) : RestZ0(k + 1);
        }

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
