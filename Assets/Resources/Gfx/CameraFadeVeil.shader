// R1240: a prop the follow camera sees through whose own shader cannot be blended (ChessFight.Game CameraFade): it is drawn
// as it is after the opaque things, and then what was there before it - the opaque picture, taken before - is laid over it
// again, _Veil of the way. Any shader comes out see-through so, and nothing of the shader is touched.
Shader "Hidden/ChessFight/Camera Fade Veil"
{
    Properties
    {
        _Veil ("How much of what is behind shows", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Veil"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Veil;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformWorldToHClip(TransformObjectToWorld(positionOS.xyz));
            }

            half4 Frag(float4 at : SV_POSITION) : SV_Target
            {
                return half4(SampleSceneColor(GetNormalizedScreenSpaceUV(at)), _Veil);
            }
            ENDHLSL
        }
    }
}
