// Lamp glass and flames of the palace (JY's look, 2026-12-27): what they give is in the baked light, here they only shine.
Shader "ChessFight/Look3 Glow"
{
    Properties
    {
        [HDR] _Glow ("Glow", Color) = (3.2, 2.56, 1.76, 1)
        _Rim ("Brighter in the middle", Range(0, 1)) = 0.35
        _Exposure ("Exposure", Float) = 0.78
        _Curve ("The picture's own film curve", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Look3Light.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Glow;
        half _Rim, _Exposure, _Curve;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings vert(float3 positionOS : POSITION, float4 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half nv = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                return half4(Look3Screen(_Glow.rgb * lerp(1, 0.45 + 0.75 * nv, _Rim), _Exposure, _Curve), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
