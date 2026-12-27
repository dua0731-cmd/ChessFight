using System;

namespace ChessFight.Network
{
    // ① The fountain court (분수 안뜰) and the baptismal font in it (세례반 소용돌이, R1186 v3, 12-23; its water, its jet and its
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
    // middle one's way, of marble shells; and a landing with a stair of water on either side (.Stair.cs).
    //   v9, 12-25, once they had played that (3.17): whoever took one shell and leapt along the wide ring was at the east landing in six
    // seconds, the two inner rings never touched and nobody ever going west. They want every ring leapt, slips on the way, and a
    // reason to go left ("안쪽에 있는 발판들도 전부 하나씩 건너 뛰어가면서"; "물벽으로 고쳐 줘"):
    //   two walls of water   one between the entry and either landing, from the court's wall in over the two outer rings: the dishes go
    //                        through, a pawn is swept off. Only the inner ring goes round their ends
    //   the whirl turns      all three rings run on for 8 to 12 s, stand, and run back; now the one landing is the nearer, now the other
    // (the shells went under water every nine seconds in v8, so that nobody rode one all the way: the walls see to that now.)
    // Or there is the angel's basin, dry and still, for whoever dares to wait for the lives.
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
        // InnerR out, the other way once in InnerTurn (24 degrees a second to the outer ring's 10) - while the whirl runs forward; all
        // of it the other way round while it runs back (WhirlAt). Each has a candle dish: DishR
        // round, its top at DishTop, DishDeep down. Round them (v8) the wide ring, WideCount marble shells of the same size WideR
        // out, against the outer ring's way once in WideTurn (1.5 m/s too). A running jump apart between the rings (1.4 m) and to
        // the basin, the landings and the balcony (1 m); neighbours on a ring 2.4, 2.1 and 2.4 m apart, a sprinting jump.
        //   Dishes 0 .. RingDishes - 1 are the candle dishes (they change places, below), the others the shells of the wide ring.
        public const int OuterCount = 10, InnerCount = 5, RingDishes = OuterCount + InnerCount, WideCount = 15, DishCount = RingDishes + WideCount;
        public const double OuterR = 8.7, InnerR = 4.3, WideR = 13.1, OuterTurn = 36, InnerTurn = 15, WideTurn = 55, DishR = 1.5, DishTop = -.6, DishDeep = 1.4;
        const double OuterRate = 360 / OuterTurn, InnerRate = 360 / InnerTurn, WideRate = 360 / WideTurn, OuterPitch = 360.0 / OuterCount, InnerPitch = 360.0 / InnerCount,
                     WidePitch = 360.0 / WideCount;
        const int DishSalt = 0x5C5, ChangeSalt = 0x5C6, WhirlSalt = 0x5C7;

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
            public readonly double[] Turn = new double[WhirlLegs + 1], Reach = new double[WhirlLegs + 1];   // the whirl's: when each leg begins and how far it has run by then (the easing aside)
            public readonly double WhirlLate;           // how far into the legs the clock's 0 is

            public DishPlan(int seed)
            {
                Seed = seed;
                Turned = Share(seed, DishSalt, 0) * 360;
                Late = Share(seed, DishSalt, 1) * BlockSeconds;
                for (int i = 0; i < WhirlLegs; i++)
                {
                    double leg = WhirlShort + (WhirlLong - WhirlShort) * Share(seed, WhirlSalt, i);
                    Turn[i + 1] = Turn[i] + leg;
                    Reach[i + 1] = Reach[i] + (i % 2 == 0 ? leg : -leg);
                }
                WhirlLate = Share(seed, WhirlSalt, WhirlLegs) * Turn[WhirlLegs];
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

        // ------------------------------------------------------------------ the whirl's own time

        // The three rings go by one clock of their own, which runs forward as fast as the shared one for WhirlShort to WhirlLong
        // seconds, slows down, stands for a moment and runs back as fast for as long, WhirlLegs of these and over again. It takes
        // WhirlEase from standing to full pace (2 m/s2 on the wide ring: nobody is thrown down by it). Whatever it
        // carries is where it was before, only the other way round, so what the timetable promises of no two dishes touching holds.
        public const double WhirlShort = 8, WhirlLong = 12, WhirlEase = .75, WhirlWarn = 1.6;
        public const int WhirlLegs = 16;

        // Where the shared clock is among the legs: which one, how long it has run and has still to run, what the legs before it add up to.
        static int WhirlLeg(DishPlan plan, double t, out double into, out double left, out double from)
        {
            double at = t + plan.WhirlLate, all = plan.Turn[WhirlLegs];
            double round = Math.Floor(at / all), u = at - round * all;
            int i = 0;
            while (i < WhirlLegs - 1 && u >= plan.Turn[i + 1]) i++;
            into = u - plan.Turn[i];
            left = plan.Turn[i + 1] - u;
            from = round * plan.Reach[WhirlLegs] + plan.Reach[i];
            return i;
        }

        // How far a leg `length` long has come after `into`, and how fast it goes then (0 .. 1): slow at both its ends.
        static double WhirlRun(double into, double length, out double pace)
        {
            const double e = WhirlEase;
            pace = Math.Min(1, Math.Min(into, length - into) / e);
            return into < e ? e / 2 + into * into / (2 * e) : into > length - e ? length - e / 2 - (length - into) * (length - into) / (2 * e) : into;
        }

        // The whirl's time at a moment of the shared clock, and how fast it runs: 1 forward (the outer ring clockwise), -1 back.
        public static double WhirlAt(double t, int seed, out double pace) => WhirlAt(PlanOf(seed), t, out pace, out _);

        static double WhirlAt(DishPlan plan, double t, out double pace, out int way)
        {
            way = WhirlLeg(plan, t, out double into, out double left, out double from) % 2 == 0 ? 1 : -1;
            double run = WhirlRun(into, into + left, out pace);
            pace *= way;
            return from + way * run;
        }

        // Seconds until it next stands still, and which way it goes till then (1 forward, -1 back).
        public static double WhirlTurns(double t, int seed, out int way)
        {
            way = WhirlLeg(PlanOf(seed), t, out _, out double left, out _) % 2 == 0 ? 1 : -1;
            return left;
        }

        // When the whirl's time will first have gone `on` further than now, or `back` behind it: seconds from t; for ever if not within
        // WhirlLegs of its turns.
        static double WhirlWhen(DishPlan plan, double t, double on, double back)
        {
            double now = WhirlAt(plan, t, out _, out _), waited = 0;
            for (int n = 0; n < WhirlLegs; n++)
            {
                int way = WhirlLeg(plan, t + waited, out double into, out double left, out double from) % 2 == 0 ? 1 : -1;
                double length = into + left, want = way * (now + (way > 0 ? on : -back) - from);       // how far into this leg's run
                if (want <= length - WhirlEase / 2)
                {
                    const double e = WhirlEase;
                    double when = want < e ? Math.Sqrt(Math.Max(0, 2 * e * (want - e / 2))) : want > length - e ? length - Math.Sqrt(Math.Max(0, 2 * e * (length - e / 2 - want))) : want;
                    return waited + Math.Max(0, when - into);
                }
                waited += left + 1e-6;
            }
            return double.PositiveInfinity;
        }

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
            var plan = PlanOf(seed);
            double whirl = WhirlAt(plan, t, out double pace, out int way);
            var state = OnWay(plan, seed, whirl, dish, out double since);
            state.Rate *= pace;
            if (state.Wide) return state;
            if (state.Turning == 0) state.Until = WhirlWhen(plan, t, state.Until, since);
            else if (way < 0)
            {
                // Back the way it came.
                state.Turning = -state.Turning;
                state.Outer = !state.Outer;
                state.Past = !state.Past;
            }
            return state;
        }

