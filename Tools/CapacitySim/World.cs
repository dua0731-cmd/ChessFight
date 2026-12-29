// R1230: where the simulated players live, for what matching by distance does (Core/MatchReach.cs): places, each with the relay city it
// is nearest to and what a home there has to it, and the round trips between Valve's relay cities. Two players' round trip is home +
// relays + home, which is also what the game reckons with, so the game's estimate is right here to the millisecond.
//
// The numbers are round ones, set so that pairs of places come out near the middles of the overseas study (GLOBAL_LATENCY_STUDY table
// (가)-1 and appendix D-1): western Europe with itself 25, with the American east 105, with its west 147, the American coasts 67, Russia's
// west with Europe 53, Brazil with the American east 133, Korea with Japan 46. `world=table` prints what they give.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Steamworks;

public static class World
{
    public sealed class Place { public string Name, City; public double Home; public int At; }
    // name, the nearest relay city, the middle of the homes' ping to it.
    public static readonly Place[] Places = new[]
    {
        "영국·프랑스 lhr 6", "독일 fra 6", "스페인 mad 7", "폴란드 waw 7", "북유럽 sto 6", "이탈리아·발칸 vie 9", "러시아서부 hel 22", "터키·이스라엘 vie 36",
        "북미동부 iad 6", "북미중부 ord 7", "북미남부 dfw 7", "북미서부 lax 6", "북미북서 sea 6",
        "브라질 gru 9", "아르헨티나 eze 10", "칠레 scl 9", "걸프 dxb 8", "한국 seo 4", "일본 tyo 7", "홍콩·대만 hkg 9", "동남아 sgp 12", "인도 bom 11", "호주 syd 8", "남아프리카 jnb 12",
    }.Select((x, i) => { var p = x.Split(' '); return new Place { Name = p[0], City = p[1], Home = double.Parse(p[2], CultureInfo.InvariantCulture), At = i }; }).ToArray();

    // Who plays: the share of each place, in the order above.
    public static readonly Dictionary<string, double[]> Crowds = new Dictionary<string, double[]>
    {
        // the game comes out overseas first and in Korea later: Europe and North America, and those who come along
        ["west"] = new double[] { 14, 12, 4, 6, 4, 5, 5, 3, 14, 6, 5, 6, 2, 5, 1, 1, 1, 0, 1, 0, 2, 0, 3, 0 },
        ["europe"] = new double[] { 14, 12, 4, 6, 4, 5, 5, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
        ["america"] = new double[] { 0, 0, 0, 0, 0, 0, 0, 0, 14, 6, 5, 6, 2, 5, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0 },
        // the overseas study's: Korea 25, Europe 18, North America 16 and the rest 41 %
        ["world"] = new double[] { 5, 5, 2, 2, 2, 2, 7, 3, 6, 3, 3, 3, 1, 8, 1, 1, 1, 25, 5, 4, 8, 3, 3, 0 },
        ["asia"] = new double[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 40, 20, 15, 20, 5, 0, 0 },
        // Europe and the American east, half and half: the pair that shows what a line between the two does
        ["atlantic"] = new double[] { 20, 20, 0, 0, 0, 10, 0, 0, 35, 15, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
    };

    // Round trips between relay cities, ms; what is not here goes by the shortest way over those that are.
    const string Links =
        "lhr-fra 13,lhr-mad 27,lhr-waw 32,lhr-sto 30,lhr-vie 27,lhr-hel 36,fra-mad 30,fra-waw 20,fra-sto 24,fra-vie 13,fra-hel 28,waw-sto 32,waw-vie 18,waw-hel 34,sto-vie 34,sto-hel 8," +
        "lhr-iad 74,lhr-ord 88,lhr-lax 132,lhr-sea 128,mad-iad 92," +
        "iad-ord 20,iad-dfw 32,iad-lax 56,iad-sea 58,ord-dfw 24,ord-lax 44,ord-sea 42,dfw-lax 30,dfw-sea 44,lax-sea 26," +
        "gru-iad 112,gru-dfw 125,gru-lhr 182,gru-mad 178,gru-eze 32,gru-scl 48,eze-scl 22,scl-iad 114,scl-dfw 122,eze-iad 136," +
        "dxb-fra 94,dxb-vie 92,dxb-lhr 102,dxb-bom 30,dxb-sgp 84," +
        "seo-tyo 32,seo-hkg 40,seo-sgp 66,seo-bom 112,seo-lax 126,seo-sea 118,tyo-hkg 48,tyo-sgp 68,tyo-lax 100,tyo-sea 90,tyo-syd 104,seo-syd 134," +
        "hkg-sgp 34,hkg-bom 84,sgp-bom 56,sgp-syd 93,sgp-lax 168,sgp-fra 154,bom-fra 116,syd-lax 140,jnb-lhr 155,jnb-dxb 150";
    static readonly string[] cities; static readonly int[,] way;
    static readonly Dictionary<uint, int> byNumber = new Dictionary<uint, int>();
    static World()
    {
        cities = Places.Select(p => p.City).Distinct().ToArray(); int n = cities.Length;
        way = new int[n, n];
        for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) way[a, b] = a == b ? 0 : 9999;
        foreach (string link in Links.Split(','))
        { var p = link.Split(' '); var q = p[0].Split('-'); int a = Array.IndexOf(cities, q[0]), b = Array.IndexOf(cities, q[1]); way[a, b] = way[b, a] = int.Parse(p[1]); }
        for (int k = 0; k < n; k++) for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) way[a, b] = Math.Min(way[a, b], way[a, k] + way[k, b]);
        for (int i = 0; i < n; i++) byNumber[(uint)cities[i][0] << 16 | (uint)cities[i][1] << 8 | cities[i][2]] = i;
        foreach (var p in Places) p.At = Array.IndexOf(cities, p.City);
    }

