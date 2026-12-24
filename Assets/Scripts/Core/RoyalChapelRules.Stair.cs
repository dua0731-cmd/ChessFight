using System;

namespace ChessFight.Network
{
    // The water stairs (물 층계). A stair along the wall on either side of the font, from its landing up to the terrace before the chapel's
    // doors. As a bare slope it was too short and too plain (v5, 12-24): of the ways proposed (PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md
    // 3.15) the user chose the first, waves down it from which one hides in giant shells. In v6 and v7 they were hot wax from a great
    // candle, down the one stair in the east; having played them the user found so much wax out of place in a chapel, and asked for
    // clean water and for a stair on the left as well (3.16, "이대로 지어", v8, 12-25). Now:
    //   the jars          a great stone jar over each stair's head. Every WavePeriod it is full and tips, and a wave of clear water
    //                     comes down the whole stair, higher than any pawn's jump. Whoever is in its way is knocked over and carried
    //                     off with it - down the stair, never to his death. The west one's comes half a period after the east one's.
    //   the scallops      five giant shells on edge, by the wall and by the pool in turn, their backs up the stair. The wave
    //                     breaks on a shell's back, goes over it and comes down in front of it like a curtain: in its hollow, under
    //                     the water, a dry place for two, a third only by squeezing in.
    // The wave was 1.4 m high at first, lower than the shells (1.8 m), and closed again half a metre behind each: having played it the
    // user saw wax go straight through a shell ("조개 방패 오브젝트를 그냥 뚫고 쓸려 내려오는 것처럼"), and thought of a wave so high that it
    // buries the whole stair ("높은 파도로 바꿔", v7, 12-24). It is WaveTall now, over the shells; beat, speed and dry places are the same.
    // Between two waves everybody gets one shell further, whoever sprints two, nobody three. The wave is a pure function of the
    // clock and the seed, and one function says how high it stands both when it is drawn and when it takes somebody (WaveHeight):
    // what one sees is what one gets. It dies at a gilded grating at the stair's foot, short of the landing.
    //   A place on the stair: `s` metres up it along its middle line, from the landing (0) to the terrace (StairLong); `r` how far
    // out it lies from the font's middle. `since`: seconds since the last wave's water came down on the steps (WaveSince). The west
    // stair is the east one's mirror image in the font's middle line (`side`: 0 the east one, 1 the west): angles, places and every
    // function here are the east one's, StairPlace and StairPoint turn a point of either into them and back.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the landing and the stair

        // A landing, from LandingA1 (south) to LandingA0, a hand over the dishes' tops (it is the way out for whoever
        // rides round: half a metre up, two thirds of the bots' running jumps fell short of it), its checkpoint in the middle of it,
        // facing the stair (v6: whoever falls in the pool from here on does not begin with the font again); the stair from it up along
        // the wall to the terrace at LoftY, StairIn out from the middle, on the pool's side a balustrade RailTall over the steps
        // (v6: nobody is washed or jumps over it; at the stair's foot the rim is higher than that and stands for it).
        public const int StairCount = 2;
        public const double LandingA0 = 81, LandingA1 = 105, LandingY = -.5, LandingIn = 15.6, LandingMid = 18.5, LandingYaw = 3, StairA1 = 24, StairIn = 17.4, StairMid = 19.15;
        public static double StairA0 => LandingA0;
        public static double StairY(double a) => LandingY + (LoftY - LandingY) * Clamp01((StairA0 - a) / (StairA0 - StairA1));
        public static double StairSlopeDegrees(double r) => Math.Atan2(LoftY - LandingY, r * (StairA0 - StairA1) / Rad) * Rad;

        public static double StairLong => (StairA0 - StairA1) / Rad * StairMid;
        public static double StairAngle(double s) => StairA0 - s / StairMid * Rad;
        public static double StairS(double a) => (StairA0 - a) / Rad * StairMid;

        // A point of the section seen from the stair on its side, and back.
        public static void StairPlace(double x, double z, out int side, out double s, out double r)
        {
            side = x < FontX ? 1 : 0;
            FontPolar(FontX + Math.Abs(x - FontX), z, out double a, out r);
            s = StairS(a);
        }

        public static void StairPoint(int side, double s, double r, out double x, out double z)
        {
            FontPoint(StairAngle(s), r, out x, out z);
            if (side == 1) x = 2 * FontX - x;
        }

        // ------------------------------------------------------------------ the scallops

        // Shell k (0 .. ScallopCount - 1, from the foot up) stands ScallopGap further up than the one before, the even ones by the
        // wall, the odd ones by the water: ScallopHalf either side of its middle, ScallopTall high, ScallopThick through.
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

