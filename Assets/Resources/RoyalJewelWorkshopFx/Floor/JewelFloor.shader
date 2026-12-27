// R1123 12-27 · the workshop's polished floor (JewelFloor.hlsl: the slabs and what is let into them), lit as URP's Lit lights
// stone. What it mirrors comes from the finished frame, as in the grand stair entrance hall (Shaders/Look3/Look3Mirror.shader): at
// half size each reflection is followed through the frame ("JewelFollow"), softened as far as the polish and the distance ask, and laid
// on the floor ("JewelLay"); where the frame does not show what is mirrored, the hall's own round pictures (JewelHallProbes) stand in.
// Without the followed picture (_JFMirrorOn 0: low graphics, a probe's camera) the floor mirrors the round pictures itself.
// RoyalJewelWorkshopFloor.cs makes the material, hands over the floors and draws the extra passes.
Shader "ChessFight/Jewel Floor"
{
    Properties
    {
        [NoScaleOffset] _Marble ("Marble (cloud, vein, warm, blot)", 2D) = "grey" {}
        [NoScaleOffset] _Waves ("Waves of the polish", 2D) = "grey" {}
        _Scale ("Marble's repeats a metre", Float) = 0.1667
        _Base ("Marble", Color) = (0.80, 0.788, 0.775, 1)
        _Cool ("Clouds", Color) = (0.885, 0.882, 0.90, 1)
        _Warm ("Warm patches", Color) = (0.87, 0.81, 0.73, 1)
        _Vein ("Veins", Color) = (0.56, 0.55, 0.60, 1)
        _VeinAmount ("Veins show", Range(0, 1)) = 0.9
        _Rough ("Roughness", Range(0, 1)) = 0.045
        _RoughDrift ("Roughness changes by", Range(0, 1)) = 0.12
        _Wave ("Waves lean by", Range(0, 0.1)) = 0.025
        _Knot ("Stone where slabs meet (m)", Float) = 0.17
        _SapphireDark ("Sapphire", Color) = (0.075, 0.150, 0.40, 1)
        _SapphireLight ("Sapphire, its light cut", Color) = (0.25, 0.44, 0.78, 1)
        _AmethystDark ("Amethyst", Color) = (0.25, 0.10, 0.42, 1)
        _AmethystLight ("Amethyst, its light cut", Color) = (0.56, 0.36, 0.76, 1)
        _Brass ("Brass", Color) = (0.97, 0.78, 0.40, 1)
        _Reach ("Follows a reflection for (m)", Float) = 70
        [HideInInspector] _Own ("On a moving piece: its own face, plain", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Base, _Cool, _Warm, _Vein, _SapphireDark, _SapphireLight, _AmethystDark, _AmethystLight, _Brass;
            float _Scale, _Knot, _Reach, _Own;
            half _VeinAmount, _Rough, _RoughDrift, _Wave;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "JewelFloorLit.hlsl"
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float height;
                JFFace f = Read(i, height);
                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = f.n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                BRDFData mirror = Stone(f, f.rough), stone = Stone(f, max(f.rough, 0.24));      // a lamp's glint is a soft spot, not a pin
                BRDFData none = (BRDFData)0;
                half4 mask = half4(1, 1, 1, 1);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(d.normalizedScreenSpaceUV);
                half3 light = SampleSH(f.n) * mirror.diffuse;
                UNITY_BRANCH if (_JFMirrorOn < 0.5) light += Round(f, i.positionWS, reflect(-d.viewDirectionWS, f.n), d.normalizedScreenSpaceUV) * Gives(f, d.viewDirectionWS);
                light *= ao.indirectAmbientOcclusion;

                uint layers = GetMeshRenderingLayer();
                Light sun = GetMainLight(d, mask, ao);
                #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(sun.layerMask, layers))
                #endif
                    light += LightingPhysicallyBased(stone, none, sun, f.n, d.viewDirectionWS, 0, false);

                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = d;                                    // (the loop's own name for it)
                    uint count = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light lamp = GetAdditionalLight(lightIndex, inputData, mask, ao);
                        #if defined(_LIGHT_LAYERS)
                        if (IsMatchingLightLayer(lamp.layerMask, layers))
                        #endif
                            light += LightingPhysicallyBased(stone, none, lamp, f.n, d.viewDirectionWS, 0, false);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp = GetAdditionalLight(lightIndex, inputData, mask, ao);
                        #if defined(_LIGHT_LAYERS)
                        if (IsMatchingLightLayer(lamp.layerMask, layers))
                        #endif
                            light += LightingPhysicallyBased(stone, none, lamp, f.n, d.viewDirectionWS, 0, false);
                    LIGHT_LOOP_END
                }
                #endif
                return half4(MixFog(min(light, 60), i.fogDeep.x), 1);
            }
            ENDHLSL
        }

        // what is mirrored, laid on the floor
        Pass
        {
            Name "Lay"
            Tags { "LightMode" = "JewelLay" }
            ZWrite Off
            ZTest LEqual
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment lay
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define JF_BARE
            #include "JewelFloorLit.hlsl"
            TEXTURE2D(_JFPicture); TEXTURE2D(_JFWhere);
            float4 _JFSize;

            half4 lay(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float height;
                JFFace f = Read(i, height);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 here = GetNormalizedScreenSpaceUV(i.positionCS);
                // the four small pixels round this one that lie on the same floor
                float2 q = here * _JFSize.xy - 0.5, b = floor(q), t = q - b;
                half3 seen = 0;
                float sure = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    int2 o = int2(k & 1, k >> 1), at = clamp((int2)b + o, 0, (int2)_JFSize.xy - 1);
                    half4 c = LOAD_TEXTURE2D(_JFPicture, at);
                    float w = (o.x ? t.x : 1 - t.x) * (o.y ? t.y : 1 - t.y) + 0.001;
                    w *= c.a > 0.5 && abs(LOAD_TEXTURE2D(_JFWhere, at).r - height) < 0.06 ? 1 : 0;
                    seen += c.rgb * w;
                    sure += w;
                }
                seen /= max(sure, 1e-4);
                UNITY_BRANCH if (sure < 0.0005) seen = Round(f, i.positionWS, reflect(-v, f.n), here);
                half3 c = seen * Gives(f, v) * lerp(1, GetScreenSpaceAmbientOcclusion(here).indirectAmbientOcclusion, 0.6);
                return half4(MixFogColor(c, half3(0, 0, 0), i.fogDeep.x), 0);
            }
            ENDHLSL
        }

        // each reflection followed through the frame, at half size
        Pass
        {
            Name "Follow"
            Tags { "LightMode" = "JewelFollow" }
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment follow
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #define JF_SOFTLY
            #include "JewelFloorLit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float4 _JFSize;

            float2 Seen(float4 clip)
            {
                float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                return uv;
            }
            float Deep(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            // Along the reflection in even steps across the frame. The frame's place (xy), how sure (z), how far (w).
            float4 Along(float3 from, float3 way, float reach, float grain)
            {
                float4 a = TransformWorldToHClip(from);
                float ahead = dot(way, -UNITY_MATRIX_V[2].xyz);
                if (ahead < 0) reach = min(reach, 0.96 * a.w / -ahead);                    // never behind the eye
                float4 b = TransformWorldToHClip(from + way * reach);
                float2 ua = Seen(a), ub = Seen(b), d = ub - ua;
                float cut = 1;                                                              // stop at the frame's edge
                if (ub.x < 0) cut = min(cut, ua.x / -d.x); if (ub.x > 1) cut = min(cut, (1 - ua.x) / d.x);
                if (ub.y < 0) cut = min(cut, ua.y / -d.y); if (ub.y > 1) cut = min(cut, (1 - ua.y) / d.y);
                int steps = clamp((int)(length(d * cut * _ScreenParams.xy) / 16.0), 8, 32);
                float ka = 1 / a.w, kb = 1 / b.w, last = 0;
                [loop] for (int i = 1; i <= steps; i++)
                {
                    float s = cut * min((i - grain * 0.9) / steps, 1);
                    float2 uv = ua + d * s;
                    float ray = 1 / lerp(ka, kb, s), scene = Deep(uv);
                    if (ray > scene * 1.0005 + 0.005)
                    {
                        float lo = last, hi = s;
                        [unroll] for (int j = 0; j < 5; j++)
                        {
                            float m = (lo + hi) * 0.5;
                            if (1 / lerp(ka, kb, m) > Deep(ua + d * m) + 0.002) hi = m; else lo = m;
                        }
                        uv = ua + d * hi; ray = 1 / lerp(ka, kb, hi); scene = Deep(uv);
                        if (ray - scene < 0.12 + ray * 0.02)
                        {
                            float2 e = smoothstep(0, 0.09, uv) * smoothstep(0, 0.09, 1 - uv);
                            return float4(uv, e.x * e.y, hi * kb / max(lerp(ka, kb, hi), 1e-6) * reach);
                        }
                    }
                    last = s;
                }
                return 0;
            }

            struct Out { half4 light : SV_Target0; float2 where : SV_Target1; };

            Out follow(Varyings i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 here = i.positionCS.xy * _JFSize.zw;
                // something stands before the floor here? (the frame's depth is that of a pixel beside this one: seen flat, metres nearer)
                clip(Deep(here) * 1.004 + 0.02 + fwidth(i.fogDeep.y) - i.fogDeep.y);
                float height;
                JFFace f = Read(i, height);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 r = reflect(-v, f.n), n = normalize(i.normalWS);
                r += n * max(0.004 - dot(r, n), 0);
                half3 seen = 0;
                float how = 12;                                              // (the round pictures: walls about this far)
                float grain = frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715))));
                float4 hit = Along(i.positionWS + n * 0.01, r, _Reach, grain);
                UNITY_BRANCH if (hit.z < 0.99) seen = Round(f, i.positionWS, r, here);
                UNITY_BRANCH if (hit.z > 0.01)
                {
                    seen = lerp(seen, min(SampleSceneColor(hit.xy), 8.0), hit.z);
                    how = lerp(how, hit.w, hit.z);
                }
                // the lobe of the polish, as wide as it looks from here (GGX, half its height)
                float wide = 1.28 * f.rough * f.rough * how / (how + i.fogDeep.y) * 0.5 * _JFSize.y * abs(UNITY_MATRIX_P[1][1]);
                Out o;
                o.light = half4(min(seen, 12), 1 + min(wide, 40));
                o.where = float2(height, clamp(dot(f.n, v), 0.08, 1));
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Up and down"
            Tags { "LightMode" = "JewelSoften" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #include "JewelFloorSoft.hlsl"
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(0, 1), 0, 7, 3.2); }
            ENDHLSL
        }
        Pass
        {
            Name "Across"
            Tags { "LightMode" = "JewelSoften" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #include "JewelFloorSoft.hlsl"
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(1, 0), 1, 4, 2.6); }
            ENDHLSL
        }
        Pass
        {
            Name "Smooth"
            Tags { "LightMode" = "JewelSoften" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #include "JewelFloorSoft.hlsl"
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(0, 1), 0, 3, 0.55); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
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
            ColorMask R
            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vertN
            #pragma fragment fragN
            #pragma multi_compile_instancing
            struct AttributesN { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct VaryingsN { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            VaryingsN vertN(AttributesN v)
            {
                VaryingsN o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 fragN(VaryingsN i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
