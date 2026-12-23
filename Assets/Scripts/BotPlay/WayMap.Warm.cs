using System;
using System.Diagnostics;

namespace ChessFight.BotPlay
{
    // Real time (WayWorld.WarmBudgetMs): the next section's map brought up to the clock a little at a time before the first
    // bot comes. A map that has stood still fills its whole window again when it is first used, all in one tick: entering
    // the stair hall stopped the game for 274 ms (f6, 12-18) and the carriage yard would for about 2 s. These are the steps
    // Tick takes (the timetable, its decks' rhythms, the dangers' window), cut by a time budget; once it is up to the clock
    // WayWorld ticks it with the used maps until the bots come.
    public sealed partial class WayMap
    {
        bool warmStarted;
        public bool Warmed { get; private set; }
        // R1128: Advance's own test for a window too far behind to go on with (it fills it all again, at once), and a warmed
        // map so far behind warmed again (WayWorld.Warm).
        public bool Behind(double now) => (long)Math.Floor(now / Dt) > KTop - 60;
        public void Unwarm() => Warmed = false;
        public bool Warming => warmStarted && !Warmed;
        // R1149: more than so many of its window's steps, a tenth of a second each, are still to be made (a map in use is at most a
        // tick or two short of it): its next tick would make them all in one frame, 14 ms each for 왕실 금고실's on a slow PC.
        public bool Short(double now, int steps = 15) => (long)Math.Floor(now / Dt) + Ahead - KTop > steps;

        // A map just made a piece at a time for a bot waiting at its section (WayWorld.Unready): its window, made from the build's
        // moment, brought on to the clock within budgetMs a call - the steps since then only, not the whole window afresh as Warm's
        // first call does. Its first tick did those 58 steps at once: 150 ms (rtc_new, 12-18).
        public bool CatchUp(double now, double budgetMs)
        {
            warmStarted = true;
            return Warm(now, budgetMs);
        }

        // Some of the way up to the clock within budgetMs; true once it is all there.
        public bool Warm(double now, double budgetMs)
        {
            if (Warmed) return true;
            long t0 = Stopwatch.GetTimestamp(), budget = (long)(budgetMs * Stopwatch.Frequency / 1000.0);
            long k = (long)Math.Floor(now / Dt);
            // the timetable, the whole window from now (Advance's own fresh start, when nobody has been here for long); started
            // again should it fall behind the clock
            if (!warmStarted || KTop <= k)
            {
                warmStarted = true;
                KNow = KTop = kSpots = k;
                kPose = k - 1;
                nextSolve = 0;
                solving = false;
                dangerTop = k;
            }
            KNow = k;
            while (KTop < k + Ahead)
            {
                Fill(KTop + 1);
                if (Stopwatch.GetTimestamp() - t0 > budget) return false;
            }
            // the dangers' rhythms on the decks' new steps
            if (dangerTop < KNow) dangerTop = KNow;
            while (dangerTop < kSpots)
            {
                foreach (var d in dangers) MarkDecks(d, dangerTop, false);
                dangerTop++;
                if (Stopwatch.GetTimestamp() - t0 > budget) return false;
            }
            // the dangers' own window, a step at a time (with the movers of the section as they are now)
            if (now >= nextSolids) { nextSolids = now + 2.0; Solids(); }
            if (k >= dTop) dTop = k;
            dNow = k;
            while (dTop < k + Steps - 1)
            {
                FillDangers(dTop - Steps + 2);
                if (Stopwatch.GetTimestamp() - t0 > budget) return false;
            }
            Warmed = true;
            return true;
        }
    }
}
