using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227: the built walls' stone for real (PawnRushKitWall.RealLook): dressed blocks laid in courses, each its own tone, worn
    /// along its edges, pitted and stained, the joints sunk between them - limestone for the white team, basalt for the black
    /// (R996), the light and shade of the relief painted in. A thread of light along the foot says whose it is on this
    /// screen. One metre to a repeat, as the wall's own bricks are laid.
    /// </summary>
    public static class PawnRushRealStone
    {
        static readonly Material[] walls = new Material[4], bands = new Material[3];
        static readonly Texture2D[] textures = new Texture2D[2];

        /// <summary>A wall's stone; <paramref name="clear"/>: half see-through to its own side, as the bricks are.</summary>
        public static Material Wall(bool black, bool clear)
        {
            int i = (black ? 1 : 0) + (clear ? 2 : 0);
            if (walls[i] != null) return walls[i];
            var tex = Texture(black);
            var m = LitMaterials.NewLit(Color.white, 0.18f);
            m.name = (black ? "Real basalt" : "Real limestone") + (clear ? " (own side)" : "");
            m.hideFlags = HideFlags.HideAndDontSave;
            m.SetTexture("_BaseMap", tex);
            // (As the bricks: a side turned from the sun is not left black.)
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * (black ? 0.2f : 0.07f));
            if (clear)
            {
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.86f));
                LitMaterials.MakeTransparent(m);
                m.SetShaderPassEnabled("ShadowCaster", true);   // (stone, seen through or not)
            }
            return walls[i] = m;
        }

        /// <summary>The metal let in along its foot in the old band's colours: its team's (silver 0, gold 1), red (2) to the side it
        /// walls in.</summary>
        public static Material Band(int i)
        {
            if (bands[i] != null) return bands[i];
            var m = i == 2 ? LitMaterials.NewUnlit(new Color(0.94f, 0.28f, 0.24f)) : LitMaterials.NewLit(i == 1 ? new Color(0.83f, 0.6f, 0.2f) : new Color(0.74f, 0.77f, 0.81f), 0.7f, 0.85f);
            m.name = i == 2 ? "Wall line (theirs)" : i == 1 ? "Wall line (black team)" : "Wall line (white team)";
            m.hideFlags = HideFlags.HideAndDontSave;
            return bands[i] = m;
        }

        /// <summary>The colour of its broken stone.</summary>
        public static Color Chip(bool black) => black ? new Color(0.24f, 0.225f, 0.235f) : new Color(0.72f, 0.67f, 0.58f);

        /// <summary>Both stones painted now, not when the first wall goes up.</summary>
        public static void Warm()
        {
            Texture(false);
            Texture(true);
        }

        static float Noise(float x, float y, float cells, int seed)
        {
            // Value noise that repeats after one tile.
            int n = Mathf.RoundToInt(cells);
            float fx = x * n, fy = y * n;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float H(int a, int b)
            {
                a = (a % n + n) % n;
                b = (b % n + n) % n;
                uint h = (uint)(a * 374761393 + b * 668265263 + seed * 974711);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), tx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), tx), ty);
        }

        static Texture2D Texture(bool black)
        {
            int which = black ? 1 : 0;
            if (textures[which] != null) return textures[which];
            const int N = 256, Rows = 3;
            var high = new float[N * N];
            var tone = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    int row = Mathf.Min(Rows - 1, (int)(v * Rows));
                    float vIn = v * Rows - row;
                    // Two blocks a course, each course shifted, none quite the same length.
                    float shift = row * 0.37f, split = 0.52f + 0.1f * Mathf.Sin(row * 2.7f);
                    float us = Mathf.Repeat(u + shift, 1f);
                    int col = us < split ? 0 : 1;
                    float uIn = col == 0 ? us : us - split, wide = col == 0 ? split : 1f - split;
                    // Metres to the block's nearest edge, the edge worn uneven.
                    float worn = (Noise(u, v, 24, 3) - 0.5f) * 0.016f + (Noise(u, v, 9, 11) - 0.5f) * 0.012f;
                    float edge = Mathf.Min(Mathf.Min(uIn, wide - uIn), Mathf.Min(vIn, 1f - vIn) / Rows) + worn;
                    float face = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.006f) / 0.022f));
                    float pits = Mathf.Clamp01((Noise(u, v, 46, 5) - 0.72f) * 5f) * 0.35f + (Noise(u, v, 90, 9) - 0.5f) * 0.12f + (Noise(u, v, 13, 21) - 0.5f) * 0.3f;
                    high[y * N + x] = face - pits * face;
                    float block = Mathf.Repeat(Mathf.Sin((row * 2 + col) * 12.9898f + 4f) * 43758.547f, 1f);
                    float stain = (Noise(u, v, 4, 31) - 0.5f) * 0.2f + (Noise(u, v, 60, 33) - 0.5f) * 0.12f;
                    tone[y * N + x] = Mathf.Lerp(0.52f, 0.88f + 0.2f * block + stain, face);
                }
            Color stone = black ? new Color(0.27f, 0.25f, 0.265f) : new Color(0.72f, 0.67f, 0.58f);
            Color warm = black ? new Color(0.34f, 0.28f, 0.24f) : new Color(0.67f, 0.58f, 0.46f);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float h = high[y * N + x];
                    // The relief lit from above and a little from the side.
                    float below = high[((y + N - 2) % N) * N + x], above = high[((y + 2) % N) * N + x];
                    float left = high[y * N + (x + N - 2) % N], right = high[y * N + (x + 2) % N];
                    float lit = 1f + (below - above) * 0.34f + (left - right) * 0.12f;
                    float u = x / (float)N, v = y / (float)N;
                    Color c = Color.Lerp(stone, warm, Mathf.Clamp01(Noise(u, v, 6, 41) * 0.9f - 0.2f)) * (tone[y * N + x] * Mathf.Clamp(lit, 0.55f, 1.35f) * Mathf.Lerp(0.75f, 1f, h));
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                name = black ? "Real basalt" : "Real limestone", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels(px);
            tex.Apply(true);
            return textures[which] = tex;
        }
    }
}
