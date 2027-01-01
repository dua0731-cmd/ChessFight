// Sword Fight, the rook's 성채검 (R1229, the reworked version SwordVariant.Trio; the user: "룩 성채검 스킬은 칼이 커지고 파츠별로
// 장착되는 연출과 vfx를 더 멋있게 표현 해줘"): the light of it. The stones themselves are plain lit models (Resources/
// SwordFightSkillFx/RookKeep, made by Tools/make-sword-keep.py); SwordFightSkillFx.RookKeep.cs drives both. A keyword a look:
// KEEP_GLOW   - over a part of the keep: its windows and the mortar behind its stones lit from inside (uv1.y), the joint it
//               was driven into still hot (_Seam: how far up the blade, m), a light running up the blade (_Run), its outline
//               as it lands (_Heat), the burning edge where it comes out of the light or crumbles (_Cut, against the
//               picture's alpha: what the lit model is cut away by too).
// KEEP_GHOST  - the whole sword in lines of light: the plan it is built to (_Front: drawn up to here, _Back: built up to
//               here, m), and the pictures the sweep leaves behind (_Scan 0).
// KEEP_CORE   - the blade of light inside (uv.y 0 at the hand .. 1 at the point).
// KEEP_ARC    - what the sweep leaves in the air (uv.x 0..1 round from his right to his left, uv.y 0..1 out from him).
// KEEP_GROOVE - and on the floor: the line its point ground into the board, the soot out of it (the same uv).
// KEEP_RING   - a ring thrown out of a joint as it shuts (a quad; _Front 0..1).
// KEEP_STREAK - the light a part draws behind it (uv.x 0 at its tail .. 1 at its head, uv.y -1..1 across).
// Nothing here is brighter than _Top: a bloom spreads what is (PITFALLS 247). The colours are properties, so a foe's turn red
// on the other side's screens by itself (SkillTeamTint).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Keep"
{
    Properties
    {
        _MainTex ("Colour (alpha: the order it burns in)", 2D) = "white" {}
        [HDR] _Edge ("Light", Color) = (1.4, 0.85, 0.42, 1)
        [HDR] _Lip ("Hot", Color) = (1.7, 1.45, 1.1, 1)
        _Deep ("Deep", Color) = (0.24, 0.13, 0.06, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Clock ("Clock (s)", Float) = 0
        _Light ("Its windows", Float) = 0
        _Heat ("Hot", Float) = 0
        _Cut ("Burnt away", Range(0, 1.01)) = 0
        _Burn ("Light on the burning edge", Range(0, 1)) = 1
        _Seam ("Joint (m)", Float) = 0
        _SeamHeat ("Joint's heat", Float) = 0
        _Run ("Running light (m)", Float) = -9
        _RunHeat ("Its heat", Float) = 0
        _Front ("Front", Float) = 0
        _Back ("Back", Float) = 0
        _Scan ("Lines", Float) = 1
        _Seed ("Seed", Float) = 0
        _Room ("The board (min x, min z, max x, max z)", Vector) = (-10000, -10000, 10000, 10000)
        _Drift ("How far he walked as he swept (m); w: how far round it is", Vector) = (0, 0, 0, 1)
        _Top ("Never brighter than", Float) = 3
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+13" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local KEEP_GLOW KEEP_GHOST KEEP_CORE KEEP_ARC KEEP_GROOVE KEEP_RING KEEP_STREAK
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Edge, _Lip, _Deep, _Room, _Drift;
            float _Alpha, _Clock, _Light, _Heat, _Cut, _Burn, _Seam, _SeamHeat, _Run, _RunHeat, _Front, _Back, _Scan, _Seed, _Top;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 normal : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                #if defined(KEEP_ARC) || defined(KEEP_GROOVE)
                // What the blade left stays where he was as it went by there.
                o.world.xz -= _Drift.xz * (1.0 - saturate(v.uv.x / max(_Drift.w, 1e-3)));
                #endif
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.uv1 = v.uv1;
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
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

            float Facing(v2f i)
            {
                float3 n = i.normal / max(length(i.normal), 1e-4);
                float3 e = _WorldSpaceCameraPos - i.world;
                return saturate(abs(dot(n, e / max(length(e), 1e-4))));
            }

            // Out: what it adds, how much of what is behind it hides.
            float4 Out(float3 col, float cover)
            {
                float a = saturate(_Alpha);
                return float4(min(max(col, 0.0), _Top) * a, saturate(cover) * a);
            }

            float4 Glow(v2f i)
            {
                float n = tex2D(_MainTex, i.uv).a;
                clip(n - _Cut);
                float h = i.uv1.x, lit = i.uv1.y;
                float burn = _Cut > 0.001 ? (1.0 - smoothstep(0.0, 0.075, n - _Cut)) * _Burn : 0.0;
                float flick = 0.86 + 0.14 * Noise(float2(h * 3.0 + _Seed, _Clock * 9.0));
                float seam = exp(-Sq((h - _Seam) / 0.055)) * _SeamHeat;
                float wide = exp(-Sq((h - _Seam) / 0.20)) * _SeamHeat;
                float run = exp(-Sq((h - _Run) / 0.16)) * _RunHeat;
                float rim = pow(1.0 - Facing(i), 3.0);
                float inside = lit * (_Light * flick + wide * 1.4 + run * 1.8);
                float3 col = _Edge.rgb * (inside + seam * 0.9 + wide * 0.16 + rim * _Heat + run * 0.35)
                    + _Lip.rgb * (inside * inside * 0.35 + seam * 0.5 + burn * burn * 0.55 + rim * _Heat * 0.3) + _Edge.rgb * burn * 0.75;
                return Out(col, burn * 0.6);
            }

            float4 Ghost(v2f i)
            {
                float h = i.uv1.x;
                float rim = pow(1.0 - Facing(i), 2.2);
                // The plan: courses drawn across it, a bright line where it is being drawn, nothing under what stands already.
                float shown = (1.0 - smoothstep(_Front - 0.02, _Front, h)) * smoothstep(_Back - 0.05, _Back + 0.15, h);
                float courses = smoothstep(0.86, 0.98, frac(h * 8.57 + 0.5)) * 0.5 + i.uv1.y * 0.35;
                float pen = exp(-Sq((h - _Front) / 0.07)) * step(h, _Front + 0.01);
                float keep = lerp(1.0, shown, _Scan);
                float shimmer = 0.8 + 0.2 * Noise(float2(h * 9.0 - _Clock * 6.0, _Seed));
                float3 col = _Edge.rgb * (rim * 0.75 + (courses * 0.35 + pen * 0.9) * _Scan) * shimmer + _Lip.rgb * (rim * rim * 0.25 + pen * 0.6 * _Scan);
                return Out(col * keep, rim * 0.10 * keep);
            }

            float4 Core(v2f i)
            {
                float v = i.uv.y;
                float f = Facing(i);
                float body = lerp(smoothstep(0.0, 0.9, f), f * f * 0.5, _Scan);   // _Scan 1: the soft air round it
                float rush = Noise(float2(i.uv.x * 6.0 + _Seed, v * 9.0 - _Clock * 5.0)) * 0.6 + Noise(float2(i.uv.x * 13.0, v * 24.0 - _Clock * 11.0)) * 0.4;
                float ends = smoothstep(0.0, 0.03, v) * (1.0 - smoothstep(0.90, 1.0, v));
                float a = body * ends * (0.55 + 0.75 * rush);
                float3 col = _Edge.rgb * a * (0.8 + _Heat) + _Lip.rgb * a * a * (1.0 - _Scan) * (0.34 + 0.45 * _Heat);
                return Out(col, a * 0.35 * (1.0 - _Scan));
            }

            float4 Arc(v2f i)
            {
                float u = i.uv.x, r = i.uv.y;
                float behind = _Front - u;
                clip(behind);
                float inner = smoothstep(0.10, 0.34, r) * (1.0 - smoothstep(0.985, 1.0, r));
                float tail = saturate(1.0 - behind / 0.62);
                // Drawn out along its way: fine across, long round.
                float streak = Noise(float2(u * 5.0 + _Seed, r * 46.0)) * 0.6 + Noise(float2(u * 13.0 - _Clock * 2.0, r * 118.0)) * 0.4;
                float eaten = smoothstep(_Back - 0.05, _Back + 0.22, streak + tail * 0.25);
                float edge = exp(-Sq((r - 0.965) / 0.022)), hot = exp(-behind / 0.045);
                float body = tail * tail * (0.16 + 0.84 * r * r) * smoothstep(0.30, 0.85, streak);
                float3 col = _Edge.rgb * (body * 0.95 + edge * tail * 0.9 + hot * 0.7) + _Lip.rgb * (body * body * 0.7 + edge * tail * 0.45 + hot * hot * 0.9);
                return Out(col * inner * eaten, inner * eaten * (body * 0.30 + hot * 0.25));
            }

            float4 Groove(v2f i)
            {
                clip(min(min(i.world.x - _Room.x, i.world.z - _Room.y), min(_Room.z - i.world.x, _Room.w - i.world.z)));
                float u = i.uv.x, r = i.uv.y;
                float behind = _Front - u;
                clip(behind);
                float grit = Noise(float2(u * 60.0, r * 90.0)) * 0.6 + Noise(float2(u * 150.0, r * 230.0)) * 0.4;
                float wander = (Noise(float2(u * 9.0, _Seed)) - 0.5) * 0.010;
                float d = abs(r - 0.935 - wander);
                float cutIn = 1.0 - smoothstep(0.004, 0.012 + 0.006 * grit, d);
                float soot = exp(-Sq(d / 0.045)) * smoothstep(0.35, 0.75, grit);
                // Scuffs across the half circle, thinner nearer him.
                float scuff = smoothstep(0.62, 0.92, Noise(float2(u * 3.0, r * 70.0))) * smoothstep(0.35, 0.9, r) * (1.0 - smoothstep(0.93, 0.95, r)) * 0.35;
                float ends = smoothstep(0.0, 0.03, u) * (1.0 - smoothstep(0.97, 1.0, u));
                float glow = exp(-behind / 0.5) * _Heat;
                float ember = cutIn * smoothstep(0.25, 0.7, grit);
                float3 col = _Edge.rgb * ember * glow * 1.3 + _Lip.rgb * Sq(ember) * glow * glow * 0.9 + _Edge.rgb * exp(-Sq(d / 0.07)) * glow * 0.16;
                return Out(col * ends, (cutIn * 0.72 + soot * 0.42 + scuff) * ends);
            }

            float4 Ring(v2f i)
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p), a = atan2(p.y, p.x);
                float at = lerp(0.30, 0.92, 1.0 - Sq(1.0 - _Front)), w = lerp(0.10, 0.015, _Front);
                float broken = 0.55 + 0.45 * Noise(float2(a * 5.0 + _Seed * 7.0, _Clock * 3.0));
                float ring = exp(-Sq((r - at) / w)) * broken;
                float rays = pow(saturate(Noise(float2(a * 9.0 + _Seed * 3.0, 1.7))), 3.0) * (1.0 - smoothstep(at * 0.4, at, r)) * smoothstep(0.12, 0.35, r);
                float fade = Sq(1.0 - _Front);
                float lit = (ring + rays * 0.8) * fade * (1.0 - smoothstep(0.92, 1.0, r));
                return Out(_Edge.rgb * lit * 1.1 + _Lip.rgb * lit * lit * 0.8, lit * 0.12);
            }

            float4 Streak(v2f i)
            {
                float x = saturate(i.uv.x), y = abs(i.uv.y);
                float wisp = 0.65 + 0.35 * Noise(float2(x * 7.0 - _Clock * 4.0, i.uv.y * 2.5 + _Seed));
                float a = exp(-y * y * 4.5) * (1.0 - smoothstep(0.75, 1.0, y)) * x * x * wisp;
                float core = exp(-y * y * 40.0) * x * x * x;
                return Out(_Edge.rgb * a * 0.9 + _Lip.rgb * core * 0.9, a * 0.10);
            }

            float4 frag(v2f i) : SV_Target
            {
            #if defined(KEEP_GHOST)
                return Ghost(i);
            #elif defined(KEEP_CORE)
                return Core(i);
            #elif defined(KEEP_ARC)
                return Arc(i);
            #elif defined(KEEP_GROOVE)
                return Groove(i);
            #elif defined(KEEP_RING)
                return Ring(i);
            #elif defined(KEEP_STREAK)
                return Streak(i);
            #else
                return Glow(i);
            #endif
            }
            ENDCG
        }
    }
}
