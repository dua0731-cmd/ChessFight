using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using ChessFight.BotPlay;
using Go = ChessFight.BotPlay.MovingFloor.Go;
using RC = ChessFight.Network.RoyalChapelRules;
using Lab = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using LT = ChessFight.PawnRush.RoyalAlchemyLabTimes;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

// The moving floors walked over some thousand times without the game (Tools/BotBench/floors.py): a body is a point that takes time to
// get up to speed, dives and leaps wide only out of a run (RoutePilot.Floors.cs), not quite as far as it meant to, slides on its belly
// after a dive, looks ten times a second, is shoved now and then as among eleven others, and falls when there is no floor under it for
// a tenth of a second. The clock starts where the game's does, seconds since 1970: a round that is a float's third runs a minute out
// there.
static class Walk
{
    const double Clock = 1798176139.0;
    const float Step = .02f, Turns = 11f;             // s; m/s² it gets to speed with
    const float Shove = 1.5f;                         // m/s a shove gives it, half of that more or less

    sealed class Course { public string Key; public MovingFloor Floor; public float X0, X1, Z0, Z1; public Func<double, float, float, bool> Struck, InTheWay; public Func<float, float, bool> Over; }

    static void Main(string[] a)
    {
        int bodies = int.Parse(a[1]);
        float top = float.Parse(a[2]), noise = float.Parse(a[3]), shoves = float.Parse(a[4]);
        var all = new[]
        {
            new Course { Key = "shears", Floor = new ShearFloor(), X0 = -3f, X1 = 3f, Z0 = 84.2f, Z1 = 84.2f, Over = (x, z) => z > 119.4f },
            new Course { Key = "beam", Floor = new BeamFloor(), X0 = -12.3f, X1 = -11.2f, Z0 = 101.7f, Z1 = 104f, Struck = Tipped, InTheWay = Rising },
            new Course { Key = "skylight", Floor = new LouverFloor(), X0 = 11.2f, X1 = 12.3f, Z0 = 126.5f, Z1 = 129.5f },
            new Course { Key = "stem", Floor = new StemFloor(), X0 = -1.5f, X1 = 1.5f, Z0 = 6.4f, Z1 = 7.2f },
            new Course { Key = "joints", Floor = new JointFloor(), X0 = .9f, X1 = 1.7f, Z0 = -5.2f, Z1 = -4.6f },
            new Course { Key = "pots", Floor = new PotFloor(), X0 = 26.6f, X1 = 27.4f, Z0 = 47.4f, Z1 = 48.4f, Struck = Foamed },
        };
        bool any = false, bad = false;
        if (a[0] == "light" || a[0] == "all") all = all.Concat(Lights()).ToArray();
        foreach (var c in all) if (a[0] == "all" || c.Key.StartsWith(a[0])) { any = true; bad |= Run(c, bodies, top, noise, shoves) > .1; }
        if (!any) Console.WriteLine("no such floor");
        Environment.Exit(any && !bad ? 0 : 1);
    }

    // The chapel's bridge of light: every pattern of its wheel's shutters, turning either way.
    static IEnumerable<Course> Lights()
    {
        var had = new HashSet<string>();
        for (int seed = 1; had.Count < 2 * RC.PatternCount; seed++)
        {
            string key = "light " + RC.ShutterPattern(seed) + (RC.ShutterWay(seed) > 0 ? " north" : " south");
            if (had.Add(key)) yield return new Course { Key = key, Floor = new LightFloor(seed), X0 = -4.6f, X1 = -3.8f, Z0 = .8f, Z1 = 1.8f };
        }
    }

    // The alchemy lab's own rule (PotStill).
    static bool Foamed(double t, float x, float z)
    {
        for (int k = 0; k < Lab.PotsDeg.Length; k++)
        {
            double a = Lab.PotsDeg[k] * Math.PI / 180, dx = x - Lab.EastT.x - Lab.PotR * Math.Cos(a), dz = z - Lab.EastT.y - Lab.PotR * Math.Sin(a);
            float rim = LT.FoamReach * LT.FoamStretch((float)dx, (float)dz, (float)(Lab.PotR * Math.Cos(a)), (float)(Lab.PotR * Math.Sin(a)), Lab.TowerR);   // on to the rim
            if (LT.Foaming(k, t) && dx * dx + dz * dz < rim * rim) return true;
        }
        return false;
    }

