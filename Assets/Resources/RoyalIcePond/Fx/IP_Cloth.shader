// R1120 12-22 - the pond's three flags (RoyalIcePondWorks.cs): a waving cloth hung at its x 0 edge, waves running to its fly on the
// clock, a sag, a lean with the wind. uv: 0 - 1 from the hoist, 0 - 1 up. _Flag: length, height, clock (s, goes round 60), its own phase.
Shader "ChessFight/Royal Ice Pond Cloth"
{
    Properties
    {
        _ColorA ("Cloth", Color) = (0.14, 0.25, 0.56, 1)
        _ColorB ("Bands and snowflake", Color) = (0.95, 0.95, 0.97, 1)
        [HideInInspector] _Flag ("Flag", Vector) = (2, 1, 0, 0)
        [HideInInspector] _Tail ("Swallow tail", Float) = 0.3
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _ColorA, _ColorB;
        float4 _Flag;
        float _Tail;
    CBUFFER_END
    #define TURN 6.2831853
    // (rates are whole turns in 60 s: the clock's wrap does not show)
    float Wave(float2 uv)
    {
        float x = uv.x * _Flag.x, t = _Flag.z / 60 * TURN, f = _Flag.w * TURN;
        float loose = smoothstep(0, 0.35, uv.x) * (0.35 + 0.65 * uv.x);
        float gust = 0.75 + 0.25 * sin(t * 7 + f);
        return loose * gust * _Flag.x * (0.085 * sin(x * 3.4 - t * 74 + uv.y * 0.9 + f) + 0.038 * sin(x * 7.1 - t * 121 - uv.y * 1.8 + f * 2) + 0.014 * sin(x * 15 - t * 205 + uv.y * 5));
    }
    float3 Hang(float2 uv)
    {
        float x = uv.x * _Flag.x, t = _Flag.z / 60 * TURN;
        float z = Wave(uv) - x * (0.16 + 0.07 * sin(t * 5 + _Flag.w * 9));
        float sag = _Flag.x * uv.x * uv.x * (0.085 + 0.03 * sin(t * 9 + _Flag.w * 5));
        return float3(x * 0.965, (uv.y - 0.5) * _Flag.y - sag, z);
    }
    void Cut(float2 uv) { clip(1 - _Tail * (1 - abs(uv.y * 2 - 1)) - uv.x); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; float3 n : TEXCOORD3; };
            Varyings vert (float2 uv : TEXCOORD0)
            {
                Varyings o;
                const float e = 0.01;
                float3 p = Hang(uv);
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.n = TransformObjectToWorldNormal(normalize(cross(Hang(uv + float2(e, 0)) - p, Hang(uv + float2(0, e)) - p)));
                return o;
            }
            float Line(float2 p, float2 a, float2 b, float w) { float2 pa = p - a, ba = b - a; return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba))) - w; }
            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                Cut(i.uv);
                float2 m = float2(i.uv.x * _Flag.x, (i.uv.y - 0.5) * _Flag.y);
                float aa = fwidth(m.y) + 1e-4;
                // a band along its edges, a snowflake near the hoist
                float edge = min(0.5 * _Flag.y - abs(m.y), (1 - _Tail * (1 - abs(i.uv.y * 2 - 1)) - i.uv.x) * _Flag.x * 0.8);
                float w = _Flag.y * 0.075;
                float band = smoothstep(-aa, aa, edge - w * 0.55) * (1 - smoothstep(-aa, aa, edge - w * 1.7));
                float R = _Flag.y * 0.27;
                float2 q = (m - float2(_Flag.x * 0.33, 0)) / R;
                float a = atan2(q.y, q.x), l = length(q);
                a = abs(frac(a / TURN * 6 + 0.5) - 0.5) / 6 * TURN;
                float2 s = float2(cos(a), sin(a)) * l;
                float flake = min(Line(s, 0, float2(1, 0), 0.055), min(Line(s, float2(0.48, 0), float2(0.70, 0.22), 0.045), Line(s, float2(0.74, 0), float2(0.90, 0.16), 0.04)));
                float mark = 1 - smoothstep(-aa / R, aa / R, flake);
                half3 base = lerp(_ColorA.rgb, _ColorB.rgb, max(band, mark));
                base *= 0.94 + 0.06 * sin(m.x * 420) * sin(m.y * 420) * saturate(1 - aa * 400);
                float3 n = normalize(i.n) * (front ? 1 : -1);
                n *= dot(n, GetWorldSpaceNormalizeViewDir(i.ws)) < 0 ? -1 : 1;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float ndl = dot(n, sun.direction);
                // light comes through the cloth from behind
                half3 c = base * (SampleSH(n) + sun.color * (saturate(ndl) + 0.38 * saturate(-ndl)) * lerp(0.35, 1, sun.shadowAttenuation));
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);
                c += sun.color * 0.10 * pow(saturate(dot(n, normalize(sun.direction + V))), 18) * sun.shadowAttenuation;   // satin
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct V2 { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V2 vert (float2 uv : TEXCOORD0)
            {
                V2 o;
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(Hang(uv)), _LightDirection, _LightDirection)));
                o.uv = uv;
                return o;
            }
            half4 frag (V2 i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V2 { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V2 vert (float2 uv : TEXCOORD0) { V2 o; o.cs = TransformObjectToHClip(Hang(uv)); o.uv = uv; return o; }
            half frag (V2 i) : SV_Target { Cut(i.uv); return i.cs.z; }
            ENDHLSL
        }
    }
    Fallback Off
}
