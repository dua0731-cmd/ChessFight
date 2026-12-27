// The giraffes' own sums (RoyalMenagerieTimes.Giraffes.cs / .GiraffeRig.cs) run outside Unity on the elephant bench's
// stand-in: held (the lowered pose their solid parts are cut in), film (every bone, frame by frame, for Blender), look (the
// speeds, the bends from joint to joint, what jumps).
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public static partial class RoyalMenagerieTimes
    {
        public const float L2 = 8.8f;
        public static Vector3 P(float bearing, float r, float y = 0f)
        {
            float a = bearing * Mathf.Deg2Rad;
            return new Vector3(r * Mathf.Sin(a), y, CZ + r * Mathf.Cos(a));
        }
    }
}

static class Bench
{
    static string F(float v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
    static string R(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    static int Main(string[] a)
    {
        if (a[0] == "held")
        {
            var h = T.GirHeld;
            File.WriteAllText(a[1], "{" + string.Join(",\n", T.GirBone.Select((n, b) => "\"" + n + "\": [" + string.Join(", ",
                new[] { h.Turn[b].x, h.Turn[b].y, h.Turn[b].z, h.Turn[b].w, h.At[b].x, h.At[b].y, h.At[b].z }.Select(F)) + "]")) + "}\n");
            return 0;
        }
        if (a[0] == "film")     // film <out.bin> <giraffe> <from s> <seconds> <fps>
        {
            int who = int.Parse(a[2]);
            double from = double.Parse(a[3]), fps = double.Parse(a[5]);
            int count = (int)Math.Round(double.Parse(a[4]) * fps);
            using var w = new BinaryWriter(File.Create(a[1]));
            w.Write(count);
            w.Write(T.GirBones);
            for (int k = 0; k < count; k++)
            {
                var p = T.GirPoseAt(who, from + k / fps);
                w.Write(p.Breath);
                for (int b = 0; b < T.GirBones; b++)
                    foreach (float v in new[] { p.Turn[b].x, p.Turn[b].y, p.Turn[b].z, p.Turn[b].w, p.At[b].x, p.At[b].y, p.At[b].z }) w.Write(v);
            }
            return 0;
        }
        if (a[0] == "mouth")    // the head's solid points and its lips against the rack's hay (- : in it), over 60 cycles
        {
            for (int i = 0; i < 2; i++)
            {
                float wall = T.PenSpan(i) - T.GirStand - T.GirDeck(i), top = T.L2 - T.PenFloor;
                var line = T.GirRack;
                // height over the rack's top line (its first three points), or off its front
                float Over(Vector3 q)
                {
                    float o = wall - q.z, y = q.y - top;
                    if (o < 0f || o > line[2].x || Mathf.Abs(q.x) > T.GirRackW * .5f) return 9f;
                    var (l0, l1) = o < line[1].x ? (line[0], line[1]) : (line[1], line[2]);
                    return (y - Mathf.Lerp(l0.y, l1.y, (o - l0.x) / (l1.x - l0.x))) * .643f;
                }
                float deepest = 9f, wallMost = 9f, lipsBite = 9f, lipsFar = -9f; float at = 0f; Vector3 lipsAt = default, low = Vector3.one * 99f;
                for (int c = 0; c < 60; c++)
                {
                    float lips = 9f;
                    for (float u = 0f; u < T.GirCycle; u += .02f)
                    {
                        double t = (c - T.GirOff[i] / T.GirCycle + 2) * T.GirCycle + u;
                        var q = T.GirPoseAt(i, t);
                        float uu = T.GirPhase(i, t, out _);
                        foreach (var part in T.GirParts)
                            if (part.Bone == T.GirHead)
                                foreach (var pt in part.Points)
                                {
                                    var w = q.Of(part.Bone, pt);
                                    float o = Over(w);
                                    if (o < deepest) { deepest = o; at = uu; }
                                    if (w.y < top) wallMost = Mathf.Min(wallMost, wall - w.z);
                                }
                        var tip = q.Of(T.GirJaw, T.GirLips);
                        if (uu < T.GirDown - .5f && tip.y < low.y) low = tip;
                        if (uu < T.GirDown - .5f && Over(tip) < lips) { lips = Over(tip); lipsAt = tip; }
                    }
                    lipsBite = Mathf.Min(lipsBite, lips);
                    lipsFar = Mathf.Max(lipsFar, lips);
                }
                Console.WriteLine("giraffe " + i + ": its lips' nearest to the hay each cycle " + F(lipsBite) + " .. " + F(lipsFar) + " m (at " + lipsAt.ToString("0.00") + ", as it bites at " + low.ToString("0.00") + ", the wall at " + F(wall) + ", the edge " + F(top)
                                  + " up); a solid point of its head deepest " + F(deepest) + " m at " + F(at) + " s; below the edge no nearer the wall than " + F(wallMost) + " m");
            }
            return 0;
        }
        for (int i = 0; i < 2; i++)
            Console.WriteLine("giraffe " + i + ": at " + T.GirAt(i).ToString("0.00") + ", the pen " + F(T.PenSpan(i)) + " m across, the stand " + F(T.GirDeck(i)) + " m, the nose to it "
                              + F(T.PenSpan(i) - T.GirStand - T.GirNose - T.GirDeck(i)) + " m; its walk's end " + F(T.GirTopUp(T.GirWalkEnd) + T.PenFloor) + " m up");
        const double dt = 1.0 / 120;
        foreach (double origin in new[] { 0.0, 1.7663e9 })
            for (int i = 0; i < 2; i++)
            {
                int bones = T.GirBones;
                var speed = new float[bones]; var spin = new float[bones]; var kick = new float[bones]; var at = new float[bones]; var spinAt = new float[bones];
                float bend = 0f, slip = 0f, neckBend = 0f; string bendAt = "";
                Vector3[] p1 = null, p2 = null; Quaternion[] r1 = null;
                int n = (int)(T.GirCycle * (origin > 0 ? 20 : 100) / dt);
                for (int k = 0; k < n; k++)
                {
                    double t = origin + k * dt;
                    var q = T.GirPoseAt(i, t);
                    float u = T.GirPhase(i, t, out _);
                    var end = new Vector3[bones];
                    for (int b = 0; b < bones; b++) end[b] = q.At[b] + q.Turn[b] * (b == T.GirHead ? T.GirLips - T.GirRest[b] : new Vector3(.1f, .3f, .1f));
                    if (p2 != null)
                        for (int b = 0; b < bones; b++)
                        {
                            speed[b] = Mathf.Max(speed[b], (end[b] - p1[b]).magnitude / (float)dt);
                            float s = Quaternion.Angle(r1[b], q.Turn[b]) / (float)dt;
                            if (s > spin[b]) { spin[b] = s; spinAt[b] = u; }
                            float kk = ((end[b] - p1[b]) - (p1[b] - p2[b])).magnitude / (float)(dt * dt);
                            if (kk > kick[b]) { kick[b] = kk; at[b] = u; }
                        }
                    p2 = p1; p1 = end; r1 = (Quaternion[])q.Turn.Clone();
                    // the bend of the neck itself: from one bone's line to the next (over its rest bend)
                    for (int j = T.GirNeck; j < T.GirHead; j++)
                    {
                        float g = Quaternion.Angle(q.Turn[j], q.Turn[j + 1]);
                        if (g > bend) { bend = g; bendAt = T.GirBone[j] + " at " + F(u); }
                        if (j < T.GirNeck + 6)
                        {
                            Vector3 l0 = q.At[j + 1] - q.At[j], l1 = q.At[j + 2] - q.At[j + 1];
                            neckBend = Mathf.Max(neckBend, Vector3.Angle(l0, l1));
                        }
                    }
                    slip = Mathf.Max(slip, Mathf.Max((q.At[T.GirFingerL] - T.GirRest[T.GirFingerL]).magnitude, (q.At[T.GirFingerR] - T.GirRest[T.GirFingerR]).magnitude));
                }
                Console.WriteLine("giraffe " + i + (origin > 0 ? " (a clock of Unix seconds)" : "") + ": one neck joint against the next turned " + R(bend) + " deg at most (" + bendAt
                                  + "), the neck's own line at most " + R(neckBend) + " deg at a joint, forehooves off their places " + F(slip) + " m");
                if (origin > 0 && i > 0) continue;
                foreach (int b in new[] { T.GirHips, T.GirSpine + 2, T.GirNeck, T.GirNeck + 3, T.GirNeck + 6, T.GirHead, T.GirJaw, T.GirEarL, T.GirTail, T.GirTail + 4, T.GirUpperarmL, T.GirForearmL, T.GirThighL, T.GirShinL, T.GirFootL })
                    Console.WriteLine("   " + T.GirBone[b].PadRight(11) + R(speed[b]).PadLeft(7) + " m/s" + R(spin[b]).PadLeft(8) + " deg/s at " + R(spinAt[b]).PadLeft(4) + R(kick[b]).PadLeft(8) + " m/s2 at " + R(at[b]));
            }
        return 0;
    }
}