    // The part of the bodies that fell or never came over.
    static double Run(Course c, int bodies, float top, float noise, float shoves)
    {
        var f = c.Floor;
        var watch = Stopwatch.StartNew();
        f.Reckon();
        long ms = watch.ElapsedMilliseconds;
        var rng = new Random(5);
        var why = new SortedDictionary<string, int>();
        double sum = 0, worst = 0;
        int over = 0, fell = 0, leaps = 0, dives = 0;
        for (int g = 0; g < bodies; g++)
        {
            double t = Clock + rng.NextDouble() * 100, from = t, next = 0, air = 0, off = 0, dive = -1, reach = 0;
            float x = c.X0 + (float)rng.NextDouble() * (c.X1 - c.X0), z = c.Z0 + (float)rng.NextDouble() * (c.Z1 - c.Z0), vx = 0, vz = 0;
            float scale = 1f, bx = 0f, bz = 0f;
            bool down = false;
            int way = -1;
            var how = Go.Stay;
            float far = 0f;
            bool doomed = false;
            string end = null, at = "";
            for (; end == null; t += Step)
            {
                if (t - from > 80) { end = "never over"; break; }
                if (c.Struck != null && c.Struck(t, x, z)) { end = "struck, " + (air > 0 ? "in the air" : dive >= 0 ? "diving" : how + (doomed ? ", no way on" : "")); break; }
                if (air > 0)
                {
                    x += vx * Step;
                    z += vz * Step;
                    if (c.InTheWay != null && c.InTheWay(t, x, z)) { end = "leapt against something"; break; }
                    if ((air -= Step) > 0) continue;
                    vx = vz = 0;
                    down = true;
                    off = 0;
                    continue;
                }
                if (dive >= 0)
                {
                    // (in the air, down after three quarters of a second and sliding, up after 1.3 s with some way on it yet)
                    double was = Along(dive), now = Along(dive += Step);
                    float mx = (float)Math.Sin(reach) * scale, mz = (float)Math.Cos(reach) * scale;
                    x += (float)(now - was) * mx + bx * Step;
                    z += (float)(now - was) * mz + bz * Step;
                    if (dive < 1.1 && c.InTheWay != null && c.InTheWay(t, x, z)) { end = "dived against something"; break; }
                    if (dive > .76) off = f.Bare(t, x, z, .12f) ? off + Step : 0;
                    if (off > .1) end = "slid off";
                    if (dive >= MovingFloor.ThrowUp) { vx = 2.2f * mx; vz = 2.2f * mz; dive = -1; }
                    continue;
                }
                f.Carry(t, x, z, out float cx, out float cz);
                if (c.Over != null ? c.Over(x, z) : f.Over(x, z)) break;
                if (shoves > 0 && rng.NextDouble() < Step / shoves)
                {
                    double to = rng.NextDouble() * 2 * Math.PI, hard = Shove * (.5 + rng.NextDouble());
                    vx += (float)(Math.Sin(to) * hard);
                    vz += (float)(Math.Cos(to) * hard);
                }
                if (t >= next)
                {
                    next = t + .08 + rng.NextDouble() * .04;
                    doomed = f.Next(t, x, z, vx, vz, top, null, 0, how == Go.Run ? way : -1, 0f, null, out how, out way, out far) > 1e8f;
                    if (doomed) f.Save(t, x, z, vx, vz, out how, out way, out far);
                }
                if (how == Go.Hop || how == Go.Throw)
                {
                    MovingFloor.Way(way, out float dx, out float dz);
                    float along = vx * dx + vz * dz;
                    if (along >= (how == Go.Throw ? MovingFloor.ThrowRun : far < MovingFloor.HopFar || doomed ? MovingFloor.HopRun : MovingFloor.HopSprint))
                    {
                        double more = 1 + noise * (rng.NextDouble() * 2 - 1), turn = noise * .5 * (rng.NextDouble() * 2 - 1);
                        next = 0;
                        if (how == Go.Throw)
                        {
                            dives++;
                            dive = 0;
                            reach = Math.Atan2(dx, dz) + turn;
                            scale = (float)more;
                            bx = cx;
                            bz = cz;
                        }
                        else
                        {
                            leaps++;
                            air = .69;
                            far = along < 2f ? 1.9f : 2.1f;       // (as measured of the bots' own, 12-25)
                            vx = (float)((dx * Math.Cos(turn) - dz * Math.Sin(turn)) * far * more / air) + cx;
                            vz = (float)((dx * Math.Sin(turn) + dz * Math.Cos(turn)) * far * more / air) + cz;
                        }
                        how = Go.Stay;
                        continue;
                    }
                }
                MovingFloor.Way(how == Go.Stay ? -1 : way, out float wx, out float wz);
                float ox = wx * top - vx, oz = wz * top - vz, o = (float)Math.Sqrt(ox * ox + oz * oz);
                if (o > Turns * Step) { ox *= Turns * Step / o; oz *= Turns * Step / o; }
                vx += ox;
                vz += oz;
                x += (vx + cx) * Step;
                z += (vz + cz) * Step;
                if (!f.Bare(t, x, z, .12f)) off = 0;
                else
                {
                    if (off == 0)
                    {
                        MovingFloor.Way(way, out float ex, out float ez);
                        at = how + (how == Go.Hop ? " " + far.ToString("0.0#") + " m" : "") + ", " + Math.Round(vx * ex + vz * ez) + " m/s that way" + (doomed ? ", no way on" : "");
                    }
                    off += Step;
                }
                if (off == 0) down = false;
                if (off > .1) end = down ? "came down beside it" : "off an edge: " + at;
            }
            if (end == null) { over++; sum += t - from; worst = Math.Max(worst, t - from); continue; }
            fell++;
            why.TryGetValue(end, out int n);
            why[end] = n + 1;
        }
        Console.WriteLine($"{c.Key}: reckoned in {ms} ms; {over} of {bodies} over, {sum / Math.Max(1, over):0.0} s in the middle of all, worst {worst:0.0}; {leaps} leaps, {dives} dives with a jump; {100.0 * fell / bodies:0.0} % fell or stayed");
        foreach (var p in why.OrderByDescending(p => p.Value).Take(8)) Console.WriteLine("    " + p.Value + " " + p.Key);
        return fell / (double)bodies;
    }

