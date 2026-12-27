// R1121 12-27 - one grain of the crabs' beach as a round quad (RM_SandGrains.shader, RM_SandKick.shader): lit by the zoo's sun
// and sky, a pixel wide at the least and fainter instead.
#ifndef RM_SAND_GRAIN_INCLUDED
#define RM_SAND_GRAIN_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "RM_SandCommon.hlsl"
CBUFFER_START(UnityPerMaterial)
    half4 _SandColor;
CBUFFER_END
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 q : TEXCOORD0;
    float3 more : TEXCOORD1;        // alpha, fog, which one
    half3 sunVS : TEXCOORD2;
    half3 lit : TEXCOORD3;
    half3 dim : TEXCOORD4;
};

// `p` in the beach's frame, `size` its radius (m), `kind` 0 - 1 what sort it is
Varyings Grain(float3 p, float size, uint corner, float kind, float alpha)
{
    Varyings o = (Varyings)0;
    float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
    float3 centre = TransformObjectToWorld(p);
    float3 V = normalize(_WorldSpaceCameraPos - centre);
    float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
    float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
    float grow = clamp(0.9 / max(size * pxPerM, 1e-6), 1.0, 4.0);
    o.positionCS = TransformWorldToHClip(centre + (right * q.x + up * q.y) * size * grow);
    o.q = q;
    // mostly the sand's honey, some darker, a few quartz
    float k = frac(kind * 57.3);
    half3 own = _SandColor.rgb * (0.78 + 0.42 * frac(kind * 13.7));
    own = k > 0.94 ? half3(0.90, 0.79, 0.58) : k < 0.12 ? own * half3(0.72, 0.63, 0.55) : own;
    Light sun = GetMainLight(TransformWorldToShadowCoord(centre + V * 0.02));
    half3 sky = SampleSH(half3(0, 1, 0));
    half on = lerp(0.05, 1, sun.shadowAttenuation);
    o.lit = own * (sky * 0.95 + sun.color * 0.85 * on);
    o.dim = own * (sky * 0.75 + sun.color * 0.36 * on);
    o.sunVS = half3(dot(sun.direction, right), dot(sun.direction, up), dot(sun.direction, V));
    o.more = float3(alpha / lerp(1, grow, 0.8), ComputeFogFactor(o.positionCS.z), kind * 40);
    return o;
}

half4 frag (Varyings i) : SV_Target
{
    // broken, not a ball: three or so flat sides to it, turned each its own way
    float a0 = atan2(i.q.y, i.q.x), r = dot(i.q, i.q);
    r *= 1.28 + 0.24 * sin(a0 * 3 + i.more.z) + 0.14 * sin(a0 * 5 + i.more.z * 2.7);
    half a = i.more.x * smoothstep(1, 0.55, r);
    clip(a - 0.004);
    half3 n = half3(i.q, sqrt(saturate(1 - r)) + 0.35);
    n = normalize(n);
    half3 c = lerp(i.dim, i.lit, saturate(dot(n, i.sunVS) * 0.65 + 0.4));
    return half4(MixFog(c, i.more.y), a);
}
#endif
