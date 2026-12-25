using System;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The sorting yard's storage rows on the prepared ways (R1152; StackRow): a wall of cargo stacks with one gap in each half that
    // moves on by a slot every 2.4 s. The people run along the row to wherever the gap is about to be, up to 12 m off, and throw
    // themselves through (15 of 16 crossings). Their pieces go through it at eleven fixed places, each open for two seconds in
    // forty: twelve bots stood there till their own piece's place came by, and the middle one was through the course after 116 s,
    // not 78 (12-24). So they go by the row's own clock (RoutePilot.Rows.cs), and jump the wave of the royal chest that is set down
    // behind the second one.
    public sealed partial class RouteCourse
    {
        public sealed class Rows
        {
            public const int Places = 4;                  // in a gap while it is open: two abreast, two behind them
            public const float Front = 1.32f, Past = 1.5f;   // m before the row's middle and behind it: out of a stack's reach
            public const float Lane = .42f;               // m from the gap's middle: two abreast
            const float Clear = .5f;                      // m from a stack's side to the middle of a body that it does not touch
            const float Walks = 3.3f;                     // m/s along the row
            const double Takes = .75;                     // s from the front to past it, at a run
            const float LaneSooner = .1f;                 // s: the lane the gap moves on to is free that much sooner, and shut
            const float Side = 22.5f;

            readonly StackRow[] of;
            readonly Vector3[] at;                        // their middles (section frame)
            readonly float[] deep;                        // m before the middle from which it goes by the row
            readonly double[] opens, shuts;               // s from the start of a trip: its gap can be gone into, and no longer
            readonly int trips;
            readonly RouteSeats seats;
            readonly CargoSlam slam;
            readonly double slamPhase;
            readonly Vector3 origin;

            Rows(StackRow[] of, CargoSlam slam, Vector3 origin)
            {
                this.of = of;
                this.slam = slam;
                this.origin = origin;
                Array.Sort(of, (a, b) => a.transform.position.z.CompareTo(b.transform.position.z));
                at = Array.ConvertAll(of, r => r.transform.position - origin);
                deep = Array.ConvertAll(of, _ => 4.4f);
                // (the second one from the loft's edge on, where they jump down)
                deep[deep.Length - 1] = 5.35f;
                trips = 2 * (of[0].SlotsPerHalf - 1);
                seats = new RouteSeats(of.Length * 2 * trips, Places);
                opens = new double[of.Length];
                shuts = new double[of.Length];
                for (int r = 0; r < of.Length; r++)
                {
                    const long trip = 3;
                    for (opens[r] = 0.0; opens[r] > -of[r].Trip && Free(r, trip, opens[r] - .02); opens[r] -= .02) { }
                    for (shuts[r] = 0.0; shuts[r] < 2 * of[r].Trip && Free(r, trip, shuts[r] + .02); shuts[r] += .02) { }
                }
                if (slam != null) slamPhase = WayDangers.PhaseOf(slam.Chest != null ? slam.Chest : slam.GetComponentInChildren<SlamChest>(true));
            }

            public static Rows Find(PawnRushSection section)
            {
                var all = section.GetComponentsInChildren<StackRow>(true);
                if (all.Length == 0 || !Array.TrueForAll(all, r => r.isActiveAndEnabled)) return null;
                var slam = section.GetComponentInChildren<CargoSlam>(true);
                return new Rows(all, slam != null && slam.isActiveAndEnabled && slam.GetComponentInChildren<SlamChest>(true) != null ? slam : null, section.transform.position);
            }

            // Nothing in the middle of the trip's gap, `into` s after its start.
            bool Free(int r, long trip, double into)
            {
                var row = of[r];
                float x = row.SlotX(1, row.GapAt(trip)), reach = row.StackSize.x * .5f + Clear;
                double t = Start(r, trip) + into;
                for (int j = 0; j < row.SlotsPerHalf - 1; j++) if (Mathf.Abs(row.StackLocal(1, j, t, out _).x - x) < reach) return false;
                return true;
            }

            double Start(int r, long trip) => trip * (double)of[r].Trip - of[r].Phase;

            int Thing(int r, int half, long trip) => (r * 2 + half) * trips + (int)((trip % trips + trips) % trips);

            public float Z(int r) => at[r].z;

            public float Depth(int r) => deep[r];

            // Which row those feet are on the floor before, or in (-1: none).
            public int Before(Vector3 p, float feet, float high)
            {
                if (feet < at[0].y - .4f || feet > at[0].y + high || Mathf.Abs(p.x) > Side) return -1;
                for (int r = 0; r < of.Length; r++) if (p.z > at[r].z - deep[r] && p.z < at[r].z + Past) return r;
                return -1;
            }

            // The next gap somebody at p can still be through: which one (`thing`), his place in it, its line and its time. What he
            // had before, unless another is a good deal sooner.
            public bool Next(int r, Vector3 p, double t, RoutePilot who, int had, out int thing, out int place, out float x, out double from, out double till)
            {
                thing = -1;
                place = 0;
                x = 0f;
                from = till = 0.0;
                var row = of[r];
                double least = double.MaxValue;
                row.TripAt(t, out long first, out _);
                for (long k = first; k <= first + trips; k++)
                {
                    double start = Start(r, k);
                    if (start + opens[r] - t > least) break;
                    int gap = row.GapAt(k), on = row.GapAt(k + 1) > gap ? 1 : -1;
                    for (int h = 0; h < 2; h++)
                    {
                        int one = Thing(r, h, k), own = seats.Of(one, who, t);
                        for (int i = 0; i < Places; i++)
                        {
                            if (own >= 0 ? i != own : !seats.Open(one, i, who, t)) continue;
                            // (the one the gap moves on to first: that side is free sooner)
                            int side = i % 2 == 0 ? 1 : -1;
                            float line = at[r].x + row.SlotX(h, gap) + Lane * side * on * (h == 0 ? -1f : 1f), dx = line - p.x, dz = Mathf.Max(0f, at[r].z - Front - p.z);
                            double a = start + opens[r] - side * LaneSooner + i / 2 * .3, b = start + shuts[r] - side * LaneSooner;
                            double there = Math.Max(a, t + Mathf.Sqrt(dx * dx + dz * dz) / Walks);
                            if (there > b - Takes) continue;
                            double cost = there - t - (one == had ? .6 : 0.0);
                            if (cost < least) { least = cost; thing = one; place = i; x = line; from = a; till = b; }
                            break;
                        }
                    }
                }
                return thing >= 0;
            }

            public void Take(int thing, int place, RoutePilot who, double t) => seats.Take(thing, place, who, t);

            public void Leave(RoutePilot who) => seats.Leave(who);

            // The gap that is round a place of the row now, by its middle.
            public float Middle(int r, float x, double t)
            {
                var row = of[r];
                row.TripAt(t, out long k, out float into);
                float best = x, least = float.MaxValue;
                for (long n = k; n <= k + 1; n++)
                {
                    if (n > k && into < row.OpenSeconds) break;
                    for (int h = 0; h < 2; h++)
                    {
                        float m = at[r].x + row.SlotX(h, row.GapAt(n));
                        if (Mathf.Abs(m - x) < least) { least = Mathf.Abs(m - x); best = m; }
                    }
                }
                return best;
            }

            // Seconds till the wave of the chest that is set down behind the second row runs through that place (1: not within one).
            public float Wave(Vector3 p, double t)
            {
                if (slam == null) return 1f;
                double period = Math.Max(.5, slam.Period), trip = Math.Floor((t + slamPhase - slam.LandsAt - slam.WaveSeconds) / period);
                float edge = Mathf.Max(slam.ChestSize.x, slam.ChestSize.z) * .5f;
                for (double n = trip; n <= trip + 1; n++)
                {
                    double land = n * period + slam.LandsAt - slamPhase;
                    if (land > t + 1.0) break;
                    var from = slam.transform.TransformPoint(new Vector3(slam.PlaceAt(slam.PlaceOf(n)), 0f, 0f)) - origin;
                    float d = Mathf.Sqrt((p.x - from.x) * (p.x - from.x) + (p.z - from.z) * (p.z - from.z));
                    if (d > slam.ShockRadius + .35f) continue;
                    double comes = land + slam.WaveSeconds * Mathf.Clamp01((d - edge) / Mathf.Max(.1f, slam.ShockRadius - edge)) - t;
                    if (comes > -.03 && comes < 1.0) return (float)comes;
                }
                return 1f;
            }
        }

        public Rows Stacks { get; private set; }       // (null: this course has none)
    }
}
