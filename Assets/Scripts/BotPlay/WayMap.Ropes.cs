using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Ways by a swinging rope (PLANNER_SPEC.md "Ropes"; RopeLine, RagdollPawn.Rope.cs): from a floor its end swings within
    // the hands' reach, held (the button) as it comes, hung from while it swings, let go where the fall comes down on a
    // floor. A rope's swing is the clock's alone, so each way is a take at one moment of its beat and a let-go a set time
    // later. Of each rank of the banquet's chandeliers one falls with whoever rides it through the middle: the one seen to
    // fall, or known by the other's being ridden through safely, is left alone; till then either may be taken.
    public sealed partial class WayMap
    {
        // The pawn on a rope (RagdollPawn.Rope.cs): its hands this high over the hips and this far ahead of them when it takes
        // hold; hanging, the hips this far down the line from the hands and behind it; how near the hands must come; no hold
        // nearer the top than this; no faster off it than this.
        public const float RopeHang = .62f, RopeBack = .22f, RopeReach = .7f, RopeTopGap = .35f, RopeMost = 7f;
        // (a take is counted from where its hands come this near, and kept only where they come nearer still)
        const float RopeTakeAt = .62f, RopeTakeSure = .58f, RopeStep = .05f, RopeFallMost = 4f, RopeHips = .256f;

        // A way off a place at one moment of a beat only: a rope taken as it swings by, a spring that throws as it fires.
        public class Beat
        {
            public double Take;                    // a clock time it goes at (and every Cycle from it)
            public float Cycle, Window, Lead = .3f;   // a beat's seconds; slack after Take; stood there this long before
            public bool Off;                       // given up
        }

        public sealed class RopeWay : Beat
        {
            public RopeLine Rope;
            public int Rank = -1;                  // the banquet chandeliers' rank, -1 none
            public float S, Ride;                  // how far down the line it is held; take to let-go
            public Vector3 Facing;                 // level: faced while taking it and hanging
            public readonly List<int> Links = new List<int>();
            public int A = -1;                     // the floor node it is taken from (WayMap.RopesRetime.cs)
            public readonly List<float> Costs = new List<float>();   // each link's own price as built
        }

        readonly Dictionary<int, RopeWay> ropeWays = new Dictionary<int, RopeWay>();
        readonly Dictionary<int, Beat> beats = new Dictionary<int, Beat>();
        public bool OnBeat(int l) => beats.ContainsKey(l);
        readonly List<RopeWay> ropeList = new List<RopeWay>();
        LooseChandeliers chandeliers;
        double nextRopes;
        int ropeState = -1;

        public RopeWay RopeOf(int l) => ropeWays.TryGetValue(l, out var w) ? w : null;

        static float BeatOf(RopeLine r) => r.Held ? r.Period + 2f * r.Hold : r.Period;

        // How near the hands at `hands` are to the rope at `t`, and how far down it that is (as the game measures it).
        static float RopeNear(RopeLine r, Vector3 hands, double t, out float s)
        {
            float d = r.Distance(hands, t, out s);
            if (s < RopeTopGap) { d = Vector3.Distance(hands, r.Point(RopeTopGap, t)); s = RopeTopGap; }
            return d;
        }

        struct RopeCand
        {
            public int A, B;
            public float Cost, Air;
            public RopeWay Way;
        }

        // (a piece some 8 floor nodes in a rope's reach at a time: the banquet hall's 10 ropes were a frame of 250 ms, rtg 12-18;
        // the moment the swings are counted from stays the first piece's)
        IEnumerable<int> RopeSteps()
        {
            if (RopeLine.All == null || RopeLine.All.Count == 0) yield break;
            var all = new List<RopeLine>(RopeLine.All);   // (a rope on or off between pieces would break the walk over the live list)
            chandeliers = Object.FindFirstObjectByType<LooseChandeliers>();
            double now = ObstacleClock.Now;
            int ropes = 0, made = 0, tried = 0;
            var cands = new Dictionary<long, RopeCand>();
            foreach (var r in all)
            {
                if (r == null || !r.isActiveAndEnabled || r.Length < 1f || r.Period <= 0f) continue;
                float len = r.Length, reach = len + 1.8f, beat = BeatOf(r);
                var top = r.Top;
                var side = r.transform.rotation * Vector3.right;
                var fwd = r.transform.rotation * Vector3.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) continue;
                fwd.Normalize();
                int rank = RankOf(r), before = cands.Count;
                int steps = Mathf.CeilToInt(beat / RopeStep);
                for (int n = 0; n < N; n++)
                {
                    if (Shut[n]) continue;
                    var d = P[n] - top;
                    if (d.y > -1f || d.y < -reach || Mathf.Abs(Vector3.Dot(d, side)) > 1f || d.sqrMagnitude > reach * reach) continue;
                    if ((++tried & 7) == 0) yield return FloorSlot;
                    var hips = P[n] + Vector3.up * RopeHips;
                    for (int f = 0; f < 2; f++)
                    {
                        var facing = f == 0 ? fwd : -fwd;
                        var hands = hips + Vector3.up * RopeHang + facing * RopeBack;
                        bool inside = RopeNear(r, hands, now - RopeStep, out _) < RopeTakeAt;
                        for (int i = 0; i < steps; i++)
                        {
                            double t = now + i * RopeStep;
                            float dist = RopeNear(r, hands, t, out float s);
                            bool inNow = dist < RopeTakeAt;
                            if (inNow && !inside)
                            {
                                // (a graze is no take: it must come nearer than that while it is in reach)
                                float closest = dist;
                                for (int j = 1; j < 10; j++) closest = Mathf.Min(closest, RopeNear(r, hands, t + j * RopeStep, out _));
                                if (closest < RopeTakeSure && Nearest(r, hands, t)) Rides(r, rank, n, facing, t, s, beat, cands);
                            }
                            inside = inNow;
                        }
                    }
                }
                if (cands.Count > before) ropes++;
            }
            foreach (var c in cands.Values)
            {
                int l = AddLink(c.A, c.B, How.Rope, c.Way.Ride + c.Air, 0f, c.Cost);
                ropeWays[l] = c.Way;
                beats[l] = c.Way;
                c.Way.Links.Add(l);
                c.Way.A = c.A;
                c.Way.Costs.Add(c.Cost);
                if (!ropeList.Contains(c.Way)) ropeList.Add(c.Way);
                made++;
            }
            if (made > 0) BuildText += $" ropes={ropes}/{made}";
            WatchRopes(now, true);
        }

        // Some moment of the take where this rope is in sure reach and nearer the hands than every other by 0.1 m (the hands
        // take the nearest in reach: w_b15, at a candle beam the rope before ends its swing as the next begins, and 13 of 24
        // takes were of the wrong one).
        bool Nearest(RopeLine r, Vector3 hands, double t)
        {
            for (int j = 0; j < 10; j++)
            {
                double u = t + j * RopeStep;
                float mine = RopeNear(r, hands, u, out _);
                if (mine >= RopeTakeSure) continue;
                bool first = true;
                foreach (var o in RopeLine.All)
                {
                    if (o == null || o == r || !o.isActiveAndEnabled) continue;
                    if (RopeNear(o, hands, u, out _) < mine + .1f) { first = false; break; }
                }
                if (first) return true;
            }
            return false;
        }

        // Taken at `take` from node a: each let-go through the beat that comes down on a floor - the gentlest for each floor
        // spot (little speed, little fall), the soonest among the same.
        void Rides(RopeLine r, int rank, int a, Vector3 facing, double take, float s, float beat, Dictionary<long, RopeCand> cands)
        {
            RopeWay way = null;
            for (float after = .5f; after < beat - .2f; after += .1f)
            {
                double t = take + after;
                var dir = r.Direction(t);
                var back = Vector3.ProjectOnPlane(-facing, dir);
                back = back.sqrMagnitude > 1e-4f ? back.normalized * RopeBack : Vector3.zero;
                var hips = r.Point(s, t) + dir * RopeHang + back;
                var v = Vector3.ClampMagnitude(r.PointVelocity(s + RopeHang, t), RopeMost);
                var from = hips - Vector3.up * RopeHips;
                int b = ThrowTo(from, v, GF, out float air);
                if (b < 0 || b == a || Shut[b]) continue;
                float fall = from.y - P[b].y;
                if (fall > RopeFallMost || P[a].y - P[b].y > RopeFallMost) continue;
                // (facing the way it will be carried: the way it came in, as a rope before carried it - w_b19: takes planned
                // with the back to the ride had the bots that landed on a candle beam turn round on it, and 137 swings went by)
                float cost = after + air + 1f + v.magnitude * .2f + Mathf.Max(0f, fall - 1f) * .3f + (Edge[b] < .4f ? .8f : 0f)
                             + (Edge[a] < .2f ? .5f : 0f) + (rank >= 0 ? 1f : 0f) + (Vector3.Dot(facing, P[b] - P[a]) < 0f ? 2f : 0f);
                long key = ((long)a << 32) | (uint)b;
                if (cands.TryGetValue(key, out var had) && had.Cost <= cost) continue;
                if (way == null || Mathf.Abs(way.Ride - after) > 1e-3f)
                    way = new RopeWay { Rope = r, Rank = rank, Take = take, Cycle = beat, S = s, Ride = after, Window = .15f, Lead = .8f, Facing = facing };   // (time to come in on its line)
                cands[key] = new RopeCand { A = a, B = b, Cost = cost, Air = air, Way = way };
            }
        }

        int RankOf(RopeLine r)
        {
            if (chandeliers == null) return -1;
            for (int k = 0; k < chandeliers.Ranks; k++)
                if (chandeliers.Loose(k) == r || chandeliers.Fast(k) == r) return k;
            return -1;
        }

        // What everyone can see of the chandeliers: the one that fell, the one ridden through the middle safely - and so the
        // other of the rank is the one that falls. Its ropes are left alone from then on.
        void WatchRopes(double now, bool first = false)
        {
            if (ropeList.Count == 0 || !first && now < nextRopes) return;
            nextRopes = now + .5;
            if (!first) RetimeRopes(now);   // (a swing that changed its timing: WayMap.RopesRetime.cs)
            if (chandeliers == null) return;
            int state = 0;
            for (int k = 0; k < chandeliers.Ranks && k < 15; k++)
                if (chandeliers.Fallen(k) || chandeliers.Proven(k)) state |= 1 << k;
            if (state == ropeState) return;
            ropeState = state;
            int off = 0;
            foreach (var w in ropeList)
            {
                // (not once the swings hold at their ends: the section's relief, when no chandelier falls any more)
                if (w.Off || w.Rank < 0 || (state >> w.Rank & 1) == 0 || chandeliers.Loose(w.Rank) != w.Rope || w.Rope.Held) continue;
                w.Off = true;
                foreach (int l in w.Links) LCost[l] = Reached;
                off++;
            }
            if (off > 0 && !first) refield = true;
        }

        // Seconds from `clock` till the beat next comes (none while it is on now).
        static float BeatWait(Beat w, double clock)
        {
            double u = (clock - w.Take) % w.Cycle;
            if (u < 0.0) u += w.Cycle;
            return u <= w.Window ? 0f : (float)(w.Cycle - u);
        }
    }
}
