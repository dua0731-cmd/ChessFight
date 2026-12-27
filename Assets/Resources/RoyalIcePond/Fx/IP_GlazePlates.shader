// R1120 12-22 - the ice the sand breaks off the glazed bridge (IP_GlazeCommon.hlsl): plates that fit together into the sheet.
// 12-25 ("모래가 덮히는 연출"): most of them are heaved up by the bank, tip and go under in it, their corners standing out for a
// while; one in six is thrown and goes off the nearer side of the bridge into the pond.
// POSITION: from the plate's middle (across, up, below the crown); uv: its middle; uv1: its four numbers.
Shader "ChessFight/Royal Ice Pond Glaze Plates"
{
    Properties
    {
        _BaseMap ("Ice", 2D) = "white" {}
        _Inside ("Light through it", Color) = (0.08, 0.34, 0.44, 1)
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "IP_GlazeCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Inside;
    CBUFFER_END
    struct Attributes { float4 v : POSITION; float3 n : NORMAL; float2 mid : TEXCOORD0; float4 own : TEXCOORD1; };
    float3 Turn(float3 v, float3 k, float a) { float s, c; sincos(a, s, c); return v * c + cross(k, v) * s + k * dot(k, v) * (1 - c); }
    bool Fly(Attributes i, out float3 p, out float3 n)
    {
        p = 0; n = 0;
        float t = Grit(i.mid) + 0.02;
        if (t < 0 || t > 2.4) return false;
        if (i.own.w > 0.17)
        {
            // (two in five stand out of the sand for a while, the rest are under the bank at once)
            bool out_ = i.own.y > 0.60;
            float heave = smoothstep(0, 0.09 + 0.05 * i.own.x, t), gone = out_ ? smoothstep(0.35 + 0.8 * i.own.z, 1.0 + 1.1 * i.own.z, t) : smoothstep(0.05, 0.22, t);
            float lift = (0.04 + 0.13 * i.own.y) * heave * exp(-t * 2.6) + (out_ ? 0.012 : 0) * heave - 0.17 * gone;
            float3 about = normalize(float3(1, 0, (i.own.x - 0.5) * 2.4));
            float tilt = (out_ ? 0.14 + 0.46 * i.own.z * i.own.z : 0.16) * heave * (1 + 0.25 * exp(-t * 6) * sin(t * 34)) * (frac(i.own.x * 7.3) > 0.35 ? 1 : -1);
            float3 r = Turn(float3(i.v.x, i.v.y, -i.v.z) * (0.88 - 0.46 * i.own.x), about, tilt);
            n = Turn(float3(i.n.x, i.n.y, -i.n.z), about, tilt);
            p = OnDeck(i.mid + float2((i.own.x - 0.5) * 0.10 + 0.05, 0.10 + 0.32 * i.own.y) * (1 - exp(-t * 7)), lift) + r;
            return gone < 0.999;
        }
        i.own.w /= 0.17;
        float side = i.mid.x + (i.own.x - 0.5) * 0.9 > 0 ? 1 : -1;
        float vx = 1.9 + 2.0 * i.own.y, off = (2.1 - side * i.mid.x) / vx;                // s till it is over the edge
        float up = 1.2 + 1.7 * i.own.z;
        float3 at = float3(i.mid.x + side * vx * t, 0, i.mid.y + (1.2 + 1.8 * i.own.w) * t);
        float y = up * t - 4.905 * t * t;
        // back on the deck it skids on to the edge, and drops from there
        float deck = 0.05;
        if (t < off) y = max(y, deck * saturate(t * 8));
        else { float y0 = max(up * off - 4.905 * off * off, deck), vy = y0 > deck + 0.001 ? up - 9.81 * off : 0, s = t - off; y = y0 + vy * s - 4.905 * s * s; }
        float3 k = normalize(float3(i.own.w - 0.5, 0.25 * (i.own.x - 0.5), side * -0.9));
        float spin = (2.5 + 6 * i.own.x) * t * smoothstep(0, 0.15, t);
        if (t < off && y <= deck + 0.001) spin *= 0.6;
        float small = 0.80 - 0.30 * saturate(t * 2);
        float3 q = Turn(float3(i.v.x, i.v.y, -i.v.z) * small, k, spin);
        n = Turn(float3(i.n.x, i.n.y, -i.n.z), k, spin);
        p = OnDeck(at.xz, y) + q;
        return p.y > _Deck.w - 0.3;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float side : TEXCOORD3; };
            Varyings vert (Attributes i)
            {
                Varyings o = (Varyings)0; float3 p, n;
                if (!Fly(i, p, n)) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(n);
                o.uv = float3((i.mid + i.v.xz) * 0.42, ComputeFogFactor(o.positionCS.z));
                o.side = 1 - abs(i.n.y);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws), n = normalize(i.n);
                n *= dot(n, V) < 0 ? -1 : 1;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 base = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb, half3(0.80, 0.95, 1), i.side * 0.7);
                half3 c = base * (SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                c += _Inside.rgb * sun.color * (0.35 + 0.65 * saturate(-dot(n, sun.direction) * 0.5 + 0.5));
                float fres = 0.05 + 0.95 * pow(1 - saturate(dot(n, V)), 5);
                c = lerp(c, GlossyEnvironmentReflection(reflect(-V, n), 0.1, 1), fres * 0.8);
                c += sun.color * pow(saturate(dot(n, normalize(sun.direction + V))), 200) * 3 * sun.shadowAttenuation;
                return half4(MixFog(c, i.uv.z), 1);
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
            float4 vert (Attributes i) : SV_POSITION
            {
                float3 p, n;
                if (!Fly(i, p, n)) return float4(-10, -10, -10, 1);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p), _LightDirection, _LightDirection)));
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
