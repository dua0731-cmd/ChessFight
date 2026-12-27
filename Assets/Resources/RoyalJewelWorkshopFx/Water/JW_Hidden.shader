// R1123 12-22 · draws nothing: the slot of the workshop's models that was painted as water, once RoyalJewelWorkshopWater
// draws the solved water there.
Shader "ChessFight/Jewel Hidden"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite Off
            ZTest Never
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert () : SV_POSITION { return float4(-10, -10, -10, 1); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
