// R1120 12-21 · the royal ice pond's open water (RoyalIcePondWater.cs). Its shape is the shallow water solver's
// (IP_PondSWE.compute): a grid over the pond in its own frame (x, z from the grid's corner, y over the still level), each
// vertex lifted to the surface seen (the water's, and up to its waterline where something floats - that part is hidden
// under it); the normal, per pixel, from that surface's slope (a cell is 25 cm) - the rings a splash sends out and back
// off the ice, the floes' bow waves, the gulp where a saw strip's slab tips under. On that:
//  - wind ripples carried by the solved current (a flow map in two phases, two octaves), stronger in the gusts' patches
//    that run across the pond with the wind (cat's paws), and damped where slush lies on the water (slush kills ripples);
//  - what is under the surface seen through it (the opaque scene, bent by the surface): the submerged ice, a floe's
//    keel, the bank wall going down - dimmed and tinted by the cold water's absorption along the path through it
//    (Beer-Lambert, red first), and the light the water scatters back where it is deep;
//  - what is over it mirrored in it: the reflected ray marched through the scene's depth (screen space) - the bank wall,
//    the pavilion, the bridge, the floes - and where it leaves the screen the sky and the reflection probes; by
//    Schlick's fresnel; the sun's glint (with its shadow);
//  - slush (a matte, porridge-grey skin, granular) and white water (bubbly) where the solver carries them, drifting with
//    the current.
// Needs URP's depth and opaque textures (both on in PC_RPAsset). Writes its own colour; the particles draw after it.
Shader "ChessFight/Royal Ice Pond Water"
{
    Properties
    {
        [Normal][NoScaleOffset] _WaveMap ("Ripple normals (periodic)", 2D) = "bump" {}
        _RippleTile ("Ripple tile (m)", Float) = 1.6
        _RippleStrength ("Ripple strength", Range(0, 2)) = 0.4
        _Absorb ("Absorption (1/m, red green blue)", Vector) = (0.9, 0.32, 0.26, 0)
        _Deep ("Light scattered back from the deep", Color) = (0.02, 0.085, 0.10, 1)
        _SlushColor ("Slush", Color) = (0.74, 0.80, 0.83, 1)
        _FoamColor ("White water", Color) = (0.94, 0.97, 0.98, 1)
        _Refraction ("Refraction", Range(0, 0.2)) = 0.04
        _Reflection ("Reflection", Range(0, 1)) = 1
        _Mirror ("Mirrored scene (screen space)", Range(0, 1)) = 1
        _Glint ("Sun glint", Range(0, 40)) = 10
        _GlintSharpness ("Glint sharpness", Range(64, 4096)) = 900
        [HideInInspector] _PondSize ("Size (m), cells, depth, -", Vector) = (88, 352, 1.4, 0)
        [HideInInspector] _WindDir ("Wind direction (x, z), gust speed, -", Vector) = (0.8, -0.6, 3, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One Zero
        ZWrite On
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "IP_PondCommon.hlsl"

            TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);
            TEXTURE2D(_State); SAMPLER(sampler_State);
            TEXTURE2D(_Push); SAMPLER(sampler_Push);
            TEXTURE2D(_Slush); SAMPLER(sampler_Slush);
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _SlushColor, _FoamColor;
                float4 _Absorb, _PondSize, _WindDir;
                float _RippleTile, _RippleStrength, _Refraction, _Reflection, _Mirror, _Glint, _GlintSharpness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float2 xz : TEXCOORD2;          // metres in the pond's frame
                float fog : TEXCOORD3;
            };

            // the surface seen over the still level: the water's, up to the waterline where something floats
            float Height(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).x - _PondSize.z + SAMPLE_TEXTURE2D_LOD(_Push, sampler_Push, uv, 0).x;
            }

            Varyings vert (Attributes a)
            {
                Varyings o;
                float2 xz = a.positionOS.xz;
                float3 p = float3(xz.x, Height(xz / _PondSize.x), xz.y);
                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.xz = xz;
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453);
                float b = frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.5453);
                float d = frac(sin(dot(i + float2(1, 1), float2(127.1, 311.7))) * 43758.5453);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                return 0.5 * Noise(p) + 0.3 * Noise(p * 2.31 + 7.3) + 0.2 * Noise(p * 5.17 + 13.1);
            }

            // the distance to the nearest of points scattered one a cell (Worley): bubbles
            float Cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 h = float2(dot(i + g, float2(127.1, 311.7)), dot(i + g, float2(269.5, 183.3)));
                        float2 r = g + frac(sin(h) * 43758.5453) - f;
                        d = min(d, dot(r, r));
                    }
                return sqrt(d);
            }

            float2 ScreenOf(float3 positionWS, out float eye)
            {
                float4 cs = TransformWorldToHClip(positionWS);
                float4 sp = ComputeScreenPos(cs);
                eye = cs.w;
                return sp.xy / max(sp.w, 1e-4);
            }

            float EyeDepthAt(float2 uv)
            {
                return LinearEyeDepth(LoadSceneDepth(uint2(saturate(uv) * (_CameraDepthTexture_TexelSize.zw - 1))), _ZBufferParams);
            }

            // what the reflected ray meets in the opaque scene, marched through its depth: its colour and how sure (0 - 1)
            half3 Mirrored(float3 from, float3 R, out half sure)
            {
                sure = 0;
                float len = 0.3;
                float3 a = from;
                [loop] for (int k = 0; k < 22; k++)
                {
                    float3 b = a + R * len;
                    float eye;
                    float2 uv = ScreenOf(b, eye);
                    if (eye < 0.05 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) break;
                    float behind = eye - EyeDepthAt(uv);
                    if (behind > 0 && behind < len * 1.5 + 0.4)
                    {
                        // halve back to where it meets
                        float3 lo = a, hi = b;
                        [unroll] for (int s = 0; s < 4; s++)
                        {
                            float3 mid = 0.5 * (lo + hi);
                            float me;
                            float2 mu = ScreenOf(mid, me);
                            if (me > EyeDepthAt(mu)) hi = mid; else lo = mid;
                        }
                        float he;
                        float2 hu = ScreenOf(hi, he);
                        float2 edge = min(hu, 1 - hu);
                        sure = saturate(min(edge.x, edge.y) * 10) * saturate(1.2 - k / 22.0);
                        return LoadSceneColor(uint2(saturate(hu) * (_CameraOpaqueTexture_TexelSize.zw - 1)));
                    }
                    a = b;
                    len *= 1.2;
                }
                return 0;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float L = _PondSize.x, texel = 1.0 / _PondSize.y, cell = L / _PondSize.y;
                float2 uv = i.xz / L;
                // no clip at the walls' edge: the sheet runs up to 0.5 m under them (SheetMesh), so the water stays under an ice
                // edge that stands a few centimetres in from the grey box (12-21, the band's broken natural edge)
                float4 q = SAMPLE_TEXTURE2D(_State, sampler_State, uv);
                float2 vel = q.x > 0.05 ? q.yz / q.x : 0;
                float2 sl = SAMPLE_TEXTURE2D(_Slush, sampler_Slush, uv).xy;
                float t = _Time.y;

                // the solved surface's slope
                float hE = Height(uv + float2(texel, 0)), hW = Height(uv - float2(texel, 0));
                float hN = Height(uv + float2(0, texel)), hS = Height(uv - float2(0, texel));
                float3 nSolved = normalize(float3(-(hE - hW) / (2 * cell), 1, -(hN - hS) / (2 * cell)));

                // wind ripples: carried by the current in two phases, in gusts that run with the wind, killed by slush
                const float cycle = 1.6;
                float ph0 = frac(t / cycle), ph1 = frac(t / cycle + 0.5);
                half w0 = 1 - abs(1 - 2 * ph0);
                float2 windDir = _WindDir.xy;
                float2 drift = (vel + windDir * 0.25) * cycle;
                float2 a0 = i.xz - drift * ph0, a1 = i.xz - drift * ph1;
                half2 r0 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a0 / _RippleTile)).xy;
                half2 r1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a1 / _RippleTile + 0.37)).xy;
                half2 f0 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a0 / (_RippleTile * 0.29) + 0.71)).xy;
                half2 f1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a1 / (_RippleTile * 0.29) + 0.13)).xy;
                float2 gp = i.xz / 9.0 - windDir * t * _WindDir.z / 9.0;
                half gust = saturate(Noise(gp) * 1.3 - 0.25) * 0.75 + 0.25 * Noise(gp * 2.7 + 5.1);
                // slush and white water, drifting with the current (the same two phases)
                half slushG = lerp(Fbm(a1 / 0.35 + 3.1), Fbm(a0 / 0.35), w0);
                half cover = smoothstep(0.32, 0.62, sl.x * 1.25 + (slushG - 0.5) * 0.7);
                // froth: bubbles of two sizes, pulled out of round, torn into lace where it is thin
                float2 pull = (float2(Noise(i.xz / 0.17), Noise(i.xz / 0.17 + 31.7)) - 0.5) * 1.5;
                half bubbles = lerp(1 - Cells(a1 / 0.075 + 5.3 + pull), 1 - Cells(a0 / 0.075 + pull), w0) * 0.55
                             + lerp(1 - Cells(a1 / 0.031 + 2.9 + pull), 1 - Cells(a0 / 0.031 + pull), w0) * 0.45;
                half lace = lerp(Fbm(a1 / 0.24 + 17.3), Fbm(a0 / 0.24 + 11.9), w0);
                half clumps = lerp(Noise(a1 / 0.6 + 9.7), Noise(a0 / 0.6), w0);
                half foam = saturate((sl.y * 1.5 + clumps * 0.35 - 0.45) * 2.2) * smoothstep(0.35, 0.75, bubbles + sl.y * 0.3) * smoothstep(0.30, 0.62, lace + sl.y * 0.28);

                half2 ripple = (lerp(r1, r0, w0) + 0.6 * lerp(f1, f0, w0));
                ripple *= _RippleStrength * (0.25 + 0.9 * gust) * (1 - 0.9 * cover);
                float3 nOS = normalize(nSolved + float3(ripple.x, 0, ripple.y));
                float3 n = normalize(TransformObjectToWorldNormal(nOS));
                float3 up = normalize(TransformObjectToWorldNormal(float3(0, 1, 0)));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation;
                half lit = lerp(0.5, 1, shadow);

                // what is under the water, bent by the surface, and the cold water's colour along the path to it
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;
                float3 bend = TransformWorldToViewDir(n - up);
                float2 ruv = suv + bend.xy * _Refraction;
                float under = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (under < eye - 0.02) { ruv = suv; under = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams); }
                float path = clamp((under - eye) * 1.15, 0, 12);
                half3 seen = SampleSceneColor(ruv);
                half3 trans = exp(-_Absorb.xyz * path);
                half3 body = seen * trans + _Deep.rgb * lit * (sun.color * 0.6 + SampleSH(half3(0, 1, 0)) * 0.6) * (1 - trans);

                // what is over it mirrored, else the sky (and the reflection probes), and the sun
                float3 R = reflect(-V, n);
                R.y = max(R.y, 0.02);
                R = normalize(R);
                half sure;
                half3 mirrored = Mirrored(i.positionWS + up * 0.02, R, sure);
                half3 sky = GlossyEnvironmentReflection(R, i.positionWS, 0.04, 1);
                half3 refl = lerp(sky, mirrored, sure * _Mirror);
                half fres = 0.02 + 0.98 * pow(1 - saturate(dot(n, V)), 5);
                half3 col = lerp(body, refl, fres * _Reflection * (1 - 0.85 * cover));
                float3 H = normalize(sun.direction + V);
                col += sun.color * pow(saturate(dot(n, H)), _GlintSharpness) * _Glint * shadow * (1 - cover);

                // slush: a matte skin, lit by the sky and the sun; white water over it
                half3 skyLight = SampleSH(nOS);
                half3 slushLit = _SlushColor.rgb * (skyLight + sun.color * (0.3 + 0.7 * saturate(dot(n, sun.direction))) * lit);
                slushLit *= lerp(0.82, 1.06, slushG);
                col = lerp(col, lerp(body, slushLit, 0.85), cover * 0.9);
                half3 foamLit = _FoamColor.rgb * (skyLight + sun.color * (0.25 + 0.75 * saturate(dot(n, sun.direction))) * lit);
                col = lerp(col, foamLit, foam * 0.9);

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
