using System.Collections.Generic;
using UnityEngine;
using ChessFight.Gameplay;
using B = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.PawnRush
{
    // The super jumps, seen (R1122, 2026-12-30, the user: "슈퍼 점프 나오는 연출이랑 예고를 좀 더 다듬어줘"). For Glow s before a throw the melt comes up
    // under the grate - light in the pit, between the bars, over the rim - and steam creeps out; the grate rattles harder and harder; in the
    // last InFor s it is all drawn in, and then it blows: a ring of light and a roll of steam over the floor, the column out of the whole
    // pit, the grate thrown up and down again. All of it is AlchemyJump.shader's one draw, from the numbers here; pictures only.
    // The landing's four circles (7) show the very same thing whatever they will do; on the lid the ones that carry glow in full.
    public sealed partial class AlchemyDevices
    {
        public const float Glow = 1.7f, InFor = .2f;
        const float Dim = .45f;                                          // how far the lid's other circles come
        static readonly int JumpsId = Shader.PropertyToID("_AlchemyJumps");
        readonly Vector4[] warns = new Vector4[Circles];                 // s since the last throw, how far the warning is, how strong that throw, how far drawn in
        readonly Transform[] grates = new Transform[Circles];
        readonly Vector3[] gratesAt = new Vector3[Circles];

        public Vector4 Warning(int k) => warns[k];
        public Transform Grate(int k) => grates[k];
        public static Color Metal(int k) => Tint(k);
        public static Vector3 Circle(int k) => CircleAt(k);

        void FindGrates(RoyalAlchemyLabDressing d)
        {
            for (int k = 0; k < Circles; k++)
                if (d.Placed.TryGetValue(k < 8 ? "Grate" + (k + 1) : "SmallGrate" + (k - 7), out grates[k]) && grates[k] != null) gratesAt[k] = grates[k].localPosition;
        }

        void Warn(int k, double time)
        {
            var j = jumps[k];
            warns[k] = new Vector4(99f, 0f, 0f, 0f);
            if (j == null) return;
            double s = T.SinceFire(j.Period, j.Phase, time), before = j.Period - s;
            bool low = j.Spent || j.WeakAt != null && j.WeakOn(j.NextFire(time) - 1);
            bool lid = j.Tell > 0f, shows = lid && !j.WeakOn(j.NextFire(time));
            float glow = lid ? j.Tell : Glow, far = Mathf.Clamp01(1f - (float)(before / glow)), drawn = Mathf.SmoothStep(0f, 1f, 1f - (float)(before / InFor));
            if (lid && !shows) { far = Mathf.Min(far, Dim); drawn *= Dim; }
            warns[k] = new Vector4((float)s, far, low ? .55f : 1f, drawn);
            if (grates[k] == null) return;
            // rattles (never under the floor), then thrown up by the burst
            float t = (float)s, b = (float)before, shake = far * far * (1f - .8f * drawn);
            float up = .014f * shake * (.5f + .5f * Mathf.Sin(b * 71f)) + .06f * (low ? .55f : 1f) * Mathf.Clamp01(t / .03f) * Mathf.Exp(-t * 9f) * Mathf.Abs(Mathf.Cos(t * 16f));
            grates[k].localPosition = gratesAt[k] + Vector3.up * (t < 1f || far > 0f ? up : 0f);
        }

        static Mesh JumpMesh(System.Random chance, bool weak)
        {
            var m = new Points();
            for (int k = 0; k < Circles; k++)
            {
                float seed = (float)chance.NextDouble();
                var own = new Vector4(CircleR(k), seed, 0f, 0f);
                Color metal = Tint(k);
                void Piece(int kind, int rows, int round)
                {
                    int first = m.At.Count;
                    for (int r = 0; r <= rows; r++)
                        for (int i = 0; i <= round; i++) m.Add(CircleAt(k), Vector3.up, metal, new Vector4(i / (float)round, r / (float)rows, kind, k), own);
                    m.Weave(first, rows + 1, round);
                }
                Piece(0, 4, 24);                                         // the pit's melt
                Piece(1, 5, 40);                                         // its light on the floor, the ring that runs out
                Piece(2, 3, 32);                                         // its light between the bars
                Piece(3, 10, weak ? 24 : 36);                            // the steam that creeps out and rolls away
                Piece(4, 18, 24);                                        // the column
                if (!weak) Piece(5, 14, 18);                             // its core
            }
            return m.Make(Hall, 2);
        }
    }
}