        // The back of a shell `over` the steps there, the same way: from ScallopLeans up it leans a little over whoever sits in it, to its rim.
        public const double ScallopLeans = .9, ScallopLean = .28;
        public static double ScallopBackAt(double c, double over)
        {
            ScallopRim(c, out double up, out _);
            double lean = Math.Max(0, Math.Min(over, up) - ScallopLeans);
            return ScallopCup(c) + ScallopLean * lean * lean;
        }

        // A shell's rim, c from its middle: how high over the slope, and how far down the stair from the shell's place (it leans a
        // little over whoever sits in it). The shape its picture is drawn to, but for the ribs.
        public static void ScallopRim(double c, out double up, out double down)
        {
            double u = Math.Min(1, Math.Abs(c) / ScallopHalf);
            up = .98 + (ScallopTall - .96) * Math.Pow(1 - Math.Pow(u, 2.5), .4);
            down = ScallopCup(c) + ScallopLean * (up - ScallopLeans) * (up - ScallopLeans);
        }

        // The dry place in a shell's hollow: under the water, which shoots off the rim and comes down in front of it in a bow, by the wall
        // (or the balustrade) LeeTo down the stair from the shell's place, on the open side close to its edge: room for two, for three
        // who stand just so (up to LeeTo 1.0 five would fit, and nobody would have to shove). LeeHip: how far down the stair whose hips
        // are dry; LeeFoot: where that bow comes down on the steps.
        public const double LeeFrom = .15, LeeTo = .72;
        const double LeeWet = .05;                         // it closes in so much short of the shell's open side
        public static double LeeHip(double c) => LeeFrom + (LeeTo - LeeFrom) * Math.Pow(Clamp01((ScallopHalf - LeeWet - c) / (2 * ScallopHalf)), .8);

        public static double LeeFoot(double c)
        {
            ScallopRim(c, out double up, out double lip);
            return lip + Math.Max(.02, (LeeHip(c) - lip) / Math.Sqrt(1 - PawnHips / up));
        }

        // The water's underside over a place in a shell's hollow, over the steps: below it one is dry whatever the waves do. 0 anywhere else.
        public static double WaveRoof(double s, double r)
        {
            int over = (int)Math.Floor(s / ScallopGap);    // the shell over it; the one under it is over - 1
            double roof = 0;
            for (int k = over - 1; k <= over; k++)
            {
                if (k < 0 || k >= ScallopCount) continue;
                ByScallop(k, s, r, out double c, out double d);
                if (c > ScallopHalf || d > 1.2 || d <= ScallopCup(c)) continue;
                double foot = LeeFoot(c);
                if (d >= foot) continue;
                ScallopRim(c, out double up, out double lip);
                double u = Math.Max(0, (d - lip) / (foot - lip));
                roof = Math.Max(roof, up * (1 - u * u));
            }
            return roof;
        }

        // The middle of the way past the shells, s metres up: beside each the middle of what it leaves open, from one to the next over.
        public static double LaneR(double s)
        {
            double Beside(int k) => k < 0 ? StairMid - .45 : k >= ScallopCount ? StairMid - .35 : ScallopByWall(k) ? (StairIn + scallopR[k] - ScallopHalf) / 2
                                                                                               : (scallopR[k] + ScallopHalf + WallAt(StairAngle(scallopS[k]))) / 2;
            double u = s / ScallopGap - 1;
            int low = (int)Math.Floor(u);
            return Beside(low) + (Beside(low + 1) - Beside(low)) * Smooth((u - low - .2) / .6);
        }

        // ------------------------------------------------------------------ the jars

        // One over each stair's head, in the corner of the court beside the chapel's front: its foot's middle JarR out at JarA, JarWide
        // round, from JarFoot up to JarTop, hung in a gilded yoke at JarAxis. In sight from the landing and from all over the font.
        public const double JarA = 22.5, JarR = 21.45, JarWide = .95, JarFoot = 8.3, JarTop = 10.9, JarAxis = 9.5, JarTilt = 74;

        // Its clock, by the coming wave. JarWarn before the water is on the steps the jar is full to the brim and begins to tip;
        // JarPours before, it runs over its lip and falls. It is upright again a second after the last of it, and fills.
        public const double JarWarn = 1.9, JarPours = .9;

        // How far over it leans (0 .. 1: JarTilt degrees), how full it is (0 .. 1).
        public static double JarTips(double since)
        {
            double x = Nearest(since);
            return .3 * Smooth((x + JarWarn) / .35) + .7 * Smooth((x + JarPours + .25) / .4) - Smooth((x + JarPours - WaveSeconds) / 1);
        }

