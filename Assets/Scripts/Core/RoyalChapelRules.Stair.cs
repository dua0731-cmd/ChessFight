using System;

namespace ChessFight.Network
{
    // The stair after the font, and the waves of wax down it (촛농 물결 층계, R1131 v6, 12-24). Having opened v5 the user found
    // the way up from the font too short and too plain a slope, so that the angel's fountain, which throws one straight up past it,
    // saved next to nothing; of the ways proposed (PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3.15) they chose the first ("촛농
    // 물결로"). The slope is the one there was: from the east landing along the wall up to the north balcony. New on it:
    //   the great candle  a giant baptism candle on a console over the stair's head. Every WavePeriod it boils over: its flame
    //                     flares, its brim swells, and a wave of hot wax comes down the whole stair, higher than any pawn's jump.
    //                     Whoever is in its way is knocked over and carried off with it - down the stair, never to his death.
    //   the scallops      five giant shells on edge, by the wall and by the water in turn, their backs up the stair. The wave
    //                     breaks on a shell's back, runs by on its open side and closes again behind it: in its hollow a place for
    //                     two, a third only by squeezing in.
    // Between two waves everybody gets one shell further, whoever sprints two, nobody three. The wave is a pure function of the
    // clock and the seed, and one function says how high it stands both when it is drawn and when it takes somebody (WaveHeight):
    // what one sees is what one gets. It dies at a gilded grating at the stair's foot, short of the landing.
    //   A place on the stair: `s` metres up it along its middle line, from the landing (0) to the balcony (StairLong); `r` how far
    // out it lies from the font's middle. `since`: seconds since the last wave's wax came down on the steps (WaveSince).
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the landing and the stair

        // The east landing, from LandingA1 (south) to LandingA0, a hand over the dishes' tops (it is the way out for whoever
        // rides round: half a metre up, two thirds of the bots' running jumps fell short of it), its checkpoint in the middle of it,
        // facing the stair (v6: whoever falls in the pool from here on does not begin with the font again); the stair from it up along
        // the wall to the north balcony at LoftY, StairIn out from the middle, on the water's side a balustrade RailTall over the steps
        // (v6: nobody is washed or jumps over it; at the stair's foot the rim is higher than that and stands for it).
        public const double LandingA0 = 84, LandingA1 = 108, LandingY = -.5, LandingIn = 11.2, LandingMid = 14.1, LandingYaw = 6, StairA1 = 10, StairIn = 13, StairMid = 14.75;
        public static double StairA0 => LandingA0;
        public static double StairY(double a) => LandingY + (LoftY - LandingY) * Clamp01((StairA0 - a) / (StairA0 - StairA1));
        public static double StairSlopeDegrees(double r) => Math.Atan2(LoftY - LandingY, r * (StairA0 - StairA1) / Rad) * Rad;

        public static double StairLong => (StairA0 - StairA1) / Rad * StairMid;
        public static double StairAngle(double s) => StairA0 - s / StairMid * Rad;
        public static double StairS(double a) => (StairA0 - a) / Rad * StairMid;

        // ------------------------------------------------------------------ the scallops

        // Shell k (0 .. ScallopCount - 1, from the foot up) stands ScallopGap further up than the one before, the even ones by the
        // wall, the odd ones by the water: ScallopHalf either side of its middle, ScallopTall high - over the wave, ScallopThick through.
        // It is cupped: the middle of its back ScallopBack up the stair from its place, its two sides ScallopSides down from it.
        public const int ScallopCount = 5;
        public const double ScallopHalf = .95, ScallopTall = 1.8, ScallopThick = .12, ScallopBack = .45, ScallopSides = .25;
        public static double ScallopGap => StairLong / (ScallopCount + 1);
        public static bool ScallopByWall(int k) => (k & 1) == 0;
        public static double ScallopS(int k) => scallopS[k];
        public static double ScallopR(int k) => scallopR[k];
        static readonly double[] scallopS = Scallops(true), scallopR = Scallops(false);

