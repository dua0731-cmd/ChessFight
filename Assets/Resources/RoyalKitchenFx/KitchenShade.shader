// The royal kitchen's cleaver shadows on the chopping blocks (R1097, 2026-12-16; the user: "칼 예고를 금 빛이 아닌 다른
// 연출로 교체"). A flat quad lying on the blocks under each cleaver (RoyalKitchenFx KnifeCues sizes it and sets _Color's
// alpha each frame: faint and wide while the knife hangs high, dark and narrow as it comes down): soft across the blade
// (uv x), even along it with rounded ends (uv y). Plain alpha blend, both faces, pulled a little towards the camera so it
// never fights the blocks' top.
Shader "ChessFight/VFX/Kitchen Shade"
{
    Properties
    {
        _Color ("Shade (rgb) and how dark (a)", Color) = (0, 0, 0, .5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shade"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings v;
                v.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                v.uv = a.uv;
                return v;
            }

            half4 frag(Varyings v) : SV_Target
            {
                float2 d = abs(v.uv * 2 - 1);
                half across = 1 - smoothstep(.15, 1.0, d.x);
                half along = 1 - smoothstep(.7, 1.0, d.y);
                return half4(_Color.rgb, _Color.a * across * along);
            }
            ENDHLSL
        }
    }
}
