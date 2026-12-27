// R1123 12-25 · the sun in the workshop's air: the hall's box (its back faces, so it works with the camera inside), each
// pixel's ray walked from the eye to what it meets and the sun's picture (JewelSun.hlsl) read at each step, scattered
// forward (Henyey-Greenstein). The picture is read from its small sizes, so a few steps are smooth: no shadow map (the
// game's own shafts read that and end 40 m from the eye), no second pass. Very thin: the beams tell where the light comes
// from, they never hide what stands behind them.
Shader "ChessFight/VFX/Jewel Air"
{
    Properties
    {
        _Air ("The air's colour (rgb)", Color) = (1, 0.96, 0.88, 1)
        _Thick ("How much it scatters (1/m)", Float) = 0.004
        _Forward ("Forward scattering g", Range(0, 0.9)) = 0.35
        _Reach ("How far the ray is walked (m)", Float) = 80
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Air"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "../JewelSun.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Air;
                float _Thick, _Forward, _Reach;
            CBUFFER_END

            struct Out { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; };
            Out vert(float4 positionOS : POSITION)
            {
                Out o;
                o.p = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                return o;
            }

            half4 frag(Out i) : SV_Target
            {
                float3 eye = GetCameraPositionWS(), way = i.p - eye;
                float back = length(way);
                way /= back;
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float met = LinearEyeDepth(raw, _ZBufferParams) / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.05);
                // into the box where the eye stands outside it
                float3 ro = TransformWorldToObject(eye), rd = TransformWorldToObjectDir(way, false);
                float3 t0 = (-0.5 - ro) / rd, t1 = (0.5 - ro) / rd, lo = min(t0, t1);
                float from = max(max(lo.x, max(lo.y, lo.z)), 0), to = min(min(met, back), from + _Reach);
                if (to <= from) return 0;
                const int steps = 10;
                float pace = (to - from) / steps;
                float at = from + pace * InterleavedGradientNoise(i.positionCS.xy, 0);
                float lod = 1.6 + 0.5 * log2(1 + pace);
                half3 sum = 0;
                [loop] for (int k = 0; k < steps; k++, at += pace) sum += JW_SunIn(eye + way * at, lod);
                Light sun = GetMainLight();
                float g = _Forward, c = dot(way, sun.direction);
                float phase = (1 - g * g) / pow(max(1 + g * g - 2 * g * c, 1e-3), 1.5);
                return half4(sum * pace * _Thick * phase * sun.color * _Air.rgb, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
