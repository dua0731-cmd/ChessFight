// The Royal Chapel, 2026-12-25 (R1131 v9): the font as built (RoyalChapelRules.Font.cs: two walls of water, a whirl that turns back), what it takes to
// get over it: the soonest anybody could be on a landing, by which rings, east or west, and somebody who misses one leap in eight; and what the
// numbers of the rule promise (no jump of a dish, its rate, when it next turns). Compile with every source under Assets/Scripts/Core and
// Assets/Prototype/PawnRush/Scripts/Core (mono csc.exe -langversion:latest -optimize), then run. Not built by Unity; no jostling in it.
using System; using System.Collections.Generic; using System.Linq; using RC = ChessFight.Network.RoyalChapelRules;
static class Built {
  const double Dt = .1, Hop = .6, DR = RC.DishR, Rad = Math.PI / 180, T0 = 1.79e9 + 123.456; const int Steps = 900, More = 40;
  static double reach = 2.5, dwell = .9; static bool walls = true; static readonly int N = 1 + RC.DishCount;
  class World { public double[,] x = new double[N, Steps + More], z = new double[N, Steps + More], a = new double[N, Steps + More], r = new double[N, Steps + More]; public bool[,] u = new bool[N, Steps + More]; }
  static World Make(int seed, double t0) { var w = new World();
    for (int d = 1; d < N; d++) for (int k = 0; k < Steps + More; k++) { var s = RC.DishAtTime(t0 + k * Dt, seed, d - 1); w.a[d, k] = s.Angle; w.r[d, k] = s.Out; w.x[d, k] = s.Out * Math.Sin(s.Angle * Rad); w.z[d, k] = s.Out * Math.Cos(s.Angle * Rad);
      // no place to stand on it: the wall has more than half of it
      w.u[d, k] = walls && RC.WallOff(RC.FontX + w.x[d, k], RC.FontZ + w.z[d, k]) < .8; } return w; }
  static bool Through(double x0, double z0, double x1, double z1) { if (!walls) return false; for (int i = 1; i < 12; i++) { double k = i / 12.0; if (RC.WallOff(RC.FontX + x0 + (x1 - x0) * k, RC.FontZ + z0 + (z1 - z0) * k) < RC.WallHalf + .25) return true; } return false; }
  static double Soonest(World w, int k0, int side, List<int[]> way) {
    int hop = (int)Math.Round(Hop / Dt), rest = (int)Math.Round(dwell / Dt); var on = new int[N, Steps + More]; var from = new int[N, Steps + More]; var fk = new int[N, Steps + More];
    for (int d = 0; d < N; d++) for (int k = 0; k < Steps + More; k++) { on[d, k] = 99; from[d, k] = -1; }
    bool Dry(int d, int a, int b) { for (int k = a; k <= b && k < Steps + More; k++) if (w.u[d, k]) return false; return true; }
    for (int k = k0; k < Steps - 20; k++) { int m = k + hop / 2, land = k + hop, ready = land + rest;
      if (k >= k0 + 5) for (int d = 1; d < N; d++) if (Math.Abs(w.x[d, m]) < 6.5 && w.z[d, m] < 0 && 15.6 + w.z[d, m] - DR <= reach && Dry(d, land, ready) && on[d, ready] > 1) { on[d, ready] = 1; from[d, ready] = -2; fk[d, ready] = k; }
      for (int d = 0; d < N; d++) { int h = on[d, k]; if (h == 99) continue;
        if (!w.u[d, k + 1] && on[d, k + 1] > h) { on[d, k + 1] = h; from[d, k + 1] = d; fk[d, k + 1] = k; }
        if (d != 0 && 15.6 - w.r[d, m] - DR <= reach) for (int s = 0; s < 2; s++) { if (side != 2 && s != side) continue; double a = s == 0 ? w.a[d, m] : 360 - w.a[d, m];
          if (a > 77 && a < 109 && !Through(w.x[d, m], w.z[d, m], (s == 0 ? 1 : -1) * 15.6 * Math.Sin(93 * Rad), 15.6 * Math.Cos(93 * Rad))) {
            if (way != null) { way.Clear(); way.Add(new[] { 100 + s, k }); int cd = d, ck = k; while (true) { int pd = from[cd, ck], pk = fk[cd, ck]; if (pd != cd) way.Add(new[] { cd, pk }); if (pd == -2) break; cd = pd; ck = pk; } way.Reverse(); }
            return (land - k0) * Dt; } }
        for (int e = 0; e < N; e++) { if (e == d) continue; double gx = w.x[d, m] - w.x[e, m], gz = w.z[d, m] - w.z[e, m], ra = d == 0 ? RC.BasinR : DR, rb = e == 0 ? RC.BasinR : DR;
          if (Math.Sqrt(gx * gx + gz * gz) - ra - rb <= reach && ready < Steps + More && on[e, ready] > h + 1 && Dry(e, land, ready) && !Through(w.x[d, m], w.z[d, m], w.x[e, m], w.z[e, m])) { on[e, ready] = h + 1; from[e, ready] = d; fk[e, ready] = k; } } } }
    return -1; }
  static string Q(List<double> v) { v.Sort(); return v.Count == 0 ? "-" : string.Format("{0:0.0} (9/10 {1:0.0})", v[v.Count / 2], v[(int)(v.Count * .9)]); }
  static string Ring(World w, int d, int k) => d >= 100 ? (d == 100 ? "R" : "L") : d == 0 ? "c" : w.r[d, k] < 6.5 ? "i" : w.r[d, k] < 10.9 ? "m" : "o";
  static void Show(string name, int seeds) {
    var E = new List<double>(); var W = new List<double>(); var B = new List<double>(); var F = new List<double>(); double hops = 0, inner = 0, mid = 0, lost = 0; int all = 0, east = 0, close = 0, eastF = 0, nF = 0, none = 0; var kinds = new Dictionary<string, int>(); var rnd = new Random(4);
    double worst = 0; int worstSeed = 0;
    for (int seed = 1; seed <= seeds; seed++) { var w = Make(seed, T0 + seed * 977.7);
      for (int q = 0; q < 6; q++) { int k0 = q * 41; var way = new List<int[]>(); double e = Soonest(w, k0, 0, null), l = Soonest(w, k0, 1, null), b = Soonest(w, k0, 2, way); all++;
        if (e >= 0) E.Add(e); if (l >= 0) W.Add(l); if (b < 0) { none++; continue; } B.Add(b); if (b > worst) { worst = b; worstSeed = seed; } if (e >= 0 && (l < 0 || e <= l)) east++; if (e >= 0 && l >= 0 && Math.Abs(e - l) < 3) close++;
        string s = string.Concat(way.Select((p, i) => Ring(w, p[0], p[1] + 6))); hops += way.Count; if (s.Contains("i")) inner++; if (s.Contains("m")) mid++; kinds[s] = kinds.TryGetValue(s, out int c) ? c + 1 : 1;
        for (int g = 0; g < 3; g++) { int k = k0; int fell = 0; while (k < Steps - 60) { if (Soonest(w, k, 2, way) < 0) { k = Steps; break; } int miss = way.FindIndex(p => rnd.NextDouble() < .125); if (miss < 0) { F.Add((way[way.Count - 1][1] + 6 - k0) * Dt); if (way[way.Count - 1][0] == 100) eastF++; nF++; break; } k = way[miss][1] + 6 + 30; fell++; } lost += fell; } } }
    Console.WriteLine("{0}\n   soonest {1}, the worst {9:0.0} (seed {10}), none within 80 s: {11} | right {2} | left {3} | right first {4:0} %, within 3 s of each other {5:0} % | leaps {6:0.0}, by the middle ring {7:0} %, by the inner {8:0} %", name, Q(B), Q(E), Q(W), 100.0 * east / all, 100.0 * close / all, hops / Math.Max(1, B.Count), 100 * mid / all, 100 * inner / all, worst, worstSeed, none);
    Console.WriteLine("   missing one leap in eight: {0}, falls {1:0.0}, ends on the right {2:0} % | ways: {3}", Q(F), lost / Math.Max(1, nF), 100.0 * eastF / Math.Max(1, nF), string.Join(" ", kinds.OrderByDescending(p => p.Value).Take(6).Select(p => p.Key + " " + p.Value))); }
  static void Promises() {
    double step = 0, off = 0, late = 0; int seen = 0, inf = 0, turns = 0; double near = 99;
    for (int seed = 1; seed <= 12; seed++) for (int k = 0; k < 400; k++) { double t = T0 + seed * 3331.7 + k * .37;
        double p0 = RC.WhirlAt(t - 1e-3, seed, out _), p1 = RC.WhirlAt(t + 1e-3, seed, out _); RC.WhirlAt(t, seed, out double pace); off = Math.Max(off, Math.Abs((p1 - p0) / 2e-3 - pace)); step = Math.Max(step, Math.Abs(p1 - p0));
        for (int d = 0; d < RC.DishCount; d++) { var s = RC.DishAtTime(t, seed, d); double moved = RC.Wrap(RC.DishAngle(t + 1e-3, seed, d) - RC.DishAngle(t - 1e-3, seed, d) + 180, 360) - 180; late = Math.Max(late, Math.Abs(moved / 2e-3 - s.Rate));
          if (d >= RC.RingDishes || s.Turning != 0) { if (s.Turning != 0) turns++; continue; } seen++; if (double.IsInfinity(s.Until)) { inf++; continue; }
          if (RC.DishAtTime(t + s.Until - .01, seed, d).Turning != 0 || RC.DishAtTime(t + s.Until + .02, seed, d).Turning == 0) Console.WriteLine("  WRONG until: seed {0} dish {1} at {2:0.00}: {3:0.000}", seed, d, t - T0, s.Until); }
        for (int d = 0; d < RC.DishCount; d++) for (int e = 0; e < d; e++) { RC.DishPoint(t, seed, d, out double x0, out double z0); RC.DishPoint(t, seed, e, out double x1, out double z1); near = Math.Min(near, Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0))); } }
    Console.WriteLine("whirl: most it is off its pace {0:0.0000}, a dish's rate {1:0.000}; {2} looks at a dish on its ring, {3} never turn again, turning {4}; nearest two dishes {5:0.00} m edge to edge", off, late, seen, inf, turns, near - 2 * DR); }
  static void Main(string[] a) { if (a[0] == "p") { Promises(); return; } reach = double.Parse(a[0]); dwell = reach > 3 ? 1.5 : .9; if (a.Length > 1) walls = a[1] != "open";
    Show("leaps of " + reach + " m" + (walls ? "" : ", the walls left out"), a.Length > 2 ? int.Parse(a[2]) : 16); }
}
