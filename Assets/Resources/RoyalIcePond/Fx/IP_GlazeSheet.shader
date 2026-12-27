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
                float lean = Grit(p) > 0 ? 0 : 0.55 * saturate((h - 0.10) * 5) * saturate(h - 0.05) * step(0, m);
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
            // 12-25: strewn grit, about -0.5 - 0.5. One lattice of noise 1.6 cm apart lay square to the bridge and read as woven
            // cloth: three sizes now, each turned its own way and pushed about by a slower one, each gone before a pixel
            // is as wide as its grains.
            float2 Turned(float2 p) { return float2(0.80 * p.x + 0.60 * p.y, 0.80 * p.y - 0.60 * p.x); }
            float Strewn(float2 p, float px)
            {
                p += (float2(GN(p * 7.3 + 2), GN(p * 7.3 + 41)) - 0.5) * 0.09;
                float2 a = Turned(p), b = float2(0.35 * p.x - 0.94 * p.y, 0.94 * p.x + 0.35 * p.y);
                float3 keep = saturate(1.5 - px * float3(19, 43, 96) * 1.4);
                return (GN(a * 19) - 0.5) * 0.38 * keep.x + (GN(b * 43 + 9) - 0.5) * 0.36 * keep.y + (GN(a * 96 + b * 5) - 0.5) * 0.34 * keep.z;
            }
            // broken ice strewn about: how far outside the nearest splinter a spot is (m x the scale; < 0 inside) and its number
            float2 Splinter(float2 p)
            {
                float2 c = floor(p); float best = 9, id = 0;
                [loop] for (int j = -1; j <= 1; j++) [loop] for (int i = -1; i <= 1; i++)
                {
                    float2 at = c + float2(i, j); float h = GH(at), k = GH(at + 31.7), e, f;
                    if (h < 0.62) continue;
                    float2 d = p - at - 0.2 - 0.6 * float2(k, GH(at + 17.3));
                    sincos(k * 40, e, f);
                    d = float2(d.x * f + d.y * e, d.y * f - d.x * e);
                    float big = 0.10 + 0.17 * frac(h * 37), o = max(max(abs(d.x) + d.y * 0.5, abs(d.y) * (1.5 + 1.8 * k)), -d.x * 0.8 - d.y * 1.4) - big;
                    if (o < best) { best = o; id = h; }
                }
                return float2(best, id);
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.p;
                float m = Behind(p), g = Grit(p);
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
                    float age = SandAge(p);
                    float worn = saturate(age / _Deck.z);
                    float2 dx = ddx(p), dy = ddy(p);
                    float px = max(length(dx), length(dy));
                    float patch_ = GN(p * 1.9) * 0.55 + GN(p * 5.3 + 7) * 0.30 + GN(p * 17 + 3) * 0.15;
                    float fine = Strewn(p, px);
                    // grains one by one where they can be told apart, their mean beyond
                    float grain = lerp(0.5, GH(floor(Turned(p + fine * 0.01) * 170)), saturate(1.6 - px * 170));
                    // it lies thin at a drift's edge: single grains and small clumps on the bare stone, not a mesh
                    // 12-25: fresh, it covers everything; the feet and the wind wear it to drifts only towards the cycle's end
                    float bare = lerp(-0.45, 0.30, smoothstep(0.10, 0.62, worn));
                    a = smoothstep(bare, bare + 0.18, patch_ + fine * 0.34 + (grain - 0.5) * 0.10) * edge;
                    const float e = 0.006;
                    float2 slope = float2(Strewn(p + float2(e, 0), px) - fine, Strewn(p + float2(0, e), px) - fine) * 1.1 + float2(0, 0.10 * GN(p * 0.9 + 21) * cos(p.y * 27 + 11 * GN(p * float2(0.9, 0.6)) + 2.5 * GN(p * 4)));
                    // the bank rolls: its face crumbles, small lumps run down it
                    float rolls = exp(-age * 3.2);
                    float2 tumbling = p * float2(13, 9) + float2(0, _Glaze.x * 9);
                    slope += float2(GN(tumbling + float2(0.3, 0)) - GN(tumbling - float2(0.3, 0)), GN(tumbling + float2(0, 0.3)) - GN(tumbling - float2(0, 0.3))) * 0.75 * rolls;
                    float3 n = normalize(N0 - X * slope.x + Z * slope.y);
                    // damp where it has just come over the ice, dry again in a second and a half
                    float damp = exp(-age * 1.6);
                    half3 base = _SandColor.rgb * (0.80 + 0.32 * grain + 0.22 * fine) * (0.86 + 0.24 * patch_) * lerp(1, half3(0.84, 0.80, 0.76), damp * 0.8);
                    // splinters of the ice it broke, lying in it till they melt
                    float2 chip2 = age < 3 ? Splinter(p * float2(6.5, 6) + 13) : float2(9, 0);
                    float3 chip = float3(chip2.x, 0, chip2.y);
                    // (each goes under in its own time: it shrinks into the sand)
                    float left = smoothstep(0.012, -0.012, chip.x + 0.30 * smoothstep(0.5 + 1.2 * frac(chip.z * 31), 1.5 + 1.4 * frac(chip.z * 31), age)) * saturate(age * 6);
                    // (loose sand on the roll hands the light on between its grains: its steep face is brown, not charcoal)
                    float loose = exp(-age * 1.3), face = dot(n, sun.direction);
                    half3 light = SampleSH(n) * lerp(1, half3(1.16, 1.0, 0.82), loose)
                                + sun.color * lerp(saturate(face), saturate(face * 0.65 + 0.35), loose) * lerp(sun.shadowAttenuation, 1, 0.34 * loose);
                    c = base * light;
                    half3 icy = half3(0.62, 0.86, 0.94) * (0.80 + 0.35 * frac(chip.z * 57)) * light + sun.color * step(0.86, frac(chip.z * 91)) * 0.35 * sun.shadowAttenuation;
                    c = lerp(c, icy, saturate(left) * 0.9);
                    // the front's foot throws its own shade on the ice before it
                    c *= lerp(0.72, 1, saturate(age * 26));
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
                    float under = saturate(1 + g * 14);        // the bank's shade, just ahead of it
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
                    c *= 1 - 0.45 * under * under;
                    a = saturate(al + fres) * edge * smoothstep(0, 0.03, m);
                }
                return half4(MixFog(c, i.h.y), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
