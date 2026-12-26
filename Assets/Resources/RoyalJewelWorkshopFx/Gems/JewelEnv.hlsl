// R1123 12-22 · what a jewel, a prism or a mirror of the royal jewel workshop sees round it (RoyalJewelWorkshopGems.cs sets
// these for every shader): the hall as a box - its walls, the opening in its roof with the sky, the marble it stands on -
// and the hall's lights by their own formula (JewelLight.hlsl).
#ifndef JEWEL_ENV_INCLUDED
#define JEWEL_ENV_INCLUDED
#include "../JewelLight.hlsl"
#include "../JewelSun.hlsl"

float4x4 _JWToHall;         // world -> the hall's frame
float4 _JWHallLo, _JWHallHi, _JWOpen;   // its corners; the opening (x0, x1, z0, z1)

float JW_FresnelIn(float c, float ior)      // unpolarised, from air at cosine c
{
    float g = sqrt(max(ior * ior - 1 + c * c, 0));
    float a = (g - c) / (g + c), b = (c * (g + c) - 1) / (c * (g - c) + 1);
    return saturate(0.5 * a * a * (1 + b * b));
}

half3 JW_HallSeen(float3 posWS, float3 dirWS, float floorY)
{
    float3 from = mul(_JWToHall, float4(posWS, 1)).xyz, R = mul((float3x3)_JWToHall, dirWS);
    half3 air = SampleSH(half3(0, 1, 0));
    float3 lim = float3(R.x > 0 ? _JWHallHi.x : _JWHallLo.x, R.y > 0 ? _JWHallHi.y : floorY, R.z > 0 ? _JWHallHi.z : _JWHallLo.z);
    float3 t3 = (lim - from) / (abs(R) < 1e-4 ? 1e-4 : R);
    float far = min(t3.x, min(t3.y, t3.z));
    float3 at = from + R * far;
    half3 c = lerp(half3(0.155, 0.105, 0.098), half3(0.225, 0.190, 0.155), _JWSunOn) * (0.55 + 0.75 * saturate((at.y + 2) / 34)) * (0.55 + air);
    if (far == t3.y)
    {
        if (R.y > 0)
        {
            float2 in2 = min(at.xz - _JWOpen.xz, _JWOpen.yw - at.xz);
            float open = smoothstep(-0.4, 0.4, min(in2.x, in2.y));
            float2 bar = abs(frac(at.xz / 6) - 0.5);
            open *= smoothstep(0.03, 0.06, min(bar.x, bar.y)) * 0.85 + 0.15;
            c = lerp(c, GlossyEnvironmentReflection(half3(dirWS), posWS, 0.05, 1) * 1.6, open);
        }
        else
        {
            if (from.y - floorY > 4) return half3(0.012, 0.085, 0.16) * (0.35 + air * 1.2) * (0.8 + 0.4 * JW_Noise(at * 0.7));      // the vat, far below
            float2 tile = abs(frac(at.xz / 1.2) - 0.5);
            c = half3(0.42, 0.40, 0.41) * (0.25 + air) * (0.75 + 0.25 * smoothstep(0.49, 0.47, max(tile.x, tile.y)));
        }
    }
    else
    {
        // its stone courses, the marble pilasters with gold caps, the gold cornices
        float along = t3.x < t3.z ? at.z : at.x, row = floor(at.y / 1.5);
        float2 joint = abs(frac(float2(along / 3 + 0.5 * frac(row * 0.5) * 2, at.y / 1.5)) - 0.5);
        c *= (0.9 + 0.2 * JW_Hash(row * 7 + floor(along / 3 + 0.5 * frac(row * 0.5) * 2))) * (0.8 + 0.2 * smoothstep(0.497, 0.485, max(joint.x, joint.y)));
        float post = smoothstep(0.075, 0.065, abs(frac(along / 7) - 0.5)) * smoothstep(19.5, 20, at.y);
        c = lerp(c, half3(0.40, 0.40, 0.43) * (0.3 + air), post);
        float gold = max(smoothstep(0.28, 0.2, abs(at.y - 20)), max(smoothstep(0.35, 0.25, abs(at.y - 33.5)), post * smoothstep(0.7, 0.6, abs(at.y - 31.5))));
        c = lerp(c, half3(0.62, 0.42, 0.12) * (0.45 + air), gold);
        // the windows high in the long walls
        float band = smoothstep(21, 22, at.y) * smoothstep(32, 31, at.y) * step(far, t3.x + 1e-3) * step(t3.x, far + 1e-3);
        float pane = smoothstep(0.30, 0.27, abs(frac(at.z / 7) - 0.0 - 0.5) * -1 + 0.5) + smoothstep(0.012, 0.006, abs(frac(at.z / 7 * 6) - 0.5) * 0.1) + smoothstep(0.03, 0.02, abs(frac(at.y / 1.6) - 0.5));
        pane = saturate(pane);
        c = lerp(c, half3(0.75, 0.95, 1.05), band * (1 - pane) * 0.8);
    }
    return c;
}

half3 JW_Seen(float3 posWS, float3 dirWS, float floorY)
{
    return JW_HallSeen(posWS, dirWS, floorY) + JW_LightsAlong(posWS, dirWS, 60, 0.012);
}
#endif
