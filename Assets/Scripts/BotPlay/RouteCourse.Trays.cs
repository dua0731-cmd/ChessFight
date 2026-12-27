using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.BotPlay
{
    // The banquet hall's four waiters on the prepared ways (R1152; BanquetWaiter): a tray comes past the counter every 3.3 s with a
    // stack of plates on it, and whoever is up on the stack by then steps off along the long table. A person's piece has one hold on
    // one tray at one moment: twelve bots went up one at a time and floored one another meanwhile, some 40 s a bot where people take
    // three (12-24). Round a stack there is room for three, none within reach of what another's hands do as they close on it. So the bots
    // go by the waiters themselves (RoutePilot.Trays.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Trays
        {
            public const int Seats = 3;                   // west, north and south of the stack; the waiter himself is east of it
            public const float Ring = B.StackR + .37f;    // m from the stack's middle: where one stands
            public const float EdgeX = B.CounterX1 - .3f; // where one leaves the counter
            const float From = B.CounterZ0 + .9f, To = B.CounterZ1 - .6f;   // along it
            const float RunZ = B.CounterZ0 + 3.2f, RowX = B.CounterX1 - .95f, RowWide = .95f;
            const double Far = 9.0;                       // s ahead that a tray is looked for
            readonly BanquetWaiter[] of;
            public readonly RouteSeats Riders;

            Trays(BanquetWaiter[] of)
            {
                this.of = of;
                Riders = new RouteSeats(of.Length, Seats);
            }

            public static Trays Find(PawnRushSection section)
            {
                var all = section.GetComponentsInChildren<BanquetWaiter>(true);
                return all.Length == B.Waiters && System.Array.TrueForAll(all, w => w.isActiveAndEnabled) ? new Trays(all) : null;
            }

            public int Count => of.Length;

            // Under the middle of the tray, on the floor (section frame; y: how far the tray is lifted).
            public Vector3 Foot(int k, double t) => new Vector3(B.TrayX, of[k].Lift(t), B.WaiterZ0 + (float)of[k].Along(t));

            // m/s along the lane (north).
            public float Speed(int k, double t)
            {
                float v = (Foot(k, t + .05).z - Foot(k, t - .05).z) / .1f;
                return v < -.5f ? B.WaiterSpeed : v;       // (back at the kitchen's door)
            }

            // From the stack's middle: the way to a place, and where one comes down on the tray who goes to it.
            public static Vector3 Way(int seat) => seat == 0 ? Vector3.left : seat == 1 ? Vector3.forward : Vector3.back;

            public static Vector3 Land(int seat) => seat == 0 ? Vector3.left * (Ring - .03f) : new Vector3(-.8f, 0f, seat == 1 ? .88f : -.88f);

            // Where one waits for a tray that comes as the `rank`-th from now, in the same order as the places on it.
            public static Vector3 Wait(int seat, int rank) => new Vector3(RowX - RowWide * rank, 0f, RunZ + Land(seat).z * 1.15f);

            // When that place of the tray is next to somebody who can be at the counter's edge beside it by then (infinite: not soon).
            public double Boards(int k, int seat, Vector3 p, double now)
            {
                float walk = Mathf.Max(0f, EdgeX - p.x) / 2.8f, at = Land(seat).z;
                for (double t = now + walk; t < now + Far; t += .15)
                {
                    float z = Foot(k, t).z + at;
                    if (z > From && z < To && Mathf.Abs(z - p.z) < 3.1f * (float)(t - now) + .3f) return t;
                }
                return double.PositiveInfinity;
            }

            // Still time to get on to it from there?
            public static bool Beside(float z) => z < To;

            // Which one's tray (or stack, `top`) those feet are on (-1: none), and where from its middle.
            public int On(Vector3 p, float feet, double t, out Vector3 l, out bool top)
            {
                for (int k = 0; k < of.Length; k++)
                {
                    var foot = Foot(k, t);
                    l = new Vector3(p.x - foot.x, 0f, p.z - foot.z);
                    float r = l.magnitude, h = feet - foot.y;
                    top = h > B.StackTop - .45f && h < B.StackTop + .7f && r < B.StackR + .2f;
                    if (top || r < B.TrayR + .2f && h > B.TrayY - .3f && h < B.StackTop + .7f) return k;
                }
                l = default;
                top = false;
                return -1;
            }

            public static bool AtCounter(Vector3 p, float feet) =>
                p.x > B.CounterX0 + .1f && p.x < B.CounterX1 + .15f && p.z > B.CounterZ0 - .15f && p.z < B.CounterZ1 + .15f && Mathf.Abs(feet - B.TrayY) < .45f;

            public static bool AtTable(Vector3 p, float feet) => p.x < B.TableX1 + .1f && p.z > B.TableZ0 - .1f && feet > B.TableY - .4f;
        }

        public Trays Waiters { get; private set; }     // (null: this course has none)
    }
}
