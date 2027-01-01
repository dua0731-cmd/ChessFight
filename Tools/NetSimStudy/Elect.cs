// Research tool, never in a build (README.md, R1198). NetSim.dll elect <dir> <parties> <out.csv> [sigma]
// Who hosts a party of people from several regions, and what every seat gets: the game's own rule (HostElection.StartHost, called the way
// SteamSession calls it as people come in) against others. Its inputs (cities.txt, pairs.txt, up.txt, parties.txt in <dir>) are
// not in the repository: README.md says what each holds and that they have to be collected again.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.Network;

static class Elect
{
    sealed class City { public string Name, Region, Land; public double Wired; }
    sealed class Man { public City C; public double Leg, Up, UpKnown; public int Base, Grade, Id; }
    static readonly double[] Q = { 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 0.75, 0.9 };
    static double Quantile(double[] v, double u)
    {
        if (u <= Q[0]) return v[0] * Math.Pow(Math.Max(u, 1e-4) / Q[0], 1.0);
        for (int i = 1; i < Q.Length; i++) if (u <= Q[i]) return Math.Exp(Math.Log(v[i - 1]) + (Math.Log(v[i]) - Math.Log(v[i - 1])) * (u - Q[i - 1]) / (Q[i] - Q[i - 1]));
        return v[7] * (1 + (u - 0.9) * 4);
    }
    static readonly Dictionary<string, double> Scale = new Dictionary<string, double> { { "KR", 2.6 }, { "JP", 8.6 }, { "CN", 5 }, { "SEA", 1.9 }, { "IN", 5.7 }, { "ME", 4 }, { "EU", 5.8 }, { "RU", 3.6 }, { "NAE", 7.6 }, { "NAW", 8.4 }, { "SA", 3.5 }, { "AU", 5 }, { "AF", 5.3 } };
    static double N(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    static string F(double v, string f = "0.#") => double.IsNaN(v) ? "" : v.ToString(f, CultureInfo.InvariantCulture);

    public static void Run(string dir, int parties, string outFile, double sigma)
    {
        var cities = File.ReadAllLines(Path.Combine(dir, "cities.txt")).Select(l => l.Split(' ')).Select(p => new City { Name = p[0], Region = p[1], Land = p[2], Wired = N(p[3]) }).ToList();
        var sdr = new Dictionary<(string, string), double>(); var dc = new Dictionary<(string, string), double>();
        foreach (var p in File.ReadAllLines(Path.Combine(dir, "pairs.txt")).Select(l => l.Split(' '))) { sdr[(p[0], p[1])] = sdr[(p[1], p[0])] = N(p[2]); dc[(p[0], p[1])] = dc[(p[1], p[0])] = N(p[3]); }
        var up = File.ReadAllLines(Path.Combine(dir, "up.txt")).Select(l => l.Split(' ')).ToDictionary(p => p[0], p => (mid: p.Skip(1).Take(8).Select(N).ToArray(), low: p.Skip(9).Take(8).Select(N).ToArray()));
        // The cities a rented server can stand in (the ten the cost study priced), by the city names of the table.
        string[] sites = { "Seoul", "Tokyo", "Singapore", "Mumbai", "Dubai", "Frankfurt", "Washington", "LosAngeles", "SaoPaulo", "Sydney" };
        double Leg(string c) => sdr[(c, c)] / 2;
        // What sending needs, Mbps with half as much again to spare: Pawn Rush 6 v 6, 60 and 30 a second (E2), and Sword Fight 4 v 4 at 60.
        var o = new StringBuilder("party,people,rule,worst50,worst90,mean50,mean90,seat50,seat90,over100,over150,over200,gap50,spread50,sd50,pass80,pass100,pass130,pass150,pass200,no60,no30,badLine,score50,seen50,seen90,away,meanShift50,meanShift90,new50,new90\n");
        var mixes = File.ReadAllLines(Path.Combine(dir, "parties.txt")).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToList();
        foreach (var mix in mixes)
        {
            var parts = mix.Split(' '); string name = parts[0]; var seats = parts.Skip(1).SelectMany(p => { var kv = p.Split(':'); return Enumerable.Repeat(kv[0], int.Parse(kv[1])); }).ToList(); int n = seats.Count;
            double need60 = n >= 12 ? 5.33 : n >= 10 ? 3.79 : n >= 8 ? 3.5 : 0.73, need30 = n >= 12 ? 3.15 : n >= 10 ? 2.29 : n >= 8 ? 1.9 : 0.52;
            string[] rules = { "now", "next", "nextLine", "nowLine", "creator", "worst", "mean", "even", "gate", "gateLine", "server" };
            var worst = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var mean = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var seat = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var gap = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var seen = rules.ToDictionary(r => r, r => new Hist(0, 2500, 0.5)); var seen2 = rules.ToDictionary(r => r, r => new Hist(0, 2500, 0.5));
            var bad = rules.ToDictionary(r => r, r => new double[3]); var spread = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var sd = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5)); var pass = rules.ToDictionary(r => r, r => new double[5]); double[] lim = { 80, 100, 130, 150, 200 }; var over = rules.ToDictionary(r => r, r => new double[4]); var score = rules.ToDictionary(r => r, r => new Hist(0, 5000, 5));
            var rng = new Rng(4242); string main = seats.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key; var away = rules.ToDictionary(r => r, r => 0.0); var shift = rules.ToDictionary(r => r, r => new Hist(0, 1500, 0.5));
            for (int k = 0; k < parties; k++)
            {
                var men = new List<Man>();
                foreach (var region in seats)
                {
                    var pool = cities.Where(c => c.Region == region).ToList(); var c = pool[(int)(rng.U() * pool.Count)]; bool wired = rng.U() < c.Wired; double g = rng.U();
                    int grade = wired ? (g < .877 ? 1 : g < .877 + .0963 ? 3 : g < .877 + .0963 + .0222 ? 4 : 5) : (g < .561 ? 2 : g < .561 + .346 ? 3 : g < .561 + .346 + .0725 ? 4 : 5);
                    double u = rng.U(), upNow = (Quantile(up[c.Land].mid, u) + Quantile(up[c.Land].low, u)) / 2;
                    double gpu = rng.U() < .2 ? rng.Range(8, 30) : 3;
                    double scale = Scale[region]; men.Add(new Man { C = c, Leg = rng.Exp(scale) - scale * Math.Log(2) + (wired ? 0 : 4), Up = upNow, UpKnown = upNow * Math.Exp(.12 * rng.Normal()), Base = HostFitness.Base(40 * Math.Exp(sigma * rng.Normal()), 8, 16000, false, gpu), Grade = grade });
                }
                for (int i = men.Count - 1; i > 0; i--) { int j = (int)(rng.U() * (i + 1)); (men[i], men[j]) = (men[j], men[i]); }
                for (int i = 0; i < n; i++) men[i].Id = i;
                double Rtt(int a, int b) => Math.Max(3, sdr[(men[a].C.Name, men[b].C.Name)] + men[a].Leg + men[b].Leg);
                double[] To(int h) => Enumerable.Range(0, n).Where(i => i != h).Select(i => Rtt(h, i)).ToArray();
                // The game's rule: the room's maker hosts, and the role moves as people come in (the first move by any lead, then by a tenth).
                int now = 0; bool moved = false;
                for (int here = 2; here <= n; here++)
                {
                    var list = Enumerable.Range(0, here).Select(i => new HostElection.Candidate { Id = (ulong)(i + 1), Fitness = men[i].Base, BaseFitness = men[i].Base, PingMs = (int)(Enumerable.Range(0, here).Where(j => j != i).Sum(j => (int)Rtt(i, j)) / (here - 1)) }).ToList();
                    int next = (int)HostElection.StartHost((ulong)(now + 1), list, moved ? HostElection.WaitingMargin : HostElection.StartMargin) - 1; if (next != now) { now = next; moved = true; }
                }
                var trips = Enumerable.Range(0, n).Select(To).ToArray(); int best = men.Max(m => m.Base);
                int Least(IEnumerable<int> from, Func<int, double> by) => from.OrderBy(by).ThenByDescending(i => men[i].Base).First();
                double Path(int i) => trips[i].Max() + trips[i].Average();
                // Machines good enough (six tenths of the best in the room), then the shortest way.
                var able = Enumerable.Range(0, n).Where(i => men[i].Base >= .6 * best).ToList();
                var strong = able.Where(i => men[i].Grade <= 3).ToList(); if (strong.Count == 0) strong = able;
                var full = strong.Where(i => men[i].UpKnown >= need60 * 1.5).ToList(); if (full.Count == 0) full = strong.Where(i => men[i].UpKnown >= need30 * 1.5).ToList(); if (full.Count == 0) full = strong.OrderByDescending(i => men[i].UpKnown).Take(1).ToList();
                double[] MeanWithout(int gone) => Enumerable.Range(0, n).Select(i => i == gone ? 0 : Enumerable.Range(0, n).Where(j => j != i && j != gone).Average(j => Rtt(i, j))).ToArray();
                int Heir(int gone) { var m = MeanWithout(gone); return (int)HostElection.Rank(Enumerable.Range(0, n).Where(i => i != gone).Select(i => new HostElection.Candidate { Id = (ulong)(i + 1), Fitness = men[i].Base, BaseFitness = men[i].Base, PingMs = (int)m[i] }))[0] - 1; }
                int first = Least(full, Path); var rest = full.Where(i => i != first).ToList(); if (rest.Count == 0) rest = strong.Where(i => i != first).ToList(); if (rest.Count == 0) rest = Enumerable.Range(0, n).Where(i => i != first).ToList();
                var pick = new Dictionary<string, int> { { "next", Heir(now) }, { "nextLine", Least(rest, i => { var t = Enumerable.Range(0, n).Where(j => j != i && j != first).Select(j => Rtt(i, j)).ToArray(); return t.Max() + t.Average(); }) }, { "now", now }, { "nowLine", (int)HostElection.StartHost((ulong)(full.OrderByDescending(i => men[i].Base).First() + 1), full.Select(i => new HostElection.Candidate { Id = (ulong)(i + 1), Fitness = men[i].Base, BaseFitness = men[i].Base, PingMs = (int)trips[i].Average() }).ToList(), HostElection.StartMargin) - 1 }, { "creator", 0 }, { "worst", Least(Enumerable.Range(0, n), i => trips[i].Max()) }, { "mean", Least(Enumerable.Range(0, n), i => trips[i].Average()) }, { "even", Least(Enumerable.Range(0, n), i => trips[i].Max() - trips[i].Min()) }, { "gate", Least(able, Path) }, { "gateLine", Least(full, Path) } };
                foreach (var r in rules)
                {
                    double[] t; int h = -1;
                    if (r == "server") t = sites.Select(s => men.Select(m => sdr[(m.C.Name, s)] - Leg(s) + m.Leg).ToArray()).OrderBy(x => x.Max() + x.Average()).First();
                    else { h = pick[r]; int gone = r == "next" ? now : r == "nextLine" ? first : -1; t = gone < 0 ? trips[h] : Enumerable.Range(0, n).Where(i => i != h && i != gone).Select(i => Rtt(h, i)).ToArray(); if (men[h].C.Region != main) away[r]++; if (gone >= 0) shift[r].Add(t.Average() - trips[gone].Average() + 500); }
                    worst[r].Add(t.Max()); spread[r].Add(t.Max() - t.Min()); { double a = t.Average(); sd[r].Add(Math.Sqrt(t.Sum(x => (x - a) * (x - a)) / t.Length)); } for (int i = 0; i < 5; i++) if (t.Max() <= lim[i]) pass[r][i]++; mean[r].Add(t.Average()); gap[r].Add(h >= 0 ? t.Max() : t.Max() - t.Min()); foreach (var v in t) { seat[r].Add(v); over[r][3]++; if (v > 100) over[r][0]++; if (v > 150) over[r][1]++; if (v > 200) over[r][2]++; }
                    if (h >= 0) { if (men[h].Up < need60 * 1.15) bad[r][0]++; if (men[h].Up < need30 * 1.05) bad[r][1]++; if (men[h].Grade >= 4) bad[r][2]++; score[r].Add(men[h].Base); }
                    // Press to picture (E1, E6: what the lines and the rate add to the round trip).
                    double hostAdds = h < 0 ? -7 : new[] { 0, -7, 0, 19, 76, 198 }[men[h].Grade], rate = h < 0 || men[h].Up >= need60 * 1.15 ? 0 : men[h].Up >= need30 * 1.05 ? 20 : 220;
                    var who = h < 0 ? men : men.Where(m => m.Id != h && !(r == "next" && m.Id == now) && !(r == "nextLine" && m.Id == first)).ToList(); for (int i = 0; i < t.Length; i++) seen[r].Add(t[i] + (n >= 10 ? 100 : 80) + hostAdds + rate + new[] { 0, n >= 10 ? -10 : -14, 0, n >= 10 ? 20 : 12, n >= 10 ? 60 : 53, 200 }[who[i].Grade]); for (int i = 0; i < t.Length; i++) { double hostNew = h < 0 ? -9 : new[] { 0, -9, 0, 3, n >= 10 ? 54 : 30, 200 }[men[h].Grade]; seen2[r].Add(t[i] + 48 + hostNew + (rate == 20 ? 29 : rate) + new[] { 0, -10, 0, 3, 32, (n >= 10 ? 52 : 32) + 200 }[who[i].Grade]); }
                }
            }
            foreach (var r in rules) o.Append(string.Join(",", name, n, r, F(worst[r].Q(.5)), F(worst[r].Q(.9)), F(mean[r].Q(.5)), F(mean[r].Q(.9)), F(seat[r].Q(.5)), F(seat[r].Q(.9)), F(100 * over[r][0] / over[r][3]), F(100 * over[r][1] / over[r][3]), F(100 * over[r][2] / over[r][3]), F(gap[r].Q(.5)), F(spread[r].Q(.5)), F(sd[r].Q(.5)), F(100 * pass[r][0] / parties), F(100 * pass[r][1] / parties), F(100 * pass[r][2] / parties), F(100 * pass[r][3] / parties), F(100 * pass[r][4] / parties),
                r == "server" ? "" : F(100 * bad[r][0] / parties), r == "server" ? "" : F(100 * bad[r][1] / parties), r == "server" ? "" : F(100 * bad[r][2] / parties), r == "server" ? "" : F(score[r].Q(.5), "0"), F(seen[r].Q(.5)), F(seen[r].Q(.9)), F(100 * away[r] / parties), r.StartsWith("next") ? F(shift[r].Q(.5) - 500) : "", r.StartsWith("next") ? F(shift[r].Q(.9) - 500) : "", F(seen2[r].Q(.5)), F(seen2[r].Q(.9)))).Append('\n');
        }
        File.WriteAllText(outFile, o.ToString());
    }
}
