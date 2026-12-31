// R1238: the depth of a prop the follow camera sees through (ChessFight.Game CameraFade): drawn just before the prop's own
// blended draw, so that only its nearest surface is laid over what is behind it, not its far sides and insides as well.
Shader "Hidden/ChessFight/Camera Fade"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Offset 1, 1
            Cull [_Cull]
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Cull;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformWorldToHClip(TransformObjectToWorld(positionOS.xyz));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
