// R1121 12-21 · the royal menagerie's still water - the waterfall pool and the crocodiles' pond (RoyalMenagerieWater.cs). A
// grid over the body, each vertex lifted to the solved surface (RM_Water.compute: the waves - the wind's among them - the
// still surface's shape, the boil where the sheet strikes, the drawdown to the pond's brink); per pixel:
//  - its normal: the solved surface's slope, the fine ripples the gusts raise (RM_Gusts: two octaves of noise drifting
//    downwind at their own speeds, crests longer across the wind) and churning chop where the jet strikes. What is finer
//    than about two pixels is filtered out - the solved slope taken over more cells, the ripples faded - and its slopes go
//    into the glints' roughness instead (Toksvig): no shimmering lattice far off, the far water a soft sheen.
//  - the reflection: the reflected ray marched through the depth buffer (what stands round the water: walls, the tiers,
//    the cage, the waterfall) where the water reflects enough for it to matter (seen flatter than about 30 degrees), the
//    sky and the reflection probes elsewhere; by Schlick's Fresnel (F0 0.02).
//  - what is under it: the opaque scene bent by the surface; where that is (from the depth), how much water lies over it
//    and what the light lost on the way down and back (Beer-Lambert: red first, then blue - a garden pool's dissolved
//    peat - green last, and a little scattering by what floats in it), the light the water scatters back; the caustics
//    the compute shader found (where the sun reaches the floor).
//  - the sun's glints (GGX), the foam the current carries (a web of bubbles drifting with it), white water where the jet
//    churns, a thin bright line where it meets the stone.
// Writes its own colour and depth (the particles and the shimmer draw after); needs URP's depth and opaque textures.
// (12-21 evening: the ten fixed ripple trains, three noises of chop and four webs of bubbles a pixel, and a 28-step
// march everywhere, gone - a regular lattice on the water and most of the 30 ms it cost.)
Shader "ChessFight/Royal Menagerie Water Surface"
{
    Properties
    {
        _Deep ("Absorption a metre (r, g, b), scattering a metre (w)", Vector) = (0.46, 0.105, 0.16, 0.12)
        _ScatterColor ("Light scattered by the water", Color) = (0.045, 0.12, 0.11, 1)
        _FoamColor ("Foam", Color) = (0.95, 0.97, 0.98, 1)
        _Refraction ("Refraction", Range(0, 0.2)) = 0.03
        _Glint ("Sun glint", Range(0, 60)) = 14
        _Roughness ("Roughness", Range(0.01, 0.3)) = 0.06
        _CausticStrength ("Caustics", Range(0, 3)) = 0.85
        _Ripples ("Fine ripples' slope in a gust", Range(0, 0.3)) = 0.08
        _SSRSteps ("Reflection march steps", Range(0, 20)) = 14
        [HideInInspector] _WaterTime ("The water's time (s)", Float) = 0
        [HideInInspector] _Grid ("x0, z0, cell, 1/cell", Vector) = (0, 0, 0.08, 12.5)
        [HideInInspector] _Size ("width, depth (m), cells across x, z", Vector) = (60, 19, 752, 240)
        [HideInInspector] _Level ("level, floor", Vector) = (-0.6, -1.8, 0, 0)
        [HideInInspector] _SunShift ("the caustics' shift a metre of depth (xz), 1 / cos of the refracted sun (w)", Vector) = (0, 0, 0, 1)
        // the solver's grids, set from RoyalMenagerieWater.cs. Declared so the SRP Batcher binds each material's own: the pool
        // and the pond share this shader, and undeclared (until 12-22) the one drawn first in a batch lent its grids to the
        // other - from the course, where the pond draws before the pool, the pool showed the pond's calm water, no boil
        [HideInInspector][NoScaleOffset] _State ("waves (height, its speed)", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _Info ("water, damping, still offset, churn", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _Foam ("foam", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _Caustic ("caustics", 2D) = "white" {}
        [HideInInspector][NoScaleOffset] _Flow ("current", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One Zero
        ZWrite On
        // both sides: where the jet churns it the waves are steep (22 cm long, 3.5 cm high: slopes near 1), and seen low a
        // wave's back faces away - culled, it left holes onto the floor and the sheet's foot under the water, so the boil in
        // front of the sheet showed only from above (12-21 night). The depth test keeps the nearer face; the normal is the
        // solved slope's, not the triangle's.
        Cull Off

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
            #include "RM_WaterCommon.hlsl"

            TEXTURE2D(_State); SAMPLER(sampler_State);
            TEXTURE2D(_Info); SAMPLER(sampler_Info);
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            TEXTURE2D(_Caustic); SAMPLER(sampler_Caustic);
            TEXTURE2D(_Flow); SAMPLER(sampler_Flow);
            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Grid, _Size, _Level, _SunShift;
                half4 _ScatterColor, _FoamColor;
                float _Refraction, _Glint, _Roughness, _CausticStrength, _Ripples, _SSRSteps, _WaterTime;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            // the surface's height over the level (the waves on the still shape), and where the jet churns it the boil's
            // domes: the same lumps the shading lights (0.9 m, welling up and spreading in a second or two), 30 cm from the
            // top of one to the hollow between at full churn - the height the shading's dome normals already stood for
            // (12-21 night: seen from the course the boil was flat, a white strip; now it has a ragged top), and on them lumps
            // 0.3 m across, 8 cm high, quicker (12-22: seen close the boil was smooth dunes, like snow)
            float SurfaceH0(float2 uv)
            {
                float4 info = SAMPLE_TEXTURE2D_LOD(_Info, sampler_Info, uv, 0);
                return SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).x + info.z;
            }
            float SurfaceH(float2 uv, float2 xz)
            {
                float4 info = SAMPLE_TEXTURE2D_LOD(_Info, sampler_Info, uv, 0);
                float h = SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).x + info.z;
                [branch] if (info.w > 0.01)
                    h += info.w * (0.3 * (RM_Noise3(float3(xz / 0.9, _WaterTime * 0.7)) - 0.45)
                                   + 0.08 * (RM_Noise3(float3(xz / 0.3 + 5.3, _WaterTime * 1.9)) - 0.5));
                return h;
            }

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 p = a.positionOS.xyz;
                p.y = _Level.x + SurfaceH(a.uv, p.xz);
                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.positionOS = p;
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.uv = a.uv;
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            // the foam's patches: a noise of three octaves (0.8, 0.27, 0.09 m), each turned against the last (no grain along
            // the axes), an octave a pixel cannot hold left at its mean and the rest spread back to about 0.5 +- 0.09 (12-22:
            // the whole field went to its mean together, so from the course - a pixel there 18 cm of water - the foam was a
            // pale veil). Its holes: two finer octaves (0.14, 0.05 m), about 0.5 +- 0.12.
            float FoamField(float2 p, float t, float px)
            {
                float2 q1 = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
                float2 q2 = float2(p.x * 0.28 - p.y * 0.96, p.x * 0.96 + p.y * 0.28);
                float k2 = smoothstep(0.5, 0.25, px / 0.27), k3 = smoothstep(0.5, 0.25, px / 0.09);
                float v = (RM_Noise3(float3(p / 0.8, t * 0.04)) - 0.5) * 0.5;
                [branch] if (k2 > 0) v += (RM_Noise3(float3(q1 / 0.27 + 3.1, t * 0.07)) - 0.5) * 0.3 * k2;
                [branch] if (k3 > 0) v += (RM_Noise3(float3(q2 / 0.09 + 7.7, t * 0.11)) - 0.5) * 0.2 * k3;
                return 0.5 + v * 0.616 / sqrt(0.25 + 0.09 * k2 * k2 + 0.04 * k3 * k3);
            }
            float HoleField(float2 p, float t, float px)
            {
                float2 q1 = float2(p.x * 0.6 + p.y * 0.8, -p.x * 0.8 + p.y * 0.6);
                float k2 = smoothstep(0.5, 0.25, px / 0.05);
                float v = (RM_Noise3(float3(p / 0.14 + 1.3, t * 0.09)) - 0.5) * 0.65;
                [branch] if (k2 > 0) v += (RM_Noise3(float3(q1 / 0.05 + 5.9, t * 0.15)) - 0.5) * 0.35 * k2;
                return 0.5 + v * 0.738 / sqrt(0.4225 + 0.1225 * k2 * k2);
            }
            // the threshold a field about 0.5 +- sd is over for a share c of its area (the logistic's stand-in for the normal's)
            float ShareAbove(float c, float sd) { c = clamp(c, 0.02, 0.98); return 0.5 + sd * 0.6 * log((1 - c) / c); }

            // a grid read smoothly (cubic B-spline from four bilinear reads): the caustics' 8 cm cells near the camera were
            // squares (12-22)
            half SmoothRead(TEXTURE2D_PARAM(tex, smp), float2 uv, float2 size)
            {
                float2 p = uv * size - 0.5, i = floor(p), f = p - i;
                float2 f2 = f * f, f3 = f2 * f;
                float2 w0 = (1 - 3 * f + 3 * f2 - f3) / 6, w1 = (4 - 6 * f2 + 3 * f3) / 6, w2 = (1 + 3 * f + 3 * f2 - 3 * f3) / 6, w3 = f3 / 6;
                float2 g0 = w0 + w1, g1 = w2 + w3;
                float2 h0 = (i - 0.5 + w1 / g0) / size, h1 = (i + 1.5 + w3 / g1) / size;
                return g0.y * (g0.x * SAMPLE_TEXTURE2D_LOD(tex, smp, float2(h0.x, h0.y), 0).r + g1.x * SAMPLE_TEXTURE2D_LOD(tex, smp, float2(h1.x, h0.y), 0).r)
                     + g1.y * (g0.x * SAMPLE_TEXTURE2D_LOD(tex, smp, float2(h0.x, h1.y), 0).r + g1.x * SAMPLE_TEXTURE2D_LOD(tex, smp, float2(h1.x, h1.y), 0).r);
            }

            // the reflected ray marched through the depth buffer: what it meets (rgb) and how sure (a). Steps from 20 cm
            // growing by 30 % (26 m in 14), the first shortened by a pixel's own jitter (no banding), the hit halved 4 times
            half4 March(float3 startWS, float3 dirWS, float jitter)
            {
                float3 q = TransformWorldToView(startWS);
                float3 d = normalize(TransformWorldToViewDir(dirWS));
                float toward = smoothstep(0.35, -0.05, d.z);         // a ray coming back at the camera finds nothing on screen
                if (toward <= 0) return 0;
                float stepLen = 0.2;
                q += d * stepLen * (jitter - 1);
                [loop] for (int s = 0; s < 20; s++)
                {
                    if (s >= (int)_SSRSteps) break;
                    float3 prev = q;
                    q += d * stepLen;
                    float4 sp = ComputeScreenPos(TransformWViewToHClip(q));
                    float2 uv = sp.xy / sp.w;
                    if (any(uv < 0) || any(uv > 1) || -q.z <= 0.01) break;
                    float sceneZ = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float rayZ = -q.z;
                    if (rayZ > sceneZ + 0.02)
                    {
                        if (rayZ > sceneZ + 0.5 + stepLen * 1.5) break;     // passed behind something: no hit
                        float3 lo = prev, hi = q;
                        [unroll] for (int b = 0; b < 4; b++)
                        {
                            float3 mid = (lo + hi) * 0.5;
                            float4 mp = ComputeScreenPos(TransformWViewToHClip(mid));
                            float mz = LinearEyeDepth(SampleSceneDepth(mp.xy / mp.w), _ZBufferParams);
                            if (-mid.z > mz) hi = mid; else lo = mid;
                        }
                        float4 hp = ComputeScreenPos(TransformWViewToHClip(hi));
                        float2 huv = hp.xy / hp.w;
                        float2 edge = smoothstep(0, 0.08, huv) * smoothstep(1, 0.92, huv);
                        return half4(SampleSceneColor(huv), toward * edge.x * edge.y * (1 - s / 20.0 * 0.5));
                    }
                    stepLen *= 1.3;
                }
                return 0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 xz = i.positionOS.xz;
                float t = _WaterTime;
                // the data grids (float, no mips) read at their one level
                float4 info = SAMPLE_TEXTURE2D_LOD(_Info, sampler_Info, uv, 0);
                float churn = info.w;
                // how much water one pixel covers (m, the longer way)
                float px = max(max(length(ddx(xz)), length(ddy(xz))), 1e-4);

                // the solved surface's slope: central differences 1 - 4 cells apart, wider where a pixel covers several (the
                // slope over the pixel, not a sample of it); what the wide stencil smooths away goes into the roughness
                float span = clamp(px * _Grid.w, 1, 4);
                float2 texel = span / _Size.zw;
                float hC = SurfaceH0(uv);      // (the domes' slopes are the boil's own normal, below)
                float hE = SurfaceH0(uv + float2(texel.x, 0)), hW = SurfaceH0(uv - float2(texel.x, 0));
                float hN = SurfaceH0(uv + float2(0, texel.y)), hS = SurfaceH0(uv - float2(0, texel.y));
                float2 slope = float2(hE - hW, hN - hS) * (0.5 * _Grid.w / span);
                float lost = 0.0025 * saturate((span - 1) / 3);

                // the fine ripples the gusts raise: capillary-gravity waves ~18 and ~7 cm long drifting downwind at their own
                // speeds (0.53 and 0.34 m/s), a fifth as strong between the gusts, each faded where a pixel cannot hold it
                float gust = RM_Gusts(xz, t);
                float2 wf = RM_WindFrame(xz);
                float amp = _Ripples * (0.2 + 0.8 * gust);
                float k1 = smoothstep(1.2, 3.0, 0.09 / px), k2 = smoothstep(1.2, 3.0, 0.035 / px);
                float2 fine = 0;
                [branch] if (k1 > 0)
                {
                    float4 r1 = RM_NoiseD(float3((wf.x - 0.53 * t) / 0.09, wf.y / 0.15, t * 0.8));
                    fine += r1.yz * float2(1, 0.6) * k1;
                    [branch] if (k2 > 0)
                    {
                        float4 r2 = RM_NoiseD(float3((wf.x - 0.34 * t) / 0.035 + 7.7, wf.y / 0.05 + 3.1, t * 1.9));
                        fine += r2.yz * float2(1, 0.7) * 0.6 * k2;
                    }
                }
                fine *= amp;
                lost += amp * amp * 0.4 * ((1 - k1 * k1) + 0.36 * (1 - k2 * k2));
                float2 fineXZ = fine.x * RM_WIND_DIR + fine.y * float2(-RM_WIND_DIR.y, RM_WIND_DIR.x);
                // the tongue: the current quickens toward the lip (and into the grates), to 2.5 m/s over the last metre, and
                // draws what it carries out into streaks along it - ridges a few centimetres across riding with the water
                // (12-21 night; the pond's last metre was one flat dark band)
                float2 flowV = SAMPLE_TEXTURE2D_LOD(_Flow, sampler_Flow, uv, 0).xy;
                float vlen = length(flowV);
                float kv = smoothstep(0.6, 1.6, vlen), kp = smoothstep(1.2, 3.0, 0.05 / px);
                float2 tongue = 0;
                [branch] if (kv * kp > 0)
                {
                    float2 fd = flowV / vlen, fp = float2(-fd.y, fd.x);
                    float4 st = RM_NoiseD(float3(dot(xz, fp) / 0.05, (dot(xz, fd) - vlen * t) / (0.3 * vlen), 3.7));
                    tongue = (fp * st.y + fd * st.z * 0.15) * 0.07 * kv * kp;
                }
                lost += kv * 0.006 * (1 - kp * kp);
                // chop where the jet churns it
                float2 chop = 0;
                [branch] if (churn > 0.01)
                {
                    float kc = smoothstep(1.2, 3.0, 0.11 / px);
                    chop = RM_NoiseD(float3(xz / 0.11, t * 5.0)).yz * 0.9 * churn * kc;
                    lost += churn * churn * 0.15 * (1 - kc * kc);
                }
                float2 tilt = slope + fineXZ + chop + tongue;
                float3 nOS = normalize(float3(-tilt.x, 1, -tilt.y));
                float3 n = normalize(TransformObjectToWorldNormal(nOS));
                float3 up = normalize(TransformObjectToWorldNormal(float3(0, 1, 0)));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(n, V));
                // GGX alpha squared: the surface's own and the slopes filtered out above
                float a2 = _Roughness * _Roughness * _Roughness * _Roughness + lost;
                float alpha = sqrt(a2);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 ambient = SampleSH(up);

                // what lies under it, bent by the surface (never something standing in front of the water)
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;
                float rawHere = SampleSceneDepth(suv);
                float thick0 = max(LinearEyeDepth(rawHere, _ZBufferParams) - eye, 0);
                float3 bend = TransformWorldToViewDir(n - up);
                float2 ruv = suv + bend.xy * _Refraction * saturate(thick0 / 0.5);
                float rawR = SampleSceneDepth(ruv);
                if (LinearEyeDepth(rawR, _ZBufferParams) < eye - 0.02) { ruv = suv; rawR = rawHere; }
                half3 under = SampleSceneColor(ruv);
                float3 floorWS = ComputeWorldSpacePosition(ruv, rawR, UNITY_MATRIX_I_VP);
                float3 floorOS = TransformWorldToObject(floorWS);
                float pathView = min(distance(floorWS, i.positionWS), 12.0);
                float over = clamp(_Level.x + hC - floorOS.y, 0, 6);  // water over what is seen

                // the sun down to it through the water, focused by the surface (the caustics' threads faded where a pixel
                // covers several); the light scattered back on the way
                float2 cuv = (floorOS.xz + _SunShift.xy * over - _Grid.xy) / _Size.xy;
                half caustic = SmoothRead(TEXTURE2D_ARGS(_Caustic, sampler_Caustic), cuv, _Size.zw);
                caustic = lerp(1.0, caustic, _CausticStrength * smoothstep(0.25, 0.08, px));
                half shadowThere = MainLightRealtimeShadow(TransformWorldToShadowCoord(floorWS));
                half sunShare = 0.62 * shadowThere;
                half3 Tsun = exp(-(_Deep.xyz + _Deep.w * 0.5) * over * _SunShift.w);    // (half the scattered light goes on down)
                half3 Tview = exp(-(_Deep.xyz + _Deep.w) * pathView);
                half3 lit = under * ((1 - sunShare) + sunShare * Tsun * caustic);
                half3 scatter = _ScatterColor.rgb * (ambient + sun.color * saturate(sun.direction.y) * 0.6 * sun.shadowAttenuation);
                half3 body = lit * Tview + scatter * (1 - Tview);
                // where the jet's plume of bubbles fills the water, the light they scatter back up turns it a milky pale
                // green-blue, the more the denser the plume (12-22: between the boil's lumps the water was dark and clear)
                [branch] if (churn > 0.01)
                {
                    half3 milky = _FoamColor.rgb * half3(0.58, 0.86, 0.82) * (ambient * 0.9 + sun.color * 0.5 * lerp(0.4, 1.0, sun.shadowAttenuation));
                    body = lerp(body, milky, saturate(churn * 1.6) * 0.8);
                }

                // the reflection: marched where the water reflects enough for it to show
                float3 R = reflect(-V, n);
                half3 env = GlossyEnvironmentReflection(R, i.positionWS, sqrt(alpha), 1);
                float Fmacro = 0.02 + 0.98 * pow(1 - saturate(dot(up, V)), 5);
                float ssrWeight = smoothstep(0.035, 0.06, Fmacro) * saturate(1 - alpha * 4);
                half4 ssr = 0;
                [branch] if (_SSRSteps > 0.5 && ssrWeight > 0)
                {
                    float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                    ssr = March(i.positionWS + n * 0.02, R, jitter);
                    ssr.a *= ssrWeight;
                }
                half3 refl = lerp(env, ssr.rgb, ssr.a);
                half F = 0.02 + 0.98 * pow(1 - NdotV, 5);
                half3 col = lerp(body, refl, F);

                // the sun's glints (the filtered slopes widen them)
                float3 H = normalize(sun.direction + V);
                float NdotH = saturate(dot(n, H));
                float dd = NdotH * NdotH * (a2 - 1) + 1;
                float D = a2 / (PI * dd * dd);
                float Fh = 0.02 + 0.98 * pow(1 - saturate(dot(H, V)), 5);
                col += sun.color * min(D * Fh * 0.25 / max(NdotV, 0.08) * saturate(dot(n, sun.direction)), 60.0) * _Glint / 14.0 * sun.shadowAttenuation;

                // foam and white water, worked out only where there is some. The foam the current carries lies in patches with
                // ragged edges and holes (where water wells up it pushes the foam aside): as much of the water under them as
                // the solver's foam says - most of it near the fall, breaking into islands and flecks further off. Where the
                // jet churns, white water over all of it: domes welling up and spreading (0.9 m, a second or two each - the
                // plume's bubbles surfacing) with lumps on them, their sunward sides lit, their lee and the hollows between in
                // their own shade, and between the domes the milky water. (12-22: a 7 cm web of lines over all of it read as a
                // cracked tile floor; 26 cm cells, a giraffe's coat; the iso-lines of a noise, a pen's doodles.)
                half3 foamLit = _FoamColor.rgb * (ambient * 0.9 + sun.color * (0.3 + 0.7 * saturate(dot(n, sun.direction))) * lerp(0.4, 1.0, sun.shadowAttenuation));
                float foam = SAMPLE_TEXTURE2D_LOD(_Foam, sampler_Foam, uv, 0).r;
                [branch] if (foam + churn > 0.03)
                {
                    // a grain of bubbles in all of it, near only
                    float grain = 1;
                    float kg = smoothstep(1.2, 3.0, 0.035 / px);
                    [branch] if (kg > 0) grain = lerp(1.0, 0.8 + 0.35 * RM_Noise3(float3(xz / 0.035, t * 0.5)), kg);
                    // how much of the water the foam covers (the solver's 0.15: none, 1.75: all) and how much of that is holes
                    float c = pow(saturate((foam - 0.15) / 1.6), 0.9);
                    [branch] if (c > 0.005)
                    {
                        float hole = lerp(0.4, 0.1, c);
                        float cov = c * (1 - hole);
                        half dense = 1;
                        float kp = smoothstep(0.4, 0.2, px);          // the patches can be drawn (their 0.8 m octave)
                        [branch] if (kp > 0)
                        {
                            // swirled by the curl of a noise, carried by the current in two phases whose fields are blended
                            // (and their spread restored) before they are cut: one foam reshaping, never two laid over
                            float2 flow = SAMPLE_TEXTURE2D_LOD(_Flow, sampler_Flow, uv, 0).xy;
                            const float cycle = 3.0;
                            float ph0 = frac(t / cycle), ph1 = frac(t / cycle + 0.5);
                            float wph = 1 - abs(1 - 2 * ph0);
                            float spread = 1 / sqrt(wph * wph + (1 - wph) * (1 - wph));
                            float4 sw = RM_NoiseD(float3(xz / 0.7, t * 0.15));
                            float2 pq = xz + float2(-sw.z, sw.y) * 0.05;
                            float2 pA = pq - flow * cycle * ph1 + 7.3, pB = pq - flow * cycle * ph0;
                            float f = 0.5 + (lerp(FoamField(pA, t, px), FoamField(pB, t, px), wph) - 0.5) * spread;
                            float t1 = ShareAbove(c, 0.09), e1 = 0.012 + 0.4 * px;
                            // a thinner, greyer rim to each patch, its middle the densest
                            float patchCov = smoothstep(t1 - e1, t1 + e1 + 0.05, f);
                            dense = lerp(0.85, 1.05, saturate((f - t1) / 0.12));
                            float holesCov = 1 - hole;
                            float kh = smoothstep(0.07, 0.035, px);    // its holes can be drawn
                            [branch] if (kh > 0)
                            {
                                float hf = 0.5 + (lerp(HoleField(pA, t, px), HoleField(pB, t, px), wph) - 0.5) * spread;
                                float th = ShareAbove(1 - hole, 0.12), e2 = 0.02 + px * 0.6;
                                holesCov = lerp(holesCov, smoothstep(th - e2, th + e2, hf), kh);
                            }
                            cov = lerp(cov, patchCov * holesCov, kp);
                        }
                        // thin foam lets the water show through; a faint veil of bubbles round it
                        col = lerp(col, foamLit * grain * dense, saturate(cov * lerp(0.7, 1.0, c) + c * 0.06));
                    }
                    // the white water
                    [branch] if (churn > 0.01)
                    {
                        float4 bd = RM_NoiseD(float3(xz / 0.9, t * 0.7));
                        float4 b2 = RM_NoiseD(float3(xz / 0.3 + 5.3, t * 1.9));
                        float cover = churn * 1.5 - 0.25 + ((bd.x - 0.5) * 2.6 + (b2.x - 0.5) * 0.9 * smoothstep(1.2, 3.0, 0.3 / px)) * saturate(churn * 4);
                        float2 dslope = (bd.yz * 0.333 + b2.yz * 0.267) * saturate(churn);
                        float kc = smoothstep(1.2, 3.0, 0.08 / px);
                        [branch] if (kc > 0) dslope += RM_NoiseD(float3(xz / 0.08 + 2.1, t * 3.1)).yz * 0.15 * kc * saturate(churn * 2);
                        float3 dome = normalize(TransformObjectToWorldNormal(normalize(float3(-dslope.x, 1, -dslope.y))));
                        half occl = lerp(0.66, 1.0, saturate((bd.x - 0.2) * 1.4 + (b2.x - 0.5) * 0.6));
                        half3 boilLit = _FoamColor.rgb * (ambient * 0.85 * occl + sun.color * (0.2 + 0.95 * saturate(dot(dome, sun.direction)))
                                                                                    * lerp(0.45, 1.0, sun.shadowAttenuation) * lerp(0.8, 1.0, occl));
                        col = lerp(col, boilLit * grain, saturate(cover) * 0.97);
                    }
                }

                // where it meets the stone: a thin bright line
                half contact = 1 - saturate(thick0 / 0.045);
                col = lerp(col, foamLit * 0.85, contact * 0.3);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
