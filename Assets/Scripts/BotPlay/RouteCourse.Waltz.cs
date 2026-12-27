using System;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.BotPlay
{
    // The banquet hall's waltz on the prepared ways (R1152; WaltzCouple): every 6.7 s one of the seven queens stands still before the
    // dais for a moment, five seconds later before the rostrum. A person's piece on to her is about one couple - once in 47 s - and
    // holds one bot: twelve of them that arrived together stood there until the match was over, and four never got across (12-24).
    // On her shoulders there is room for five on the side that is before the dais when she stands there and before the rostrum when
    // she stands there. So the bots go by the dance's own measures (RoutePilot.Waltz.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Waltz
        {
            public const int Seats = 5;
            public const float Ring = 1.44f, Turn = 37f;  // m from her middle, between the collar and the edge; degrees from place to place
            public const float Shoulder = BanquetWaltz.Shoulder, Rim = BanquetWaltz.ShoulderR;
            public const float EdgeZ = B.DaisZ + .22f;    // the jump off the dais,
            public const float X0 = BanquetWaltz.BoardX, Wide = .95f;   // through the opening in its balustrade: its middle, as far as that either side
            public const float Flight = .66f;             // s of a jump to a floor as high
            public const float Far = 2.2f;                // m of one from a run
            public const float OffX = B.StageX1, OffS = 46.55f, OffN = 48.1f;   // the rostrum's edge, and between its two lamps
            const double Look = 14.0, Near = 1.2;         // s ahead; s from her stand

            // A jump on to one: which, which place there, when it starts and from where, when it comes down.
            public struct Step { public int Queen, Seat; public double At, Down; public float X; public bool Walk; }

            readonly WaltzCouple[] of;
            readonly Step[,] taken;
            public readonly RouteSeats Riders;

            Waltz(WaltzCouple[] of)
            {
                this.of = of;
                taken = new Step[of.Length, Seats];
                Riders = new RouteSeats(of.Length, Seats);
            }

            public static Waltz Find(PawnRushSection section)
            {
                var all = section.GetComponentsInChildren<WaltzCouple>(true);
                if (all.Length != BanquetWaltz.Couples || !Array.TrueForAll(all, c => c.isActiveAndEnabled)) return null;
                Array.Sort(all, (a, b) => a.Couple.CompareTo(b.Couple));
                return new Waltz(all);
            }

            // Eased (R1059): at each stop she stands for 2.6 s with a rail round her shoulders and a gate down over the gap.
            public bool Eased(double t) => of[0].Eased && t >= of[0].EasedFrom;

            // 1: her gate is down over the gap before the dais (stop 0) or before the rostrum (1).
            public float Gate(int k, int stop, double t)
            {
                if (!Eased(t)) return 0f;
                float down = (float)BanquetEasyRules.WaltzGate(t, of[0].EasedFrom, BanquetWaltz.Period, BanquetWaltz.AlightAt, out int at);
                return at == stop && BanquetWaltz.CoupleAt(of[0].Dance(t), stop) == k ? down : 0f;
            }

            // Her middle (section frame), and which way her outward side looks (degrees from +x to +z).
            public Vector3 Queen(int k, double t, out float way)
            {
                BanquetWaltz.Pose(k, of[k].Dance(t), out var middle, out float bearing);
                way = bearing * Mathf.Rad2Deg;
                return new Vector3(middle.x + BanquetWaltz.Pair * Mathf.Cos(bearing), 0f, middle.y + BanquetWaltz.Pair * Mathf.Sin(bearing));
            }

            static Vector3 Dir(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad));

            public static float Off(int seat) => (seat - (Seats - 1) / 2) * Turn;

            public Vector3 Seat(int k, int seat, double t)
            {
                var q = Queen(k, t, out float way);
                return q + Dir(way + Off(seat)) * Ring;
            }

            // Whose shoulders those feet are on (-1: nobody's); degrees from her outward side; m from her middle.
            public int On(Vector3 p, float feet, double t, out float turn, out float r)
            {
                turn = r = 0f;
                if (feet < Shoulder - .35f || feet > Shoulder + 1.3f) return -1;
                for (int k = 0; k < of.Length; k++)
                {
                    var l = p - Queen(k, t, out float way);
                    l.y = 0f;
                    r = l.magnitude;
                    if (r > Rim + .22f) continue;
                    turn = Mathf.DeltaAngle(way, Mathf.Atan2(l.z, l.x) * Mathf.Rad2Deg);
                    return k;
                }
                return -1;
            }

            // m/s of her shoulders under a place on them.
            public Vector3 Carried(int k, Vector3 p, double t)
            {
                Vector3 now = Queen(k, t, out float way), then = Queen(k, t + .05, out float later);
                var l = p - now;
                l.y = 0f;
                return (then + Quaternion.Euler(0f, Mathf.DeltaAngle(later, way), 0f) * l - (now + l)) / .05f;
            }

            // Seconds to the moment she stands before the rostrum (below 0: since then), the nearest one.
            public float Till(int k, double t)
            {
                double dance = of[k].Dance(t), at = BanquetWaltz.AlightAt - k * BanquetWaltz.Period, lap = BanquetWaltz.Lap;
                double u = (at - dance) % lap;
                if (u < -.5 * lap) u += lap; else if (u > .5 * lap) u -= lap;
                return (float)u;
            }

            public static bool AtDais(Vector3 p, float feet) =>
                p.x > X0 - 2.7f && p.x < 3.4f && p.z > B.DaisZ - .1f && p.z < B.TablesZ0 && Mathf.Abs(feet - B.DaisY) < .35f;

            public static bool AtRostrum(Vector3 p, float feet) =>
                p.x < B.StageX1 + .12f && p.x > B.RostrumX0 && p.z > B.RostrumZ0 && p.z < B.StageZ1 && Mathf.Abs(feet - B.RostrumY) < .35f;

            // Where one stands who goes to that place: side by side before the opening, those of a later queen behind.
            public static Vector3 Wait(int seat, int row) =>
                new Vector3(X0 - (seat - (Seats - 1) / 2) * .92f + (row > 0 ? .46f : 0f), 0f, B.DaisZ + 1.2f + 1.05f * row);

            // The jump that gets it on to one the soonest from there. False: none for a while.
            public bool Boards(Vector3 p, double now, RoutePilot who, in Step had, bool has, out Step best)
            {
                best = default;
                double least = double.MaxValue, period = BanquetWaltz.Period;
                if (Eased(now))
                {
                    double at = now + BanquetEasyRules.WaltzWait(now, of[0].EasedFrom, period, BanquetWaltz.AlightAt, 0);
                    for (int n = 0; n < 2; n++, at += 2.0 * period)
                    {
                        int k = BanquetWaltz.CoupleAt(of[0].Dance(at + .01), 0);
                        // (the middle ones last: they are in the way in)
                        for (int i = 0; i < Seats; i++)
                        {
                            int seat = i < 2 ? (i == 0 ? 0 : Seats - 1) : i < 4 ? (i == 2 ? 1 : Seats - 2) : 2;
                            if (!Riders.Open(k, seat, who, now)) continue;
                            best = new Step { Queen = k, Seat = seat, At = at, Down = at + .7, X = X0, Walk = true };
                            return true;
                        }
                    }
                    return false;
                }
                float walk = Mathf.Max(0f, new Vector2(p.x - Mathf.Clamp(p.x, X0 - Wide, X0 + Wide), p.z - EdgeZ).magnitude) / 2.9f;
                for (double t = now + Flight + walk + .2; t < now + Look; t += .07)
                {
                    double dance = of[0].Dance(t), off = dance - Math.Round(dance / period) * period;
                    if (Math.Abs(off) > Near) continue;
                    int k = BanquetWaltz.CoupleAt(dance, 0);
                    var q = Queen(k, t, out float way);
                    for (int i = 0; i < Seats; i++)
                    {
                        var to = q + Dir(way + Off(i)) * Ring;
                        if (to.z - q.z < .5f * Ring || !Riders.Open(k, i, who, now)) continue;
                        float x = Mathf.Clamp(to.x, X0 - Wide, X0 + Wide);
                        float d = new Vector2(to.x - x, EdgeZ - to.z).magnitude;
                        if (d > Far) continue;
                        double cost = t + .5 * Mathf.Max(0f, d - 1.5f) - (has && had.Queen == k && had.Seat == i ? .35 : 0.0);
                        if (cost >= least || Meets(k, i, t - Flight, x, who, now)) continue;
                        least = cost;
                        best = new Step { Queen = k, Seat = i, At = t - Flight, Down = t, X = x };
                    }
                    if (least < t - 1.6) break;
                }
                return least < double.MaxValue;
            }

            // Somebody else leaves the dais there at that moment.
            bool Meets(int k, int seat, double at, float x, RoutePilot who, double now)
            {
                for (int i = 0; i < Seats; i++)
                    if (i != seat && !Riders.Open(k, i, who, now) && Math.Abs(taken[k, i].At - at) < .3 && Mathf.Abs(taken[k, i].X - x) < .72f) return true;
                return false;
            }

            public void Take(in Step s, RoutePilot who, double now)
            {
                Riders.Take(s.Queen, s.Seat, who, now);
                taken[s.Queen, s.Seat] = s;
            }
        }

        public Waltz Dance { get; private set; }       // (null: this course has none)
    }
}
