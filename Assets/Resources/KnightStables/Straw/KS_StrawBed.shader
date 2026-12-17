// R1072 12-17 · the knight stables' bucking stalls straw: its loose strands as particles (KnightStablesStraw.cs). Each
// strand is read from a buffer by vertex number (KS_StrawCommon.hlsl) and drawn as a thin tapering ribbon in two
// pieces, in the strand picture's colour bands (z3_straw_strand.png, u across a strand, v along it). Where a piece
// stands or sits the press map lays the strands down onto the floor and shoves them aside, the rim heaves a little,
// and the dent is a little darker (packed straw in its own shade). Opaque, both sides, casts and takes shadows.
Shader "ChessFight/Knight Stables Straw Bed"
{
    Properties
    {
        _StrandMap ("Strands (u across, v along)", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _DentShade ("Dent darkening", Range(0, 1)) = 0.3
        _Translucency ("Sun through a strand", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _StrandMap_ST;
            half4 _Tint;
            half _DentShade, _Translucency;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "KS_StrawCommon.hlsl"

            TEXTURE2D(_StrandMap); SAMPLER(sampler_StrandMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 shade : TEXCOORD3;      // litter depth shade, press
                float fog : TEXCOORD4;
            };

            Varyings vert (uint vid : SV_VertexID)
            {
                KS_StrawPoint p = KS_StrawVertex(vid);
                Varyings o;
                o.positionWS = TransformObjectToWorld(p.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(p.normalOS);
                o.uv = p.uv;
                o.shade = float2(p.shade, p.press);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_StrandMap, sampler_StrandMap, i.uv).rgb * _Tint.rgb;
                albedo *= i.shade.x * (1.0 - _DentShade * saturate(i.shade.y));
                float3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half lit = sun.shadowAttenuation * sun.distanceAttenuation;
                half wrap = saturate((dot(n, sun.direction) + 0.4) / 1.4);
                half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half through = pow(saturate(dot(-V, sun.direction)), 4.0) * _Translucency;
                half3 c = albedo * (SampleSH(n) + sun.color * lit * (wrap + through));
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "KS_StrawCommon.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 vert (uint vid : SV_VertexID) : SV_POSITION
            {
                KS_StrawPoint p = KS_StrawVertex(vid);
                float3 ws = TransformObjectToWorld(p.positionOS);
                float3 nws = TransformObjectToWorldNormal(p.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - ws);
            #else
                float3 L = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, L));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }

            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "KS_StrawCommon.hlsl"

            float4 vert (uint vid : SV_VertexID) : SV_POSITION
            {
                return TransformObjectToHClip(KS_StrawVertex(vid).positionOS);
            }

            half frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
