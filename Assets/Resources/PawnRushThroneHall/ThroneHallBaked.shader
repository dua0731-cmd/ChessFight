// The throne hall's surfaces (ThroneHallSection, JY 2026-12-06: "유니티 인게임 상에서도 훨씬 퀄리티 좋도록"): the hall's
// soft light is baked into its vertices in Blender (C:\cf-art\blender\hall\th_bake.py), one channel per light group
// with a white light, and added up here in each group's colour, so the hall keeps its bounce light, its contact
// shade and its light pools at no cost per frame and its mood (sunset, night) is a handful of colours:
//   COLOR.rgb      the surface's own colour (the stone blocks' tones, the three creams, paint), sRGB
//   COLOR.a        ambient occlusion (3 m), for the scene's ambient light and for reflections
//   UV1.xy, UV2.x  the sun's bounce (rgb), per unit of the sun's strength
//   UV2.y          the great window's glow          UV3.x  the skylight
//   UV3.y          the sky through the side windows  UV4.x  the lamps at the columns' feet
//   UV4.y          how much of the sun reaches the vertex (not read: the window's mask below says it)
// The channels' colours are globals (ThroneHallLighting sets them: one throne hall a round), so a mood is set in one
// place and no material is touched. The sun itself stays the scene's real-time light, and what it gets through the
// great window is worked out here: every lit point is traced back along the light onto the window's plane and read
// from the window's mask (ThroneHallWindowMask.png: the wall, its trim and its tracery seen along the window's
// normal), blurred by the distance as the sun's disc blurs a shadow. So the tracery's pattern on carpet, floor and
// columns is crisp at the window and soft down the nave (JY 12-06, the gobo pictures: soft-edged patterned light),
// it does not swim with the shadow map's texels and it reaches past the shadows' distance; the shadow map keeps what
// stands in the hall (the wall's body, columns, statues, the throne, pawns). The reflections are the hall's box probe. Surface detail: one of the game's surface sets (Resources/Gfx/Sets, the
// stone and brass JY rolled back for the rest of the game and allowed on this map, 12-06 04:00) on the object's own
// planes. Passes and keywords as the game's own lit shaders (CFLit.hlsl), plus the probe's box projection.
Shader "ChessFight/Throne Hall Baked"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _VertexTint ("Share of the vertex colour (0: the texture alone)", Range(0, 1)) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Tone ("Broad tone patches", Range(0, 1)) = 0.1
        [NoScaleOffset] _MainTex ("Albedo (maps)", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Metallic R, smoothness A (maps)", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal (maps)", 2D) = "bump" {}
        [NoScaleOffset] _OcclusionMap ("Occlusion G (maps)", 2D) = "white" {}
        [NoScaleOffset] _DetailMask ("Surface set mask (R rough, G cavity, B height, A colour)", 2D) = "gray" {}
        [NoScaleOffset] _DetailNormal ("Surface set normal (plain RGB)", 2D) = "bump" {}
        _DetailTile ("Surface set: metres an image covers", Float) = 2.4
        _DetailRough ("Surface set: its mean roughness", Float) = 0.8
        _Detail ("Surface set strength", Range(0, 2)) = 1
        _ReflRef ("Baked light at which reflections are whole", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        // One material block for every pass (the SRP batcher wants the same in each).
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _VertexTint, _Metallic, _Smoothness, _Tone;
            float _DetailTile;
            half _DetailRough, _Detail;
            half _ReflRef;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            // the game's skills light the pieces alone by rendering layers and shape a stage spot with a cookie
            // (PipelineSettings.LightPiecesOnly, PawnRushSkillFx.Stage): as GfxLit.shader
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _TH_MAPS
            #pragma multi_compile_local_fragment _ _TH_DETAIL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_MaskTex);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_DetailMask);
            SAMPLER(sampler_DetailMask);
            TEXTURE2D(_DetailNormal);
            // The hall's light, set by ThroneHallLighting (linear): each baked channel's colour x strength, the
            // surfaces' share of the scene's ambient light, and how much of the hall's own sun is in (0 .. 1; 0 while
            // the camera is elsewhere and outside Play): its bounce and its baked share only count under that sun.
            half3 _ThroneHallBounce, _ThroneHallGlow, _ThroneHallTop, _ThroneHallSky, _ThroneHallLamp, _ThroneHallMin;
            half _ThroneHallAmbient, _ThroneHallSun;
            // The great window (ThroneHallLighting, world space): the middle of its sill, its right, its up, its
            // normal into the hall; the mask's rectangle on its plane (x0, y0, 1 / width, 1 / height: metres about
            // the sill's middle); the mask's texels a metre, the penumbra's half width at the window and its growth
            // a metre of light path, 1 when the mask is there; the platform (the height over the sill, at the
            // window's plane, of the light that just clears its edge, and its top over the sill); the throne's back
            // (half its width, its shadow's top over the sill at the window's plane, how far its front stands
            // before the window); the hall's inside seen from the window (how far to the door wall, half its
            // width, its height over the sill).
            TEXTURE2D(_ThroneHallMask);
            SAMPLER(sampler_trilinear_clamp);
            float4 _ThroneHallWinCentre, _ThroneHallWinRight, _ThroneHallWinUp, _ThroneHallWinNormal;
            float4 _ThroneHallMaskRect, _ThroneHallMaskInfo, _ThroneHallPlatform, _ThroneHallThrone, _ThroneHallInside;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 bake1 : TEXCOORD1;
                float2 bake2 : TEXCOORD2;
                float2 bake3 : TEXCOORD3;
                float2 bake4 : TEXCOORD4;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 tone : TEXCOORD4;      // the vertex colour: the surface's own (sRGB) and occlusion
                half3 baked : TEXCOORD5;     // the baked light added up
                half fog : TEXCOORD6;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.uv = v.uv;
                o.tone = v.color;
                half3 bounce = half3(v.bake1.x, v.bake1.y, v.bake2.x);
                o.baked = bounce * _ThroneHallBounce * _ThroneHallSun + v.bake2.y * _ThroneHallGlow + v.bake3.x * _ThroneHallTop
                        + v.bake3.y * _ThroneHallSky + v.bake4.x * _ThroneHallLamp;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Smooth value noise, two octaves, 0 .. 1 (the broad patches, as CFSurface.hlsl's).
            float THHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float THNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(THHash(i), THHash(i + float2(1, 0)), f.x), lerp(THHash(i + float2(0, 1)), THHash(i + 1.0), f.x), f.y);
            }

            float THMacro(float2 p)
            {
                return THNoise(p) * 0.6 + THNoise(p * 2.7 + 17.3) * 0.4;
            }

            // How much of the sun reaches a point through the great window, 0 .. 1. travel: the way the light goes.
            // The mask's red is every stone of the window, its green the wall's body alone: the body still casts in
            // the shadow map, so its edge's penumbra is kept inside the opening (it ends where the map's hard edge
            // is), while the tracery's bars, which the map no longer holds, blur to both sides.
            half WindowSun(float3 rel, float ahead, float3 travel)
            {
                float facing = dot(travel, _ThroneHallWinNormal.xyz);
                if (facing <= 1e-3) return 0.0;
                float k = ahead / facing;
                float3 q = rel - travel * k;
                float2 at = float2(dot(q, _ThroneHallWinRight.xyz), dot(q, _ThroneHallWinUp.xyz));
                float soft = _ThroneHallMaskInfo.y + k * _ThroneHallMaskInfo.z;
                if (_ThroneHallMaskInfo.w < 0.5)
                {
                    // no mask: whatever comes from the window's side, less what the platform and the throne stop
                    half open = 1.0;
                    if (dot(rel, _ThroneHallWinUp.xyz) < _ThroneHallPlatform.y)
                        open *= smoothstep(_ThroneHallPlatform.x - soft, _ThroneHallPlatform.x + soft, at.y);
                    return open;
                }
                float2 uv = (at - _ThroneHallMaskRect.xy) * _ThroneHallMaskRect.zw;
                float lod = log2(max(soft * _ThroneHallMaskInfo.x, 1.0));
                float2 e = soft * 0.5 * _ThroneHallMaskRect.zw;
                half2 m = SAMPLE_TEXTURE2D_LOD(_ThroneHallMask, sampler_trilinear_clamp, uv + e * float2(0.92, 0.38), lod).rg
                        + SAMPLE_TEXTURE2D_LOD(_ThroneHallMask, sampler_trilinear_clamp, uv + e * float2(-0.38, 0.92), lod).rg
                        + SAMPLE_TEXTURE2D_LOD(_ThroneHallMask, sampler_trilinear_clamp, uv + e * float2(-0.92, -0.38), lod).rg
                        + SAMPLE_TEXTURE2D_LOD(_ThroneHallMask, sampler_trilinear_clamp, uv + e * float2(0.38, -0.92), lod).rg;
                m *= 0.25;
                half lit = saturate(2.0 * m.g - 1.0) * m.r / max(m.g, 1e-3);
                // below the platform's top, only what passed over its edge
                if (dot(rel, _ThroneHallWinUp.xyz) < _ThroneHallPlatform.y)
                    lit *= smoothstep(_ThroneHallPlatform.x - soft, _ThroneHallPlatform.x + soft, at.y);
                // the throne's back, for what is past it (the shadow map has it too, as far as it reaches)
                float past = k - _ThroneHallThrone.z / facing;
                if (past > 0.0)
                {
                    float st = _ThroneHallMaskInfo.y + past * _ThroneHallMaskInfo.z;
                    lit *= 1.0 - (1.0 - smoothstep(_ThroneHallThrone.x - st, _ThroneHallThrone.x + st, abs(at.x)))
                               * (1.0 - smoothstep(_ThroneHallThrone.y - st, _ThroneHallThrone.y + st, at.y));
                }
                return lit;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 normalWS = normalize(i.normalWS);
                half3 albedo = lerp(half3(1, 1, 1), SRGBToLinear(i.tone.rgb), _VertexTint) * _BaseColor.rgb;
                half metallic = _Metallic, smoothness = _Smoothness, hollow = 1.0;
            #if defined(_TH_MAPS)
                albedo *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                half4 maps = SAMPLE_TEXTURE2D(_MaskTex, sampler_MainTex, i.uv);
                metallic *= maps.r;
                smoothness *= maps.a;
                hollow = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_MainTex, i.uv).g;
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_MainTex, i.uv));
                half3 tangent = normalize(i.tangentWS.xyz);
                half3 bitangent = i.tangentWS.w * cross(normalWS, tangent);
                normalWS = normalize(nt.x * tangent + nt.y * bitangent + nt.z * normalWS);
            #endif

                // The object's own planes, rotation and scale taken out (a metre stays a metre): the hall's walls
                // are square to them wherever the course turns the hall.
                float4x4 m = GetObjectToWorldMatrix();
                float3 c0 = m._m00_m10_m20, c1 = m._m01_m11_m21, c2 = m._m02_m12_m22;
                c0 *= rsqrt(max(dot(c0, c0), 1e-10));
                c1 *= rsqrt(max(dot(c1, c1), 1e-10));
                c2 *= rsqrt(max(dot(c2, c2), 1e-10));
                float3 rel = i.positionWS - m._m03_m13_m23;
                float3 p = float3(dot(rel, c0), dot(rel, c1), dot(rel, c2));
                half3 n = half3(dot(normalWS, c0), dot(normalWS, c1), dot(normalWS, c2));
                half3 w = abs(n);
                w = w * w;
                w = w * w;
                w /= max(w.x + w.y + w.z, 1e-4);
            #if defined(_TH_DETAIL)
                // The surface set (CFSurface.hlsl's rule on one set's own two textures): the normal bent by its
                // relief, the colour varied and darkened in its hollows, the smoothness varied about the material's.
                float3 q = p / _DetailTile;
                half4 mx = SAMPLE_TEXTURE2D(_DetailMask, sampler_DetailMask, q.zy);
                half4 my = SAMPLE_TEXTURE2D(_DetailMask, sampler_DetailMask, q.xz);
                half4 mz = SAMPLE_TEXTURE2D(_DetailMask, sampler_DetailMask, q.xy);
                half3 tx = SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMask, q.zy).xyz * 2.0 - 1.0;
                half3 ty = SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMask, q.xz).xyz * 2.0 - 1.0;
                half3 tz = SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailMask, q.xy).xyz * 2.0 - 1.0;
                half4 mask = mx * w.x + my * w.y + mz * w.z;
                tx.xy *= _Detail;
                ty.xy *= _Detail;
                tz.xy *= _Detail;
                half3 bent = half3(n.x * abs(tx.z), n.y + tx.y, n.z + tx.x) * w.x
                           + half3(n.x + ty.x, n.y * abs(ty.z), n.z + ty.y) * w.y
                           + half3(n.x + tz.x, n.y + tz.y, n.z * abs(tz.z)) * w.z;
                bent = normalize(bent);
                normalWS = normalize(c0 * bent.x + c1 * bent.y + c2 * bent.z);
                half cavity = lerp(1.0, mask.g, 0.55 * saturate(_Detail));
                hollow *= cavity;
                albedo *= (1.0 + (mask.a - 0.5) * 0.5 * _Detail) * cavity;
                smoothness = saturate(smoothness + (_DetailRough - mask.r) * 0.8 * _Detail);
            #endif
                // Broad patches over ten-odd metres: a big wall is not one flat colour from the door.
                float3 b = p / 13.0;
                half patch = THMacro(b.zy) * w.x + THMacro(b.xz + 31.7) * w.y + THMacro(b.xy + 63.1) * w.z;
                albedo *= 1.0 + (patch - 0.5) * 0.6 * _Tone;
                smoothness = saturate(smoothness + (0.5 - patch) * 0.3 * _Tone);

                // The baked light as it stands, the scene's ambient light under the baked occlusion; reflections
                // dim in the hollows and where little light was baked (a gold band in a dark corner does not shine
                // as if it stood before the window). URP multiplies both by the one occlusion, so the diffuse part
                // is handed over divided by it.
                half ao = i.tone.a;
                // a floor under it: a joint or a recess the bake left black reads as a hole (Unity pictures 12-06)
                half3 gi = max(i.baked + SampleSH(normalWS) * (_ThroneHallAmbient * ao), _ThroneHallMin) * hollow;
                half level = dot(i.baked, half3(0.2126, 0.7152, 0.0722));
                half spec = max(lerp(1.0, ao, 0.7) * hollow * saturate(level / max(_ReflRef, 1e-3) + 0.1), 0.03);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normalWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog;
                d.bakedGI = gi / spec;
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = metallic;
                s.smoothness = smoothness;
                s.occlusion = spec;
                s.alpha = 1.0;

                half4 c = UniversalFragmentPBR(d, s);

                // The hall's sun comes in by the great window alone: what URP lit by the sun (under the shadow map,
                // which keeps the hall's own things and ends 40 m out) is taken back out where the light did not
                // pass the window, traced along the sun as it stands. Under the hall's own sun everywhere inside;
                // under another (the camera elsewhere: the round's morning sun, or the two mixed at the door) only
                // past the shadow map's reach, where nothing else keeps the sun out of a closed hall; nearer, the
                // map decides (that sun may come in by the door).
                float3 fromWindow = i.positionWS - _ThroneHallWinCentre.xyz;
                float ahead = dot(fromWindow, _ThroneHallWinNormal.xyz);
                bool inside = ahead > 0.0 && ahead < _ThroneHallInside.x && abs(dot(fromWindow, _ThroneHallWinRight.xyz)) < _ThroneHallInside.y
                              && dot(fromWindow, _ThroneHallWinUp.xyz) < _ThroneHallInside.z;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                half faded = GetMainLightShadowFade(i.positionWS);
            #else
                half faded = 1.0;
            #endif
                half take = inside ? max(_ThroneHallSun, faded) : 0.0;
                if (take > 0.001)
                {
                    Light sun = GetMainLight(d.shadowCoord, d.positionWS, d.shadowMask);
                #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()))
                #endif
                    {
                        half through = WindowSun(fromWindow, ahead, -sun.direction);
                        BRDFData brdf;
                        InitializeBRDFData(s, brdf);
                        half3 direct = LightingPhysicallyBased(brdf, sun, normalWS, d.viewDirectionWS);
                        c.rgb = max(c.rgb - direct * ((1.0 - through) * take), 0.0);
                    }
                }

                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1.0);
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
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
