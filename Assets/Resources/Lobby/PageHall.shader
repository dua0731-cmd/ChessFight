// R1135: the hall behind a page of the lobby (기물 도감, 도전과제, 전적, 꾸미기): a still of it that goes out of focus as the page opens,
// instead of the hall itself - the words read, what stands on the stand is the one sharp thing, and the PC draws next to
// nothing (LobbyStage.Backdrop.cs). A sheet before the camera; read by the place on the screen.
// R1185: out of focus it gives way to the leaning walnut planks every menu lies on, the shop's bright ones to the shop.
Shader "ChessFight/Lobby Page Hall"
{
    Properties
    {
        [NoScaleOffset] _Sharp ("The hall", 2D) = "black" {}
        [NoScaleOffset] _Soft ("The hall, blurred", 2D) = "black" {}
        [NoScaleOffset] _Wood ("The planks (16:9)", 2D) = "black" {}
        [NoScaleOffset] _WoodBright ("The shop's planks (16:9)", 2D) = "black" {}
        _Focus ("Blurred", Range(0, 1)) = 1
        _Planks ("Planks over the blurred hall", Range(0, 1)) = 0
        _Shop ("The shop's", Range(0, 1)) = 0
        _Tint ("Tint when blurred", Color) = (0.62, 0.55, 0.49, 1)
        _Edge ("Darker at the edges", Range(0, 1)) = 0.35
        _Near ("One thing alone (the closet's own page of it)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Sharp);
            TEXTURE2D(_Soft);
            TEXTURE2D(_Wood);
            TEXTURE2D(_WoodBright);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Focus, _Edge, _Near, _Planks, _Shop;
            CBUFFER_END

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                half3 c = lerp(SAMPLE_TEXTURE2D(_Sharp, sampler_LinearClamp, uv).rgb, SAMPLE_TEXTURE2D(_Soft, sampler_LinearClamp, uv).rgb, smoothstep(0, 0.6, _Focus));
                float2 d = (uv - 0.5) * float2(1.0, 0.85);
                float edge = 1 - _Edge * smoothstep(0.18, 0.62, dot(d, d) * 2);
                c *= lerp(half3(1, 1, 1), _Tint.rgb * edge, _Focus);
                // the planks fill the screen whatever its shape, cut at the sides or at the top and the foot
                float wide = _ScreenParams.x / _ScreenParams.y * 0.5625;
                float2 at = (uv - 0.5) * (wide > 1 ? float2(1, 1 / wide) : float2(wide, 1)) + 0.5;
                half3 wood = lerp(SAMPLE_TEXTURE2D(_Wood, sampler_LinearClamp, at).rgb, SAMPLE_TEXTURE2D(_WoodBright, sampler_LinearClamp, at).rgb, _Shop);
                c = lerp(c, wood, _Planks * smoothstep(0.1, 1, _Focus));
                // one thing alone: the hall nearly gone, a soft warm light on what is behind it
                float2 s = (uv - float2(0.5, 0.5)) * float2(_ScreenParams.x / _ScreenParams.y, 1);
                float pool = exp(-dot(s, s) * 5.5);
                c = lerp(c, c * (0.20 + 0.42 * pool) + half3(0.105, 0.080, 0.056) * pool * pool, _Near);
                // a grain too fine to see keeps the wide soft slopes from showing as steps
                float grain = frac(sin(dot(positionCS.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                return half4(max(0, c * (1 + grain * 0.02)), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
