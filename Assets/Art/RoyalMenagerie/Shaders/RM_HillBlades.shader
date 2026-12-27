// The tigers' hill's grass blades (R1121, 2026-12-21; the user: "뭔가 텍스쳐 같은 느낌이 강해 이걸 표현할 기술 자체적으로
// 만들 수 있어" -> "시험 한 조각 만들기" -> "언덕 전체로 넓히기"). Drawn GPU-instanced by RoyalMenagerieDressing.HillBlades: one 1 m patch mesh of
// blades, many times. A vertex holds its blade's root in the patch (position), where it is along and across the blade
// (uv0), the blade's facing, height, width and lean (uv1) and a seed (uv2). The vertex stage stands the blade on the
// hill's ground (the height in the global hill mask, which also says where grass may grow: not on the meat lines'
// grooves), bends it with the lean, a wind that rolls over the hill in long waves with a little flutter, and the pushers
// (the tigers and the pawns, set by HillBlades every frame) that lay it down; the blade's length is kept as it bends.
// The colour comes from the hill's own lawn texture under the root (so the blades carry the lawn's light and dark
// patches), dark at the root, lighter and yellower toward the tip, a few blades dry; lit by the sun (wrapped, its
// shadows), glowing a little when back-lit, and the sky's light; with fog. Both faces; no shadow of its own.
Shader "ChessFight/RoyalMenagerie/HillBlades"
{
    Properties
    {
        _LawnMap ("Lawn (the hill's albedo)", 2D) = "white" {}
        _LawnTile ("Lawn: metres a tile", Float) = 16
        _RootDark ("Root darkening", Range(0, 1)) = 0.15
        _TipTint ("Tip tint", Color) = (1.26, 1.26, 0.86, 1)
        _DryTint ("Dry blade tint", Color) = (1.35, 1.18, 0.55, 1)
        _DryShare ("Dry blades", Range(0, 0.4)) = 0.08
        _Height ("Height (m)", Float) = 0.17
        _Wrap ("Light wrap", Range(0, 1)) = 0.5
        _Translucency ("Back-lit glow", Range(0, 2)) = 0.7
        _TransColor ("Glow colour", Color) = (0.8, 1.0, 0.35, 1)
        _WindStrength ("Wind", Range(0, 1)) = 0.28
        _WindSpeed ("Wind speed", Float) = 1.5
        _WindScale ("Wave (1 / m)", Float) = 0.24
        _Flutter ("Flutter", Range(0, 0.4)) = 0.1
        _GroundBlend ("Normal toward the ground", Range(0, 1)) = 0.78
        _FadeStart ("Shrink from (m)", Float) = 28
        _FadeEnd ("Gone at (m)", Float) = 34
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _LawnMap_ST;
            float _LawnTile;
            half _RootDark;
            half4 _TipTint;
            half4 _DryTint;
            half _DryShare;
            float _Height;
            half _Wrap;
            half _Translucency;
            half4 _TransColor;
            float _WindStrength;
            float _WindSpeed;
            float _WindScale;
            float _Flutter;
            half _GroundBlend;
            float _FadeStart;
            float _FadeEnd;
        CBUFFER_END

        TEXTURE2D(_LawnMap); SAMPLER(sampler_LawnMap);
        // set by HillBlades for every camera: where grass grows (r) and the ground's height (g) over the hill, in the
        // section's frame; the frame's place; the wind; the pushers (x, z, radius, strength - world)
        TEXTURE2D(_RMHillMask); SAMPLER(sampler_RMHillMask);
        float4 _RMHillMaskRect;     // x0, z0, 1 / width, 1 / depth
        float4 _RMHillOrigin;       // the frame's position
        float4 _RMWindDir;          // xz in xy
        float4 _RMPushers[32];
        float _RMPusherCount;
        float4 _RMBladeThin;        // every blade kept to x m; the share kept falls to _RMBladeKeep.x at y m, to .y at z m
        float4 _RMBladeKeep;        // x, y: the shares (the middle and far meshes' blades over the near mesh's)

        struct Attributes
        {
            float3 positionOS : POSITION;   // the blade's root in its patch (y 0)
            float2 uv0 : TEXCOORD0;         // across -1 .. 1, along 0 (root) .. 1 (tip)
            float4 uv1 : TEXCOORD1;         // facing (radians), height factor, width (m), lean
            float2 uv2 : TEXCOORD2;         // seed 0 .. 1, rank 0 .. 1 (the first ranks are the far meshes' blades)
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float4 data : TEXCOORD2;        // along, seed, the lawn's uv
            half fog : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float RMHash12(float2 p)
        {
            float3 p3 = frac(float3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float RMNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(RMHash12(i), RMHash12(i + float2(1, 0)), u.x),
                        lerp(RMHash12(i + float2(0, 1)), RMHash12(i + float2(1, 1)), u.x), u.y);
        }

        Varyings RMBladeVertex(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);

            float3 root = TransformObjectToWorld(v.positionOS);
            float2 local = root.xz - _RMHillOrigin.xz;
            float2 maskUv = (local - _RMHillMaskRect.xy) * _RMHillMaskRect.zw;
            float4 mask = SAMPLE_TEXTURE2D_LOD(_RMHillMask, sampler_RMHillMask, maskUv, 0);
            root.y = _RMHillOrigin.y + mask.g - 0.02;

            float t = v.uv0.y;
            float seed = v.uv2.x;
            float camDist = distance(root, _WorldSpaceCameraPos);
            float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, camDist);
            // taller and shorter stands of grass (a few metres across), and none where the mask says so
            float stand = RMNoise(root.xz * 0.33) * 0.7 + RMNoise(root.xz * 1.7) * 0.3;
            float h = _Height * v.uv1.y * lerp(0.65, 1.3, stand) * mask.r * fade;
            // thinner with the distance, smoothly: a blade shrinks away as the share kept falls past its rank; the kept ones
            // widen to cover (no blade pops where a cell changes to a smaller mesh: those blades are gone before it)
            float share = camDist < _RMBladeThin.y ? lerp(1.0, _RMBladeKeep.x, saturate((camDist - _RMBladeThin.x) / max(_RMBladeThin.y - _RMBladeThin.x, 1e-3)))
                        : lerp(_RMBladeKeep.x, _RMBladeKeep.y, saturate((camDist - _RMBladeThin.y) / max(_RMBladeThin.z - _RMBladeThin.y, 1e-3)));
            // over a wide band, so a blade shrinks over about a metre of the camera's way, not at once
            h *= 1.0 - smoothstep(share - 0.15, share, v.uv2.y);
            float widen = pow(max(share, 0.1), -0.5);

            float ang = v.uv1.x;
            float2 face = float2(cos(ang), sin(ang));
            float2 side = float2(-face.y, face.x);

            // where the tip goes, in blade heights: the blade's own lean, the wind's long waves and a flutter
            float time = _Time.y;
            float2 wdir = _RMWindDir.xy;
            float wave = sin(dot(root.xz, wdir) * _WindScale - time * _WindSpeed) * 0.5 + 0.5;
            float wave2 = sin(dot(root.xz, float2(-wdir.y, wdir.x)) * _WindScale * 0.41 + time * _WindSpeed * 0.29) * 0.5 + 0.5;
            float gust = wave * wave * (0.55 + 0.45 * wave2);
            float2 lean = face * v.uv1.w + wdir * (_WindStrength * (0.25 + gust));
            lean += side * (_Flutter * sin(time * 6.1 + seed * 41.0 + root.x * 1.3 + root.z * 0.7) * (0.35 + gust));
            // laid down by whoever stands in it, away from them
            int count = (int)_RMPusherCount;
            for (int k = 0; k < 32; k++)
            {
                if (k >= count) break;
                float4 p = _RMPushers[k];
                float2 d = root.xz - p.xy;
                float dist = length(d);
                float weight = saturate(1.0 - dist / p.z) * p.w;
                lean += (dist > 1e-3 ? d / dist : face) * weight * 1.6;
            }
            // by the hill's edges (the mask fading) the blades stand nearly straight: nothing leans out over the floor or a wall
            lean *= lerp(0.25, 1.0, smoothstep(0.2, 1.0, mask.r));
            float l = length(lean);
            if (l > 1.15) lean *= 1.15 / l;
            float bend = min(dot(lean, lean), 1.25);

            // a quadratic bend, the height cut as it leans so the blade keeps about its length
            float y = h * t * sqrt(saturate(1.0 - 0.72 * bend * t * t));
            float2 out2 = lean * h * t * t;
            float w = v.uv1.z * widen * pow(saturate(1.0 - t), 0.6) * (0.35 + 0.65 * saturate(h / max(_Height * 0.4, 1e-3)));
            float3 sideWS = float3(side.x, 0, side.y);
            float3 pos = root + float3(out2.x, y, out2.y) + sideWS * (v.uv0.x * w * 0.5);

            // the blade's normal (its curve's tangent across its side), turned to the camera, then half toward the ground's
            float dy = h * sqrt(saturate(1.0 - 0.72 * bend * t * t)) + 1e-4;
            float3 along = normalize(float3(lean.x * h * 2.0 * t, dy, lean.y * h * 2.0 * t));
            float3 n = normalize(cross(sideWS, along));
            float3 toCam = _WorldSpaceCameraPos - pos;
            if (dot(n, toCam) < 0) n = -n;
            n = normalize(n + sideWS * (v.uv0.x * 0.35));
            n = normalize(lerp(n, float3(0, 1, 0), _GroundBlend));

            o.positionWS = pos;
            o.positionCS = TransformWorldToHClip(pos);
            o.normalWS = n;
            o.data = float4(t, seed, local / _LawnTile);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RMBladeVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES          // the cage's shadow (RoyalMenagerieLighting)
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = i.data.x;
                float seed = i.data.y;
                // a mip softer than the ground: the painted flowers do not dot the blades, nothing sparkles far off
                half3 lawn = SAMPLE_TEXTURE2D_BIAS(_LawnMap, sampler_LawnMap, i.data.zw, 1.5).rgb;
                half dry = step(1.0 - _DryShare, frac(seed * 7.13));
                half3 tip = lerp(lawn * _TipTint.rgb, lawn * _DryTint.rgb, dry);
                half3 albedo = lerp(lawn * (1.0 - _RootDark), tip, smoothstep(0.0, 0.95, t));
                albedo *= lerp(0.86, 1.12, frac(seed * 13.7));
                half ao = lerp(0.6, 1.0, saturate(t * 1.3));

                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1));
                half3 radiance = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation);
                half nl = dot(n, sun.direction);
                half wrapped = saturate((nl + _Wrap) / (1.0 + _Wrap));
                half back = pow(saturate(dot(-v, sun.direction)), 4.0) * t * _Translucency;
                half3 colour = albedo * radiance * wrapped * lerp(0.8, 1.0, ao);
                colour += radiance * back * _TransColor.rgb * albedo * 1.6;
                half3 hv = SafeNormalize(sun.direction + v);
                colour += radiance * pow(saturate(dot(n, hv)), 40.0) * 0.05 * t;
                colour += albedo * SampleSH(half3(0, 1, 0)) * ao;
                colour = MixFog(colour, i.fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RMBladeVertex
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            half fragDepth(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RMBladeVertex
            #pragma fragment fragNormals
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            void fragNormals(Varyings i, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                outNormalWS = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(n), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
