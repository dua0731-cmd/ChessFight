// R1120 12-22 - what lies on the glazed bridge's deck (IP_GlazeCommon.hlsl): sand, the wave with its white crest, the frost
// that spreads out of seeds behind it into thick ice (the pond's own IP_Ice), sand again. Blue = slippery, sand = grip.
Shader "ChessFight/Royal Ice Pond Glaze"
{
    Properties
    {
        _BaseMap ("Ice", 2D) = "white" {}
        _SandColor ("Sand", Color) = (0.80, 0.70, 0.55, 1)
        _WaterColor ("Water", Color) = (0.10, 0.42, 0.56, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "IP_GlazeCommon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _SandColor, _WaterColor;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float2 p : TEXCOORD1; float3 n : TEXCOORD2; float2 h : TEXCOORD3; };
            float3 At(float2 p, out float h)
            {
                h = Top(p);
                float m = Behind(p);
                // the crest hangs over
                float lean = Grit(p.y) > 0 ? 0 : 0.55 * saturate((h - 0.10) * 5) * saturate(h - 0.05) * step(0, m);
                return OnDeck(p + float2(0, lean), h);
            }
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                float2 p = float2(v.x, _Deck.x - v.z);
                float h, x;
                float3 a = At(p, h), b = At(p + float2(0.06, 0), x), c = At(p + float2(0, 0.06), x);
                o.ws = TransformObjectToWorld(a);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.p = p;
                o.n = TransformObjectToWorldNormal(normalize(cross(b - a, c - a)));
                o.h = float2(h, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.p;
                float m = Behind(p), g = Grit(p.y);
                bool sandy = m < 0 || g > 0;
                float edge = 1 - smoothstep(1.86, 1.95, abs(p.x) + (GN(float2(p.y * 3.1, p.x > 0 ? 2 : 7)) - 0.5) * 0.14);
                clip(edge - 0.02);
                float3 N0 = normalize(i.n), V = GetWorldSpaceNormalizeViewDir(i.ws);
                N0 *= dot(N0, V) < 0 ? -1 : 1;
                float3 X = TransformObjectToWorldDir(float3(1, 0, 0)), Z = TransformObjectToWorldDir(float3(0, _Deck.y / _Deck.x, 1));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 c; float a;
                if (sandy)
                {
                    float age = g > 0 ? g : _Glaze.x + _Deck.z - _Glaze.z - p.y / _Glaze.w;
                    float worn = saturate(age / _Deck.z);
                    float patch_ = GN(p * 1.9) * 0.55 + GN(p * 5.3 + 7) * 0.30 + GN(p * 17 + 3) * 0.15;
                    float grain = GH(floor(p * 150)), fine = GN(p * 62);
                    a = smoothstep(0.20 + 0.16 * worn, 0.36 + 0.16 * worn, patch_ + (fine - 0.5) * 0.30) * edge;
                    float2 slope = float2(GN(p * 62 + float2(0.5, 0)) - fine, GN(p * 62 + float2(0, 0.5)) - fine) * 0.55 + float2(0, 0.10 * GN(p * 0.9 + 21) * cos(p.y * 27 + 11 * GN(p * float2(0.9, 0.6)) + 2.5 * GN(p * 4)));
                    float3 n = normalize(N0 - X * slope.x + Z * slope.y);
                    half3 base = _SandColor.rgb * (0.78 + 0.36 * grain) * (0.86 + 0.24 * patch_);
                    c = base * (SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                }
                else
                {
                    float w = m / _Glaze.y;
                    float2 warp = (float2(GN(p * 5), GN(p * 5 + 31)) - 0.5) * 0.5;
                    float3 fern = GCells(p * float2(8, 4.5) + warp * 4);
                    float frozen, front = FrostFront(p * 1.25 + warp * 0.35, m, frozen) - (fern.y - fern.x) * 0.26;
                    float ice = max(smoothstep(-0.03, 0.06, front) * step(0.23, w), smoothstep(0.9, 1, frozen));
                    float rim = ice * (1 - smoothstep(0.03, 0.30, front)) * (1 - smoothstep(0.85, 1, frozen));
                    float feather = smoothstep(0.14, 0.0, fern.y - fern.x);
                    // the water: ripples that run with it, a white crest and lace that thins out behind
                    float2 q = float2(p.x * 4, p.y * 1.6 - _Glaze.x * 7);
                    float r0 = GN(q) * 0.6 + GN(q * 2.3 + 4) * 0.4;
                    float2 rip = float2(GN(q + float2(0.2, 0)) - GN(q - float2(0.2, 0)), GN(q + float2(0, 0.2)) - GN(q - float2(0, 0.2)));
                    float lace = GCells(float2(p.x * 3.4, p.y * 2.2 - _Glaze.x * 4.5) + warp).y;
                    float foam = saturate(smoothstep(0.13, 0.26, i.h.x + (r0 - 0.5) * 0.12) + exp(-m * 5) * 1.1 + smoothstep(0.62, 0.95, lace) * exp(-w * 2.6) * 0.9);
                    // the wave's face: strings of foam run down it, clear water between them; its lip is all white
                    float face = smoothstep(0.34, 0.24, m) * smoothstep(0.02, 0.07, i.h.x);
                    float strings = GN(float2(p.x * 11, i.h.x * 7 + _Glaze.x * 3.5)) * 0.6 + GN(float2(p.x * 27, i.h.x * 15 + _Glaze.x * 6)) * 0.4;
                    foam = lerp(foam, saturate(smoothstep(0.46, 0.66, strings) * 0.9 + smoothstep(0.17, 0.27, i.h.x + (r0 - 0.5) * 0.10) + exp(-m * 26)), face);
                    foam *= 1 - ice;
                    // the ice: the pond's own, seen a little way down; frost on it that thins
                    float3 vt = float3(dot(V, X), dot(V, N0), dot(V, Z));
                    float2 deep = vt.xz / max(vt.y, 0.25) * 0.05;
                    half3 body = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, (p + float2(-deep.x, deep.y)) * 0.42).rgb;
                    float3 crackAt = GCells((p + float2(-deep.x, deep.y) * 1.6) * 1.9 + 9);
                    float crack = smoothstep(0.045, 0, crackAt.y - crackAt.x);
                    // cracks shoot through just before the sand is on it
                    float soon = saturate(1 + g * 2.2);
                    float shiver = smoothstep(0.02 + 0.05 * soon, 0, crackAt.y - crackAt.x) * soon;
                    // the sheet's own two edges: thick, white, broken
                    float lip = smoothstep(1.76, 1.88, abs(p.x) + (GN(float2(p.y * 4.3, p.x > 0 ? 12 : 17)) - 0.5) * 0.16) * ice;
                    float frost = saturate(lip * 0.75 + rim + feather * (0.35 * exp(-w * 1.1) + 0.03) + crack * 0.45 + shiver);
                    float2 slope = lerp(rip * 0.55, (float2(GN(p * 2.7 + 5), GN(p * 2.7 + 25)) - 0.5) * 0.16 + (feather - 0.5) * 0.04, ice);
                    float3 n = normalize(N0 - X * slope.x + Z * slope.y);
                    float fres = 0.04 + 0.96 * pow(1 - saturate(dot(n, V)), 5);
                    half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                    float white = max(foam, frost * ice);
                    // foam lets the light through: no dark side
                    light = lerp(light, SampleSH(float3(0, 1, 0)) + sun.color * (0.45 + 0.4 * saturate(dot(n, sun.direction))) * lerp(0.5, 1, sun.shadowAttenuation), foam * 0.85);
                    half3 dif = lerp(lerp(_WaterColor.rgb, body, ice), half3(0.94, 0.98, 1), white) * light;
                    float al = lerp(lerp(0.50 + saturate(i.h.x * 2), 0.84, ice), 0.97, white);
                    half3 refl = GlossyEnvironmentReflection(reflect(-V, n), 0.08, 1);
                    float3 ns = normalize(n + (X * (GN(p * 38) - 0.5) + Z * (GN(p * 38 + 11) - 0.5)) * 0.10 * ice);
                    float spec = pow(saturate(dot(ns, normalize(sun.direction + V))), 420) * lerp(3, 1.6, ice) * sun.shadowAttenuation * (1 - white);
                    c = lerp(dif, refl, fres * (1 - white * 0.8)) + sun.color * spec;
                    // light through the wave's thin crest
                    c += half3(0.03, 0.34, 0.38) * saturate((i.h.x - 0.05) * 5) * (1 - foam) * sun.color * 0.6;
                    a = saturate(al + fres) * edge * smoothstep(0, 0.03, m);
                }
                return half4(MixFog(c, i.h.y), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
