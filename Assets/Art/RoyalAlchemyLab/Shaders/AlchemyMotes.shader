// Royal alchemy lab (R1122): what rises out of the melt (2026-12-29, the user: "움직이는 연기 또는 그에 대한 잔 효과들"): silver flakes that turn
// and flash in the west, sparks that shoot up and die in the east, green lights that wander in the north. One mesh of small squares
// (RoyalAlchemyLabDressing.Air.cs), each a function of _AlchemyClock: its base in the hall, uv0 = corner and two chances, uv1 =
// kind (0, 1, 2), how often it is born in the clock's 240 s, how high it goes, its size (m). Never smaller than a pixel and a half: dimmer instead.
Shader "ChessFight/AlchemyMotes"
{
    Properties
    {
        _Glow ("Glow", Float) = 7
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Motes"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AlchemyZone.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings { float4 at : SV_POSITION; float2 uv : TEXCOORD0; half3 colour : TEXCOORD1; };

            float3 Path(float3 base, float life, float2 s, float kind, float high)
            {
                float3 p = base;
                float w = 6.2832;
                if (kind < .5) p += float3(sin(w * (life * 1.3 + s.x)) * 1.1, high * life, cos(w * (life * 1.1 + s.y)) * 1.1);
                else if (kind < 1.5)
                {
                    float up = 1 - (1 - life) * (1 - life);
                    p += float3(sin(w * (life * 2.1 + s.x)) * (.3 + 1.6 * life), high * up, cos(w * (life * 1.7 + s.y)) * (.3 + 1.6 * life));
                }
                else p += float3(sin(w * (life * 1.0 + s.x)) * 2.6 + sin(w * (life * 3.0 + s.y)) * .5, high * life + .5 * sin(w * (life * 4.0 + s.x)), cos(w * (life * 1.0 + s.y)) * 2.6);
                return p;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 s = v.a.zw;
                float kind = v.b.x, w = 6.2832;
                float life = frac(_AlchemyClock * v.b.y / 240.0 + s.x);
                float3 local = Path(v.at.xyz, life, s, kind, v.b.z);
                float4 eye = mul(UNITY_MATRIX_V, float4(TransformObjectToWorld(local), 1));
                float far_ = max(-eye.z, .05);
                float shine;
                float2 corner = v.a.xy;
                float size = v.b.w;
                half3 colour;
                if (kind < .5)
                {
                    float turn = abs(sin(w * (life * (7 + floor(s.y * 6)) + s.y)));
                    shine = .12 + 1.6 * pow(turn, 9.0);
                    corner.x *= .35 + .65 * turn;                                   // a flake seen edge on
                    colour = half3(.80, .92, 1.15);
                }
                else if (kind < 1.5)
                {
                    shine = pow(1 - life, 1.4) * (.75 + .45 * sin(w * (life * 23 + s.y)));
                    size *= 1 - .6 * life;
                    float4 next = mul(UNITY_MATRIX_V, float4(TransformObjectToWorld(Path(v.at.xyz, life + .006, s, kind, v.b.z)), 1));
                    float2 way = normalize(next.xy - eye.xy + float2(0, 1e-4));                // longer the way it flies
                    corner = way * corner.y * 1.9 + float2(way.y, -way.x) * corner.x * .75;
                    colour = lerp(half3(1.2, .34, .05), half3(1.25, .82, .28), saturate(1.4 - 1.5 * life));
                }
                else
                {
                    shine = .22 + .95 * pow(.5 + .5 * sin(w * (life * (5 + floor(s.y * 4)) + s.x)), 3.0);
                    colour = half3(.16, 1.05, .46);
                }
                shine *= smoothstep(0.0, .08, life) * smoothstep(1.0, .72, life) * smoothstep(.8, 2.6, far_);
                float least = far_ * 3.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = max(size, least);
                shine *= size * size / (wide * wide) * .5 + .5 * size / wide;
                eye.xy += corner * wide * 2.8;
                o.at = mul(UNITY_MATRIX_P, eye);
                o.uv = v.a.xy;
                o.colour = colour * (shine * _Glow * _AlchemyQuarters);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half r = dot(i.uv, i.uv);
                clip(1 - r);
                half soft = 1 - r;
                return half4(i.colour * (exp(-r * 14.0) + .13 * soft * soft * soft), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
