// Only throws shadows (JY's look, 2026-12-27): the cheap stand-ins that keep the sun off the residents of a hall whose own light is
// baked. Two sided; with a mask, what the mask leaves open lets the sun through (the glass roof seen from the sun).
Shader "ChessFight/Look3 Shade"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Covered (white)", 2D) = "white" {}
        [Toggle(_MASK)] _UseMask ("Has a mask", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _MASK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _UseMask;
            CBUFFER_END
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.positionCS = ApplyShadowClamping(TransformObjectToHClip(positionOS));
                o.uv = uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
#if defined(_MASK)
                clip(SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).r - 0.5);
#endif
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
