using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1120 12-26 - what the pavilion's snow is made of up close: loose grains of many sizes side by side, scattered over a tile
    // of GrainTile metres once as the map loads (its mips fade them out far off). r, g how a grain's face leans, b how much of a
    // grain is there. Worked out in the pixels it took as long to draw as the falling snow.
    public sealed partial class RoyalIcePondSnow
    {
        const int GrainSide = 1024;
        const float GrainTile = 2.4f;

        static Texture2D GrainMap()
        {
            const int n = GrainSide;
            var top = new float[n * n];
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 0, 255);
            uint s = 20261226;
            float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) / 16777216f; }
            const float perM = n / GrainTile;
            for (int k = 0; k < 42000; k++)
            {
                float x = Next() * n, y = Next() * n, u = Next();
                float r = (.0036f + .0075f * u * u * u) * perM, lift = Next() * .5f * r;
                int x0 = Mathf.FloorToInt(x - r), x1 = Mathf.CeilToInt(x + r), y0 = Mathf.FloorToInt(y - r), y1 = Mathf.CeilToInt(y + r);
                for (int j = y0; j <= y1; j++)
                    for (int i = x0; i <= x1; i++)
                    {
                        float dx = (i + .5f - x) / r, dy = (j + .5f - y) / r, d = dx * dx + dy * dy;
                        if (d >= 1f) continue;
                        float h = Mathf.Sqrt(1f - d), z = lift + h * r;
                        int at = (j & (n - 1)) * n + (i & (n - 1));
                        if (z <= top[at]) continue;
                        top[at] = z;
                        px[at] = new Color32((byte)(127.5f + 127f * dx), (byte)(127.5f + 127f * dy), (byte)(255f * h), 255);
                    }
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "IP pavilion snow grain", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 2 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
