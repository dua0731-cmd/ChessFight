// R1120 12-22 - draws the grains of the pond's smaller works (RoyalIcePondWorks.cs): a quad each, read by the vertex's number.
Shader "ChessFight/Royal Ice Pond Works"
{
    Properties
    {
        _SnowColor ("Snow", Color) = (0.95, 0.975, 1.0, 1)
        _Shade ("Snow in shade", Color) = (0.74, 0.83, 0.97, 1)
        _SandColor ("Sand", Color) = (0.86, 0.72, 0.50, 1)
        _DropColor ("Water", Color) = (0.70, 0.86, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+24" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "IP_WorksCommon.hlsl"
            StructuredBuffer<IP_Bit> _Bits;
            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor, _Shade, _SandColor, _DropColor;
            CBUFFER_END
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                float4 more : TEXCOORD1;        // alpha, kind, eye depth, fog
                half3 sunVS : TEXCOORD2;
                half3 lit : TEXCOORD3;
                half3 dim : TEXCOORD4;
                float2 own : TEXCOORD5;
            };
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                IP_Bit P = _Bits[vid >> 2];
                if (P.age >= P.life) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                uint corner = vid & 3;
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                float k = P.age / P.life;
                bool cloud = IP_Cloud(P.kind);
                float3 centre = TransformObjectToWorld(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float size = cloud ? P.size * (1 + 2.6 * k) : P.size;
                float grow = clamp(1.0 / max(size * pxPerM, 1e-6), 1.0, 4.0);
                float sz = size * grow;
                float3 pos = centre + right * q.x * sz + up * q.y * sz;
                if (!cloud)
                {
                    float3 vw = TransformObjectToWorldDir(P.v, false) * (P.rest > 0.5 && P.rest < 1.5 ? 0 : 1);
                    pos += vw * (dot(pos - centre, vw) > 0 ? 1 : -1) * (P.kind < 0.5 ? 0.0048 : P.kind < 2.5 ? 0.0010 : P.kind < 4.5 ? 0.003 : 0.0008);
                }
                o.positionCS = TransformWorldToHClip(pos);
                o.q = q;
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                half3 sky = SampleSH(half3(0, 1, 0));
                half lightOn = lerp(0.3, 1, sun.shadowAttenuation);
                bool sandy = P.kind > 1.5 && P.kind < 2.5 || P.kind > 5.5;
                half3 c = P.kind < 1.5 ? _DropColor.rgb : sandy ? _SandColor.rgb * (P.kind > 5.5 ? 1.08 : 0.80 + 0.35 * frac(P.seed * 9.3)) : _SnowColor.rgb;
                half3 s = P.kind < 1.5 ? _DropColor.rgb * 0.8 : sandy ? c * half3(0.80, 0.76, 0.74) : _Shade.rgb;
                o.lit = c * (sky * 0.82 + sun.color * 0.60 * lightOn);
                o.dim = s * (sky * 0.72 + sun.color * 0.26 * lightOn);
                o.sunVS = half3(dot(sun.direction, right), dot(sun.direction, up), dot(sun.direction, V));
                float alpha;
                if (cloud) alpha = (P.kind < 1.5 ? 0.15 : P.kind > 5.5 ? 0.26 : 0.32) * saturate(k * 6) * (1 - k) * (1 - k);
                else alpha = (P.kind < 0.5 ? 0.62 : 0.96) * saturate((1 - k) * 5);
                o.more = float4(alpha / (cloud ? 1 : lerp(1, grow, 0.8)), P.kind, o.positionCS.w, ComputeFogFactor(o.positionCS.z));
                o.own = float2(P.seed, k);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q);
                clip(1 - r);
                half a = i.more.x;
                half3 n = half3(i.q, sqrt(saturate(1 - r * r))), c;
                half wrap = saturate(dot(n, i.sunVS) * 0.6 + 0.45);
                if (IP_Cloud(i.more.y))
                {
                    float2 at = i.q * 1.7 + i.own.x * 57;
                    float torn = N(at) * 0.5 + N(at * 2.3 + 5) * 0.3 + N(at * 5.1 + 9) * 0.2;
                    half body = saturate((1 - r) * 1.25 + (torn - 0.62) * (1.5 + i.own.y));
                    a *= body * body * (3 - 2 * body);
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                    a *= saturate((scene - i.more.z) / 0.3);
                    c = lerp(i.dim, i.lit, 0.35 + 0.5 * saturate(dot(normalize(half3(i.q * 0.8 + (torn - 0.5) * 1.6, 0.9)), i.sunVS) * 0.55 + 0.42));
                }
                else if (i.more.y < 0.5)
                {
                    // a drop: dark rim, a bright point where the sun goes through
                    half glint = pow(saturate(dot(n, normalize(i.sunVS + half3(0, 0, 1)))), 24);
                    half rim = smoothstep(0.35, 1, r);
                    c = lerp(i.lit * 1.12, i.dim * 0.95, rim) + glint * 1.6;
                    a *= smoothstep(1, 0.35, r) * lerp(0.75, 1, glint);          // (soft-ended: a streak, not a bead)
                }
                else if (i.more.y > 4.5)
                {
                    // a splinter of ice: a crooked four-sided flake that turns as it flies, clear blue with one face catching the sun
                    float s = i.own.x * 40, turn = s + i.own.y * (6 + 16 * frac(i.own.x * 7.7)) * (i.own.x > 0.5 ? 1 : -1);
                    float2 e = float2(cos(turn), sin(turn)), h = float2(-e.y, e.x);
                    float2 f = float2(dot(i.q, e), dot(i.q, h) * (1.4 + 1.8 * frac(i.own.x * 13.1)));
                    float out2 = max(abs(f.x) * 0.92 + f.y * 0.45, abs(f.y) * 0.95 - f.x * 0.30);
                    a *= smoothstep(0.80, 0.66, out2);
                    half3 nf = normalize(half3(sin(turn * 1.7) * 0.8, cos(turn * 1.3) * 0.8, 0.6));
                    half face = saturate(dot(nf, i.sunVS) * 0.6 + 0.4), cut = step(0.12, f.x * 0.7 + f.y);
                    c = lerp(i.dim * half3(0.52, 0.78, 0.92), i.lit * half3(0.84, 0.97, 1), saturate(face * 0.75 + cut * 0.35));
                    c += smoothstep(0.58, 0.70, out2) * 0.18 + step(0.93, face) * 0.9;
                    a *= 0.92;
                }
                else
                {
                    float ang = atan2(i.q.y, i.q.x), s = i.own.x * 40;
                    float out_ = 0.80 + 0.13 * sin(ang * 3 + s) + 0.07 * sin(ang * 5 + s * 1.7);
                    a *= smoothstep(out_, out_ * 0.55, r);
                    c = lerp(i.dim, i.lit, wrap);
                    // shaved ice winks
                    if (i.more.y > 2.5) c += step(0.93, frac(i.own.x * 17.7)) * step(0.6, sin(i.own.y * 60 + s)) * 1.2;
                }
                return half4(MixFog(c, i.more.w), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
