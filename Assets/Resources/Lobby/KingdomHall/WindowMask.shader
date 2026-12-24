// R1135: draws the hall's outer wall in black, once, as a side window's evening light sees it: the picture is then that
// light's cookie (LobbyStage.Hall.Sunset.cs), so the leading's diamonds fall on the floor without eight shadow maps of the
// whole hall every frame. Everything nearer the hall's middle than _KeepX is left out (the floor, the pieces).
Shader "ChessFight/Lobby Window Mask"
{
    Properties
    {
        _KeepX ("Only what is this far from the hall's middle (m)", Float) = 8.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _KeepX;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float x : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.x = p.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(abs(i.x) - _KeepX);
                return half4(0, 0, 0, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
