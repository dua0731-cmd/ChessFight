using System;

namespace ChessFight.Network
{
    // ① The baptismal font (세례반 소용돌이 & 부유 촛불 접시, R1131 v3, 12-23) - the user's first course (their words:
    // PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3.11). What is theirs: a round font for an arena; candle dishes afloat in two rings,
    // the outer turning clockwise, the inner against it; a dish with two or more on it leans to where they stand and its edge
    // turns slippery; an angel's fountain in the middle whose jet throws whoever stands there straight up to the exit balcony;
    // whoever falls in is not lost - the whirl carries him out and round, and he climbs a dish by its edge again.
    // What we fitted (proposal 3.4): the holy water is a pool PoolDeep deep that a pawn stands in - in the game's own water
    // (WaterZone) a pawn floats and can neither walk, grab nor climb - and wading is slow (WadeShare of a run), so the pool is
    // no way round: the current carries a wader as fast as the outer dishes go and he cannot gain against it. Out of the water
    // only a dish can be climbed (the rim, the basin, the landing and the balcony cannot).
    // Three ways across, the shorter the harder: sit on or hop along the outer ring round to the east landing (270 degrees)
    // and up the stair; the inner ring the other way (90 degrees, two changes); or the angel's jet.
    // Angles are degrees from north, clockwise from above, round the font's middle.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the baptistery

        // An octagon, RoomIn from its middle to each wall; the font fills it: the pool WaterR round the middle, its floor at
        // PoolY, the water's face at WaterY; its rim, a ledge at RimY from the pool to the walls, higher than a jump from
        // anything beside it. The entry balcony (Ground) runs in from the threshold to BalconyZ1, EntryHalf either side.
        public const double FontX = 0, FontZ = 18, RoomIn = 16.5, WaterR = 11.5, WaterY = -1.2, PoolY = -1.7, RimY = 1.2, BalconyZ1 = 6.8;
        public static double PoolDeep => WaterY - PoolY;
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

        // The east landing, from LandingA1 (south) to LandingA0, a hand over the dishes' tops (it is the way out for whoever
        // rides round: half a metre up, two thirds of the bots' running jumps fell short of it); the stair from it up along
        // the wall to the north balcony at LoftY, StairIn out from the middle: nothing keeps a pawn from going over its inner
        // side onto the rim's ledge and into the pool.
        public const double LandingA0 = 84, LandingA1 = 108, LandingY = -.5, LandingIn = 11.2, StairA1 = 10, StairIn = 13, StairMid = 14.75;
        public static double StairA0 => LandingA0;
        public static double StairY(double a) => LandingY + (LoftY - LandingY) * Clamp01((StairA0 - a) / (StairA0 - StairA1));
        public static double StairSlopeDegrees(double r) => Math.Atan2(LoftY - LandingY, r * (StairA0 - StairA1) / Rad) * Rad;

        // The north balcony, from NorthZ0 to the wall, from NorthX0 east to the stair's head; the door in the wall behind it
        // to the loft (NorthX0 .. DoorX1). Where the jet's riders come down its edge is open (JetGapX0 .. JetGapX1).
        public const double NorthZ0 = 30, NorthX0 = -6.5, DoorX1 = 3, JetGapX0 = -3.2;

        // ------------------------------------------------------------------ the dishes

        // OuterCount dishes OuterR out, clockwise once in OuterTurn (1.5 m/s); InnerCount InnerR out, the other way once in
        // InnerTurn (1.3 m/s). Each DishR round, its top at DishTop, DishDeep down: into the pool's floor, so that even leaning
        // it leaves no slot over it (a bot was pushed in under a shallower one's edge, where it could neither climb nor get
        // out, and went round with it for 27 s). Neighbours stand 1.45 and 1.5 m apart, the rings 1.1 m where they pass
        // closest.
        public const int OuterCount = 12, InnerCount = 6, DishCount = OuterCount + InnerCount;
        public const double OuterR = 8.6, InnerR = 4.5, OuterTurn = 36, InnerTurn = 21.6, DishR = 1.5, DishTop = -.6, DishDeep = 1.4;
        const int DishSalt = 0x5C5, JetSalt = 0x5C6;

        public static bool Outer(int dish) => dish < OuterCount;
        public static double DishOut(int dish) => Outer(dish) ? OuterR : InnerR;

