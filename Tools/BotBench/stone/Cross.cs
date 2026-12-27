using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.BotPlay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

// Things to leap over crossed some hundred times without the game (Tools/BotBench/stones.py): a body is a point that waits on its stone,
// runs up and leaps as RoutePilot.Stones.cs has it do. It gets to speed as the stone says, leaps off a little untrue, steers in the air
// with what the air gives and flies no faster than it runs over what it leapt off, keeps a part of its speed as it comes down, and is
// shoved now and then. Nobody else is there. The clock starts where the game's does, seconds since 1970.
static class Cross
{
    const double Clock = 1798176139.0;
    const float Step = .02f, Airs = 6.5f, Flies = 3.6f;   // s; m/s² that the air gives at the most; m/s over what it leapt off
    const float Brakes = 20f;                         // m/s² that it stops with
    const float Swept = .62f;                         // m from the middle of a wall of water that takes a body

    static readonly Dictionary<string, Func<Stones>> Sets = new Dictionary<string, Func<Stones>>
    {
        ["dishes"] = () => new DishStones(), ["trumpets"] = () => new TrumpetStones(), ["censers"] = () => new CenserStones(),
        ["sieves"] = () => new SieveStones(), ["row1"] = () => new GrindStones(0), ["row2"] = () => new GrindStones(1),
    };

    static Random rng;
    static float kept, untrue, frame;
    static bool tale;

    static float Noise(float s) => (float)((rng.NextDouble() + rng.NextDouble() + rng.NextDouble() - 1.5) * s);
    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    static float Len(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
    static Vector3 Clamp(Vector3 v, float m) { float l = Len(v); return l > m ? v * (m / l) : v; }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int bodies = int.Parse(a[1]), seed = int.Parse(a[4]);
        kept = float.Parse(a[2]);
        untrue = float.Parse(a[3]);
        frame = float.Parse(a[5]);
        tale = a[6] == "tale";
        bool any = false, bad = false;
        foreach (var set in Sets)
        {
            if (a[0] != "all" && a[0] != set.Key) continue;
            any = true;
            rng = new Random(seed);
            bad |= Run(set.Key, set.Value, bodies) > .1;
        }
        if (!any) Console.WriteLine("no such stones");
        return any && !bad ? 0 : 1;
    }

    // The part of the bodies that did not come over.
    static double Run(string name, Func<Stones> make, int bodies)
    {
        var secs = new List<double>();
        var falls = new SortedDictionary<string, int>();
        int leaps = 0;
        for (int g = 0; g < bodies; g++)
        {
            var s = make();
            if (s is ChapelStones c) c.Seed = rng.Next(1, 100000);
            var said = new StringBuilder();
            string end = One(s, Clock + rng.NextDouble() * 1000, said, ref leaps, out double took);
            if (tale) Console.WriteLine($"  {end}, {took:0.0} s:{said}");
            if (end == "over") secs.Add(took);
            else { falls.TryGetValue(end, out int n); falls[end] = n + 1; }
        }
        secs.Sort();
        int over = secs.Count;
        Console.WriteLine($"{name}: {over} of {bodies} over; middle one {(over > 0 ? secs[over / 2] : 0):0.0} s, quickest {(over > 0 ? secs[0] : 0):0.0}, slowest tenth from {(over > 0 ? secs[over * 9 / 10] : 0):0.0}; {leaps / (double)bodies:0.0} leaps each");
        foreach (var f in falls) Console.WriteLine($"     {f.Value} {f.Key}");
        return 1.0 - over / (double)bodies;
    }

