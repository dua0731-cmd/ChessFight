// R998 (2) (the user, 12-04: "빛이 바닥까지 깊게 들어왔으면 좋겠어 로비에 있는 빛 처럼"): the royal vault's sun through one
// of the hall's upper arched windows as a shaft in the air down to the floor, ray-marched every frame the lobby's way
// (Lobby/KingdomHall/RoseShafts.shader). Drawn on a box round the beam (RoyalVaultLighting.Windows.cs), back faces only,
// so it also works with the camera inside the box. Per pixel the view ray is cut to the box and to the scene's depth,
// then stepped through; at each step the point is traced back along the light onto the window's plane and tested
// against the window's shape: an upright arch (rv_v9_hall_model.py window(): straight sides, a half round top) with its
// gold bars (one upright in the middle, four across under the arch's spring). The edges soften with the distance from
// the window (the sun is a disc). The sun's shadow map says whether a platform, a coin stack or a pawn stands between
// the point and the sun (the hall's shell casts none). Henyey-Greenstein forward scattering, drifting dust, and where
// the beam meets the floor, a platform or a pawn the window's barred image is laid on it.
// R998 (3) (the user: "빛이 너무 정적이고 ... 프레임 드랍을 최대한 확보해줘"): _Intensity is set every frame from clouds
// passing the sun (RoyalVaultLighting.Windows.cs Cloud), the dust drifts _DustSpeed times quicker and with more
// contrast, and _Steps is 28 near and falls with the distance (set every frame); the box is off out of the vault.
Shader "ChessFight/Vault Window Shafts"
{
    Properties
    {
        _SunColor ("Light colour", Color) = (1.6, 1.2, 0.64, 1)
        _Density ("Density", Float) = 0.025
        _G ("Forward scattering g", Range(0, 0.95)) = 0.5
        _Steps ("Steps", Range(8, 96)) = 28
        _Dust ("Dust contrast", Range(0, 1)) = 0.75
        _Surface ("Light on surfaces", Float) = 0.6
        _Fade ("Fade with the distance from the window (per m)", Float) = 0.02
        _Intensity ("Passing clouds (set every frame)", Float) = 1
        _DustSpeed ("Dust drift speed", Float) = 2.2
        [HideInInspector] _WinCentre ("Window centre (world)", Vector) = (0, 24, 0, 0)
        [HideInInspector] _WinRight ("Window right (world)", Vector) = (0, 0, 1, 0)
        [HideInInspector] _WinUp ("Window up (world)", Vector) = (0, 1, 0, 0)
        [HideInInspector] _WinNormal ("Window normal into the hall (world)", Vector) = (1, 0, 0, 0)
        [HideInInspector] _SunDir ("Way the light travels (world)", Vector) = (0.6, -0.7, 0, 0)
        [HideInInspector] _WinShape ("Half width, height (m), sun spread, bar half width", Vector) = (1.7, 7.6, 0.0094, 0.06)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shafts"
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunColor;
                float _Density, _G, _Steps, _Dust, _Surface, _Fade, _Intensity, _DustSpeed;
                float4 _WinCentre, _WinRight, _WinUp, _WinNormal, _SunDir, _WinShape;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // 1 inside a band of half width h about 0, soft over `soft`.
            float Band(float x, float h, float soft) { return 1 - smoothstep(h - soft, h + soft, abs(x)); }

            // R1118 (the 12-18 build test's "줄무늬"): the scene's surface normal at a screen uv from the nearer neighbour
            // on each axis (4 more depth reads). ddx/ddy of the 2x2 pixel quad mixed the near and the far surface across
            // every depth edge into a normal at right angles to the view: a dashed fringe along the edges in the sun patches.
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

            // What a point in the hall gets of the sun through the window: 0 outside the arch and behind its bars.
            float WindowLight(float3 p)
            {
                float3 rel = p - _WinCentre.xyz;
                float ahead = dot(rel, _WinNormal.xyz);              // how far into the hall
                float facing = dot(_SunDir.xyz, _WinNormal.xyz);
                if (ahead <= 0 || facing <= 1e-3) return 0;
                float k = ahead / facing;                            // back along the light to the window's plane
                float3 q = rel - _SunDir.xyz * k;
                float x = dot(q, _WinRight.xyz), y = dot(q, _WinUp.xyz);
                float hw = _WinShape.x, h = _WinShape.y;
                float soft = 0.02 + k * _WinShape.z;                 // the sun's disc: a wider penumbra further on
                float bottom = -h * 0.5, spring = h * 0.5 - hw;
                // the arch: straight sides up to the spring, a half round over it
                float side = Band(x, hw, soft) * smoothstep(bottom - soft, bottom + soft, y);
                float body = y <= spring ? side : 1 - smoothstep(hw - soft, hw + soft, length(float2(x, y - spring)));
                if (body <= 0.001) return 0;
                // the bars: one upright, four across between the sill and the spring
                float bar = _WinShape.w;
                float open = 1 - Band(x, bar, soft);
                [unroll] for (int b = 1; b <= 4; b++)
                    open *= 1 - Band(y - (bottom + (spring - bottom) * b / 4.5), bar, soft);
                return body * open * exp(-k * _Fade);
            }

            // Dust in the air: slow drifting value noise, about 1 on average.
            float VaultHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1) * 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float VaultNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(VaultHash(i), VaultHash(i + float3(1, 0, 0)), f.x), lerp(VaultHash(i + float3(0, 1, 0)), VaultHash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(VaultHash(i + float3(0, 0, 1)), VaultHash(i + float3(1, 0, 1)), f.x), lerp(VaultHash(i + float3(0, 1, 1)), VaultHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Dust(float3 p)
            {
                float3 drift = float3(0.04, 0.09, 0.03) * (_Time.y * _DustSpeed);
                float n = 0.65 * VaultNoise(p * 0.8 + drift) + 0.35 * VaultNoise(p * 2.6 - drift * 1.8);
                return lerp(1, 0.25 + 1.5 * n, _Dust);
            }

            float SunVisible(float3 p)
            {
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float4 c = TransformWorldToShadowCoord(p);
                if (BEYOND_SHADOW_FAR(c)) return 1;
                return SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c.xyz);
            #else
                return 1;
            #endif
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = normalize(i.positionWS - cam);
                // the view ray inside the box: slabs in object space, the parameter stays the world distance
                float4x4 w2o = GetWorldToObjectMatrix();
                float3 o = mul(w2o, float4(cam, 1)).xyz;
                float3 d = mul((float3x3)w2o, dir);
                float3 inv = 1.0 / d;
                float3 ta = (-0.5 - o) * inv, tb = (0.5 - o) * inv;
                float3 lo = min(ta, tb), hi = max(ta, tb);
                float tin = max(max(lo.x, lo.y), max(lo.z, 0));
                float tout = min(min(hi.x, hi.y), hi.z);
                // stop at whatever the camera sees there
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float hit = LinearEyeDepth(raw, _ZBufferParams) / max(dot(dir, fwd), 1e-4);
                // the surface the camera sees here and its normal (R1118: from the depth around it, DepthNormal)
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
                [loop] for (int s = 0; s < 96; s++)
                {
                    if (s >= n) break;
                    float3 p = cam + dir * (tin + (s + jitter) * stepLen);
                    float m = WindowLight(p);
                    if (m > 0.001) sum += m * SunVisible(p) * Dust(p);
                }
                float cosT = dot(_SunDir.xyz, -dir);
                float g = _G;
                float hg = (1 - g * g) / pow(abs(1 + g * g - 2 * g * cosT), 1.5);   // x 4 pi: an even spread would be 1
                float3 col = _SunColor.rgb * (sum * stepLen * _Density * hg);
                if (onSurface)
                {
                    float lit = WindowLight(surf - nrm * 0.02);
                    float nl = saturate(dot(nrm, -_SunDir.xyz));
                    if (nl > 0 && lit > 0.001)
                        col += _SunColor.rgb * (lit * nl * SunVisible(surf + nrm * 0.05) * _Surface);
                }
                return half4(col * _Intensity, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
