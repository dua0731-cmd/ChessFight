using System.Collections.Generic;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snow that lies in the practice yard (R1159, YardSnow): soft drifts over PracticeYardLayout.SnowDrifts, worked out from
    /// where a point lies, so what is drawn and where a ball can be packed are the same thing. It has no collider: the pawns
    /// walk on the floor under it with their feet in the snow, and nothing about how they run or fall changes.
    /// </summary>
    static class YardSnowField
    {
        /// <summary>The drawn sheet's cells (m), and how many times as steep its rises and falls are lit as they are: in the yard's
        /// strong sun white hides them, and the snow looks like paper.</summary>
        const float Cell = 0.1f;
        internal const float Relief = 2f;
        /// <summary>The Cover its edge is at, and over how much more of it the snow rounds up to its height.</summary>
        const float Edge = 0.25f, Lip = 0.3f;

        /// <summary>How much of the snow lies at a point, 0 (none) .. 1.</summary>
        public static float Cover(float x, float z)
        {
            float wander = (Mathf.PerlinNoise(x * 0.55f + 31.7f, z * 0.55f + 12.3f) - 0.5f) * 0.34f
                         + (Mathf.PerlinNoise(x * 1.7f + 53.1f, z * 1.7f + 47f) - 0.5f) * 0.07f;
            float bare = 1f;
            foreach (var d in L.SnowDrifts)
            {
                float ex = (x - d.x) / d.z, ez = (z - d.y) / d.w;
                float far = Mathf.Sqrt(ex * ex + ez * ez) + wander;
                bare *= 1f - Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.62f, 1f, far));
            }
            return 1f - bare;
        }

        /// <summary>The snow's top over the floor (m; under 0 where there is none to see).</summary>
        public static float Height(float x, float z)
        {
            float inside = (Cover(x, z) - Edge) / Lip;
            float full = L.SnowDeep * (0.6f + 0.4f * Mathf.PerlinNoise(x * 0.9f + 48f, z * 0.9f + 71f));
            // Past its edge it goes straight on, down under the floor: where the two meet is then a smooth line, not steps of a cell.
            if (inside <= 0f) return 2f * inside * full;
            float up = Mathf.Min(inside, 1f);
            float lump = Mathf.PerlinNoise(x * 1.9f + 11f, z * 1.9f + 37f) - 0.5f, grain = Mathf.PerlinNoise(x * 3.1f + 90f, z * 3.1f + 19f) - 0.5f;
            return full * (1f - (1f - up) * (1f - up)) + (0.045f * lump + 0.02f * grain) * up;
        }

        /// <summary>Enough snow under a pair of feet at this height to pack a ball of.</summary>
        public static bool Enough(Vector3 feet) => Mathf.Abs(feet.y) < 0.6f && Cover(feet.x, feet.z) >= L.SnowEnough;

        /// <summary>The sheet drawn over one drift or a few that touch: everything of the snow between two corners (x, z).</summary>
        public static YardSnowSheet Sheet(string title, Vector2 from, Vector2 to)
        {
            int across = Mathf.CeilToInt((to.x - from.x) / Cell), along = Mathf.CeilToInt((to.y - from.y) / Cell);
            var height = new float[(across + 1) * (along + 1)];
            for (int j = 0; j <= along; j++)
                for (int i = 0; i <= across; i++) height[j * (across + 1) + i] = Height(from.x + i * Cell, from.y + j * Cell);
            return new YardSnowSheet(title, from, Cell, across, along, height);
        }

        /// <summary>The corners of the drifts that touch each other, one box a group (min x, min z, max x, max z).</summary>
        public static List<Vector4> Groups()
        {
            var boxes = new List<Vector4>();
            foreach (var d in L.SnowDrifts)
            {
                const float room = 1.15f;   // the edge wanders a little out
                var box = new Vector4(d.x - d.z * room, d.y - d.w * room, d.x + d.z * room, d.y + d.w * room);
                for (int i = 0; i < boxes.Count;)
                {
                    var b = boxes[i];
                    if (b.x > box.z || b.z < box.x || b.y > box.w || b.w < box.y) { i++; continue; }
                    box = new Vector4(Mathf.Min(b.x, box.x), Mathf.Min(b.y, box.y), Mathf.Max(b.z, box.z), Mathf.Max(b.w, box.w));
                    boxes.RemoveAt(i);
                    i = 0;
                }
                boxes.Add(box);
            }
            return boxes;
        }

        /// <summary>From the snow's white (left) to the blue of a hollow in it (right), a little grainy the other way: the picture on
        /// all of the snow that lies there, over its own colour (YardSnow.Snowy).</summary>
        public static Texture2D Tones()
        {
            const int n = 64;
            var white = new Color(0.965f, 0.965f, 0.965f);
            var hollow = new Color(0.56f, 0.64f, 0.8f);
            var px = new Color32[n * n];
            var dice = new System.Random(3);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[y * n + x] = Color.Lerp(white, hollow, x / (n - 1f)) * (0.97f + 0.04f * (float)dice.NextDouble());
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard snow", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Where on it, from left to right, snow so blue is (0 white .. 1).</summary>
        public static float OnTones(float blue) => 0.02f + 0.96f * blue;

        /// <summary>How blue the untouched snow is at a point: a few faint clouds in it, or it looks like paper.</summary>
        public static float Cloud(float x, float z) => 0.12f * Mathf.PerlinNoise(x * 2.1f + 5f, z * 2.1f + 9f) + 0.1f * Mathf.PerlinNoise(x * 4.4f + 31f, z * 4.4f + 77f);

        /// <summary>And how far up that picture it is there: its grain lies in waves over the snow, as the wind leaves them.</summary>
        public static float Ripple(float x, float z) => 0.25f * x + 0.6f * z + 0.6f * Mathf.PerlinNoise(x * 0.9f + 3f, z * 0.9f + 8f);
    }
}