        public static double JarFull(double since)
        {
            double x = Nearest(since), emptied = Smooth((x + JarPours) / WaveSeconds);
            const double from = .1, to = WavePeriod / 2;    // it fills between two waves
            return x < WaveSeconds - JarPours ? 1 - emptied : Clamp01((x - from) / (to - from));
        }

        // How far down its fall, from the lip (0) to the steps (1), the head and the tail of the water have come.
        public static void JarFall(double since, out double head, out double tail)
        {
            double Fall(double u) => Math.Pow(Clamp01(u / JarPours), 1.6);
            double x = Nearest(since) + JarPours;
            head = Fall(x);
            tail = Fall(x - WaveSeconds);
        }

        // Seconds from the nearest moment a wave comes down on the steps: below 0 before it.
        static double Nearest(double since) => since > WavePeriod / 2 ? since - WavePeriod : since;

        // ------------------------------------------------------------------ the wave

        // Every WavePeriod, the round's seed setting the beat's start, a wave (on the west stair half a period later): its front comes
        // down on the steps at WaveS0 and goes down the stair at WaveSpeed, WaveTall high within WaveRise; behind it the water sinks to
        // WaveTail over WaveLong, and a thin film that takes nobody runs after it. Under the jar it is WaveYoung high and grows for WaveGrows down the stair; over the
        // last WaveDies it bows down into the grating, and at WaveS1 it has all gone through. Towards the pool it is lower, WaveSide of
        // its height at the balustrade, over which some of it goes (that is a picture: it falls on the rim, where nobody is).
        public const double WavePeriod = 4.2, WaveSpeed = 6, WaveS0 = 17.3, WaveS1 = .2, WaveTall = 3, WaveRise = .35, WaveTail = .3, WaveLong = 3, WaveFilm = 3.8;
        public const double WaveYoung = 1.5, WaveGrows = 2.7, WaveDies = 2.1, WaveSide = .72, WaveBow = .3, WaveHeld = .5;
        public const double WaveBack = 1.25;               // how hollow its back is (1: straight)
        const double HeldAt = 1.2, HeldLong = 2.4, WaveSpill = .5, WaveSlopes = 1, HeapLong = 1.3, HeapPast = 1.5, Heap = .15, SpreadS = 15.9;
        const int WaveSalt = 0x5C3;
        public static double WaveSeconds => WaveLong / WaveSpeed;
        // Further up the stair than this there is never any water.
        public static double WaveTop => WaveS0 + WaveSpill;

        static double WaveTime(double t, int seed, int side) => t + (Share(seed, WaveSalt, 0) + side * .5) * WavePeriod;
        public static double WaveSince(double t, int seed, int side = 0) => Wrap(WaveTime(t, seed, side), WavePeriod);
        public static long WaveNumber(double t, int seed, int side = 0) => (long)Math.Floor(WaveTime(t, seed, side) / WavePeriod);

        // How far up the stair the front of the wave has yet to go; whether there is any of it on the stair.
        public static double WaveFront(double since) => WaveS0 - WaveSpeed * since;
        public static bool WaveRuns(double since) => WaveFront(since) > WaveS1 - WaveFilm - WaveBow;

        // Seconds till a wave's front next comes to s metres up the stair, and since one last did (it lies there for WaveSeconds).
        public static double WaveUntil(double t, int seed, double s, int side = 0) => WavePeriod - WavePast(t, seed, s, side);
        public static double WavePast(double t, int seed, double s, int side = 0) => Wrap(WaveSince(t, seed, side) - (WaveS0 - s) / WaveSpeed, WavePeriod);

        // How much of its height there the wave stands `behind` metres behind its front.
        public static double WaveShare(double behind)
        {
            const double tail = WaveTail / WaveTall;
            if (behind <= 0 || behind >= WaveFilm) return 0;
            if (behind < WaveRise) return Smooth(behind / WaveRise);
            if (behind < WaveLong) return tail + (1 - tail) * Math.Pow(1 - (behind - WaveRise) / (WaveLong - WaveRise), WaveBack);
            return tail * (1 - (behind - WaveLong) / (WaveFilm - WaveLong));
        }

        // How far behind the front's foremost point, in the middle of the stair, it is at a place: a little towards its two sides (WaveBowed),
        // and by up to WaveHeld where a shell stands in its way: it has to climb that before it falls over the rim (beside it the wave runs
        // on).
        public static double WaveBowed(double r, double wall)
        {
            double side = (2 * r - StairIn - wall) / (wall - StairIn);
            return WaveBow * side * side;
        }

