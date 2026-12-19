using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A rope whose swing changes its timing during the race (WayMap.Ropes.cs). The banquet hall's relief (R1059,
    // LooseChandeliers.Relieve) makes every chandelier stop 2.5 s at each end of its swing: a 10 s beat for the 5 s one the
    // ways were made for. The takes went on at the old moments and the let-goes came while the rope still held at the
    // beam (s8 banquet i0: from 298 s no take at the last candle beam in 120 s, "miss" with the hands on the spot and
    // turned right, 6 no_progress rescues there; let-goes with no speed at all back onto the beams). Now each such rope's
    // ways are worked out again from the take node and facing they had - the moment the rope comes into sure reach in
    // the new beat, and the let-go that lands where the way went; a way that has none any more is shut. Once the swings
    // hold, no chandelier falls (the relief winds the fallen ones up), so a way shut for a fall opens again.
    public sealed partial class WayMap
    {
        readonly Dictionary<RopeLine, double> ropeHeld = new Dictionary<RopeLine, double>();
        public int RopesRetimed, RopeWaysLost;

        static double HeldKey(RopeLine r) => r.Held ? r.HeldFrom : double.NegativeInfinity;

        void RetimeRopes(double now)
        {
            bool changed = false;
            foreach (var w in ropeList)
            {
                var r = w.Rope;
                if (r == null) continue;
                double key = HeldKey(r);
                if (!ropeHeld.TryGetValue(r, out double had)) { ropeHeld[r] = key; had = key; }
                if (had == key) continue;
                changed = true;
            }
            if (!changed) return;
            int ok = 0, lost = 0;
            var done = new HashSet<RopeLine>();
            foreach (var w in ropeList)
            {
                var r = w.Rope;
                if (r == null || ropeHeld[r] == HeldKey(r)) continue;
                done.Add(r);
                if (Retime(w, now)) ok++;
                else lost++;
            }
            foreach (var r in done) ropeHeld[r] = HeldKey(r);
            RopesRetimed += ok;
            RopeWaysLost += lost;
            world.Line("way_rope_retime")?.I("sec", Section).I("ways", ok).I("lost", lost).F("t", (float)now, "0.#").End();
            refield = true;
        }

        // The way's take and let-go again for its rope's present swing. False: none lands where it went (shut).
        bool Retime(RopeWay w, double now)
        {
            var r = w.Rope;
            int a = w.A;
            if (a < 0 || w.Links.Count == 0 || !r.isActiveAndEnabled || r.Period <= 0f) return ShutWay(w);
            float beat = BeatOf(r);
            double from = r.Held ? System.Math.Max(now, r.HeldFrom) : now;
            var hands = P[a] + Vector3.up * (RopeHips + RopeHang) + w.Facing * RopeBack;
            int steps = Mathf.CeilToInt(beat / RopeStep);
            bool inside = RopeNear(r, hands, from - RopeStep, out _) < RopeTakeAt;
            double bestTake = 0;
            float bestS = 0f, bestRide = 0f, bestCost = float.MaxValue;
            int bestB = -1;
            for (int i = 0; i < steps; i++)
            {
                double t = from + i * RopeStep;
                float dist = RopeNear(r, hands, t, out float s);
                bool inNow = dist < RopeTakeAt;
                if (inNow && !inside)
                {
                    float closest = dist;
                    for (int j = 1; j < 10; j++) closest = Mathf.Min(closest, RopeNear(r, hands, t + j * RopeStep, out _));
                    if (closest < RopeTakeSure && Nearest(r, hands, t))
                        for (float after = .5f; after < beat - .2f; after += .1f)
                        {
                            int b = LetGoAt(r, w.Facing, t + after, s, out float air);
                            if (b < 0 || !LandsOnWay(w, b)) continue;
                            float cost = after + air;
                            if (cost >= bestCost) continue;
                            bestCost = cost;
                            bestTake = t;
                            bestS = s;
                            bestRide = after;
                            bestB = b;
                        }
                }
                inside = inNow;
            }
            if (bestB < 0) return ShutWay(w);
            w.Take = bestTake;
            w.Cycle = beat;
            w.S = bestS;
            w.Ride = bestRide;
            w.Off = false;
            for (int i = 0; i < w.Links.Count; i++)
            {
                int l = w.Links[i];
                if (LB[l] == bestB)
                {
                    LCost[l] = i < w.Costs.Count ? w.Costs[i] : bestCost;
                    LAir[l] = bestCost;
                }
                else LCost[l] = Reached;
            }
            return true;
        }

        bool LandsOnWay(RopeWay w, int b)
        {
            foreach (int l in w.Links) if (LB[l] == b) return true;
            return false;
        }

        // Let go at `t` held `s` down the line facing `facing`: the floor node it comes down on (as Rides works it out).
        int LetGoAt(RopeLine r, Vector3 facing, double t, float s, out float air)
        {
            var dir = r.Direction(t);
            var back = Vector3.ProjectOnPlane(-facing, dir);
            back = back.sqrMagnitude > 1e-4f ? back.normalized * RopeBack : Vector3.zero;
            var hips = r.Point(s, t) + dir * RopeHang + back;
            var v = Vector3.ClampMagnitude(r.PointVelocity(s + RopeHang, t), RopeMost);
            var from = hips - Vector3.up * RopeHips;
            int b = ThrowTo(from, v, GF, out air);
            if (b < 0 || Shut[b] || from.y - P[b].y > RopeFallMost) return -1;
            return b;
        }

        bool ShutWay(RopeWay w)
        {
            w.Off = true;
            foreach (int l in w.Links) LCost[l] = Reached;
            return false;
        }
    }
}
