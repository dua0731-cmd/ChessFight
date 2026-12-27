// R1123 12-25 · the shade under the loose stones on a sieve (JewelSieveGems: a flat patch a stone, just over the net). Only
// the net's wires take it: what lies deeper than the patch (the pit through the holes) is left alone, by the depth picture.
// uv: the patch from -1 to 1; colour's alpha: how dark (a stone in the air throws less).
Shader "ChessFight/VFX/Jewel Contact"
{
    Properties { _Color ("Shade", Color) = (0.03, 0.025, 0.05, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shade"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct In { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Out { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float deep : TEXCOORD1; half4 color : COLOR; };
            Out vert (In i)
            {
                Out o;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.deep = -TransformWorldToView(p).z;
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }
            half4 frag (Out i) : SV_Target
            {
                float r = dot(i.uv, i.uv);
                clip(1 - r);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                half on = 1 - saturate((scene - i.deep - 0.02) * 12);
                half a = (1 - r) * (1 - r) * 0.6 + saturate(1 - r * 2.2) * 0.4;
                return half4(_Color.rgb, a * i.color.a * on);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
