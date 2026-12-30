// Royal alchemy lab (R1122): thin smoke that curls up from the cracks of the floor (2026-12-29), each quarter's colour, up to where the walks begin.
// Upright strips that turn to the eye about their own height (RoyalAlchemyLabDressing.Air.cs): the mesh's base = the foot, uv0 = across
// -1 .. 1, up 0 .. 1, two chances, uv1 = height, half width (m); colour (linear). Two threads wind about each other, by _AlchemyClock.
Shader "ChessFight/AlchemyWisp"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much it covers", Range(0, 1)) = .55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Wisp"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings { float4 at : SV_POSITION; float4 uv : TEXCOORD0; half4 colour : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(v.at.xyz), eye = _WorldSpaceCameraPos - foot;
                float3 side = normalize(float3(-eye.z, 0, eye.x) + float3(1e-4, 0, 0));
                float w = 6.2832, up = v.a.y;
                float sway = up * up * (sin(w * (up * .8 + v.a.z) - _AlchemyClock * .02618 * 31) * .9 + sin(w * (up * 1.7 + v.a.w) - _AlchemyClock * .02618 * 53) * .4);
                float3 p = foot + float3(0, up * v.b.x, 0) + side * (v.a.x * v.b.y + sway);
                o.at = TransformWorldToHClip(p);
                o.uv = float4(v.a.xy, v.a.zw);
                o.colour = half4(v.colour.rgb, ComputeFogFactor(o.at.z));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float up = i.uv.y, run = _AlchemyClock / 240.0;
                float a = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.uv.z * 5.0, up * .55 - run * 27.0 + i.uv.w)).r - .5;
                float b = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.uv.w * 5.0, up * .75 - run * 34.0 + i.uv.z)).g - .5;
                float spread = .10 + .75 * up, wide = .055 + .20 * up;
                float x = i.uv.x * 1.05;
                float da = (x - a * 1.7 * spread) / wide, db = (x - b * 1.7 * spread - .10 * up) / (wide * .7);
                float veil = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(x * .16 + i.uv.z, up * .9 - run * 30.0)).b;
                half c = exp(-da * da) * .8 + exp(-db * db) * .55 + .30 * saturate(1 - abs(x) / (.25 + .7 * up)) * veil;
                c *= saturate(veil * 1.9 - .30 - .55 * up) * smoothstep(0.0, .07, up) * (1 - smoothstep(.55, 1.0, up)) * (1 - smoothstep(.75, 1.0, abs(i.uv.x)));
                half cover = saturate(c * 1.25) * _Thick;
                half3 col = i.colour.rgb * (.55 + .65 * veil + .5 * exp(-up * 5.0));
                return half4(MixFog(col, i.colour.a) * cover, cover * .9);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
