// R1120 12-22 - the ice saws' chips, drops and frost (RoyalIcePondSaws.cs, moved by IP_SawChips.compute): a quad each, read by
// the vertex's number. A chip is a small tumbling facet of ice (its facing turns with its age, so it glints), a drop a
// streak along its path, a puff a soft round of frost that fades into what is behind it.
Shader "ChessFight/Royal Ice Pond Saw Chips"
{
    Properties
    {
        _ChipColor ("Ice", Color) = (0.80, 0.94, 1.0, 1)
        _FrostColor ("Frost", Color) = (0.94, 0.98, 1.0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+21" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #include "IP_SawCommon.hlsl"
            StructuredBuffer<IP_Chip> _Chips;
            CBUFFER_START(UnityPerMaterial)
                half4 _ChipColor, _FrostColor;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                float age : TEXCOORD2;
                half4 color : COLOR;
                float4 more : TEXCOORD1;    // fog, kind, seed, eye depth
            };
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                IP_Chip P = _Chips[vid >> 2];
                uint corner = vid & 3;
                if (P.age >= P.life) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                bool puff = P.kind > 1.5, drop = !puff && P.kind > 0.5;
                float k = P.age / P.life;
                float3 centre = TransformObjectToWorld(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float size = puff ? P.size * (1 + 4.2 * k) : P.size;
                float grow = clamp(1.2 / max(size * pxPerM, 1e-6), 1.0, 6.0);
                float sz = size * grow;
                float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
                float3 pos, n = V;
                if (drop)
                {
                    float3 vw = TransformObjectToWorldDir(P.v, false);
                    float sp = length(vw);
                    float3 along = sp > 0.05 ? vw / sp : up;
                    float3 side = normalize(cross(along, V) + 1e-4);
                    pos = centre + along * q.x * (sz + sp * 0.014) + side * q.y * sz;
                }
                else if (puff)
                    pos = centre + right * q.x * sz + up * q.y * sz;
                else
                {
                    // a facet turning as it flies (still once it lies)
                    float turn = P.seed * 60 + (P.rest > 0.5 ? 0 : P.age * (8 + 14 * frac(P.seed * 7.7)));
                    float c = cos(turn), s = sin(turn);
                    float2 r = float2(q.x * c - q.y * s, q.x * s + q.y * c);
                    pos = centre + right * r.x * sz + up * r.y * sz * (P.rest > 0.5 ? 0.7 : 0.6 + 0.4 * abs(cos(turn * 0.7)));
                    float3 f = float3(cos(turn), 0.75, sin(turn * 1.3));
                    n = normalize(f + V * 0.5);
                }
                o.positionCS = TransformWorldToHClip(pos);
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                half shadow = sun.shadowAttenuation;
                half3 sky = SampleSH(half3(0, 1, 0));
                half3 col; half alpha;
                if (puff)
                {
                    // (12-25: wider and thinner, as white as the snow in the sun - they hung over the ice as a row of tan balls)
                    col = min(_FrostColor.rgb * (sky + sun.color * 0.75 * lerp(0.35, 1, shadow)), 1.3);
                    alpha = 0.17 * saturate(k * 9) * (1 - k) * (1 - k);
                }
                else
                {
                    half glint = pow(saturate(dot(n, normalize(sun.direction + V))), 28) * shadow;
                    half diff = 0.35 + 0.65 * saturate(dot(n, sun.direction));
                    col = lerp(_ChipColor.rgb, 1, frac(P.seed * 5.1) * 0.5) * (sky * 0.95 + sun.color * diff * lerp(0.35, 1, shadow)) + sun.color * glint * (drop ? 0.8 : 1.6);
                    alpha = (drop ? 0.6 : 0.95) * saturate((1 - k) * 4);
                }
                o.color = half4(col, alpha / (puff ? 1 : grow));
                o.q = q;
                o.age = k;
                o.more = float4(ComputeFogFactor(o.positionCS.z), P.kind, P.seed, o.positionCS.w);
                return o;
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                float4 h = frac(sin(float4(dot(i, float2(127.1, 311.7)), dot(i + float2(1, 0), float2(127.1, 311.7)), dot(i + float2(0, 1), float2(127.1, 311.7)), dot(i + 1, float2(127.1, 311.7)))) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }
            half4 frag (Varyings i) : SV_Target
            {
                half a = i.color.a;
                half3 c = i.color.rgb;
                float r = length(i.q);
                if (i.more.y > 1.5)
                {
                    // eaten away by noise from its edge in, more as it ages
                    float2 at = i.q * 1.9 + i.more.z * 57;
                    float torn = Noise(at) * 0.55 + Noise(at * 2.3 + 5) * 0.3 + Noise(at * 5.1 + 9) * 0.15;
                    float body = saturate((1 - r) * 1.3 + (torn - 0.62) * (1.4 + i.age));
                    a *= body * body * (3 - 2 * body);
                    c *= 0.82 + 0.3 * torn;
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                    a *= saturate((scene - i.more.w) / 0.18);
                }
                else if (i.more.y > 0.5) a *= smoothstep(1.0, 0.2, r);
                else
                {
                    // a splinter: what four uneven cuts leave, its two faces catching the light differently
                    float s = i.more.z * 6.2831853;
                    float2 cut = i.q * float2(1, 1.25 + 1.5 * frac(i.more.z * 9.7));
                    float edge = 1;
                    for (int j = 0; j < 4; j++)
                    {
                        float h = frac(i.more.z * (31.7 + 17.3 * j)), t = s + (j + 0.75 * h) * 1.5708;
                        edge = min(edge, 0.36 + 0.5 * h - dot(cut, float2(cos(t), sin(t))));
                    }
                    clip(edge);
                    float side = dot(cut, float2(cos(s * 3), sin(s * 3))) - 0.1;
                    c *= side > 0 ? 1.12 : 0.74;
                    c += 0.22 * smoothstep(0.10, 0.0, edge);
                    a *= 0.72 + 0.28 * smoothstep(0.22, 0.0, edge);
                }
                return half4(MixFog(c, i.more.x), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
