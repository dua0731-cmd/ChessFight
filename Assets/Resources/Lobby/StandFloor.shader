// R1135: the floor round the stand of 꾸미기 that nobody sees. In an emote a wall or a target waits under the floor and comes up; a map's
// floor hides it there, here this does: over the whole screen the depth of the floor where the eye meets it, and no colour, after the
// stand and before what stands on it (LobbyStage.Goods.cs). By the pixel and not as a sheet, which the camera, hardly over the stand, would cut.
Shader "ChessFight/Lobby Stand Floor"
{
    Properties
    {
        _Floor ("The floor: its way up, how far from the middle of the world", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-50" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Floor;
            CBUFFER_END

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return float4(positionOS.xy * 2, UNITY_NEAR_CLIP_VALUE, 1); }

            float frag(float4 positionCS : SV_POSITION) : SV_Depth
            {
                float3 eye = GetCameraPositionWS();
                float3 way = normalize(ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(positionCS), UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - eye);
                float down = -dot(_Floor.xyz, way);
                clip(down - 0.00001);
                float4 at = TransformWorldToHClip(eye + way * ((dot(_Floor.xyz, eye) + _Floor.w) / down));
                return saturate(at.z / at.w);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
