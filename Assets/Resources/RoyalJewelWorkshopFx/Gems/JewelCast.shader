// R1123 12-22 · the light a jewel throws on what stands round it (RoyalJewelWorkshopGems.cs): JewelPhotons.compute's map laid
// from the jewel on the floor, the walls, the rocks and whoever stands there, on their own colour, by distance and facing, with
// the shadow of what stands between (a short march through the depth texture).
Shader "ChessFight/Jewel Cast"
{
    Properties
    {
        _Strength ("Strength", Float) = 0.3
        _Reach ("Reach (m)", Float) = 5
        _Cut ("How hard its patches stand out", Float) = 1.15
        [HideInInspector] _Map ("Map", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float _Strength, _Reach, _Cut;
            CBUFFER_END

            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(sign(p.xyz) * _Reach); }

            float3 WorldAt(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            }

            float2 Octa(float3 n)
            {
                n /= abs(n.x) + abs(n.y) + abs(n.z);
                float2 p = n.xz;
                if (n.y < 0) p = (1 - abs(p.yx)) * float2(p.x >= 0 ? 1 : -1, p.y >= 0 ? 1 : -1);
                return p * 0.5 + 0.5;
            }

            half4 frag (float4 pos : SV_POSITION) : SV_Target
            {
                float2 uv = pos.xy / _ScaledScreenParams.xy;
                float3 P = WorldAt(uv), ex = ddx(P), ey = ddy(P);
                float3 q = TransformWorldToObject(P);
                float d = length(q);
                if (d > _Reach || d < 0.1) return 0;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0)), to = (centre - P) / d;
                float3 n = cross(ey, ex);
                n /= max(length(n), 1e-7);
                if (dot(n, _WorldSpaceCameraPos - P) < 0) n = -n;
                float faces = saturate(dot(n, to));
                half3 light = SAMPLE_TEXTURE2D_LOD(_Map, sampler_Map, Octa(q / d), 0).rgb;
                float lum = dot(light, float3(0.3, 0.5, 0.2));
                light *= saturate(lum * _Cut) * 1.25;
                // nothing on the jewel itself, nor just at it
                float fade = saturate(1 - d / _Reach);
                fade *= fade * smoothstep(0.4, 0.6, d);
                if (fade * faces <= 1e-4) return 0;
                // what stands between, as far as the screen shows it
                float clear = 1, start = 0.5 + 0.5 * frac(52.9829189 * frac(dot(pos.xy, float2(0.06711056, 0.00583715))));
                [loop] for (int i = 0; i < 12; i++)
                {
                    float3 at = P + to * ((i + start) / 12) * (d - 0.55) + n * 0.02;
                    float4 cs = TransformWorldToHClip(at);
                    float4 sp = ComputeScreenPos(cs);
                    float2 su = sp.xy / sp.w;
                    if (any(su < 0) || any(su > 1)) break;
                    float eye = LinearEyeDepth(SampleSceneDepth(su), _ZBufferParams), over = cs.w - eye;
                    if (over > 0.05 && over < 0.6) { clear = 0.12; break; }
                }
                // its own colour, not how bright it already is: a patch shows in shade and sun alike
                half3 own = min(SampleSceneColor(uv), 1.2);
                own = own / max(max(own.r, max(own.g, own.b)), 0.05) * (0.22 + 0.55 * max(own.r, max(own.g, own.b)));
                return half4((own * 0.9 + 0.02) * light * faces * fade * clear * _Strength * 1.4 / max(d * d, 0.35), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
