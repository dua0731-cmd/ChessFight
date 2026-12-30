// Royal alchemy lab (R1122): steam under pressure (2026-12-29, the user: "이제 다른 장애물 연출 작업 모두 시작 해"): the circles' columns and
// what leaks from a burst one, the pipe joints' seams, the pots' lids, the helmet's vents, the bellows' blast. Tapered tubes from a root along
// an axis, drawn out with noise along their way, so that they read as jets and never as clouds. How long, how wide, how strong and how far
// gone from below each is: _AlchemyJets (RoyalAlchemyLabDressing.Devices.cs, the device clock). normal = the axis; uv0 = round, along, which
// jet, radius at the root; uv1 = radius at the end, length (m), a chance, 1 the core; uv2 = out of the axis (may be longer than 1);
// uv3 = the noise's turns round, its scale a metre, its run a second; colour = its tint (linear), alpha how dense.
Shader "ChessFight/AlchemyJet"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much it covers", Range(0, 1)) = .8
        _Glow ("The melt's light at its root", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+14" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Jet"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AlchemyZone.hlsl"
            float4 _AlchemyJets[48];
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick, _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 axis : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; float4 d : TEXCOORD3; };
            struct Varyings
            {
                float4 at : SV_POSITION;
                float4 uv : TEXCOORD0;                 // the two noises
                float4 run : TEXCOORD1;                // along (0 .. 1), metres along, how strong, how far gone from below
                float3 side : TEXCOORD2;
                float4 eye : TEXCOORD3;                // to the eye; fog
                half4 colour : TEXCOORD4;
                float2 more : TEXCOORD5;               // eye depth, core
            };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float4 s = _AlchemyJets[(int)(v.a.z + .5)];
                if (s.z <= .004) { o.at = float4(2, 2, 2, 1); return o; }
                float k = v.a.y, m = k * v.b.y * s.x, turn = 6.2832 * v.a.x;
                float r = lerp(v.a.w, v.b.x, pow(k, .8)) * s.y;
                // it trembles, more the farther out: whole turns of the 240 s clock
                float beat = _AlchemyClock * 6.2832 / 240.0;
                r *= 1 + k * (.10 * sin(turn * 2 + m * 2.1 - beat * 1500.0 + v.b.z * 40) + .07 * sin(turn * 3 - m * 3.7 - beat * 2340.0));
                float3 world = TransformObjectToWorld(v.at.xyz + v.axis * m + v.c.xyz * r);
                o.at = TransformWorldToHClip(world);
                float round_ = v.a.x * v.d.x + v.b.z;
                o.uv = float4(round_, m * v.d.y - _AlchemyClock * v.d.z, round_ * 2 + .37, m * v.d.y * 2.3 - _AlchemyClock * v.d.z * 2 + .61);
                o.run = float4(k, m, s.z, s.w);
                o.side = TransformObjectToWorldDir(v.c.xyz);
                o.eye = float4(_WorldSpaceCameraPos - world, ComputeFogFactor(o.at.z));
                o.colour = v.colour;
                o.more = float2(-mul(UNITY_MATRIX_V, float4(world, 1)).z, v.b.w);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 v = normalize(i.eye.xyz), n = normalize(i.side);
                half facing = abs(dot(n, v));
                half2 a = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.xy).rb;
                half2 b = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.zw).rb;
                half d = a.x * .45 + b.x * .30 + b.y * .35;                                                      // ~ .55 in the middle
                half threads = smoothstep(.40, .74, d);
                float k = i.run.x;
                half body = smoothstep(.10, .85, facing + (d - .55) * 1.1);
                half cover = body * lerp(.42, 1.0, threads);
                cover *= 1 - smoothstep(.50, 1.0, k + (d - .55) * .5);
                cover *= smoothstep(i.run.w * 1.25 - .25, i.run.w * 1.25 + .02, k + (d - .55) * .45);         // let go at its root
                cover *= smoothstep(0.0, .03, k) * saturate(i.run.z);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams);
                cover *= saturate((scene - i.more.x) / .35) * smoothstep(.9, 3.2, i.more.x);
                cover *= i.colour.a * _Thick;
                half sunny = saturate(dot(n, _MainLightPosition.xyz) * .5 + .5);
                half3 white = lerp(half3(1, 1, 1), i.colour.rgb, .30);
                half3 c = white * (.36 + .60 * sunny * (.70 + .40 * threads)) * (.75 + .25 * _MainLightColor.rgb);
                c += i.colour.rgb * (_Glow * (exp(-i.run.y * 1.3) * (.9 + .8 * i.more.y) + .06)) * _AlchemyQuarters;
                return half4(MixFog(c, i.eye.w) * cover, cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
