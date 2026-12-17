// R1097 kitchen light (2026-12-17): the royal kitchen's own light, drawn by its models' materials. The kitchen is the old
// vaulted cellar of concept C (Docs/PawnRush/ConceptArt/RoyalKitchenConcept/PROMPT_C_old_cellar.md: light from a few small
// high grated windows plus the hearth fire; earthy browns, iron greys, warm ochre; cosy-rugged rather than grim), sunk
// under the palace: no sun reaches its floor, so this shader takes none. Its light is all the kitchen's own and the same
// wherever the camera is (in the room, at its door or looking in from the next section), so nothing jumps at its edge:
//   fire      the great hearth, the ash pit and the burner row as LINES of light (their fires are 40, 38 and 30 m long),
//             the three pans as points - the very fire RoyalKitchenFx draws, its breath and flares, in its blackbody
//             colour (RoyalKitchenLighting sets them every frame)
//   windows   each wall's row of high grated windows (sill 16.2 m) as a line of cool daylight that leaves the wall like a
//             Lambert emitter (brightest straight out of the window, none along the wall)
//   ambient   a two-colour hemisphere: the warm, fire-lit floor's bounce from below, the dim vault from above
//   copper    GGX highlights of the fire (Karis' representative point on the line, his roughness widening for its depth)
//             with Smith visibility and Schlick Fresnel; the room's reflection is the hemisphere again, through Karis'
//             analytic split-sum (EnvBRDFApprox) - there is no reflection probe in a cellar, and the sky's would be blue
//   smoke     exponential height fog that thickens up to the vault (smoke and steam pool under it), its optical depth in
//             closed form along the view ray; then the scene's own fog (the zone's haze, as every other surface gets it)
// URP 17.3's Lit inputs as they are (LitInput.hlsl: the same material properties and the same per-material buffer, so a
// URP Lit material copied onto this shader keeps every value and stays SRP-batcher friendly); everything after the surface
// is this file's. RoyalKitchenLighting gives the kitchen models' URP Lit materials twins on this shader in Play (the assets
// are never touched). Keywords are multi_compile (never stripped: no material asset uses this shader). No main light, no
// additional lights, no shadows sampled: cheaper than URP Lit with its soft shadows and its light loop.
Shader "ChessFight/Royal Kitchen Lit"
{
    Properties
    {
        // Specular vs Metallic workflow (metallic only here)
        _WorkflowMode("WorkflowMode", Float) = 1.0

        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}

        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0

        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex KitchenVert
            #pragma fragment KitchenFrag

            // the three ways the kitchen's materials are made (rk_unity_materials.py) and the warning look's glow
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile_local_fragment _ _EMISSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            // ------------------------------------------------------------------ the kitchen's light (globals)
            // Set every frame by RoyalKitchenLighting (world space, linear colour). A zero colour is a light that is off.
            #define RK_LINES 3
            #define RK_POINTS 3
            #define RK_WINDOWS 6
            float4 _RKLineA[RK_LINES];      // xyz: one end of a line of fire; w: its reach (m)
            float4 _RKLineB[RK_LINES];      // xyz: the other end; w: the fire bed's half depth (m), the tube's radius
            float4 _RKLineColor[RK_LINES];  // rgb: colour x intensity per metre; a: diffuse wrap
            float4 _RKPoint[RK_POINTS];     // xyz: a pan's fire; w: its reach
            float4 _RKPointColor[RK_POINTS];// rgb: colour x intensity; a: the flame's radius
            float4 _RKWinA[RK_WINDOWS];     // xyz: one end of a wall's row of windows (at their middle height); w: reach
            float4 _RKWinB[RK_WINDOWS];     // xyz: the other end; w: the share of the row that is open
            float4 _RKWinN[RK_WINDOWS];     // xyz: the wall's normal into the room
            float4 _RKWinColor;             // rgb: daylight per open metre of window; a: diffuse wrap
            float4 _RKSky;                  // rgb: the hemisphere's upper half (the vault); a: exposure over all light
            float4 _RKGround;               // rgb: its lower half (the fire-lit floor); a: specular strength
            float4 _RKSmoke;                // rgb: the smoke's colour, lit; a: its density at the vault (per m)
            float4 _RKSmokeLayer;           // x: the vault's top (world y); y: 1 / the layer's height scale (per m);
                                            // z: the longest view ray it counts (m)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 texcoord   : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
            #if defined(_NORMALMAP)
                half4 tangentWS   : TEXCOORD3;
            #endif
                half fogFactor    : TEXCOORD4;
            };

            Varyings KitchenVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
            #if defined(_NORMALMAP)
                o.tangentWS = half4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
            #endif
                o.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
            #if !defined(_FOG_FRAGMENT)
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
            #endif
                return o;
            }

            // ------------------------------------------------------------------ the math

            // Windowed inverse-square (Karis 2013, UE4; Frostbite's): the light's own 1/d^2 stays, and it reaches exactly 0 at
            // `reach` with a smooth shoulder: (1 - (d/r)^4)^2. Without the window a light lights everything a little forever.
            float RangeWindow(float d, float reach)
            {
                float x = d / max(reach, 1e-3);
                x *= x;
                x *= x;
                float w = saturate(1.0 - x);
                return w * w;
            }

            // Wrapped Lambert (Valve, energy-conserving form): (n.l + w) / (1 + w)^2. The light wraps a little way round the
            // chunky, toy-like forms (the concept's soft, rounded look) instead of cutting off hard at the terminator.
            float WrapDiffuse(float nl, float w)
            {
                return saturate((nl + w) / ((1.0 + w) * (1.0 + w)));
            }

            // A uniform line of light from A to B, I per metre: the inverse-square law integrated along it,
            //   E = I * Integral dl / (h^2 + l^2) = I * (atan(t1 / h) - atan(t0 / h)) / h,
            // h the point's distance from the line, t0 and t1 the ends measured along it from the foot of the perpendicular.
            // Returns the integral (per unit I) and the line's nearest point (where the receiver's cosine is taken: Karis'
            // representative point). h never below .3 m: no infinity on the fire itself.
            float LineIntegral(float3 P, float3 A, float3 B, out float3 nearest, out float dist)
            {
                float3 ab = B - A;
                float len = max(length(ab), 1e-3);
                float3 u = ab / len;
                float s = dot(P - A, u);
                float h = max(length(P - (A + u * s)), 0.3);
                nearest = A + u * clamp(s, 0.0, len);
                dist = length(nearest - P);
                return (atan((len - s) / h) + atan(s / h)) / h;
            }

            // GGX / Trowbridge-Reitz normal distribution, `a` = roughness^2 (Disney's remap)
            float D_GGX(float nh, float a)
            {
                float a2 = a * a;
                float d = nh * nh * (a2 - 1.0) + 1.0;
                return a2 / (PI * d * d + 1e-7);
            }

            // Smith's height-correlated visibility, Heitz 2014's approximation (as UE4 and Filament use): G / (4 n.l n.v)
            float V_SmithJoint(float nv, float nl, float a)
            {
                float gv = nl * (nv * (1.0 - a) + a);
                float gl = nv * (nl * (1.0 - a) + a);
                return 0.5 / max(gv + gl, 1e-5);
            }

            // Schlick's Fresnel: F0 + (1 - F0)(1 - v.h)^5 - copper's own orange F0 at normal incidence, white at grazing
            float3 F_Schlick(float3 f0, float vh)
            {
                float f = 1.0 - vh;
                float f2 = f * f;
                return f0 + (1.0 - f0) * (f2 * f2 * f);
            }

            // The specular lobe for light from direction L, times `norm` (Karis' energy normalisation for a light with size)
            float3 SpecularLobe(float3 N, float3 V, float3 L, float a, float3 f0, float norm)
            {
                float3 H = normalize(V + L);
                float nh = saturate(dot(N, H)), nv = max(dot(N, V), 1e-4), nl = saturate(dot(N, L)), vh = saturate(dot(V, H));
                return D_GGX(nh, a) * norm * V_SmithJoint(nv, nl, a) * F_Schlick(f0, vh);
            }

            // Karis 2013, a tube light's specular: the point on segment A..B nearest the reflected ray R (from P), then pulled
            // `radius` toward the ray (the tube's thickness); the lobe widened to alpha' = saturate(alpha + radius / (2 d))
            // and normalised by alpha / alpha' (a line spreads its energy in one direction only).
            float3 TubeSpecular(float3 P, float3 N, float3 V, float3 R, float3 A, float3 B, float radius, float a, float3 f0)
            {
                float3 L0 = A - P, L1 = B - P, Ld = L1 - L0;
                float rd = dot(R, Ld);
                float t = (dot(R, L0) * rd - dot(L0, Ld)) / max(dot(Ld, Ld) - rd * rd, 1e-4);
                float3 L = L0 + saturate(t) * Ld;
                float3 toRay = dot(L, R) * R - L;
                L += toRay * saturate(radius / max(length(toRay), 1e-4));
                float d = max(length(L), 1e-3);
                float aWide = saturate(a + radius / (2.0 * d));
                return SpecularLobe(N, V, L / d, a, f0, a / max(aWide, 1e-4));
            }

            // Karis 2014 ("Physically Based Shading on Mobile"): the split-sum's environment BRDF fitted analytically
            float3 EnvBRDFApprox(float3 f0, float rough, float nv)
            {
                const float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
                const float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
                float4 r = rough * c0 + c1;
                float a004 = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
                float2 ab = float2(-1.04, 1.04) * a004 + r.zw;
                return f0 * ab.x + ab.y;
            }

            // A sky of two halves, the vault's above and the floor's below: its irradiance on a surface with normal n is
            // exactly lerp(ground, sky, (1 + n.y) / 2) (colours given as irradiance / pi, i.e. radiance).
            float3 Hemisphere(float3 n)
            {
                return lerp(_RKGround.rgb, _RKSky.rgb, saturate(n.y * 0.5 + 0.5));
            }

            // (e^x - 1) / x, with its limit 1 + x / 2 near 0
            float ExpRatio(float x)
            {
                return abs(x) < 1e-3 ? 1.0 + 0.5 * x : (exp(x) - 1.0) / x;
            }

            // The smoke under the vault: density sigma(y) = s0 e^{k (y - top)} (s0 at the vault's top, falling e-fold every
            // 1/k metres down). Along the view ray C + t D, t in [0, len], its optical depth in closed form:
            //   tau = s0 e^{k (C.y - top)} len (e^{k dy} - 1) / (k dy),  dy = P.y - C.y,
            // both heights held at the vault's top (above it the layer does not grow). Transmittance e^-tau.
            float SmokeTransmittance(float3 P)
            {
                float3 C = GetCameraPositionWS();
                float top = _RKSmokeLayer.x, k = _RKSmokeLayer.y;
                float cy = min(C.y, top), py = min(P.y, top);
                float len = min(length(P - C), _RKSmokeLayer.z);
                float tau = _RKSmoke.a * exp(k * (cy - top)) * len * ExpRatio(k * (py - cy));
                return exp(-max(tau, 0.0));
            }

            half4 KitchenFrag(Varyings input) : SV_Target
            {
                SurfaceData s;
                InitializeStandardLitSurfaceData(input.uv, s);

                float3 P = input.positionWS;
                float3 N = normalize(input.normalWS);
            #if defined(_NORMALMAP)
                float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                N = normalize(TransformTangentToWorld(s.normalTS, half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
            #endif
                float3 V = GetWorldSpaceNormalizeViewDir(P);
                float3 R = reflect(-V, N);
                float nv = max(dot(N, V), 1e-4);

                // metallic workflow: dielectrics reflect 4 %, metals their own colour (copper's orange, brass's gold)
                float3 diffuseColour = s.albedo * (1.0 - s.metallic);
                float3 f0 = lerp(float3(0.04, 0.04, 0.04), s.albedo, s.metallic);
                float rough = max(1.0 - s.smoothness, 0.04);
                float a = rough * rough;

                float3 diffuse = Hemisphere(N) * s.occlusion;
                float3 specular = 0;

                // the lines of fire: the hearth, the ash pit, the burner row
                [unroll] for (int i = 0; i < RK_LINES; i++)
                {
                    float3 fire = _RKLineColor[i].rgb;
                    if (dot(fire, fire) <= 0.0) continue;
                    float3 A = _RKLineA[i].xyz, B = _RKLineB[i].xyz, nearest;
                    float d;
                    float e = LineIntegral(P, A, B, nearest, d) * RangeWindow(d, _RKLineA[i].w);
                    if (e <= 1e-5) continue;
                    float3 L = (nearest - P) / max(d, 1e-3);
                    float nl = dot(N, L);
                    diffuse += fire * e * WrapDiffuse(nl, _RKLineColor[i].a);
                    if (nl > 0.0)
                        specular += fire * e * nl * TubeSpecular(P, N, V, R, A, B, _RKLineB[i].w, a, f0);
                }

                // the pans' fires
                [unroll] for (int j = 0; j < RK_POINTS; j++)
                {
                    float3 flame = _RKPointColor[j].rgb;
                    if (dot(flame, flame) <= 0.0) continue;
                    float3 toL = _RKPoint[j].xyz - P;
                    float d2 = dot(toL, toL), d = sqrt(d2);
                    float e = RangeWindow(d, _RKPoint[j].w) / max(d2, 0.25);
                    if (e <= 1e-5) continue;
                    float3 L = toL / max(d, 1e-3);
                    float nl = dot(N, L);
                    diffuse += flame * e * WrapDiffuse(nl, 0.3);
                    if (nl > 0.0)
                    {
                        float aWide = saturate(a + _RKPointColor[j].a / (2.0 * max(d, 1e-3)));   // a sphere: (alpha / alpha')^2
                        float norm = a / max(aWide, 1e-4);
                        specular += flame * e * nl * SpecularLobe(N, V, L, a, f0, norm * norm);
                    }
                }

                // the high windows: daylight out of each wall's row of grated openings (diffuse only: a sky seen through a
                // grate is too soft a source to leave a highlight)
                [unroll] for (int k = 0; k < RK_WINDOWS; k++)
                {
                    float open = _RKWinB[k].w;
                    if (open <= 0.0) continue;
                    float3 A = _RKWinA[k].xyz, B = _RKWinB[k].xyz, nearest;
                    float d;
                    float e = LineIntegral(P, A, B, nearest, d) * RangeWindow(d, _RKWinA[k].w);
                    float3 L = (nearest - P) / max(d, 1e-3);
                    float leave = saturate(dot(_RKWinN[k].xyz, -L));    // a window's light leaves it like a Lambert emitter
                    diffuse += _RKWinColor.rgb * (open * e * leave) * WrapDiffuse(dot(N, L), _RKWinColor.a);
                }

                // the room seen in a polished surface: the same two halves, through the split-sum's analytic fit
                specular += Hemisphere(R) * EnvBRDFApprox(f0, rough, nv) * s.occlusion;

                float3 lit = (diffuseColour * diffuse + specular * _RKGround.a) * _RKSky.a + s.emission;

                // smoke under the vault, then the scene's own haze
                lit = lerp(_RKSmoke.rgb, lit, SmokeTransmittance(P));
                float fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
                lit = MixFog(lit, fogCoord);
                return half4(lit, s.alpha);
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
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_local _ _NORMALMAP
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
