// Sword Fight's reworked version (2026-12-29, SwordVariant.Trio; the user: "추가로 만들어서 해야지 색만 그 기물 기존 색으로
// 해주고", "그냥 다 개발 진행해"): the looks of the six skills made after the king's 왕명. The same idea as Sword Third
// (one quad, everything drawn on it from p = -1..1, one number for its timing), in a file of its own so that a mistake
// here cannot take the king's marks with it: this file has never been compiled by Unity.
// _Kind:
//  0 fan    - the rook's 성채검 while the sword is up: the half circle ahead (+y of the quad is the way he faces), a wall's
//             courses and battlements round its rim, light filling it from his feet as _Fill goes 0..1.
//  1 scythe - its sweep: the blade's line going round the half circle from his right to his left (_Fill 0..1), and
//             what it has passed left lit behind it.
//  2 path   - the knight's 달빛 행마: a strip (+y along it), crescents along its middle; _Fill = how much of it is
//             drawn (0..1 from its start), _Turn = the cut's flash (0..1).
//  3 shade  - the bishop's shadow under the board: a dark shape with a lit rim, going +y.
//  4 spot   - where he will come up: a ring closing on the burst's reach as _Fill goes 0..1, the floor inside white.
//  5 cross  - the burst: two cuts crossed through the middle (_Fill = its life).
//  6 chain  - the queen's 장미 사슬검: a strip of links with thorns (+y along it; _Reach = its length over its width).
//  7 star   - 왕관 검진's star: eight rays from the middle (ray i at a quarter turn plus i eighths, counted toward -x),
//             only those whose bit is set in _Turn (0..255), drawn out as _Fill goes 0..1.
//  8 burst  - the swords flying: the same rays as beams, bright and gone (_Fill = its life).
//  9 sword  - one sword of light, upright (+y up the quad): a blade, a guard, a grip.
// 10 dark   - 암전: the floor round the enemy gone dark out to the rim (_Fill = how far it has come on), a thin lit rim.
// 11 eyes   - the red eyes: two, opening as _Fill goes 0..1 (an upright quad).
// 12 cell   - one square of the board lit as the bishop's shadow passes under it (_Fill = its life).
// The three colours are properties, so a foe's skill turns red on the other side's screens by itself (SkillTeamTint).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Third More"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Deep ("Deep (covering, so it shows on a light floor)", Color) = (0.34, 0.2, 0.05, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Kind ("Kind", Float) = 0
        _Fill ("Progress", Range(0, 1)) = 0
        _Reach ("Reach (share of the quad's half side; a strip's length over its width)", Float) = 0.9
        _Turn ("Turn / flash / bits", Float) = 0
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+12" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep;
            float _Alpha, _Kind, _Fill, _Reach, _Turn, _Clock, _Seed;

            static const float Pi = 3.14159265;
            static const float TwoPi = 6.2831853;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = (v.uv - 0.5) * 2.0;
                return o;
            }

            float Hash(float2 q)
            {
                q = frac(q * float2(123.34, 456.21));
                q += dot(q, q + 45.32);
                return frac(q.x * q.y);
            }

            float Sq(float x) { return x * x; }

            // A line at "at" along x, half as wide as w, soft over aa.
            float Band(float x, float at, float w, float aa)
            {
                return 1.0 - smoothstep(w, w + aa, abs(x - at));
            }

            float Bell(float x, float at, float w)
            {
                return exp(-Sq((x - at) / w));
            }

            // How near a point is to a ray from the middle at angle a (0 off it, 1 on it), out to len, half as wide as w.
            float Ray(float2 p, float a, float len, float w, float aa)
            {
                float2 d = float2(cos(a), sin(a));
                float along = dot(p, d);
                float off = abs(p.x * d.y - p.y * d.x);
                float on = 1.0 - smoothstep(w, w + aa, off);
                return on * step(0.0, along) * (1.0 - smoothstep(len - 0.01, len + 0.01, along));
            }

            // Bit i (0..7) of a whole number 0..255.
            float Bit(float bits, float i)
            {
                return step(0.5, fmod(floor(bits / exp2(i) + 0.001), 2.0));
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.p;
                float r = length(p);
                float R = _Reach;
                float ang = atan2(p.y, p.x);
                float aa = max(fwidth(r), 1e-4) * 1.5;
                float fill = saturate(_Fill);
                float3 col = float3(0.0, 0.0, 0.0);
                float cover = 0.0;
                float black = 0.0;

                if (_Kind < 0.5)
                {
                    // The fan: the half ahead.
                    float front = smoothstep(-0.004, 0.004, p.y);
                    float rim = Band(r, R, 0.012, aa);
                    float baseLine = (1.0 - smoothstep(0.006, 0.006 + aa, abs(p.y))) * (1.0 - smoothstep(R - 0.01, R + 0.005, r));
                    // Battlements inside the rim: every other block of sixteen stands in.
                    float blockOn = step(0.5, frac(ang / Pi * 8.0));
                    float merlon = blockOn * smoothstep(R * 0.9, R * 0.905, r) * (1.0 - smoothstep(R - 0.012, R - 0.004, r));
                    // Courses of stone: three arcs, their joints set off from course to course.
                    float course = floor(r / R * 4.0);
                    float arcs = Band(frac(r / R * 4.0), 0.0, 0.02, aa * 4.0) * step(0.2, r / R) * step(r, R * 0.88);
                    float joint = frac(ang / Pi * (4.0 + course * 2.0) + course * 0.37);
                    float joints = (1.0 - smoothstep(0.02, 0.05, joint)) * step(0.25, r / R) * step(r, R * 0.88);
                    float lines = saturate(rim + baseLine * 0.8 + merlon * 0.6 + arcs * 0.3 + joints * 0.22);
                    float rf = R * fill;
                    float lit = 1.0 - smoothstep(rf - 0.03, rf + 0.01, r);
                    float inside = 1.0 - smoothstep(R - 0.01, R + 0.005, r);
                    float edgeOn = Bell(r, rf, 0.035) * inside * step(0.02, fill) * (1.0 - smoothstep(0.96, 1.0, fill));
                    float body = lit * inside * 0.14;
                    float last = pow(fill, 8.0);
                    float breath = 0.92 + 0.08 * sin(_Clock * 9.0);
                    col = _Edge.rgb * (lines * (0.4 + 0.6 * lit) * breath + body + edgeOn * 0.9 + last * lines * 0.8)
                        + _Lip.rgb * (edgeOn * 0.5 + last * rim * 0.9);
                    cover = saturate(lines * 0.8 + body * 0.9 + edgeOn * 0.45);
                    col *= front;
                    cover *= front;
                }
                else if (_Kind < 1.5)
                {
                    // The scythe: the blade at angle phi, going from Pi (his right) down to 0 (his left).
                    float front = smoothstep(-0.004, 0.004, p.y);
                    float phi = Pi * (1.0 - fill);
                    float behind = ang - phi;
                    float passed = step(0.0, behind) * front;
                    float tail = saturate(1.0 - behind / 1.3) * passed;
                    float inside = smoothstep(R * 0.06, R * 0.12, r) * (1.0 - smoothstep(R - 0.012, R + 0.004, r));
                    float blade = Ray(p, phi, R, 0.012 + 0.012 * (1.0 - r / R), aa) * step(0.001, fill);
                    float glow = exp(-Sq(behind * r * 9.0)) * inside * passed;
                    float streak = 0.75 + 0.25 * sin(r * 120.0 + Hash(float2(floor(r * 50.0), _Seed)) * 6.0);
                    float tip = Bell(r, R * 0.985, 0.012) * tail;
                    col = _Edge.rgb * (inside * tail * tail * streak * 0.8 + tip * 0.9 + glow * 0.7) + _Lip.rgb * (blade * 2.0 + glow * 0.8);
                    cover = saturate(inside * tail * 0.3 + blade * 0.8 + tip * 0.4 + glow * 0.3);
                }
                else if (_Kind < 2.5)
                {
                    // The path: +y along it (v = 0 at its start, 1 at its end).
                    float v = p.y * 0.5 + 0.5;
                    float drawn = 1.0 - smoothstep(fill - 0.02, fill + 0.02, v);
                    float across = abs(p.x);
                    float edges = Band(across, 0.92, 0.035, 0.04);
                    float body = (1.0 - smoothstep(0.75, 0.95, across)) * 0.16;
                    // Crescents along the middle, one every strip's width, their horns toward where it goes.
                    float cells = max(1.0, floor(R + 0.5));
                    float cy = (frac(v * cells) - 0.5) * 2.0;
                    float2 q = float2(p.x, cy);
                    float moon = (1.0 - smoothstep(0.42, 0.47, length(q))) * smoothstep(0.36, 0.41, length(q - float2(0.0, 0.2)));
                    float shimmer = 0.8 + 0.2 * sin(_Clock * 7.0 + v * cells * 2.0);
                    float flash = saturate(_Turn);
                    col = _Edge.rgb * ((edges * 0.9 + body + moon * 0.9) * shimmer + flash * (1.0 - smoothstep(0.85, 1.0, across)) * 1.2)
                        + _Lip.rgb * (moon * 0.35 + flash * (1.0 - smoothstep(0.3, 0.9, across)) * 1.6);
                    cover = saturate(edges * 0.7 + body * 0.9 + moon * 0.7 + flash * 0.6);
                    col *= drawn;
                    cover *= drawn;
                }
                else if (_Kind < 3.5)
                {
                    // The shade: a drop going +y, dark, with a lit rim that runs.
                    float2 q = float2(p.x / 0.62, (p.y + 0.12) / 0.86);
                    float tailPull = 1.0 + 0.5 * saturate(-q.y);
                    q.x *= tailPull;
                    float d = length(q);
                    float inside = 1.0 - smoothstep(0.9, 1.0, d);
                    float rim = Bell(d, 0.93, 0.05) * (0.7 + 0.3 * sin(ang * 5.0 - _Clock * 14.0));
                    black = inside * 0.78;
                    col = _Edge.rgb * rim * 0.9 + _Lip.rgb * exp(-Sq(length(p - float2(0.0, 0.55)) * 5.0)) * 0.5;
                    cover = rim * 0.4;
                }
                else if (_Kind < 4.5)
                {
                    // The spot: a ring closing on the reach, the floor inside going white.
                    float ring = Band(r, R, 0.014, aa);
                    float closing = Bell(r, R * (1.9 - 0.9 * fill), 0.02) * step(r, 1.0) * (1.0 - fill * 0.3);
                    float inside = 1.0 - smoothstep(R - 0.01, R + 0.005, r);
                    float blink = 0.6 + 0.4 * sin(_Clock * 30.0);
                    float white = inside * (0.3 + 0.5 * fill) * blink;
                    float xMark = (1.0 - smoothstep(0.012, 0.012 + aa, abs(abs(p.x) - abs(p.y)) * 0.7071)) * inside * 0.7;
                    col = _Lip.rgb * (white + ring * 0.9 + xMark * 0.6) + _Edge.rgb * (closing * 1.2 + ring * 0.6);
                    cover = saturate(white * 0.7 + ring * 0.7 + closing * 0.5 + xMark * 0.4);
                }
                else if (_Kind < 5.5)
                {
                    // The cross: two cuts through the middle, drawn fast, then thin and gone.
                    float t = saturate(fill / 0.25);
                    float len = R * (1.0 - pow(1.0 - t, 3.0));
                    float width = 0.05 * (1.0 - smoothstep(0.2, 1.0, fill)) + 0.004;
                    float a = (1.0 - smoothstep(width, width + aa, abs(p.x - p.y) * 0.7071)) * (1.0 - smoothstep(len - 0.02, len + 0.02, r));
                    float b = (1.0 - smoothstep(width, width + aa, abs(p.x + p.y) * 0.7071)) * (1.0 - smoothstep(len - 0.02, len + 0.02, r));
                    float cuts = saturate(a + b);
                    float fade = 1.0 - smoothstep(0.35, 1.0, fill);
                    float core = exp(-r * r * 60.0) * saturate(1.0 - fill * 3.0);
                    col = _Lip.rgb * (cuts * fade * 1.8 + core * 2.0) + _Edge.rgb * cuts * fade * 0.8;
                    cover = saturate(cuts * fade * 0.8 + core * 0.5);
                }
                else if (_Kind < 6.5)
                {
                    // The chain: links along +y, one every strip's width; thorns between them.
                    float cells = max(1.0, floor(R + 0.5));
                    float v = (p.y * 0.5 + 0.5) * cells;
                    float cy = (frac(v) - 0.5) * 2.0;
                    float odd = step(0.5, frac(floor(v) * 0.5));
                    float2 q = float2(p.x / lerp(0.62, 0.3, odd), cy / 0.95);
                    float d = length(q);
                    float link = Band(d, 0.8, 0.14, 0.1);
                    float thorn = (1.0 - smoothstep(0.0, 0.3, abs(cy) * 0.6 + abs(abs(p.x) - 0.62) * 1.4)) * (1.0 - odd);
                    float spine = (1.0 - smoothstep(0.05, 0.12, abs(p.x))) * 0.35;
                    float run = 0.8 + 0.2 * sin(v * 3.0 - _Clock * 30.0);
                    col = _Edge.rgb * (link * 1.0 + thorn * 0.8 + spine) * run + _Lip.rgb * link * 0.4;
                    cover = saturate(link * 0.8 + thorn * 0.6 + spine * 0.5);
                }
                else if (_Kind < 8.5)
                {
                    // The star (7) and the burst (8): the rays of the swords that are left.
                    float isBurst = step(7.5, _Kind);
                    float life = fill;
                    float len = lerp(R * (1.0 - pow(1.0 - fill, 2.0)), R, isBurst);
                    float width = lerp(0.006, 0.05 * (1.0 - smoothstep(0.1, 1.0, life)) + 0.004, isBurst);
                    float rays = 0.0;
                    float tips = 0.0;
                    for (int k = 0; k < 8; k++)
                    {
                        float on = Bit(_Turn, k);
                        float a = Pi * 0.5 + k * Pi * 0.25;
                        rays += on * Ray(p, a, len, width, aa);
                        float2 tipAt = float2(cos(a), sin(a)) * len;
                        tips += on * exp(-Sq(length(p - tipAt) * 40.0));
                    }
                    rays = saturate(rays);
                    tips = saturate(tips);
                    // A small eight-pointed star at her feet.
                    float points = 0.5 + 0.5 * cos(ang * 8.0);
                    float heart = (1.0 - smoothstep(R * 0.05, R * (0.07 + 0.07 * points), r)) * (1.0 - isBurst);
                    float ring = Band(r, R, 0.006, aa) * 0.35 * (1.0 - isBurst) * fill;
                    float fade = lerp(1.0, 1.0 - smoothstep(0.3, 1.0, life), isBurst);
                    float blink = lerp(0.75 + 0.25 * sin(_Clock * 24.0), 1.0, isBurst);
                    col = _Edge.rgb * (rays * fade * blink * lerp(1.0, 1.4, isBurst) + ring + heart * 0.8)
                        + _Lip.rgb * (tips * 1.6 * (1.0 - isBurst) + rays * fade * isBurst * 1.5 + heart * 0.6);
                    cover = saturate(rays * fade * 0.7 + tips * 0.5 + ring * 0.5 + heart * 0.6);
                }
                else if (_Kind < 9.5)
                {
                    // A sword of light, point up.
                    float ax = abs(p.x);
                    float bladeHalf = 0.16 * saturate((0.98 - p.y) / 0.5);
                    float blade = (1.0 - smoothstep(bladeHalf, bladeHalf + 0.03, ax)) * step(-0.3, p.y) * step(p.y, 0.98) * step(0.001, bladeHalf);
                    float fuller = (1.0 - smoothstep(0.012, 0.03, ax)) * step(-0.25, p.y) * step(p.y, 0.7);
                    float guard = (1.0 - smoothstep(0.42, 0.46, ax)) * (1.0 - smoothstep(0.035, 0.055, abs(p.y + 0.34)));
                    float grip = (1.0 - smoothstep(0.045, 0.065, ax)) * step(-0.78, p.y) * step(p.y, -0.34);
                    float pommel = 1.0 - smoothstep(0.07, 0.1, length(p - float2(0.0, -0.84)));
                    float shape = saturate(blade + guard + grip + pommel);
                    float halo = exp(-Sq(ax * 3.2)) * exp(-Sq(p.y * 1.05)) * 0.35;
                    float pulse = 0.85 + 0.15 * sin(_Clock * 6.0 + _Seed);
                    col = _Edge.rgb * (shape * 1.1 + halo) * pulse + _Lip.rgb * (fuller * 1.2 + blade * 0.35);
                    cover = saturate(shape * 0.75 + halo * 0.3);
                }
                else if (_Kind < 10.5)
                {
                    // The dark.
                    float inside = 1.0 - smoothstep(R * 0.72, R, r);
                    float roil = 0.9 + 0.1 * sin(ang * 7.0 + _Clock * 3.0 + r * 9.0);
                    black = inside * roil * 0.86 * fill;
                    float rim = Bell(r, R * 0.97, 0.012) * 0.5 * fill;
                    col = _Edge.rgb * rim;
                    cover = rim * 0.3;
                }
                else if (_Kind < 11.5)
                {
                    // The eyes: two almonds, a slit in each, the lids parting as it fills.
                    float open = fill;
                    float sx = abs(p.x) - 0.42;
                    float lidH = 0.2 * open + 0.004;
                    float almond = Sq(sx / 0.3) + Sq(p.y / lidH);
                    float eye = 1.0 - smoothstep(0.85, 1.0, almond);
                    float slit = (1.0 - smoothstep(0.02, 0.05, abs(sx))) * step(abs(p.y), lidH * 0.9);
                    float glow = exp(-almond * 0.9) * 0.5 * open;
                    float flick = 0.9 + 0.1 * sin(_Clock * 20.0);
                    col = _Edge.rgb * (eye * 1.3 + glow) * flick + _Lip.rgb * eye * (1.0 - slit) * 0.5;
                    black = slit * eye * 0.9;
                    col *= 1.0 - slit * eye;
                    cover = saturate(eye * 0.8 + glow * 0.4);
                }
                else
                {
                    // The cell: a square, lit at once and fading, its rim last.
                    float m = max(abs(p.x), abs(p.y));
                    float inside = 1.0 - smoothstep(R - 0.02, R, m);
                    float rim = Band(m, R - 0.03, 0.02, 0.02);
                    float fade = Sq(1.0 - fill);
                    col = _Edge.rgb * (inside * 0.3 * fade + rim * 0.8 * (1.0 - fill)) + _Lip.rgb * inside * 0.12 * fade;
                    cover = saturate(inside * 0.25 * fade + rim * 0.5 * (1.0 - fill));
                }

                float s = saturate(_Alpha);
                float outA = saturate(cover + black);
                return float4((_Deep.rgb * cover + col) * s, outA * s);
            }
            ENDCG
        }
    }
}
