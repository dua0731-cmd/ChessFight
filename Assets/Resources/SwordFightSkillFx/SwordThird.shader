// Sword Fight's third skills (2026-12-29, the reworked version SwordVariant.Trio; the user: "추가로 만들어서 해야지 색만 그
// 기물 기존 색으로 해주고" - a look of their own, only the colours are the piece's). One flat quad, everything on it drawn
// here from the middle outwards (p = -1..1 across the quad, the skill's reach at _Reach of its half side), so a mark is
// one draw and its timing is one number (_Fill). Light added over what is behind, and a cover of its deep colour so it
// shows on the board's light squares too (premultiplied alpha, as Skill Energy).
// _Kind:
// 0 seal  - the king's 왕명 while he holds the sword high: a royal seal cut into the floor (a rim, a ring of crown points,
//           tick marks, the sword's cross), and light running from his feet out to the rim as _Fill goes 0..1: when it
//           gets there the sword comes down. Everyone sees it; walking out of it is the way out.
// 1 shock - the sword driven into the floor: a ring racing out to the rim and seams of light split from the middle
//           (_Fill = its life 0..1, _Seed picks the seams: whole numbers).
// 2 sweep - the turn: the blade's track round him, flat at the blade's height. _Turn = where the blade starts (radians in
//           the quad's own plane), _Fill = how far round it is (0..1 of a whole turn).
// 3 pulse - one thin ring out to the rim: how far the turn's blow reaches (_Fill = its life).
// The three colours are properties, so a foe's skill turns red on the other side's screens by itself (SkillTeamTint).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Third"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Deep ("Deep (covering, so it shows on a light floor)", Color) = (0.34, 0.2, 0.05, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Kind ("Kind (0 seal, 1 shock, 2 sweep, 3 pulse)", Float) = 0
        _Fill ("Progress", Range(0, 1)) = 0
        _Reach ("Reach (share of the quad's half side)", Range(0.1, 1)) = 0.9
        _Turn ("Turn (radians)", Float) = 0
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

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Sq(float x) { return x * x; }

            // A line round the middle at radius at, half as wide as w, soft over aa.
            float Band(float r, float at, float w, float aa)
            {
                return 1.0 - smoothstep(w, w + aa, abs(r - at));
            }

            // A soft band round the middle (a bell across it).
            float Bell(float r, float at, float w)
            {
                return exp(-Sq((r - at) / w));
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.p;
                float r = length(p);
                float R = _Reach;
                float ang = atan2(p.y, p.x);
                float aa = max(fwidth(r), 1e-4) * 1.5;
                float3 col = 0;
                float cover = 0;

                if (_Kind < 0.5)
                {
                    // The seal.
                    float fill = saturate(_Fill);
                    float rim = Band(r, R, 0.012, aa);
                    float inner = Band(r, R * 0.9, 0.005, aa);
                    // A ring of crown points inside the inner line, their tips toward him.
                    float sector = frac(ang / TwoPi * 16.0 + 0.5);
                    float tri = abs(sector - 0.5) * 2.0;
                    float depth = (R * 0.9 - r) / (R * 0.11);
                    float tooth = 1.0 - tri - depth;
                    float points = step(0.0, depth) * saturate(tooth * 14.0) * (1.0 - saturate((tooth - 0.2) * 14.0));
                    // Tick marks between the two lines, turning slowly.
                    float tick = frac(ang / TwoPi * 48.0 - _Clock * 0.06);
                    float ticks = saturate((0.2 - tick) * 18.0) * smoothstep(R * 0.915, R * 0.925, r) * (1.0 - smoothstep(R * 0.975, R * 0.985, r));
                    // The sword's cross from a small ring at his feet.
                    float axis = min(abs(p.x), abs(p.y));
                    float spokes = (1.0 - smoothstep(0.004, 0.004 + aa, axis)) * smoothstep(R * 0.14, R * 0.2, r) * (1.0 - smoothstep(R * 0.74, R * 0.8, r));
                    float hub = Band(r, R * 0.14, 0.005, aa);
                    float lines = saturate(rim + inner * 0.8 + points * 0.7 + ticks * 0.5 + spokes * 0.5 + hub * 0.7);
                    // The light running out from his feet: what is behind it is lit, and its front is bright.
                    float rf = R * fill;
                    float lit = 1.0 - smoothstep(rf - 0.03, rf + 0.01, r);
                    float inside = 1.0 - smoothstep(R - 0.01, R + 0.005, r);
                    float front = Bell(r, rf, 0.035) * inside * step(0.02, fill) * (1.0 - smoothstep(0.96, 1.0, fill));
                    float body = lit * inside * 0.16;
                    float last = pow(fill, 8.0);
                    float breath = 0.92 + 0.08 * sin(_Clock * 9.0);
                    col = _Edge.rgb * (lines * (0.45 + 0.55 * lit) * breath + body + front * 0.9 + last * lines * 0.8)
                        + _Lip.rgb * (front * 0.5 + last * rim * 0.9);
                    cover = saturate(lines * 0.8 + body * 0.9 + front * 0.45);
                }
                else if (_Kind < 1.5)
                {
                    // The shock.
                    float life = saturate(_Fill);
                    float t = saturate(life / 0.3);
                    float rf = R * (1.0 - pow(1.0 - t, 3.0));
                    float ring = Bell(r, rf, 0.02 + 0.05 * (1.0 - t)) * (1.0 - t * t);
                    // Seams of light split from the middle, each its own length, a little crooked, thinner toward its end.
                    float n = 26.0;
                    float seg = ang / TwoPi * n + _Seed;
                    float cell = floor(seg);
                    float h = Hash(float2(cell, _Seed + 3.7));
                    float h2 = Hash(float2(cell + 11.3, _Seed));
                    float len = R * (0.4 + 0.58 * h);
                    float bend = sin(r * 37.0 + h * 40.0) * 0.07 + sin(r * 91.0 + h2 * 17.0) * 0.03;
                    float arc = abs(frac(seg) - 0.5 + bend) * (TwoPi / n) * r;
                    float width = 0.011 * saturate(1.0 - r / len) + 0.0015;
                    float seam = (1.0 - smoothstep(width, width + aa, arc)) * step(r, len) * step(0.42, h2) * smoothstep(0.03, 0.07, r);
                    seam *= 1.0 - smoothstep(rf, rf + 0.03, r);
                    float fade = 1.0 - smoothstep(0.45, 1.0, life);
                    float hot = saturate(1.0 - life * 2.5);
                    float core = exp(-r * r * 110.0) * hot;
                    col = _Edge.rgb * (ring * 1.5 + seam * fade * 1.1) + _Lip.rgb * (core * 2.0 + ring * 0.7 + seam * hot * 0.9);
                    cover = saturate(ring * 0.6 + seam * fade * 0.85 + core * 0.5);
                }
                else if (_Kind < 2.5)
                {
                    // The sweep: how far behind the blade this point is, round the way it turns.
                    float sweep = saturate(_Fill) * TwoPi;
                    float behind = _Turn + sweep - ang;
                    behind = behind - TwoPi * floor(behind / TwoPi);
                    float tail = min(sweep, TwoPi * 0.62) + 1e-3;
                    float trail = saturate(1.0 - behind / tail);
                    trail *= trail;
                    float band = smoothstep(R * 0.3, R * 0.72, r) * (1.0 - smoothstep(R - 0.012, R + 0.004, r));
                    float tip = Bell(r, R * 0.985, 0.012);
                    float streak = 0.7 + 0.3 * sin(r * 140.0 + Hash(float2(floor(r * 60.0), _Seed)) * 6.0);
                    float lead = exp(-behind * behind * 60.0) * band * step(1e-3, _Fill);
                    col = _Edge.rgb * (band * trail * streak * 0.85 + tip * trail * 0.9) + _Lip.rgb * (lead * 1.6 + tip * trail * trail * 1.2);
                    cover = saturate(band * trail * 0.3 + tip * trail * 0.5 + lead * 0.5);
                }
                else
                {
                    // The pulse.
                    float life = saturate(_Fill);
                    float t = 1.0 - pow(1.0 - life, 3.0);
                    float rf = R * (0.55 + 0.45 * t);
                    float ring = Bell(r, rf, 0.012 + 0.03 * (1.0 - t)) * (1.0 - life);
                    col = _Edge.rgb * ring * 1.3 + _Lip.rgb * ring * (1.0 - t) * 0.8;
                    cover = ring * 0.55;
                }

                float s = saturate(_Alpha);
                return float4(_Deep.rgb * cover * s + col * s, cover * s);
            }
            ENDCG
        }
    }
}
