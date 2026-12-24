using System;

namespace ChessFight.Network
{
    // ① The fountain court (분수 안뜰) and the baptismal font in it (세례반 소용돌이, R1131 v3, 12-23; its water, its jet and its
    // dishes' ways again the same day, once the user had tried it; v8, 12-25: under the open sky, one ring wider) - the user's first course (their words: PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3.11
    // and 3.12). What is theirs: a round font for an arena; candle dishes afloat in two rings, the outer turning clockwise, the
    // inner against it; a dish with two or more on it leans to where they stand and its edge turns slippery; an angel's
    // fountain in the middle whose jet throws whoever stands there straight up to the exit balcony. And, after they played it
    // ("지금 난이도가 너무 쉬우니까"):
    //   the water kills   whoever falls in is dead and starts again (he used to wade and climb a dish)
    //   the jet is paid   every fifth life the water takes sends it up (it used to beat every 7 s)
    //   the dishes swap   the inner and the outer ones keep changing places, and the two rings run at very different speeds
    // Nobody can ride one dish to the landing any more: it turns in, or out, every ten seconds or so. And v8, after the wax waves of
    // v6 and v7 (their words in 3.16: "원형을 바깥쪽에 크게 하나를 더 추가해서", "대칭적인 느낌"): a third ring round the two, against the
    // middle one's way, whose marble shells go under water every so often; and a landing with a stair of water on either side (.Stair.cs).
    // Whoever sits on the outermost ring comes to the east one, on the middle ring to the west one; or there is the angel's basin,
    // dry and still, for whoever dares to wait for the lives.
    // Angles are degrees from north, clockwise from above, round the font's middle.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the court

        // An octagon, RoomIn from its middle to each wall; the font fills it: the pool WaterR round the middle, its floor at
        // PoolY, the water's face at WaterY - over a pawn's head and deadly (a KillVolume from DrownY down: whoever sinks a hand
        // into it goes back to his checkpoint, the entry for all who have not been on a landing); its rim, a ledge at
        // RimY from the pool to the walls, higher than a jump from anything beside it. The entry balcony (Ground) runs in from
        // the threshold to BalconyZ1, EntryHalf either side.
        public const double FontX = 0, FontZ = 22.4, RoomIn = 20.9, WaterR = 15.9, WaterY = -1.2, DrownY = WaterY - .1, PoolY = -3.2, RimY = 1.2, BalconyZ1 = 6.8;
        public static double RoomZ0 => FontZ - RoomIn;
        public static double RoomZ1 => FontZ + RoomIn;
        // Half a wall's length.
        public static double RoomCorner => RoomIn * Math.Tan(Math.PI / 8);

        // How far the wall stands from the font's middle at an angle.
        public static double WallAt(double a) => RoomIn / Cos(Wrap(a + 22.5, 45) - 22.5);

        public static void FontPoint(double a, double r, out double x, out double z)
        {
            x = FontX + r * Sin(a);
            z = FontZ + r * Cos(a);
        }

        public static void FontPolar(double x, double z, out double a, out double r)
        {
            double px = x - FontX, pz = z - FontZ;
            a = Wrap(Math.Atan2(px, pz) * Rad, 360);
            r = Math.Sqrt(px * px + pz * pz);
        }

        // The court's north wall is the chapel's front (FacadeZ), three doors in it (.Devices.cs, .Route.cs). Before it, at LoftY, the
        // terrace: between the heads of the two stairs, its edge TerraceZ0 (TerraceHalf either side) just over the pool's north
        // end. Where the jet's riders come down that edge is open (JetGapHalf either side).
        public const double FacadeZ = FontZ + RoomIn, JetGapHalf = 2.8;
        public static double TerraceZ0 => FontZ + StairIn * Cos(StairA1);
        public static double TerraceHalf => StairIn * Sin(StairA1);

        // ------------------------------------------------------------------ the dishes

