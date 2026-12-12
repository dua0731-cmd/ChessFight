using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's two lanes of jewelry chests (R1057, the user's plan of 12-11, design §28). From the fork on the top
    // gallery the players choose one: the west lane, "the beat lane" (each chest is a matter of when), or the east lane,
    // "the jostling lane" (each chest is a matter of the others). Each has three open chests, long side along the way, their
    // floors level with the gallery (ChestY) and a drop all round; a board leads from each to the next (west, from the
    // second to the third, the scepter itself). There is no way across between the lanes: the drop is wider than the
    // longest leap. Whoever falls comes back to the fork.
    //   west   the ring chest, the scepter chest, the crown chest
    //   east   the tiara chest, the earring chest, the big trunk
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the lanes

        public const int LaneWest = 0, LaneEast = 1, Lanes = 2, ChestsPerLane = 3;
        // A lane's middle line lies LaneX from the hall's; a chest reaches ChestHalf either side of it and is open ChestIn
        // either side inside, its walls ChestRim over its floor (RimLow on the earring chest, which a hit throws people
        // over), its body down to ChestFoot on a stone pedestal. Boards LaneBoard wide lead from chest to chest through
        // openings as wide in their end walls; from the gallery a board as wide as the chest's inside (ForkZ1 - TopZ1 long).
        public const double LaneX = 7.5, ChestY = TopY, ChestHalf = 3.5, ChestIn = 3.1, ChestRim = 1.2, RimLow = 0.35, ChestFoot = 4.0,
                            LaneBoard = 3.0, ForkZ1 = TopZ1 + 1.5;
        // Where each chest begins and ends along the way: [lane][chest].
        public static readonly double[][] ChestZ0 = { new[] { ForkZ1, 37.5, 50.5 }, new[] { ForkZ1, 35.0, 48.0 } },
                                          ChestZ1 = { new[] { 35.5, 42.5, LandZ0 }, new[] { 33.0, 46.0, LandZ0 } };

        public static int LaneSide(int lane) => lane == LaneWest ? SideWest : SideEast;
        public static double LaneMid(int lane) => LaneSide(lane) * LaneX;
        // The drop between the two lanes.
        public static double LaneGap => 2 * (LaneX - ChestHalf);

        // ------------------------------------------------------------------ west 1: the ring chest

        // RingCount walls across the chest (RingWallTall: nobody gets over), each with one opening RingDoor either side of
        // its ring's middle, the openings by turns on the west and the east side (RingAside from the lane's middle): the way
        // is a zigzag. A gold ring as tall as the opening is wide stands in each (RingOuter outside, RingInner its hole,
        // RingDeep through, its middle RingRise over the floor), held by a gold pin at either side, and turns over and over
        // about the pins - end over end, never edge-on to a side: there is no way past it but through its hole. Under it the
        // floor is open RingSlot either side (the slot of a ring cushion): nobody walks under a ring that lies flat, the way
        // through is a jump, or a jump and a dive.
        //   While its hole faces the way a ring lets a jump or a dive through; lying over, it bars the way.
        //   Its speed is RingRate[0], [1] or [2] (slow, even, fast) for RingStretch each, in an order drawn for every ring and
        //   every three stretches from the round's seed; it eases from and to RingEven over RingEase at either end of a
        //   stretch. Every ring turns over the same way (RingWay).
        // Whoever touches its band is driven off to the side they are on at RingPush and lies RingDown, the faster the ring
        // the harder and the longer. The bots' runs of 12-11 and 12-13 set these: a ring that only staggered (1.8, 2.5 and
        // 3.4 m/s, down 0.5 s by a fast one) cost a jump at the wrong moment nothing - those who never timed it were through
        // the chest as soon as those who waited -, and at 2.4, 3.2, 4.2 m/s and 0.4, 0.7, 1.0 s they still were (14 to 17 s
        // with three to six touches against 17 s with none): a touch has to cost more than the wait for the right moment.
        public const int RingCount = 4, RingRates = 3, RingSlow = 0, RingNormal = 1, RingFast = 2;
        public static readonly double[] RingZ = { 21.6, 25.4, 29.2, 33.0 };
        public const double RingAside = 1.8, RingDoor = 1.3, RingWallThick = 0.6, RingWallTall = 2.4, RingOuter = 1.25, RingInner = 0.95,
                            RingDeep = 0.42, RingRise = 1.25, RingSlot = 0.6;
        public static readonly double[] RingRate = { 40, 80, 160 }, RingPush = { 3.0, 4.0, 5.0 }, RingDown = { 0.8, 1.1, 1.4 };
        public const double RingStretch = 4, RingEase = 0.5, RingEven = 80, RingCycle = RingStretch * RingRates, RingLag = 2.9;
        static readonly int[][] RingOrders =
        {
            new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 },
        };
        const int SaltRings = 401;

        public static int RingSide(int ring) => ring % 2 == 0 ? SideWest : SideEast;
        public static double RingX(int ring) => LaneMid(LaneWest) + RingSide(ring) * RingAside;

        // The degrees a ring turns in the first `u` seconds of a stretch at `rate`.
        static double RingTravel(double rate, double u)
        {
            double e = RingEase, total = 0;
            double a = Math.Min(u, e);
            total += RingEven * a + (rate - RingEven) * a * a / (2 * e);
            if (u > e) total += rate * (Math.Min(u, RingStretch - e) - e);
            if (u > RingStretch - e)
            {
                double b = Math.Min(u, RingStretch) - (RingStretch - e);
                total += rate * b + (RingEven - rate) * b * b / (2 * e);
            }
            return total;
        }

        // The degrees a ring turns in a whole cycle: the same whatever order its speeds come in.
        public static double RingPerCycle
        {
            get
            {
                double sum = 0;
                foreach (double rate in RingRate) sum += RingTravel(rate, RingStretch);
                return sum;
            }
        }

        static int[] RingOrder(int ring, double t, int seed, out long turn, out double tau)
        {
            double clock = t + RingLag * ring;
            turn = (long)Math.Floor(clock / RingCycle);
            tau = Wrap(clock, RingCycle);
            return RingOrders[Mix(seed, SaltRings, turn * 16 + ring) % (uint)RingOrders.Length];
        }

        // Which of its speeds a ring turns at now: RingSlow, RingNormal or RingFast.
        public static int RingPace(int ring, double t, int seed)
        {
            var order = RingOrder(ring, t, seed, out _, out double tau);
            return order[Math.Min(RingRates - 1, (int)(tau / RingStretch))];
        }

        // Which way a ring turns over: 1, its top towards the way on - every ring, every round. Before its hole faces the
        // way its top leans toward whoever comes and its bottom lies beyond, so a jump, or a jump and a dive, taken a
        // moment before it faces goes under the one and over the other. (Until 12-13 the round drew a way for each ring.
        // The bots' ring probes, 214 jumps of ragdoll pawns: turning the other way a ring's bottom band comes up from the
        // comer's side - it swept whoever stood waiting 1.5 m before it, caught every jump taken as it faced (0 of 9) and
        // nearly every dive (1 of 19), and the user's rings are to be passed by a jump or a jump and a dive.)
        public static int RingWay(int ring, int seed) => 1;

        // How far a ring has turned over (degrees, 0..360; 0 and 180: its hole faces the way).
        public static double RingFace(int ring, double t, int seed)
        {
            var order = RingOrder(ring, t, seed, out long turn, out double tau);
            double a = Wrap(RingPerCycle * turn, 360) + 45.0 * ring;
            for (int k = 0; k < RingRates; k++)
            {
                double u = Math.Max(0, Math.Min(RingStretch, tau - k * RingStretch));
                a += RingTravel(RingRate[order[k]], u);
            }
            return Wrap(RingWay(ring, seed) * a, 360);
        }

        // How far from facing the way a ring leans (0 its hole faces the way .. 90 it lies flat).
        public static double RingLean(int ring, double t, int seed) => Math.Abs(Wrap(RingFace(ring, t, seed) + 90, 180) - 90);

        // The lamp over a ring: green slow, blinking at its even speed, red fast.
        public static Cue RingCue(int ring, double t, int seed)
        {
            int pace = RingPace(ring, t, seed);
            return pace == RingSlow ? Cue.Go : pace == RingNormal ? Cue.Warn : Cue.Stop;
        }

        // ------------------------------------------------------------------ west 2: the scepter

        // From the second chest to the third lies a royal scepter, a round shaft ScepterRadius thick from ScepterZ0 in the one
        // chest to ScepterZ1 in the other, over the drop between them, its orb (OrbRadius) in the third chest; its top is a
        // step (ScepterLip) over the chests' floors, its way out of the one chest a notch ScepterNotch either side. It rolls
        // under whoever runs along it, now one way and now the other (two swings of different lengths, so it never quite
        // repeats); its gems blink RollCue before it turns back.
        public const double ScepterRadius = 0.75, ScepterLip = 0.25, ScepterY = ChestY + ScepterLip - ScepterRadius, ScepterZ0 = 41.7, ScepterZ1 = 51.4,
                            ScepterFloorZ1 = 41.6, OrbRadius = 1.0, OrbZ = 51.9, OrbFloorZ0 = 52.9, ScepterNotch = 0.8;
        public const double RollA = 80, RollAPeriod = 9, RollB = 35, RollBPeriod = 5.2, RollCue = 0.8;

        // Degrees the scepter has rolled, and how fast it rolls (degrees a second): positive, its top goes west.
        public static double ScepterRoll(double t) =>
            RollA * Math.Sin(2 * Math.PI * (t / RollAPeriod % 1.0)) + RollB * Math.Sin(2 * Math.PI * (t / RollBPeriod % 1.0));
        public static double ScepterRate(double t) =>
            RollA * 2 * Math.PI / RollAPeriod * Math.Cos(2 * Math.PI * (t / RollAPeriod % 1.0)) +
            RollB * 2 * Math.PI / RollBPeriod * Math.Cos(2 * Math.PI * (t / RollBPeriod % 1.0));
        // The speed it carries whoever stands on it sideways, at most (m/s): the pawn goes along as its hips would (RagdollPawn
        // asks a moving floor how fast it goes there), PawnHips over the shaft's top.
        public static double ScepterFastest =>
            (RollA * 2 * Math.PI / RollAPeriod + RollB * 2 * Math.PI / RollBPeriod) * Math.PI / 180 * (ScepterRadius + PawnHips);

        // The gems: blinking when it is about to turn back within RollCue, else dark.
        public static Cue ScepterCueAt(double t)
        {
            bool now = ScepterRate(t) >= 0;
            for (int i = 1; i <= 8; i++)
                if (ScepterRate(t + RollCue * i / 8) >= 0 != now) return Cue.Warn;
            return Cue.Off;
        }

        // ------------------------------------------------------------------ west 3: the crown

        // A giant crown about (LaneMid(LaneWest), CrownZ), CrownOuter out and its band CrownBand through and CrownTall tall, as
        // wide as the chest: it hangs on a chain, goes up CrownLift (CrownRise) and stays up CrownUp - run under it -, drops
        // (CrownDrop) and stands CrownDown: whoever is inside is trapped until it goes up again. Whoever is under its band as
        // it comes down is pushed in or out, the nearer way.
        public const double CrownZ = 56.3, CrownOuter = 2.95, CrownBand = 0.35, CrownTall = 1.6, CrownLift = 2.2, CrownRise = 1.0, CrownUp = 3.0,
                            CrownDrop = 0.5, CrownDown = 2.5, CrownCycle = CrownRise + CrownUp + CrownDrop + CrownDown, CrownCue = 1.0, CrownPush = 2.5;

        // How far the crown hangs over the chest's floor.
        public static double CrownHeight(double t)
        {
            double tau = Wrap(t, CrownCycle);
            if (tau < CrownRise) return CrownLift * Smooth(tau / CrownRise);
            tau -= CrownRise;
            if (tau < CrownUp) return CrownLift;
            tau -= CrownUp;
            if (tau >= CrownDrop) return 0;
            double u = tau / CrownDrop;
            return CrownLift * (1 - u * u);
        }

        // Whether its band comes down on whoever is under it: from just before it drops until a moment after it stands.
        public static bool CrownBites(double t)
        {
            double tau = Wrap(t, CrownCycle), drop = CrownRise + CrownUp;
            return tau >= drop - 0.05 && tau < drop + CrownDrop + 0.5;
        }

        // Green while it hangs up, blinking CrownCue before it drops, red while it drops, stands and rises.
        public static Cue CrownCueAt(double t)
        {
            double tau = Wrap(t, CrownCycle), drop = CrownRise + CrownUp;
            if (tau < CrownRise * 0.6 || tau >= drop) return Cue.Stop;
            return tau < drop - CrownCue ? Cue.Go : Cue.Warn;
        }

        // ------------------------------------------------------------------ east 1: the tiara chest

        // TiaraCount tiaras across the chest, TiaraWide wide, each sliding TiaraSlide either side of the lane's middle in its
        // own time. A tiara is low at its two ends (TiaraEnd wide, TiaraLow tall: a jump goes over), its shoulders
        // (TiaraShoulder wide, TiaraMid tall) and its middle (TiaraHigh) stop anyone; between an end and the chest's side a
        // gap opens and shuts. Its end drives whoever it catches out of the way, before it or behind it, at TiaraPush.
        public const int TiaraCount = 4;
        public static readonly double[] TiaraZ = { 21.4, 24.7, 28.0, 31.2 }, TiaraPeriod = { 3.4, 4.2, 2.8, 3.6 }, TiaraPhase = { 0, 0.4, 0.15, 0.7 };
        public const double TiaraWide = 4.0, TiaraEnd = 0.9, TiaraLow = 0.5, TiaraShoulder = 0.45, TiaraMid = 1.15, TiaraHigh = 2.2, TiaraThick = 0.35,
                            TiaraSlide = 1.0, TiaraPush = 2.6;

        // How far from the lane's middle a tiara's middle is.
        public static double TiaraX(int i, double t) => TiaraSlide * Math.Sin(2 * Math.PI * (t / TiaraPeriod[i] % 1.0 + TiaraPhase[i]));
        public static double TiaraFastest(int i) => 2 * Math.PI * TiaraSlide / TiaraPeriod[i];
        // The gap between a tiara's end and the chest's side on `side`.
        public static double TiaraGap(int i, int side, double t) => ChestIn - TiaraWide / 2 - side * TiaraX(i, t);

        // ------------------------------------------------------------------ east 2: the earring chest

        // An earring tree (its pole PoleRadius thick) in the middle of the chest swings EarringCount drops round: for
        // EarringSlow seconds at EarringCreep degrees a second, close in (EarringNear) - there is a lane either side between
        // the drops and the low rim -, then, over EarringRamp, faster and farther out, for EarringFast seconds at EarringRush
        // and EarringFar, as far as the rim; and back. By the pole nothing reaches. A drop throws whoever it hits out from
        // the pole (EarringOut of the push; the rest along its swing) and up at EarringLift - a fast one over the low rim,
        // into the drop (12-13: thrown along its swing, as a drop first did, nobody went over the rim: on the chest's long
        // sides that way is along the chest).
        public const int EarringCount = 4;
        public const double EarringZ = 40.5, EarringSlow = 3.0, EarringRamp = 1.0, EarringFast = 3.0, EarringCycle = EarringSlow + EarringFast + 2 * EarringRamp,
                            EarringCreep = 30, EarringRush = 110, EarringNear = 1.5, EarringFar = 2.65, EarringBall = 0.5, EarringRise = 0.75,
                            PoleRadius = 0.35, PoleTall = 5.0, EarringOut = 0.8, EarringLift = 3.2;

        public static double EarringPerCycle => EarringCreep * EarringSlow + EarringRush * EarringFast + (EarringCreep + EarringRush) * EarringRamp;

        // How far the tree has turned (degrees, 0..360).
        public static double EarringTurn(double t)
        {
            long n = (long)Math.Floor(t / EarringCycle);
            double tau = Wrap(t, EarringCycle), a = Wrap(EarringPerCycle * n, 360), d = (EarringRush - EarringCreep) / (2 * EarringRamp);
            double u = Math.Min(tau, EarringSlow);
            a += EarringCreep * u;
            u = Math.Max(0, Math.Min(EarringRamp, tau - EarringSlow));
            a += EarringCreep * u + d * u * u;
            u = Math.Max(0, Math.Min(EarringFast, tau - EarringSlow - EarringRamp));
            a += EarringRush * u;
            u = Math.Max(0, tau - EarringSlow - EarringRamp - EarringFast);
            a += EarringRush * u - d * u * u;
            return Wrap(a, 360);
        }

        // How much of its swing it has (0 slow .. 1 fast).
        public static double EarringShare(double t)
        {
            double tau = Wrap(t, EarringCycle);
            if (tau < EarringSlow) return 0;
            tau -= EarringSlow;
            if (tau < EarringRamp) return Smooth(tau / EarringRamp);
            tau -= EarringRamp;
            return tau < EarringFast ? 1 : 1 - Smooth((tau - EarringFast) / EarringRamp);
        }

        // How far from the pole the drops swing; the plan angle of a drop (degrees from +z toward +x).
        public static double EarringReach(double t) => EarringNear + (EarringFar - EarringNear) * EarringShare(t);
        public static double EarringAngle(int drop, double t) => Wrap(EarringTurn(t) + 360.0 * drop / EarringCount, 360);

        // Green while it creeps, blinking the last second of that, red while it swings out.
        public static Cue EarringCueAt(double t)
        {
            double tau = Wrap(t, EarringCycle);
            return tau < EarringSlow - 1 ? Cue.Go : tau < EarringSlow ? Cue.Warn : Cue.Stop;
        }

        // ------------------------------------------------------------------ east 3: the big trunk

        // A trunk as big as a room, its walls TrunkTall, its two end walls open TrunkDoor either side of the lane's middle.
        // Inside, dividers (DividerZ) leave a gap DividerGap wide - two pawns squeeze through it - by turns at the west and
        // the east side. Its lid stands open TrunkOpen (warning over the last TrunkCue), slams (TrunkSlam), and stays shut
        // TrunkShut while the trunk shakes; the moment it opens again (TrunkLift) everyone inside is somewhere else inside
        // it: TrunkSpots places, each person a different one, drawn from the round's seed and the slam's number. Nothing is
        // gained by sneaking on while it is shut, and alone, sprinting, one just makes it through one opening.
        public const double TrunkTall = 2.2, TrunkWall = 0.4, TrunkDoor = 1.5, DividerThick = 0.4, DividerGap = 1.25, TrunkOpen = 7.0, TrunkCue = 1.5,
                            TrunkSlam = 0.25, TrunkShut = 3.0, TrunkLift = 0.75, TrunkCycle = TrunkOpen + TrunkSlam + TrunkShut + TrunkLift,
                            TrunkShove = 1.3, TrunkShoveEvery = 0.7, TrunkShake = 0.07;
        public static readonly double[] DividerZ = { 51.2, 54.2, 57.2 };
        static readonly double[] TrunkSpotAcross = { -2.2, -0.75, 0.75, 2.2 };
        const int SaltTrunk = 501;

        public static double TrunkZ0 => ChestZ0[LaneEast][2];
        public static double TrunkZ1 => ChestZ1[LaneEast][2];
        public static int TrunkRooms => DividerZ.Length + 1;
        public static int TrunkSpots => TrunkRooms * TrunkSpotAcross.Length;

        // Which side of the lane's middle a divider's gap is, and its middle.
        public static int DividerSide(int divider) => divider % 2 == 0 ? SideWest : SideEast;
        public static double DividerGapX(int divider) => LaneMid(LaneEast) + DividerSide(divider) * (ChestIn - DividerGap / 2);

        // The slam's number: it goes up as the lid begins to open.
        public static long TrunkTurn(double t) => (long)Math.Floor(t / TrunkCycle);

        // How far shut the lid is (0 open .. 1 shut).
        public static double TrunkLid(double t)
        {
            double tau = Wrap(t, TrunkCycle) - TrunkOpen;
            if (tau < 0) return 0;
            if (tau < TrunkSlam) return tau / TrunkSlam * (tau / TrunkSlam);
            tau -= TrunkSlam;
            return tau < TrunkShut ? 1 : 1 - Smooth((tau - TrunkShut) / TrunkLift);
        }

        // Whether it is shut: nobody in or out.
        public static bool TrunkShutAt(double t)
        {
            double tau = Wrap(t, TrunkCycle) - TrunkOpen - TrunkSlam;
            return tau >= 0 && tau < TrunkShut;
        }

        public static Cue TrunkCueAt(double t)
        {
            double tau = Wrap(t, TrunkCycle);
            return tau >= TrunkOpen ? Cue.Stop : tau >= TrunkOpen - TrunkCue ? Cue.Warn : Cue.Go;
        }

        // The shaking of the shut trunk: metres it stands off to the side and along the way (pictures only; the people
        // inside are shoved by TrunkShoveAngle), a different rattle every slam.
        public static double TrunkShakeX(double t, int seed)
        {
            if (!TrunkShutAt(t)) return 0;
            double f = 6 + Mix(seed, SaltTrunk, TrunkTurn(t) * 64 + 40) % 5;
            return TrunkShake * Math.Sin(2 * Math.PI * (f * t % 1.0));
        }

        public static double TrunkShakeZ(double t, int seed)
        {
            if (!TrunkShutAt(t)) return 0;
            double f = 7 + Mix(seed, SaltTrunk, TrunkTurn(t) * 64 + 41) % 5;
            return TrunkShake * 0.7 * Math.Sin(2 * Math.PI * (f * t % 1.0) + 1.1);
        }

        // Which way the shaking throws everybody inside (degrees from +z toward +x), a new way every TrunkShoveEvery; and
        // the number of that shove, so it is given once.
        public static long TrunkShoveNumber(double t) => (long)Math.Floor(t / TrunkShoveEvery);
        public static double TrunkShoveAngle(long shove, int seed) => Mix(seed, SaltTrunk + 1, shove) % 360;

        // The place the k-th person inside is put when the lid of slam `turn` opens: the k-th of the spots in the order the
        // seed and the slam draw.
        public static int TrunkSpotOf(long turn, int k, int seed)
        {
            int count = TrunkSpots, want = ((k % count) + count) % count;
            for (int s = 0; s < count; s++)
            {
                uint own = Mix(seed, SaltTrunk, turn * 64 + s);
                int rank = 0;
                for (int other = 0; other < count; other++)
                {
                    if (other == s) continue;
                    uint theirs = Mix(seed, SaltTrunk, turn * 64 + other);
                    if (theirs < own || (theirs == own && other < s)) rank++;
                }
                if (rank == want) return s;
            }
            return 0;
        }

        public static int TrunkSpotRoom(int spot) => spot / TrunkSpotAcross.Length;
        public static double TrunkSpotX(int spot) => LaneMid(LaneEast) + TrunkSpotAcross[spot % TrunkSpotAcross.Length];
        public static double TrunkSpotZ(int spot) => (TrunkRoomZ0(TrunkSpotRoom(spot)) + TrunkRoomZ1(TrunkSpotRoom(spot))) / 2;
        // A room of the trunk along the way: between its walls' and dividers' faces.
        public static double TrunkRoomZ0(int room) => room == 0 ? TrunkZ0 + TrunkWall : DividerZ[room - 1] + DividerThick / 2;
        public static double TrunkRoomZ1(int room) => room == TrunkRooms - 1 ? TrunkZ1 - TrunkWall : DividerZ[room] - DividerThick / 2;

        // Metres from the trunk's south opening to its north one through its gaps: what one opening has to be enough for.
        public static double TrunkWay
        {
            get
            {
                double x = LaneMid(LaneEast), z = TrunkZ0, sum = 0;
                for (int d = 0; d < DividerZ.Length; d++)
                {
                    double gx = DividerGapX(d), gz = DividerZ[d];
                    sum += Math.Sqrt((gx - x) * (gx - x) + (gz - z) * (gz - z));
                    x = gx;
                    z = gz;
                }
                double ex = LaneMid(LaneEast), ez = TrunkZ1;
                return sum + Math.Sqrt((ex - x) * (ex - x) + (ez - z) * (ez - z));
            }
        }
    }
}
