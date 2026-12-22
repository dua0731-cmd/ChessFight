// R1127 6 The followed piece's silhouette (ChessFight.Game CameraSilhouette): its models drawn twice more in the follow
// camera's own frame (Graphics.DrawMesh for that camera), after the opaque things and the sky, before the transparent
// ones. One pass, two materials set up in code:
//   mark - no colour, depth test LessEqual: stencil bit 8 where the piece's own surface is the nearest thing;
//   fill - the colour, depth test Greater: where the piece is behind something, not on bit 8, once a pixel (bit 4).
// _Pull moves each vertex towards the eye along its line of sight (its place on the screen stays, only its depth
// changes): what stands less than _Pull in front of the piece's surface does not hide it - the floor its feet sink into.
Shader "Hidden/ChessFight/Camera Silhouette"
{
    Properties
    {
        _Color ("Colour", Color) = (0.55, 0.85, 1, 0.6)
        _Pull ("Pull towards the eye (m)", Float) = 0.25
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 5
        _ColorMask ("Colour mask", Float) = 15
        _StencilRef ("Stencil reference", Float) = 4
        _StencilRead ("Stencil read mask", Float) = 12
        _StencilWrite ("Stencil write mask", Float) = 4
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil compare", Float) = 5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest [_ZTest]
            Cull Back
            ColorMask [_ColorMask]
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilRead]
                WriteMask [_StencilWrite]
                Comp [_StencilComp]
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Pull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 toEye = _WorldSpaceCameraPos - positionWS;
                float gap = length(toEye);
                // never past the near plane (_ProjectionParams.y), so nothing of it is clipped away
                float pull = min(_Pull, max(gap - _ProjectionParams.y * 2.0, 0.0));
                positionWS += toEye * (pull / max(gap, 1e-4));
                output.positionCS = TransformWorldToHClip(positionWS);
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
