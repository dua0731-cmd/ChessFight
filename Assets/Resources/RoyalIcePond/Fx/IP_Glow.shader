// R1120 12-25 - what glows in the ice pond's own light (RoyalIcePondLighting.cs; the user: "이 맵에 어울리는 전용 분위기 조명도
// 만들어줘"): the fairy lights with their cords (_Bulbs 1: one mesh, each vertex knows its bulb's or cord's middle) and the
// panes of the market's lamps and gingerbread windows (_Bulbs 0). Seen from the far bank a bulb is under a pixel: it is
// drawn no thinner than _LeastPx and that much dimmer, so the ring round the pond stays a steady line of lights instead
// of flickering dots. It lights nothing itself: the lamps' pools are point lights.
Shader "ChessFight/Royal Ice Pond Glow"
{
    Properties
    {
        [HDR] _Glow ("Panes' glow", Color) = (1, 0.72, 0.42, 1)
        _Gain ("Bulbs' strength", Float) = 2
        _Bulbs ("Fairy lights (1), panes (0)", Float) = 0
        _LeastPx ("Never thinner than (pixels)", Float) = 1.6
        _Breath ("How much they breathe", Range(0, 1)) = 0.16
    }
    HLSLINCLUDE
    #pragma target 3.0
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _Glow;
        float _Gain, _Bulbs, _LeastPx, _Breath;
    CBUFFER_END
    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        half4 color : COLOR;          // a bulb's colour, 1; a cord's or a socket's, 0 (linear)
        float4 middle : TEXCOORD0;    // the bulb's or cord's middle here; when it breathes
        float4 size : TEXCOORD1;      // its radius (m), how far its string swings here (m), when it swings
    };
    float3 Place(Attributes a, out float thin)
    {
        thin = 1;
        float3 p = TransformObjectToWorld(a.positionOS.xyz);
        if (_Bulbs < 0.5) return p;
        float3 c = TransformObjectToWorld(a.middle.xyz);
        float eye = max(abs(TransformWorldToHClip(c).w), 0.01);
        float px = eye * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
        float least = _LeastPx * lerp(0.55, 1, a.color.a);
        float grow = max(1, least * 0.5 * px / max(a.size.x, 1e-4));
        thin = 1 / grow;
        // a string swings a little in the north-west wind, its middle most
        float t = _Time.y, s = a.size.z;
        float3 swing = (float3(0.8, 0, -0.6) * (sin(t * 1.1 + s) + 0.4 * sin(t * 2.3 + s * 2)) + float3(0, 0.25, 0) * sin(t * 1.7 + s)) * a.size.y;
        return c + (p - c) * grow + swing;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct Varyings
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 n : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 more : TEXCOORD3;      // thinness, when it breathes, fog
            };
            Varyings vert (Attributes a)
            {
                Varyings o;
                float thin;
                o.ws = Place(a, thin);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(a.normalOS);
                o.color = a.color;
                o.more = float3(thin, a.middle.w, ComputeFogFactor(o.cs.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.ws);
                half facing = saturate(abs(dot(n, v)));
                half3 c;
                if (_Bulbs > 0.5)
                {
                    Light sun = GetMainLight();
                    half3 cord = i.color.rgb * (SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.8);
                    // a hot heart in coloured glass
                    half breath = 1 - _Breath * (0.5 + 0.5 * sin(_Time.y * (0.7 + 0.9 * frac(i.more.y * 0.618)) + i.more.y * 2.4));
                    half3 glass = lerp(i.color.rgb, 1, 0.3 * facing * facing * facing * facing);
                    half3 bulb = glass * (0.35 + 0.65 * facing) * _Gain * breath * lerp(1, i.more.x, 0.7);
                    c = lerp(cord, bulb, i.color.a);
                }
                else c = _Glow.rgb * (0.72 + 0.28 * facing);
                return half4(MixFog(c, i.more.z), 1);
            }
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
            float4 vert (Attributes a) : SV_POSITION { float thin; return TransformWorldToHClip(Place(a, thin)); }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V vert (Attributes a)
            {
                V o;
                float thin;
                o.cs = TransformWorldToHClip(Place(a, thin));
                o.n = TransformObjectToWorldNormal(a.normalOS);
                return o;
            }
            half4 frag (V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
