// The throne hall's light in the air (ThroneHallLighting; JY 2026-12-06: the light reference's glow and haze about the
// window, and the light shafts rolled back for the rest of the game allowed on this map). Drawn on a box round the
// hall's inside, back faces only, so it also works with the camera inside; per pixel the view ray is cut to the box
// and to the scene's depth, and two things are added up along it:
//   the window's glow   haze lit by the great window as a soft lamp: brightest about a point low in the window's
//                       middle, behind the throne, falling off as 1 / (1 + d^2 / r^2)^2 (taller than wide). The
//                       integral along the ray is worked out exactly, no steps: a halo that veils the window's
//                       tracery, its surround and the nearest columns, and is nothing on the stair and in the nave
//                       (a glow that fell off more slowly washed the whole stair pale; Unity pictures 12-06)
//   the sun's shafts    the sun through the window, ray-marched (the royal vault's way, RoyalVault/
//                       VaultWindowShafts.shader) inside the beam's own box: each step is traced back along the
//                       light onto the window's plane and tested against the window: a pointed arch (th_build.py
//                       end_wall), its six mullions and two transoms, and the two things that stand in the beam: the
//                       platform (the stair below its edge's shadow is out of the sun) and the throne's back. All of
//                       it is worked out, nothing is read from the sun's shadow map (the map's tracery made a sheet
//                       of shadow per bar: a dark line down the picture seen edge on, a dot pattern over the throne;
//                       Unity pictures 12-06). Streaks that run along the light break the beam into shafts; the light
//                       that came in low through the window (it lies over the stair and the throne, between the door
//                       and the goal) counts for less, so the goal keeps its colour.
// Henyey-Greenstein forward scattering for the shafts, slowly drifting dust. A pawn in the beam throws no shadow in
// the air (it does on the floor).
// Clear air about the camera: the air within _Clear metres counts for less the nearer it is (and the glow for less
// the nearer the camera stands to it). From the door the far end glows in its haze; at the stair's foot, where the
// camera looks straight up the beam, the stair and the throne keep their colour (without it the whole picture went
// pale there; Unity pictures 12-06).
Shader "ChessFight/Throne Hall Shafts"
{
    Properties
    {
        [HDR] _SunColor ("Shafts: colour", Color) = (1.35, 1.12, 0.8, 1)
        _Density ("Shafts: density", Float) = 0.0022
        _G ("Shafts: forward scattering g", Range(0, 0.95)) = 0.3
        _Steps ("Shafts: steps", Range(8, 64)) = 16
        _Dust ("Shafts: dust contrast", Range(0, 1)) = 0.5
        _Streaks ("Shafts: streaks along the light", Range(0, 1)) = 0.6
        _LowShare ("Shafts: share of the light that came in low", Range(0, 1)) = 0.4
        _Fade ("Shafts: fade with the distance from the window (per m)", Float) = 0.012
        _Clear ("Clear air about the camera (m)", Float) = 28
        [HDR] _HaloColor ("Glow: colour x density (per m)", Color) = (0.06, 0.05, 0.035, 1)
        _Intensity ("Strength (set every frame)", Float) = 1
        _DustSpeed ("Dust drift speed", Float) = 1.5
        [HideInInspector] _HaloAt ("Glow: its middle (world), its radius (m)", Vector) = (0, 13, 47, 6)
        [HideInInspector] _HaloUp ("Glow: up (world), how much wider than tall its fall-off is", Vector) = (0, 1, 0, 0.55)
        [HideInInspector] _WinCentre ("Middle of the window's sill (world)", Vector) = (0, 6.2, 48.7, 0)
        [HideInInspector] _WinRight ("Window right (world)", Vector) = (1, 0, 0, 0)
        [HideInInspector] _WinUp ("Window up (world)", Vector) = (0, 1, 0, 0)
        [HideInInspector] _WinNormal ("Window normal into the hall (world)", Vector) = (0, 0, -1, 0)
        [HideInInspector] _SunDir ("Way the light travels (world)", Vector) = (0.053, -0.5, -0.864, 0)
        [HideInInspector] _WinShape ("Clear half width, spring over the sill, arch radius (m), sun spread", Vector) = (5.53, 12.5, 9.04, 0.012)
        [HideInInspector] _WinBars ("Light width, bar half width, transom heights over the sill (m)", Vector) = (1.6714, 0.11, 6.5, 12.0)
        [HideInInspector] _Platform ("Platform: its edge's shadow and its top, over the sill (m)", Vector) = (4.41, -1, 0, 0)
        [HideInInspector] _Throne ("Throne back: half width, its shadow's top over the sill, its front before the window (m)", Vector) = (1.7, 6.0, 1.1, 0)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunColor, _HaloColor;
                float _Density, _G, _Steps, _Dust, _Streaks, _LowShare, _Fade, _Clear, _Intensity, _DustSpeed;
                float4 _HaloAt, _HaloUp;
                float4 _WinCentre, _WinRight, _WinUp, _WinNormal, _SunDir, _WinShape, _WinBars, _Platform, _Throne;
                float4x4 _BeamBox;      // world to the beam's box (a unit cube about its middle)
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

            // Where a ray is inside a unit cube about its middle (the parameter stays the world distance).
            float2 InBox(float4x4 toBox, float3 from, float3 dir)
            {
                float3 o = mul(toBox, float4(from, 1)).xyz;
                float3 d = mul((float3x3)toBox, dir);
                float3 inv = 1.0 / d;
                float3 ta = (-0.5 - o) * inv, tb = (0.5 - o) * inv;
                float3 lo = min(ta, tb), hi = max(ta, tb);
                return float2(max(max(lo.x, lo.y), max(lo.z, 0)), min(min(hi.x, hi.y), hi.z));
            }

            // 1 inside a band of half width h about 0, soft over `soft`; a band thinner than its penumbra dims.
            float Band(float x, float h, float soft)
            {
                return (1 - smoothstep(h - soft, h + soft, abs(x))) * saturate(h / max(soft, 1e-4));
            }

            float Hash2(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + 1.0), f.x), f.y);
            }

            // What a point in the hall gets of the sun through the window, 0 .. 1 and more (the streaks).
            float Lit(float3 p)
            {
                float3 rel = p - _WinCentre.xyz;
                float ahead = dot(rel, _WinNormal.xyz);              // how far into the hall
                float facing = dot(_SunDir.xyz, _WinNormal.xyz);
                if (ahead <= 0 || facing <= 1e-3) return 0;
                float k = ahead / facing;                            // back along the light to the window's plane
                float3 q = rel - _SunDir.xyz * k;
                float x = dot(q, _WinRight.xyz), y = dot(q, _WinUp.xyz);
                float hw = _WinShape.x, spring = _WinShape.y, radius = _WinShape.z;
                float soft = 0.05 + k * _WinShape.w;                 // the sun's disc: a wider penumbra further on
                float side = (1 - smoothstep(hw - soft, hw + soft, abs(x))) * smoothstep(-soft, soft, y);
                float arch = 1 - smoothstep(radius - soft, radius + soft, length(float2(abs(x) + radius - hw, y - spring)));
                float lit = y <= spring ? side : arch;
                if (lit <= 0.001) return 0;
                // below the platform's top, only what passed over its edge
                if (dot(rel, _WinUp.xyz) < _Platform.y)
                    lit *= smoothstep(_Platform.x - soft, _Platform.x + soft, y);
                // the mullions and the transoms
                [unroll] for (int b = 0; b < 3; b++)
                    lit *= 1 - Band(abs(x) - _WinBars.x * (b + 0.5), _WinBars.y, soft);
                lit *= 1 - Band(y - _WinBars.z, _WinBars.y, soft);
                lit *= 1 - Band(y - _WinBars.w, _WinBars.y, soft);
                // the throne's back, for what is past it
                float past = k - _Throne.z / facing;
                if (past > 0)
                {
                    float st = 0.05 + past * _WinShape.w;
                    lit *= 1 - (1 - smoothstep(_Throne.x - st, _Throne.x + st, abs(x))) * (1 - smoothstep(_Throne.y - st, _Throne.y + st, y));
                }
                // shafts: a pattern on the window's plane, the same all the way down a ray of light
                float streak = Noise2(float2(x * 0.9, y * 0.45)) * 0.65 + Noise2(float2(x * 2.3 + 7.1, y * 1.1 + 3.7)) * 0.35;
                lit *= lerp(1, 0.2 + 1.6 * streak, _Streaks);
                lit *= lerp(_LowShare, 1, smoothstep(2.0, 9.0, y));
                return lit * exp(-k * _Fade);
            }

            // Dust in the air: slow drifting value noise, about 1 on average, broad (a step is three metres).
            float HallHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1) * 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float HallNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(HallHash(i), HallHash(i + float3(1, 0, 0)), f.x), lerp(HallHash(i + float3(0, 1, 0)), HallHash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(HallHash(i + float3(0, 0, 1)), HallHash(i + float3(1, 0, 1)), f.x), lerp(HallHash(i + float3(0, 1, 1)), HallHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Dust(float3 p)
            {
                float3 drift = float3(0.04, 0.09, 0.03) * (_Time.y * _DustSpeed);
                return lerp(1, 0.25 + 1.5 * HallNoise(p * 0.3 + drift), _Dust);
            }

            // The glow's integral up to t along the ray, over r^4: 1 / (a t^2 + 2 b t + c)^2 (the square of the
            // distance from the glow's middle, the height squeezed, plus r^2).
            float Halo(float a, float b, float c, float t)
            {
                float delta = max(a * c - b * b, 1e-6);
                float root = sqrt(delta);
                float u = a * t + b;
                return u / (2 * delta * (a * t * t + 2 * b * t + c)) + a * atan(u / root) / (2 * delta * root);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = normalize(i.positionWS - cam);
                // stop at whatever the camera sees there
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float hit = LinearEyeDepth(raw, _ZBufferParams) / max(dot(dir, fwd), 1e-4);
                float2 hall = InBox(GetWorldToObjectMatrix(), cam, dir);
                hall.y = min(hall.y, hit);
                if (hall.y <= hall.x) return 0;

                // the window's glow
                float3 up = _HaloUp.xyz;
                float squeeze = _HaloUp.w - 1;
                float3 o = cam - _HaloAt.xyz;
                o += up * (dot(o, up) * squeeze);
                float3 v = dir + up * (dot(dir, up) * squeeze);
                float r2 = _HaloAt.w * _HaloAt.w;
                float a = dot(v, v), b = dot(o, v), c = dot(o, o) + r2;
                float halo = r2 * r2 * (Halo(a, b, c, hall.y) - Halo(a, b, c, hall.x));
                float clear = max(_Clear, 0.01);
                float3 col = _HaloColor.rgb * (max(halo, 0) * smoothstep(clear * 0.25, clear, length(cam - _HaloAt.xyz)));

                // the sun's shafts, inside the beam's box
                float2 beam = InBox(_BeamBox, cam, dir);
                beam.x = max(beam.x, hall.x);
                beam.y = min(beam.y, hall.y);
                if (beam.y > beam.x && _Density > 0)
                {
                    int n = (int)_Steps;
                    float stepLen = (beam.y - beam.x) / n;
                    float jitter = InterleavedGradientNoise(i.positionCS.xy, 0);
                    float sum = 0;
                    [loop] for (int s = 0; s < 64; s++)
                    {
                        if (s >= n) break;
                        float t = beam.x + (s + jitter) * stepLen;
                        float3 p = cam + dir * t;
                        float m = Lit(p);
                        if (m > 0.001) sum += m * Dust(p) * smoothstep(0.0, clear, t);
                    }
                    float cosT = dot(_SunDir.xyz, -dir);
                    float g = _G;
                    float hg = (1 - g * g) / pow(abs(1 + g * g - 2 * g * cosT), 1.5);   // x 4 pi: an even spread would be 1
                    col += _SunColor.rgb * (sum * stepLen * _Density * hg);
                }
                return half4(col * _Intensity, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
