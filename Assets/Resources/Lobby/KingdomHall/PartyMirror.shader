// R1135: the lobby's party mirrored in the polished board (LobbyStage.Hall.Front.cs): a second camera stands reflected under
// the board and sees the pieces only; this sheet just over the squares lays that picture on them, softer the flatter it is
// looked at. The mirror camera has no roll, so its picture is the reflection turned upside down: read at (u, 1 - v). Its
// colours come with their share in alpha (nothing where no piece is), so the board shows through everywhere else.
Shader "ChessFight/Lobby Party Mirror"
{
    Properties
    {
        [NoScaleOffset] _ReflTex ("Mirror picture", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 0.93, 0.84, 1)
        _Strength ("Strength straight down", Range(0, 1)) = 0.12
        _Grazing ("Strength at grazing angles", Range(0, 1)) = 0.62
        _Blur ("Blur (share of the screen's height)", Float) = 0.0035
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflTex);
            SAMPLER(sampler_ReflTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Strength, _Grazing, _Blur;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Take(float2 uv) { return SAMPLE_TEXTURE2D(_ReflTex, sampler_ReflTex, uv); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                uv.y = 1 - uv.y;
                float2 b = float2(_Blur * _ScreenParams.y / _ScreenParams.x, _Blur);
                half4 c = Take(uv) * 0.28
                        + (Take(uv + float2(b.x, 0)) + Take(uv - float2(b.x, 0)) + Take(uv + float2(0, b.y)) + Take(uv - float2(0, b.y))) * 0.11
                        + (Take(uv + b * 1.7) + Take(uv - b * 1.7) + Take(uv + float2(b.x, -b.y) * 1.7) + Take(uv - float2(b.x, -b.y) * 1.7)) * 0.07;
                float3 toEye = normalize(GetCameraPositionWS() - i.positionWS);
                float k = lerp(_Strength, _Grazing, pow(1 - saturate(toEye.y), 3)) * _Tint.a;
                return half4(c.rgb * _Tint.rgb * k, c.a * k);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
