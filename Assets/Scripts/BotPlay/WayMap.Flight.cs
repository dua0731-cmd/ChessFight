using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A static way's flight against what moves through it (PLANNER_SPEC.md "Timed ways"): a jump over a gap that a wheel's
    // spokes sweep (the carriage yard's walkway gap) is only good between the spokes. The movers whose swept box meets the
    // flight are found once; the search takes off only at moments their exact poses leave the arc clear, and the pilot
    // then keeps to that moment (a timed leap).
    public sealed partial class WayMap
    {
        static readonly List<BotEyes.Mover> noMovers = new List<BotEyes.Mover>();
        List<BotEyes.Mover>[] linkNear;
        readonly List<BotEyes.Mover> nearBuf = new List<BotEyes.Mover>();

        // The movers a static way's flight could meet; null: none.
        public List<BotEyes.Mover> FlightMovers(int l)
        {
            if (l < 0 || l >= L || (How)LHow[l] >= How.Throw) return null;
            if (linkNear == null || linkNear.Length < L) Array.Resize(ref linkNear, L);
            var got = linkNear[l];
            if (got == null)
            {
                Vector3 a = P[LA[l]], b = P[LB[l]];
                var box = new Bounds(a, Vector3.zero);
                box.Encapsulate(b);
                box.Encapsulate(new Vector3(a.x, Mathf.Max(a.y, b.y) + BotEyes.BodyHeight + 1f, a.z));
                box.Expand(1f);
                eyes.Near(box.center, box.extents.magnitude + 1f, nearBuf);
                got = noMovers;
                foreach (var m in nearBuf)
                    if (m.Swept.Intersects(box))
                    {
                        if (got == noMovers) got = new List<BotEyes.Mover>();
                        got.Add(m);
                    }
                linkNear[l] = got;
            }
            return got.Count > 0 ? got : null;
        }

        // Nothing that moves meets that way's flight from a take-off at t (the arc LinkClear looks at, at each moment of it).
        // The flight against the exact movers is kept by link and take-off moment, that moment on the eyes' 0.05 s steps
        // (BotEyes.Quantum, the steps their overlaps are asked at and widened for): an exact mover's poses never change, and
        // every bot's search asks the same arcs again and again (lag_c6, 12-18: in the carriage yard 3209 flights and 51917
        // poses a search, nearly all of them the conveyor's crates). The watched movers (a roaming carriage) are looked at
        // afresh each time, at the moment itself. A kept answer holds while the same movers of the flight are exact and
        // trusted (a bit each); -botWayVerify counts the answers that differ from the moment's own.
        public static long FlightCalls, FlightTicks, FlightKept, FlightVerified, FlightDiffer;
        // (way_cost: the exact part's own work on a key not kept, and the watched part's. A watched part kept 0.1 s did nothing
        // for the carriage yard - its flights meet no watched mover; a whole match asked one a search - 12-18.)
        public static long FlightMissTicks, FlightWatchCalls, FlightWatchTicks;
        const int FlightKeep = 1 << 18;       // (1 << 16 kept 79 %: the carriage yard asks some 100 000 a few seconds)
        long[] keptFlight;
        ulong[] keptMask;
        byte[] keptOpen;
        readonly List<BotEyes.Mover> exactBuf = new List<BotEyes.Mover>(), watchBuf = new List<BotEyes.Mover>();

        public bool FlightOpen(int l, double t)
        {
            var near = FlightMovers(l);
            if (near == null) return true;
            FlightCalls++;
            long f0 = System.Diagnostics.Stopwatch.GetTimestamp();
            bool open = near.Count > 64 ? FlightOpenSlow(l, t, near) : FlightOpenKept(l, t, near);
            if (Verify)
            {
                FlightVerified++;
                if (open != FlightOpenSlow(l, t, near)) FlightDiffer++;
            }
            FlightTicks += System.Diagnostics.Stopwatch.GetTimestamp() - f0;
            return open;
        }

        bool FlightOpenKept(int l, double t, List<BotEyes.Mover> near)
        {
            exactBuf.Clear();
            watchBuf.Clear();
            ulong mask = 0UL;
            double now = ChessFight.Gameplay.ObstacleClock.Now;
            for (int i = 0; i < near.Count; i++)
            {
                var m = near[i];
                if (m.Exact && now >= m.UntrustedUntil) { exactBuf.Add(m); mask |= 1UL << i; }
                else watchBuf.Add(m);
            }
            if (exactBuf.Count > 0)
            {
                if (keptFlight == null)
                {
                    keptFlight = new long[FlightKeep];
                    keptMask = new ulong[FlightKeep];
                    keptOpen = new byte[FlightKeep];
                    for (int i = 0; i < FlightKeep; i++) keptFlight[i] = -1;
                }
                long g = (long)Math.Round(t / BotEyes.Quantum);
                long key = ((long)l << 32) | (g & 0xFFFFFFFFL);
                int at = (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> 46);
                bool open;
                if (keptFlight[at] == key && keptMask[at] == mask)
                {
                    FlightKept++;
                    open = keptOpen[at] == 1;
                }
                else
                {
                    long m0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    open = Arc(l, g * BotEyes.Quantum, exactBuf, !NoStep);
                    FlightMissTicks += System.Diagnostics.Stopwatch.GetTimestamp() - m0;
                    keptFlight[at] = key;
                    keptMask[at] = mask;
                    keptOpen[at] = (byte)(open ? 1 : 2);
                }
                if (!open) return false;
            }
            if (watchBuf.Count == 0) return true;
            FlightWatchCalls++;
            long w0 = System.Diagnostics.Stopwatch.GetTimestamp();
            bool wopen = Arc(l, t, watchBuf);
            FlightWatchTicks += System.Diagnostics.Stopwatch.GetTimestamp() - w0;
            return wopen;
        }

        bool FlightOpenSlow(int l, double t, List<BotEyes.Mover> near) => Arc(l, t, near);

        // The arc LinkClear looks at, taking off at t, against these movers (onSteps: their poses at the eyes' 0.05 s steps).
        bool Arc(int l, double t, List<BotEyes.Mover> near, bool onSteps = false)
        {
            var how = (How)LHow[l];
            Vector3 a = P[LA[l]], b = P[LB[l]];
            float air = LAir[l], up = how == How.Drop ? 0f : Kick;
            for (int k = 1; k <= 5; k++)
            {
                float f = k / 6f, s = air * f;
                float rise = how == How.Dive ? (b.y - a.y) * f + .8f * Mathf.Sin(f * Mathf.PI) : FeetAt(s, up);
                var q = new Vector3(Mathf.Lerp(a.x, b.x, f), a.y + rise, Mathf.Lerp(a.z, b.z, f));
                if (onSteps ? eyes.MeetsMoverStep(near, q, t + s, .3f, .12f) : eyes.MeetsMover(near, q, t + s, .3f, .12f, null, null)) return false;
            }
            return true;
        }

        public bool FlightTimed(int l) => beats.ContainsKey(l) || FlightMovers(l) != null;
    }
}
