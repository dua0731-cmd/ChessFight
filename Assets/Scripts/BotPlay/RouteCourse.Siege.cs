using System;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;
using L = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // The rampart's six siege ladders on the prepared ways (R1152; SiegeLadder): each leans against the wall for nine of its twelve
    // seconds, and up it takes four. The people went up three of them, one at a time; twelve bots stood in line at the two nearest
    // ones and were shaken off or lain on by them meanwhile, while the other ladders stood empty (12-25). So a bot goes to the ladder
    // it is up the soonest by, with those on it before it counted in, and no nearer to its foot before then than it falls
    // (RoutePilot.Siege.cs).
    public sealed partial class RouteCourse
    {
        public sealed class SiegeLadders
        {
            public const int Ranks = 3;                   // that go up one between two pushes
            const float Apart = 1.9f, Climb = 4.3f;       // s from one to the next; s up it
            const float Stands = L.Wind + L.Tip + L.Lie + L.Raise, Topples = L.PushCycle + L.Wind + .25f;   // s into its cycle: it leans on the wall again; it goes over
            public const float Clear = 1.45f;             // m to the side of it: clear of it as it comes down
            const float Off = .42f;                       // m from its foot to the hips that take hold of it

            readonly SiegeLadder[] of;
            readonly float[] phase;
            readonly double[,] when;
            public readonly Face[] Faces;
            public readonly RouteSeats Riders;

            SiegeLadders(SiegeLadder[] of, Vector3 origin, float stand)
            {
                this.of = of;
                phase = Array.ConvertAll(of, WayDangers.PhaseOf);
                when = new double[of.Length, Ranks];
                Riders = new RouteSeats(of.Length, Ranks);
                Faces = Array.ConvertAll(of, l => new Face
                {
                    Hold = origin + new Vector3(L.Ladders[l.Index], B.Mound + 1.05f, B.LadderFootZ - Off + .22f), Into = Vector3.forward, Along = Vector3.right,
                    Foot = origin.y + B.Mound + stand, Top = origin.y + B.W1 + B.SillH + stand, Breath = .75f, Lanes = new[] { 0f }
                });
            }

            public static SiegeLadders Find(PawnRushSection section, Vector3 origin, float stand)
            {
                var all = section.GetComponentsInChildren<SiegeLadder>(true);
                if (all.Length != L.Ladders.Length || !Array.TrueForAll(all, l => l.isActiveAndEnabled)) return null;
                Array.Sort(all, (a, b) => a.Index.CompareTo(b.Index));
                return new SiegeLadders(all, origin, stand);
            }

            // On the mound before them, or on its ramp.
            public static bool Before(Vector3 p, float feet) =>
                p.x > B.MoundX0 && p.x < B.MoundX1 && p.z > B.Face1 - B.MoundDepth - 2.5f && p.z < B.Face1 && feet > .6f && feet < B.Mound + .5f;

            // When it next leans on the wall from t on (or since when), and till when.
            void Leans(int i, double t, out double from, out double till)
            {
                double u = L.Mod(t + phase[i] - L.PushAt[i], L.PushCycle);
                if (u < L.Wind + .25) u += L.PushCycle;
                from = t - u + Stands;
                till = t - u + Topples;
            }

            // It is on its way over, or about to be, at some time from..to (s from now).
            public bool Falls(int i, double t, float from, float to)
            {
                for (float s = from; s <= to; s += .2f)
                {
                    double u = L.Mod(t + s + phase[i] - L.PushAt[i], L.PushCycle);
                    if (u > L.Wind + .2 && u < Stands - .35) return true;
                }
                return false;
            }

            // Where one stands who waits for its moment: beside it, to the side it comes from, the later ones further back.
            public static Vector3 Wait(int i, int rank, float side) =>
                new Vector3(L.Ladders[i] + (rank == 1 ? -side : side) * Clear, 0f, B.LadderFootZ - Off - (rank == 2 ? 2.1f : .75f));

            // The ladder it is up the soonest by: which, as the how-manieth, and when it takes hold of it.
            public bool Best(Vector3 p, double now, RoutePilot who, int had, out int ladder, out int rank, out double at)
            {
                ladder = rank = -1;
                at = 0;
                double least = double.MaxValue;
                for (int i = 0; i < of.Length; i++)
                {
                    int free = -1;
                    for (int r = 0; r < Ranks && free < 0; r++) if (Riders.Open(i, r, who, now)) free = r;
                    if (free < 0) continue;
                    double walk = new Vector2(L.Ladders[i] - p.x, B.LadderFootZ - Off - p.z).magnitude / 2.7;
                    double t = now + walk;
                    for (int n = 0; n < 3; n++)
                    {
                        Leans(i, t, out double from, out double till);
                        double s = Math.Max(t, from);
                        for (bool moved = true; moved;)
                        {
                            moved = false;
                            for (int r = 0; r < Ranks; r++)
                                if (!Riders.Open(i, r, who, now) && Math.Abs(when[i, r] - s) < Apart - .01) { s = when[i, r] + Apart; moved = true; }
                        }
                        if (s + Climb > till) { t = till + 1.0; continue; }
                        double cost = s + .15 * walk - (i == had ? 2.5 : 0.0);
                        if (cost < least) { least = cost; ladder = i; rank = free; at = s; }
                        break;
                    }
                }
                return ladder >= 0;
            }

            public void Take(int ladder, int rank, double at, RoutePilot who, double now)
            {
                Riders.Take(ladder, rank, who, now);
                when[ladder, rank] = at;
            }
        }

        public SiegeLadders Storm { get; private set; }       // (null: this course has none)
    }
}
