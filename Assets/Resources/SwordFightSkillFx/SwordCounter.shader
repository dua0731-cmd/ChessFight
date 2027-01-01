// The king's 왕의 반격 (2026-12-31, the reworked version SwordVariant.Trio; the user: "킹 왕의 반격 이펙트가 약간 밋밋해"): the shield he
// holds up, the board square he stands on, and the cut that gives the blow back. SwordFightSkillFx.KingCounter.cs drives it. A look is a
// keyword:
// COUNTER_FLOOR  - the one board square he stands on, to its border and no farther, in metres (_Size: the quad's half side and
//                  the square's); +y the side he faced. _Fill: how much of the guard is left (the track along the border).
//                  _Parts: how much of it is there, how far its lines have run out to the corners, and how far the cut has swept
//                  (0 its right end .. 1 its left). _Blow: the cut's glow cooling 0..1, the block's wave (its radius, m, and its
//                  strength). _Hit: the way of the cut in the square (xy) and half its arc (radians).
// COUNTER_SHIELD - the shield (uv.x -1..1 across, uv.y 0 its foot .. 1 its top; _Size.xy half its width and its height, m).
//                  _Fill: raised from its foot up. _Hit: where the blow met it (uv), seconds since, how hard. _Turn: broken up.
//                  _Blow.w: 1 = it holds (a skill's blow, 2026-12-31): it rings and does not split.
// COUNTER_ARC    - the cut, a crescent as wide as it strikes (uv.x 0 its right end .. 1 its left, uv.y 0 inside .. 1 its edge).
//                  _Fill: how far it has swept. _Turn: burnt away.
// COUNTER_STEEL  - light over his own sword (its mesh as it is drawn, its blade up its y: _Size.xy from its guard to its point).
//                  _Fill: how far up it has run. _Turn: flaked off.
// On a light floor light alone only turns the picture white: the shapes cover with deep gold, light is kept for the lines.
// The three colours are properties, so a foe's skill turns red on the other side's screens by itself (SkillTeamTint).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Counter"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.2, 0.88, 0.28, 1)
        [HDR] _Lip ("Hot", Color) = (1.5, 1.35, 0.9, 1)
        _Deep ("Deep (covering, so it shows on a light floor)", Color) = (0.25, 0.17, 0.05, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Fill ("Progress", Float) = 1
        _Turn ("Undone", Float) = 0
        _Heat ("Heat", Float) = 0
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Size ("Sizes (m)", Vector) = (1, 1, 0, 0)
        _Parts ("There, run out, front", Vector) = (1, 1, 0, 0)
        _Blow ("Cooling, wave radius, wave strength", Vector) = (0, 0, 0, 0)
        _Hit ("Blow on the shield (uv, s, strength); the cut's way and half arc", Vector) = (0, 0.5, 0, 0)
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
            #pragma multi_compile_local COUNTER_FLOOR COUNTER_SHIELD COUNTER_ARC COUNTER_STEEL
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep, _Size, _Parts, _Blow, _Hit;
            float _Alpha, _Fill, _Turn, _Heat, _Clock, _Seed;

            static const float Pi = 3.14159265;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
            #if defined(COUNTER_STEEL)
                o.uv = float2(v.vertex.x + v.vertex.z, (v.vertex.y - _Size.x) / max(_Size.y - _Size.x, 1e-4));
            #endif
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-5);
                o.color = v.color;
                return o;
            }

            float Sq(float x) { return x * x; }

            // His gold, an old one: most of the way to the light's colour squared, so it stays gold on white.
            float3 Gold()
            {
                float3 rich = _Edge.rgb * _Edge.rgb / max(max(_Edge.r, max(_Edge.g, _Edge.b)), 1e-3);
                return lerp(_Edge.rgb, rich, 0.70) * 0.88;
            }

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

            float Band(float x, float at, float w, float aa) { return 1.0 - smoothstep(w, w + aa, abs(x - at)); }

            // The king's cross, its arms broadening outward, L from its middle to an arm's end: how far inside its outline (m).
            float Cross(float2 q, float L)
            {
                q = abs(q);
                float2 a = q.x > q.y ? q : q.yx;
                float s = saturate(a.x / L);
                return min(L * (0.13 + 0.36 * pow(s, 1.7)) - a.y, L * (1.0 - 0.10 * Sq(a.y / (0.49 * L))) - a.x);
            }

            // Broken into pieces: how near a place is to the edge of its piece, and that piece's own number.
            float2 Pieces(float2 p)
            {
                float2 g = floor(p), f = frac(p);
                float near = 9.0, next = 9.0, id = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 o = float2(x, y);
                        float2 at = o + float2(Hash(g + o + 3.1), Hash(g + o + 17.7)) * 0.86 - f;
                        float d = dot(at, at);
                        if (d < near) { next = near; near = d; id = Hash(g + o + 7.9); }
                        else next = min(next, d);
                    }
                return float2(sqrt(next) - sqrt(near), id);
            }

            // The board square he stands on, its own border and nothing past it. +y: the side he faced as he raised his guard.
            float4 Ground(v2f i)
            {
                float2 p = (i.uv * 2.0 - 1.0) * _Size.x, q = abs(p);   // metres from its middle
                float h = _Size.y, m = max(max(q.x, q.y), 1e-4), d = h - m;   // d: in from its border
                clip(d);
                float aa = max(length(fwidth(p)), 1e-3) * 0.8;
                float on = saturate(_Parts.x), light = 0.0, hot = 0.0, cover = 0.0, shade = 0.0;

                // How far round from the middle of the side he faces, both ways: 0 .. 4 at the middle of the far side.
                float2 n = p / m;
                float round_ = n.y > 0.9999 ? abs(n.x) : q.x >= q.y ? 2.0 - n.y : 4.0 - abs(n.x);
                float along = q.x >= q.y ? abs(n.y) : abs(n.x);   // along a side: 0 its middle, 1 a corner
                float shown = step(along, _Parts.y * 1.01);        // the lines run out from the middles to the corners

                // Its border, a line inside it, and between them what is left of his guard, a block at a time.
                float inner = h * 0.17;
                float border = Band(d, 0.020, 0.013, aa) * shown, line_ = Band(d, inner, 0.007, aa) * shown;
                float gap = (0.5 - abs(frac(round_ * 4.0) - 0.5)) * m * 0.25;
                float track = Band(d, (0.033 + inner) * 0.5, max((inner - 0.033) * 0.5 - 0.030, 0.01), aa) * smoothstep(0.012, 0.012 + aa, gap) * shown;
                float left = step(round_ * 0.25, _Fill);
                // Its corners cut off within, and his cross in the middle.
                float2 in2 = h - inner - q;
                float corner = in2.x + in2.y, within = step(0.0, min(in2.x, in2.y));
                float cut45 = Band(corner, h * 0.36, 0.007, aa) * within, tip = (1.0 - smoothstep(h * 0.30, h * 0.30 + aa, corner)) * smoothstep(0.02, 0.02 + aa, min(in2.x, in2.y));
                float c = Cross(p, h * 0.56 * lerp(0.7, 1.0, _Parts.y));
                float crossIn = smoothstep(0.0, aa, c), crossLine = Band(c, 0.018, 0.010, aa);
                light += border * 1.0 + line_ * 0.8 + track * (0.10 + 0.80 * left) + cut45 * 0.7 + tip * 0.45 + crossLine * 0.80 + crossIn * 0.18;
                hot += track * left * 0.08 + border * 0.10 + _Heat * 0.05;
                cover += border + line_ * 0.9 + track * (0.30 + 0.6 * left) + cut45 * 0.8 + tip * 0.6 + crossLine * 0.95 + crossIn * 0.40;
                shade += 0.50;

                // The blow he took: out through the square to its border, square as it is.
                float wave = exp(-Sq((m - _Blow.y) / 0.05)) * _Blow.z;
                light += wave * 0.7;
                hot += wave * 0.2;
                cover += wave * 0.7;

                // The cut passing over it, from his right to his left; the border it crossed glows and cools.
                float2 at = float2(p.x * _Hit.y - p.y * _Hit.x, dot(p, _Hit.xy));
                float a = atan2(-at.x, at.y), side = _Hit.z, u = (side - a) / (2.0 * side), behind = _Parts.z - u;
                float cut = (1.0 - smoothstep(side - 0.012, side + 0.012, abs(a))) * step(0.0, behind) * step(1e-4, _Parts.z);
                float life = saturate(_Blow.x), glow = Sq(1.0 - life), far = smoothstep(0.3 * h, h, length(p));
                float head = cut * exp(-max(behind, 0.0) / 0.09) * (1.0 - life) * far;
                light += head * 0.45 + cut * glow * (border * 0.5 + track * 0.4);
                hot += head * 0.12 + cut * glow * (border * 0.45 + track * 0.15);
                cover += head * 0.5 + cut * glow * track * 0.5;

                cover = saturate(cover);
                shade *= 1.0 - cover;
                float3 col = Gold() * light + _Lip.rgb * hot + _Deep.rgb * (cover * 0.22 + shade * 0.75);
                return float4(col, saturate(cover + shade)) * on;
            }

            float4 Shield(v2f i)
            {
                float x = i.uv.x, y = i.uv.y;
                float2 m = float2(x * _Size.x, y * _Size.y);   // metres
                // Its outline: a point at the foot, three crown points along the top.
                float low = saturate((0.52 - y) / 0.52);
                float wide = (1.0 - pow(low, 2.1)) * (0.95 + 0.05 * smoothstep(0.5, 1.0, y));
                float crown = max(saturate(1.0 - abs(x) / 0.36), 0.72 * saturate(1.0 - abs(abs(x) - 0.95) / 0.42));
                float top = 0.855 + 0.145 * pow(crown, 1.35);
                float d = min((wide - abs(x)) * _Size.x, (top - y) * _Size.y);
                float aa = max(fwidth(m.x) + fwidth(m.y), 1e-3) * 0.8;
                float in_ = smoothstep(0.0, aa, d);
                // Raised from its foot, a hot front running up it.
                float front = _Fill * 1.08 - y;
                clip(min(front, d + aa));
                float raising = exp(-max(front, 0.0) / 0.05) * (1.0 - step(0.999, _Fill));

                float rim = Band(d, 0.024, 0.014, aa), inner = Band(d, 0.078, 0.004, aa);
                float2 at = m - float2(0.0, 0.60 * _Size.y);
                float c = Cross(at, 0.235);
                float crossIn = smoothstep(0.0, aa, c), crossLine = Band(c, 0.010, 0.006, aa);
                // The board's squares in it, barely.
                float2 sq = floor(float2(m.x + 5.0, m.y) / 0.15);
                float chequer = frac((sq.x + sq.y) * 0.5) * 2.0;
                float3 e = normalize(_WorldSpaceCameraPos - i.world + 1e-5);
                float graze = Sq(1.0 - saturate(abs(dot(normalize(i.normal), e))));
                float sweep = pow(0.5 + 0.5 * sin(atan2(at.y, at.x) * 2.0 - _Clock * 5.0), 8.0);
                float breath = 0.9 + 0.1 * sin(_Clock * 6.0);

                // The blow on it: a wave out from where it landed, and splits after it.
                float2 hitAt = float2(_Hit.x * _Size.x, _Hit.y * _Size.y);
                float from = length(m - hitAt), age = _Hit.z, hard = _Hit.w;
                float2 piece = Pieces(m * 6.5 + _Seed);
                float split = (1.0 - smoothstep(0.02, 0.07 + aa * 2.0, piece.x)) * hard * (1.0 - smoothstep(age * 9.0, age * 9.0 + 0.2, from)) * (1.0 - saturate(_Blow.w));
                float wave = exp(-Sq((from - age * 6.5) / 0.07)) * hard * exp(-age * 7.0);
                float burst = exp(-from * from * 26.0) * hard * exp(-age * 16.0);
                // Broken up: a piece at a time, from the blow outward.
                float off = piece.y * 0.55 + saturate(from / 1.1) * 0.45 - _Turn * 1.05;
                clip(lerp(1.0, off, step(5e-4, _Turn)));
                float lip = exp(-max(off, 0.0) / 0.10) * step(5e-4, _Turn);

                float light = in_ * (rim * (0.80 + 0.55 * sweep) + inner * 0.5 + crossLine * 0.75 + crossIn * 0.20 + 0.05 * chequer + 0.16 * graze);
                light += in_ * (split * 0.9 + wave * 0.9 + lip * 0.5 + _Heat * 0.16);
                float hot = in_ * (rim * sweep * 0.22 + raising * 0.6 + wave * 0.35 + burst * 1.1 + split * 0.35 * exp(-age * 9.0));
                float cover = in_ * saturate(rim * 0.95 + inner * 0.6 + crossLine * 0.85 + crossIn * 0.42 + split * 0.8 + wave * 0.7 + burst);
                float shade = in_ * (1.0 - cover) * (0.13 + 0.05 * chequer + 0.20 * graze + 0.12 * (1.0 - y) + 0.14 * _Heat);
                float3 col = Gold() * light * breath + _Lip.rgb * hot + _Deep.rgb * (cover * 0.25 + shade * 0.8) + Gold() * shade * 0.22;
                return float4(col, saturate(cover + shade));
            }

            float4 Arc(v2f i)
            {
                float u = i.uv.x, v = i.uv.y;
                float behind = _Fill - u;
                clip(behind);
                float head = exp(-behind / 0.055);
                // Its head runs to a point as its tail does.
                float broad = max(pow(saturate(behind / 0.36), 0.6), 0.02);
                v = (v - 1.0 + broad) / broad;
                clip(v);
                float silk = Noise(float2(v * 13.0 + _Seed, u * 2.2 - _Clock * 1.5 + _Seed)), fine = Noise(float2(v * 41.0 + _Seed, u * 3.4 - _Clock * 2.0));
                // Burnt away from its start and its inside, in long threads.
                float hold = (silk * 0.55 + fine * 0.25) * 0.55 + 0.30 * v + 0.20 * u;
                float eaten = hold - _Turn * 1.08;
                clip(lerp(1.0, eaten, step(5e-4, _Turn)));
                float ember = exp(-max(eaten, 0.0) / 0.05) * step(5e-4, _Turn);

                // Three tones of gold laid like brush strokes, a hot line along the edge.
                float body = smoothstep(0.0, 0.16, v);
                float stroke = smoothstep(0.34, 0.58, v + (silk - 0.5) * 0.55);
                float bright = smoothstep(0.70, 0.80, v + (fine - 0.5) * 0.24);
                float edge = smoothstep(0.925, 0.945, v) * (1.0 - smoothstep(0.985, 1.0, v));
                float outline = smoothstep(0.985, 0.992, v);
                float gaps = smoothstep(0.16, 0.34, fine + v * 0.55);
                float cover = body * lerp(0.40, 0.82, stroke) * lerp(gaps, 1.0, stroke * 0.7);
                float3 gold = Gold();
                float3 col = lerp(_Deep.rgb * 0.8 + gold * 0.10, gold * 0.50, stroke);
                col = lerp(col, gold * 0.84 + _Lip.rgb * 0.05, bright);
                col = lerp(col, _Lip.rgb * 0.95, edge);
                col = lerp(col, _Deep.rgb * 0.7, outline * 0.8);
                col += _Lip.rgb * (head * 0.25 * smoothstep(0.2, 0.9, v) + ember * 0.2);
                return float4(col * cover, cover);
            }

            float4 Steel(v2f i)
            {
                float v = i.uv.y;
                float front = _Fill * 1.04 - v;
                clip(min(front, v + 0.02));
                float flake = 0.65 * Noise(float2(i.uv.x * 30.0 + _Seed, v * 16.0)) + 0.35 * Noise(float2(i.uv.x * 90.0, v * 46.0 + _Seed));
                float eaten = flake * 0.8 + 0.2 * (1.0 - v) - _Turn * 1.05, on = step(5e-4, _Turn);
                clip(lerp(1.0, eaten, on));
                float hot = exp(-max(front, 0.0) / 0.06) * (1.0 - step(0.999, _Fill)) + exp(-max(eaten, 0.0) / 0.07) * on * 0.7;
                float3 e = normalize(_WorldSpaceCameraPos - i.world + 1e-5);
                float face = saturate(abs(dot(normalize(i.normal), e))), rim = Sq(1.0 - face);
                float run = pow(frac(v * 0.8 - _Clock * 1.6), 10.0);
                float3 col = Gold() * (0.62 + 0.40 * rim + 0.25 * _Heat * face) + _Lip.rgb * (0.04 + 0.22 * rim + 0.25 * run + 0.6 * hot);
                float cover = 0.72;
                return float4(col * cover, cover);
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 c;
            #if defined(COUNTER_SHIELD)
                c = Shield(i);
            #elif defined(COUNTER_ARC)
                c = Arc(i);
            #elif defined(COUNTER_STEEL)
                c = Steel(i);
            #else
                c = Ground(i);
            #endif
                return max(c, 0.0) * saturate(_Alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
