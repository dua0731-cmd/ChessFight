// R1098 (2026-12-17, the user: "컨셉 아트 조명을 기준으로 맵 전용 조명 셰이더 ... 게임 수학을 적용해서"): the royal clock
// tower's own light, drawn by RoyalClockTowerLighting (Assets/Scripts/PawnRush/RoyalClockTowerLighting*.cs). Concept A
// "noon festival" (Docs/PawnRush/ConceptArt/RoyalClockTowerConcept/PROMPT_CT_A_noon_festival.md): a clear noon, sunlight
// pouring into a warm cream-stone and honey-wood tower, gleaming polished brass; design v0.2 "분위기": the bell loft dark
// and high, light coming in through the south window's louvres. Two kinds, one keyword each (multi_compile: the materials
// are made in code, so a shader_feature variant would be stripped from a build):
//
// _CT_SHAFT  daylight through an opening (the louvred bell-loft window, the tower door) as light in the air, drawn on a box
//            round the beam (back faces, depth test off: it works with the camera inside the box). Per pixel the view ray
//            is cut to the box and to the scene's depth and marched in a few jittered steps. At each step:
//              aperture   the point is traced back along the light onto the opening's plane (a rectangle; the penumbra
//                         widens with that distance by the source's angular size - the sun's disc, or the sky's spread)
//              louvres    the slats' shadow on that plane: a board of width b tilted by theta from the plane casts a shadow
//                         b |e x l| / |l_n| long along the gobo direction l (e = the board's way in the plane's up/normal
//                         frame); per slat pitch p the open fraction is what that shadow leaves free. The tilt is the
//                         louvres' own clock (RoyalClockTowerTimes.LouvreTilt), so the light opens and shuts with them
//              occluder   a disc (the pendulum's brass lens) in the light's way: ray / plane, then the hit's distance from
//                         the disc's centre against its radius, softened by the same penumbra; it swings on the tick
//              shadow     the sun's shadow map (sun mode only: the beam is the real sun; in sky mode it is the sky's light
//                         and the sun's shadow map does not apply)
//              medium     dust: drifting value noise times an exponential height falloff sigma(y) = exp(-k (y - y0))
//                         (dust settles; the sand pit is the densest); Beer-Lambert extinction exp(-sigma_t d) along the
//                         light's way in from the opening and along the view ray back to the eye
//            then the in-scattered light is the sum times the step, sigma_s and the Henyey-Greenstein phase
//            p(cos) = (1 - g^2) / (1 + g^2 - 2 g cos)^1.5 (x 4 pi: an even spread is 1). In sky mode the opening's image
//            is also laid on the surface the camera sees in the box with a wrapped Lambert (w = 0.3); in sun mode the sun
//            itself already lights those surfaces, so nothing is added there.
// _CT_GLINT  the brass pendulum lens catching the bright doorway: a quad on each face of the lens, per pixel the lens's
//            spherical face normal (a biconvex lens: sphere radius Rs from its radius and thickness), the door taken as a
//            rectangular area light by its representative point (the point of the rectangle nearest the reflection ray,
//            Karis 2013, energy kept with (a / a')^2, a' = a + source size / (2 d)), then Cook-Torrance: GGX D, Smith
//            height-correlated visibility, Schlick Fresnel with brass's F0. Additive over the lens model's own shading.
// Pictures only: no collider, rule, clock or network change. Additive, no depth write, no shadows.
Shader "ChessFight/Clock Tower Light"
{
    Properties
    {
        [HDR] _LightColor ("Light colour (linear, HDR)", Color) = (1.6, 1.3, 0.9, 1)
        _Intensity ("Strength (the place's weight; set every frame)", Float) = 1
        _Scatter ("Scattering sigma_s (1/m)", Float) = 0.03
        _Extinction ("Extinction sigma_t (1/m)", Float) = 0.01
        _HeightFalloff ("Dust height falloff k (1/m)", Float) = 0.06
        _FloorY ("Height the dust is densest at (world y)", Float) = 0
        _G ("Henyey-Greenstein g", Range(0, 0.95)) = 0.55
        _Steps ("March steps (set every frame)", Range(4, 48)) = 18
        _Dust ("Dust contrast", Range(0, 1)) = 0.55
        _DustSpeed ("Dust drift speed", Float) = 1
        _Surface ("Opening's image on surfaces (sky mode)", Float) = 0
        _UseShadow ("Sun's shadow map (1 sun mode, 0 sky mode)", Float) = 1
        _LightDir ("Way the light travels (world)", Vector) = (0, -0.6, 0.8, 0)
        _ApCentre ("Opening's centre (world)", Vector) = (0, 0, 0, 0)
        _ApRight ("Opening's right (world, unit)", Vector) = (1, 0, 0, 0)
        _ApUp ("Opening's up (world, unit)", Vector) = (0, 1, 0, 0)
        _ApNormal ("Opening's normal into the room (world, unit)", Vector) = (0, 0, 1, 0)
        _ApSize ("Half width, half height, penumbra per m, edge (m)", Vector) = (2, 1.75, 0.0094, 0.03)
        _Louvre ("Slats (0 none), tilt (rad), board / pitch, -", Vector) = (0, 0, 0.92, 0)
        _GoboDir ("Gobo way in the opening's (up, normal)", Vector) = (0, 1, 0, 0)
        _Occluder ("Disc in the light's way: centre (world), radius (0 none)", Vector) = (0, 0, 0, 0)
        _OccluderNormal ("Disc's normal (world, unit)", Vector) = (0, 0, 1, 0)
        _F0 ("Brass specular at normal incidence", Color) = (0.91, 0.78, 0.42, 1)
        _Roughness ("Perceptual roughness (GGX a = r^2)", Range(0.05, 1)) = 0.32
        _LensRadius ("Lens radius (m)", Float) = 1.8
        _LensSphere ("Lens face's sphere radius (m)", Float) = 6.6
        _AreaCentre ("Bright doorway's centre (world)", Vector) = (0, 2, 18, 0)
        _AreaRight ("Doorway's half width along its right (world)", Vector) = (2, 0, 0, 0)
        _AreaUp ("Doorway's half height along its up (world)", Vector) = (0, 2, 0, 0)
        [HDR] _AreaColor ("Doorway's radiance (linear)", Color) = (1, 0.95, 0.85, 1)
        [HideInInspector] _Cull ("Cull", Float) = 1
        [HideInInspector] _ZTest ("ZTest", Float) = 8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+40" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ClockTowerLight"
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _CT_SHAFT _CT_GLINT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _LightColor;
                float _Intensity, _Scatter, _Extinction, _HeightFalloff, _FloorY, _G, _Steps, _Dust, _DustSpeed, _Surface, _UseShadow;
                float4 _LightDir, _ApCentre, _ApRight, _ApUp, _ApNormal, _ApSize, _Louvre, _GoboDir, _Occluder, _OccluderNormal;
                float4 _F0;
                float _Roughness, _LensRadius, _LensSphere;
                float4 _AreaCentre, _AreaRight, _AreaUp, _AreaColor;
                float _Cull, _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            // 1 inside a band of half width h about 0, falling to 0 over `soft` either side of its edge.
            float Band(float x, float h, float soft) { return 1 - smoothstep(h - soft, h + soft, abs(x)); }

        #if defined(_CT_SHAFT)
            // What of the opening's light reaches p: 0 outside the opening's rectangle and behind its slats. k returns the
            // metres from p back along the light to the opening's plane (the light's way in, for the penumbra and the
            // extinction).
            float Aperture(float3 p, out float k)
            {
                k = 0;
                float3 rel = p - _ApCentre.xyz;
                float ahead = dot(rel, _ApNormal.xyz);              // how far into the room
                float facing = dot(_LightDir.xyz, _ApNormal.xyz);
                if (ahead <= 0 || facing <= 1e-3) return 0;
                k = ahead / facing;                                 // back along the light onto the opening's plane
                float3 q = rel - _LightDir.xyz * k;
                float x = dot(q, _ApRight.xyz), y = dot(q, _ApUp.xyz);
                float soft = _ApSize.w + k * _ApSize.z;             // the source's angular size: a wider penumbra further on
                float open = Band(x, _ApSize.x, soft) * Band(y, _ApSize.y, soft);
                if (open <= 1e-3 || _Louvre.x < 0.5) return open;
                // The slats: n boards across the opening's height, each at the middle of its pitch p. A board of width b
                // (b / p = _Louvre.z) turned theta from the plane runs e = (cos, sin) in the (up, normal) frame; along the
                // gobo way l its shadow on the plane is b |e x l| / |l_n| long, centred on the board.
                float pitch = 2 * _ApSize.y / _Louvre.x;
                float2 e = float2(cos(_Louvre.y), sin(_Louvre.y));
                float2 l = normalize(_GoboDir.xy + float2(0, 1e-4));
                float shadow = _Louvre.z * pitch * abs(e.x * l.y - e.y * l.x) / max(abs(l.y), 0.05);
                float u = (frac((y + _ApSize.y) / pitch) - 0.5) * pitch;   // metres from this slot's board, -p/2 .. p/2
                float halfShadow = 0.5 * shadow;
                if (halfShadow >= 0.5 * pitch) return 0;            // the shadows overlap: shut
                return open * (1 - Band(u, halfShadow, soft));
            }

            // The disc in the light's way (the pendulum lens): 1 clear, 0 behind it. From p back toward the light (-L) to
            // the disc's plane; the hit's distance from the centre against the radius, softened by the penumbra.
            float Occluder(float3 p)
            {
                if (_Occluder.w <= 0) return 1;
                float3 n = _OccluderNormal.xyz;
                float denom = dot(-_LightDir.xyz, n);
                if (abs(denom) < 1e-3) return 1;
                float t = dot(_Occluder.xyz - p, n) / denom;
                if (t <= 0) return 1;                               // the disc is on the far side of p
                float3 hit = p - _LightDir.xyz * t;
                float soft = 0.04 + t * _ApSize.z;
                return smoothstep(_Occluder.w - soft, _Occluder.w + soft, length(hit - _Occluder.xyz));
            }

            float CtHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1) * 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float CtNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(CtHash(i), CtHash(i + float3(1, 0, 0)), f.x), lerp(CtHash(i + float3(0, 1, 0)), CtHash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(CtHash(i + float3(0, 0, 1)), CtHash(i + float3(1, 0, 1)), f.x), lerp(CtHash(i + float3(0, 1, 1)), CtHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // The dust's density relative to the floor's: drifting two-octave value noise (about 1 on average) times the
            // exponential height falloff.
            float Medium(float3 p)
            {
                float3 drift = float3(0.03, 0.07, 0.02) * (_Time.y * _DustSpeed);
                float n = 0.65 * CtNoise(p * 0.9 + drift) + 0.35 * CtNoise(p * 2.7 - drift * 1.7);
                float dust = lerp(1, 0.3 + 1.4 * n, _Dust);
                return dust * exp(-_HeightFalloff * max(0, p.y - _FloorY));
            }

            float SunVisible(float3 p)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_UseShadow < 0.5) return 1;
                float4 c = TransformWorldToShadowCoord(p);
                if (BEYOND_SHADOW_FAR(c)) return 1;
                return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c.xyz);
            #else
                return 1;
            #endif
            }

            // R1098 (the 12-18 build test, as in KS_StableLight and VaultWindowShafts): the scene's surface normal at a
            // screen uv from the nearer neighbour on each axis (4 more depth reads). ddx/ddy of the 2x2 pixel quad mixed
            // the near and the far surface across every depth edge into a normal at right angles to the view: a dashed
            // fringe along the edges in the lit patches.
            float3 SceneAt(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            }

            float3 DepthNormal(float2 uv)
            {
                float2 px = 1.0 / _ScaledScreenParams.xy;
                float3 P = SceneAt(uv);
                float3 xl = SceneAt(uv - float2(px.x, 0)), xr = SceneAt(uv + float2(px.x, 0));
                float3 yd = SceneAt(uv - float2(0, px.y)), yu = SceneAt(uv + float2(0, px.y));
                float3 ax = dot(xr - P, xr - P) < dot(P - xl, P - xl) ? xr - P : P - xl;
                float3 ay = dot(yu - P, yu - P) < dot(P - yd, P - yd) ? yu - P : P - yd;
                return SafeNormalize(cross(ay, ax));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = normalize(i.positionWS - cam);
                // The view ray inside the unit box: slabs in object space (the parameter stays the world distance).
                float4x4 w2o = GetWorldToObjectMatrix();
                float3 o = mul(w2o, float4(cam, 1)).xyz;
                float3 d = mul((float3x3)w2o, dir);
                float3 inv = 1.0 / d;
                float3 ta = (-0.5 - o) * inv, tb = (0.5 - o) * inv;
                float3 lo = min(ta, tb), hi = max(ta, tb);
                float tin = max(max(lo.x, lo.y), max(lo.z, 0));
                float tout = min(min(hi.x, hi.y), hi.z);
                // Stop at whatever the camera sees there.
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float hit = LinearEyeDepth(raw, _ZBufferParams) / max(dot(dir, fwd), 1e-4);
                // That surface and its normal (R1098 12-18: from the depth around it, DepthNormal).
                float3 surf = cam + dir * hit;
                float3 nrm = DepthNormal(uv);
                if (dot(nrm, dir) > 0) nrm = -nrm;
                bool onSurface = hit < tout;
                tout = min(tout, hit);
                if (tout <= tin) return 0;

                int n = (int)_Steps;
                float stepLen = (tout - tin) / n;
                float jitter = InterleavedGradientNoise(i.positionCS.xy, 0);
                float sum = 0;
                [loop] for (int s = 0; s < 48; s++)
                {
                    if (s >= n) break;
                    float t = tin + (s + jitter) * stepLen;
                    float3 p = cam + dir * t;
                    float k;
                    float a = Aperture(p, k);
                    if (a <= 1e-3) continue;
                    // Beer-Lambert: the light loses exp(-sigma_t k) on its way in, the scattered light exp(-sigma_t t)
                    // on its way back to the eye.
                    float trans = exp(-_Extinction * (k + t));
                    sum += a * Medium(p) * SunVisible(p) * Occluder(p) * trans;
                }
                float cosT = dot(_LightDir.xyz, -dir);
                float g = _G;
                float hg = (1 - g * g) / pow(abs(1 + g * g - 2 * g * cosT), 1.5);   // x 4 pi: an even spread would be 1
                float3 col = _LightColor.rgb * (sum * stepLen * _Scatter * hg);
                if (onSurface && _Surface > 0)
                {
                    float k;
                    float lit = Aperture(surf - nrm * 0.02, k) * Occluder(surf + nrm * 0.05);
                    const float w = 0.3;                            // wrapped Lambert: (n.l + w) / (1 + w)^2
                    float nl = saturate((dot(nrm, -_LightDir.xyz) + w) / ((1 + w) * (1 + w)));
                    col += _LightColor.rgb * (lit * nl * exp(-_Extinction * k) * _Surface);
                }
                return half4(col * _Intensity, 0);
            }
        #else
            // ------------------------------------------------------------------ the brass lens's glint (_CT_GLINT)

            float D_GGX(float nh, float a)
            {
                float a2 = a * a;
                float f = nh * nh * (a2 - 1) + 1;
                return a2 / (PI * f * f);
            }

            // Smith's height-correlated masking-shadowing, with Cook-Torrance's 1 / (4 n.l n.v) folded in.
            float V_SmithGGX(float nl, float nv, float a)
            {
                float a2 = a * a;
                float gv = nl * sqrt(nv * nv * (1 - a2) + a2);
                float gl = nv * sqrt(nl * nl * (1 - a2) + a2);
                return 0.5 / max(gv + gl, 1e-5);
            }

            float3 F_Schlick(float3 f0, float vh) { return f0 + (1 - f0) * pow(1 - vh, 5); }

            half4 frag(Varyings i) : SV_Target
            {
                // The quad spans the lens: uv 0..1 -> -1..1 across it; the object's +z is the face's outward normal.
                float2 uv = i.uv * 2 - 1;
                float r = length(uv);
                float edge = 1 - smoothstep(0.94, 1.0, r);
                if (edge <= 0) return 0;
                float3 cam = GetCameraPositionWS();
                float3 n0 = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                float3 right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float3 P = i.positionWS;
                float3 V = cam - P;
                if (dot(V, n0) <= 0) return 0;                      // the face turned away
                V = normalize(V);
                // The face is part of a sphere of radius Rs: at rho from the middle its normal leans out by rho / Rs.
                float2 pl = uv * _LensRadius;
                float3 N = normalize(right * pl.x + up * pl.y + n0 * sqrt(max(_LensSphere * _LensSphere - dot(pl, pl), 1e-4)));
                float nv = saturate(dot(N, V)) + 1e-4;
                // The doorway as a rectangular area light: its point nearest the reflection ray (the representative point).
                float3 R = reflect(-V, N);
                float3 c = _AreaCentre.xyz;
                float hw = length(_AreaRight.xyz), hh = length(_AreaUp.xyz);
                float3 ax = _AreaRight.xyz / max(hw, 1e-4), ay = _AreaUp.xyz / max(hh, 1e-4);
                float3 an = normalize(cross(ax, ay));
                float rn = dot(R, an);
                float t = abs(rn) > 1e-4 ? dot(c - P, an) / rn : 0;
                float3 onPlane = P + R * max(t, 0);
                float3 rel = onPlane - c;
                float3 Lp = c + ax * clamp(dot(rel, ax), -hw, hw) + ay * clamp(dot(rel, ay), -hh, hh);
                float3 Lv = Lp - P;
                float dist = max(length(Lv), 1e-3);
                float3 L = Lv / dist;
                float nl = saturate(dot(N, L));
                if (nl <= 0) return 0;
                float3 H = normalize(L + V);
                float a = _Roughness * _Roughness;
                // Energy kept for a source with size: the lobe widened by its equivalent radius over twice its distance.
                float srcR = sqrt(hw * hh * 4 / PI);
                float aWide = saturate(a + srcR / (2 * dist));
                float norm = (a / aWide) * (a / aWide);
                // The doorway's light arriving at P: radiance times its solid angle (small-source: area cos / d^2).
                float cosE = abs(dot(-L, an));
                float solid = min(4 * hw * hh * cosE / (dist * dist), 2 * PI);
                float3 spec = D_GGX(saturate(dot(N, H)), a) * norm * V_SmithGGX(nl, nv, a) * F_Schlick(_F0.rgb, saturate(dot(V, H)));
                float3 col = spec * _AreaColor.rgb * solid * nl;
                return half4(col * edge * _Intensity, 0);
            }
        #endif
            ENDHLSL
        }
    }
    Fallback Off
}