        public static double WaveHeldUp(double s, double r)
        {
            double lag = 0;
            int over = (int)Math.Floor(s / ScallopGap);
            for (int k = Math.Max(0, over - 1); k <= over && k < ScallopCount; k++)
            {
                ByScallop(k, s, r, out double c, out double d);
                double past = d - ScallopCup(c);
                if (past > 0 && past < HeldLong) lag += WaveHeld * (past < HeldAt ? Smooth(past / HeldAt) : Smooth((HeldLong - past) / (HeldLong - HeldAt))) * Smooth((ScallopHalf + .3 - c) / .8);
            }
            return lag;
        }

        // How far behind the wave's front a place is (what was held up catches up again before the tail), and where, r out, one is `behind`
        // metres behind it.
        public static double WavePlace(double front, double behind, double r, double wall)
        {
            double least = front + behind + WaveBowed(r, wall), low = least, high = low + WaveHeld;
            for (int turn = 0; turn < 9; turn++)
            {
                double s = (low + high) / 2;
                if (s - WaveHeldUp(s, r) * (1 - behind / WaveLong) < least) low = s;
                else high = s;
            }
            return (low + high) / 2;
        }

        // (`behind`: behind its foremost point; the other two for that place)
        public static double WaveBehind(double behind, double bowed, double held)
        {
            behind -= bowed;
            return behind <= 0 || behind >= WaveLong ? behind : (behind - held) / (1 - held / WaveLong);
        }

        // How high over the steps the wave's crest goes by at a place (`wall`: how far out the room's wall is there, for who asks for many
        // places of one row).
        public static double WaveCrest(double s, double r, double wall)
        {
            if (s <= WaveS1 || s >= WaveS0 + WaveSpill || r < StairIn - RailThick || r > wall + .02) return 0;
            double high = WaveYoung + (WaveTall - WaveYoung) * Smooth((WaveS0 - s) / WaveGrows);
            high *= Clamp01((s - WaveS1) / WaveDies) * Smooth((WaveS0 + WaveSpill - s) / WaveSpill);
            // It comes down by the wall and spreads over the stair's whole width by SpreadS.
            if (s > SpreadS) high *= Smooth((r - StairIn + .4 - 1.9 * (s - SpreadS) / (WaveS0 - SpreadS)) / .4);
            high *= WaveSide + (1 - WaveSide) * Smooth((r - StairIn) / WaveSlopes);
            // It heaps up on the back of a shell and goes over it.
            int over = (int)Math.Floor(s / ScallopGap);
            for (int k = Math.Max(0, over - 1); k <= over && k < ScallopCount; k++)
            {
                ByScallop(k, s, r, out double c, out double d);
                double off = ScallopCup(c) - d, far = off > 0 ? off / HeapLong : -off / HeapPast;
                if (far < 1) high *= 1 + Heap * Smooth(1 - far) * (1 - .5 * Clamp01(c * c / (ScallopHalf * ScallopHalf))) * Smooth((ScallopHalf + .5 - c) / .9);
            }
            return high;
        }

        // How high the water's face stands over the steps at a place; in a shell's hollow it is over one's head there (WaveRoof).
        public static double WaveHeight(double since, double s, double r) => WaveHeight(since, s, r, WallAt(StairAngle(s)));

        public static double WaveHeight(double since, double s, double r, double wall)
        {
            double behind = s - WaveFront(since);
            if (behind <= 0 || behind >= WaveFilm + WaveBow) return 0;
            double share = WaveShare(WaveBehind(behind, WaveBowed(r, wall), WaveHeldUp(s, r)));
            return share > 0 ? share * WaveCrest(s, r, wall) : 0;
        }

        // The same as far as it is round something `over` the steps there: none of it under the roof of a shell's hollow.
        public static double WaveRound(double since, double s, double r, double over)
        {
            double high = WaveHeight(since, s, r);
            return high > 0 && over < WaveRoof(s, r) ? 0 : high;
        }

        // ------------------------------------------------------------------ whom it takes

        // A pawn is in the wave when the water stands over his hips (`over` the steps) and is more than the film behind it; once taken he
        // goes with it as long as WaveHold of it is round him: knocked over (WaveKnock seconds down once it has let him go), given
        // WavePush down the stair and WaveLift up as it hits him, then carried at WaveCarry. The wave runs on faster than it carries: it
        // is past him in a second or so, some four metres further down.
        public const double WaveCatch = .2, WaveHold = .15, WaveCarry = 3.4, WavePush = 2.2, WaveLift = 1.6, WaveKnock = .5;
        // How much of the way to that speed a pawn is brought every physics step.
        public const double WaveGrip = .3;

        public static bool WaveTakes(double since, double s, double r, double over)
        {
            double high = WaveRound(since, s, r, over);
            return high > WaveCatch && high > over;
        }

        // Which way the water carries whoever it has taken, m/s: down the stair, and out from the font's middle (below 0: in). It takes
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
