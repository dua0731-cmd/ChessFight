// The candle flames of the royal wardrobe's chandeliers and wall lights (R1154, 2026-12-26). They are small turned flame shapes
// standing on the wicks, part of the lamp's own mesh (ArtSource/PawnRush/RoyalWardrobe/join/hall.py, lit), so a chandelier of
// many candles costs one draw call and no object of its own. UV: x = the flame's own time, y = how high up it (0 foot .. 1 tip).
// A pale heart, a warm body, an orange edge and tip, a little blue at the foot (the colours of the banquet hall's candles,
// BanquetShowKit.FlameTexture); its tip sways and stretches a little, every flame in its own time. A picture only: Unity's time.
// A second pass is its glow in the air: the same shape blown up to a soft ball, added to what is behind it.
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
        _GlowStrength ("Its brightness", Float) = 0.6
        _GlowWide ("How wide it is (m)", Float) = 0.62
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
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                // a whole ball, whatever the flame's own sides are like: its foot looks down, its tip up
                float3 side = TransformObjectToWorldNormal(v.normalOS);
                float up = sin((v.uv.y - 0.5) * PI), across = sqrt(saturate(1.0 - up * up)) / max(length(side.xz), 1e-3);
                o.normalWS = float3(side.x * across, up, side.z * across);
                float3 p = TransformObjectToWorld(v.positionOS.xyz) + o.normalWS * _GlowWide;
                o.positionCS = TransformWorldToHClip(p);
                o.viewWS = GetWorldSpaceViewDir(p);
                // as deep as it would lie half a metre nearer: the wall or the vault behind a flame does not cut into its glow
                float far = o.positionCS.w, nearer = max(far - 1.2 * _GlowWide, 0.5 * far);
                float4 there = TransformWorldToHClip(GetCameraPositionWS() + (p - GetCameraPositionWS()) * (nearer / max(far, 1e-3)));
                o.positionCS.z = there.z / there.w * far;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));   // 1 in the ball's middle .. 0 at its edge
                half thick = facing * facing;
                return half4(_Glow.rgb * (_GlowStrength * thick * thick), 0.0h);
            }
            ENDHLSL
        }
    }
}