        // Two rings of places: OuterCount of them OuterR out, going round clockwise once in OuterTurn (1.5 m/s), InnerCount
        // InnerR out, the other way once in InnerTurn (24 degrees a second to the outer ring's 10). Each has a candle dish: DishR
        // round, its top at DishTop, DishDeep down. Round them (v8) the wide ring, WideCount marble shells of the same size WideR
        // out, against the outer ring's way once in WideTurn (1.5 m/s too). A running jump apart between the rings (1.4 m) and to
        // the basin, the landings and the balcony (1 m); neighbours on a ring 2.4, 2.1 and 2.4 m apart, a sprinting jump.
        //   Dishes 0 .. RingDishes - 1 are the candle dishes (they change places, below), the others the shells of the wide ring.
        public const int OuterCount = 10, InnerCount = 5, RingDishes = OuterCount + InnerCount, WideCount = 15, DishCount = RingDishes + WideCount;
        public const double OuterR = 8.7, InnerR = 4.3, WideR = 13.1, OuterTurn = 36, InnerTurn = 15, WideTurn = 55, DishR = 1.5, DishTop = -.6, DishDeep = 1.4;
        const double OuterRate = 360 / OuterTurn, InnerRate = 360 / InnerTurn, WideRate = 360 / WideTurn, OuterPitch = 360.0 / OuterCount, InnerPitch = 360.0 / InnerCount,
                     WidePitch = 360.0 / WideCount;
        const int DishSalt = 0x5C5, ChangeSalt = 0x5C6;

        // The candle dishes change places by a timetable. Every Beat (1.06 s) each of the five inner places passes an outer one (the
        // inner place j the outer one 2j - beat: MeetsOuter); at some of these the two dishes swap rings. Neither goes through
        // the other: each turns back where they would have met, the outer one curving in, the inner one out, side by side, for
        // ChangeBeats altogether (ChangeSeconds: 4.2 s), as fast as the rings go all the way, and each comes out in the other's
        // place. ChangeWarn before it starts to turn, and until the two are side by side, a dish's candles flare (DishTurns):
        // it leaves its ring. Burning to the end of the turn, more than half of them were alight at any time.
        //   Which of them swap comes from the round's seed, a block of BlockBeats at a time, the block over and over - with other
        // dishes in the places each time, for the block's swaps leave them shuffled. It is decided in whole numbers alone (a hash
        // and Clash), so every PC draws up the same table; that no two dishes ever come nearer than half a metre edge to edge is
        // the Core tests' to see.
        public const int ChangeBeats = 4, BlockBeats = 40;
        public const double Beat = OuterPitch / (OuterRate + InnerRate), ChangeSeconds = ChangeBeats * Beat, BlockSeconds = BlockBeats * Beat, ChangeWarn = 1.2;
        // How many in a hundred of the swaps that could be are, and after how many beats without one an outer place takes the
        // next it can.
        const int ChangeShare = 45, ChangeLongest = 14;

        public static int MeetsOuter(int beat, int inner) => (int)Wrap(2 * inner - beat, OuterCount);

        // Whether a swap of the inner place `inner` at `beat` would run into another of `inner2` at `beat2`, no later: the same
        // place, in or out, still turning; or the one a place behind it a beat before, the only pair that would touch.
        public static bool Clash(int beat, int inner, int beat2, int inner2)
        {
            int since = beat - beat2;
            if (since >= ChangeBeats) return false;
            return inner == inner2 || MeetsOuter(beat, inner) == MeetsOuter(beat2, inner2) || since == 1 && (inner - inner2 + InnerCount) % InnerCount == 1;
        }

        public readonly struct Swap
        {
            public readonly int Beat, Inner, Outer;

            public Swap(int beat, int inner)
            {
                Beat = beat;
                Inner = inner;
                Outer = MeetsOuter(beat, inner);
            }
        }

