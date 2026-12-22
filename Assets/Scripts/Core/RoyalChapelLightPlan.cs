using System;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.Network
{
    // The bridge of light, for whoever reads the window perfectly (R1131 v3, 12-23): for a shutter pattern and a way of
    // turning, from every place on the bridge at every moment of the wheel, how long it still takes to the east gallery at a
    // given speed without a jump, and where to step next. The checks use it: the Core tests that every pattern can be crossed
    // whenever one starts, the bot test for its bots' way over (a hand-written follower of the light fell every time).
    // Worked out backwards over the wheel's turn (the light repeats every WheelTurn) on a grid of Cell metres and Step
    // seconds (two cells a step is a run, three a sprint); a place counts only if everything within a cell of it holds too, so
    // the way keeps off the panes' edges - and holds `late` seconds longer than the plan needs it, for a pawn that takes its
    // time to get going.
    public sealed class RoyalChapelLightPlan
    {
        public const int Slices = 152;
        public const double Cell = .25, Step = RC.WheelTurn / Slices;
        const double From = -2, To = RC.LightLong + 1;
        const int Along = (int)((To - From) / Cell), Across = (int)(2 * RC.LightHalf / Cell);
        const float Never = 1e6f;

        readonly float[] left;          // [slice, cell]: seconds to the far gallery, Never where one falls or cannot make it
        readonly int[] stepI, stepJ;    // where a step can go

        public RoyalChapelLightPlan(int pattern, int way, double speed = RC.RunSpeed, double late = 0)
        {
            int cells = Along * Across, reach = (int)Math.Floor(speed * Step / Cell + 1e-6);
            left = new float[Slices * cells];
            var di = new System.Collections.Generic.List<int>();
            var dj = new System.Collections.Generic.List<int>();
            for (int i = -reach; i <= reach; i++)
                for (int j = -reach; j <= reach; j++)
                    if ((i * i + j * j) * Cell * Cell <= speed * Step * speed * Step + 1e-6)
                    {
                        di.Add(i);
                        dj.Add(j);
                    }
            stepI = di.ToArray();
            stepJ = dj.ToArray();

            var holds = new bool[Slices][];
            for (int k = 0; k < Slices; k++) holds[k] = Safe(k * Step, pattern, way, late);
            for (int n = 0; n < left.Length; n++) left[n] = Never;
            // Round and round backwards until nothing gets quicker any more.
            for (int pass = 0; pass < 6; pass++)
            {
                bool better = false;
                for (int k = Slices - 1; k >= 0; k--)
                {
                    int here = k * cells, next = (k + 1) % Slices * cells;
                    var ok = holds[k];
                    for (int i = 0; i < Along; i++)
                        for (int j = 0; j < Across; j++)
                        {
                            int c = i * Across + j;
                            if (!ok[c]) continue;
                            float best = Never;
                            if (Over(i)) best = 0;
                            else
                                for (int n = 0; n < stepI.Length; n++)
                                {
                                    int a = i + stepI[n], b = j + stepJ[n];
                                    if (a < 0 || a >= Along || b < 0 || b >= Across) continue;
                                    float v = left[next + a * Across + b] + (float)Step;
                                    if (v < best) best = v;
                                }
                            if (best >= left[here + c] - 1e-4f) continue;
                            left[here + c] = best;
                            better = true;
                        }
                }
                if (!better) break;
            }
        }

        static double S(int i) => From + (i + .5) * Cell;
        static double D(int j) => (j + .5) * Cell - RC.LightHalf;
        static bool Over(int i) => S(i) >= RC.LightLong + .1;

        // The galleries' floor: the west one's straight edge (it cuts the bridge's start aslant) and its corner before the
        // start line, the east one from the end line on.
        public static bool Gallery(double s, double d) => s <= 0 || s + d <= 0 || s >= RC.LightLong;

        bool[] Safe(double w, int pattern, int way, double late)
        {
            var pane = new bool[RC.PaneCount];
            for (int p = 0; p < pane.Length; p++) pane[p] = RC.PaneHoldsAt(w, pattern, way, p) && (late <= 0 || RC.PaneHoldsAt(w + late, pattern, way, p));
            var raw = new bool[Along * Across];
            for (int i = 0; i < Along; i++)
                for (int j = 0; j < Across; j++)
                {
                    double s = S(i), d = D(j);
                    int p = RC.PaneAt(s, d);
                    raw[i * Across + j] = Gallery(s, d) || p >= 0 && pane[p];
                }
            var safe = new bool[raw.Length];
            for (int i = 0; i < Along; i++)
                for (int j = 0; j < Across; j++)
                {
                    bool ok = raw[i * Across + j];
                    for (int a = Math.Max(0, i - 1); ok && a <= Math.Min(Along - 1, i + 1); a++)
                        for (int b = Math.Max(0, j - 1); ok && b <= Math.Min(Across - 1, j + 1); b++)
                            ok = raw[a * Across + b];
                    safe[i * Across + j] = ok;
                }
            return safe;
        }

        static int Clamp(int v, int n) => v < 0 ? 0 : v >= n ? n - 1 : v;

        int Slice(double w) => (int)Math.Floor(RC.Wrap(w, RC.WheelTurn) / Step) % Slices;

        // Seconds from (s, d) at the wheel's time w to the east gallery, or infinity: no way over from there.
        public double Left(double w, double s, double d)
        {
            float v = left[Slice(w) * Along * Across + Clamp((int)Math.Floor((s - From) / Cell), Along) * Across + Clamp((int)Math.Floor((d + RC.LightHalf) / Cell), Across)];
            return v >= Never ? double.PositiveInfinity : v;
        }

        // Where to be `steps` steps on, going the quickest way from (s, d) at the wheel's time w; false when there is none (the
        // nearest place that has one is given then).
        public bool Ahead(double w, double s, double d, int steps, out double toS, out double toD)
        {
            int cells = Along * Across, i = Clamp((int)Math.Floor((s - From) / Cell), Along), j = Clamp((int)Math.Floor((d + RC.LightHalf) / Cell), Across), k = Slice(w);
            bool sure = left[k * cells + i * Across + j] < Never;
            if (!sure)
            {
                // Off the sure places: the nearest one, quicker ones first among those as near.
                double best = double.MaxValue;
                int bi = i, bj = j;
                for (int a = Math.Max(0, i - 8); a <= Math.Min(Along - 1, i + 8); a++)
                    for (int b = Math.Max(0, j - 8); b <= Math.Min(Across - 1, j + 8); b++)
                    {
                        float v = left[(k + 1) % Slices * cells + a * Across + b];
                        if (v >= Never) continue;
                        double far = Math.Sqrt((a - i) * (a - i) + (b - j) * (b - j)) * 10 + v * .05;
                        if (far >= best) continue;
                        best = far;
                        bi = a;
                        bj = b;
                    }
                toS = S(bi);
                toD = D(bj);
                return false;
            }
            for (int n = 0; n < steps; n++)
            {
                int next = (k + 1) % Slices, bi = i, bj = j;
                float best = float.MaxValue;
                for (int m = 0; m < stepI.Length; m++)
                {
                    int a = i + stepI[m], b = j + stepJ[m];
                    if (a < 0 || a >= Along || b < 0 || b >= Across) continue;
                    float v = left[next * cells + a * Across + b];
                    // As quick either way: the shorter step (no dancing about while waiting).
                    if (v < best - 1e-4f || v < best + 1e-4f && stepI[m] * stepI[m] + stepJ[m] * stepJ[m] < (bi - i) * (bi - i) + (bj - j) * (bj - j))
                    {
                        best = v;
                        bi = a;
                        bj = b;
                    }
                }
                i = bi;
                j = bj;
                k = next;
            }
            toS = S(i);
            toD = D(j);
            return true;
        }
    }
}
