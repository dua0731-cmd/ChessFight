using System;

namespace ChessFight.Network
{
    // Where the Royal Wardrobe's two lanes meet (R1202, 2026-12-27). The user, 12-27: "옷방 중간에 양쪽으로 나뉘는 구간이 있는데, 너무
    // 길게 나뉜 상태로 유지 돼. 서로 치고박고 싸우는 상황이 줄어들거야" - and of the three plans put to them (design §37) "사이마다
    // 만나기". Two places in the hall's middle, level with the chests, a drop all round and no railing:
    //   the tray      a dressing table's round tray (Vanity ...; the staff chest's own tray is another) between the first chests and the second ones: hat boxes lead onto it from
    //                 either lane and off it to either. Two scent bottles stand on it (below): whoever dives onto a bottle's
    //                 rubber bulb blows a puff over the hat boxes that lead away on that side.
    //   the cushion   a jewel cushion between the second chests and the third ones: either lane's rolling scepter comes in
    //                 over the drop, slantwise, and hat boxes lead off it to either lane.
    // Both are checkpoints (Route.cs). The six chests stand where they stood.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the tray and the cushion

        // Their middles lie on the hall's middle line (x 0). JarRadius: the powder jar in the tray's middle, JarTall tall.
        public const double VanityZ = 41.2, VanityRadius = 4.4, CushionZ = 62.4, CushionRadius = 2.6, JarRadius = 0.6, JarTall = 0.95;

        // ------------------------------------------------------------------ the hat boxes

        // PadCount round hat boxes on stands, PadRadius round, their lids level with the chests' floors: each a run's jump
        // from what lies before it, and whoever misses one falls to the hall's floor. PadIn[lane]: the ones from a lane's first
        // chest to the tray, in order; PadOn[lane]: from the tray to its second chest; PadOff[lane]: from the cushion to its third.
        public const int PadCount = 9;
        public const double PadRadius = 0.8;
        public static readonly double[] PadX = { -5.6, 7.3, 5.75, -5.75, -7.3, 5.6, -4.36, -7.1, 4.72 },
                                        PadZ = { 37.7, 35.2, 37.85, 44.55, 47.2, 44.7, 64.49, 65.8, 63.25 };
        public static readonly int[][] PadIn = { new[] { 0 }, new[] { 1, 2 } }, PadOn = { new[] { 3, 4 }, new[] { 5 } }, PadOff = { new[] { 6, 7 }, new[] { 8 } };

        // The way into a third chest from the south: its end wall is open so far either side of the lane's middle (the trunk's
        // porch has no wall). It is as wide as the scepter's orb was that lay in it until R1202.
        public const double ThirdDoor = 0.95;

        // How far apart two hat boxes' rims are; a hat box and the tray or the cushion; a hat box and a chest's way in or out
        // (the end of `chest` to the north or the south).
        public static double PadToPad(int a, int b) => Far(PadX[a] - PadX[b], PadZ[a] - PadZ[b]) - 2 * PadRadius;
        public static double PadToVanity(int pad) => Far(PadX[pad], PadZ[pad] - VanityZ) - VanityRadius - PadRadius;
        public static double PadToCushion(int pad) => Far(PadX[pad], PadZ[pad] - CushionZ) - CushionRadius - PadRadius;
        public static double PadToChest(int pad, int lane, int chest, bool north)
        {
            double open = chest < 2 ? LaneBoard / 2 : lane == LaneWest ? ThirdDoor : ChestIn, off = Math.Max(0, Math.Abs(PadX[pad] - LaneMid(lane)) - open);
            return Far(off, PadZ[pad] - (north ? ChestZ1[lane][chest] : ChestZ0[lane][chest])) - PadRadius;
        }

        static double Far(double x, double z) => Math.Sqrt(x * x + z * z);

        // ------------------------------------------------------------------ the scepters

