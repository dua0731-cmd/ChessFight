using System.Threading.Tasks;
using ChessFight.PawnRush;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // The king's cabinet's abacus on the prepared ways (R1152; AbacusRod): eight rods over an abyss, three beads on each, and the
    // beads are the floor - pushed a stop on together every 1.4 seconds, each rod two stops behind the one before. A person's
    // pieces over it fit their one moment of the 8.4 seconds and their one bead (82 falls of twelve bots in one match, 12-24).
    // From every place on a bead, at every moment: how many hops and waits it is to the far side (RoutePilot.Abacus.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Beads
        {
            public const float Dt = .1f, Du = .1f;        // s; m
            public const int Air = 7, Down = 1;           // steps of a hop from rod to rod, and on its feet again
            public const float Far = 1f;                  // m a hop goes to the side at most
            const int Half = 5, Places = 2 * Half + 1;    // places on a bead, from its middle
            const float Aside = 1.5f, Steady = 1.2f;      // steps a metre to the side is worth; m/s a bead may go as one leaves it or comes down
            static readonly int Turns = Mathf.RoundToInt(H.BeadStops.Length * H.BeadStep / Dt);
            public const float None = 1e6f;

            // Who is on which bead, or on his way there.
            public readonly RouteSeats Seats = new RouteSeats(H.Rods * H.BeadsPerRod, 1);
            readonly float[,,,] left;                     // steps to the far side from [rod, turn, bead, place]

            static Task<float[,,,]> reckoned;

            Beads(float[,,,] table) => left = table;

            // (once a game, beside it)
            public static bool Ready(out Beads beads)
            {
                beads = null;
                if (reckoned == null) reckoned = Task.Run(Reckon);
                if (!reckoned.IsCompleted || reckoned.IsFaulted) return false;
                beads = new Beads(reckoned.Result);
                return true;
            }

            public static float X(int rod, int bead, double t) => H.BeadX(bead) + H.BeadShift(rod, t);

            static bool Still(int rod, double t) => Mathf.Abs(H.BeadShift(rod, t + .05) - H.BeadShift(rod, t - .05)) < Steady * .1f;

            static int Turn(double t)
            {
                int n = (int)System.Math.Round(t / Dt % Turns);
                return ((n % Turns) + Turns) % Turns;
            }

            static float[,,,] Reckon()
            {
                var v = new float[H.Rods, Turns, H.BeadsPerRod, Places];
                for (int k = H.Rods - 1; k >= 0; k--)
                {
                    for (int n = 0; n < Turns; n++)
                        for (int j = 0; j < H.BeadsPerRod; j++)
                            for (int u = 0; u < Places; u++) v[k, n, j, u] = Hop(v, k, X(k, j, n * Dt) + (u - Half) * Du, n, 0f, null, out _, out _);
                    for (int round = 0; round < 3; round++)
                        for (int n = Turns - 1; n >= 0; n--)
                            for (int j = 0; j < H.BeadsPerRod; j++)
                                for (int u = 0; u < Places; u++) v[k, n, j, u] = Mathf.Min(v[k, n, j, u], Stay(v, k, j, u, n, out _));
                }
                return v;
            }

            // The best hop off rod k (-1: the belt's landing) at turn n from x: on which bead of the next, where on it.
            static float Hop(float[,,,] v, int k, float x, int n, float further, bool[] taken, out int bead, out int place)
            {
                bead = place = -1;
                if (k >= 0 && !Still(k, n * Dt)) return None;
                if (k == H.Rods - 1) return Air;
                double land = (n + Air) * Dt;
                if (!Still(k + 1, land)) return None;
                float least = None;
                int then = (n + Air + Down) % Turns;
                for (int j = 0; j < H.BeadsPerRod; j++)
                {
                    if (taken != null && taken[j]) continue;
                    float at = X(k + 1, j, land);
                    for (int u = 1; u < Places - 1; u++)
                    {
                        float d = Mathf.Abs(at + (u - Half) * Du - x);
                        if (d > Far + further) continue;
                        float s = Air + Down + d * Aside + v[k + 1, then, j, u];
                        if (s < least) { least = s; bead = j; place = u; }
                    }
                }
                return least;
            }

            static float Stay(float[,,,] v, int k, int j, int u, int n, out int to)
            {
                float least = None;
                to = u;
                for (int d = -2; d <= 2; d++)
                {
                    if (u + d < 0 || u + d >= Places) continue;
                    float s = 1f + .05f * Mathf.Abs(d) + v[k, (n + 1) % Turns, j, u + d];
                    if (s < least) { least = s; to = u + d; }
                }
                return least;
            }

            // Off rod k (-1: the landing) now from x: how many steps to the far side that way, the bead and where on it (m from its middle).
            public float Go(int k, float x, double t, bool[] taken, float further, out int bead, out float place)
            {
                float s = Hop(left, k, x, Turn(t), further, taken, out bead, out int u);
                place = (u - Half) * Du;
                return s;
            }

            // On bead j of rod k, so far from its middle: the steps to the far side when it does not go now, and where to be next.
            public float Wait(int k, int j, float off, double t, out float place)
            {
                float s = Stay(left, k, j, Mathf.Clamp(Mathf.RoundToInt(off / Du) + Half, 0, Places - 1), Turn(t), out int u);
                place = (u - Half) * Du;
                return s;
            }
        }

        bool hasBeads;
        public Beads Counting { get; private set; }    // (null: this course has no such abacus, or it is not reckoned yet)

        void FindBeads(PawnRushSection section)
        {
            var rods = section.GetComponentsInChildren<AbacusRod>(true);
            if (rods.Length != H.Rods) return;
            foreach (var r in rods)
            {
                r.PoseAt(0.0, out var from, out _);
                for (int i = 1; i < 9; i++)
                {
                    r.PoseAt(i * 1.1, out var at, out _);
                    if (Mathf.Abs((at - from).magnitude - Mathf.Abs(H.BeadShift(r.Rod, i * 1.1) - H.BeadShift(r.Rod, 0.0))) > .05f) return;
                }
            }
            hasBeads = true;
            Beads.Ready(out _);
        }

        public Beads BeadsNow()
        {
            if (hasBeads && Counting == null && Beads.Ready(out var b)) Counting = b;
            return Counting;
        }
    }
}