        static double[] Scallops(bool along)
        {
            var at = new double[ScallopCount];
            for (int k = 0; k < ScallopCount; k++)
            {
                double s = ScallopGap * (k + 1);
                at[k] = along ? s : ScallopByWall(k) ? WallAt(StairAngle(s)) - ScallopHalf - .08 : StairIn + ScallopHalf + .04;
            }
            return at;
        }

        // A place of the stair seen from shell k: `c` metres from its middle towards its open side, `d` metres down the stair from it.
        public static void ByScallop(int k, double s, double r, out double c, out double d)
        {
            c = ScallopByWall(k) ? scallopR[k] - r : r - scallopR[k];
            d = (scallopS[k] - s) * r / StairMid;
        }

        public static void FromScallop(int k, double c, double d, out double s, out double r)
        {
            r = ScallopByWall(k) ? scallopR[k] - c : scallopR[k] + c;
            s = scallopS[k] - d * StairMid / r;
        }

        // How far up or down the stair from its place a shell's back stands, c from its middle.
        public static double ScallopCup(double c)
        {
            double u = Math.Min(1, Math.Abs(c) / ScallopHalf);
            return -ScallopBack + (ScallopBack + ScallopSides) * u * u;
        }

        // How much further it is along the stair than square across a shell's back there (its sides slant).
        public static double ScallopSlant(double c)
        {
            double lean = Math.Abs(c) < ScallopHalf ? 2 * (ScallopBack + ScallopSides) * c / (ScallopHalf * ScallopHalf) : 0;
            return Math.Sqrt(1 + lean * lean);
        }

        // The dry place behind a shell: from its back down to where the wax, coming round its open side, has closed in to the wall (or
        // the balustrade) behind it: room for two, for three who stand just so (up to LeeTo 1.0 five would fit, and nobody would have to
        // shove). LeeEdge: how far towards the open side it reaches, d down from the shell's place.
        public const double LeeFrom = .15, LeeTo = .72, LeeSoft = .22;
        public static double LeeEdge(double d) => d <= LeeFrom ? ScallopHalf : ScallopHalf - 2 * ScallopHalf * Math.Pow((d - LeeFrom) / (LeeTo - LeeFrom), 1.25);

        // How dry a place is, whatever the waves do: 1 in a shell's hollow, 0 out on the steps, between on the lee's edge. `before`:
        // so far before a shell's back, square to it, it counts as dry already (what is drawn must not come through the shell).
        public static double Dry(double s, double r, double before = 0)
        {
            int up = (int)Math.Floor(s / ScallopGap);      // the shell over it; the one under it is up - 1
            double dry = 0;
            for (int k = up - 1; k <= up; k++)
            {
                if (k < 0 || k >= ScallopCount) continue;
                ByScallop(k, s, r, out double c, out double d);
                if (d > LeeTo + .2 || d < -ScallopBack - .1 - before) continue;
                double early = before > 0 ? before * ScallopSlant(c) : 0;
                dry = Math.Max(dry, Smooth((d + early - ScallopCup(c)) / .15 + .5) * Smooth((LeeEdge(d) - c) / LeeSoft + .5));
            }
            return dry;
        }

        // The middle of the way past the shells, s metres up: beside each the middle of what it leaves open, from one to the next over.
        public static double LaneR(double s)
        {
            double Beside(int k) => k < 0 ? 14.3 : k >= ScallopCount ? 14.4 : ScallopByWall(k) ? (StairIn + scallopR[k] - ScallopHalf) / 2
                                                                                               : (scallopR[k] + ScallopHalf + WallAt(StairAngle(scallopS[k]))) / 2;
            double u = s / ScallopGap - 1;
            int low = (int)Math.Floor(u);
            return Beside(low) + (Beside(low + 1) - Beside(low)) * Smooth((u - low - .2) / .6);
        }

        // ------------------------------------------------------------------ the great candle

