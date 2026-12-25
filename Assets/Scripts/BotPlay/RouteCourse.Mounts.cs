using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // The stables' three training knights on the prepared ways (R1152; TrainingKnight): each waits on its pad till somebody stands
    // on its top, leaps over the ditch with whoever is on it, stands there three seconds and leaps home. Whoever gets on at the
    // wrong moment of a person's piece misses it, so the bots go by the knights themselves (RoutePilot.Mounts.cs).
    // One of the three goes astray, and which one nobody is told (never TrainingKnight.Wild, nor a ride's Spot before the leap
    // shows it): what the bots know of it is what the rides so far have shown everybody.
    public sealed partial class RouteCourse
    {
        public sealed class Mounts
        {
            public const int Count = 3, Seats = 6;
            public const double Shown = .4;               // s into a leap at which anybody sees where it goes
            public readonly RouteSeats Riders = new RouteSeats(Count, Seats);
            readonly TrainingKnight[] of = new TrainingKnight[Count];
            readonly bool[] tame = new bool[Count];       // has gone over the ditch since the stray was drawn last
            int astray = -1;
            double drawn = double.NegativeInfinity, looked = -1.0;

            Mounts() { }

            public static Mounts Find(PawnRushSection section)
            {
                var m = new Mounts();
                int n = 0;
                foreach (var k in section.GetComponentsInChildren<TrainingKnight>(true))
                {
                    if (!k.isActiveAndEnabled || k.Index < 0 || k.Index >= Count || m.of[k.Index] != null) return null;
                    m.of[k.Index] = k;
                    n++;
                }
                return n == Count ? m : null;
            }

            // s since it set off (long ago: it stands at home).
            public double Under(int k) => Time.timeAsDouble - of[k].RideAt;

            // Where its foot is, and what it does: 0 at home, 1 its flag goes up there, 2 it leaps, 3 it stands over there, 4 the
            // flag, 5 it leaps home. left: s to the end of that.
            public int Phase(int k, out Vector3 foot, out float left) => K.Ride(k, Under(k), of[k].Spot, out foot, out left);

            // s till it leaps with whoever is on it now (infinite: nobody is, or it is not at home).
            public double Leaves(int k)
            {
                double u = Under(k);
                if (u >= 0.0 && u < K.KnFlag) return K.KnFlag - u;
                if (u >= 0.0 && u < K.KnRide + K.KnRest) return double.PositiveInfinity;
                double since = WayDangers.Read<double>(of[k], "mountedSince");
                return since < 0.0 ? double.PositiveInfinity : since + K.KnMount - Time.timeAsDouble + K.KnFlag;
            }

            // It is seen to leap elsewhere than over the ditch.
            public bool Strays(int k)
            {
                double u = Under(k);
                return u > K.KnFlag + Shown && u < K.KnRide && of[k].Spot >= 0;
            }

            // What the rides have shown so far: once a step.
            public void Look()
            {
                if (looked == Time.fixedTimeAsDouble) return;
                looked = Time.fixedTimeAsDouble;
                for (int k = 0; k < Count; k++)
                {
                    double u = Under(k);
                    bool away = u >= 0.0 && u < K.KnRide;
                    if (astray == k && !away)
                    {
                        // (home again: the next one that strays may be any of them)
                        astray = -1;
                        drawn = of[k].RideAt + K.KnRide;
                        for (int i = 0; i < Count; i++) tame[i] = false;
                    }
                    if (!away || u < K.KnFlag + Shown) continue;
                    if (of[k].Spot >= 0) astray = k;
                    else if (of[k].RideAt >= drawn) tame[k] = true;
                }
            }

            // How likely it goes astray, by what everybody has seen.
            public float Wild(int k)
            {
                if (astray >= 0) return k == astray ? 1f : 0f;
                if (tame[k]) return 0f;
                int open = 0;
                foreach (bool t in tame) if (!t) open++;
                return 1f / open;
            }

            // Places round its neck: sixty degrees each, the first one north of it.
            public static Vector3 Way(int seat) => new Vector3(Mathf.Sin(seat * Mathf.PI / 3f), 0f, Mathf.Cos(seat * Mathf.PI / 3f));

            // The free place nearest to `from` (seen from its foot), one's own while one asks; -1: they are all taken.
            public int Seat(int k, RoutePilot p, Vector3 from, double now)
            {
                int best = Riders.Of(k, p, now);
                float least = float.MaxValue;
                if (best < 0)
                    for (int i = 0; i < Seats; i++)
                    {
                        float off = Vector3.Angle(Way(i), from);
                        if (off < least && Riders.Open(k, i, p, now)) { least = off; best = i; }
                    }
                if (best >= 0) Riders.Take(k, best, p, now);
                return best;
            }

            // The one those feet stand on, its step or its top (-1: none).
            public int On(Vector3 p, float feet)
            {
                for (int k = 0; k < Count; k++)
                {
                    Phase(k, out var foot, out _);
                    float h = feet - foot.y;
                    if (h > .3f && h < 1.7f && new Vector2(p.x - foot.x, p.z - foot.z).magnitude < B.KnStepD * .5f + .2f) return k;
                }
                return -1;
            }
        }

        public Mounts Chargers { get; private set; }   // (null: this course has none)
    }
}
