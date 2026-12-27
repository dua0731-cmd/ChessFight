using System.Threading.Tasks;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // The stables' tack wall on the prepared ways (R1152; TackWall): fifteen harness straps are its only holds, the groom lifts one
    // after another away for four seconds, and whoever hangs in an empty one's place drops. A person's piece up it fits the one
    // moment of the 26 seconds it was climbed in; by the wall's own clock one of its two sides leads to the top nine moments of ten,
    // mostly in the five seconds a climb takes (RoutePilot.Straps.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Straps
        {
            public const int Hang = 0, Up = 1, East = 2, West = 3, Moves = 4;
            const float Dt = K.TackCycle / Turns, Climb = 1.2f, Side = .9f;       // (s a step; RagdollTuning's climbing speeds, m/s)
            const int Turns = 210;
            const float Margin = .12f;                    // s
            const float X0 = B.TackX0 + .5f * (B.TackX1 - B.TackX0) / K.TackCols, X1 = B.TackX1 - .5f * (B.TackX1 - B.TackX0) / K.TackCols, Pitch = (X1 - X0) / (K.TackCols - 1);
            const float Dx = Side * Dt, Dy = Climb * Dt;
            const int Nx = (int)((X1 - X0) / Dx) + 1, Ny = (int)((B.TowerY - B.RoofY - .05f) / Dy) + 1;
            public const ushort No = ushort.MaxValue;

            public readonly RouteLine Line = new RouteLine(2);
            static Task<ushort[]> reckoned;
            readonly ushort[] left;                       // steps to the top from [turn, height, x]; No: whoever hangs there drops

            Straps(ushort[] table) => left = table;

            // (once a game, beside it: a few hundredths of a second)
            public static bool Ready(out Straps straps)
            {
                straps = null;
                if (reckoned == null) reckoned = Task.Run(Reckon);
                if (!reckoned.IsCompleted || reckoned.IsFaulted) return false;
                straps = new Straps(reckoned.Result);
                return true;
            }

            static ushort[] Reckon()
            {
                // 0 it hangs, 1 it is away, 2 it is just being lifted
                var gone = new byte[K.TackCols, K.TackRows, Turns];
                for (int c = 0; c < K.TackCols; c++)
                    for (int r = 0; r < K.TackRows; r++)
                        for (int k = 0; k < Turns; k++)
                        {
                            bool before = K.Tack(c, r, k * Dt - Margin) == 2, after = K.Tack(c, r, k * Dt + Margin) == 2;
                            gone[c, r, k] = (byte)(!before && after ? 2 : before || after ? 1 : 0);
                        }
                var to = new ushort[Turns * Ny * Nx];
                for (int i = 0; i < to.Length; i++) to[i] = No;
                for (int round = 0; round < 4; round++)
                {
                    bool more = false;
                    for (int k = Turns - 1; k >= 0; k--)
                    {
                        int next = (k + 1) % Turns * Ny * Nx, here = k * Ny * Nx;
                        for (int y = 0; y < Ny; y++)
                            for (int x = 0; x < Nx; x++)
                            {
                                int s = y * Nx + x;
                                if (to[here + s] == 0 || Drops(gone, x * Dx, y * Dy, k)) continue;
                                int best = 0;
                                if (y < Ny - 1)
                                {
                                    best = Mathf.Min(to[next + s], to[next + s + Nx]);
                                    if (x > 0) best = Mathf.Min(best, to[next + s - 1]);
                                    if (x < Nx - 1) best = Mathf.Min(best, to[next + s + 1]);
                                    best++;
                                }
                                if (best >= to[here + s]) continue;
                                to[here + s] = (ushort)best;
                                more = true;
                            }
                    }
                    if (!more) break;
                }
                return to;
            }

            // Would the wall let go of a climber there (x from the first strap's middle, up from the roof)? TackWall's own rule: at a
            // lift whoever has a hand in the strap's place, while it is away whoever has a part there - and between two columns
            // there is a hold only while both hang. How far a climber reaches is measured (157 drops and 200 lifts, 12-24).
            static bool Drops(byte[,,] gone, float x, float up, int k)
            {
                for (int c = 0; c < K.TackCols; c++)
                {
                    float dx = Mathf.Abs(x - c * Pitch);
                    if (dx > 1.03f) continue;
                    for (int r = 0; r < K.TackRows; r++)
                    {
                        float dy = up - B.RowH * r;
                        byte g = gone[c, r, k];
                        if (g == 2 && dy > -1.18f && dy < 1f || g == 1 && dx < .88f && dy > -.92f && dy < .92f) return true;
                    }
                }
                int left = Mathf.Min((int)(x / Pitch), K.TackCols - 2);
                float along = x / Pitch - left;
                if (along > .35f && along < .65f)
                    for (int r = 0; r < K.TackRows; r++)
                        if (Mathf.Abs(up + .5f - B.RowH * (r + .5f)) < .6f && (gone[left, r, k] > 0 || gone[left + 1, r, k] > 0)) return true;
                return false;
            }

            static int Turn(double t)
            {
                double u = t % K.TackCycle;
                return (int)((u < 0.0 ? u + K.TackCycle : u) / Dt + .5) % Turns;
            }

            int At(int turn, float x, float up) =>
                left[(turn * Ny + Mathf.Clamp(Mathf.RoundToInt((up - B.RoofY) / Dy), 0, Ny - 1)) * Nx + Mathf.Clamp(Mathf.RoundToInt((x - X0) / Dx), 0, Nx - 1)];

            // s from a hold taken there at t to the top (infinite: it does not get there).
            public float Till(double t, float x, float up)
            {
                int n = At(Turn(t), x, up);
                return n == No ? float.PositiveInfinity : n * Dt;
            }

            // s from t on till a hold taken at the foot there gets it to the top within `quick` s.
            public float Soon(double t, float x, float quick)
            {
                float s = 0f;
                while (s < 9f && Till(t + s, x, B.RoofY) > quick) s += Dt;
                return s;
            }

            // How whoever hangs there goes on: `was` unless something else is better by more than a step.
            public int Next(double t, float x, float up, int was)
            {
                int turn = Turn(t + Dt), best = Hang, least = int.MaxValue;
                for (int m = 0; m < Moves; m++)
                {
                    int n = At(turn, x + (m == East ? Dx : m == West ? -Dx : 0f), up + (m == Up ? Dy : 0f)) * 4 - (m == Hang ? 0 : m == was ? 5 : m == Up ? 1 : 0);
                    if (n < least) { least = n; best = m; }
                }
                return least >= No * 4 - 8 ? Up : best;    // (it drops anyway: as far up as it gets)
            }
        }

        public Straps Tack { get; private set; }       // (null: this course has none, or it is not reckoned yet)
        public RouteLine[] Sweeps { get; private set; } // (who waits at each of the ridge's three ladders: RoutePilot.Ridge.cs)
        bool hasTack;

        void FindTack(PawnRushSection section)
        {
            hasTack = section.GetComponentInChildren<TackWall>(true) != null;
            if (!hasTack) return;
            Straps.Ready(out _);
            if (section.GetComponentInChildren<ForgeChimneys>(true) == null) return;
            Sweeps = new RouteLine[K.ChimneyZ.Length];
            for (int i = 0; i < Sweeps.Length; i++) Sweeps[i] = new RouteLine(1);
        }

        public Straps TackNow()
        {
            if (hasTack && Tack == null && Straps.Ready(out var s)) Tack = s;
            return Tack;
        }
    }
}
