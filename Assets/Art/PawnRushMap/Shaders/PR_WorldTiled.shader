// A tiling picture laid in WORLD space, so a code-built box of any size wears it at its true scale with no UVs and no
// seam between boxes (R1087: the knight stables' cream ashlar walls, PR_CreamAshlar). Each face takes the picture along
// its own plane: a face looking along x reads (z, y), along z reads (x, y), a top reads (x, z); slanted faces blend the
// three. One tile is _TileSize metres (u along the wall, v up). The normal picture is plain RGB (normal * .5 + .5, not
// Unity's packed normal map), tipped onto each plane's own axes. Its alpha may carry a height (0 joint, 1 face) for
// the opt-in joint shade and parallax; with _HeightAO, _Parallax, _RowShift and _Patches at 0 a material looks as before.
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
        // R1080 (12-15, the flag drill yard's walls): all 0 = off, the way every other material using this shader
        // looks. They read a height in the normal picture's alpha (0 = joint bottom, 1 = block face).
        _HeightAO ("Joint shade from height (normal alpha)", Range(0, 1)) = 0
        _Parallax ("Parallax depth (m) from height", Range(0, 0.06)) = 0
        _RowShift ("Slide each tile row sideways (walls)", Range(0, 1)) = 0
        _Patches ("Broad patches over metres", Range(0, 1)) = 0
        // R1080 (12-17, the flag drill yard's wall tops wear the panel's big slabs): with _UseTop 1 a top face reads its
        // own pair of pictures, _TopTileSize metres square, with no row slide and no parallax. 0 = off (as before).
        _UseTop ("Tops read their own pictures", Range(0, 1)) = 0
        _TopMap ("Top albedo (sRGB)", 2D) = "white" {}
        _TopNormalMap ("Top normal (plain RGB, linear)", 2D) = "bump" {}
        _TopTileSize ("Top tile size (m): x, z", Vector) = (6.4, 6.4, 0, 0)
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
        half _HeightAO, _Parallax, _RowShift, _Patches;
        float4 _TopMap_ST, _TopNormalMap_ST, _TopTileSize;
        half _UseTop;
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
            TEXTURE2D(_TopMap); SAMPLER(sampler_TopMap);
            TEXTURE2D(_TopNormalMap); SAMPLER(sampler_TopNormalMap);

            // One plane of the three: its picture coordinates, the mip gradients of the plain (unslid) coordinates, and
            // the eye in the plane's frame (along u, along v, out of the face), from the surface towards the camera.
            struct Plane { float2 uv; float2 gx, gy; float3 eye; };

            Plane MakePlane(float2 uv, float3 uAxis, float3 vAxis, float3 outAxis, float3 view)
            {
                Plane q;
                q.uv = uv;
                q.gx = ddx(uv);
                q.gy = ddy(uv);
                q.eye = float3(dot(view, uAxis), dot(view, vAxis), abs(dot(view, outAxis)));
                return q;
            }

            // R1080 (12-15, the user: the flag drill yard's walls look like a picture stuck on):
            // each tile row slides sideways by its own amount, so a long wall stops repeating the same picture on a
            // grid (the bed joint along the tile's edge hides the step); then parallax reads the picture where the
            // eye's ray meets the height (two steps, offset-limited: faces stay put, joints sink).
            float2 Where(Plane q, float row, float2 scale)
            {
                float2 uv = q.uv;
                if (row >= 0.0 && _RowShift > 0.0)
                    uv.x += CFHash(float2(floor(uv.y), row)) * _RowShift;
                if (_Parallax > 0.0)
                {
                    float2 sink = q.eye.xy / (q.eye.z + 0.42) * _Parallax * scale;
                    half h = SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uv, q.gx, q.gy).a;
                    half h2 = SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uv + (h - 1.0) * sink, q.gx, q.gy).a;
                    uv += ((h + h2) * 0.5 - 1.0) * sink;
                }
                return uv;
            }

            half4 frag(CFLitVaryings i) : SV_Target
            {
                float3 p = i.positionWS;
                float3 n = normalize(i.normalWS);
                float3 w = pow(abs(n), 4.0);
                w /= (w.x + w.y + w.z);
                float2 scale = 1.0 / max(_TileSize.xy, 0.01);
                float3 view = GetWorldSpaceNormalizeViewDir(p);

                // Each plane's u runs so the picture reads the right way round from outside the face.
                float sx = n.x >= 0 ? -1.0 : 1.0, sz = n.z >= 0 ? 1.0 : -1.0;
                Plane qX = MakePlane(float2(p.z * sx, p.y) * scale, float3(0, 0, sx), float3(0, 1, 0), float3(1, 0, 0), view);
                Plane qZ = MakePlane(float2(p.x * sz, p.y) * scale, float3(sz, 0, 0), float3(0, 1, 0), float3(0, 0, 1), view);
                bool top = _UseTop > 0.5;
                float2 scaleY = top ? 1.0 / max(_TopTileSize.xy, 0.01) : scale;
                Plane qY = MakePlane(float2(p.x, p.z) * scaleY, float3(1, 0, 0), float3(0, 0, 1), float3(0, 1, 0), view);
                // Rows slide on the walls only (a different set of slides on the walls facing x and those facing z).
                float2 uvX = Where(qX, 1.0 + (sx > 0 ? 0.5 : 0.0), scale);
                float2 uvZ = Where(qZ, 2.0 + (sz > 0 ? 0.5 : 0.0), scale);
                float2 uvY = top ? qY.uv : Where(qY, -1.0, scale);

                half3 albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvX, qX.gx, qX.gy).rgb * w.x
                             + (top ? SAMPLE_TEXTURE2D_GRAD(_TopMap, sampler_TopMap, uvY, qY.gx, qY.gy).rgb
                                    : SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvY, qY.gx, qY.gy).rgb) * w.y
                             + SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvZ, qZ.gx, qZ.gy).rgb * w.z;

                // Tip each plane's tangent normal onto its world axes (u axis, v axis) and add to the face normal.
                half4 mX = SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uvX, qX.gx, qX.gy);
                half4 mY = top ? SAMPLE_TEXTURE2D_GRAD(_TopNormalMap, sampler_TopNormalMap, uvY, qY.gx, qY.gy)
                               : SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uvY, qY.gx, qY.gy);
                half4 mZ = SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, uvZ, qZ.gx, qZ.gy);
                half3 tX = mX.rgb * 2.0 - 1.0, tY = mY.rgb * 2.0 - 1.0, tZ = mZ.rgb * 2.0 - 1.0;
                tX.xy *= _NormalStrength; tY.xy *= _NormalStrength; tZ.xy *= _NormalStrength;
                float3 dX = float3(0, tX.y, tX.x * sx);
                float3 dZ = float3(tZ.x * sz, tZ.y, 0);
                float3 dY = float3(tY.x, 0, tY.y);
                i.normalWS = normalize(n + dX * w.x + dY * w.y + dZ * w.z);

                // The joints hold light back and are duller than the faces.
                half smoothness = _Glossiness;
                if (_HeightAO > 0.0)
                {
                    half h = mX.a * w.x + mY.a * w.y + mZ.a * w.z;
                    albedo *= lerp(1.0, 0.45 + 0.55 * smoothstep(0.0, 0.45, h), _HeightAO);
                    smoothness *= lerp(1.0, 0.4 + 0.6 * h, _HeightAO);
                }
                // Broad patches, a few metres across: a wall a little lighter, darker, warmer or greyer here and there,
                // on the world's planes so boxes laid side by side share them.
                if (_Patches > 0.0)
                {
                    float3 q = p / 4.5;
                    half m = CFMacro(q.zy) * w.x + CFMacro(q.xz + 31.7) * w.y + CFMacro(q.xy + 63.1) * w.z;
                    half c = CFMacro(q.zy * 0.6 + 7.1) * w.x + CFMacro(q.xz * 0.6 + 41.3) * w.y + CFMacro(q.xy * 0.6 + 19.9) * w.z;
                    albedo *= (1.0 + (m - 0.5) * 0.45 * _Patches) * lerp(half3(1, 1, 1), lerp(half3(1.04, 1.0, 0.94), half3(0.95, 0.98, 1.03), c), _Patches);
                    smoothness = saturate(smoothness + (0.5 - m) * 0.1 * _Patches);
                }

                return CFShade(i, albedo * _Tint.rgb, _Metallic, smoothness, 1);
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
