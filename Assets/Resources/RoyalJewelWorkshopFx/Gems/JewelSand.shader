// R1123 12-25 · the jewel dust in the yard's bins: the dust's own picture at two sizes laid over each other (one alone showed
// its repeat as rows, like cloth), coloured by the mesh's corners (jw_bins.sand: a bay's colour, pale at its walls, darker
// round what stands in it), and grains that glint one by one as the eye goes by - each a tiny facet of its own tilt, seen
// near only.
Shader "ChessFight/Jewel Sand"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0.7
        _Glint ("How bright a grain glints", Float) = 1.6
        _Grain ("Grains a metre", Float) = 22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Glint;
            float _Grain;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        #include "JewelPasses.hlsl"
        #include "../JewelSun.hlsl"
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex JewelVert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            float3 Hash3 (float2 c)
            {
                float3 q = float3(dot(c, float2(127.1, 311.7)), dot(c, float2(269.5, 183.3)), dot(c, float2(419.2, 371.9)));
                return frac(sin(q) * 43758.5453);
            }

            half4 frag (JewelOut i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.p), up = normalize(i.n);
                float2 wide = float2(i.uv.x * 0.80 - i.uv.y * 0.60, i.uv.x * 0.60 + i.uv.y * 0.80) * 0.41 + 0.37;
                half3 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb, b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, wide).rgb;
                half3 dust = (a * 0.55 + b * 0.45) * _BaseColor.rgb * i.color.rgb;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                bump.xy += UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, wide), _BumpScale).xy;
                float3 side = cross(up, i.t.xyz) * i.t.w;
                float3 n = normalize(i.t.xyz * bump.x + side * bump.y + up);

                float occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                #endif
                half3 air = SampleSH(n) * occlusion;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.p));
                sun.shadowAttenuation *= JW_SunIn(i.p, 0).g;      // only where the glass lets it in
                half3 shine = sun.color * sun.shadowAttenuation;
                half3 colour = dust * (air + shine * saturate(dot(n, sun.direction)));

                // the grains
                float2 g = i.p.xz * _Grain, cell = floor(g);
                float2 wideness = fwidth(g);
                half near = saturate(1.6 - max(wideness.x, wideness.y) * 2.2);
                [branch] if (near > 0)
                {
                    float3 h = Hash3(fmod(cell, 1024));
                    float2 off = frac(g) - 0.5 - (h.xy - 0.5) * 0.5;
                    half dot1 = smoothstep(0.24, 0.06, length(off));
                    float3 facet = normalize(up + (h.zxy - 0.5) * 1.7);
                    float3 R = reflect(-V, facet);
                    half sky = pow(saturate(R.y), 24);                                  // the glass roof over the hall
                    half beam = pow(saturate(dot(R, sun.direction)), 60);
                    half3 tint = lerp(half3(1, 1, 1), i.color.rgb * 1.3, h.y * 0.8);
                    colour += tint * dot1 * near * _Glint * step(0.45, h.z) * (sky * (air * 2.2) + beam * shine * 2.5);
                }
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex JewelShadowVert
            #pragma fragment JewelShadowFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex JewelDepthVert
            #pragma fragment JewelDepthFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex JewelNormalVert
            #pragma fragment JewelNormalFrag
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