    public static int Relays(int placeA, int placeB) => way[Places[placeA].At, Places[placeB].At];
    // One player's home there: half of them within the middle, a few on a poor line.
    public static double DrawHome(int place, System.Random rng)
    { double z = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()); return Math.Min(80, Math.Max(2, Places[place].Home * Math.Exp(.45 * z))); }

    // As Steam says it: this player's ping to a city (-1: not one of ours, or no world at all), and where it is as a text.
    public static int Ping(SimUser u, uint city) => u.Place >= 0 && byNumber.TryGetValue(city, out int c) ? (int)Math.Round(u.Home) + way[Places[u.Place].At, c] : -1;
    static readonly Dictionary<string, (int place, int home)> read = new Dictionary<string, (int, int)>();
    public static string Text(int place, double home) => place + " " + (int)Math.Round(home);
    public static int Between(string a, string b)
    {
        (int place, int home) Of(string t) { if (!read.TryGetValue(t, out var v)) { var p = t.Split(' '); read[t] = v = (int.Parse(p[0]), int.Parse(p[1])); } return v; }
        var x = Of(a); var y = Of(b); return x.home + y.home + Relays(x.place, y.place);
    }
    public static int Between(SimUser a, SimUser b) => a.Place < 0 || b.Place < 0 ? -1 : a.Id == b.Id ? 0 : (int)Math.Round(a.Home) + (int)Math.Round(b.Home) + Relays(a.Place, b.Place);

    public static string Table()
    {
        var rng = new System.Random(1); var o = new System.Text.StringBuilder("왕복의 가운데값(ms)\n");
        foreach (var a in Places.Select((p, i) => i))
            o.AppendLine(Places[a].Name.PadRight(8) + string.Join(" ", Places.Select((p, b) => { var v = Enumerable.Range(0, 201).Select(_ => DrawHome(a, rng) + DrawHome(b, rng) + Relays(a, b)).OrderBy(x => x).ToList(); return ((int)v[100]).ToString().PadLeft(4); })));
        return o.ToString();
    }
}
