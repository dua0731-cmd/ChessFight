// The crabs' feet as people come through (crab_bench.py feet): the game's own CrabMotion.Feet, over the walk clips' joints
// (legs.bin, out of RM_A_Crab.fbx) in place of its model. Read as the Play check's P16e reads it.
using System; using System.Collections.Generic; using System.IO; using ChessFight.PawnRush; using UnityEngine; using T = ChessFight.PawnRush.RoyalMenagerieTimes;
namespace ChessFight.PawnRush
{
    sealed partial class CrabMotion : Component
    {
        const double CheckShift = 0.0; const bool CheckQuiet = false, placed = true;
        BeachCrab crab; static float[] joints; readonly Vector3[] stood = new Vector3[8]; readonly bool[] down = new bool[8];
        public static int Frames, Few, Least; public static float Slid; public static string SlidAt = "", FewAt = ""; public static readonly int[] Stands = new int[9];

        public static void Load(string file)
        {
            var b = File.ReadAllBytes(file); joints = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, joints, 0, b.Length); Least = 9; Frames = Few = 0; Slid = 0f; Array.Clear(Stands, 0, 9);
        }
        public static CrabMotion Of(BeachCrab c)
        {
            var hung = new GameObject("model"); hung.transform.parent = c.transform; var m = hung.AddComponent<CrabMotion>(); m.crab = c; m.legs = new Transform[8, 5];
            for (int i = 0; i < 8; i++) { for (int j = 0; j < 5; j++) m.legs[i, j] = new GameObject("leg").transform; m.legLong[i] = joints[4 * 301 * 8 * 5 * 3 + i]; }
            return m;
        }
        static bool Whole(int i) => true;
        Vector3 Joint(double t, int i, int j)
        {
            double f = Math.Min(T.Mod(t, T.CrabCycle) * 30.0, 299.999); int k = (int)f; float s = (float)(f - k); int a = (((crab.Index * 301 + k) * 8 + i) * 5 + j) * 3, b = a + 8 * 5 * 3;
            return Vector3.Lerp(new Vector3(joints[a], joints[a + 1], joints[a + 2]), new Vector3(joints[b], joints[b + 1], joints[b + 2]), s);
        }

        public void Frame(double t)
        {
            bool grip = crab.Does != BeachCrab.Act.Walk; float yaw = crab.YawAt(t); Vector3 lunge = grip ? crab.LungeAt(t) : Vector3.zero, file = crab.FileAt(t), at = crab.StepAt(t) + lunge;
            for (int i = 0; i < 8; i++) for (int j = 0; j < 5; j += 4) legs[i, j].position = file + at + CrabGrip.Turned(Joint(t, i, j), yaw);
            ClipFeet(t, yaw, lunge); bool on = Feet(t); Vector3 along = new Vector3(0f, 0f, T.CrabShift(t)); int stands = 0;
            bool acts = grip || crab.Catch != null && t < crab.Catch.BackAt + .2;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = on || yaw != 0f || at != Vector3.zero ? own[i] ? footAt[i] : footClip[i] + footNow[i] + along : legs[i, 4].position - file + along, hip = legs[i, 0].position - file + along, way = p - hip;
                if (way.magnitude > legLong[i]) p = hip + way * (legLong[i] / way.magnitude);   // (as far as its leg goes)
                bool was = down[i]; down[i] = p.y <= .01f; if (!down[i]) continue;
                stands++; if (!was) { stood[i] = p; continue; }
                p.y = stood[i].y; float slid = (p - stood[i]).magnitude; if (slid > Slid) { Slid = slid; SlidAt = $"crab {crab.Index} leg {i} {crab.Does}"; }
            }
            Frames++; Stands[stands]++;
            if (stands < Least) { Least = stands; FewAt = $"crab {crab.Index} {(acts ? crab.Does + " " + (t - crab.DoesAt).ToString("0.00") + " s in" : "walking")}, off its file {crab.StepAt(t)} turned {yaw:0.0}, own {string.Join("", Array.ConvertAll(own, x => x ? "o" : "."))} up {string.Join("", Array.ConvertAll(steps, x => x ? "s" : "."))} walk {string.Join("", Array.ConvertAll(inAir, x => x > 0f ? "u" : "."))}"; }
            if (stands < 2 && Few++ < 6) Console.WriteLine($"   {stands} feet: group clock {t:0.000} crab {crab.Index} {crab.Does} {t - crab.DoesAt:0.00} s in, off {crab.StepAt(t)} yaw {yaw:0.0}; own {string.Join("", Array.ConvertAll(own, x => x ? "o" : "."))} up {string.Join("", Array.ConvertAll(steps, x => x ? "s" : "."))} walk {string.Join("", Array.ConvertAll(inAir, x => x > 0f ? "u" : "."))} walks {WalksAt(t)}");
        }
        public static string Text() { string s = $"{Frames} frames of a crab: feet on the sand"; for (int i = 0; i < 9; i++) if (Stands[i] > 0) s += $" {i}: {100.0 * Stands[i] / Frames:0.###} %"; return s + $"; at the least {Least} ({FewAt}); a standing one along the sand at most {Slid:0.000} m ({SlidAt})"; }
    }
}
