// R1123 12-22 · the royal jewel workshop's water as drawn (RoyalJewelWorkshopWater.cs, solved by JW_WaterSWE.compute): the
// grindstone troughs and the polishing vat. A grid lifted to the solved surface; per pixel
//  - the solved slope, under it ripples too small for the solver, carried by the solved flow and roughened where it is stirred;
//  - what is under it, bent by the surface: the scene, or the basin's own tiled bed where the models leave none, with the
//    light the surface focuses on it (caustics: from the solved surface's own curvature, and fine ones) - dimmed by the
//    water's colour along the path (Beer-Lambert);
//  - what is over it mirrored by Schlick's fresnel: the scene marched through its depth, else the hall itself (its walls,
//    the opening in its roof with the sky: a ray to the box), and the hall's lights by their own formula (JewelLight.hlsl);
//  - the sun's glint, the light through thin wave tops, the slurry of the grinding (the vat: its pearly sheen), white water.
Shader "ChessFight/Jewel Water"
{
    Properties
    {
        [Normal][NoScaleOffset] _WaveMap ("Ripple normals (periodic)", 2D) = "bump" {}
        _RippleTile ("Ripple tile (m)", Float) = 1.3
        _RippleStrength ("Ripple strength", Float) = 0.42
        _Absorb ("Absorption (1/m)", Vector) = (3.4, 1.25, 0.85, 0)
        _Deep ("Light scattered back", Color) = (0.012, 0.30, 0.50, 1)
        _Slurry ("Slurry / sheen", Color) = (0.42, 0.58, 0.62, 1)
        _SlurryAmount ("Slurry amount", Float) = 0.5
        _FoamColor ("White water", Color) = (0.93, 0.965, 0.98, 1)
        _BedLight ("Bed's light tile", Color) = (0.30, 0.40, 0.43, 1)
        _BedDark ("Bed's dark tile", Color) = (0.23, 0.33, 0.37, 1)
        _Tile ("Bed's tile (m)", Float) = 0.3
        _Caustic ("Caustics", Float) = 1.5
        _Refraction ("Refraction", Float) = 0.06
        _Wall ("Hall's wall", Color) = (0.155, 0.105, 0.098, 1)
        _LightMirror ("Lights mirrored", Float) = 1
        _Glint ("Sun glint", Float) = 9
        [HideInInspector] _Basin ("Size x, z (m), a cell (m), depth", Vector) = (8, 18, 0.1, 1.1)
        [HideInInspector] _At ("Its corner in the hall, the still level", Vector) = (0, 0, 0, 0)
        [HideInInspector] _HallMin ("Hall, low corner", Vector) = (-32, -3, 0, 0)
        [HideInInspector] _HallMax ("Hall, high corner", Vector) = (32, 38, 137, 0)
        [HideInInspector] _Open ("Roof's opening (x0, x1, z0, z1)", Vector) = (-20, 14, 37, 123)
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
            #include "../JewelLight.hlsl"
            #include "../JewelSun.hlsl"

            TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);
            TEXTURE2D(_State); SAMPLER(sampler_State);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Slurry, _FoamColor, _BedLight, _BedDark, _Wall;
                float4 _Absorb, _Basin, _At, _HallMin, _HallMax, _Open;
                float _RippleTile, _RippleStrength, _SlurryAmount, _Tile, _Caustic, _Refraction, _LightMirror, _Glint;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float2 xz : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            float Height(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_State, sampler_State, xz / _Basin.xy, 0).x - _Basin.w; }

            Varyings vert (float4 positionOS : POSITION)
            {
                Varyings o;
                float3 p = float3(positionOS.x, Height(positionOS.xz), positionOS.z);
                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.xz = positionOS.xz;
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            float2 Hash2(float2 p)
            {
                return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, u.x), lerp(Hash2(i + float2(0, 1)).x, Hash2(i + float2(1, 1)).x, u.x), u.y);
            }

            float Fbm(float2 p) { return 0.5 * Noise2(p) + 0.3 * Noise2(p * 2.31 + 7.3) + 0.2 * Noise2(p * 5.17 + 13.1); }

            // bubbles: the distance to the nearest of points scattered one a cell
            float Cells(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y), r = g + Hash2(i + g) - f;
                        d = min(d, dot(r, r));
                    }
                return sqrt(d);
            }

            // light focused by ripples: thin bright lines round dark cells (a folded sine field)
            float Focus(float2 p, float t)
            {
                p = p * 2.4 + 200;
                float2 i = p;
                float c = 1;
                [unroll] for (int n = 0; n < 4; n++)
                {
                    float tt = t * (1 - 3.5 / (n + 1));
                    i = p + float2(cos(tt - i.x) + sin(tt + i.y), sin(tt - i.y) + cos(tt + i.x));
                    c += 1 / max(length(float2(p.x / (sin(i.x + tt) / 0.005), p.y / (cos(i.y + tt) / 0.005))), 1e-4);
                }
                c = 1.17 - pow(max(c / 4, 1e-4), 1.4);
                return saturate(pow(abs(c), 5.5));
            }

            float2 ScreenOf(float3 positionWS, out float eye)
            {
                float4 cs = TransformWorldToHClip(positionWS);
                float4 sp = ComputeScreenPos(cs);
                eye = cs.w;
                return sp.xy / max(sp.w, 1e-4);
            }

            float EyeDepthAt(float2 uv) { return LinearEyeDepth(LoadSceneDepth(uint2(saturate(uv) * (_CameraDepthTexture_TexelSize.zw - 1))), _ZBufferParams); }

            // the ice pond's march: what the mirrored ray meets in the opaque scene, how sure, how far
            half3 Mirrored(float3 from, float3 R, float jitter, out half sure, out float far)
            {
                sure = 0;
                far = 1e4;
                float len = 0.22 * (0.94 + 0.12 * jitter), gone = 0;
                float3 a = from;
                [loop] for (int k = 0; k < 26; k++)
                {
                    float3 b = a + R * len;
                    float eye;
                    float2 uv = ScreenOf(b, eye);
                    if (eye < 0.05 || uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) break;
                    float behind = eye - EyeDepthAt(uv);
                    if (behind > 0 && behind < len * 1.8 + 0.45)
                    {
                        float3 lo = a, hi = b;
                        [unroll] for (int s = 0; s < 5; s++)
                        {
                            float3 mid = 0.5 * (lo + hi);
                            float me;
                            float2 mu = ScreenOf(mid, me);
                            if (me > EyeDepthAt(mu)) hi = mid; else lo = mid;
                        }
                        float he;
                        float2 hu = ScreenOf(hi, he);
                        float2 edge = min(hu, 1 - hu);
                        sure = saturate(min(edge.x, edge.y) * 9) * saturate(1.2 - k / 26.0);
                        far = length(hi - from);
                        return LoadSceneColor(uint2(saturate(hu) * (_CameraOpaqueTexture_TexelSize.zw - 1)));
                    }
                    a = b;
                    gone += len;
                    len *= 1.17;
                }
                return 0;
            }

            // the hall round it, where the screen does not show it: its walls darker towards their feet, the roof's opening
            half3 Hall(float3 from, float3 R, float3 positionWS, float3 RW, out float far)
            {
                float3 lim = float3(R.x > 0 ? _HallMax.x : _HallMin.x, R.y > 0 ? _HallMax.y : _HallMin.y, R.z > 0 ? _HallMax.z : _HallMin.z);
                float3 t3 = (lim - from) / (abs(R) < 1e-4 ? 1e-4 : R);
                far = min(t3.x, min(t3.y, t3.z));
                float3 at = from + R * far;
                half3 air = SampleSH(half3(0, 1, 0));
                half3 wall = _Wall.rgb * (0.55 + 0.75 * saturate((at.y + 2) / 34)) * (0.55 + air);
                float2 course = float2(at.x + at.z, at.y);      // its stone courses, faint
                wall *= 0.94 + 0.1 * Noise2(floor(course / float2(2.4, 1.2)));
                if (far == t3.y)
                {
                    float2 in2 = min(at.xz - _Open.xz, _Open.yw - at.xz);
                    float open = smoothstep(-0.4, 0.4, min(in2.x, in2.y));
                    // the opening's bars
                    float2 bar = abs(frac(at.xz / 6) - 0.5);
                    open *= smoothstep(0.03, 0.06, min(bar.x, bar.y) + 0.0) * 0.85 + 0.15;
                    wall = lerp(wall, GlossyEnvironmentReflection(half3(RW), positionWS, 0.05, 1), open);
                }
                return wall;
            }

            half3 Bed(float2 xz, float dist)
            {
                float2 g = xz / _Tile, i = floor(g), f = abs(frac(g) - 0.5);
                float2 h = Hash2(i);
                half3 c = lerp(_BedLight.rgb, _BedDark.rgb, h.y * 0.8) * (0.9 + 0.2 * h.x);
                float joint = 1 - smoothstep(0.468, 0.488, max(f.x, f.y)) * saturate(1.4 - dist * 0.05);
                return c * (0.55 + 0.45 * joint) * (0.85 + 0.25 * Fbm(xz * 1.7));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float cell = _Basin.z, t = _Time.y;
                float2 uv = i.xz / _Basin.xy;
                float4 q = SAMPLE_TEXTURE2D(_State, sampler_State, uv);
                float2 vel = q.x > 0.05 ? q.yz / q.x : 0;
                float2 fm = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uv).xy;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float dist = length(_WorldSpaceCameraPos - i.positionWS);

                float hC = Height(i.xz), hE = Height(i.xz + float2(cell, 0)), hW = Height(i.xz - float2(cell, 0));
                float hN = Height(i.xz + float2(0, cell)), hS = Height(i.xz - float2(0, cell));
                float2 slope = float2(hE - hW, hN - hS) / (2 * cell);
                float bend = (hE + hW + hN + hS - 4 * hC) / (cell * cell);     // hollow > 0, crest < 0

                // ripples under the solver's size: two sizes, carried by the flow in two phases, rougher where it runs or breaks
                const float cycle = 1.4;
                float ph0 = frac(t / cycle), ph1 = frac(t / cycle + 0.5);
                half w0 = 1 - abs(1 - 2 * ph0);
                float2 lazy = float2(0.045, 0.028) + 0.04 * float2(sin(i.xz.y * 0.4 + t * 0.13), cos(i.xz.x * 0.35 - t * 0.11));
                float2 drift = (vel + lazy) * cycle;
                float2 a0 = i.xz - drift * ph0, a1 = i.xz - drift * ph1;
                #define RIPPLE(p) UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p)).xy
                half2 big = lerp(RIPPLE(a1 / _RippleTile + 0.37), RIPPLE(a0 / _RippleTile), w0);
                float2x2 turn = float2x2(0.8, -0.6, 0.6, 0.8);
                half2 small = lerp(RIPPLE(mul(turn, a1) / (_RippleTile * 0.31) + 0.13), RIPPLE(mul(turn, a0) / (_RippleTile * 0.31) + 0.71), w0);
                half stirred = saturate(length(vel) * 1.8 + fm.x * 1.5 + length(slope) * 1.5);
                half2 ripple = (big + 0.65 * small) * _RippleStrength * (0.45 + 1.5 * stirred) / (1 + dist * 0.012);
                float3 nOS = normalize(float3(-slope.x + ripple.x, 1, -slope.y + ripple.y));
                float3 n = normalize(TransformObjectToWorldNormal(nOS));
                float3 up = normalize(TransformObjectToWorldNormal(float3(0, 1, 0)));
                if (dot(n, V) < 0.02) n = normalize(n + V * (0.03 - dot(n, V)));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= JW_SunIn(i.positionWS, 1).g;      // only where the glass lets it in
                half shadow = sun.shadowAttenuation;
                half3 air = SampleSH(half3(0, 1, 0));

                // under it: the bent ray to the bed, the scene if something is nearer
                float3 T = refract(-V, n, 0.7502);
                float3 To = TransformWorldToObjectDir(T);
                float depth = max(q.x, 0.02);
                float path = min(depth / max(-To.y, 0.25), 9);
                float3 bedAt = i.positionWS + T * path;
                float2 bedXZ = i.xz + To.xz * path;
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;
                float3 bendV = TransformWorldToViewDir(n - up);
                float2 ruv = suv + bendV.xy * _Refraction * saturate(2 / eye + 0.25);
                float under = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (under < eye - 0.02) { ruv = suv; under = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams); }
                float straight = (under - eye) / max(dot(-V, -UNITY_MATRIX_V[2].xyz), 0.05);
                bool own = straight > path * 1.12 + 0.05 || any(bedXZ < 0) || any(bedXZ > _Basin.xy);
                bedXZ = clamp(bedXZ, 0, _Basin.xy);
                half bedShadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(bedAt)) * JW_SunIn(bedAt, 1).g;
                half3 bedLight = air * 0.9 + sun.color * bedShadow * saturate(sun.direction.y) * 0.75;
                half3 seen = own ? Bed(bedXZ, dist) * bedLight : SampleSceneColor(ruv);
                if (!own) path = max(straight, 0);
                // caustics: the solved surface over that point as a lens, and the ripples'
                float2 cxz = own ? bedXZ : i.xz + To.xz * path;
                float cC = Height(cxz), wide = cell * 2.2;
                float lens = (Height(cxz + float2(wide, 0)) + Height(cxz - float2(wide, 0)) + Height(cxz + float2(0, wide)) + Height(cxz - float2(0, wide)) - 4 * cC) / (wide * wide);
                float focus = Focus(cxz * 0.62 + slope * 0.6, t * 0.75);
                float gather = -lens * 0.12 * depth;
                half caustic = (focus * 1.3 + 0.35 * gather / (1 + abs(gather))) * _Caustic;
                seen *= max(1 + caustic * (0.45 + 0.9 * bedShadow), 0.3);
                half3 trans = exp(-_Absorb.xyz * path);
                half3 inLight = 0.16 + sun.color * (0.18 + 0.5 * shadow) + air * 0.7;
                // the focused light shows in the water itself too: bright threads through its body
                half3 scattered = _Deep.rgb * inLight * max(1 + caustic * 0.75, 0.6);
                scattered *= 1 + clamp(dot(nOS.xz, float2(0.55, 0.83)) * 1.7, -0.45, 0.8);      // the ripples' lit and far sides
                // the light through a thin crest
                half crest = saturate(hC * 9) * pow(saturate(1 - dot(n, V)), 2);
                scattered += half3(0.03, 0.20, 0.22) * crest * inLight;
                half milk = saturate(fm.y * _SlurryAmount * (0.75 + 0.5 * Fbm(lerp(a1, a0, w0) * 2.1)));
                half3 slurryLit = _Slurry.rgb * inLight * 0.62;
                half3 body = seen * trans + lerp(scattered, slurryLit, milk * 0.75) * (1 - trans);
                body = lerp(body, slurryLit, milk * 0.45);

                // over it: the scene, else the hall, and its lights
                float3 R = reflect(-V, n);
                R = normalize(float3(R.x, max(R.y, 0.015), R.z));
                half sure;
                float farS, farH;
                const float jitter = 0.5;      // a noisy start stippled the gilded rims mirrored in it
                half3 mirrored = Mirrored(i.positionWS + up * 0.02, R, jitter, sure, farS);
                half3 hall = Hall(_At.xyz + float3(i.xz.x, hC, i.xz.y), TransformWorldToObjectDir(R), i.positionWS, R, farH);
                half3 refl = lerp(hall, mirrored, sure);
                refl += JW_LightsAlong(i.positionWS, R, lerp(farH, farS, step(0.4, sure)), 0.02 + 0.03 * stirred) * _LightMirror;
                half fres = 0.02 + 0.62 * pow(1 - saturate(dot(n, V)), 5);      // ruffled water never mirrors whole
                half3 col = lerp(body, refl, fres);
                // the sun, and a duller sheen off the hall's opening so moving water glitters indoors too
                float3 H = normalize(sun.direction + V);
                float nh = saturate(dot(n, H));
                col += sun.color * (pow(nh, 700) * _Glint + pow(nh, 90) * 0.12) * shadow;
                float3 skyWay = normalize(TransformObjectToWorldDir(float3(0.12, 1, 0.25)));
                col += air * pow(saturate(dot(n, normalize(skyWay + V))), 220) * 0.55;

                // white water: bubbles of two sizes torn into lace where it is thin
                float2 pull = (float2(Noise2(i.xz / 0.13), Noise2(i.xz / 0.13 + 31.7)) - 0.5) * 1.3;
                half bubbles = lerp(1 - Cells(a1 / 0.055 + 5.3 + pull), 1 - Cells(a0 / 0.055 + pull), w0) * 0.55
                             + lerp(1 - Cells(a1 / 0.023 + 2.9 + pull), 1 - Cells(a0 / 0.023 + pull), w0) * 0.45;
                half lace = lerp(Fbm(a1 / 0.17 + 17.3), Fbm(a0 / 0.17 + 11.9), w0);
                half foam = saturate((fm.x * 1.15 + lace * 0.45 - 0.42) * 2.0) * smoothstep(0.34, 0.74, bubbles + fm.x * 0.35) * smoothstep(0.28, 0.6, lace + fm.x * 0.3);
                half3 foamLit = _FoamColor.rgb * (air * 0.9 + sun.color * (0.12 + 0.6 * saturate(dot(n, sun.direction)) * shadow));
                foamLit += JW_LightsAlong(i.positionWS, up, 6, 0.1) * 0.05;
                foamLit *= 0.62 + 0.5 * bubbles;
                col = lerp(col, foamLit, foam * 0.8);

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
