using System;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.BotPlay
{
    // The banquet hall's two silver dishes on the prepared ways (R1152; ClocheLift): at the long table's end, one of them shuts its
    // lid and goes up to the dais every six seconds, with room for half a match in it. A person's piece gets in at one moment of the
    // cycle and at one place, so the bots stood before them for up to 45 s, on the cloth that is pulled from under them every ten,
    // where people take three to nine (12-25). So they go by the dishes' own clock (RoutePilot.Dishes.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Dishes
        {
            public const int Seats = 6;
            public const float Under = 1.25f;             // m that a lid is up for somebody to go under it
            public const float Rim = B.ClocheR - .5f;     // m from the middle: inside when it comes down
            public const float From = 48.25f, WaitZ = B.ClothZ1 + .85f;   // past the last plate; off the cloth and clear of the dishes
            readonly ClocheLift[] of;
            readonly double[] phase;
            public readonly RouteSeats Riders;

            Dishes(ClocheLift[] of)
            {
                this.of = of;
                phase = Array.ConvertAll(of, l => (double)WayDangers.PhaseOf(l));
                Riders = new RouteSeats(of.Length, Seats);
            }

            public static Dishes Find(PawnRushSection section)
            {
                var of = new ClocheLift[B.ClocheX.Length];
                foreach (var l in section.GetComponentsInChildren<ClocheLift>(true))
                    if (l.Which == ClocheLift.Part.Platter && l.isActiveAndEnabled)
                        of[l.transform.position.x - section.transform.position.x < (B.ClocheX[0] + B.ClocheX[1]) * .5f ? 0 : 1] = l;
                return Array.TrueForAll(of, l => l != null) ? new Dishes(of) : null;
            }

            public int Count => of.Length;
            public static Vector3 Middle(int k) => new Vector3(B.ClocheX[k], 0f, B.ClocheZ);

            // The first in stand furthest in, so that nobody has to go round them; nobody within reach of another.
            public static Vector3 Seat(int k, int i)
            {
                float turn = (i == 0 ? 0f : i == 1 ? 60f : i == 2 ? -60f : i == 3 ? 120f : i == 4 ? -120f : 180f) * Mathf.Deg2Rad;
                return Middle(k) + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * 1.2f;
            }

            // Before them while they are away: side by side, off the cloth.
            public static Vector3 Wait(int k, int i) => new Vector3(B.ClocheX[k] + (i - (Seats - 1) * .5f) * .62f, 0f, WaitZ);

            // How far up a dish is, and its lid over it.
            public float Up(int k, double t, out float lid)
            {
                of[k].Heights(t + phase[k], out float platter, out lid);
                return platter;
            }

            public bool Boards(int k, double t) => Up(k, t, out float lid) < .06f && lid > Under;
            public bool Lands(int k, double t) => Up(k, t, out float lid) > B.ClocheRise - .06f && lid > Under;

            // When somebody who is that many seconds from his place in it can be there, and when it leaves then (infinite: not soon).
            public double Leaves(int k, float takes, double now)
            {
                double period = of[k].Period;
                for (double t = now + takes; t < now + takes + period; t += .1)
                {
                    if (!Boards(k, t) || !Boards(k, Math.Max(now, t - .35))) continue;
                    return t + (of[k].ShutAtTable - of[k].CycleAt(t + phase[k]) + period) % period;
                }
                return double.PositiveInfinity;
            }

            // The dish those feet are on (-1: none).
            public int On(Vector3 p, float feet, double t)
            {
                for (int k = 0; k < of.Length; k++)
                    if (Flat(p - Middle(k)).magnitude < B.ClocheR + .1f && Mathf.Abs(feet - B.PlatterTop - Up(k, t, out _)) < .3f && feet > B.PlatterTop - .07f) return k;
                return -1;
            }

            public static bool Before(Vector3 p, float feet) => p.x > B.TableX0 + .05f && p.x < B.TableX1 - .05f && p.z > From && p.z < B.DaisZ && Mathf.Abs(feet - B.TableY) < .3f;

            static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        }

        public Dishes Domes { get; private set; }     // (null: this course has none)
    }
}
