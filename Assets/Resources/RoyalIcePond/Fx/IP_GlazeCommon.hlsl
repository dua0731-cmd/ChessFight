// R1120 12-22 - the glazed bridge (RoyalIcePondWorks.cs), the user: "이 부분은 시간 타이밍 판정을 바꿔도 되니 극한의 효율로 연출을
// 해봐". What lies on the deck at a moment of the obstacle clock, for the sheet (IP_GlazeSheet.shader) and the plates it breaks
// into (IP_GlazePlates.shader): a wave runs down it, freezes over behind, the sand blast breaks the ice off and grits the
// stone until the next wave. The same numbers judge it: RoyalIcePondTimes.Glazed / GlazeWaveAt. p = metres across, metres below the crown.
#ifndef IP_GLAZE_COMMON_INCLUDED
#define IP_GLAZE_COMMON_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float4 _Glaze;      // s into the cycle, the wave's speed, the sand's delay, its speed
float4 _Deck;       // the deck's length, its rise, the cycle (s), the pond's water in this frame (m)

float GH(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float GN(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(GH(i), GH(i + float2(1, 0)), f.x), lerp(GH(i + float2(0, 1)), GH(i + 1), f.x), f.y); }
float3 GCells(float2 p)
{
    float2 c = floor(p); float best = 9, second = 9, id = 0;
    [loop] for (int j = -1; j <= 1; j++) [loop] for (int i = -1; i <= 1; i++)
    {
        float2 at = c + float2(i, j); float h = GH(at);
        float2 d = at + 0.1 + 0.8 * float2(h, GH(at + 17.3)) - p; float q = dot(d, d);
        if (q < best) { second = best; best = q; id = h; } else second = min(second, q);
    }
    return float3(sqrt(best), sqrt(second), id);
}
// metres behind the wave's front (< 0: it has not come yet); seconds since the sand came. The slush comes from the right and the
// sand from the left (12-25), so each front runs a hand ahead on its own side and as much behind on the other.
float Behind(float2 p) { return _Glaze.x * _Glaze.y - p.y - (GN(float2(p.x * 1.7, 3)) - 0.5) * 0.30 + 0.06 * p.x; }
float Grit(float2 p)
{
    float ragged = (GN(float2(p.x * 2.3, 9)) - 0.5) * 0.034 + (GN(p * float2(9, 6)) - 0.5) * 0.020;
    return _Glaze.x - _Glaze.z - p.y / _Glaze.w - 0.012 * p.x + ragged;
}
// how far a spot has frozen, 0 - 1, out of scattered seeds
float Frozen(float m, float seed) { return saturate((m / _Glaze.y - 0.22 - 0.30 * seed) / 0.55); }

// how far inside a frozen patch a spot is (cells; < 0: still water): each seed grows its own round patch in its own time
float FrostFront(float2 p, float m, out float all)
{
    float2 c = floor(p); float best = -9; all = 1;
    [loop] for (int j = -1; j <= 1; j++) [loop] for (int i = -1; i <= 1; i++)
    {
        float2 at = c + float2(i, j); float h = GH(at), z = Frozen(m, GH(at + 5.7));
        float2 d = at + 0.1 + 0.8 * float2(h, GH(at + 17.3)) - p;
        best = max(best, z * 1.45 - length(d)); all = min(all, z);
    }
    return best;
}

float WaveTop(float2 p, float m)
{
    float crest = 0.24 + 0.16 * GN(float2(p.x * 1.3 + 5, _Glaze.x * 1.7));
    float back = max(m - 0.30, 0);
    return crest * smoothstep(-0.02, 0.30, m) * exp(-back * 1.9) * (1 - 0.35 * smoothstep(1.5, 2.0, abs(p.x)))
         + 0.030 * exp(-back * 0.7) * sin(back * 9 - _Glaze.x * 5 + p.x * 1.6) * smoothstep(0.1, 0.8, m);
}
// The sand (12-25, "모래가 덮히는 연출"): it comes on as a bank a hand's breadth and more high that rolls over the ice, higher on the
// cart's side, and leaves a thick cover that settles; grains one by one slip off the deck's two edges.
float SandTop(float2 p, float age)
{
    float m = age * _Glaze.w, rim = 1 - 0.75 * smoothstep(1.45, 1.95, abs(p.x));
    float lumps = 0.60 + 0.34 * GN(float2(p.x * 1.5 + 3, p.y * 0.8)) + 0.26 * GN(p * float2(4.6, 3.7)) + 0.12 * GN(p * 11);
    float bank = 0.235 * lumps * (1 - 0.17 * p.x) * smoothstep(-0.02, 0.40, m) * exp(-max(m - 0.40, 0) * 0.60);
    float lie = 0.012 + 0.024 * GN(p * 1.7) + 0.034 * exp(-age * 0.75) * (0.6 + 0.8 * GN(p * 2.9 + 7)) + 0.045 * exp(-(p.x + 2) * 2.2) * exp(-age * 0.25);
    return (bank + lie * smoothstep(0, 0.20, m)) * rim;
}
float SandAge(float2 p) { float g = Grit(p); return g > 0 ? g : _Glaze.x + _Deck.z - _Glaze.z - p.y / _Glaze.w; }

float Top(float2 p)
{
    float m = Behind(p), g = Grit(p);
    if (m < 0) return SandTop(p, SandAge(p));
    if (g > 0) return max(SandTop(p, g), 0.030 * (0.8 + 0.4 * GN(p * 2.1)) * (1 - smoothstep(0, 0.05, g)));      // it climbs the ice
    float set = saturate(m / _Glaze.y / 1.1 - 0.35);
    return 0.018 * smoothstep(0, 0.2, m) + WaveTop(p, m) * (1 - set) + 0.030 * set * (0.8 + 0.4 * GN(p * 2.1));
}
float3 OnDeck(float2 p, float h) { return float3(p.x, _Deck.y * (_Deck.x - p.y) / _Deck.x + h, _Deck.x - p.y); }
#endif
