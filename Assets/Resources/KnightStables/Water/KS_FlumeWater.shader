// R1072 12-17 · the water sheet running down the knight stables' loft ramp (KnightStablesFlume.cs). Its shape is the
// shallow water solver's (KS_FlumeSWE.compute): a grid over the deck in the chute's frame (x = s, z = w, y out of the
// deck), each vertex lifted to the boards' top + the solved depth, its normal from the solved surface's slope - the roll
// waves' surging bands, the wakes and bow waves round feet. On that:
//  - ripples carried by the solved flow (a flow map in two phases, a coarse and a fine octave, stretched along the flow);
//  - the boards seen through it (the opaque scene, bent by the surface), darker and richer where wet, with sunlight
//    focused onto them by the moving surface (caustics, carried the same way) and a little colour where it stands thick;
//  - the sky and the reflection probes by Schlick's fresnel, the sun's glint on every ripple (with its shadow);
//  - white water where the solver carries foam, in bubbly clumps, freshest where the sheet is breaking.
// A film thinner than a few tenths of a millimetre is not drawn (dry boards). Needs URP's depth and opaque textures (both
// on in PC_RPAsset, as PR_MoatWater). Writes its own colour; the foam and spray particles draw after it.
Shader "ChessFight/Knight Stables Flume Water"
{
    Properties
    {
        [Normal][NoScaleOffset] _WaveMap ("Ripple normals (periodic)", 2D) = "bump" {}
        [NoScaleOffset] _CausticMap ("Caustics (periodic)", 2D) = "black" {}
        _RippleTile ("Ripple tile (m)", Float) = 0.42
        _RippleStrength ("Ripple strength", Range(0, 2)) = 0.6
        _Tint ("Water colour where thick", Color) = (0.70, 0.86, 0.84, 1)
        _Scatter ("Light scattered in it", Color) = (0.22, 0.36, 0.34, 1)
        _FoamColor ("Foam", Color) = (0.94, 0.96, 0.95, 1)
        _Wet ("Wet boards", Range(0, 1)) = 0.6
        _Refraction ("Refraction", Range(0, 0.2)) = 0.06
        _Reflection ("Reflection", Range(0, 1)) = 1
        _Glint ("Sun glint", Range(0, 40)) = 12
        _GlintSharpness ("Glint sharpness", Range(64, 4096)) = 1400
        _CausticStrength ("Caustics on the boards", Range(0, 4)) = 1.2
        _CausticTile ("Caustic tile (m)", Float) = 0.9
        [HideInInspector] _FlumeSize ("Length, width, cells along, across", Vector) = (20, 3, 640, 96)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One Zero
        ZWrite On
        Cull Back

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "KS_FlumeCommon.hlsl"

            TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);
            TEXTURE2D(_CausticMap); SAMPLER(sampler_CausticMap);
            TEXTURE2D(_State); SAMPLER(sampler_State);
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Scatter, _FoamColor;
                float4 _FlumeSize;
                float _RippleTile, _RippleStrength, _Wet, _Refraction, _Reflection, _Glint, _GlintSharpness;
                float _CausticStrength, _CausticTile;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float2 st : TEXCOORD3;          // metres down the slope, across
                float2 uv : TEXCOORD4;          // the solver's grid
                float fog : TEXCOORD5;
            };

            float Surface(float2 st, float2 uv)
            {
                return KS_DECK_TOP + KS_Bed(st.x, st.y) + SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).x;
            }

            Varyings vert (Attributes a)
            {
                Varyings o;
                float2 st = a.positionOS.xz;
                float2 uv = st / _FlumeSize.xy;
                float2 cell = _FlumeSize.xy / _FlumeSize.zw;
                float2 du = float2(1.0 / _FlumeSize.z, 0), dv = float2(0, 1.0 / _FlumeSize.w);
                float hE = Surface(st + float2(cell.x, 0), uv + du), hW = Surface(st - float2(cell.x, 0), uv - du);
                float hN = Surface(st + float2(0, cell.y), uv + dv), hS = Surface(st - float2(0, cell.y), uv - dv);
                o.normalOS = normalize(float3(-(hE - hW) / (2 * cell.x), 1, -(hN - hS) / (2 * cell.y)));
                float3 p = float3(st.x, Surface(st, uv) + 0.0015, st.y);
                VertexPositionInputs v = GetVertexPositionInputs(p);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.screenPos = ComputeScreenPos(v.positionCS);
                o.st = st;
                o.uv = uv;
                o.fog = ComputeFogFactor(v.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float4 q = SAMPLE_TEXTURE2D(_State, sampler_State, i.uv);
                float h = q.x;
                clip(h - 0.00035);
                float2 vel = h > 5e-4 ? q.yz / h : 0;
                float speed = length(vel);
                float2 fg = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, i.uv).xy;
                float t = _Time.y;

                // a flow map in two phases: whatever rides the water is drawn moving with it, re-seeded every half cycle
                const float cycle = 0.5;
                float ph0 = frac(t / cycle), ph1 = frac(t / cycle + 0.5);
                half w0 = 1 - abs(1 - 2 * ph0);
                float2 drift = vel * cycle;
                float2 a0 = i.st - drift * ph0, a1 = i.st - drift * ph1;
                float2 stretch = float2(0.5, 1.0);     // ripples on running water lie long along it
                half2 r0 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a0 * stretch / _RippleTile)).xy;
                half2 r1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a1 * stretch / _RippleTile + 0.37)).xy;
                half2 f0 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a0 * stretch / (_RippleTile * 0.31) + 0.71)).xy;
                half2 f1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, a1 * stretch / (_RippleTile * 0.31) + 0.13)).xy;
                half2 ripple = (lerp(r1, r0, w0) + 0.5 * lerp(f1, f0, w0)) * stretch;
                ripple *= _RippleStrength * saturate(speed / 1.5 + 0.15) * saturate(h / 0.004);
                float3 n = normalize(TransformObjectToWorldNormal(normalize(i.normalOS + float3(ripple.x, 0, ripple.y))));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation;
                half lit = lerp(0.55, 1, shadow);

                // the boards under it, bent by the surface (never something standing in front of the water)
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;
                // only what the waves and the ripples bend - not the sheet's own tilt, which would slide the whole picture
                float3 bend = TransformWorldToViewDir(n - TransformObjectToWorldNormal(float3(0, 1, 0)));
                float2 ruv = suv + bend.xy * _Refraction * saturate(h / 0.012);
                if (LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams) < eye - 0.02) ruv = suv;
                half3 dry = SampleSceneColor(ruv);
                half lum = dot(dry, half3(0.3, 0.59, 0.11));
                half3 wetBoards = max(lerp(lum.xxx, dry, 1.2), 0) * (1 - 0.55 * _Wet);
                half3 behind = lerp(dry, wetBoards, saturate(h / 0.0015));

                // sunlight focused onto the boards by the moving surface
                half c0 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, a0 / _CausticTile).r;
                half c1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, a1 / _CausticTile + 0.5).r;
                half c2 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, i.st / (_CausticTile * 1.7) + float2(t * 0.05, -t * 0.03)).r;
                half caust = min(lerp(c1, c0, w0), c2 + 0.25) * 1.5 * _CausticStrength * shadow * saturate(h / 0.005);
                half3 body = behind * (1 + caust * sun.color);
                half thick = 1 - exp(-h / 0.06);
                body = lerp(body, body * _Tint.rgb + _Scatter.rgb * lit * sun.color * 0.35, thick);

                // the sky (and the reflection probes) and the sun
                half fres = 0.02 + 0.98 * pow(1 - saturate(dot(n, V)), 5);
                half3 refl = GlossyEnvironmentReflection(reflect(-V, n), i.positionWS, 0.05, 1);
                half3 col = lerp(body, refl, fres * _Reflection);
                float3 H = normalize(sun.direction + V);
                col += sun.color * pow(saturate(dot(n, H)), _GlintSharpness) * _Glint * shadow * saturate(h / 0.002);

                // white water, in bubbly clumps carried by the flow
                half b0 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, a0 / 0.35 + 0.2).r;
                half b1 = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, a1 / 0.35 + 0.7).r;
                half grain = lerp(b1, b0, w0);
                half foam = saturate(fg.x * 1.3 - (1 - grain) * 0.8) + saturate(fg.y - 0.35) * grain * 0.8;
                half3 foamLit = _FoamColor.rgb * (SampleSH(n) + sun.color * (0.25 + 0.75 * saturate(dot(n, sun.direction))) * lerp(0.35, 1, shadow));
                col = lerp(col, foamLit, saturate(foam) * 0.8);

                // a film too thin to show anything but wet boards; the sheet's end at the foot
                col = lerp(behind, col, saturate((h - 0.00035) / 0.0012));
                col = lerp(col, behind, saturate((i.st.x - (_FlumeSize.x - 0.12)) / 0.12));
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
