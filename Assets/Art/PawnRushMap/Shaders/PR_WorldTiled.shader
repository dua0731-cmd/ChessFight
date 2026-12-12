// A tiling picture laid in WORLD space, so a code-built box of any size wears it at its true scale with no UVs and no
// seam between boxes (R1087: the knight stables' cream ashlar walls, PR_CreamAshlar). Each face takes the picture along
// its own plane: a face looking along x reads (z, y), along z reads (x, y), a top reads (x, z); slanted faces blend the
// three. One tile is _TileSize metres (u along the wall, v up). The normal picture is plain RGB (normal * .5 + .5, not
// Unity's packed normal map), tipped onto each plane's own axes.
// URP: lit like URP's Lit (Shaders/URP/CFLit.hlsl), with its own shadow and depth passes (CoursePattern's pattern).
Shader "ChessFight/WorldTiled"
{
    Properties
    {
        _BaseMap ("Albedo (sRGB)", 2D) = "white" {}
        _NormalMap ("Normal (plain RGB, linear)", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _TileSize ("Tile size (m): x along, y up", Vector) = (4.8, 2.4, 0, 0)
        _NormalStrength ("Normal strength", Range(0, 2)) = 1
        _Glossiness ("Smoothness", Range(0, 1)) = 0.15
        _Metallic ("Metallic", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _NormalMap_ST;
        half4 _Tint;
        float4 _TileSize;
        half _NormalStrength, _Glossiness, _Metallic;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CFLitVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // The picture carries the stone, painted as the concept sheet paints it: the house surface set (limestone
            // grain and hollows) is left off, so nothing but the picture's own soft strokes shows on the faces.
            #define CF_SURFACE_NONE
            #include "Assets/Shaders/URP/CFLit.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            half3 Tangent(float2 uv)
            {
                half3 t = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv).rgb * 2.0 - 1.0;
                t.xy *= _NormalStrength;
                return t;
            }

            half4 frag(CFLitVaryings i) : SV_Target
            {
                float3 p = i.positionWS;
                float3 n = normalize(i.normalWS);
                float3 w = pow(abs(n), 4.0);
                w /= (w.x + w.y + w.z);
                float2 scale = 1.0 / max(_TileSize.xy, 0.01);

                // Each plane's u runs so the picture reads the right way round from outside the face.
                float2 uvX = float2(p.z * (n.x >= 0 ? -1.0 : 1.0), p.y) * scale;
                float2 uvZ = float2(p.x * (n.z >= 0 ? 1.0 : -1.0), p.y) * scale;
                float2 uvY = float2(p.x, p.z) * scale;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb * w.x
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb * w.y
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb * w.z;

                // Tip each plane's tangent normal onto its world axes (u axis, v axis) and add to the face normal.
                half3 tX = Tangent(uvX), tY = Tangent(uvY), tZ = Tangent(uvZ);
                float3 dX = float3(0, tX.y, tX.x * (n.x >= 0 ? -1.0 : 1.0));
                float3 dZ = float3(tZ.x * (n.z >= 0 ? 1.0 : -1.0), tZ.y, 0);
                float3 dY = float3(tY.x, 0, tY.y);
                i.normalWS = normalize(n + dX * w.x + dY * w.y + dZ * w.z);

                return CFShade(i, albedo * _Tint.rgb, _Metallic, _Glossiness, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex CFShadowVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }
    }
}