        // It stands on its console CandleR out at CandleA, CandleWide round, from CandleFoot up to CandleTop: over the stair's head,
        // beside the door to the loft, in sight from the landing and from all over the font.
        public const double CandleA = 15.5, CandleR = 15.65, CandleWide = .95, CandleFoot = 7.6, CandleTop = 12;

        // Its clock, by the coming wave. BoilWarn before the wax is on the steps the flame flares and the brim begins to swell;
        // BoilOver before, it runs over and falls down the candle's side.
        public const double BoilWarn = 1.9, BoilOver = .9;

        // How much its flame has flared, how far its brim has swollen (0 .. 1).
        public static double CandleFlare(double since)
        {
            double x = Nearest(since);
            return Smooth((x + BoilWarn) / .35) - Smooth((x - .1) / .7);
        }

        public static double CandleSwell(double since)
        {
            double x = Nearest(since);
            return Smooth((x + BoilWarn) / (BoilWarn - BoilOver)) - Smooth((x + BoilOver - WaveSeconds) / .9);
        }

        // How far down its fall, from the brim (0) to the steps (1), the head and the tail of the wax have come.
        public static void CandleFall(double since, out double head, out double tail)
        {
            double Fall(double u) => Math.Pow(Clamp01(u / BoilOver), 1.6);
            double x = Nearest(since) + BoilOver;
            head = Fall(x);
            tail = Fall(x - WaveSeconds);
        }

        // Seconds from the nearest moment a wave comes down on the steps: below 0 before it.
        static double Nearest(double since) => since > WavePeriod / 2 ? since - WavePeriod : since;

        // ------------------------------------------------------------------ the wave

        // Every WavePeriod, the round's seed setting the beat's start, a wave: its front comes down on the steps at WaveS0 and goes
        // down the stair at WaveSpeed, WaveTall high within WaveRise; behind it the wax sinks to WaveTail over WaveLong, and a thin film
        // that takes nobody runs after it. At WaveS1 it has all gone through the grating.
        public const double WavePeriod = 4.2, WaveSpeed = 6, WaveS0 = 17.3, WaveS1 = .2, WaveTall = 1.4, WaveRise = .35, WaveTail = .3, WaveLong = 3, WaveFilm = 3.8;
        const double WaveBow = .3, WaveSpill = .5, WaveDies = 1, HeapLong = .95, Heap = .22, SpreadS = 15.9;
        const int WaveSalt = 0x5C3;
        public static double WaveSeconds => WaveLong / WaveSpeed;
        // Further up the stair than this there is never any wax.
        public static double WaveTop => WaveS0 + WaveSpill;

        static double WaveTime(double t, int seed) => t + Share(seed, WaveSalt, 0) * WavePeriod;
        public static double WaveSince(double t, int seed) => Wrap(WaveTime(t, seed), WavePeriod);
        public static long WaveNumber(double t, int seed) => (long)Math.Floor(WaveTime(t, seed) / WavePeriod);

        // How far up the stair the front of the wave has yet to go; whether there is any of it on the stair.
        public static double WaveFront(double since) => WaveS0 - WaveSpeed * since;
        public static bool WaveRuns(double since) => WaveFront(since) > WaveS1 - WaveFilm - WaveBow;

        // Seconds till a wave's front next comes to s metres up the stair, and since one last did (it lies there for WaveSeconds).
        public static double WaveUntil(double t, int seed, double s) => WavePeriod - WavePast(t, seed, s);
        public static double WavePast(double t, int seed, double s) => Wrap(WaveSince(t, seed) - (WaveS0 - s) / WaveSpeed, WavePeriod);

        // How high the wax stands `behind` metres behind the wave's front.
        static double WaveProfile(double behind)
        {
            if (behind <= 0 || behind >= WaveFilm) return 0;
            if (behind < WaveRise) return WaveTall * Smooth(behind / WaveRise);
            if (behind < WaveLong) return WaveTail + (WaveTall - WaveTail) * Math.Pow(1 - (behind - WaveRise) / (WaveLong - WaveRise), 1.6);
            return WaveTail * (1 - (behind - WaveLong) / (WaveFilm - WaveLong));
        }

