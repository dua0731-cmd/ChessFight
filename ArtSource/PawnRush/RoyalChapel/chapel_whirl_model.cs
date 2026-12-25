// The Royal Chapel, 2026-12-25 (R1131, proposal 3.17): the font of v8 as the user played it (a shell of the outer ring, then its neighbour, and one is
// at the right-hand stair) against ways to mend it. The soonest anybody could be on a landing, over the game's own dishes (RoyalChapelRules), and
// somebody who misses one leap in eight. Compile with every source under Assets/Scripts/Core and Assets/Prototype/PawnRush/Scripts/Core
// (mono csc.exe -langversion:latest -optimize), then run. Not built by Unity; nobody played it.
using System; using System.Collections.Generic; using System.Linq; using RC = ChessFight.Network.RoyalChapelRules;
static class Font {
  const double Dt = .1, Hop = .6, DR = 1.5, Rad = Math.PI / 180; const int Steps = 900, More = 40, Basin = 0;   // node 0: the basin; 1..: dishes
  // what is tried
  static int shells = 15; static bool sink = true, falls = false; static double turn = 0, fallAt = 125, fallIn = 6.3, reach = 1.5, dwell = .9, shellTurn = 55;
  static double Wrap(double a, double m) { a %= m; return a < 0 ? a + m : a; }
  // the clock the rings go by: on for `turn` s, then back for as long, a second and a half to stop and start; 0: on for ever
  static double[] table; static int tableSeed = -1; static double tableTurn;
  static double Flow(double t, int seed) {
    if (turn <= 0) return t;
    if (tableSeed != seed || tableTurn != turn) { tableSeed = seed; tableTurn = turn; var raw = new double[20000]; double left = turn, dir = seed % 2 == 0 ? 1 : -1, at = 1000; var rnd = new Random(seed * 77);
      for (int i = 0; i < raw.Length; i++) { raw[i] = at; at += dir * .01; left -= .01; if (left <= 0) { dir = -dir; left = turn * (.8 + .4 * rnd.NextDouble()); } }
      table = new double[raw.Length - 200]; double sum = 0; for (int i = 0; i < 150; i++) sum += raw[i]; for (int i = 0; i < table.Length; i++) { table[i] = sum / 150; sum += raw[i + 150] - raw[i]; } }
    return table[(int)(t * 100)]; }
  static void At(int n, double t, int seed, out double a, out double r, out bool under) {
    under = false; if (n == Basin) { a = 0; r = 0; return; }
    int d = n - 1; double f = Flow(t, seed);
    if (d < RC.RingDishes) { var s = RC.DishAtTime(f, seed, d); a = s.Angle; r = s.Out; }
    else { int i = d - RC.RingDishes; a = Wrap(seed * 7.31 + i * 360.0 / shells - 360 / shellTurn * f, 360); r = RC.WideR; if (sink) under = Wrap(t + seed * 1.7 + i * 9 * .381966, 9) < 2; }
    if (falls && r + DR * .4 > fallIn) { double off = Math.Min(Math.Abs(Wrap(a - fallAt + 180, 360) - 180), Math.Abs(Wrap(a + fallAt + 180, 360) - 180)); if (off * Rad * r < 1.2) under = true; }
  }
  // whether a way from one place to another goes through a waterfall
  static bool Through(double x0, double z0, double x1, double z1) {
    if (!falls) return false;
    for (int s = -1; s <= 1; s += 2) { double fx = Math.Sin(s * fallAt * Rad), fz = Math.Cos(s * fallAt * Rad), c0 = x0 * fz - z0 * fx, c1 = x1 * fz - z1 * fx; if (c0 * c1 >= 0) continue;
      double k = c0 / (c0 - c1), px = x0 + (x1 - x0) * k, pz = z0 + (z1 - z0) * k; if (px * fx + pz * fz > fallIn) return true; }
    return false; }
  class World { public double[,] x, z, a, r; public bool[,] u; public int n; }
  static World Make(int seed, double t0) {
    int n = 1 + RC.RingDishes + shells; var w = new World { n = n, x = new double[n, Steps + More], z = new double[n, Steps + More], a = new double[n, Steps + More], r = new double[n, Steps + More], u = new bool[n, Steps + More] };
    for (int d = 0; d < n; d++) for (int k = 0; k < Steps + More; k++) { At(d, t0 + k * Dt, seed, out w.a[d, k], out w.r[d, k], out w.u[d, k]); w.x[d, k] = w.r[d, k] * Math.Sin(w.a[d, k] * Rad); w.z[d, k] = w.r[d, k] * Math.Cos(w.a[d, k] * Rad); }
    return w; }
  // the soonest from the balcony at step k0: side 0 east, 1 west, 2 whichever; the way there (nodes and steps)
  static double Soonest(World w, int k0, int side, List<int[]> way, bool crowd = false) {
    int n = w.n, hop = (int)Math.Round(Hop / Dt), rest = (int)Math.Round(dwell / Dt); var on = new int[n, Steps + More]; var from = new int[n, Steps + More]; var fk = new int[n, Steps + More];
    for (int d = 0; d < n; d++) for (int k = 0; k < Steps + More; k++) { on[d, k] = 99; from[d, k] = -1; }
    bool Dry(int d, int a, int b) { for (int k = a; k <= b && k < Steps + More; k++) if (w.u[d, k]) return false; return true; }
    for (int k = k0; k < Steps - 20; k++) {
      int m = k + hop / 2, land = k + hop, ready = land + rest;
      if (k >= k0 + 5) for (int d = 1; d < n; d++) if (Math.Abs(w.x[d, m]) < 6.5 && w.z[d, m] < 0 && 15.6 + w.z[d, m] - DR <= reach && Dry(d, land, ready) && on[d, ready] > 1) { on[d, ready] = 1; from[d, ready] = -2; fk[d, ready] = k; }
      for (int d = 0; d < n; d++) { int h = on[d, k]; if (h == 99) continue;
        if (!w.u[d, k + 1] && on[d, k + 1] > h) { on[d, k + 1] = h; from[d, k + 1] = d; fk[d, k + 1] = k; }
        if (d != Basin && 15.6 - w.r[d, m] - DR <= reach) for (int s = 0; s < 2; s++) { if (side != 2 && s != side) continue; double a = s == 0 ? w.a[d, m] : 360 - w.a[d, m];
          if (a > 77 && a < 109 && !Through(w.x[d, m], w.z[d, m], (s == 0 ? 1 : -1) * 15.6 * Math.Sin(93 * Rad), 15.6 * Math.Cos(93 * Rad))) {
            if (way != null) { way.Clear(); way.Add(new[] { 100 + s, k }); int cd = d, ck = k; while (true) { int pd = from[cd, ck], pk = fk[cd, ck]; if (pd != cd) way.Add(new[] { cd, pk }); if (pd == -2) break; cd = pd; ck = pk; } way.Reverse(); }
            return (land - k0) * Dt; } }
        for (int e = 0; e < n; e++) { if (e == d) continue; double gx = w.x[d, m] - w.x[e, m], gz = w.z[d, m] - w.z[e, m], ra = d == Basin ? RC.BasinR : DR, rb = e == Basin ? RC.BasinR : DR;
          if (Math.Sqrt(gx * gx + gz * gz) - ra - rb <= reach && ready < Steps + More && on[e, ready] > h + 1 && Dry(e, land, ready) && !Through(w.x[d, m], w.z[d, m], w.x[e, m], w.z[e, m])) { on[e, ready] = h + 1; from[e, ready] = d; fk[e, ready] = k; } } } }
    return -1; }
  static string Q(List<double> v) { v.Sort(); return v.Count == 0 ? "-" : string.Format("{0:0.0} (9/10 {1:0.0})", v[v.Count / 2], v[(int)(v.Count * .9)]); }
  static string Ring(World w, int d, int k) => d >= 100 ? (d == 100 ? "R" : "L") : d == Basin ? "c" : w.r[d, k] < 6.5 ? "i" : w.r[d, k] < 10.9 ? "m" : "o";
  static void Show(string name) {
    var E = new List<double>(); var W = new List<double>(); var B = new List<double>(); var F = new List<double>(); double hops = 0, inner = 0, mid = 0, lost = 0; int all = 0, east = 0, close = 0, eastF = 0, nF = 0; var kinds = new Dictionary<string, int>();
    var rnd = new Random(4);
    for (int seed = 1; seed <= 12; seed++) { var w = Make(seed, 20);
      for (int q = 0; q < 6; q++) { int k0 = q * 41; var way = new List<int[]>(); double e = Soonest(w, k0, 0, null), l = Soonest(w, k0, 1, null), b = Soonest(w, k0, 2, way); all++;
        if (e >= 0) E.Add(e); if (l >= 0) W.Add(l); if (b < 0) continue; B.Add(b); if (e >= 0 && (l < 0 || e <= l)) east++; if (e >= 0 && l >= 0 && Math.Abs(e - l) < 3) close++;
        string s = string.Concat(way.Select((p, i) => Ring(w, p[0], p[1] + 6))); hops += way.Count; if (s.Contains("i")) inner++; if (s.Contains("m")) mid++; kinds[s] = kinds.TryGetValue(s, out int c) ? c + 1 : 1;
        // somebody who misses one leap in eight and is back on the balcony 3 s later
        for (int g = 0; g < 4; g++) { int k = k0; int fell = 0; while (k < Steps - 60) { if (Soonest(w, k, 2, way) < 0) { k = Steps; break; } int miss = way.FindIndex(p => rnd.NextDouble() < .125); if (miss < 0) { F.Add((way[way.Count - 1][1] + 6 - k0) * Dt); if (way[way.Count - 1][0] == 100) eastF++; nF++; break; } k = way[miss][1] + 6 + 30; fell++; } lost += fell; } } }
    Console.WriteLine("{0}\n   soonest {1} | right {2} | left {3} | right first {4:0} %, within 3 s of each other {5:0} % | leaps {6:0.0}, by the middle ring {7:0} %, by the inner {8:0} %", name, Q(B), Q(E), Q(W), 100.0 * east / all, 100.0 * close / all, hops / Math.Max(1, B.Count), 100 * mid / all, 100 * inner / all);
    Console.WriteLine("   missing one leap in eight: {0}, falls {1:0.0}, ends on the right {2:0} % | ways: {3}", Q(F), lost / Math.Max(1, nF), 100.0 * eastF / Math.Max(1, nF), string.Join(" ", kinds.OrderByDescending(p => p.Value).Take(5).Select(p => p.Key + " " + p.Value))); }
  static void Main(string[] a) {
    foreach (double r in a.Select(double.Parse)) { reach = r; dwell = r > 3 ? 1.5 : .9; Console.WriteLine("==== leaps of " + r + " m from edge to edge (" + (r < 2 ? "a run" : r < 3 ? "a sprint" : "a sprint and a dive, 1.5 s to get up") + ")");
      shells = 15; sink = true; falls = false; turn = 0; Show("v8 as it is"); turn = 10; Show("v8, only the whirl turning back (8 to 12 s)");
      shells = 12; sink = false; Show("B: 12 shells, no sinking, the whirl turning back"); shells = 15;
      falls = true; turn = 0; Show("two walls of water, the whirl as it is"); turn = 10; Show("A: two walls of water, no sinking, the whirl turning back"); sink = true; Show("A with the sinking kept"); }
  }
}