        // One round's timetable. A place: 0 .. OuterCount - 1 on the outer ring, OuterCount + j the inner ring's j.
        sealed class DishPlan
        {
            public readonly int Seed;
            public readonly double Turned, Late;        // where the rings start (degrees), how far into the block the clock's 0 is
            public readonly Swap[] Swaps;
            public readonly int[][] Way = new int[RingDishes][];    // the swaps of whoever begins a block in a place, in order
            public readonly int[][] Home;               // [block, over and over][dish]: the place it begins that block in

            public DishPlan(int seed)
            {
                Seed = seed;
                Turned = Share(seed, DishSalt, 0) * 360;
                Late = Share(seed, DishSalt, 1) * BlockSeconds;
                var swaps = new System.Collections.Generic.List<Swap>();
                var last = new int[OuterCount];
                for (int beat = ChangeBeats / 2; beat <= BlockBeats - ChangeBeats / 2; beat++)
                    for (int k = 0; k < InnerCount; k++)
                    {
                        int inner = (int)((Mix(seed, ChangeSalt, beat) + k) % InnerCount);
                        bool clash = false;
                        for (int i = swaps.Count - 1; i >= 0 && !clash; i--) clash = Clash(beat, inner, swaps[i].Beat, swaps[i].Inner);
                        if (clash) continue;
                        var swap = new Swap(beat, inner);
                        if (Mix(seed, ChangeSalt, 1000 + beat * InnerCount + inner) % 100 >= ChangeShare && beat - last[swap.Outer] <= ChangeLongest) continue;
                        swaps.Add(swap);
                        last[swap.Outer] = beat;
                    }
                Swaps = swaps.ToArray();
                var ends = new int[RingDishes];
                for (int place = 0; place < RingDishes; place++)
                {
                    int at = place;
                    var way = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < Swaps.Length; i++)
                    {
                        if (at != Swaps[i].Outer && at != OuterCount + Swaps[i].Inner) continue;
                        way.Add(i);
                        at = at < OuterCount ? OuterCount + Swaps[i].Inner : Swaps[i].Outer;
                    }
                    Way[place] = way.ToArray();
                    ends[place] = at;
                }
                // Block after block, until every dish is back where it began (a hundred or so at the most).
                var homes = new System.Collections.Generic.List<int[]>();
                var now = new int[RingDishes];
                for (int d = 0; d < RingDishes; d++) now[d] = d;
                do
                {
                    homes.Add(now);
                    var next = new int[RingDishes];
                    for (int d = 0; d < RingDishes; d++) next[d] = ends[now[d]];
                    now = next;
                }
                while (!Array.TrueForAll(now, place => now[place] == place));
                Home = homes.ToArray();
            }
        }

        // The tables drawn up so far (a few seeds at a time: one a round, more in the tests).
        static readonly DishPlan[] plans = new DishPlan[16];

        static DishPlan PlanOf(int seed)
        {
            int k = seed & 15;
            var plan = plans[k];
            return plan != null && plan.Seed == seed ? plan : plans[k] = new DishPlan(seed);
        }

        public static Swap[] SwapsOf(int seed) => (Swap[])PlanOf(seed).Swaps.Clone();

        // How a dish goes at a moment: its angle round the font and how far out it is, how fast the angle grows (degrees a
        // second, clockwise +); which way it is turning (-1 in, +1 out, 0 it keeps to its ring); on the outer ring, or on its
        // way there; when it next starts to turn (seconds from now); whether it is past the middle of its turn; whether it is one of
        // the wide ring's shells, which never turn.
        public struct DishState
        {
            public double Angle, Out, Rate, Until;
            public int Turning;
            public bool Outer, Past, Wide;
        }

        // How far through a change of rings (0 .. 1) the way in or out is done, `w` of its time gone: early, so that the dish
        // behind has room to pass.
        static double Across(double w) => w * w * (3 - 2 * w) + 2.6 * w * w * (1 - w) * (1 - w);

        public static DishState DishAtTime(double t, int seed, int dish)
        {
            if (dish >= RingDishes)
                return new DishState { Angle = Wrap(Share(seed, DishSalt, 2) * 360 + WidePitch * (dish - RingDishes) - WideRate * Wrap(t, WideTurn), 360), Out = WideR, Rate = -WideRate, Until = double.PositiveInfinity, Wide = true };
            var plan = PlanOf(seed);
            double at = t + plan.Late;
            long block = (long)Math.Floor(at / BlockSeconds);
            double u = at - block * BlockSeconds;
            int place = plan.Home[(int)(block % plan.Home.Length + plan.Home.Length) % plan.Home.Length][dish];
            var state = new DishState { Until = double.PositiveInfinity };
            foreach (int i in plan.Way[place])
            {
                var swap = plan.Swaps[i];
                double s = u - swap.Beat * Beat, half = ChangeSeconds / 2;      // from the moment the two would have met
                if (s < -half) { state.Until = -half - s; break; }
                bool goesIn = place < OuterCount;
                if (s < half)
                {
                    double w = (s + half) / ChangeSeconds, both = OuterRate + InnerRate, where = InnerAngle(plan, swap.Inner, at) + InnerRate * s;
                    state.Turning = goesIn ? -1 : 1;
                    state.Outer = !goesIn;
                    state.Past = s >= 0;
                    state.Rate = goesIn ? OuterRate - both * w : both * w - InnerRate;
                    state.Angle = Wrap(goesIn ? where - OuterRate * half + (OuterRate * w - both * w * w / 2) * ChangeSeconds
                                              : where + InnerRate * half + (both * w * w / 2 - InnerRate * w) * ChangeSeconds, 360);
                    state.Out = goesIn ? OuterR - (OuterR - InnerR) * Across(w) : InnerR + (OuterR - InnerR) * (1 - Across(1 - w));
                    state.Until = 0;
                    return state;
                }
                place = goesIn ? OuterCount + swap.Inner : swap.Outer;
            }
            // Nothing more in this block: the next one's first.
            if (double.IsInfinity(state.Until) && plan.Way[place].Length > 0) state.Until = BlockSeconds - u + (plan.Swaps[plan.Way[place][0]].Beat - ChangeBeats / 2) * Beat;
            state.Outer = place < OuterCount;
            state.Out = state.Outer ? OuterR : InnerR;
            state.Rate = state.Outer ? OuterRate : -InnerRate;
            state.Angle = state.Outer ? OuterAngle(plan, place, at) : InnerAngle(plan, place - OuterCount, at);
            return state;
        }

        // Where the rings' places are (at: the plan's own time).
        static double OuterAngle(DishPlan plan, int i, double at) => Wrap(plan.Turned + OuterPitch * i + OuterRate * Wrap(at, OuterTurn), 360);
        static double InnerAngle(DishPlan plan, int j, double at) => Wrap(plan.Turned + InnerPitch * j - InnerRate * Wrap(at, InnerTurn), 360);

        // Its candles flare: it is about to turn, or not half round yet.
        public static bool DishTurns(double t, int seed, int dish)
        {
            var state = DishAtTime(t, seed, dish);
            return state.Until <= ChangeWarn && !state.Past;
        }

        // ------------------------------------------------------------------ the shells of the wide ring go under

        // Each of them is under water for a while: every SinkEvery it goes down SinkDeep within SinkDown and is up again SinkFor after
        // it began, neighbours far apart in time (a golden section of the beat from one to the next). Whoever is still on it is in the
        // water. SinkWarn before, bubbles come up round it and its rim blinks red: longer than it takes the next dish of the middle ring to
        // come by (2.2 s), so that whoever leaves at the warning has one to go to (with 1.2 s, and under every 7, bots drowned more than
        // twice as often as in the font of two rings, 12-25).
        public const double SinkEvery = 9, SinkFor = 2, SinkDown = .8, SinkUp = .8, SinkDeep = 1.15, SinkWarn = 2.4;

        static double SinkTime(double t, int seed, int dish) => Wrap(t + (Share(seed, DishSalt, 3) + (dish - RingDishes) * .381966) * SinkEvery, SinkEvery);

        // How far under its place a dish is, metres.
        public static double DishDip(double t, int seed, int dish)
        {
            if (dish < RingDishes) return 0;
            double u = SinkTime(t, seed, dish);
            return u >= SinkFor ? 0 : SinkDeep * Math.Min(Smooth(u / SinkDown), Smooth((SinkFor - u) / SinkUp));
        }

        // Seconds until it next begins to go under; 0 while it is down.
        public static double DishDry(double t, int seed, int dish)
        {
            if (dish < RingDishes) return double.PositiveInfinity;
            double u = SinkTime(t, seed, dish);
            return u < SinkFor ? 0 : SinkEvery - u;
        }

        public static bool DishBubbles(double t, int seed, int dish)
        {
            double dry = DishDry(t, seed, dish);
            return dry > 0 && dry <= SinkWarn;
        }

        public static double DishY(double t, int seed, int dish) => DishTop - DishDip(t, seed, dish);

        // ------------------------------------------------------------------ where they are

        // The dish's own turn is its angle round the font too: it goes round like a horse on a carousel.
        public static double DishAngle(double t, int seed, int dish) => DishAtTime(t, seed, dish).Angle;

        public static void DishPoint(double t, int seed, int dish, out double x, out double z)
        {
            var state = DishAtTime(t, seed, dish);
            FontPoint(state.Angle, state.Out, out x, out z);
        }

        // The dish a point lies on at t (its middle within DishR), or -1.
        public static int DishAt(double t, int seed, double x, double z)
        {
            for (int i = 0; i < DishCount; i++)
            {
                DishPoint(t, seed, i, out double dx, out double dz);
                if ((x - dx) * (x - dx) + (z - dz) * (z - dz) <= DishR * DishR) return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ a dish's lean

        // With two or more on it a dish leans down to where their weight lies (TiltPer degrees for a metre of one pawn's
        // weight, no more than TiltMax); one alone only dips it (TiltSolo). It follows at TiltRate. Leaning more than SlipFrom,
        // the wax on it past SlipIn from its middle is slippery: whoever stands there slides down it, SlipSpeed at TiltMax. The
        // authority judges the lean (who stands where is no clock's business) and sends it as a byte a dish.
        public const double TiltMax = 11, TiltSolo = 2, TiltPer = 5, TiltRate = 14, SlipFrom = 5, SlipIn = .9, SlipSpeed = 1.2;

        // The lean the riders ask for: which way is down in the dish's own frame (x to its right, z the way it goes round its
        // ring outwards), its length the degrees. mx, mz: the sum of each rider's weight times where he stands (metres).
        public static void TiltFor(int riders, double mx, double mz, out double tx, out double tz)
        {
            double m = Math.Sqrt(mx * mx + mz * mz);
            tx = tz = 0;
            if (riders < 1 || m < 1e-6) return;
            double degrees = Math.Min(riders >= 2 ? TiltMax : TiltSolo, TiltPer * m);
            tx = mx / m * degrees;
            tz = mz / m * degrees;
        }

        // The lean as a byte - which of 16 ways (the low four bits), how far in 15 steps of TiltMax - and back.
        public static int TiltCode(double tx, double tz)
        {
            double degrees = Math.Sqrt(tx * tx + tz * tz);
            int far = (int)Math.Round(Clamp01(degrees / TiltMax) * 15);
            if (far == 0) return 0;
            int way = (int)Math.Round(Wrap(Math.Atan2(tx, tz) * Rad, 360) / 22.5) & 15;
            return far << 4 | way;
        }

        public static void CodeTilt(int code, out double tx, out double tz)
        {
            double degrees = (code >> 4 & 15) / 15.0 * TiltMax, way = (code & 15) * 22.5;
            tx = Sin(way) * degrees;
            tz = Cos(way) * degrees;
        }

        // How fast the wax carries whoever stands r from the middle of a dish leaning `degrees`, down the lean, m/s.
        public static double Slip(double degrees, double r) =>
            degrees < SlipFrom || r < SlipIn ? 0 : SlipSpeed * Clamp01((degrees - SlipFrom) / (TiltMax - SlipFrom)) + .3;

        // ------------------------------------------------------------------ the angel's jet

        // The angel stands in a basin BasinR round, its top a step over the dishes, a running jump from an inner dish. Its strength
        // is the lives the water takes: every fall lights one of its JetSouls candles (falls, not people: one who falls twice
        // counts twice, whichever team's), and the last one sends it up - JetWarn of all of them blinking, time for whoever is
        // near to leap onto the basin, then it blows for JetBlow and the candles go out; lives taken meanwhile count towards the
        // next. Who falls when is no clock's business: the authority counts and sends two bytes (JetCode0, SinceCode).
        //   Whoever is on the basin as it blows is carried up (ILaunchable) - straight up for JetLift, till he is clear of the
        // angel, then over the terrace's edge and down onto it, side by side as they stood, a little closer front to back
        // (JetSpread: the hindmost well over the edge). The water keeps hold of its riders: a limp one (knocked down, diving) falls
        // faster than a pawn on its feet, one who gets up in the air slows to his own pace, one who knocks against another is
        // thrown off his way, so whoever strays is aimed again, until JetHold before he is down. (Thrown once and let go, as first
        // built, a third of those on their feet came down short - on the angel's plinth, on each other - and every limp one.)
        public const int JetSouls = 5, JetRest = 0, JetRising = 1, JetBlowing = 2;
        public const double BasinR = 1.6, BasinTop = -.5, JetWarn = 2, JetBlow = .9, JetUp = 13, JetLift = .16, JetHold = .2, JetLandX = 0, JetLandZ = 40.6, JetSpread = .6;

        public static double JetPhaseSeconds(int phase) => phase == JetRising ? JetWarn : phase == JetBlowing ? JetBlow : double.PositiveInfinity;

        // The phase and the lives not yet spent, in a byte.
        public static int JetCode0(int phase, int souls) => phase & 3 | Math.Min(63, Math.Max(0, souls)) << 2;
        public static int JetPhaseOf(int code0) => code0 & 3;
        public static int JetSoulsOf(int code0) => code0 >> 2 & 63;

        public static Cue JetCue(int phase) => phase == JetBlowing ? Cue.Go : phase == JetRising ? Cue.Warn : Cue.Off;

        // The angel's candle k (0 .. JetSouls - 1): lit by the k + 1st life; all of them blink as the jet rises.
        public static Cue SoulCue(int k, int phase, int souls) => phase == JetRising ? Cue.Warn : k < souls ? Cue.Go : Cue.Off;

        // The ride of hips the jet takes at (x, y, z): how long it is, where it comes down and how fast.
        public static double JetRide(double x, double y, double z, out double landX, out double landZ, out double fallSpeed)
        {
            double rise = LoftY + PawnHips - y, t = (JetUp + Math.Sqrt(Math.Max(0, JetUp * JetUp - 2 * Gravity * rise))) / Gravity;
            landX = JetLandX + (x - FontX);
            landZ = JetLandZ + (z - FontZ) * JetSpread;
            fallSpeed = Gravity * t - JetUp;
            return t;
        }

        // Where that ride has him u seconds after.
        public static void JetAt(double x, double y, double z, double u, out double px, out double py, out double pz)
        {
            double t = JetRide(x, y, z, out double landX, out double landZ, out _), over = Clamp01((u - JetLift) / (t - JetLift));
            px = x + (landX - x) * over;
            py = y + JetUp * u - Gravity / 2 * u * u;
            pz = z + (landZ - z) * over;
        }

        // The velocity that takes hips at (x, y, z) to the landing in `left` seconds.
        public static void JetAim(double x, double y, double z, double landX, double landZ, double left, out double vx, out double vy, out double vz)
        {
            vx = (landX - x) / left;
            vy = (LoftY + PawnHips - y) / left + Gravity * left / 2;
            vz = (landZ - z) / left;
        }
    }
}
