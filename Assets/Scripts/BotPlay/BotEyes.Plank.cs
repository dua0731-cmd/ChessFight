using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using G = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's seesaw (SeesawPlank, R1152): a plank that tips with whoever walks on it. As a part that is only
    // watched it was somewhere within 3 m a second from now, and every prepared way over it was shut at every moment (125 searches
    // of one match found none, 12-24). But the restorer who walks it end to end goes by the clock and weighs as much as three
    // pawns, and it turns at 6 degrees a second: from how it stands now, with those on it now, its next seconds are reckoned as
    // anyone who sees her coming does. Only where prepared ways are (or are being marked): the way planner's maps stay as they were.
    public sealed partial class BotEyes
    {
        const double PlankStep = .1, PlankEvery = .2;  // s between its reckoned angles; s they are good for
        const int PlankLooks = 430;                    // (43 s ahead: longer than a bot waits)

        void Planks(HashSet<int> taken)
        {
            foreach (var s in round.GetComponentsInChildren<SeesawPlank>(true))
            {
                if (s == null) continue;
                var section = s.GetComponentInParent<PawnRushSection>(true);
                if (!RouteBook.Annotates && (section == null || !RouteBook.Steer || RouteBook.For(section.Id) == null)) continue;
                var body = WayDangers.Read<Rigidbody>(s, "plank");
                if (body == null) continue;
                var m = NewMover(Kind.Plank, body.transform, body, null, "SeesawPlank");
                if (m.Shapes.Length == 0) continue;
                m.See = s;
                taken.Add(body.GetInstanceID());
                Activate(m);
            }
        }

        // The restorer stands on the plank and moves along it: no part of its shape (she is a danger of her own, RestorerDanger).
        static bool OnPlank(Collider c) => c.name.StartsWith("PG restorer", StringComparison.Ordinal);

        Pose PlankAt(Mover m, double t)
        {
            var at = m.See.transform;
            return new Pose(at.position, at.rotation * Quaternion.Euler(m.Told != null ? m.Told(t) : PlankAhead(m, t), 0f, 0f));
        }

        // Its angles from now on (kept for a fifth of a second; what was asked before that is asked again).
        void Foresee(Mover m)
        {
            double now = ObstacleClock.Now;
            if (m.Told != null || m.Ahead != null && now < m.AheadAt + PlankEvery && now >= m.AheadAt) return;
            if (m.Ahead == null) m.Ahead = new float[PlankLooks + 1];
            m.AheadAt = now;
            m.Version++;
            float a = m.See.Angle, load = m.See.Load;
            for (int i = 0; i <= PlankLooks; i++)
            {
                m.Ahead[i] = a;
                // (those on it walk on: after a few seconds it is hers again)
                float there = Mathf.Clamp01(1f - ((float)(i * PlankStep) - 1f) / 3f);
                float to = Mathf.Clamp(G.SeeK * (G.RestorerWeight * G.Restorer(now + i * PlankStep) + load * there), -G.SeeMax, G.SeeMax);
                a = Mathf.MoveTowards(a, to, G.SeeRate * (float)PlankStep);
            }
        }

        float PlankAhead(Mover m, double t)
        {
            Foresee(m);
            double k = (t - m.AheadAt) / PlankStep;
            if (k <= 0.0) return m.Ahead[0];
            // (further off than that: one of her rounds earlier)
            if (k >= PlankLooks) k -= Math.Ceiling((k - PlankLooks + 1.0) * PlankStep / G.SeeCycle) * (G.SeeCycle / PlankStep);
            int j = Mathf.Clamp((int)k, 0, PlankLooks - 1);
            return Mathf.Lerp(m.Ahead[j], m.Ahead[j + 1], (float)(k - j));
        }

        // ------------------------------------------------------------------ the annotator: how it stood in a record

        static float[] plankAlone;

        // The angle she alone gives it (it settles within one of her rounds: the same in each).
        static float Alone(double t)
        {
            const double Quarter = .05;
            int n = (int)Math.Ceiling(G.SeeCycle / Quarter);
            if (plankAlone == null)
            {
                plankAlone = new float[n];
                for (int i = 0; i < n; i++) plankAlone[i] = G.SeesawAlone(10.0 * G.SeeCycle + i * Quarter);
            }
            return plankAlone[Mathf.Clamp((int)(G.Mod(t, G.SeeCycle) / Quarter), 0, n - 1)];
        }

        /// <summary>A record says where somebody was, not how the plank stood: that is read off the height they had on it (feet on
        /// the floor or on it, in the order of time), and between and beside those moments she has it.</summary>
        public void TellPlanks(int section, List<KeyValuePair<double, Vector3>> stood)
        {
            foreach (var m in Movers)
            {
                if (m.See == null || m.Section != section) continue;
                var known = new List<KeyValuePair<double, float>>();
                foreach (var kv in stood)
                {
                    var q = m.See.transform.InverseTransformPoint(kv.Value);
                    float along = Mathf.Abs(q.z);
                    if (Mathf.Abs(q.x) > G.SeeWide * .5f + .25f || along > G.SeeHalf + .1f || along < .9f) continue;
                    float a = -Mathf.Atan2(q.y, along) * Mathf.Rad2Deg * Mathf.Sign(q.z);
                    if (Mathf.Abs(a) <= G.SeeMax + 1.5f) known.Add(new KeyValuePair<double, float>(kv.Key, Mathf.Clamp(a, -G.SeeMax, G.SeeMax)));
                }
                m.Told = t => Between(known, t);
                m.Version++;
            }
        }

        static float Between(List<KeyValuePair<double, float>> known, double t)
        {
            int lo = 0, hi = known.Count;                                   // (the first one after t)
            while (lo < hi) { int mid = (lo + hi) / 2; if (known[mid].Key <= t) lo = mid + 1; else hi = mid; }
            bool before = lo > 0, after = lo < known.Count;
            if (before && after && known[lo].Key - known[lo - 1].Key < 1.5)
                return Mathf.Lerp(known[lo - 1].Value, known[lo].Value, (float)((t - known[lo - 1].Key) / Math.Max(1e-3, known[lo].Key - known[lo - 1].Key)));
            float alone = Alone(t);
            double ago = before ? t - known[lo - 1].Key : double.MaxValue, till = after ? known[lo].Key - t : double.MaxValue;
            if (Math.Min(ago, till) > 5.0) return alone;
            return ago <= till ? Mathf.MoveTowards(known[lo - 1].Value, alone, G.SeeRate * (float)ago) : Mathf.MoveTowards(known[lo].Value, alone, G.SeeRate * (float)till);
        }
    }
}