        // From a second chest one steps out through its north end wall (DoorHalf either side of the middle) onto a porch
        // PorchDeep deep, from PorchOut on the lane's outer side of its middle to PorchIn on its inner side, railed but for
        // that inner side. There a royal scepter lies over the drop to the cushion: a round shaft ScepterRadius thick from
        // (ScepterX0, ScepterZ0), its middle line aimed at the cushion's middle, ScepterSunk deep into the cushion, its end
        // round. Its top is a step (ScepterLip) over the floors. It rolls under whoever runs along it, now one way and now
        // the other (two swings of different lengths, so it never quite repeats); its gems blink RollCue before it turns
        // back. The east's is ScepterLag[lane] ahead of the west's in its swings.
        public const double DoorHalf = 0.8, PorchOut = 1.7, PorchIn = 0.9, PorchDeep = 1.7, PorchThick = 0.5;
        public const double ScepterRadius = 0.75, ScepterLip = 0.25, ScepterY = ChestY + ScepterLip - ScepterRadius, ScepterOn = 0.4, ScepterSunk = 0.45;
        public const double RollA = 80, RollAPeriod = 9, RollB = 35, RollBPeriod = 5.2, RollCue = 0.8;
        public static readonly double[] ScepterLag = { 0, 4.1 };
        public static double ScepterX0(int lane) => LaneMid(lane) - LaneSide(lane) * (PorchIn - ScepterOn);
        public static double ScepterZ0(int lane) => ChestZ1[lane][1] + PorchDeep / 2;
        // Degrees from +z toward +x; how long the shaft is; a point `along` it from its near end and `across` to its right.
        public static double ScepterYaw(int lane) => Math.Atan2(-ScepterX0(lane), CushionZ - ScepterZ0(lane)) * 180 / Math.PI;
        public static double ScepterLong(int lane) => Far(ScepterX0(lane), CushionZ - ScepterZ0(lane)) - CushionRadius + ScepterSunk;
        public static double ScepterX(int lane, double along, double across = 0)
        {
            double a = ScepterYaw(lane) * Math.PI / 180;
            return ScepterX0(lane) + along * Math.Sin(a) + across * Math.Cos(a);
        }
        public static double ScepterZ(int lane, double along, double across = 0)
        {
            double a = ScepterYaw(lane) * Math.PI / 180;
            return ScepterZ0(lane) + along * Math.Cos(a) - across * Math.Sin(a);
        }
        // The other way round: how far along a scepter's line a point lies, and how far to its right.
        public static double ScepterAlong(int lane, double x, double z)
        {
            double a = ScepterYaw(lane) * Math.PI / 180;
            return (x - ScepterX0(lane)) * Math.Sin(a) + (z - ScepterZ0(lane)) * Math.Cos(a);
        }
        public static double ScepterAcross(int lane, double x, double z)
        {
            double a = ScepterYaw(lane) * Math.PI / 180;
            return (x - ScepterX0(lane)) * Math.Cos(a) - (z - ScepterZ0(lane)) * Math.Sin(a);
        }
        // The drop under it, from the porch's edge to the cushion's.
        public static double ScepterOver(int lane) => ScepterLong(lane) - ScepterSunk - ScepterOn / Math.Abs(Math.Sin(ScepterYaw(lane) * Math.PI / 180));

        // The earring chest's rim is low (RimLow); over its inner corner by the cushion a screen stands as high as the other
        // chests' rims, from ScreenZ0 on and along the end wall there: without it a leap from that corner missed out the scepter.
        public const double ScreenZ0 = 54.8;

        // Degrees a scepter has rolled, and how fast it rolls (degrees a second): positive, its top goes to the
        // left of the way along it.
        public static double ScepterRoll(int lane, double t) => ScepterRoll(t + ScepterLag[lane]);
        public static double ScepterRate(int lane, double t) => ScepterRate(t + ScepterLag[lane]);
        public static Cue ScepterCueAt(int lane, double t) => ScepterCueAt(t + ScepterLag[lane]);
        static double ScepterRoll(double t) =>
            RollA * Math.Sin(2 * Math.PI * (t / RollAPeriod % 1.0)) + RollB * Math.Sin(2 * Math.PI * (t / RollBPeriod % 1.0));
        static double ScepterRate(double t) =>
            RollA * 2 * Math.PI / RollAPeriod * Math.Cos(2 * Math.PI * (t / RollAPeriod % 1.0)) +
            RollB * 2 * Math.PI / RollBPeriod * Math.Cos(2 * Math.PI * (t / RollBPeriod % 1.0));
        // The speed it carries whoever stands on it sideways, at most (m/s): the pawn goes along as its hips would (RagdollPawn
        // asks a moving floor how fast it goes there), PawnHips over the shaft's top.
        public static double ScepterFastest =>
            (RollA * 2 * Math.PI / RollAPeriod + RollB * 2 * Math.PI / RollBPeriod) * Math.PI / 180 * (ScepterRadius + PawnHips);

