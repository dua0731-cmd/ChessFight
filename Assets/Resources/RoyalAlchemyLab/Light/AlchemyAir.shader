// R1122 12-30: the sun in the royal alchemy lab's smoky air (the jewel workshop's JewelAir way): the hall's box drawn from inside,
// each pixel's ray walked from the eye to what it meets, the sun's picture (AlchemySunMask) read at each step and scattered
// forward (Henyey-Greenstein). One broad slant of light over the wall's rim with the still's and the flues' shade in it. Thin: it
// never hides what stands behind it.
Shader "ChessFight/VFX/Alchemy Air"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _Sun ("the sun's picture", 2D) = "black" {}
        _Air ("The air's colour (rgb)", Color) = (1, 0.93, 0.8, 1)
        _Thick ("How much it scatters (1/m)", Float) = 0.002
        _Forward ("Forward scattering g", Range(0, 0.9)) = 0.3
        _Reach ("How far the ray is walked (m)", Float) = 90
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            TEXTURE2D(_Sun);
            CBUFFER_START(UnityPerMaterial)
                half4 _Air;
                float _Thick, _Forward, _Reach;
                float4 _SunU, _SunV;               // world to the picture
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
                float met = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams) / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.05);
                float3 ro = TransformWorldToObject(eye), rd = TransformWorldToObjectDir(way, false);
                float3 t0 = (-0.5 - ro) / rd, t1 = (0.5 - ro) / rd, lo = min(t0, t1);
                float from = max(max(lo.x, max(lo.y, lo.z)), 0), to = min(min(met, back), from + _Reach);
                if (to <= from) return 0;
                const int steps = 8;
                float pace = (to - from) / steps, at = from + pace * InterleavedGradientNoise(i.positionCS.xy, 0);
                float lod = 2.5 + 0.5 * log2(1 + pace);
                half sum = 0;
                [loop] for (int k = 0; k < steps; k++, at += pace)
                {
                    float4 p = float4(eye + way * at, 1);
                    sum += SAMPLE_TEXTURE2D_LOD(_Sun, sampler_LinearClamp, float2(dot(_SunU, p), dot(_SunV, p)), lod).r;
                }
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
