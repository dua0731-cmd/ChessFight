using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using S = ChessFight.PawnRush.KnightStablesTimes;
using KS = ChessFight.PawnRush.KnightStablesBuilder;

namespace ChessFight.BotPlay
{
    // The stables' training knights (TrainingKnight, R1152): each waits on its pad until somebody has stood on its top for 0.4 s,
    // leaps an L over the ditch with whoever is on it, stands there 3 s and leaps home. Where one is goes by its riders, not by
    // the clock, so as a part "known by the clock" it stood at home for ever: every recorded way over the ditch was one on
    // something unknown, and no prepared way led through the course (12-24). What anyone sees of them is enough: at home it goes
    // when I get on, under way it goes on as it began. That one of the three strays nobody sees beforehand, so the bots are not
    // told either (never TrainingKnight.Wild): its rider finds out.
    // Only where prepared ways are (or are being marked): the way planner's maps stay as they were.
    public sealed partial class BotEyes
    {
        internal struct Leap { public double At; public int Spot; }   // a ride: when it set off (the obstacle clock) and where to

        bool Knight(Obstacle o, HashSet<int> taken)
        {
            if (!(o is TrainingKnight k)) return false;
            var section = k.GetComponentInParent<PawnRushSection>(true);
            if (!RouteBook.Annotates && (section == null || !RouteBook.Steer || RouteBook.For(section.Id) == null)) return false;
            var body = k.GetComponent<Rigidbody>();
            var m = NewMover(Kind.Knight, k.transform, body, null, nameof(TrainingKnight));
            m.Knight = k;
            if (body != null) taken.Add(body.GetInstanceID());
            Activate(m);
            return true;
        }

        // All it may sweep over on an ordinary ride, and its fastest.
        void RideOver(Mover m)
        {
            Vector3 was = Vector3.zero;
            for (double u = 0.0; u < S.KnRide; u += .1)
            {
                var p = KnightPose(m, u, -1);
                if (u > 0.0) m.MaxSpeed = Mathf.Max(m.MaxSpeed, (p.position - was).magnitude / .1f);
                was = p.position;
                Grow(m, p);
            }
        }

        Pose KnightPose(Mover m, double u, int spot)
        {
            S.Ride(m.Knight.Index, u, spot, out var at, out _);
            var home = S.PadNorth[m.Knight.Index];
            return new Pose(m.Knight.PadWorld(true) + m.BaseR * new Vector3(at.x - home.x, at.y, at.z - home.y), m.BaseR);
        }

        // Do feet at `l` from its foot stand on its top? (TrainingKnight.Riders)
        internal static bool Atop(Vector3 l) => l.y >= KS.KnTop - .2f && new Vector2(l.x, l.z).magnitude <= KS.KnTopD * .5f + .1f;

        // The ride it is on, the last one it was on, or the one somebody on it is about to set off.
        void Riding(Mover m)
        {
            if (m.Rode != null || m.WentAsked == Time.fixedTimeAsDouble) return;
            m.WentAsked = Time.fixedTimeAsDouble;
            double here = Time.timeAsDouble, now = ObstacleClock.Now, at = m.Knight.RideAt;
            int spot = m.Knight.Spot;
            double went = double.IsNegativeInfinity(at) ? at : at - here + now;
            if (!(here < at + S.KnRide))
            {
                double since = WayDangers.Read<double>(m.Knight, "mountedSince");
                if (since >= 0.0) { went = since + S.KnMount - here + now; spot = -1; }
            }
            if (spot == m.WentTo && (went == m.Went || Math.Abs(went - m.Went) < .05)) return;
            m.Went = went;
            m.WentTo = spot;
            m.Version++;
        }

        // What is known of it now, by a number that changes with it.
        internal int Stir(Mover m) { Riding(m); return m.Version; }

        // When the ride it is on (or was on last) set off, by the obstacle clock.
        internal double WentAt(Mover m) { Riding(m); return m.Went; }

        // Where a knight is at time t for one who is on its top from `on` on (NaN: for one who only looks).
        internal Pose KnightAt(Mover m, double t, double on)
        {
            double went = double.NegativeInfinity;
            int spot = -1;
            if (m.Rode != null)
                foreach (var r in m.Rode) { if (r.At <= t) { went = r.At; spot = r.Spot; } }
            else
            {
                Riding(m);
                went = m.Went;
                spot = m.WentTo;
                double home = went + S.KnRide;
                if (t >= home && !double.IsNaN(on))
                {
                    // (home, and rested: it goes for whoever asks)
                    went = Math.Max(Math.Max(on, home + S.KnRest) + S.KnMount, ObstacleClock.Now);
                    spot = -1;
                }
            }
            return KnightPose(m, t - went, spot);
        }

        // ------------------------------------------------------------------ the annotator: when they went in a record

        /// <summary>A record says where somebody was, not when a knight set off: whoever stands on one's top at home and is carried
        /// off along its way from there on has set it off (or somebody beside them had), and the time that fits their way best is
        /// when.</summary>
        internal void TellKnights(int section, List<KeyValuePair<double, Vector3>> stood)
        {
            foreach (var m in Movers)
            {
                if (m.Knight == null || m.Section != section) continue;
                m.Rode = new List<Leap>();
                m.Version++;
                var home = m.Knight.PadWorld(true);
                var turn = Quaternion.Inverse(m.BaseR);
                for (int i = 0; i < stood.Count; i++)
                {
                    if (!Atop(turn * (stood[i].Value - home))) continue;
                    if (m.Rode.Count > 0 && stood[i].Key < m.Rode[m.Rode.Count - 1].At + S.KnRide) continue;
                    if (Carried(m, stood, i, out var ride)) m.Rode.Add(ride);
                }
            }
        }

        bool Carried(Mover m, List<KeyValuePair<double, Vector3>> stood, int from, out Leap ride)
        {
            const double Look = S.KnFlag + S.KnLeap;
            ride = default;
            var turn = Quaternion.Inverse(m.BaseR);
            int most = 0;
            float least = float.MaxValue;
            for (int spot = -1; spot < S.Stray.Length; spot++)
                for (double at = stood[from].Key - S.KnFlag - .1; at < stood[from].Key + S.KnRest + S.KnMount + .1; at += .05)
                {
                    int on = 0, off = 0;
                    Vector3 sum = Vector3.zero;
                    float square = 0f;
                    for (int i = from; i < stood.Count && stood[i].Key < at + Look; i++)
                    {
                        if (stood[i].Key < at + S.KnFlag) continue;
                        var l = turn * (stood[i].Value - KnightPose(m, stood[i].Key - at, spot).position);
                        if (l.y > KS.KnTop + .5f || !Atop(l)) { off++; continue; }
                        on++;
                        sum += l;
                        square += l.sqrMagnitude;
                    }
                    if (on < 10 || off * 4 > on || on < most - 4) continue;
                    float spread = square / on - (sum / on).sqrMagnitude;
                    if (on <= most + 4 && spread >= least) continue;
                    most = Mathf.Max(most, on);
                    least = spread;
                    ride = new Leap { At = at, Spot = spot };
                }
            return most > 0;
        }
    }
}
