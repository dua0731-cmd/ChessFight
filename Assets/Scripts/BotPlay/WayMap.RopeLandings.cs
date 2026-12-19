using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Where the ropes put their riders down (R8, whole matches mr7 12-19): at the banquet's candle beams the rope before lets
    // its rider go at the very moment the next rope's end comes to the beam, and lands him 0.5 m behind that rope's take
    // spot - on the line its taker walks in by and where it waited back (WayPilot.RopeBack.cs). At the second beam a turn
    // there took 10 s at the median (5 s elsewhere), 80 put-offs and 23 turns given up in 67 turns. The pilot keeps its
    // waiting places off these landings (RopeLandingClear).
    public sealed partial class WayMap
    {
        readonly List<Vector3> ropeLands = new List<Vector3>();
        int ropeLandsOf = -1;

        // How far (flat, at most `most`) the nearest rope landing within 1.5 m of the height is from `p`.
        public float RopeLandingClear(Vector3 p, float most)
        {
            if (ropeLandsOf != ropeList.Count)
            {
                ropeLandsOf = ropeList.Count;
                ropeLands.Clear();
                var seen = new HashSet<int>();
                foreach (var w in ropeList)
                    foreach (int l in w.Links)
                        if (l >= 0 && l < L && seen.Add(LB[l])) ropeLands.Add(P[LB[l]]);
            }
            float best = most;
            foreach (var q in ropeLands)
            {
                if (Mathf.Abs(q.y - p.y) > 1.5f) continue;
                float dx = q.x - p.x, dz = q.z - p.z;
                if (dx * dx + dz * dz >= best * best) continue;
                best = Mathf.Sqrt(dx * dx + dz * dz);
            }
            return best;
        }

        // R10 (mr14 12-19): the last candle beam (z 240) lost its waiters to the ropes' riders. The rope before ends its swing
        // over the beam with its rider's feet 0.36 m over the board, along the same line as the next rope's take, and 18 of
        // the 21 falls off that beam came from a hit (way_hit, two bots at once, 0.6 m apart, standing 0.8 - 3 m along the
        // east line). How far a spot is (at a standing pawn's 0.4, 0.9 and 1.4 m) from every rope's swept space - the rope and
        // a rider hanging 1.7 m below its end - over a beat, at most 1.5 m; worked out once a node and kept 20 s.
        readonly Dictionary<int, float> sweepClear = new Dictionary<int, float>();
        readonly Dictionary<int, double> sweepAt = new Dictionary<int, double>();
        readonly List<RopeLine> sweepRopes = new List<RopeLine>();
        int sweepRopesOf = -1;

        public float RopeSweepClear(int n)
        {
            if (n < 0 || n >= N) return 1.5f;
            double now = ObstacleClock.Now;
            if (sweepAt.TryGetValue(n, out double at) && now - at < 20.0 && now >= at) return sweepClear[n];
            if (sweepRopesOf != ropeList.Count)
            {
                sweepRopesOf = ropeList.Count;
                sweepRopes.Clear();
                foreach (var w in ropeList)
                    if (w.Rope != null && !sweepRopes.Contains(w.Rope)) sweepRopes.Add(w.Rope);
            }
            var p = P[n];
            float best = 1.5f;
            foreach (var r in sweepRopes)
            {
                if (r == null) continue;
                var top = r.Top;
                float reach = r.Length + 2.5f;
                if (top.y < p.y || top.y - r.Length - 2.2f > p.y + 1.5f) continue;
                if ((top.x - p.x) * (top.x - p.x) + (top.z - p.z) * (top.z - p.z) > reach * reach) continue;
                double beat = r.Held ? r.Period + 2f * r.Hold : r.Period;
                for (int i = 0; i < 24 && best > 0f; i++)
                {
                    double t = now + beat * i / 24.0;
                    var end = r.Point(r.Length, t);
                    for (int k = 0; k < 3; k++)
                    {
                        var q = p + Vector3.up * (.4f + .5f * k);
                        float d = r.Distance(q, t, out _);
                        // the rider: from the rope's end down 1.7 m
                        float y = Mathf.Clamp(q.y, end.y - 1.7f, end.y);
                        var on = new Vector3(end.x, y, end.z);
                        d = Mathf.Min(d, Vector3.Distance(q, on));
                        if (d < best) best = d;
                    }
                }
            }
            sweepClear[n] = best;
            sweepAt[n] = now;
            return best;
        }
    }
}
