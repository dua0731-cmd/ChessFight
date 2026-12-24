// The Royal Chapel, 2026-12-25 (R1131, proposal 3.16): the font with a third ring round it, against the font as it stands. The soonest
// anybody could be on a landing, found over the game's own dishes (RoyalChapelRules). Compile it with every source under Assets/Scripts/Core and
// Assets/Prototype/PawnRush/Scripts/Core (Unity's MonoBleedingEdge: mono csc.exe -langversion:latest), then run it. Not built by Unity.
// The sources of that day (commit 54030743): since v8 the rules have the third ring themselves, and their DishCount is 30.
using System; using System.Collections.Generic; using System.Linq; using RC = ChessFight.Network.RoyalChapelRules;
static class Font {
  const double Dt = .1, Hop = .6, Dwell = .9, Reach = 1.5, DR = 1.5; const int Steps = 700;
  // the new outermost ring: 15 dishes 13.1 m out, against the middle one's way, 1.5 m/s; each goes under for a while
  const int New = 15; const double NewR = 13.1, NewRate = -1.5 / 13.1 * 180 / Math.PI;
  static double sinkEvery, sinkFor;
  static void At(bool big, int d, double t, int seed, out double a, out double r, out bool under) {
    under = false;
    if (d < RC.DishCount) { var s = RC.DishAtTime(t, seed, d); a = s.Angle; r = s.Out; return; }
    int i = d - RC.DishCount; a = RC.Wrap(seed * 7.31 + i * 24 + NewRate * t, 360); r = NewR;
    if (sinkFor > 0) under = RC.Wrap(t + seed * 1.7 + i * sinkEvery * .381966, sinkEvery) < sinkFor;
  }
  // soonest: [0] east, [1] west; -1 none
  static double[] Soonest(bool big, int seed, double t0, out int hopsE, out int hopsW) {
    int n = RC.DishCount + (big ? New : 0), hop = (int)Math.Round(Hop / Dt), dwell = (int)Math.Round(Dwell / Dt);
    double edge = big ? 15.6 : 11.2, landIn = big ? 15.6 : 11.2, outer = big ? NewR : RC.OuterR;
    double[] lo = big ? new[] { 81.0, 255 } : new[] { 84.0, 999 }, hi = big ? new[] { 105.0, 279 } : new[] { 108.0, 999 };
    var x = new double[n, Steps + 40]; var z = new double[n, Steps + 40]; var A = new double[n, Steps + 40]; var Rr = new double[n, Steps + 40]; var U = new bool[n, Steps + 40];
    for (int d = 0; d < n; d++) for (int k = 0; k < Steps + 40; k++) { At(big, d, t0 + k * Dt, seed, out double a, out double r, out bool u); A[d, k] = a; Rr[d, k] = r; U[d, k] = u; x[d, k] = r * Math.Sin(a * Math.PI / 180); z[d, k] = r * Math.Cos(a * Math.PI / 180); }
    var on = new int[n, Steps + 40]; for (int d = 0; d < n; d++) for (int k = 0; k < Steps + 40; k++) on[d, k] = 99;
    var best = new[] { -1.0, -1.0 }; var hops = new[] { 0, 0 };
    bool Dry(int d, int k0, int k1) { for (int k = k0; k <= k1 && k < Steps + 40; k++) if (U[d, k]) return false; return true; }
    for (int k = 0; k < Steps; k++) {
      int m = k + hop / 2, land = k + hop, ready = land + dwell;
      for (int d = 0; d < n; d++) {   // from the balcony, its edge a line `edge` south of the middle, 6 m either side
        if (k < 5 || Math.Abs(x[d, m]) > 6.5 || z[d, m] > 0 || edge + z[d, m] - DR > Reach) continue;
        if (Dry(d, land, ready)) on[d, ready] = Math.Min(on[d, ready], 1);
      }
      for (int d = 0; d < n; d++) {
        int h = on[d, k]; if (h == 99) continue;
        if (!U[d, k + 1]) on[d, k + 1] = Math.Min(on[d, k + 1], h);
        if (landIn - Rr[d, m] - DR <= Reach) for (int side = 0; side < 2; side++) if (best[side] < 0 && A[d, m] > lo[side] - 4 && A[d, m] < hi[side] + 4) { best[side] = (k + hop) * Dt; hops[side] = h + 1; }
        for (int e = 0; e < n; e++) { if (e == d) continue; double gx = x[d, m] - x[e, m], gz = z[d, m] - z[e, m]; if (Math.Sqrt(gx * gx + gz * gz) - 2 * DR <= Reach && ready < Steps + 40 && Dry(e, land, ready)) on[e, ready] = Math.Min(on[e, ready], h + 1); }
      }
      if (best[0] >= 0 && (best[1] >= 0 || !big)) break;
    }
    hopsE = hops[0]; hopsW = hops[1]; return best;
  }
  static string Q(List<double> v) { v.Sort(); return v.Count == 0 ? "-" : string.Format("{0:0.0} ({1:0.0} - {2:0.0}, nine of ten {3:0.0})", v[v.Count / 2], v[0], v[v.Count - 1], v[(int)(v.Count * .9)]); }
  static void Show(string name, bool big) {
    var E = new List<double>(); var W = new List<double>(); var B = new List<double>(); double he = 0, hw = 0; int eFirst = 0, all = 0;
    for (int seed = 1; seed <= 12; seed++) for (int q = 0; q < 6; q++) { var b = Soonest(big, seed, 20 + q * 7.3, out int h1, out int h2); all++;
      if (b[0] >= 0) { E.Add(b[0]); he += h1; } if (b[1] >= 0) { W.Add(b[1]); hw += h2; } double s = b[1] < 0 ? b[0] : b[0] < 0 ? b[1] : Math.Min(b[0], b[1]); if (s >= 0) B.Add(s); if (b[0] >= 0 && (b[1] < 0 || b[0] <= b[1])) eFirst++; }
    Console.WriteLine("{0}: east {1} hops {2:0.0} | west {3} hops {4:0.0} | sooner of the two {5} | east first {6} of {7}", name, Q(E), he / Math.Max(1, E.Count), Q(W), hw / Math.Max(1, W.Count), Q(B), eFirst, all);
  }
  static void Main(string[] a) {
    Show("as it stands", false);
    foreach (var s in new[] { new[] { 7.0, 0 }, new[] { 7.0, 2.0 }, new[] { 6.0, 2.0 }, new[] { 6.0, 2.6 }, new[] { 5.0, 2.0 } }) { sinkEvery = s[0]; sinkFor = s[1]; Show("three rings, the outermost under " + s[1] + " of every " + s[0] + " s", true); }
    Console.WriteLine("new ring: gap between neighbours {0:0.00} m, once round in {1:0.0} s; edge to edge with the middle ring {2:0.00} m", 2 * NewR * Math.Sin(Math.PI / New) - 3, 360 / Math.Abs(NewRate), NewR - RC.OuterR - 3);
  }
}
