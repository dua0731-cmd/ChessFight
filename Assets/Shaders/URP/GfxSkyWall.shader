// R1178: the game's sky (GfxSky.shader) on a wall that hides what stands behind it (ChessFight.PawnRush.SectionCourtSky):
// each point of the wall shows the sky in the direction it is seen in, so the wall cannot be told from the sky round it.
// The mapping and the numbers are GfxSky's: change the two together. Opaque and in the depth, no light, no fog (the sky has
// none either), and only from its front.
Shader "ChessFight/Gfx Sky Wall"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Sky (equirectangular, Blender's frame)", 2D) = "black" {}
        _Exposure ("Brightness", Float) = 1
        _Turn ("Turn about the vertical (degrees)", Float) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Panorama); SAMPLER(sampler_Panorama);
        CBUFFER_START(UnityPerMaterial)
        half _Exposure, _Turn;
        half4 _Tint;
        CBUFFER_END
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
                float3 d = normalize(i.positionWS - GetCameraPositionWS());
                float s, c;
                sincos(radians(_Turn), s, c);
                d.xz = float2(d.x * c - d.z * s, d.x * s + d.z * c);
                // Unity (x, y, z) is Blender (x, z, y); then Blender's environment mapping.
                float3 b = float3(d.x, d.z, d.y);
                float2 uv = float2(0.5 - atan2(b.y, b.x) / (2.0 * PI), atan2(b.z, length(b.xy)) / PI + 0.5);
                half3 col = SAMPLE_TEXTURE2D_LOD(_Panorama, sampler_Panorama, uv, 0).rgb;
                return half4(col * _Exposure * _Tint.rgb, 1);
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
