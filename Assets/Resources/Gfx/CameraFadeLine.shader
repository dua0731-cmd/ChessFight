// R1239: the lines of a prop the follow camera sees through (ChessFight.Game CameraFade).
//   mark, outline - the prop's own mesh, moved _Shift pixels on the screen: the mark (no colour, no shift) sets stencil
//     bit 2 where the prop is, the outline (the same mesh in eight directions) is drawn once a pixel off it.
Shader "Hidden/ChessFight/Camera Fade Line"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Shift ("Moved on the screen (pixels of a screen 1080 high)", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
        _ColorMask ("Colour mask", Float) = 15
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil compare", Float) = 6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-14" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Line"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            ColorMask [_ColorMask]
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref 2
                ReadMask 2
                WriteMask 2
                Comp [_StencilComp]
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Shift;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 pixel = 2.0 / _ScreenParams.xy * (_ScreenParams.y / 1080.0);
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS.xy += _Shift.xy * pixel * output.positionCS.w;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
