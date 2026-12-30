// R1217: the Royal Observatory's night sky on a wall that hides the course behind it (SectionCourtSky), as GfxSkyWall is the
// day's: each point shows the night in the direction it is seen in, so the wall cannot be told from the sky round it.
Shader "ChessFight/RoyalObservatory/NightSkyWall"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.012, 0.018, 0.07, 1)
        _Horizon ("Horizon", Color) = (0.05, 0.06, 0.17, 1)
        _Below ("Below the horizon", Color) = (0.01, 0.012, 0.04, 1)
        _Band ("Milky Way", Color) = (0.22, 0.15, 0.40, 1)
        _BandAxis ("Milky Way axis", Vector) = (0.35, 0.55, 0.76, 0)
        _Density ("Star density", Range(0, 1)) = 0.55
        _Bright ("Star brightness", Range(0, 4)) = 1.8
        _Twinkle ("Twinkle", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Top, _Horizon, _Below, _Band, _BandAxis;
        float _Density, _Bright, _Twinkle;
        CBUFFER_END
        #include "RO_NightSky.hlsl"
        ENDHLSL

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForwardOnly" }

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

            half4 frag(Varyings i) : SV_Target
            {
                return half4(night(i.positionWS - GetCameraPositionWS()), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