        // The same by the whirl's own time, run forward: `Until` and `since` (it last came out of a turn) in that time.
        static DishState OnWay(DishPlan plan, int seed, double t, int dish, out double since)
        {
            since = double.PositiveInfinity;
            if (dish >= RingDishes)
                return new DishState { Angle = Wrap(Share(seed, DishSalt, 2) * 360 + WidePitch * (dish - RingDishes) - WideRate * Wrap(t, WideTurn), 360), Out = WideR, Rate = -WideRate, Until = double.PositiveInfinity, Wide = true };
            double at = t + plan.Late;
            long block = (long)Math.Floor(at / BlockSeconds);
            double u = at - block * BlockSeconds;
            int HomeIn(long b) => plan.Home[(int)(b % plan.Home.Length + plan.Home.Length) % plan.Home.Length][dish];
            int place = HomeIn(block);
            var state = new DishState { Until = double.PositiveInfinity };
            const double half = ChangeBeats * Beat / 2;
            // The last block's last turn.
            var before = plan.Way[HomeIn(block - 1)];
            if (before.Length > 0) since = u + BlockSeconds - plan.Swaps[before[before.Length - 1]].Beat * Beat - half;
            foreach (int i in plan.Way[place])
            {
                var swap = plan.Swaps[i];
                double s = u - swap.Beat * Beat;      // from the moment the two would have met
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
                    state.Until = since = 0;
                    return state;
                }
                since = s - half;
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

        // ------------------------------------------------------------------ the two walls of water

        // From a marble channel on two piers, out of the court's wall over the rim and the two outer rings to WallIn from the font's middle,
        // clear water comes down like a curtain: one WallA degrees from north to the east, its mirror image to the west, so between
        // the entry and either landing. The dishes go through it. Whoever comes within WallHalf of its middle line is swept off
        // backwards into the pool and is the water's (KillVolume, one life for the angel too). Its end is clear of whoever stands
        // on the inner ring (its dishes reach 5.8 m out) and too far in to be leapt round from the outer one (from 7.2 m: a leap of 5.8 m).
        public const double WallA = 125, WallIn = 6.5, WallHalf = .2, WallWarn = 1.6, ChannelY = 4.5, SweepBack = 3.4, SweepUp = 1.6, SweepDown = 1.5;

        // How far a point of the plan is from the nearer one's middle line; `along`: how far out along it; `past`: on the landing's side of it.
        public static double WallOff(double x, double z, out double along, out bool past)
        {
            double px = Math.Abs(x - FontX), pz = z - FontZ, sin = Sin(WallA), cos = Cos(WallA), side = px * cos - pz * sin;
            along = px * sin + pz * cos;
            past = side < 0;
            double over = Math.Max(0, WallIn - along);
            return Math.Sqrt(side * side + over * over);
        }

        public static double WallOff(double x, double z) => WallOff(x, z, out _, out _);

        // Whether a dish is in one of them at a time, any of it; and whether it is or will be within WallWarn: its rim blinks red.
        public static bool DishInWall(double t, int seed, int dish)
        {
            DishPoint(t, seed, dish, out double x, out double z);
            return WallOff(x, z) < DishR + WallHalf;
        }

        public static bool DishNearsWall(double t, int seed, int dish)
        {
            for (int k = 0; k <= 4; k++)
                if (DishInWall(t + WallWarn * k / 4, seed, dish)) return true;
            return false;
        }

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
