// Royal alchemy lab (R1122): the two furnaces' own smoke out of their flues, white in the west and gold in the east (2026-12-29, the user:
// "굴둑에서도 그 구역 연기가 나올 수 있게 해줘"). One mesh of soft squares that face the eye (RoyalAlchemyLabDressing.Air.cs), each a puff
// that leaves the flue's mouth, swells, leans away with the wind and thins out: a function of _AlchemyClock. The mesh's base =
// the mouth, its normal = where the wind takes it, its colour = the smoke's (linear); uv0 = corner and two chances, uv1 = how often it is born in 240 s, how
// high it goes, its size at the mouth and at the end (m).
Shader "ChessFight/AlchemyPlume"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much it covers", Range(0, 1)) = .85
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Plume"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 wind : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings
            {
                float4 at : SV_POSITION;
                float4 uv : TEXCOORD0;                 // the corner, turned; the picture's place
                float4 life : TEXCOORD1;               // its age 0 .. 1, chance, eye depth, fog
                half3 colour : TEXCOORD2;
                half3 sun : TEXCOORD3;                 // the sun's way in the square's own axes
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float2 s = v.a.zw;
                float w = 6.2832, life = frac(_AlchemyClock * v.b.x / 240.0 + s.x);
                float up = 1 - pow(1 - life, 1.35);
                float3 p = v.at.xyz + float3(0, v.b.y * up, 0) + v.wind * (life * life * .75 + life * .25);
                p.xz += float2(sin(w * (s.y + life * .8)), cos(w * (s.y * 3.0 + life * .7))) * (.12 + 1.15 * life);
                float size = lerp(v.b.z, v.b.w, pow(life, .75));
                float4 eye = mul(UNITY_MATRIX_V, float4(TransformObjectToWorld(p), 1));
                float turn = w * s.y + (s.y - .5) * 2.4 * life, c = cos(turn), n = sin(turn);
                o.uv.xy = v.a.xy;
                o.uv.zw = float2(c * v.a.x - n * v.a.y, n * v.a.x + c * v.a.y) * .19 + s * float2(7.3, 3.1);
                eye.xy += v.a.xy * size;
                o.at = mul(UNITY_MATRIX_P, eye);
                o.life = float4(life, s.y, -eye.z, ComputeFogFactor(o.at.z));
                o.colour = v.colour.rgb;
                o.sun = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.uv.xy;
                half r = dot(q, q);
                clip(1 - r);
                float life = i.life.x;
                float2 roll = float2(0, -life * .45);
                half4 a = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.zw + roll);
                half4 b = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.zw * 1.9 - roll * 1.5 + .37);
                half n = a.a * .66 + b.a * .34;
                half body = saturate(((1 - r) * 1.7 + n * 1.0 - 1.05 - life * life * .5) * 1.5);
                body *= body * (3 - 2 * body);
                half cover = body * smoothstep(0.0, .05, life) * (1 - smoothstep(.55, 1.0, life)) * _Thick;
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams);
                cover *= saturate((scene - i.life.z) / .8) * smoothstep(1.5, 5.0, i.life.z);
                // a ball of smoke, its billows pushed about by the picture
                half3 ball = normalize(half3(q * .9 + (half2(a.r, a.g) - .5) * .9, sqrt(1 - r) * .8 + .15));
                half sunny = saturate(dot(ball, i.sun) * .6 + .42);
                half light = saturate(.14 + sunny * sunny * (.15 + 1.25 * n));
                half3 c = lerp(i.colour * i.colour * half3(.36, .36, .44), i.colour * .82 + .16, light) * (.8 + .2 * _MainLightColor.rgb) * (.72 + .5 * n);
                c = lerp(c, i.colour * 1.25, .75 * exp(-life * 9.0));                 // the fire's light in it at the mouth
                return half4(MixFog(c, i.life.w) * cover, cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
