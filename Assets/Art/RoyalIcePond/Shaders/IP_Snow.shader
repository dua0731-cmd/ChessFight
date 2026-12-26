// R1120 (12-21, the user: "전체적인 눈 배치랑 눈 그래픽을 업그래이드 시켜 봐 사진같이 어색한 부분이 많아"): the royal ice
// pond's snow (the "IP | snow" slot: caps, drifts, slopes, the festival ground). URP Lit read it as wet plaster - the sky's
// reflection at grazing angles turned the pier mounds into glass domes and gave the drifts a plastic rim - so the snow has
// its own light, after the Flag Drill Yard's lit shader (ChessFight/Flag Drill Yard Lit, R1080: same passes, same
// SRP-batcher block, URP's own light loop):
//   sun diffuse      Lambert plus the light that creeps past the terminator inside the snow: wrapped Lambert
//                    (N.L + w) / (1 + w), its excess over Lambert tinted by _ScatterColor (the blue-white of lit snow's
//                    shoulders and edges)
//   sheen            a broad, faint normalised Blinn-Phong (F0 0.04): snow is matte, no sky reflection at all
//   sparkle          ice crystals: world cells of 1 / _SparkleScale m, a share of them (_SparkleDensity) holding a round
//                    crystal whose facet is the surface normal tipped at random (_SparkleSpread); it flashes when its facet
//                    halves the sun and the eye (N.H to _SparkleSharpness). Where a cell would shrink under three pixels
//                    the cells double by octaves (two octaves blended), so the crystals stay pixel-sharp dots at the game
//                    camera's 5 - 20 m instead of vanishing (the first cut faded them out there: no sparkle in play), and
//                    fade out far away (_SparkleFade)
//   fine grain       the snow tile's own normal map again at _GrainTiling times the tiling (whiteout blend), faded with
//                    distance
//   sky              the scene's ambient spherical harmonics, desaturated by _AmbientDesat (the shade stays blue-white,
//                    not ultramarine), screen-space occlusion if the renderer has it; crystals turned to the zenith flash
//                    with the sky's light too (_SkyGlint), so the shade sparkles a little
//   highlights       roll off from _Knee instead of clipping: the first cut's lit snow sat at 255 in every shot, a flat
//                    white paper with no form (the drifts read as cut-outs) and the crystals' flashes lost in it; the
//                    flashes go on top, after the roll-off
// Passes as the game's own lit shaders: ShadowCaster and DepthOnly (CFShadowCaster.hlsl), DepthNormals (SSAO).
Shader "ChessFight/Royal Ice Pond Snow"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _GrainTiling ("Fine grain: the normal map again at this many times the tiling", Float) = 5.3
        _Grain ("Fine grain strength", Range(0, 2)) = 0.6
        _GrainFade ("Fine grain fades out from x to y metres", Vector) = (5, 18, 0, 0)
        _Wrap ("Light past the terminator", Range(0, 1)) = 0.55
        _ScatterColor ("Light inside the snow (linear)", Color) = (0.62, 0.8, 1.0, 1)
        _Scatter ("Its strength", Range(0, 2)) = 0.7
        _Sheen ("Sheen smoothness", Range(0, 1)) = 0.3
        _SheenStrength ("Sheen strength", Range(0, 4)) = 1
        _AmbientDesat ("Sky light desaturated", Range(0, 1)) = 0.4
        _Rim ("Soft rim from the sky", Range(0, 1)) = 0.15
        _SparkleScale ("Sparkle cells per metre", Float) = 55
        _SparkleDensity ("Share of cells holding a crystal", Range(0, 1)) = 0.4
        _SparkleSpread ("Crystal facets tipped from the surface", Range(0, 1)) = 0.45
        _SparkleSharpness ("Flash exponent", Float) = 300
        _SparkleStrength ("Flash strength", Float) = 12
        _SparkleFade ("Sparkles fade out from x to y metres", Vector) = (14, 34, 0, 0)
        _SkyGlint ("Crystals flashing with the sky", Float) = 2.5
        _Knee ("Highlights roll off from", Range(0.5, 1)) = 0.75
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // One material block for every pass (the SRP batcher wants the same in each).
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale, _GrainTiling, _Grain;
            float4 _GrainFade;
            half _Wrap;
            half4 _ScatterColor;
            half _Scatter, _Sheen, _SheenStrength, _AmbientDesat, _Rim;
            float _SparkleScale;
            half _SparkleDensity, _SparkleSpread, _SparkleSharpness, _SparkleStrength;
            float4 _SparkleFade;
            half _SkyGlint, _Knee;
            half _Cull;
        CBUFFER_END

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);

        struct IPSAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct IPSVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half fog : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        IPSVaryings IPSVertex(IPSAttributes v)
        {
            IPSVaryings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // The surface normal: the tile's normal map, and (grain > 0) the same map again finer, whiteout-blended.
        half3 IPSNormal(IPSVaryings i, half grain)
        {
            half3 n = normalize(i.normalWS);
            half tangentLength = dot(i.tangentWS.xyz, i.tangentWS.xyz);
            if (tangentLength > 1e-4)   // a mesh with no tangents keeps its face normal
            {
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv * _GrainTiling + 0.37), grain);
                half3 nt = normalize(half3(a.xy + b.xy, a.z * b.z));
                half3 t = i.tangentWS.xyz * rsqrt(tangentLength);
                half3 bt = (i.tangentWS.w > 0.0 ? 1.0 : -1.0) * cross(n, t);
                n = normalize(nt.x * t + nt.y * bt + nt.z * n);
            }
            return n;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex IPSVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            // the skills light the pieces alone by rendering layers (PipelineSettings.LightPiecesOnly), as GfxLit.shader
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Dave Hoskins' hash: three numbers 0 .. 1 from a cell.
            float3 IPSHash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // One light: Lambert, the light past the terminator (tinted), the faint sheen.
            half3 IPSDirect(half3 albedo, half3 n, half3 v, half3 l, half3 radiance, half exponent)
            {
                half nl = dot(n, l);
                half lambert = saturate(nl);
                half wrapped = saturate((nl + _Wrap) / (1.0 + _Wrap));
                half band = saturate(wrapped - lambert);
                half3 diffuse = albedo * (lambert + band * _Scatter * _ScatterColor.rgb);
                half3 h = SafeNormalize(l + v);
                half spec = (exponent + 8.0) * 0.125 * pow(saturate(dot(n, h)), exponent) * lambert * 0.04 * _SheenStrength;
                return radiance * (diffuse + spec);
            }

            // One octave of crystals: cells of 1 / scale m, `aa` the cell's size in pixels' worth (for the spot's edge).
            half IPSSparkleAt(float3 p, float scale, half3 n, half3 h, float pixels)
            {
                float3 q = p * scale;
                float3 cell = floor(q);
                float3 h1 = IPSHash33(cell);
                float3 h2 = IPSHash33(cell + 17.31);
                float d = length(q - cell - (0.25 + 0.5 * h2));      // to the crystal's centre, in cells
                half spot = saturate((0.3 - d) * pixels + 0.5);
                half3 facet = normalize(n + (IPSHash33(cell + 41.7) * 2.0 - 1.0) * _SparkleSpread);
                half flash = pow(saturate(dot(facet, h)), _SparkleSharpness);
                half here = step(h1.x, _SparkleDensity);
                return flash * spot * here * (0.6 + 0.8 * h1.y);
            }

            // The crystals' flash at p for the light l (0 .. 1 before the strength): the octave whose cells are three
            // pixels or more across, blended into the next one up as the camera backs off. The derivatives come from p,
            // never from a branch.
            half IPSSparkle(float3 p, half3 n, half3 v, half3 l)
            {
                float footprint = max(length(fwidth(p)), 1e-5);                    // metres per pixel here
                float level = max(0.0, log2(footprint * _SparkleScale * 3.0));
                float l0 = floor(level);
                float s0 = _SparkleScale * exp2(-l0);
                float pixels = 1.0 / max(footprint * s0, 1e-4);                     // pixels per cell of octave l0
                half3 h = SafeNormalize(l + v);
                half a = IPSSparkleAt(p, s0, n, h, pixels);
                half b = IPSSparkleAt(p, s0 * 0.5, n, h, pixels * 2.0);
                half far = 1.0 - smoothstep(_SparkleFade.x, _SparkleFade.y, distance(p, GetCameraPositionWS()));
                return lerp(a, b, level - l0) * far;
            }

            // Highlights roll off towards 1 from the knee instead of clipping (the hue kept: the largest channel decides).
            half3 IPSShoulder(half3 c)
            {
                half m = max(c.r, max(c.g, c.b));
                half t = m <= _Knee ? m : _Knee + (1.0 - _Knee) * (1.0 - exp(-(m - _Knee) / (1.0 - _Knee)));
                return c * (t / max(m, 1e-4));
            }

            half4 frag(IPSVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float dist = distance(i.positionWS, GetCameraPositionWS());
                half grain = _Grain * (1.0 - smoothstep(_GrainFade.x, _GrainFade.y, dist));
                half3 n = IPSNormal(i, grain);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half exponent = exp2(10.0 * _Sheen + 1.0);

            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                half aoIndirect = ao.indirectAmbientOcclusion, aoDirect = ao.directAmbientOcclusion;
            #else
                half aoIndirect = 1.0, aoDirect = 1.0;
            #endif

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = v;
                d.normalizedScreenSpaceUV = screenUV;
                d.shadowMask = half4(1, 1, 1, 1);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #if defined(_LIGHT_LAYERS)
                uint layers = GetMeshRenderingLayer();
            #endif

                // The sun: diffuse, sheen and the crystals' flashes.
                Light sun = GetMainLight(shadowCoord, i.positionWS, d.shadowMask);
                half3 sunRadiance = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * aoDirect);
                half sparkle = IPSSparkle(i.positionWS, n, v, sun.direction) * saturate(dot(n, sun.direction));
                half3 colour = 0, glints = 0;
            #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(sun.layerMask, layers))
            #endif
                {
                    colour += IPSDirect(albedo, n, v, sun.direction, sunRadiance, exponent);
                    glints += sunRadiance * sparkle * _SparkleStrength;
                }

                // The sky: its spherical harmonics, a little less blue, and a soft rim at the silhouettes.
                half3 sky = SampleSH(n);
                sky = lerp(sky, dot(sky, half3(0.2126, 0.7152, 0.0722)).xxx, _AmbientDesat);
                half rim = 1.0 - saturate(dot(n, v));
                colour += albedo * sky * aoIndirect * (1.0 + _Rim * rim * rim * rim);
                // other crystals (cells shifted) turned to the zenith flash with the sky's own light, in the shade too
                half skyFlash = IPSSparkle(i.positionWS + 3.7, n, v, half3(0, 1, 0)) * saturate(n.y);
                glints += SampleSH(half3(0, 1, 0)) * (skyFlash * _SkyGlint * aoIndirect);

                // The lamps and anything else that lights it (URP's own loop: Forward+ clusters or the per-object list).
            #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                AmbientOcclusionFactor noAo;
                noAo.indirectAmbientOcclusion = 1.0;
                noAo.directAmbientOcclusion = aoDirect;
                InputData inputData = d;   // URP's loop macros read `inputData`
            #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, noAo);
                #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                #endif
                        colour += IPSDirect(albedo, n, v, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation), exponent);
                }
            #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, noAo);
                #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                #endif
                        colour += IPSDirect(albedo, n, v, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation), exponent);
                LIGHT_LOOP_END
            #endif

                colour = IPSShoulder(colour) + glints;
                colour = MixFog(colour, i.fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex CFShadowVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        // The renderer's SSAO reads the normals from here (URP Lit's DepthNormals rule, the normal map included).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex IPSVertex
            #pragma fragment fragNormals
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            void fragNormals(IPSVaryings i, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = IPSNormal(i, 0.0);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normalize(n));
                outNormalWS = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(n), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
