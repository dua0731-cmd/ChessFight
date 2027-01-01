// Sword Fight, the knight's 달빛 행마 (R1229, the reworked version SwordVariant.Trio; the user, 2026-12-31: "나이트 달빛 행마 이펙트
// 업그레이드 시켜줘 스킬 색은 나이트 기존 다른 스킬 색으로"): everything of it that is drawn. SwordFightSkillFx.KnightMoon.cs drives it.
// A keyword a look:
// MOON_PATH   - the way he went, on the floor: moonlight on dark water, exactly as wide as the cut (_Path: its corners x, z, metres
//               along; _Count of them; _Front: metres drawn; _Fill 0..1: the time to the cut; _Cut: s since it, below 0 before it;
//               _Reach: half its width in metres). What is left of it afterwards is a groove that cools.
// MOON_SHEET  - the cut: blades of light standing up out of the groove (uv.x metres along, uv.y 0..1 up).
// MOON_GHOST  - himself where he was, half in the moon's light (_Way: where it comes from; _Kind 0 whole, 1 over the cut of _Plane, -1
//               under it; _Back: eaten away).
// MOON_DISC   - the moon that fills while the path waits and is cut in two with it (_Fill: how much of it is lit; _Cut: how far apart).
// MOON_RIBBON - his leap in the air, a horse's mane of light (uv.x 0 tail .. 1 head, uv.y -1..1; _Front: drawn up to; _Back: eaten).
// MOON_SLASH  - the crescent on one who was struck (_Front, _Back).
// MOON_NIGHT  - the screen while time seems to run slowly: the edges dim, drawn outward, the colours gone to moonlight (_Power). On a quad
//               before the eye, under every effect.
// Nothing is brighter than _Top (a bloom spreads what is: PITFALLS 247). Colours are properties: SkillTeamTint reddens a foe's.
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Moon"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.05, 0.55, 0.14, 1)
        [HDR] _Lip ("Hot", Color) = (1.5, 1.05, 0.6, 1)
        _Deep ("Shadow", Color) = (0.012, 0.006, 0.002, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Kind ("Kind", Float) = 0
        _Fill ("Fill", Float) = 0
        _Reach ("Half the path (m)", Float) = 0.5
        _Front ("Front", Float) = 0
        _Back ("Back", Float) = 0
        _Cut ("Since the cut (s)", Float) = -1
        _Total ("The path (m)", Float) = 1
        _Count ("Corners", Float) = 0
        _Power ("The night on", Float) = 0
        _Plane ("The cut through a figure", Vector) = (0, 1, 0, 0)
        _Way ("Where the light comes from", Vector) = (0, 0.4, 1, 0)
        _Room ("The board (min x, min z, max x, max z)", Vector) = (-10000, -10000, 10000, 10000)
        _Top ("Never brighter than", Float) = 2.6
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+12" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest [_ZTest]
        Cull [_Cull]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local MOON_PATH MOON_SHEET MOON_GHOST MOON_DISC MOON_RIBBON MOON_SLASH MOON_NIGHT
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep, _Room, _Plane, _Way;
            float _Alpha, _Clock, _Seed, _Kind, _Fill, _Reach, _Front, _Back, _Cut, _Total, _Count, _Power, _Top;
            float4 _Path[8];
            sampler2D _CameraOpaqueTexture;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 screen : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            float Sq(float x) { return x * x; }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Cloud(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.13 + 7.7) * 0.30 + Noise(p * 4.31 + 3.1) * 0.15; }

            float4 Out(float3 col, float cover)
            {
                float a = saturate(_Alpha);
                return float4(min(max(col, 0.0), _Top) * a, saturate(cover) * a);
            }

            // What hangs in the air is not drawn in the eye's face.
            float Clear(float3 world) { return smoothstep(0.9, 2.3, length(_WorldSpaceCameraPos - world)); }

            // The moon's lit part, waxing: 1 where it is lit. p: its disc is 1; lit: 0 new .. 1 full.
            float Lit(float2 p, float lit, float soft)
            {
                float edge = (1.0 - 2.0 * lit) * sqrt(saturate(1.0 - p.y * p.y));
                return smoothstep(edge - soft, edge + soft, p.x);
            }

            // How long since the cut passed here: it runs from where he set out to where he stands.
            float Since(float along) { return _Cut < 0.0 ? -1.0 : _Cut - 0.10 * saturate(along / max(_Total, 0.1)); }

            float4 PathLook(v2f i)
            {
                clip(min(min(i.world.x - _Room.x, i.world.z - _Room.y), min(_Room.z - i.world.x, _Room.w - i.world.z)));   // on the board only
                float2 p = i.world.xz;
                // The nearest of its legs, as far as it is drawn: the same distance the cut is judged by.
                float d = 1000.0, along = 0.0, side = 0.0;
                float2 way = float2(0.0, 1.0);
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float4 a = _Path[k], b = _Path[k + 1];
                    float len = max(b.z - a.z, 1e-3), drawn = saturate((_Front - a.z) / len);
                    float2 ab = (b.xy - a.xy) * drawn;
                    float t = saturate(dot(p - a.xy, ab) / max(dot(ab, ab), 1e-6));
                    float2 off = p - a.xy - ab * t;
                    float far = length(off) + (k + 1.5 > _Count || drawn <= 0.0 ? 1000.0 : 0.0);
                    if (far < d)
                    {
                        d = far;
                        along = a.z + len * drawn * t;
                        way = (b.xy - a.xy) / len;
                        side = way.x * (p.y - a.y) - way.y * (p.x - a.x);
                    }
                }
                clip(_Reach + 0.14 - d);
                float w = fwidth(d) + 1e-4, since = Since(along);
                float gone = since < 0.0 ? 0.0 : smoothstep(0.02, 0.30, since);
                float inside = 1.0 - smoothstep(_Reach - w, _Reach + w, d);
                float hush = saturate(_Fill);

                // Dark water with the moon on it: low waves lying across his way (_Way), their backs catching the light.
                float2 to = _Way.xz / max(length(_Way.xz), 1e-3);
                float far = dot(p, to), wide = dot(p, float2(to.y, -to.x)), middle = exp(-Sq(d / (_Reach * 0.52)));
                float bend = Noise(float2(wide * 1.7 + _Seed, far * 1.2 + _Clock * 0.12)) + Noise(float2(wide * 4.6 - _Clock * 0.15, far * 3.1 + _Seed)) * 0.42;
                float chop = Noise(float2(wide * 3.9 - _Clock * 0.10, far * 9.0 + _Clock * 0.22)) * 0.7 + Noise(float2(wide * 7.7 + 5.0, far * 15.0 - _Clock * 0.3)) * 0.3;
                float wave = 0.5 + 0.5 * sin(far * 52.0 + bend * 8.0 + _Clock * 0.9), under = 0.5 + 0.5 * sin(far * 83.0 - bend * 10.0 - _Clock * 1.2 + wide * 1.2);
                float thin = saturate(1.0 - fwidth(far) * 14.0);   // too far off to tell the waves apart: only their mean
                float ripple = wave * (0.55 + 0.45 * under) * smoothstep(0.34, 0.66, chop);
                float glints = lerp(0.16, smoothstep(lerp(0.70, 0.26, middle), lerp(0.92, 0.62, middle), ripple), thin);
                float spark = smoothstep(0.70, 0.90, ripple) * middle * thin;
                float swell = smoothstep(0.30, 0.75, Cloud(float2(along * 1.6 + _Clock * 0.15, side * 1.3 + _Seed)));

                // Its edge is the cut's: a clear line, a thinner one inside it.
                float rim = exp(-Sq((d - _Reach + 0.016) / (0.013 + w * 0.6))), inner = exp(-Sq((d - _Reach + 0.066) / (0.006 + w * 0.5)));
                float outer = exp(-max(d - _Reach, 0.0) / 0.035) * step(_Reach, d);
                // Drawn on by him: hot where he has just been.
                float head = exp(-max(_Front - along, 0.0) / 0.32) * step(_Front, _Total - 0.01);

                // Where the blade will go: a hair, brighter and brighter.
                float hair = 1.0 - smoothstep(0.003 + 0.007 * hush, 0.006 + 0.010 * hush + w, d);
                float closing = exp(-Sq((d - _Reach * (1.0 - 0.94 * hush * hush)) / 0.020)) * hush;

                // A moon where each move came down: new, half, all but full.
                float moon = 0.0, moonDark = 0.0;
                [unroll] for (int m = 0; m < 3; m++)
                {
                    float4 at = _Path[m * 2 + 2];
                    float2 q = (p - at.xy) / 0.31;
                    float r = length(q), there = step(at.z - 0.05, _Front) * step(m * 2.0 + 2.5, _Count);
                    float2 lean = float2(q.x * 0.94 + q.y * 0.34, q.y * 0.94 - q.x * 0.34);
                    float disc = (1.0 - smoothstep(1.0 - w * 3.0, 1.0, r)) * there;
                    moon += disc * Lit(lean, 0.20 + 0.32 * m, 0.03) * (0.72 + 0.28 * Cloud(q * 2.4 + m * 7.0)) + exp(-Sq((r - 1.0) / 0.05)) * 0.35 * there;
                    moonDark = max(moonDark, disc);
                }

                float live = inside * (1.0 - gone);
                float pool = live * (0.70 + 0.12 * swell);
                float3 col = _Deep.rgb * pool;
                col += _Edge.rgb * live * (1.0 - moonDark * 0.8) * (glints * (0.20 + 0.26 * middle) + 0.045 + swell * 0.050 + head * 0.45);
                col += _Lip.rgb * live * (1.0 - moonDark) * (spark * 0.34 + hair * (0.10 + 0.70 * hush * hush) + head * middle * 0.25);
                col += _Edge.rgb * live * closing * 0.40;
                col += (_Edge.rgb * 0.40 + _Lip.rgb * 0.10) * moon * live;
                col += (_Edge.rgb * (rim * 0.80 + inner * 0.26 + outer * 0.16) + _Lip.rgb * rim * 0.12) * (1.0 - gone);
                float cover = pool + rim * 0.25 * (1.0 - gone);

                if (since >= 0.0)
                {
                    // Cut: the light goes through it from end to end, the water runs out, the groove stays.
                    float flash = exp(-since / 0.075), open = 0.014 + 0.085 * exp(-since / 0.045);
                    col += (_Lip.rgb * 1.10 * exp(-Sq(d / open)) + _Edge.rgb * inside * (0.16 + 0.34 * exp(-d / 0.14))) * flash;
                    float grit = Noise(p * 38.0 + _Seed) * 0.6 + Noise(p * 90.0) * 0.4;
                    float s = d - 0.026 + (grit - 0.5) * 0.026;
                    float cut = 1.0 - smoothstep(-0.006, 0.006, s), hot = exp(-since / 0.42);
                    float ember = cut * smoothstep(0.25, 0.75, grit + hot * 0.35) * hot;
                    float soot = exp(-max(s, 0.0) / 0.06) * smoothstep(0.25, 0.7, grit) * saturate(since / 0.1);
                    float stay = 1.0 - smoothstep(1.25, 2.1, since);
                    col = lerp(col, _Deep.rgb * 0.5, cut * stay * 0.9 * saturate(since / 0.12));
                    col += (_Edge.rgb * (ember * 1.0 + exp(-max(s, 0.0) / 0.045) * hot * 0.24) + _Lip.rgb * ember * hot * 0.55) * stay;
                    cover = max(cover, (cut * 0.84 + soot * 0.34) * stay);
                }
                return Out(col, cover);
            }

            float4 Sheet(v2f i)
            {
                float along = i.uv.x, m = i.uv.y * 1.75, since = Since(along);
                clip(since);
                // Light thrown up out of the cut: thin blades of every height, leaning the way it ran, each with one hard edge.
                float hard = 0.0, soft = 0.0, hot = 0.0, off = smoothstep(0.12, 0.40, since);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float each = (along - m * (0.20 + 0.07 * k)) * (1.35 + 1.55 * k) + _Seed + k * 17.3, id = floor(each);
                    float who = Hash(float2(id, k * 3.1 + 1.7)), also = Hash(float2(id * 1.7 + 4.1, k + 0.3));
                    float tall = (0.34 + 1.38 * pow(who, 1.5)) * (1.0 - 0.20 * k), up = 1.0 - pow(1.0 - saturate(since / (0.07 + 0.07 * also)), 3.0);
                    float y = m / max(tall * up, 0.02), half_ = lerp(0.12, 0.27, also) * saturate(1.0 - y);
                    float s = frac(each) - lerp(0.30, 0.70, Hash(float2(id * 2.3, k + 9.0)));
                    // It leaves the floor again, from its foot up, and thins.
                    float there = step(y, 1.0) * smoothstep(off * 1.15 - 0.16, off * 1.15 + 0.02, y + 0.001) * step(who * 0.55 + 0.05, 1.0 - off * 0.45);
                    float body = there * smoothstep(half_, half_ * 0.55, abs(s)) * step(1e-3, half_);
                    float edge = there * exp(-abs(s - half_ * 0.62) / 0.012) * step(abs(s), half_);
                    soft = max(soft, body * (1.0 - 0.55 * y));
                    hard = max(hard, edge * (1.0 - 0.4 * y));
                    hot = max(hot, edge * smoothstep(0.5, 0.0, y));
                }
                float streak = Noise(float2(along * 31.0, m * 1.4 - _Clock * 6.0)) * 0.6 + Noise(float2(along * 70.0, m * 2.6 - _Clock * 9.0)) * 0.4;
                float glow = exp(-m / (0.05 + 0.20 * streak * streak)) * (1.0 - smoothstep(0.03, 0.26, since));
                float k_ = (1.0 - smoothstep(0.26, 0.46, since)) * Clear(i.world);
                float3 col = _Edge.rgb * (soft * (0.20 + 0.52 * streak) + hard * 0.80 + glow * 0.55) + _Lip.rgb * (hot * 0.60 + soft * exp(-since / 0.05) * 0.30 + glow * exp(-m / 0.05) * 0.40);
                return Out(col * k_, (soft * 0.24 + hard * 0.25) * k_);
            }

            float4 Ghost(v2f i)
            {
                float over = dot(_Plane.xyz, i.world) + _Plane.w;
                if (abs(_Kind) > 0.5) clip(over * _Kind);
                float3 n = i.normal / max(length(i.normal), 1e-4), e = _WorldSpaceCameraPos - i.world;
                float3 to = e / max(length(e), 1e-4), from = normalize(_Way.xyz + float3(0.0, 1e-4, 0.0));
                float f = saturate(dot(n, to)), rim = pow(1.0 - f, 2.4), lit = dot(n, from);
                // Half of him in the light, the other half night: a moon of his own shape.
                float day = smoothstep(-0.06, 0.34, lit), shape = saturate(lit * 0.6 + 0.4);
                float torn = Cloud(float2(i.world.x * 3.1 + i.world.z * 2.3 + _Seed, i.world.y * 3.6 - _Clock * 0.25));
                float eaten = smoothstep(_Back - 0.10, _Back + 0.10, torn + 0.10);
                float drift = smoothstep(0.55, 0.80, Noise(float2(i.world.y * 9.0 - _Clock * 0.5, torn * 4.0)));
                float edge = exp(-abs(over) / 0.022) * step(0.5, abs(_Kind));
                float k = eaten * Clear(i.world);
                float3 col = _Deep.rgb + _Edge.rgb * (day * (0.10 + 0.36 * shape * shape) + rim * (0.20 + 0.45 * day) + drift * 0.05) + _Lip.rgb * (rim * rim * day * 0.32 + edge * 0.8);
                return Out(col * k, (0.40 + 0.38 * day + rim * 0.12) * k);
            }

            float4 Disc(v2f i)
            {
                float2 p = (i.uv * 2.0 - 1.0) * 1.8;
                // Cut in two along a slant with the path: the halves slip along it, apart.
                float2 along = float2(0.8829, 0.4695), across = float2(-0.4695, 0.8829);
                float s = dot(p, across), open = max(_Cut, 0.0), half_ = s > 0.0 ? 1.0 : -1.0;
                p -= half_ * (across * open * 0.42 + along * open * 0.80);
                float past = dot(p, across) * half_;
                float mine = open > 0.0 ? smoothstep(-0.004, 0.010, past) : 1.0;
                float r = length(p), w = fwidth(r) + 1e-4;
                float disc = 1.0 - smoothstep(1.0 - w, 1.0 + w * 0.5, r);
                float2 q = float2(p.x * 0.94 + p.y * 0.34, p.y * 0.94 - p.x * 0.34);
                float lit = Lit(q, saturate(_Fill), 0.045);
                // Its seas and its craters, rounded off at the limb.
                float2 g = q * (1.0 + 0.22 * r * r);
                float sea = smoothstep(0.44, 0.60, Cloud(g * 1.35 + 3.7) + (Noise(g * 6.0 + 9.0) - 0.5) * 0.14), pock = Noise(g * 7.5 + 1.3) * 0.6 + Noise(g * 17.0) * 0.4;
                float pits = 0.0;
                [unroll] for (int c = 0; c < 2; c++)
                {
                    // A crater a cell: its far wall in the light, its near one dark.
                    float2 cell = g * (3.1 + 3.6 * c) + c * 5.3, at = floor(cell), in_ = frac(cell) - 0.5 - (float2(Hash(at + 1.7), Hash(at + 8.1)) - 0.5) * 0.44;
                    float size = lerp(0.08, 0.26, Sq(Hash(at + 3.3))), ring = length(in_) / size;
                    pits += (exp(-Sq((ring - 1.0) / 0.26)) * 0.5 - (1.0 - smoothstep(0.55, 1.0, ring)) * 0.32) * (0.65 + 0.8 * dot(in_ / size, float2(-0.7, 0.3))) * step(0.45, Hash(at + 6.1));
                }
                float ball = sqrt(saturate(1.0 - r * r));
                float face = (0.26 + 0.42 * ball) * (1.0 - 0.58 * sea) * (0.80 + 0.32 * pock) * (1.0 + 0.42 * pits);
                float limb = exp(-Sq((r - 0.985) / 0.018));
                float glow = exp(-max(r - 1.0, 0.0) / 0.065) * step(1.0, r) * (1.0 - smoothstep(1.10, 1.24, r)) * smoothstep(-0.5, 0.7, q.x + 2.0 * _Fill - 1.0);
                float rift = exp(-abs(past) / 0.030) * step(0.001, open) * disc;
                float3 col = (_Edge.rgb * lerp(float3(1.0, 1.0, 1.0), float3(1.0, 0.78, 0.55), sea) * face * 0.92 + _Lip.rgb * face * face * ball * 0.22) * lit * disc;
                col += _Edge.rgb * (disc * (1.0 - lit) * 0.035 + limb * lerp(0.14, 0.52, lit) + glow * 0.17);
                col += _Lip.rgb * (rift * 0.80 + limb * lit * 0.10);
                return Out(col * mine, (disc * lerp(0.40, 0.99, lit) + limb * 0.1) * mine);
            }

            float4 Ribbon(v2f i)
            {
                float x = saturate(i.uv.x);
                clip(_Front - x);
                // Pointed where it begins and where it ends, as a lock of hair is.
                float slim = pow(saturate(x / 0.42), 0.6) * pow(saturate((min(_Front, 1.0) - x) / 0.30), 0.7);
                float sway = (Noise(float2(x * 3.0 - _Clock * 0.7, _Seed)) - 0.5) * 0.5, q = i.uv.y / max(slim, 0.02) + sway * (1.0 - x);
                clip(1.0 - abs(q));
                float strand = Noise(float2(q * 6.5 + _Seed, x * 1.6 - _Clock * 0.25)), fine = Noise(float2(q * 17.0, x * 2.6 - _Clock * 0.35 + _Seed));
                float hairs = smoothstep(0.46, 0.80, strand * 0.62 + fine * 0.38), body = 1.0 - smoothstep(0.30, 1.0, abs(q));
                float eaten = smoothstep(_Back - 0.12, _Back + 0.12, fine * 0.45 + x * 0.55 + 0.001);
                float core = exp(-Sq(q / 0.10)), hot = exp(-(_Front - x) / 0.12) * step(_Front, 0.999);
                float k = smoothstep(0.0, 0.10, x) * eaten * Clear(i.world);
                float3 col = _Edge.rgb * (hairs * body * 0.46 + core * 0.30 + hot * body * 0.45) + _Lip.rgb * (core * 0.20 + hairs * hairs * body * 0.08 + hot * core * 0.4);
                return Out(col * k, body * (0.08 + 0.22 * hairs) * k);
            }

            float4 Slash(v2f i)
            {
                float2 p = i.uv * 2.0 - 1.0;
                // A thin moon: one disc with another taken out of it.
                float outer = length(p) - 0.90, taken = 0.865 - length(p - float2(0.20, 0.0));
                float d = max(outer, taken), w = fwidth(d) + 1e-4, u = saturate(0.5 - p.y / 1.8);
                clip(_Front - u);
                float body = 1.0 - smoothstep(-w, w, d);
                float streak = Noise(float2(u * 5.0 + _Seed, length(p) * 30.0)) * 0.6 + Noise(float2(u * 12.0, length(p) * 75.0)) * 0.4;
                float eaten = smoothstep(_Back - 0.08, _Back + 0.16, streak * 0.75 + (1.0 - u) * 0.25);
                float edge = exp(-Sq(outer / 0.022)) * step(p.x, 0.45), hot = exp(-(_Front - u) / 0.12);
                float3 col = _Edge.rgb * (body * (0.22 + 0.42 * streak) + edge * body * 0.8 + exp(-max(d, 0.0) / 0.05) * 0.10 * (1.0 - body)) + _Lip.rgb * body * (edge * 0.65 + hot * 0.5);
                eaten *= Clear(i.world);
                return Out(col * eaten, body * 0.42 * eaten);
            }

            float3 Behind(float2 uv) { return min(tex2Dlod(_CameraOpaqueTexture, float4(uv, 0, 0)).rgb, 6.0); }

            float4 Night(v2f i)
            {
                float2 uv = i.screen.xy / i.screen.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (uv * 2.0 - 1.0) * float2(aspect, 1.0);
                float r = length(p / float2(aspect * 0.92, 1.0)), edge = smoothstep(0.42, 1.25, r);
                // Drawn out from the middle, as a thing that goes by slowly is.
                float2 out_ = (uv - 0.5) * 0.045 * edge;
                float3 c = Behind(uv) * 0.30 + Behind(uv - out_ * 0.35) * 0.26 + Behind(uv - out_ * 0.70) * 0.22 + Behind(uv - out_) * 0.22;
                float grey = dot(c, float3(0.30, 0.56, 0.14));
                // The night's own: not a wash of one colour over everything, the colours themselves gone quiet.
                float3 moon = grey * lerp(float3(0.86, 0.90, 1.00), float3(1.12, 0.96, 0.72), saturate(grey * 1.6));
                c = lerp(c, moon, 0.34 + 0.30 * edge) * (0.88 - 0.50 * edge);
                float a = saturate(_Power) * (0.62 + 0.38 * edge);
                return float4(c * a, a);
            }

            float4 frag(v2f i) : SV_Target
            {
            #if defined(MOON_SHEET)
                return Sheet(i);
            #elif defined(MOON_GHOST)
                return Ghost(i);
            #elif defined(MOON_DISC)
                return Disc(i);
            #elif defined(MOON_RIBBON)
                return Ribbon(i);
            #elif defined(MOON_SLASH)
                return Slash(i);
            #elif defined(MOON_NIGHT)
                return Night(i);
            #else
                return PathLook(i);
            #endif
            }
            ENDCG
        }
    }
}
