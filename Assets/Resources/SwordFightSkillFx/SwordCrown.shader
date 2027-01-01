// The queen's 왕관 검진 (2026-12-31, the reworked version SwordVariant.Trio; the user: "퀸 왕관 검진 이펙트를 실제 칼로 해서 금색
// 입혀주고 바닥 이펙트가 소드파이트 같은 느낌이아니야", then "칼이 바닥에 긁히면서 지나가야 해 그에따른 체스 바닥에 잔 금"): her own sword
// eight times over in gold, its point ground over the board, the groove and the fine cracks it leaves there.
// SwordFightSkillFx.QueenCrown.cs drives it (the king's counter, SwordFightSkillFx.KingCounter.cs, takes the shard, the light
// and the flash from here). A look is a keyword:
// CROWN_GOLD  - a real sword's model, gold all over (its own metres: y 0 at its origin .. _Size.x at its point), and a little
//               of a hologram ("칼에 약간 홀로그램 처리 했으면 좋겠어"): seen through a little, fine lines running along it, its
//               outline lit, its colour turning with the view, a slip now and then (_Holo: how much; 0 none). Drawn twice, first
//               into the depth alone (_Mask 0), so that one sees through it and not into it. _Turn: not there yet, or eaten
//               away. _Heat: its point hot from the floor. The gold is a vector: it stays gold on the other side's screens,
//               where only the light on it turns red.
// CROWN_SCRAPE- what a point leaves behind it: a strip laid along its way (uv: m along, m across; uv1: when it was there on
//               _Clock, how far its cracks run, where in the picture it begins). _CrackTex: Tools/make-sword-crown-cracks.py.
// CROWN_STAB  - where a point went in: cracks out from it (a quad of half side _Size.x m; _Size.y how far they have run).
//               _CrackTex: the king's own (Tools/make-sword-decree-cracks.py), a hand wide.
// CROWN_GRIND - the sparks off a point on the floor (a quad facing the view, half side _Size.x m, the point half of that
//               under its middle). _Size.y -1..1: the way they are thrown across it. _Size.z: how hard.
// CROWN_FLOOR - on the floor, in metres (_Size.x: the quad's half side): how near an enemy may come, _Size.z, in eight strokes
//               of a blade, and a lane to _Size.w either side of _Half for every sword that is left as _Fill goes 0..1 (the
//               star), and the lanes as the swords go down them (_Turn: the life of that; 0 before).
// CROWN_BLADE - a splinter of light (vertex colour r 1). _Turn: broken up. _Heat: hot.
// CROWN_HALO  - a light (a quad facing the view, long along its y). _Heat: hot.
// CROWN_STAR  - where a sword strikes: four points and a ring (a quad facing the view). _Fill: its life.
// CROWN_TRAIL - what a moving blade leaves (uv.x 0 at the tail .. 1 at the blade, uv.y 0 at its guard .. 1 at its tip).
// _Show0/_Show1: how far each of the eight swords is there (0..1); _Wake0/_Wake1: how far each has turned on an enemy.
// The three colours are properties, so a foe's skill turns red on the other side's screens by itself (SkillTeamTint); the
// gold and the board's torn wood are vectors and stay.
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Crown"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.5, 1.24, 0.45, 1)
        [HDR] _Lip ("Hot", Color) = (1.7, 1.6, 1.25, 1)
        _Deep ("Deep (covering, so it shows on a light floor)", Color) = (0.45, 0.3, 0.05, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Fill ("Progress", Float) = 1
        _Turn ("Undone", Float) = 0
        _Heat ("Heat", Float) = 0
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Size ("Half side, ring, near, reach (m)", Vector) = (5.5, 1.1, 1.9, 5)
        _CrackTex ("Cracks (baked, linear)", 2D) = "black" {}
        _Gold ("The swords' gold", Vector) = (1.0, 0.70, 0.27, 1)
        _Foe ("A foe's: the swords red (R534)", Range(0, 1)) = 0
        _Wood ("The board, torn", Vector) = (0.68, 0.6, 0.5, 1)
        _Room ("The board (min x, min z, max x, max z)", Vector) = (-10000, -10000, 10000, 10000)
        _Close ("Closing", Range(0, 1)) = 0
        _Half ("A lane's half width (m)", Float) = 0.45
        _Show0 ("Swords 0-3", Vector) = (1, 1, 1, 1)
        _Show1 ("Swords 4-7", Vector) = (1, 1, 1, 1)
        _Wake0 ("Awake 0-3", Vector) = (0, 0, 0, 0)
        _Wake1 ("Awake 4-7", Vector) = (0, 0, 0, 0)
        _Write ("ZWrite", Float) = 0
        _Push ("Toward the eye (depth offset)", Float) = 0
        _Holo ("A hologram, how much", Range(0, 1)) = 0
        [Enum(None, 0, All, 15)] _Mask ("Written", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+13" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite [_Write]
        Offset [_Push], [_Push]
        ColorMask [_Mask]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local CROWN_BLADE CROWN_HALO CROWN_STAR CROWN_FLOOR CROWN_TRAIL CROWN_GOLD CROWN_SCRAPE CROWN_STAB CROWN_GRIND
            #include "UnityCG.cginc"

            sampler2D _CrackTex;
            float4 _CrackTex_TexelSize;
            float4 _Edge, _Lip, _Deep, _Size, _Show0, _Show1, _Wake0, _Wake1, _Gold, _Wood, _Room;
            float _Foe;
            float _Alpha, _Fill, _Turn, _Heat, _Clock, _Seed, _Half, _Close, _Holo;
            float4 _MainLightPosition;   // URP's

            static const float Pi = 3.14159265;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 more : TEXCOORD1;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 more : TEXCOORD3;
                float3 own : TEXCOORD4;      // in the mesh's own metres
                float4 color : COLOR;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
            #if defined(CROWN_GOLD)
                // Now and then a slice of it slips aside, for a frame or five.
                float beat = floor(_Clock * 12.0), at = Hash(float2(beat, _Seed)) * 1.2 - 0.15;
                float slip = step(0.86, Hash(float2(beat + 7.0, _Seed + 3.0))) * step(abs(v.vertex.y - at), 0.045);
                v.vertex.x += _Holo * slip * (Hash(float2(beat, _Seed + 9.0)) - 0.5) * 0.045;
            #endif
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-5);
                o.color = v.color;
                o.more = v.more;
                o.own = v.vertex.xyz;
                return o;
            }

            float Sq(float x) { return x * x; }

            // The light's own colour, deeper: on a light floor a pale gold only turns the picture white. (Its shape is what
            // covers there; the light is kept for lines.)
            float3 Rich() { return _Edge.rgb * _Edge.rgb / max(max(_Edge.r, max(_Edge.g, _Edge.b)), 1e-3); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // A line at x = at, w to either side, soft by aa.
            float Band(float x, float at, float w, float aa) { return 1.0 - smoothstep(w, w + aa, abs(x - at)); }

            float Of(float4 a, float4 b, float k)
            {
                float4 v = k < 3.5 ? a : b;
                float j = k < 3.5 ? k : k - 4.0;
                return j < 0.5 ? v.x : j < 1.5 ? v.y : j < 2.5 ? v.z : v.w;
            }

            float4 Blade(v2f i, float face)
            {
                float metal = i.color.r, x = i.uv.x, v = i.uv.y;
                // Made from the pommel up, a hot front running to the tip.
                float whole = saturate((v + 0.32) / 1.32);
                float front = _Fill * 1.06 - whole;
                clip(front);
                float making = 1.0 - step(0.999, _Fill);
                float hot = exp(-max(front, 0.0) / 0.045) * making;
                // Broken up: eaten out in flakes, their edges hot.
                float flake = Noise(float2(x * 2.2 + _Seed, v * 9.0 + _Seed * 1.7)) * 0.75 + 0.25 * Noise(float2(x * 6.0, v * 27.0 + _Seed));
                float eaten = flake - saturate(_Turn) * 1.05;
                float breaking = step(0.0005, _Turn);
                clip(lerp(1.0, eaten, breaking));
                hot += exp(-max(eaten, 0.0) / 0.06) * breaking;

                float3 n = normalize(i.normal) * (face >= 0.0 ? 1.0 : -1.0);
                float3 e = normalize(_WorldSpaceCameraPos - i.world + 1e-5), l = normalize(_MainLightPosition.xyz + float3(0.0, 1e-3, 0.0));
                float lit = saturate(dot(n, l) * 0.5 + 0.5);
                float rim = Sq(1.0 - saturate(abs(dot(n, e))));
                float glint = pow(saturate(dot(n, normalize(l + e))), 24.0);

                // The blade: honey glass, a white-hot line down its ridge, bright edges, a light running up it.
                float3 rich = Rich();
                float ridge = exp(-Sq(x / 0.11)) * smoothstep(-0.02, 0.07, v) * (1.0 - smoothstep(0.86, 1.0, v));
                float lip = exp(-Sq((abs(x) - 0.74) / 0.11));
                float outline = smoothstep(0.84, 0.94, abs(x)) * (1.0 - 0.6 * saturate(_Heat));
                float run = frac(v * 0.62 - _Clock * 0.5 + _Seed * 0.13);
                run = pow(run, 22.0) * (1.0 - smoothstep(0.97, 1.0, run));
                float3 blade = rich * lerp(0.16, 0.46, lit) + rich * (0.16 * rim + 0.42 * lip)
                    + _Lip.rgb * (0.50 * ridge + 0.10 * lip + 0.40 * run + 0.35 * glint);
                blade = lerp(blade, _Deep.rgb * 0.8, outline * 0.85);
                // The hilt: solid gold.
                float3 hilt = rich * lerp(0.10, 0.36, lit) + rich * 0.14 * rim + _Lip.rgb * 0.6 * glint;
                float3 col = lerp(hilt, blade, metal);
                col *= 1.0 + 0.25 * _Heat;
                col += _Lip.rgb * (hot * 0.8 + 0.03 * _Heat * metal);
                return float4(col, 1.0);
            }

            float4 Halo(v2f i)
            {
                float2 p = i.uv * 2.0 - 1.0;
                // Round the line of the blade: from a little under the middle to most of the way up.
                float2 q = float2(p.x, max(abs(p.y) - 0.56, 0.0) * 2.1);
                float d = length(q);
                float a = exp(-d * d * 7.5) * (1.0 - smoothstep(0.8, 1.0, max(abs(p.x), abs(p.y))));
                float core = exp(-d * d * 60.0);
                float breath = 0.88 + 0.12 * sin(_Clock * 3.1 + _Seed);
                float tint = a * breath * (0.24 + 0.16 * saturate(_Heat));
                float3 col = Rich() * (0.62 * tint + 0.05 * core * (1.0 + _Heat));
                return float4(col, tint);
            }

            float4 Star(v2f i)
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p), u = saturate(_Fill), left = 1.0 - u;
                float2 a = abs(p);
                float far = 1.0 + 2.6 * u;
                float s = exp(-a.y * (26.0 + 60.0 * u)) * exp(-a.x * 3.0 * far) + exp(-a.x * (34.0 + 60.0 * u)) * exp(-a.y * 4.2 * far);
                float2 g = abs(float2(p.x + p.y, p.x - p.y)) * 0.7071;
                s += 0.55 * (exp(-g.x * 44.0) * exp(-g.y * 6.5 * far) + exp(-g.y * 44.0) * exp(-g.x * 6.5 * far));
                float heart = exp(-r * r * (26.0 + 90.0 * u));
                float at = 0.16 + 0.62 * (1.0 - left * left);
                float ring = exp(-Sq((r - at) / (0.045 * left + 0.008))) * left;
                float edge = 1.0 - smoothstep(0.82, 1.0, r);
                float light = (s * 1.1 + heart * 1.1) * Sq(left) * edge;
                float3 col = _Lip.rgb * light + Rich() * (light * 0.6 + ring * 0.75 * edge);
                return float4(col, saturate(light * 0.7 + ring * 0.8 * edge));
            }

            // ---------------------------------------------------------------- the swords

            // What polished gold sees round it: a light sky, a brighter band low in it, tall windows, a dark floor. Its own, so
            // the swords are gold in a dark hall and on a white board alike.
            float3 Around(float3 r, float3 sun)
            {
                float sky = lerp(0.045, 0.52, smoothstep(-0.10, 0.95, r.y));
                float low = exp(-Sq((r.y - 0.24) / 0.09)) * 0.62;
                float turn = atan2(r.z, r.x);
                float window = smoothstep(0.35, 0.8, sin(turn * 3.0 + 0.6)) * smoothstep(0.02, 0.16, r.y) * (1.0 - smoothstep(0.55, 0.75, r.y));
                float s = saturate(dot(r, sun));
                float c = sky + low + 0.85 * window + 0.35 * pow(s, 10.0) + 2.6 * pow(s, 140.0);
                return c.xxx;
            }

            float4 Gold(v2f i, float face)
            {
                float y = i.own.y, tip = max(_Size.x, 0.1);
                // Coming, or going: eaten in flakes, their edges hot.
                float flake = Noise(float2(y * 17.0 + _Seed, (i.own.x + i.own.z) * 40.0)) * 0.7 + 0.3 * Noise(float2(y * 60.0, (i.own.x - i.own.z) * 110.0 + _Seed));
                float eaten = flake - saturate(_Turn) * 1.04;
                float going = step(0.0005, _Turn);
                clip(lerp(1.0, eaten, going));
                float hot = exp(-max(eaten, 0.0) / 0.055) * going;

                float3 n = normalize(i.normal) * (face >= 0.0 ? 1.0 : -1.0);
                // Brushed along the blade, a little.
                n = normalize(n + (Noise(float2((i.own.x + i.own.z * 0.7) * 520.0, y * 7.0)) - 0.5) * 0.07);
                float3 e = normalize(_WorldSpaceCameraPos - i.world + 1e-5), l = normalize(_MainLightPosition.xyz + float3(0.0, 1e-3, 0.0));
                // (A flat blade would show one spot of all that is round it: a little of a curve is made up along it.)
                float3 r = normalize(reflect(-e, n) + float3(0.0, 0.55, 0.0) * (y - 0.62) * smoothstep(0.2, 0.3, y));
                float face01 = saturate(dot(n, e)), rim = pow(1.0 - face01, 4.0);
                float3 f0 = lerp(_Gold.rgb, float3(0.96, 0.115, 0.075), _Foe);
                float seen = Around(r, l).r;
                // Gold on gold: what it reflects dimly is deeper than what it reflects brightly.
                float3 body = lerp(f0 * f0 * float3(1.0, 0.86, 0.62), f0, saturate(seen * 1.25)) * seen;
                float wrap = saturate(dot(n, l) * 0.5 + 0.5);
                float3 col = body * 1.30 + f0 * f0 * 0.20 * wrap + lerp(f0, 1.0, 0.45) * rim * seen * 0.9;
                // Under the guard it is darker work; the blade is the bright part.
                float steel = smoothstep(0.17, 0.25, y);
                col = col * lerp(0.80, 1.06, steel) + f0 * 0.16 * steel;
                // The light it stands in, from below and along its outline.
                float down = max(tip - y, 0.0);   // from its point
                col += _Edge.rgb * (0.34 * rim + 0.16 * saturate(-n.y) * (1.0 - smoothstep(0.0, 0.9, down)));
                // Its point, hot: awake, or from the floor.
                float point_ = saturate(_Heat) * exp(-down / 0.075);
                col = lerp(col, _Edge.rgb * 0.95 + _Lip.rgb * 0.45 * point_, saturate(point_ * 1.1));
                col += _Edge.rgb * 0.22 * saturate(_Heat) * exp(-down / 0.30);
                col = min(col, 1.9);

                // A little of a hologram.
                float px = max(fwidth(y), 1e-5), fine = 0.017 * exp2(max(0.0, ceil(log2(px * 4.0 / 0.017))));
                float lines_ = smoothstep(0.12, 0.62, 0.5 + 0.5 * cos(2.0 * Pi * (y / fine - _Clock * 1.3)));
                float pass_ = exp(-Sq((frac(y * 0.55 - _Clock * 0.42 + _Seed) - 0.5) / 0.030));   // a brighter band going down it
                float outline = pow(1.0 - face01, 1.8);
                float3 turning = 0.5 + 0.5 * cos(2.0 * Pi * (face01 * 1.1 + y * 0.9 + _Clock * 0.16 + float3(0.0, 0.10, 0.45)));   // gold, rose, lilac
                turning = lerp(turning, float3(0.62 + 0.38 * turning.r, 0.13 * turning.g, 0.10 * turning.b), _Foe);
                float3 holo = col * lerp(1.0, 0.66 + 0.68 * turning, 0.62) * (0.66 + 0.50 * lines_);
                holo += _Edge.rgb * (0.42 * outline + 0.38 * pass_) + turning * (0.16 * outline + 0.04);
                holo *= 0.94 + 0.10 * Noise(float2(_Clock * 21.0, _Seed));
                float solid = saturate(0.62 + 0.42 * outline + 0.22 * lines_ + 0.12 * (1.0 - smoothstep(0.15, 0.25, y)) + 0.25 * pass_ + point_);
                col = lerp(col, holo * solid, _Holo);
                col += _Lip.rgb * hot * 0.9;
                return float4(col, lerp(1.0, solid, _Holo));
            }

            // ---------------------------------------------------------------- what they do to the board

            // A place on the cracked board. d: m to the nearest crack's edge, below 0 in it; hair 0..1; tip: a flake's tilt,
            // -1..1; lit: whether the crack's far wall is the lit one, -1..1; glow: the light down in the cracks.
            float4 Cracked(float d, float aa, float hair, float tip, float lit, float glow)
            {
                float in_ = 1.0 - smoothstep(-aa, aa, d);
                float lip = (1.0 - in_) * (1.0 - smoothstep(0.0004, 0.0036, d));
                float shade = (1.0 - in_) * exp(-max(d, 0.0) / 0.0075);
                float3 wood = _Wood.rgb;
                float3 col = wood * saturate(tip) * 0.26;
                float cover = saturate(-tip) * 0.42 + shade * 0.34 + hair * 0.55;
                cover = lerp(cover, 0.80, lip * 0.75);
                col = lerp(col, wood * (0.50 + 0.42 * lit), lip * 0.75);
                cover = lerp(cover, 0.96, in_);
                col = lerp(col, wood * 0.05, in_);
                col += _Edge.rgb * glow * (in_ * 1.1 + shade * 0.32 + hair * 0.25) + _Lip.rgb * in_ * saturate(glow - 0.6) * 0.8;
                return float4(col, saturate(cover));
            }

            float Lit(float2 uv, float2 across)
            {
                float2 e = float2(_CrackTex_TexelSize.x, 0.0), u = float2(0.0, _CrackTex_TexelSize.y);
                float2 g = float2(tex2D(_CrackTex, uv - e).r - tex2D(_CrackTex, uv + e).r, tex2D(_CrackTex, uv - u).r - tex2D(_CrackTex, uv + u).r);
                return -dot(normalize(g + 1e-5), across);
            }

            void OnBoard(float3 world)
            {
                clip(min(min(world.x - _Room.x, world.z - _Room.y), min(_Room.z - world.x, _Room.w - world.z)));
            }

            float4 Scrape(v2f i)
            {
                OnBoard(i.world);
                float a = i.uv.x, v = i.uv.y, age = _Clock - i.more.x, reach = i.more.y, from = i.more.z;
                clip(age);
                float3 side = normalize(i.normal), l = normalize(_MainLightPosition.xyz + float3(0.0, 1e-3, 0.0));
                float toward = dot(side, l);
                float px = max(length(fwidth(i.world.xz)) * 0.55, 1e-4);

                // The cracks: out of the groove as the point has gone by.
                float2 uv = float2(a / 1.6 + from, v / 0.8 + 0.5);
                float4 s = tex2D(_CrackTex, uv);
                float when = s.g * 0.5, grown = reach * (1.0 - exp(-age * 8.0)), behind = grown - when;
                float open = smoothstep(0.0, 0.03, behind) * (1.0 - _Close);
                float d = (0.5 - s.r) * 0.06 + 0.014 * (1.0 - open);
                float glow = exp(-when / 0.085) * (1.25 * exp(-age / 0.20) + 0.38 * exp(-age / 0.9)) + 1.1 * exp(-Sq(behind / 0.014)) * exp(-age / 0.22);
                float4 c = Cracked(d, min(px, 0.0032), s.b * open * saturate(0.0026 / px), (s.a - 0.5) * 2.0 * open, Lit(uv, float2(0.0, toward > 0.0 ? 1.0 : -1.0)) * saturate(abs(toward) * 1.6), glow * open);

                // The groove itself: cut to a V, its edges torn up.
                float wander = (Noise(float2(a * 11.0 + from * 40.0, 3.7)) - 0.5) * 0.006;
                float torn = Noise(float2(a * 75.0 + from * 90.0, v > 0.0 ? 2.3 : 8.1));
                float half_ = 0.0150 * (0.72 + 0.5 * Noise(float2(a * 19.0 + from * 31.0, 7.0)) + 0.5 * smoothstep(0.55, 0.9, torn));
                half_ *= smoothstep(-0.02, 0.05, age) * (1.0 - 0.9 * _Close);
                float x = (v - wander) / half_, dg = (abs(x) - 1.0) * half_;
                float groove = 1.0 - smoothstep(-min(px, 0.004), min(px, 0.004), dg);
                float3 wall = normalize(float3(0.0, 0.55, 0.0) - side * (x > 0.0 ? 1.0 : -1.0) * 0.85);
                float lit = saturate(dot(wall, l));
                float stria = 0.75 + 0.5 * Noise(float2(v * 700.0, a * 5.0 + from));
                float3 bare = _Wood.rgb * (0.10 + 0.62 * lit) * (0.30 + 0.70 * saturate(abs(x))) * stria;
                float burr = (1.0 - groove) * exp(-Sq((dg - 0.004) / 0.0035)) * (0.45 + 0.75 * torn) * (1.0 - _Close);
                float shine = 0.5 + 0.5 * (v > 0.0 ? toward : -toward);
                c.rgb = lerp(c.rgb, _Wood.rgb * (0.42 + 0.72 * shine), saturate(burr) * 0.85);
                c.a = lerp(c.a, 0.9, saturate(burr) * 0.85);
                // Gold rubbed off into it: white hot where the point is, an ember behind, a thin line of gold left.
                float hot = exp(-age / 0.10), ember = exp(-age / 0.55);
                float line_ = exp(-Sq(x / 0.62));
                c.rgb = lerp(c.rgb, bare, groove);
                c.a = lerp(c.a, 1.0, groove);
                float rubbed = smoothstep(0.55, 0.85, Noise(float2(a * 26.0 + from * 17.0, v * 160.0)));
                c.rgb += groove * line_ * (_Edge.rgb * (1.15 * hot + 0.60 * ember + 0.05 + 0.20 * rubbed) + _Lip.rgb * 0.95 * hot) * (1.0 - _Close);
                float spill = exp(-abs(v - wander) / 0.035) * (0.55 * hot + 0.14 * ember) * (1.0 - groove) * (1.0 - _Close);
                c.rgb += _Edge.rgb * spill;
                c.a = saturate(c.a + spill * 0.35);
                return c * (1.0 - smoothstep(0.55, 1.0, _Close));
            }

            float4 Stab(v2f i)
            {
                OnBoard(i.world);
                float k = _Size.x / 4.25;    // the picture's metres to these
                float2 p = (i.uv * 2.0 - 1.0) * _Size.x;
                float4 s = tex2D(_CrackTex, i.uv);
                float when = s.g * 4.6 * k, behind = _Size.y - when, r = length(p) / _Size.x;
                float open = smoothstep(0.0, 0.06, behind) * (1.0 - _Close);
                float d = (0.5 - s.r) * 0.2 * k + 0.012 * (1.0 - open) + 0.016 * smoothstep(0.62, 1.0, r);
                float px = max(length(fwidth(i.world.xz)) * 0.55, 1e-4);
                float glow = _Heat * exp(-when / 0.12) + saturate(_Heat) * exp(-Sq(behind / 0.03));
                float3 l = normalize(_MainLightPosition.xyz + float3(0.0, 1e-3, 0.0));
                float3 ax = normalize(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 ay = normalize(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float fade = 1.0 - smoothstep(0.7, 1.0, r);
                float4 c = Cracked(d, min(px, 0.0032), s.b * open * fade, (s.a - 0.5) * 2.0 * open * fade, Lit(i.uv, normalize(float2(dot(ax, l), dot(ay, l)) + 1e-4)), glow * open);
                return c * (1.0 - smoothstep(0.55, 1.0, _Close));
            }

            float4 Grind(v2f i)
            {
                float2 p = float2(i.uv.x * 2.0 - 1.0, i.uv.y * 2.0 - 0.5) * _Size.x;   // from the point, m
                float px = max(fwidth(p.x), 1e-4);
                float light = 0.0, soft = 0.0;
                for (int n = 0; n < 13; n++)
                {
                    float2 id = float2(n * 1.7 + 0.31, _Seed + 0.17);
                    float beat = _Clock * (2.9 + 2.2 * Hash(id)) + Hash(id + 3.1);
                    float u = frac(beat);
                    float2 one = float2(floor(beat) * 0.37 + n, _Seed + n * 0.73);   // each spark its own
                    float t = u * (0.16 + 0.16 * Hash(one + 1.0));
                    float2 v0 = float2(_Size.y * (1.1 + 2.3 * Hash(one + 2.0)) + (Hash(one + 4.0) - 0.5) * 1.5, 0.35 + 2.3 * Sq(Hash(one + 5.0)));
                    float t0 = max(t - 0.022, 0.0);
                    float2 b = v0 * t - float2(0.0, 4.9 * t * t), q = v0 * t0 - float2(0.0, 4.9 * t0 * t0);
                    b.y = abs(b.y); q.y = abs(q.y);
                    float2 w = b - q;
                    float h = saturate(dot(p - q, w) / max(dot(w, w), 1e-7));
                    float dist = length(p - q - w * h);
                    float alive = step(Hash(one + 7.0), _Size.z) * (1.0 - u) * (1.0 - u);
                    float wide = max(0.0022, px * 0.75);
                    light += alive * exp(-Sq(dist / wide)) * (0.35 + 0.65 * h);
                    soft += alive * exp(-dist / 0.018);
                }
                float at = length(p * float2(1.0, 1.25));
                float heart = (exp(-Sq(at / 0.020)) + 0.32 * exp(-at / 0.045)) * _Size.z * (0.75 + 0.25 * Noise(float2(_Clock * 38.0, _Seed)));
                light = min(light, 1.6);
                float2 rim = abs(i.uv * 2.0 - 1.0);
                float in_ = 1.0 - smoothstep(0.80, 1.0, max(rim.x, rim.y));
                float3 col = _Lip.rgb * (light * 0.95 + heart * 0.8) + _Edge.rgb * (light * 0.5 + soft * 0.16 + heart * 0.7);
                return float4(col, saturate(light * 0.8 + soft * 0.10 + heart * 0.5)) * in_;
            }

            float4 Floor(v2f i)
            {
                OnBoard(i.world);
                float2 p = (i.uv * 2.0 - 1.0) * _Size.x;   // metres; +y the way of sword 0, the others round toward -x
                float r = length(p), ang = atan2(p.y, p.x);
                float aa = max(fwidth(r), 1e-3);
                float nearR = _Size.z, reach = _Size.w;
                float flying = step(1e-4, _Turn), life = saturate(_Turn), star = saturate(_Fill), here = 1.0 - flying;

                // Which sword's eighth this is, and how far off its ray.
                float turn = (ang - Pi * 0.5) / (Pi * 0.25);
                float k = floor(turn + 0.5), off = turn - k;   // -0.5..0.5 of an eighth
                k = k - 8.0 * floor(k / 8.0);
                float there = Of(_Show0, _Show1, k), awake = Of(_Wake0, _Wake1, k);
                float light = 0.0, hot = 0.0, cover = 0.0;

                // How near an enemy may come: eight strokes of a blade, each begun broad and drawn out to nothing, their outer
                // edges on the circle itself. The one whose sword has turned on somebody is broader and bright.
                float s = saturate(off + 0.5);             // 0 where the stroke ends .. 1 where the blade came down
                float body = pow(s, 1.35) * (1.0 - smoothstep(0.955, 1.0, s));
                float thick = (0.085 + 0.075 * awake) * body + 0.003;
                float in_ = nearR - r;                     // m inside the circle
                float deep = saturate(in_ / max(thick, 1e-3));   // 0 at its edge .. 1 at its back
                float stroke = smoothstep(-aa, aa * 0.3, in_) * (1.0 - smoothstep(thick - aa, thick + aa, in_));
                // Drawn out of hairs, as a blade's own trail is: whole at its edge, thinning to its back and its tail.
                float hairs = Noise(float2(in_ * 190.0 + k * 13.0, turn * 2.2 + k * 7.0)) * 0.65 + 0.35 * Noise(float2(in_ * 420.0, turn * 5.0));
                float silk = smoothstep(0.0, 0.35, hairs + 0.75 * (1.0 - deep) + 0.55 * s - 0.62);
                float edge = Band(in_, 0.006, 0.0045 * (0.35 + body), aa) * smoothstep(0.10, 0.55, s) * (1.0 - smoothstep(0.965, 1.0, s));
                // (Between two strokes the circle goes on as a scratch.)
                float scratch = Band(in_, 0.004, 0.0012, aa) * smoothstep(0.30, 0.55, Noise(float2(turn * 23.0, 4.0))) * 0.45;
                float calm = here * (0.30 + 0.70 * max(there, awake)) * (1.0 - 0.6 * star);
                light += calm * (stroke * silk * (0.26 + 0.34 * body + 0.26 * awake) * (1.0 - 0.45 * deep) + edge * (0.55 + 0.6 * awake) + scratch * 0.5);
                hot += calm * (edge * (0.06 + 0.24 * awake) + stroke * silk * 0.03 * awake);
                cover += calm * (stroke * silk * (0.88 - 0.35 * deep) + edge + scratch);

                // The lanes: as wide and as long as the swords strike. Two cuts run out over the board, a sheen as a blade's
                // between them; they burn off as the swords go down them.
                float2 onRay = float2(sin(off * Pi * 0.25), cos(off * Pi * 0.25)) * r;   // across, along its ray
                float len = lerp(reach * (1.0 - Sq(1.0 - star)), reach, flying);
                float along = onRay.y, across = abs(onRay.x);
                float shown = lerp(step(1e-3, star), 1.0, flying);
                float room = there * shown * smoothstep(1.25, 1.75, along) * (1.0 - smoothstep(len - aa, len + aa, along)) * (1.0 - smoothstep(_Half - aa * 0.5, _Half + aa * 0.5, across));
                float lead = exp(-max(len - along, 0.0) / 0.55) * here;       // the cut's own front
                float rough = Noise(float2(along * 34.0 + k * 9.0, onRay.x > 0.0 ? 1.7 : 6.3));
                float cut = Band(across, _Half - 0.009, 0.0020 + 0.0036 * rough + 0.0060 * lead, aa) * (0.62 + 0.38 * smoothstep(0.25, 0.5, rough));
                float end = Band(along, reach - 0.009, 0.0045, aa) * smoothstep(0.97, 1.0, max(star, flying));
                // Between them the flat of a blade: a ridge down its middle, brushed, a light running out along it.
                float ridge = Band(across, 0.0, 0.0030, aa);
                float brushed = 0.55 + 0.45 * Noise(float2(onRay.x * 150.0 + k * 5.0, along * 1.6));
                float sheen = pow(saturate(1.0 - across / _Half), 2.2) * brushed;
                float sweep = exp(-Sq((along - lerp(1.2, reach + 0.6, frac(_Clock * 1.7))) / 0.22)) * here;
                float gone = lerp(1.0, Sq(1.0 - life), flying);
                light += room * gone * ((cut + end) * (0.62 + 0.6 * lead) + ridge * (0.45 + 0.5 * sweep) * here + sheen * (0.05 + 0.20 * sweep + 0.22 * lead + 0.16 * flying));
                hot += room * gone * ((cut + end) * (0.10 + 0.5 * lead) + ridge * 0.25 * sweep);
                cover += room * gone * ((cut + end) * 0.95 + ridge * 0.6 * here + sheen * (0.16 + 0.16 * sweep + 0.22 * lead) + 0.07);

                cover = saturate(cover);
                float3 col = Rich() * light + _Lip.rgb * hot + _Deep.rgb * cover * 0.22;
                return float4(col, cover);
            }

            float4 Trail(v2f i)
            {
                float x = saturate(i.uv.x), y = i.uv.y;
                float body = pow(x, 1.4);
                float silk = 0.5 * Noise(float2(y * 13.0 + _Seed, x * 2.0)) + 0.5 * Noise(float2(y * 47.0 + _Seed, x * 3.1));
                float tip = smoothstep(0.35, 0.96, y) * (1.0 - smoothstep(0.985, 1.0, y));
                float in_ = smoothstep(0.0, 0.55, y) * (1.0 - smoothstep(0.97, 1.0, y));
                float cover = body * in_ * lerp(smoothstep(0.30, 0.75, silk), 1.0, 0.55 * tip) * (0.34 + 0.40 * tip);
                float edge = body * exp(-Sq((y - 0.93) / 0.045));
                float3 col = lerp(_Deep.rgb, Rich(), 0.16 + 0.34 * x + 0.14 * tip) * cover + Rich() * edge * 0.30 + _Lip.rgb * edge * 0.28 * x;
                return float4(col, saturate(cover + edge * 0.6)) * i.color.a;
            }

            float4 frag(v2f i, float face : VFACE) : SV_Target
            {
                float4 c;
            #if defined(CROWN_HALO)
                c = Halo(i);
            #elif defined(CROWN_STAR)
                c = Star(i);
            #elif defined(CROWN_GOLD)
                c = Gold(i, face);
            #elif defined(CROWN_SCRAPE)
                c = Scrape(i);
            #elif defined(CROWN_STAB)
                c = Stab(i);
            #elif defined(CROWN_GRIND)
                c = Grind(i);
            #elif defined(CROWN_FLOOR)
                c = Floor(i);
            #elif defined(CROWN_TRAIL)
                c = Trail(i);
            #else
                c = Blade(i, face);
            #endif
                return max(c, 0.0) * saturate(_Alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
