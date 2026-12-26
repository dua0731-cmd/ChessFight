// R1120 12-26 - the grains of the chute's shallow snow (RoyalIcePondChuteSnow.cs): a quad each, all from its own number and the
// clock, nothing kept. Most lie on the cover and go where it is worn through; some trickle down the boards; a few veils of powder
// creep over it. The pavilion's grains (IP_Snow.shader) up close: uneven crumbs lit by the sun and the sky.
Shader "ChessFight/Royal Ice Pond Chute Snow Grains"
{
    Properties
    {
        _SnowColor ("Snow", Color) = (0.95, 0.975, 1.0, 1)
        _Shade ("In shade", Color) = (0.74, 0.83, 0.97, 1)
        _Veil ("Powder: how thick", Float) = 0.13
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #include "IP_ChuteSnowCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor, _Shade;
                float _Veil;
            CBUFFER_END
            float4 _Run;                 // the clock (s, goes round at .y), its round, veils, trickling grains (the first ones)
            uint Pcg(uint v) { uint s = v * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
            float Rnd(inout uint s) { s = Pcg(s); return (s >> 8) / 16777216.0; }
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                float4 more : TEXCOORD1;        // alpha, 1 a veil, eye depth, fog
                half3 sunVS : TEXCOORD2;
                half3 lit : TEXCOORD3;
                half3 dim : TEXCOORD4;
                float seed : TEXCOORD5;
            };
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(-10, -10, -10, 1);
                uint id = vid >> 2, corner = vid & 3, s = id * 7919u + 17u;
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                float a = Rnd(s), b = Rnd(s), c = Rnd(s), d = Rnd(s);
                bool veil = id < (uint)_Run.z, trickle = !veil && id < (uint)(_Run.z + _Run.w);
                float half_ = _Chute.x - 0.02, len = _Chute.y;
                float size, alpha = 1;
                float3 p;
                if (veil || trickle)
                {
                    // round and round: a whole number of its lives in the clock's round
                    float lives = floor(_Run.y / (veil ? lerp(2.6, 4.2, c) : lerp(1.6, 4.4, c)));
                    float at = _Run.x / _Run.y * lives + d, k = frac(at);
                    uint s2 = id * 31u + (uint)floor(at) * 2654435u + 5u;
                    float a2 = Rnd(s2), b2 = Rnd(s2), c2 = Rnd(s2);
                    float go = veil ? lerp(1.6, 3.4, c2) : lerp(0.35, 2.4, c2 * c2);
                    float2 xz = float2((a2 * 2 - 1) * half_ * (veil ? 0.8 : 1), b2 * len + go * (veil ? k : k * k * (1.6 - 0.6 * k)));
                    xz.x += sin(k * 9 + a * 40) * (veil ? 0.12 : 0.02);
                    if (xz.y > len) return o;
                    xz.x = clamp(xz.x, -half_, half_);
                    float hop = veil ? 0 : abs(sin(k * (9 + 16 * b) + a * 6)) * 0.030 * k * b;
                    size = veil ? lerp(0.14, 0.34, a) * (0.7 + 0.9 * k) : lerp(0.005, 0.0125, a * a);
                    p = float3(xz.x, BOARDS + max(SnowDepth(xz), 0) + size * (veil ? 0.35 : 0.7) + hop, xz.y);
                    alpha = saturate(k * 8) * saturate((1 - k) * 5);
                    if (veil) alpha = _Veil * saturate(k * 4) * (1 - k);
                }
                else
                {
                    float2 xz = float2((a * 2 - 1) * half_, b * len);
                    // farther off fewer do: they are smaller than a pixel there
                    if (frac(c * 23.7) * distance(_WorldSpaceCameraPos, TransformObjectToWorld(float3(xz.x, 0, xz.y))) > 9) return o;
                    float deep = SnowDepth(xz);
                    if (deep < 0.003 && c > 0.10) return o;          // worn through: a crumb here and there stays on the boards
                    size = lerp(0.0045, 0.0125, d * d);
                    p = float3(xz.x, BOARDS + max(deep, 0) + size * 0.35, xz.y);
                }
                float3 centre = TransformObjectToWorld(p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float grow = clamp(1.0 / max(size * pxPerM, 1e-6), 1.0, 4.0);
                o.positionCS = TransformWorldToHClip(centre + (right * q.x + up * q.y) * size * grow);
                o.q = q;
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre + V * 0.03));
                half3 sky = SampleSH(half3(0, 1, 0));
                half lightOn = lerp(0.3, 1, sun.shadowAttenuation);
                o.lit = _SnowColor.rgb * (sky * 0.98 + sun.color * 0.92 * lightOn);
                o.dim = _Shade.rgb * (sky * 0.84 + sun.color * 0.56 * lightOn);
                if (!veil) o.lit *= half3(0.88, 0.91, 0.96) + half3(0.12, 0.09, 0.04) * smoothstep(0.1, 0.75, frac(c * 7.31));
                o.sunVS = half3(dot(sun.direction, right), dot(sun.direction, up), dot(sun.direction, V));
                o.more = float4(veil ? alpha : 0.96 * alpha / lerp(1, grow, 0.8), veil ? 1 : 0, o.positionCS.w, ComputeFogFactor(o.positionCS.z));
                o.seed = c;
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q);
                clip(1 - r);
                half a = i.more.x;
                half3 c;
                if (i.more.y > 0.5)
                {
                    float2 at = i.q * 1.7 + i.seed * 57;
                    float torn = SnowNoise(at) * 0.5 + SnowNoise(at * 2.3 + 5) * 0.3 + SnowNoise(at * 5.1 + 9) * 0.2;
                    half body = saturate((1 - r) * 1.25 + (torn - 0.62) * 1.8);
                    a *= body * body * (3 - 2 * body);
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                    a *= saturate((scene - i.more.z) / 0.2);
                    c = lerp(i.dim, i.lit, 0.35 + 0.5 * saturate(dot(normalize(half3(i.q * 0.8 + (torn - 0.5) * 1.6, 0.9)), i.sunVS) * 0.55 + 0.42));
                }
                else
                {
                    float ang = atan2(i.q.y, i.q.x), s = i.seed * 40;
                    float out_ = 0.84 + 0.07 * sin(ang * 4 + s) + 0.08 * sin(ang * 7 + s * 1.7);
                    a *= smoothstep(out_, out_ * 0.55, r);
                    half3 n = half3(i.q, sqrt(saturate(1 - r * r)));
                    c = lerp(i.dim, i.lit, saturate(dot(n, i.sunVS) * 0.6 + 0.45));
                }
                return half4(MixFog(c, i.more.w), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
