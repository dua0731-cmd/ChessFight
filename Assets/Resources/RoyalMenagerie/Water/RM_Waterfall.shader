// R1121 12-21 · the royal menagerie's waterfall: the crocodiles' pond pouring over its lip into the pool below
// (RoyalMenagerieWater.cs). A free overfall: the water leaves the brink level at the brink's speed and falls freely, so
// every column of the sheet is the parabola RM_SheetAt (in toward the cage's middle at v0, down g t^2 / 2), 8 m in 1.3 s,
// striking the pool at 12.9 m/s. The mesh is a grid in (bearing, time since the brink); the vertex shader puts each
// vertex on its parabola now, so everything drawn on it in (where along the brink, when this water left it) rides with the
// water and stretches as it speeds up - the streaks grow long, the flutter grows as it falls.
//  - The upper sheet is clear and smooth, as thick as continuity makes it (h = q / |v|: 0.22 m at the brink, 4 cm at
//    the pool): the wall behind it seen through it - Beer-Lambert along the view through that thickness, the pool's own
//    absorption and scattering - and what its face reflects: the sky above the horizon, the sunlit pool below it (the
//    reflection probe's ground has no part in this place: it made the lip a dark navy band until 12-21 night), glints in
//    long streaks.
//  - It whitens as it falls (air drawn into it) and tears into strands in its lower part; its ends are ragged. How white
//    goes by how far it has fallen: a plunging nappe's core holds for some metres (its break-up length ~6 q^0.32 = 5 m for
//    this one, Horeni) but its skin goes white well before - glassy for the first half metre, white streaks from there,
//    white through by about 3 m (12-21 night; white only from 1 - 5 m before: the top third a dark blind). White water is
//    a cloud of bubbles: lit from every side - the sky's light all round and the sun's through the whole of it, not only
//    on the side it falls on - brightest with the sun behind it; its folds hold a little shade.
//  - Drawn with the opaque things (alpha-tested), so the pool below reflects and refracts it; it casts its shadow.
Shader "ChessFight/Royal Menagerie Waterfall"
{
    Properties
    {
        _Glass ("The clear sheet", Color) = (0.1, 0.19, 0.17, 1)
        _FoamColor ("White water", Color) = (0.93, 0.96, 0.97, 1)
        _Tear ("How much of the lower sheet tears into strands", Range(0, 0.8)) = 0.05
        _Behind ("The wall behind the sheet (albedo)", Color) = (0.78, 0.72, 0.66, 1)
        _PoolSeen ("The pool below, as the sheet reflects it (lit by 1)", Color) = (0.09, 0.4, 0.38, 1)
        _ScatterColor ("Light scattered by the water", Color) = (0.045, 0.12, 0.11, 1)
        _Deep ("Absorption a metre (r, g, b), scattering a metre (w)", Vector) = (0.46, 0.105, 0.16, 0.12)
        _Flutter ("Flutter (m)", Range(0, 0.6)) = 0.24
        [HideInInspector] _Fall ("brink radius, its height, speed in, speed down", Vector) = (36, 7.5, 2.5, 0.2)
        [HideInInspector] _Fall2 ("bearings b0, b1, the time to the pool, discharge", Vector) = (-4, 20, 1.29, 0.6)
        [HideInInspector] _WaterTime ("The water's time (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "RM_WaterCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Glass, _FoamColor, _Behind, _PoolSeen, _ScatterColor;
            float4 _Fall, _Fall2, _Deep;
            float _Tear, _Flutter, _WaterTime;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };

        struct Sheet
        {
            float3 positionOS, normalOS, acrossOS;
            float s, t0, g;
        };

        // where a vertex of the sheet is now: uv = (bearing, seconds since it left the brink)
        Sheet SheetVertex(float2 uv)
        {
            Sheet o;
            float b = uv.x, tau = uv.y;
            float3 p = RM_SheetAt(_Fall, b, tau);
            float3 vel = RM_SheetVelocity(_Fall, b, tau);
            float2 ob = RM_Out(b);
            float3 across = float3(ob.y, 0, -ob.x);
            float3 n = normalize(cross(across, normalize(vel)));    // the side facing the cage's middle
            o.s = radians(b) * _Fall.x;                              // metres along the brink
            o.t0 = _WaterTime - tau;                                 // when this water left it
            o.g = saturate(tau / _Fall2.z);                          // how far down (0 the brink, 1 the pool)
            // the sheet flutters more the further it has fallen (slow, wide sways and quicker small ones)
            float big = RM_Noise3(float3(o.s / 1.4, o.t0 * 0.9, 0.5)) - 0.5;
            float mid = RM_Noise3(float3(o.s / 0.5, o.t0 * 2.1, 7.1)) - 0.5;
            p += n * (_Flutter * (0.08 + o.g * o.g) * 2 * big + 0.05 * (0.2 + o.g) * 2 * mid);
            o.positionOS = p;
            o.normalOS = n;
            o.acrossOS = across;
            return o;
        }

        // > 0 where there is water: the lower sheet torn into strands, ragged at its two ends
        float SheetMask(float s, float t0, float g, float b)
        {
            float strand = RM_Noise3(float3(s / 0.16, t0 * 2.6, 3.3)) * 0.65 + RM_Noise3(float3(s / 0.05, t0 * 5.0, 9.9)) * 0.35;
            float m = strand - _Tear * smoothstep(0.35, 1.0, g);
            float edge = min(b - _Fall2.x, _Fall2.y - b) * 0.0174533 * _Fall.x;      // metres from the nearer end
            // the ends fray more the further down, into strands peeling off (12-22: from the side a clean cut edge)
            return min(m, edge / (0.05 + 1.1 * g) - RM_Noise3(float3(s / 0.3, t0 * 2.0, 1.7)) * 0.5 - RM_Noise3(float3(s / 0.08, t0 * 4.5, 6.3)) * 0.35 * g);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 acrossWS : TEXCOORD2;
                float4 sheet : TEXCOORD3;      // s, t0, g, bearing
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes a)
            {
                Sheet sh = SheetVertex(a.uv);
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(sh.positionOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = TransformObjectToWorldNormal(sh.normalOS);
                o.acrossWS = TransformObjectToWorldDir(sh.acrossOS);
                o.sheet = float4(sh.s, sh.t0, sh.g, a.uv.x);
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float s = i.sheet.x, t0 = i.sheet.y, g = i.sheet.z;
                float m = SheetMask(s, t0, g, i.sheet.w);
                clip(m);
                float3 n = normalize(IS_FRONT_VFACE(face, true, false) ? i.normalWS : -i.normalWS);
                float3 across = normalize(i.acrossWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                // ridges running down the sheet (functions of where along the brink and when: they ride with the water)
                float r1 = RM_Noise3(float3(s / 0.09, t0 * 1.5, 2.2)) - 0.5;
                float r2 = RM_Noise3(float3(s / 0.03, t0 * 3.0, 5.5)) - 0.5;
                // and rolls riding down it (a wave on the sheet every eighth of a second or so of water, 0.9 m wide), the
                // face tilted along the fall
                float roll = RM_Noise3(float3(s / 0.9, t0 * 4.5, 2.9)) - 0.5;
                float3 along = normalize(cross(across, n));
                float3 nn = normalize(n + across * (r1 * 0.9 + r2 * 0.5) * (0.6 + g) + along * roll * 0.7 * (0.3 + g));
                // the air in it: from the brink's clear glass to white water by the metres fallen, in streaks (wide ones and
                // fine ones riding with the water), white at every torn edge
                float tau = g * _Fall2.z;
                float fallen = _Fall.w * tau + 0.5 * RM_G * tau * tau;
                float streak = RM_Noise3(float3(s / 0.28, t0 * 1.6, 4.4)) - 0.5;
                float fine = RM_Noise3(float3(s / 0.07, t0 * 3.4, 6.1)) - 0.5;
                // and clumps: lumps of aerated water riding down with it (0.35 m wide, 0.4 s of water - a third of a metre
                // long near the brink, drawn out to 3 m as it speeds up: fibres, not blots), white between glassier gaps
                // (12-22: an even curtain; then 0.55 m by a seventh of a second read as smudges at the foot)
                float clump = RM_Noise3(float3(s / 0.35, t0 * 2.5, 8.8)) - 0.5;
                float aer = saturate(smoothstep(0.3, 3.0, fallen) * 1.3 + (streak * 1.2 + fine * 0.5) * smoothstep(0.1, 1.1, fallen)
                                     + clump * 1.1 * smoothstep(0.15, 1.2, fallen) - 0.05);
                aer = max(aer, smoothstep(0.3, 0.0, m) * 0.95);        // a torn edge breaks white

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 ambient = SampleSH(nn);
                half3 allRound = (SampleSH(float3(0, 1, 0)) + ambient) * 0.5;
                float NdotV = saturate(abs(dot(nn, V)));
                half F = 0.02 + 0.98 * pow(1 - NdotV, 5);
                half3 env = GlossyEnvironmentReflection(reflect(-V, nn), i.positionWS, 0.08, 1);
                half lit = lerp(0.35, 1.0, sun.shadowAttenuation);
                // the clear sheet: the wall behind through it (Beer-Lambert along the view through the sheet's thickness by
                // continuity), the light the water in it scatters, and its face's reflection - the sky above the horizon,
                // the sunlit pool below
                float vdown = _Fall.w + RM_G * tau;
                float thick = _Fall2.w / max(sqrt(_Fall.z * _Fall.z + vdown * vdown), 0.5);
                float path = thick / max(NdotV, 0.25);
                half3 Tv = exp(-(_Deep.xyz + _Deep.w) * path);
                // the wall behind, lit as it is: its own face's sky light and the sun on its face through the sheet (the
                // sheet's shadow there standing for the wall's), the sheet's ripples bending it into brighter and darker bands
                float2 ob = RM_Out(i.sheet.w);
                float3 wallN = normalize(TransformObjectToWorldDir(float3(-ob.x, 0, -ob.y)));
                half3 Tsun = exp(-(_Deep.xyz + _Deep.w) * thick / max(abs(dot(nn, sun.direction)), 0.25));
                half3 behind = _Behind.rgb * (SampleSH(wallN) + sun.color * saturate(dot(wallN, sun.direction)) * sun.shadowAttenuation * Tsun)
                             * (0.78 + 0.44 * saturate(0.5 + r1 * 1.4 + r2 * 0.7));
                half3 inScatter = _ScatterColor.rgb * (ambient + sun.color * 0.6 * lit) * (1 - Tv) * 3.0;
                float3 R = reflect(-V, nn);
                half3 refl = lerp(_PoolSeen.rgb * (ambient + sun.color * 0.7 * lit), env, smoothstep(-0.05, 0.12, R.y));
                half3 glass = (behind * Tv + inScatter) * (1 - F) + refl * F;
                float3 H = normalize(sun.direction + V);
                glass += sun.color * pow(saturate(dot(nn, H)), 220.0) * 6.0 * sun.shadowAttenuation;
                // white water scatters: the sky's light from all round; the sun's through the whole cloud of bubbles (a part
                // whatever side it falls on, more on the lit side), brighter with the sun behind it (through the spray to
                // the eye); its folds turned from the light a little darker
                half wrap = saturate((dot(nn, sun.direction) + 0.6) / 1.6);
                half through = pow(saturate(dot(-V, sun.direction)), 3) * 0.8;
                half3 white = _FoamColor.rgb * (allRound * 1.15 + sun.color * (0.46 + 0.5 * wrap + through) * lit);
                white *= 0.86 + 0.14 * saturate(0.5 + r1 * 0.9 + r2 * 0.5);
                white *= 0.84 + 0.24 * saturate(0.5 + clump * 1.3 + roll * 0.5);     // its clumps and rolls (12-22: streaks only)
                // glints: the wet faces of its bubbles and drops (2.5 cm, gone in a twelfth of a second of water) that turn
                // the sun to the eye - only the few facing it, through a broad lobe since a cloud of facets faces every way
                // (12-22: a dull grey-white curtain in full sun)
                float spk = RM_Noise3(float3(s / 0.025, t0 * 12.0, 4.2));
                white += sun.color * smoothstep(0.7, 0.9, spk) * pow(saturate(dot(nn, H)), 24.0) * 2.5 * lit * aer;
                white *= 1 - 0.16 * smoothstep(0.4, 0.05, m) * smoothstep(0.3, 0.9, g);      // thin between the strands: greyer
                half3 col = lerp(glass, white, aer);
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            struct Varyings { float4 positionCS : SV_POSITION; float4 sheet : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Sheet sh = SheetVertex(a.uv);
                Varyings o;
                float3 ws = TransformObjectToWorld(sh.positionOS);
                float3 nws = TransformObjectToWorldNormal(sh.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - ws);
            #else
                float3 L = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, L));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.sheet = float4(sh.s, sh.t0, sh.g, a.uv.x);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SheetMask(i.sheet.x, i.sheet.y, i.sheet.z, i.sheet.w));
                // the sheet lets the sun through: its clear top most of it, white water about a third (scattered on through
                // the bubbles) - a dither in the shadow map's texels that the soft shadow's filter averages into a partial
                // shadow (until 12-21 night the sheet cast a full one: a dark band over the plunge's white water)
                float tau = i.sheet.z * _Fall2.z;
                float fallen = _Fall.w * tau + 0.5 * RM_G * tau * tau;
                float through = lerp(0.8, 0.35, smoothstep(0.3, 3.0, fallen));
                clip(frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - through);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float4 sheet : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Sheet sh = SheetVertex(a.uv);
                Varyings o;
                o.positionCS = TransformObjectToHClip(sh.positionOS);
                o.sheet = float4(sh.s, sh.t0, sh.g, a.uv.x);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(SheetMask(i.sheet.x, i.sheet.y, i.sheet.z, i.sheet.w));
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // (the PC renderer's ambient occlusion and decals take the camera's depth from this prepass)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float4 sheet : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes a)
            {
                Sheet sh = SheetVertex(a.uv);
                Varyings o;
                o.positionCS = TransformObjectToHClip(sh.positionOS);
                o.sheet = float4(sh.s, sh.t0, sh.g, a.uv.x);
                o.normalWS = TransformObjectToWorldNormal(sh.normalOS);
                return o;
            }

            void frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                clip(SheetMask(i.sheet.x, i.sheet.y, i.sheet.z, i.sheet.w));
                float3 n = normalize(IS_FRONT_VFACE(face, true, false) ? i.normalWS : -i.normalWS);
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
    Fallback Off
}