        // How high the wax stands over the steps at a place (`wall`: how far out the room's wall is there, for who asks for many
        // places of one row; `before`: Dry's).
        public static double WaveHeight(double since, double s, double r) => WaveHeight(since, s, r, WallAt(StairAngle(s)));

        public static double WaveHeight(double since, double s, double r, double wall, double before = 0)
        {
            if (s <= WaveS1 || s >= WaveS0 + WaveSpill || r < StairIn - RailThick || r > wall + .02) return 0;
            // The middle of the stream runs ahead of its sides.
            double side = (2 * r - StairIn - wall) / (wall - StairIn), high = WaveProfile(s - WaveFront(since) - WaveBow * side * side);
            if (high <= 0) return 0;
            high *= Clamp01((s - WaveS1) / WaveDies) * Smooth((WaveS0 + WaveSpill - s) / WaveSpill);
            // It comes down by the wall and spreads over the stair's whole width by SpreadS.
            if (s > SpreadS) high *= Smooth((r - StairIn + .4 - 1.9 * (s - SpreadS) / (WaveS0 - SpreadS)) / .4);
            // It runs up the balustrade: whoever has got onto that is no safer there.
            if (r < StairIn + .5) high *= 1 + .2 * Smooth((StairIn + .5 - r) / .5);
            // It heaps up against the back of the shell it comes to, and leaves the lee of each dry.
            int below = (int)Math.Floor(s / ScallopGap) - 1;
            if (below >= 0 && below < ScallopCount)
            {
                ByScallop(below, s, r, out double c, out double d);
                double up = ScallopCup(c) - d;
                if (up > 0 && up < HeapLong) high *= 1 + Heap * Smooth(1 - up / HeapLong) * Smooth((ScallopHalf + .25 - c) / .3);
            }
            return Math.Min(high, ScallopTall - .08) * (1 - Dry(s, r, before));
        }

        // ------------------------------------------------------------------ whom it takes

        // A pawn is in the wave when the wax stands over his hips (`over` the steps) and is more than the film behind it; once taken he
        // goes with it as long as WaveHold of it is round him: knocked over (WaveKnock seconds down once it has let him go), given
        // WavePush down the stair and WaveLift up as it hits him, then carried at WaveCarry. The wave runs on faster than it carries: it
        // is past him in a second or so, some four metres further down.
        public const double WaveCatch = .2, WaveHold = .15, WaveCarry = 3.4, WavePush = 2.2, WaveLift = 1.6, WaveKnock = .5;
        // How much of the way to that speed a pawn is brought every physics step.
        public const double WaveGrip = .3;

        public static bool WaveTakes(double since, double s, double r, double over)
        {
            double high = WaveHeight(since, s, r);
            return high > WaveCatch && high > over;
        }

        // Which way the wax carries whoever it has taken, m/s: down the stair, and out from the font's middle (below 0: in). It takes
        // him round the back of the shell he comes to, to its open side, and keeps him off the balustrade and the wall.
        public static void WaveFlow(double s, double r, out double down, out double outward)
        {
            down = WaveCarry;
            double wall = WallAt(StairAngle(s));
            outward = 1.6 * Clamp01((StairIn + .6 - r) / .5) - 1.6 * Clamp01((r - wall + .6) / .5);
            int below = (int)Math.Floor(s / ScallopGap) - 1;
            if (below < 0 || below >= ScallopCount) return;
            ByScallop(below, s, r, out double c, out double d);
            double near = Smooth((d + ScallopBack + 1.7) / 1.3) * Smooth((ScallopHalf + .45 - c) / .4);
            outward += (ScallopByWall(below) ? -2.8 : 2.8) * near;
            down *= 1 - .5 * near;
        }
    }
}
