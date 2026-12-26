using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // The swinging ropes on a course's prepared ways (R1152; RopeLine, RagdollPawn.Rope.cs): the banquet hall's chandeliers.
    // The records do not say what a person hung from, only that it was in the air for seconds with the button held. A rope's
    // swing is the clock's alone, so the rope and the moment of its beat are found again by laying the person's flight on
    // each rope's swing: the one it keeps to. The piece can then be gone along when that rope is at that moment again.
    public sealed partial class RouteCourse
    {
        public sealed class Ride
        {
            public RopeLine Rope;
            public int On, Off;                        // the looks it is held from and to
            public double At;                          // a clock time of look On (and every Cycle from it)
            public float Cycle, S;                     // the rope's beat; how far down it the hands are
            public bool Jump, Shut, Held;              // off it with a jump; its chandelier falls; its swing stops at the ends
            public int Rank = -1;                      // the chandeliers' rank (-1: none)
        }

        const float Hang = WayMap.RopeHang, Behind = WayMap.RopeBack;
        readonly List<Ride> rides = new List<Ride>();
        readonly List<RopeLine> ropes = new List<RopeLine>();
        LooseChandeliers chandeliers;

        // The piece's next ride from a look on (null: none).
        public Ride RideAfter(Clip c, int from)
        {
            var list = asks[c.Index].Rides;
            if (list != null) foreach (var r in list) if (r.Off > from) return r;
            return null;
        }

        public bool Rides(Clip c) => asks[c.Index].Rides != null;

        // When its rope is where the person had it, the time nearest to t.
        public static double TakeAt(Ride r, double t) => r.At + Math.Round((t - r.At) / r.Cycle) * r.Cycle;

        bool Swings(Ask a, int from, double t0, double most)
        {
            foreach (var r in a.Rides)
            {
                if (r.On <= from) continue;
                double t = t0 + r.On * RouteBook.Step;
                if (r.Shut || Math.Abs(t - TakeAt(r, t)) > most) return false;
            }
            return true;
        }

        void FindRopes(PawnRushSection section)
        {
            foreach (var r in RopeLine.All)
                if (r != null && r.isActiveAndEnabled && r.Period > .1f && Mathf.Abs(r.SwingDegrees) > 1f && r.GetComponentInParent<PawnRushSection>() == section) ropes.Add(r);
            chandeliers = section.GetComponentInChildren<LooseChandeliers>(true);
        }

        // Seconds in the air with the button held: laid on every rope near. A long one that keeps to none is no way for a bot,
        // nor one with a hand on something that is not known here (a button only pressed, where there are no ropes, is a jump).
        void FindRides(Clip c)
        {
            var a = asks[c.Index];
            foreach (var h in c.Hops)
            {
                int from = -1, to = -1, held = 0;
                for (int j = h.A + 1; j < h.B; j++)
                {
                    if (c.R[j].Kind == On.Air && (c.R[j].Keys & RouteBook.Grab) != 0) { if (from < 0) from = j; to = j; }
                    if ((c.R[j].Keys & RouteBook.Hold) != 0) held++;
                }
                if (from < 0 || to - from < 12) continue;
                Ride best = null;
                float least = .16f;
                foreach (var r in ropes)
                {
                    var ride = Fit(c, r, from, to, ObstacleClock.Now, ref least);
                    if (ride != null) best = ride;
                }
                if (best == null) { if (!FindTurn(c, h) && !(Skate != null && Skate.Carried(c, h)) && (held > 12 || ropes.Count > 0 && to - from > 24)) a.Out = true; continue; }
                // (off it by a jump: gone on that very look, though the button stays down a little longer and the body beside the rope)
                for (int j = Mathf.Min(best.Off + 3, h.B - 1); j > best.On + 6; j--)
                {
                    if ((c.R[j].Keys & RouteBook.Jump) == 0 || (c.R[j - 1].Keys & RouteBook.Jump) != 0) continue;
                    best.Off = j;
                    best.Jump = true;
                    break;
                }
                for (int k = 0; chandeliers != null && k < chandeliers.Ranks; k++)
                    if (chandeliers.Loose(k) == best.Rope || chandeliers.Fast(k) == best.Rope) best.Rank = k;
                if (a.Rides == null) a.Rides = new List<Ride>();
                a.Rides.Add(best);
                rides.Add(best);
            }
        }

        static float BeatOf(RopeLine r) => r.Held ? r.Period + 2f * r.Hold : r.Period;

        // How far from hanging on the rope the hips are at a time, and how far down it that is.
        static float OffRope(RopeLine r, Vector3 hips, double t, out float s)
        {
            var d = r.Direction(t);
            var q = hips - r.Top;
            s = Vector3.Dot(q, d) - Hang;
            return Mathf.Abs((q - d * (s + Hang)).magnitude - Behind);
        }

        // The person's looks from..to laid on a rope's swing: at which moment of its beat they keep to it, if at any nearer than
        // `least` (m, the mean).
        Ride Fit(Clip c, RopeLine r, int from, int to, double now, ref float least)
        {
            var side = r.transform.rotation * Vector3.right;
            var mid = Origin + c.R[(from + to) / 2].P;
            if (Mathf.Abs(Vector3.Dot(mid - r.Top, side)) > 1f || (mid - r.Top).magnitude > r.Length + 1.6f) return null;
            // (the first looks: the hands were not there yet - some held the button long before the rope came; the last: let go already)
            int a = 0, b = to - Mathf.Min(4, (to - from) / 5);
            float beat = BeatOf(r), best = float.MaxValue, at = 0f;
            foreach (int late in new[] { Mathf.Min(6, (to - from) / 4), (to - from) / 4, (to - from) / 2 })
            {
                a = from + late;
                if (b - a < 8) break;
                best = float.MaxValue;
                for (float u = 0f; u < beat; u += .2f) { float e = Error(c, r, a, b, now + u, 3); if (e < best) { best = e; at = u; } }
                float mid0 = at;
                for (float u = mid0 - .18f; u < mid0 + .19f; u += .03f) { float e = Error(c, r, a, b, now + u, 2); if (e < best) { best = e; at = u; } }
                if (best < .16f) break;
            }
            if (best >= least) return null;
            least = best;
            // on from the first look that keeps to it, off after the last
            OffRope(r, Origin + c.R[(a + b) / 2].P, now + at + ((a + b) / 2 - a) * RouteBook.Step, out float s0);
            bool Keeps(int j) => OffRope(r, Origin + c.R[j].P, now + at + (j - a) * RouteBook.Step, out float s) < .3f && Mathf.Abs(s - s0) < .8f;
            int on = a, off = b;
            while (on > from && Keeps(on - 1)) on--;
            while (off < to && Keeps(off + 1)) off++;
            return new Ride { Rope = r, On = on, Off = off, At = now + at + (on - a) * RouteBook.Step, Cycle = beat, S = s0, Held = r.Held };
        }

        // Mean distance of the looks a..b from hanging on the rope, look a at t; its place on the rope must hardly change (people
        // climb it a little as they swing: half a metre of it is nothing, 12-24).
        float Error(Clip c, RopeLine r, int a, int b, double t, int step)
        {
            float sum = 0f, lo = float.MaxValue, hi = float.MinValue;
            int n = 0;
            for (int j = a; j <= b; j += step, n++)
            {
                sum += OffRope(r, Origin + c.R[j].P, t + (j - a) * RouteBook.Step, out float s);
                lo = Mathf.Min(lo, s);
                hi = Mathf.Max(hi, s);
            }
            return n == 0 || lo < 0f || hi > r.Length + .4f ? float.MaxValue : sum / n + Mathf.Max(0f, hi - lo - .15f) * .1f;
        }

        // Every half second: a chandelier seen to fall, or known by the other's being ridden safely, is left alone; swings that
        // stop at their ends now (the section's relief) are laid on the records again.
        double nextRopes = double.NegativeInfinity;

        void WatchRopes(double now)
        {
            if (rides.Count == 0 || now < nextRopes && now > nextRopes - 2.0) return;
            nextRopes = now + .5;
            bool changed = false, beats = false;
            foreach (var r in rides) if (r.Rope != null && r.Rope.Held != r.Held) beats = true;
            if (beats)
                foreach (var c in Book.Clips)
                {
                    var a = asks[c.Index];
                    if (a.Rides == null) continue;
                    foreach (var r in a.Rides)
                    {
                        if (r.Rope == null || r.Rope.Held == r.Held) continue;
                        float least = .3f;
                        var again = Fit(c, r.Rope, r.On, r.Off, now, ref least);
                        r.Held = r.Rope.Held;
                        r.Cycle = BeatOf(r.Rope);
                        r.Shut = again == null;
                        if (again != null) r.At = again.At + (r.On - again.On) * RouteBook.Step;
                        changed = true;
                    }
                    if (a.When != null) for (int i = 0; i < Kept; i++) a.When[i] = long.MinValue;
                }
            if (chandeliers != null)
                foreach (var r in rides)
                {
                    if (r.Rank < 0 || r.Shut || r.Held) continue;
                    if (!(chandeliers.Fallen(r.Rank) || chandeliers.Proven(r.Rank)) || chandeliers.Loose(r.Rank) != r.Rope) continue;
                    r.Shut = changed = true;
                }
            if (changed) stale = true;
        }

        bool ShutRide(Clip c)
        {
            var list = asks[c.Index].Rides;
            if (list != null) foreach (var r in list) if (r.Shut) return true;
            return false;
        }
    }
}
