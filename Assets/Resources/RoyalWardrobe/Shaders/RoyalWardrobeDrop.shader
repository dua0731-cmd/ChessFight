// A drop of the scent the royal wardrobe's maids spray (R1154, 2026-12-26; the map's maker: it should scatter like water
// droplets, not like a spider's threads). RoyalWardrobeDrops sets the particles; every one is a small card that always faces the
// camera, and this draws a ball of clear water on it: one looks through its middle, its outline is bright with the room's light,
// the light from above gathers low inside it, and a small glint sits high on its skin. A particle whose own alpha is under a half
// is a puff of the haze between the drops: a soft round cloud in the particle's colour, as thick as its alpha.
Shader "ChessFight/Royal Wardrobe/Water Drop"
{
    Properties
    {
        _Color ("Water", Color) = (1, 0.80, 0.90, 1)
        _Glint ("Glint (HDR)", Float) = 2.2
        _Middle ("How dense in its middle", Range(0, 1)) = 0.2
        _Edge ("How dense at its outline", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "Drop"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Glint, _Middle, _Edge;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (i.color.a < 0.5h)
                {
                    half soft = smoothstep(0.0h, 1.0h, saturate(1.0h - (half)r)) * i.color.a;
                    return half4(i.color.rgb * soft, soft);
                }
                half inside = saturate((1.0 - r) / max(fwidth(r), 1e-4));
                half thick = sqrt(saturate(1.0 - r * r));       // how much water one looks through
                half rim = pow(1.0h - thick, 1.5h);
                half low = smoothstep(0.15h, 0.85h, (half)-p.y) * (1.0h - rim);
                half spot = 1.0h - smoothstep(0.1h, 0.24h, (half)length(p - float2(-0.3, 0.42)));
                half dense = saturate(lerp(_Middle, _Edge, rim) + 0.4h * low);
                half3 c = _Color.rgb * dense + spot * _Glint;
                half a = saturate(dense + spot) * inside * i.color.a;
                return half4(c * (inside * i.color.a) * i.color.rgb, a);
            }
            ENDHLSL
        }
    }
}
