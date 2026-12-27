// The candle flames of the royal wardrobe's chandeliers and wall lights (R1154, 2026-12-26). They are small turned flame shapes
// standing on the wicks, part of the lamp's own mesh (ArtSource/PawnRush/RoyalWardrobe/join/hall.py, lit), so a chandelier of
// many candles costs one draw call and no object of its own. UV: x = the flame's own time (0 .. 1) and, before
// the point, how thick its candle is in millimetres, y = how high up it (0 foot .. 1 tip).
// A pale heart, a warm body, an orange edge and tip, a little blue at the foot (the colours of the banquet hall's candles,
// BanquetShowKit.FlameTexture); its tip sways and stretches a little, every flame in its own time. A picture only: Unity's time.
// A second pass is its glow in the air: the same points laid out as a round disc that faces the camera, brightest in its middle, added to
// what is behind it.
Shader "ChessFight/Royal Wardrobe/Candle Flame"
{
    Properties
    {
        _Heart ("Heart", Color) = (1, 0.93, 0.72, 1)
        _Body ("Body", Color) = (1, 0.72, 0.32, 1)
        _Rim ("Edge and tip", Color) = (1, 0.42, 0.10, 1)
        _Foot ("Foot", Color) = (0.25, 0.42, 1, 1)
        _Strength ("Brightness (HDR)", Float) = 6
        _Sway ("Sway of the tip (m)", Float) = 0.03
        _Glow ("Glow round it", Color) = (1, 0.52, 0.20, 1)
        _GlowStrength ("Its brightness", Float) = 1
        _GlowWide ("How far it reaches, times the thickness of its candle", Float) = 7.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Heart, _Body, _Rim, _Foot, _Glow;
                half _Strength, _GlowStrength;
                float _Sway, _GlowWide;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                half high : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                // two lamps of one mesh do not flicker together: where the lamp hangs counts too
                float seed = v.uv.x * 6.2832 + dot(TransformObjectToWorld(float3(0, 0, 0)), float3(1.7, 0.9, 2.3));
                float t = _Time.y, up = v.uv.y;
                float2 lean = float2(sin(t * 2.3 + seed) + 0.5 * sin(t * 5.9 + seed * 2.1), sin(t * 1.9 + seed * 1.6) + 0.5 * sin(t * 6.7 + seed * 0.7));
                p.xz += lean * (up * up * _Sway);
                p.y += (0.6 * sin(t * 7.1 + seed * 1.3) + 0.4 * sin(t * 3.1 + seed)) * up * _Sway;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p);
                o.high = up;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));   // 1 in its middle .. 0 at its outline
                half h = i.high;
                half3 c = lerp(_Rim.rgb, _Body.rgb, smoothstep(0.1h, 0.65h, facing));
                c = lerp(c, _Heart.rgb, smoothstep(0.5h, 0.95h, facing) * (1.0h - smoothstep(0.4h, 0.85h, h)));
                c = lerp(c, _Rim.rgb, smoothstep(0.65h, 1.0h, h) * 0.7h);
                c = lerp(_Foot.rgb * 0.35h, c, smoothstep(0.0h, 0.2h, h));
                half a = smoothstep(0.0h, 0.3h, facing) * lerp(0.4h, 1.0h, smoothstep(0.0h, 0.2h, h));
                return half4(c * (_Strength * a), a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Heart, _Body, _Rim, _Foot, _Glow;
                half _Strength, _GlowStrength;
                float _Sway, _GlowWide;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 disc : TEXCOORD0;      // xy: from its middle, 1 at its edge; z: 0 for the points under the flame's widest ring, which are not wanted
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float thick = floor(v.uv.x) * 0.001, high = v.uv.y;
                float3 side = TransformObjectToWorldNormal(v.normalOS), up = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0));
                float2 round = side.xz / max(length(side.xz), 1e-3);
                // the flame's middle, from this point of its skin (join/hall.py lit: 4.4 times as high as its candle is thick)
                float3 middle = TransformObjectToWorld(v.positionOS.xyz) + up * ((0.4 - high) * 4.4 * thick);
                if (high > 0.05 && high < 0.95) middle.xz -= round * (0.65 * thick);
                // its tip is the disc's middle, its widest ring the edge; a ring has but four corners far away, and the disc must be whole between them too
                o.disc = float3(round * (1.45 * smoothstep(1.0, 0.27, high)), high > 0.2 ? 1.0 : 0.0);
                // as deep as it would lie a metre and a half nearer: the wall a candle hangs on does not cut into its glow, seen along it neither
                float3 eye = GetCameraPositionWS(), way = middle - eye;
                float far = length(way), nearer = max(1.0 - 1.5 / max(far, 1e-3), 0.5);
                float3 at = eye + (way + (UNITY_MATRIX_V[0].xyz * o.disc.x + UNITY_MATRIX_V[1].xyz * o.disc.y) * (_GlowWide * thick)) * nearer;
                o.positionCS = TransformWorldToHClip(at);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half off = (half)saturate(dot(i.disc.xy, i.disc.xy)), left = 1.0h - off;
                half glow = 0.65h * exp(-14.0h * off) * left + 0.35h * left * left * left;
                return half4(_Glow.rgb * (_GlowStrength * glow * step(0.99h, (half)i.disc.z)), 0.0h);
            }
            ENDHLSL
        }
    }
}