    // How far a dive with a jump is after so many seconds (m).
    static double Along(double s)
    {
        double at = 0, m = 0;
        for (int i = 0; i < MovingFloor.ThrowAt.Length; i++)
        {
            if (s < MovingFloor.ThrowAt[i]) return m + (MovingFloor.ThrowM[i] - m) * (s - at) / (MovingFloor.ThrowAt[i] - at);
            at = MovingFloor.ThrowAt[i];
            m = MovingFloor.ThrowM[i];
        }
        return m + 2.2 * (s - at);
    }

    // The frame beam's own rule (BeamBoards.Tip): whoever is on a board as it starts to rise, or in the air over it, is thrown off.
    static bool Tipped(double t, float x, float z)
    {
        const float Body = .4f;
        float l = T.BridgeL, wx = 20f / l, wz = 6f / l, board = l / T.Slots, along = x * wx + (z - 107f) * wz + l * .5f, aside = x * wz - (z - 107f) * wx;
        if (Math.Abs(aside) > 1.1f + Body) return false;
        for (int c = 0; c < T.Crews; c++)
        {
            T.Crew(c, t, out int step, out float r);
            if (r < T.BoardWarn || r >= T.BoardWarn + Step) continue;
            int j = T.Source(step);
            if (along > j * board - .05f - Body && along < (j + 1) * board + .05f + Body) return true;
        }
        return false;
    }

    // A board on its way up stands in the way of whoever flies over its place (BeamBoard: .7 m, its near side down).
    static bool Rising(double t, float x, float z)
    {
        const float Body = .3f;
        float l = T.BridgeL, wx = 20f / l, wz = 6f / l, board = l / T.Slots, along = x * wx + (z - 107f) * wz + l * .5f, aside = x * wz - (z - 107f) * wx;
        if (Math.Abs(aside) > .9f + Body) return false;
        for (int c = 0; c < T.Crews; c++)
        {
            T.Crew(c, t, out int step, out float r);
            if (r < T.BoardWarn + .1f || r >= T.BoardWarn + T.BoardLift) continue;
            int j = T.Source(step);
            if (along > j * board - Body && along < (j + 1) * board + Body) return true;
        }
        return false;
    }
}
