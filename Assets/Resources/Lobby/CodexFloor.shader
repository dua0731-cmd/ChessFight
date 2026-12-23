// R1135 ⑤: the floor a piece of 기물 도감 does its skill on (RagdollLab/CodexSkillShow.cs). It opens from the stand under the piece
// and closes again round it: only what lies within _Round is there, thinning out at its rim over what is behind (the page's
// hall, PageHall.shader), so there is no edge of a picture. A board of the lobby's woods under the show's key lamp alone:
// a lamp without the floor's rendering layer (they draw the pieces' form) leaves it out.
Shader "ChessFight/Codex Floor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Board", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Round ("Middle x, middle z, radius, how much of it thins out", Vector) = (0, 0, 0, 1)
        _Gloss ("Highlight", Range(0, 1)) = 0.1
        _Ambient ("Sky ambient", Range(0, 2)) = 0.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _Round;
        half4 _BaseColor;
        half _Gloss, _Ambient;
        CBUFFER_END

        // How much of the floor is there.
        half Open(float3 positionWS)
        {
            float k = saturate((_Round.z - distance(positionWS.xz, _Round.xy)) / max(_Round.w, 0.001));
            return k * k * (3 - 2 * k);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            #define FLOOR_LAYER 32u   // CodexSkillShow.FloorLayer

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half3 Lit(Light light, float3 n, float3 v, half3 albedo)
            {
                if ((light.layerMask & FLOOR_LAYER) == 0) return 0;
                half nl = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                half spec = pow(saturate(dot(n, SafeNormalize(light.direction + v))), 60) * _Gloss * nl;
                return (albedo * nl + spec) * light.color * light.distanceAttenuation;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half open = Open(i.positionWS);
                clip(open - 0.004);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.uv, _BaseMap)).rgb * _BaseColor.rgb;
                float3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 c = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                half4 shadowMask = half4(1, 1, 1, 1);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    c += Lit(GetAdditionalLight(lightIndex, i.positionWS, shadowMask), n, v, albedo);
                LIGHT_LOOP_END
                #endif
                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                ao = GetScreenSpaceAmbientOcclusion(screenUV).indirectAmbientOcclusion;
                #endif
                c += SampleSH(n) * albedo * _Ambient * ao;
                return half4(c, open);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                clip(Open(i.positionWS) - 0.5);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
