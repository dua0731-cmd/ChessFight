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
        const float Cell = 0.15f;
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
            var number = new int[height.Length];
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var spots = new List<Vector2>();
            var tris = new List<int>();
            int Point(int i, int j)
            {
                int k = j * (across + 1) + i;
                if (number[k] > 0) return number[k] - 1;
                float x = from.x + i * Cell, z = from.y + j * Cell;
                points.Add(new Vector3(x, height[k], z));
                float west = height[i > 0 ? k - 1 : k], east = height[i < across ? k + 1 : k];
                float south = height[j > 0 ? k - across - 1 : k], north = height[j < along ? k + across + 1 : k];
                normals.Add(new Vector3((west - east) * Relief, 2f * Cell, (south - north) * Relief).normalized);
                spots.Add(new Vector2(x, z) * 0.35f);
                number[k] = points.Count;
                return points.Count - 1;
            }
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int k = j * (across + 1) + i;
                    if (Mathf.Max(Mathf.Max(height[k], height[k + 1]), Mathf.Max(height[k + across + 1], height[k + across + 2])) <= 0f) continue;   // all under the floor
                    int a = Point(i, j), b = Point(i, j + 1), c = Point(i + 1, j + 1), d = Point(i + 1, j);
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            var mesh = new Mesh { name = title };
            if (points.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, spots);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.MarkDynamic();   // tracks (YardSnowSheet)
            return new YardSnowSheet(mesh, from, Cell, across, along, height, number, points, normals);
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

        /// <summary>A fine grain, over the snow's own colour (YardSnow.Snowy).</summary>
        public static Texture2D Grain()
        {
            const int n = 128;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Over its own edge again: the picture repeats.
                    float u = x / (float)n, v = y / (float)n;
                    float a = Tiled(u, v, 6f), b = Tiled(u, v, 23f);
                    float light = 0.93f + 0.05f * a + 0.035f * b;
                    px[y * n + x] = new Color(light, light, light);
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard snow", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        static float Tiled(float u, float v, float times)
        {
            float N(float x, float y) => Mathf.PerlinNoise(x * times + 7f, y * times + 3f);
            return Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1f, v), u), Mathf.Lerp(N(u, v - 1f), N(u - 1f, v - 1f), u), v) * 2f - 1f;
        }
    }
}
