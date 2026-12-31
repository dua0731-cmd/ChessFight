// R1127 6 The followed piece's silhouette (ChessFight.Game CameraSilhouette): its models drawn three times more in the
// follow camera's own frame (Graphics.DrawMesh for that camera), after the opaque things and the sky, before the
// transparent ones. One pass, three materials set up in code:
//   mark - no colour, depth test LessEqual: stencil bit 8 where nothing hides the piece's nearest surface;
//   fill - the colour, depth test Greater: where the piece is behind something, not on bit 8, once a pixel (bit 4);
//   edge - the same rule after the fill, grown _Grow pixels out: a thin line round the fill, on what hides the piece.
// The pull (the same for the three) moves each vertex towards the eye along its line of sight (its place on the screen
// stays, only its depth changes): what stands less than that in front of the piece's surface does not hide it. _Pull at
// the piece's lowest part (below _Rise.x, a world height) - the floor its feet sink into - and _PullHigh from _Rise.y up
// (the two are the same with nothing of the place right in front of it).
Shader "Hidden/ChessFight/Camera Silhouette"
{
    Properties
    {
        _Color ("Colour", Color) = (0.3, 0.68, 1, 0.75)
        _Pull ("Pull towards the eye, lowest part (m)", Float) = 0.25
        _PullHigh ("Pull towards the eye, above it (m)", Float) = 0.05
        _Rise ("From, to: world heights between the two (m)", Vector) = (0, 1, 0, 0)
        _Grow ("Grown out along the normals (pixels of a screen 1080 high)", Float) = 0
        _ZWrite ("Writes depth", Float) = 0
        _Far ("Laid at the far end", Float) = 0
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
            ZWrite [_ZWrite]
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
                float _PullHigh;
                float4 _Rise;
                float _Grow;
                float _Far;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 toEye = _WorldSpaceCameraPos - positionWS;
                float gap = length(toEye);
                float want = lerp(_Pull, _PullHigh, saturate((positionWS.y - _Rise.x) / max(_Rise.y - _Rise.x, 1e-3)));
                // never past the near plane (_ProjectionParams.y), so nothing of it is clipped away
                float pull = min(want, max(gap - _ProjectionParams.y * 2.0, 0.0));
                positionWS += toEye * (pull / max(gap, 1e-4));
                output.positionCS = TransformWorldToHClip(positionWS);
                // the edge: out along the normal as it lies on the screen, the same width at any distance
                float2 way = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(input.normalOS)).xy * _ScreenParams.xy;
                float2 pixels = way / max(length(way), 1e-4) * (_Grow * _ScreenParams.y / 1080.0);
                output.positionCS.xy += pixels * 2.0 / _ScreenParams.xy * output.positionCS.w;
                if (_Far > 0.5) output.positionCS.z = lerp(UNITY_RAW_FAR_CLIP_VALUE, UNITY_NEAR_CLIP_VALUE, 1e-6) * output.positionCS.w;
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
