// The rooms before and behind a hall that has its own baked light, while the camera is in that light (JY's look, 2026-12-27): every pixel of the
// frame that lies beyond a doorway gets its own light and grade back (Look3Neighbour in Look3Light.hlsl, Look3Ends.cs). A box stands on each
// doorway. From inside the hall its front, the doorway itself, is drawn (nothing hidden by the hall costs anything); from outside it is all
// round the camera and its back is drawn. It is the first of the see-through things: it takes the picture of the still ones and lays it back.
Shader "ChessFight/Look3 Neighbour"
{
    Properties
    {
        [HideInInspector] _Faces ("Drawn: its front (2), its back (1)", Float) = 1
        [HideInInspector] _Test ("Hidden by what stands before it (4), never (8)", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-480" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Faces]
            ZTest [_Test]
            ZWrite Off

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Look3Light.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Faces, _Test;
            CBUFFER_END

            float4 vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }

            half4 frag(float4 at : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(at);
                float depth = SampleSceneDepth(uv);
                clip(depth == UNITY_RAW_FAR_CLIP_VALUE ? -1 : 1);                       // the sky has its own light
                float3 p = TransformWorldToObject(ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP));
                clip(Look3Outside(p) - 0.0001);
                return half4(Look3Neighbour(SampleSceneColor(uv), p), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