        // The gems: blinking when it is about to turn back within RollCue, else dark.
        static Cue ScepterCueAt(double t)
        {
            bool now = ScepterRate(t) >= 0;
            for (int i = 1; i <= 8; i++)
                if (ScepterRate(t + RollCue * i / 8) >= 0 != now) return Cue.Warn;
            return Cue.Off;
        }

        // ------------------------------------------------------------------ the scent bottles on the tray

        // BottleCount scent bottles, one a side, at (BottleX, BottleZ), each looking BottleYaw degrees (from +z toward +x) at
        // the hat boxes that lead off the tray on its side; its rubber bulb lies BulbBack behind it, BulbRadius round. Whoever
        // dives onto the bulb sets it off: the bottle swells for ScentSwell - what is coming shows -, then puffs for ScentPuff
        // and gets its breath back for ScentRest. The puff goes ScentReach far, ScentHalf degrees either side of its middle (and
        // ScentMouth wide at the nozzle), and drives everybody in it - either team, the presser's friends too - along its way at
        // ScentPush (up at ScentLift), lying ScentDown. Behind the bottle nobody is touched.
        public const int BottleCount = 2;
        public static readonly double[] BottleX = { -2.3, 2.3 }, BottleYaw = { -60, 58 };
        public const double BottleZ = 43.2, BottleRadius = 0.45, BottleTall = 1.25, NozzleUp = 0.75, BulbBack = 1.15, BulbRadius = 0.36, BulbUp = 0.36, BulbTouch = 0.25;
        public const double ScentSwell = 0.6, ScentPuff = 1.0, ScentRest = 8.0, ScentCycle = ScentSwell + ScentPuff + ScentRest, ScentReach = 7.0, ScentHalf = 19,
                            ScentMouth = 0.35, ScentUnder = 0.6, ScentPush = 4.5, ScentLift = 0.8, ScentDown = 0.7, ScentAgain = 0.8;

        public static double BulbX(int bottle) => BottleX[bottle] - BulbBack * Math.Sin(BottleYaw[bottle] * Math.PI / 180);
        public static double BulbZ(int bottle) => BottleZ - BulbBack * Math.Cos(BottleYaw[bottle] * Math.PI / 180);

        // `since`: seconds since its bulb was pressed (negative: it is ready).
        public static bool ScentReady(double since) => since < 0 || since >= ScentCycle;
        public static bool ScentPuffs(double since) => since >= ScentSwell && since < ScentSwell + ScentPuff;
        // How swollen the bottle is (0..1), how far out the puff has come (0..1), how full the bulb is (1 ready .. 0 pressed flat).
        public static double ScentSwollen(double since)
        {
            if (since < 0 || since >= ScentSwell + 0.25) return 0;
            return since < ScentSwell ? Smooth(since / ScentSwell) : 1 - (since - ScentSwell) / 0.25;
        }
        public static double ScentOut(double since)
        {
            if (!ScentPuffs(since)) return 0;
            double u = since - ScentSwell;
            return Math.Min(1.0, Math.Min(u, ScentPuff - u) / 0.15);
        }
        public static double BulbFull(double since)
        {
            if (ScentReady(since)) return 1;
            return since < 0.1 ? 1 - since / 0.1 : since < ScentSwell + ScentPuff ? 0 : Smooth((since - ScentSwell - ScentPuff) / ScentRest);
        }

        // Whether a point (a pawn's hips) lies where a bottle's puff goes.
        public static bool InScent(int bottle, double x, double y, double z)
        {
            double a = BottleYaw[bottle] * Math.PI / 180, dx = x - BottleX[bottle], dz = z - BottleZ;
            double along = dx * Math.Sin(a) + dz * Math.Cos(a), across = Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a));
            return along >= BottleRadius && along <= ScentReach && across <= ScentMouth + along * Math.Tan(ScentHalf * Math.PI / 180) &&
                   y >= ChestY - ScentUnder && y <= ChestY + PawnTall + JumpRise;
        }

        // A bottle's state as the host sends it in one byte: 0 ready, else the ScentTick it is in since its bulb was pressed.
        public const double ScentTick = 0.04;
        public static int ScentCode(double since) => ScentReady(since) ? 0 : Math.Min(255, 1 + (int)Math.Floor(since / ScentTick + 1e-6));
        public static double ScentSince(int code) => code <= 0 ? -1 : (code - 1) * ScentTick;
    }
}