        // Degrees a second the dish goes round, clockwise +.
        public static double DishRate(int dish) => Outer(dish) ? 360 / OuterTurn : -360 / InnerTurn;

        // Where the dish is: its angle round the font (its own turn too: it goes round like a horse on a carousel).
        public static double DishAngle(double t, int seed, int dish)
        {
            bool outer = Outer(dish);
            double pitch = 360.0 / (outer ? OuterCount : InnerCount), turn = outer ? OuterTurn : InnerTurn;
            double at = Share(seed, DishSalt, outer ? 0 : 1) * pitch + pitch * (outer ? dish : dish - OuterCount);
            return Wrap(at + (outer ? 360 : -360) * Wrap(t, turn) / turn, 360);
        }

        public static void DishPoint(double t, int seed, int dish, out double x, out double z) => FontPoint(DishAngle(t, seed, dish), DishOut(dish), out x, out z);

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

        // ------------------------------------------------------------------ the whirl

        // In the pool (hips under WadeHips) a pawn is carried round clockwise as fast as the outer dishes go, out from the
        // middle at SwirlOut and in from the rim at SwirlIn, so it ends up under the outer dishes' edges; it wades at WadeShare
        // of its run. Against the current it gains nothing, with it it only goes round.
        public const double WadeHips = -.95, WadeShare = .4, SwirlOut = .7, SwirlIn = .4, SwirlCalm0 = 9.2, SwirlCalm1 = 10.4;

        public static bool InWater(double x, double y, double z)
        {
            if (y > WadeHips || y < PoolY - 1) return false;
            FontPolar(x, z, out _, out double r);
            return r < WaterR + .5 || Math.Abs(x) < EntryHalf && z > BalconyZ1 - .2 && z < FontZ;
        }

        // The water's velocity at a point of the pool.
        public static void Swirl(double x, double z, out double vx, out double vz)
        {
            FontPolar(x, z, out double a, out double r);
            double round = 2 * Math.PI * r / OuterTurn;
            double outward = r < SwirlCalm0 ? SwirlOut * Math.Min(1, (SwirlCalm0 - r) / 1.5) : r > SwirlCalm1 ? -SwirlIn * Math.Min(1, r - SwirlCalm1) : 0;
            // Clockwise round the middle is the way the angle grows: (cos a, -sin a).
            vx = Cos(a) * round + Sin(a) * outward;
            vz = -Sin(a) * round + Cos(a) * outward;
        }

        // ------------------------------------------------------------------ the angel's jet

        // The angel stands in a basin BasinR round, its top a step over the dishes, a running jump from an inner dish. Every
        // JetPeriod (its beat from the seed) its jet comes up for JetBlow, JetWarn announced: whoever is on the basin then is
        // carried up (ILaunchable) - straight up for JetLift, till he is clear of the angel, then over the north balcony's edge
        // and down onto it, side by side as they stood, a little closer front to back (JetSpread: the hindmost well over the
        // edge). The water keeps hold of its riders: a limp one (knocked down, diving) falls faster than a pawn on its feet,
        // one who gets up in the air slows to his own pace, one who knocks against another is thrown off his way, so whoever
        // strays is aimed again, until JetHold before he is down. (Thrown once and let go, as first built, a third of those on
        // their feet came down short - on the angel's plinth, on each other - and every limp one.)
        public const double BasinR = 1.6, BasinTop = -.5, JetPeriod = 7, JetWarn = 1, JetBlow = .9, JetUp = 11.9, JetLift = .16, JetHold = .2, JetLandX = -.5, JetLandZ = 32.4, JetSpread = .6;
        public static double JetGapX1 => FontX + (NorthZ0 - FontZ) * Math.Tan(StairA1 / Rad);

        // Seconds since the jet last came up, until it comes again, which time it is, whether it blows.
        public static double JetSince(double t, int seed) => Wrap(t - Share(seed, JetSalt, 0) * JetPeriod, JetPeriod);
        public static double JetUntil(double t, int seed) => JetPeriod - JetSince(t, seed);
        public static long JetCount(double t, int seed) => (long)Math.Floor((t - Share(seed, JetSalt, 0) * JetPeriod) / JetPeriod);
        public static bool JetBlows(double t, int seed) => JetSince(t, seed) < JetBlow;

        public static Cue JetCue(double t, int seed) => JetBlows(t, seed) ? Cue.Go : JetUntil(t, seed) <= JetWarn ? Cue.Warn : Cue.Off;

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