    // What became of one body: "over", or what it fell of.
    static string One(Stones s, double t, StringBuilder said, ref int leaps, out double took)
    {
        double from = t, air = 0, airs = 0, looks = 0;
        int on = s.Count, aim = -1;
        // (its place before the first of them, or a run-up on the first step)
        var home = s.Places > 0 ? s.Place(rng.Next(Math.Min(s.Places, 5))) : s.Nearest(on, s.At(on, t) - s.Ahead * .5f, t, .1f);
        Vector3 p = home, v = default, was = default, off = default, way = default;
        bool runs = false;
        for (; ; t += Step)
        {
            took = t - from;
            if (took > 90) return "never set out or went to and fro";
            s.Ask(t);
            string hit = Hit(s, p, air, airs, t);
            if (hit != null) return hit;
            if (air > 0)
            {
                // Over what it leapt off it goes no faster than it runs.
                float rem = Mathf.Max(.05f, (float)air);
                Vector3 own = v - off, want = Clamp(Flat(s.Nearest(aim, p + v * rem, t + rem, s.Inside) - p) * (1f / rem) - off, Flies);
                v = v + Clamp(want + (want - own) * .7f - own, Airs * Step);
                p += v * Step;
                air -= Step;
                if (air > 0) continue;
                if (s.Over(aim)) return Len(s.Nearest(aim, p, t, 0f) - p) < .12f ? "over" : "short of the far side";
                on = -1;
                for (int k = 0; k < s.Count && on < 0; k++) if (Len(s.Nearest(k, p, t, 0f) - p) < .1f) on = k;
                if (on < 0) return "short";
                p.y = s.Nearest(on, p, t, 0f).y;
                was = s.Carried(on, p, t);
                v = was + (v - was) * kept;
                said.Append($" {took:0.0} on {on}");
                continue;
            }
            if (on >= s.Count)
            {
                on = s.Lane(p);
                if (s.Lanes > 1 && !runs) home = s.Place(s.Lane(p, t, null) - s.Count);
            }
            bool stone = on < s.Count;
            if (stone)
            {
                p += s.Belt(on) * Step;
                if (Len(s.Nearest(on, p, t, 0f) - p) > .12f) return "off its edge";
            }
            var under = stone ? s.Carried(on, p, t) : default;
            v += under - was;
            was = under;
            // (once a frame, and what it does then it does until the next)
            if (t >= looks)
            {
                looks = t + frame - .001;
                int to = s.Choose(on, p, v, t, runs ? aim : -1, null, 0f, out float run, out way, out _, out _);
                runs = to >= 0 && run > frame * .7f;
                if (to >= 0) aim = to;
                if (to >= 0 && !runs)
                {
                    air = airs = Stones.AirTo(s.At(to, t + .6).y - p.y) + Noise(.04f);
                    v += new Vector3(Noise(untrue), 0f, Noise(untrue));
                    off = under;
                    leaps++;
                    continue;
                }
            }
            if (runs) v += Clamp(way * (s.Top + .3f) + under - v, s.Run * Step);
            else v += Clamp(Clamp(Flat((stone ? s.Waits(on, p, t) : home) - p) * 4f, 2f) + under - v, Brakes * Step);
            p += v * Step;
            if (stone) p.y = s.Nearest(on, p, t, 0f).y;
            if (rng.NextDouble() < Step / 6) v += new Vector3(Noise(2f), 0f, Noise(2f));      // (a shove, every six seconds)
        }
    }

    // What takes a body where it is: the walls of water, what comes out of a trumpet.
    static string Hit(Stones s, Vector3 p, double air, double airs, double t)
    {
        if (s is DishStones) return RC.WallOff(p.x, p.z) < Swept ? air > 0 ? "swept by a wall in the air" : "swept by a wall" : null;
        if (!(s is TrumpetStones trumpets)) return null;
        float y = p.y;
        if (air > 0) { double q = airs - air - (Stones.Air - .369); y += (float)(.87 - 6.4 * q * q); }     // (as high as a leap goes: Stones.Rise)
        for (int k = 0; k < s.Count; k++)
            if (Math.Abs(p.z - RC.TrumpetZ(k)) < RC.TrumpetWide * .5 + .12 && y < RC.TrumpetTop(k) + .45 && y > RC.TrumpetTop(k) - .1 && RC.TrumpetUntil(t, trumpets.Seed, k) <= 0)
                return air > 0 ? "blown in the air" : "blown";
        return null;
    }
}
