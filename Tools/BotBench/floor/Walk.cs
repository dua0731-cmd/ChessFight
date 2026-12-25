using System;
using System.Collections.Generic;
using System.Diagnostics;
using ChessFight.BotPlay;
using Go = ChessFight.BotPlay.MovingFloor.Go;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

// The moving floors walked over some thousand times without the game (Tools/BotBench/floors.py): a body is a point that takes time to
// get up to speed, leaps not quite as far as it meant to, slides on its belly after a dive, looks ten times a second and falls when
// there is no floor under it for a tenth of a second. The clock starts where the game's does, seconds since 1970: a round that is a
// float's third runs a minute out there.
static class Walk
{
    const double Clock = 1798176139.0;
    const float Step = .02f, Turns = 11f;             // s; m/s² it gets to speed with

    sealed class Course { public string Key; public MovingFloor Floor; public float X0, X1, Z0, Z1; public Func<double, float, float, bool> Struck; public Func<float, float, bool> Over; }

    static void Main(string[] a)
    {
        int bodies = int.Parse(a[1]);
        float top = float.Parse(a[2]), noise = float.Parse(a[3]);
        var all = new[]
        {
            new Course { Key = "shears", Floor = new ShearFloor(), X0 = -3f, X1 = 3f, Z0 = 84.2f, Z1 = 84.2f, Over = (x, z) => z > 119.4f },
            new Course { Key = "beam", Floor = new BeamFloor(), X0 = -12.3f, X1 = -11.2f, Z0 = 101.7f, Z1 = 104f, Struck = Tipped },
            new Course { Key = "skylight", Floor = new LouverFloor(), X0 = 11.2f, X1 = 12.3f, Z0 = 126.5f, Z1 = 129.5f },
        };
        bool any = false, bad = false;
        foreach (var c in all) if (a[0] == "all" || a[0] == c.Key) { any = true; bad |= Run(c, bodies, top, noise) > .1; }
        if (!any) Console.WriteLine("no such floor");
        Environment.Exit(any && !bad ? 0 : 1);
    }

    // The part of the bodies that fell or never came over.
    static double Run(Course c, int bodies, float top, float noise)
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
            int way = -1, last = -1;
            var how = Go.Stay;
            string end = null;
            for (; end == null; t += Step)
            {
                if (t - from > 80) { end = "never over"; break; }
                if (c.Struck != null && c.Struck(t, x, z)) { end = "struck, " + (air > 0 ? "in the air" : how.ToString()); break; }
                if (air > 0)
                {
                    x += vx * Step;
                    z += vz * Step;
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
                    if (dive > .76) off = f.Bare(t, x, z, .12f) ? off + Step : 0;
                    if (off > .1) end = "slid off";
                    if (dive >= MovingFloor.ThrowUp) { vx = 2.2f * mx; vz = 2.2f * mz; dive = -1; }
                    continue;
                }
                f.Carry(t, x, z, out float cx, out float cz);
                if (c.Over != null ? c.Over(x, z) : f.Over(x, z)) break;
                if (t >= next)
                {
                    next = t + .1 + rng.NextDouble() * .05;
                    if (f.Next(t, x, z, vx, vz, null, 0, last, 0f, out how, out way, out float far) > 1e8f) f.Save(t, x, z, out how, out way, out far);
                    if (how == Go.Run) last = way;
                    if (how == Go.Hop || how == Go.Throw)
                    {
                        MovingFloor.Way(way, out float dx, out float dz);
                        double more = 1 + noise * (rng.NextDouble() * 2 - 1), turn = noise * .5 * (rng.NextDouble() * 2 - 1);
                        if (how == Go.Throw)
                        {
                            dives++;
                            dive = 0;
                            reach = Math.Atan2(dx, dz) + turn;
                            scale = (float)more;
                            bx = cx;
                            bz = cz;
                            continue;
                        }
                        leaps++;
                        air = .69;
                        far = far < 1.9f ? 1.8f : 2f;       // (what the bots' leaps came to, whatever they were meant to: 1.85 and 1.97 m, 12-25)
                        vx = (float)((dx * Math.Cos(turn) - dz * Math.Sin(turn)) * far * more / air) + cx;
                        vz = (float)((dx * Math.Sin(turn) + dz * Math.Cos(turn)) * far * more / air) + cz;
                        continue;
                    }
                }
                MovingFloor.Way(how == Go.Run ? way : -1, out float wx, out float wz);
                float ox = wx * top - vx, oz = wz * top - vz, o = (float)Math.Sqrt(ox * ox + oz * oz);
                if (o > Turns * Step) { ox *= Turns * Step / o; oz *= Turns * Step / o; }
                vx += ox;
                vz += oz;
                x += (vx + cx) * Step;
                z += (vz + cz) * Step;
                off = f.Bare(t, x, z, .12f) ? off + Step : 0;
                if (off == 0) down = false;
                if (off > .1) end = down ? "came down beside it" : "off an edge";
            }
            if (end == null) { over++; sum += t - from; worst = Math.Max(worst, t - from); continue; }
            fell++;
            why.TryGetValue(end, out int n);
            why[end] = n + 1;
        }
        Console.WriteLine($"{c.Key}: reckoned in {ms} ms; {over} of {bodies} over, {sum / Math.Max(1, over):0.0} s in the middle of all, worst {worst:0.0}; {leaps} leaps, {dives} dives with a jump; {100.0 * fell / bodies:0.0} % fell or stayed");
        foreach (var p in why) Console.WriteLine("    " + p.Value + " " + p.Key);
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
}
