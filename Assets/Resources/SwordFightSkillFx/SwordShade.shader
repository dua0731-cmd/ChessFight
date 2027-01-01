// Sword Fight, the bishop's 그림자 비숍 (R1229, the reworked version SwordVariant.Trio; the user, 2026-12-31: "판 전체 어디에서도
// 암살자처럼 내려갔다가 밑에 판에 적에서 조작을 할 수 있게 … 야간 투시경 같이(암살자처럼) 상대 위치가 보이고 멋있는 연출로 땅에서
// 일어나게 할거야"): everything of it that is drawn. SwordFightSkillFx.ShadeBishop.cs drives it. A keyword a look:
// SHADE_POOL    - the hole of shadow he sinks into and bursts out of (a floor quad; _Fill: how far open).
// SHADE_SHADOW  - his shadow on the board while he is under it (a floor quad, +y the way he goes).
// SHADE_SPOT    - where he is about to come up (a floor quad, _Reach: the burst's reach as a share of it, _Fill 0..1).
// SHADE_RIBBON  - a strip of shadow (uv.x 0 tail .. 1 head, uv.y -1..1 across; _Back: eaten away).
// SHADE_CUT     - a cut in the air (uv.x 0..1 along it, uv.y 0 inner .. 1 outer edge; _Front: drawn up to, _Back: eaten).
// SHADE_SCAR    - the X left in the floor (_Heat: how fresh).
// SHADE_SIGHT   - his own player's screen under the board (the user, later the same day: "색을 기존 비숍 소드파이트 스킬 색으로 해주고
//                 야시경을 소드파트 스럽게": it was a green pair of goggles): the board as a polished blade shows it (_Power). The
//                 dark is cut open along the bishop's two diagonals (_Front: the cuts drawn, _Back: the pieces of it drawn
//                 apart), four swords stay across the corners (_Close: drawn in for the strike); _Ink: the shadow that shuts
//                 over the view. Drawn on a quad before the eye, over everything.
// SHADE_SEEN    - the others seen through the board from below, silver (_Kind 0 a foe, 1 one of his own, 2 himself; _Fill: inside the
//                 burst's reach).
// SHADE_UNDER   - what is drawn on the board's underside for him (_Kind 0: his reach, the part of it still bright the time he
//                 has left, _Left; _Fill: the spot fixed, his two cuts opening. 1: the square under a foe's feet, filled inside the reach).
// Nothing is brighter than _Top (a bloom spreads what is: PITFALLS 247). Colours are properties: SkillTeamTint reddens a foe's.
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Shade"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.0, 1.1, 1.3, 1)
        [HDR] _Lip ("Hot", Color) = (1.6, 1.65, 1.7, 1)
        _Deep ("Shadow", Color) = (0.012, 0.014, 0.022, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
        _Kind ("Kind", Float) = 0
        _Fill ("Fill", Float) = 0
        _Reach ("Reach (share of the half side)", Float) = 0.8
        _Front ("Front", Float) = 0
        _Back ("Back", Float) = 0
        _Heat ("Heat", Float) = 0
        _Left ("Time left", Float) = 1
        _Power ("The sight on", Float) = 0
        _Close ("The blades drawn in", Float) = 0
        _Board ("Half the board in squares, a square, its underside, on", Vector) = (0, 1, 0, 0)
        _Ink ("Ink over the view", Float) = 0
        _Room ("The board (min x, min z, max x, max z)", Vector) = (-10000, -10000, 10000, 10000)
        _Top ("Never brighter than", Float) = 3
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+14" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local SHADE_POOL SHADE_SHADOW SHADE_SPOT SHADE_RIBBON SHADE_CUT SHADE_SCAR SHADE_SIGHT SHADE_SEEN SHADE_UNDER
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep, _Room, _Board;
            float _Alpha, _Clock, _Seed, _Kind, _Fill, _Reach, _Front, _Back, _Heat, _Left, _Power, _Close, _Ink, _Top;
            sampler2D _CameraOpaqueTexture, _CameraDepthTexture;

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

            // Noise round a circle with no seam in it.
            float Round(float2 dir, float k, float2 shift) { return Cloud(dir * k + shift); }

            float4 Out(float3 col, float cover)
            {
                float a = saturate(_Alpha);
                return float4(min(max(col, 0.0), _Top) * a, saturate(cover) * a);
            }

            // On the board only.
            void OnBoard(v2f i)
            {
                clip(min(min(i.world.x - _Room.x, i.world.z - _Room.y), min(_Room.z - i.world.x, _Room.w - i.world.z)));
            }

            float2 Turned(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            float4 Pool(v2f i)
            {
                OnBoard(i);
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float2 dir = p / max(r, 1e-4);
                float open = 0.78 * _Fill;
                // Its lip: torn, turning.
                float torn = (Round(Turned(dir, _Clock * 0.9), 2.3, float2(_Seed, 0)) - 0.5) * 0.30 + (Round(Turned(dir, -_Clock * 1.6), 6.0, float2(_Seed, 9)) - 0.5) * 0.10;
                float d = r - open * (1.0 + torn);
                float hole = 1.0 - smoothstep(-0.03, 0.015, d);
                // Down inside: the wall of it turning, slid by the way the eye looks in, black at the bottom.
                float3 e = _WorldSpaceCameraPos - i.world;
                float2 slide = e.xz / max(e.y, 0.6);
                float side = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)) * 0.5;
                float2 q = p + slide * (0.45 / max(side, 0.1)) * _Fill;
                float rq = length(q);
                float2 dq = q / max(rq, 1e-4);
                float wall = smoothstep(open * 0.42, open * 1.05, rq);
                float swirl = Round(Turned(dq, _Clock * 3.4 - rq * 5.0), 3.2, float2(_Seed, rq * 3.0 - _Clock * 1.3));
                float strands = smoothstep(0.52, 0.80, swirl) * wall;
                float lip = exp(-Sq(d / 0.020)) + 0.35 * exp(-Sq(d / 0.07));
                float wisps = smoothstep(0.50, 0.85, Round(Turned(dir, _Clock * 1.1 + r * 4.0), 3.6, float2(4.0, r * 5.0 + _Clock))) * (1.0 - smoothstep(0.0, 0.26, d)) * step(0.0, d);
                float3 col = _Deep.rgb * hole + _Edge.rgb * (strands * hole * 0.55 + lip * 0.80 + wisps * 0.26) + _Lip.rgb * exp(-Sq(d / 0.010)) * 0.45 * smoothstep(0.35, 0.8, swirl);
                float fade = 1.0 - smoothstep(0.93, 1.0, r);
                return Out(col * fade, (max(hole * 0.985, wisps * 0.30) + lip * 0.2) * fade);
            }

            float4 Shadow(v2f i)
            {
                OnBoard(i);
                float2 p = i.uv * 2.0 - 1.0;   // +y: the way he goes
                float flow = _Clock * 2.2;
                p.x += (Noise(float2(p.y * 3.0 + flow, _Seed)) - 0.5) * 0.22 * saturate(0.5 - p.y);
                // A hooded head, shoulders, and a cloak that trails off in two torn tails.
                float head = length((p - float2(0, 0.52)) / float2(0.23, 0.27));
                float t = saturate((0.45 - p.y) / 1.35);
                float wide = 0.40 * smoothstep(0.0, 0.16, t) * (1.0 - 0.55 * t);
                float split = smoothstep(0.42, 1.0, t) * 0.30;
                float cloak = (abs(abs(p.x) - split) - wide * (1.0 - 0.55 * smoothstep(0.42, 1.0, t))) / 0.36 + 1.0;
                cloak = max(cloak, (p.y - 0.42) * 3.0 + 1.0);
                float body = min(head, cloak);
                float torn = (Cloud(float2(p.x * 4.0 + _Seed, p.y * 3.0 + flow)) - 0.5) * lerp(0.25, 1.25, t);
                float d = body + torn - 1.0;
                float end = 1.0 - smoothstep(0.72, 1.0, t);
                float dark = (1.0 - smoothstep(-0.16, 0.10, d)) * end;
                float rim = exp(-Sq((d + 0.02) / 0.085)) * end;
                float vein = smoothstep(0.62, 0.90, Cloud(float2(p.x * 7.0, p.y * 4.0 + flow * 1.8))) * dark;
                float room = (1.0 - smoothstep(0.90, 1.0, max(abs(p.x), abs(p.y))));
                float3 col = _Deep.rgb * dark + _Edge.rgb * (rim * 0.70 + vein * 0.26);
                return Out(col * room, (dark * 0.86 + rim * 0.12) * room);
            }

            // A lens-shaped slit through the middle, along x.
            float SlitFar(float2 p, float len, float wide)
            {
                float2 past = float2(max(abs(p.x) - len, 0.0), max(abs(p.y) - wide * saturate(1.0 - Sq(p.x / max(len, 1e-3))), 0.0));
                return length(past);   // (how far from it, all round: for its glow)
            }

            float Slit(float2 p, float len, float wide)
            {
                float along = saturate(1.0 - Sq(p.x / max(len, 1e-3)));
                return abs(p.y) - wide * along + (1.0 - step(abs(p.x), len)) * 10.0;
            }

            float4 Spot(v2f i)
            {
                OnBoard(i);
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float2 dir = p / max(r, 1e-4);
                float u = saturate(_Fill), pulse = 0.75 + 0.25 * sin(_Clock * 26.0);
                float inside = 1.0 - smoothstep(_Reach - 0.01, _Reach + 0.01, r);
                // The true reach, from the first frame; a second ring falling onto it.
                float rim = exp(-Sq((r - _Reach) / 0.012)) + 0.30 * exp(-Sq((r - _Reach) / 0.05));
                float at = lerp(_Reach * 1.22, _Reach, 1.0 - Sq(1.0 - u));
                float falling = exp(-Sq((r - at) / 0.010)) * (1.0 - u * 0.4);
                // The dark coming up through the boards.
                float torn = Round(Turned(dir, _Clock * 1.3), 3.0, float2(_Seed, r * 2.0 - _Clock)) - 0.5;
                float ink = 1.0 - smoothstep(-0.05, 0.03, r - _Reach * (0.25 + 0.72 * u) * (1.0 + torn * 0.35));
                float strands = smoothstep(0.55, 0.85, Round(Turned(dir, _Clock * 2.6 - r * 5.0), 3.4, float2(_Seed, r * 4.0 - _Clock * 2.0))) * ink;
                // The two cuts he is about to make, opening.
                float2 a = Turned(p, 0.7854), b = Turned(p, -0.7854);
                float len = _Reach * lerp(0.12, 0.98, 1.0 - Sq(1.0 - u)), wide = lerp(0.004, 0.034, u * u);
                float s = min(Slit(a, len, wide), Slit(b, len, wide));
                float cut = 1.0 - smoothstep(-0.004, 0.008, s), glow = exp(-max(s, 0.0) / 0.055);
                float3 col = _Deep.rgb * ink + _Edge.rgb * (rim * 0.85 * pulse + falling * 0.8 + strands * 0.36 + glow * 0.44 * u * inside + inside * (0.05 + 0.07 * u)) + _Lip.rgb * (cut * (0.45 + 0.75 * u) + rim * 0.12);
                return Out(col, saturate(ink * 0.62 * inside + rim * 0.25));
            }

            float4 Ribbon(v2f i)
            {
                float x = saturate(i.uv.x), y = i.uv.y;
                float smoke = Cloud(float2(x * 5.0 - _Clock * 2.6 + _Seed, y * 1.4 + _Seed * 3.0));
                float wide = abs(y) + (smoke - 0.5) * 0.75;
                float body = (1.0 - smoothstep(0.45, 0.78, wide));
                float ends = smoothstep(0.0, 0.30, x) * (1.0 - smoothstep(0.90, 1.0, x));
                float eaten = smoothstep(_Back - 0.12, _Back + 0.12, smoke * 0.75 + x * 0.25);
                float lit = exp(-Sq((wide - 0.58) / 0.10)), thread = smoothstep(0.66, 0.84, Noise(float2(x * 9.0 - _Clock * 5.0, y * 5.0 + _Seed)));
                float a = body * ends * eaten;
                float core = exp(-Sq(wide / 0.15));
                float3 col = _Deep.rgb * a * 0.6 + (_Edge.rgb * (lit * 0.40 + thread * body * 0.24 + body * 0.10) + _Lip.rgb * core * 0.13) * ends * eaten;
                return Out(col, a * 0.74);
            }

            float4 Cut(v2f i)
            {
                float u = i.uv.x, r = i.uv.y;
                float behind = _Front - u;
                clip(behind);
                float ends = smoothstep(0.0, 0.16, u) * (1.0 - smoothstep(0.90, 1.0, u));
                float tail = saturate(1.0 - behind / 0.85);
                float streak = Noise(float2(u * 4.0 + _Seed, r * 26.0)) * 0.6 + Noise(float2(u * 11.0, r * 70.0 + _Seed)) * 0.4;
                float eaten = smoothstep(_Back - 0.06, _Back + 0.18, streak * 0.8 + r * 0.2);
                float thin = lerp(0.99, 0.55, sin(saturate(u) * 3.14159));   // a crescent: thickest in the middle
                float inside = smoothstep(thin - 0.18, thin + 0.30, r);
                float edge = exp(-Sq((r - 0.955) / 0.020)), hair = exp(-Sq((r - 0.955) / 0.008));
                float hot = exp(-behind / 0.06);
                float dark = inside * (1.0 - smoothstep(0.93, 0.99, r)) * (0.55 + 0.45 * streak);
                float k = ends * eaten;
                float3 col = _Deep.rgb * dark + _Edge.rgb * (edge * 1.1 + inside * (0.14 + streak * 0.52) * tail + hot * inside * 0.6) + _Lip.rgb * (hair * 1.15 + hot * hot * edge * 0.9);
                return Out(col * k, (dark * 0.36 + edge * 0.35) * k);
            }

            float4 Scar(v2f i)
            {
                OnBoard(i);
                float2 p = i.uv * 2.0 - 1.0;
                float2 a = Turned(p, 0.7854), b = Turned(p, -0.7854);
                float grit = Noise(p * 42.0 + _Seed) * 0.6 + Noise(p * 95.0) * 0.4;
                float grow = saturate(_Fill);
                a.y += (Noise(float2(a.x * 9.0, _Seed)) - 0.5) * 0.020;
                b.y += (Noise(float2(b.x * 9.0, _Seed + 5.0)) - 0.5) * 0.020;
                float s = min(Slit(a, _Reach * grow, 0.030), Slit(b, _Reach * grow, 0.030)) + (grit - 0.5) * 0.018;
                float cut = 1.0 - smoothstep(-0.006, 0.006, s), soot = exp(-max(s, 0.0) / 0.05) * smoothstep(0.25, 0.7, grit);
                float deep = 1.0 - smoothstep(-0.028, -0.004, s);
                float ember = cut * smoothstep(0.30, 0.75, grit + _Heat * 0.25) * _Heat;
                float3 col = _Deep.rgb * cut * 0.5 + _Edge.rgb * (ember * 0.9 + exp(-max(s, 0.0) / 0.035) * _Heat * 0.22 + exp(-Sq((s + 0.002) / 0.006)) * (0.35 + 0.65 * grit) * 0.34) + _Lip.rgb * deep * _Heat * _Heat * 0.9;
                return Out(col, cut * 0.84 + soot * 0.40);
            }

            // The screen's own place: y -1..1, square units, 0 its middle.
            float2 OnScreen(v2f i) { return (i.screen.xy / i.screen.w * 2.0 - 1.0) * float2(_ScreenParams.x / _ScreenParams.y, 1.0); }

            // The sword across a corner, one after the other round the screen, points all the same way round. x: how far out from
            // its middle, toward the corner; y: along it to its point; z: half its breadth there. They slide in along
            // themselves as the dark goes.
            float3 Blades(float2 p)
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float out_ = (abs(p.x) + abs(p.y)) * 0.70711 - ((aspect + 1.0) * 0.70711 - lerp(0.36, 0.43, saturate(_Close)));
                float to = (abs(p.x) - abs(p.y) - (aspect - 1.0)) * 0.70711 * (p.x * p.y > 0.0 ? 1.0 : -1.0);
                float point_ = 0.27 + min(_Close, 0.0) * 0.45 + 0.05 * saturate(_Close);
                return float3(out_, point_ - to, 0.036 * saturate((point_ - to) / 0.14));
            }

            // What is drawn over the board from below ends at the blades.
            float Window(v2f i)
            {
                float3 b = Blades(OnScreen(i));
                return (1.0 - smoothstep(-0.02, 0.10, b.x)) * (1.0 - step(abs(b.x), b.z) * step(0.0, b.y));
            }

            float Seen(float2 uv)
            {
                float3 c = tex2Dlod(_CameraOpaqueTexture, float4(uv, 0, 0)).rgb;
                return dot(min(c, 4.0), float3(0.30, 0.55, 0.15));
            }

            // His silver, from the obsidian of his X up to white.
            float3 Silver(float g)
            {
                float3 mid = _Edge.rgb * 0.24, high = _Edge.rgb * 0.95;
                return g < 0.5 ? lerp(_Deep.rgb * 0.6, mid, g / 0.5) : lerp(mid, high, saturate((g - 0.5) / 0.6));
            }

            float4 Sight(v2f i)
            {
                float2 uv = i.screen.xy / i.screen.w, p = OnScreen(i);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                // Along and across the grain of the steel: a bishop's diagonal.
                float along = (p.x + p.y) * 0.70711, across = (p.x - p.y) * 0.70711;
                float3 col = 0.0;
                float cover = 0.0;
                if (_Power > 0.0)
                {
                    float2 px = 1.5 / _ScreenParams.xy;
                    float l = Seen(uv), x0 = Seen(uv - float2(px.x, 0)), x1 = Seen(uv + float2(px.x, 0)), y0 = Seen(uv - float2(0, px.y)), y1 = Seen(uv + float2(0, px.y));
                    float soft = (l * 2.0 + x0 + x1 + y0 + y1) / 6.0;
                    float etched = saturate((abs(x1 - x0) + abs(y1 - y0)) * 6.0 / (soft * 3.0 + 0.12));
                    // Near things clear, far ones sunk in the dark.
                    float depth = LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(uv, 0, 0)).r);
                    float near = exp(-depth / 11.0);
                    float g = pow(saturate(soft * (0.8 + 2.0 * near) + 0.006), 0.66) * (0.34 + 0.56 * near) + etched * 0.26 * (0.30 + near);
                    // The board's underside: his silver squares and the obsidian ones between them.
                    float3 ray = i.world - _WorldSpaceCameraPos, there = _WorldSpaceCameraPos + ray * (depth / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 1e-4));
                    float2 square = floor(there.xz / max(_Board.y, 0.01) + _Board.x);
                    float light = 1.0 - fmod(abs(square.x + square.y), 2.0);
                    float under = _Board.w * (1.0 - smoothstep(0.10, 0.20, abs(there.y - _Board.z)));
                    g = lerp(g, g * lerp(0.62, 1.0, light) + light * (0.055 + 0.20 * near), under);
                    // The steel's polish, and now and then a gleam that runs over it.
                    g *= 0.95 + 0.10 * Noise(float2(along * 1.3, across * 46.0));
                    float run = frac(_Clock * 0.30) * 7.0 - 2.6;
                    g += (0.075 * exp(-Sq((across - run) / 0.16)) + 0.05 * exp(-Sq((across - run - 0.30) / 0.045))) * (0.35 + soft);
                    col = Silver(saturate(g)) * (1.0 - smoothstep(0.55, 1.35, length(p / float2(aspect * 0.86, 1.0))) * 0.72);
                    // The swords across the corners: two facets and the ridge between them, a bright edge; the dark behind them.
                    float3 b = Blades(p);
                    float wide = b.z, fine = fwidth(b.x) + 1e-5;
                    float behind = smoothstep(-0.02, 0.10, b.x);
                    col *= 1.0 - 0.90 * behind;
                    float on = (1.0 - smoothstep(wide - fine, wide + fine * 0.5, abs(b.x))) * step(0.0, b.y);
                    float brushed = 0.80 + 0.40 * Noise(float2(b.y * 3.0, b.x * 260.0));
                    float glint = exp(-Sq((b.y - 0.35 - 0.42 * sin(_Clock * 0.8)) / 0.07));
                    float facet = b.x < 0.0 ? 0.56 : 0.17;
                    float3 steel = _Edge.rgb * (facet * brushed + glint * 0.30) + _Lip.rgb * (exp(-Sq(b.x / 0.0022)) * 0.16 + exp(-Sq((abs(b.x) - wide + 0.0035) / 0.003)) * (b.x < 0.0 ? 0.42 : 0.16));
                    col = lerp(col * (1.0 - 0.55 * exp(-max(abs(b.x) - wide, 0.0) / 0.03) * step(-0.02, b.y)), steel, on);
                    cover = 1.0;
                }
                // The dark cut open: along one diagonal, along the other, and its four pieces draw apart.
                if (_Back < 0.999)
                {
                    float gap = _Back * 1.45, s = abs(abs(p.x) - abs(p.y)) * 0.70711;
                    float dark = smoothstep(gap - 0.002, gap + 0.004, s);
                    if (_Back <= 0.0) dark = 1.0;
                    float first = step(along, lerp(-1.7, 1.7, saturate(_Front * 1.7))), second = step(across, lerp(-1.7, 1.7, saturate(_Front * 1.7 - 0.7)));
                    float line_ = _Back > 0.0 ? exp(-Sq((s - gap) / 0.007)) : max(exp(-Sq(across / 0.007)) * first, exp(-Sq(along / 0.007)) * second);
                    float haze = _Back > 0.0 ? exp(-max(s - gap, 0.0) / 0.05) * dark : max(exp(-abs(across) / 0.035) * first, exp(-abs(along) / 0.035) * second);
                    col = col * (1.0 - dark) + _Deep.rgb * 0.4 * dark + (_Lip.rgb * line_ * 0.95 + _Edge.rgb * haze * 0.20) * (1.0 - 0.6 * _Back);
                    cover = max(cover, max(dark, line_ * 0.4));
                }
                // The shadow: closes from the edges in, torn, and lets go again.
                float ink = 0.0;
                if (_Ink > 0.001)
                {
                    float2 dir = p / max(length(p), 1e-4);
                    float torn = (Cloud(dir * 2.4 + float2(_Seed, _Clock * 1.7)) - 0.5) * 0.9 + (Cloud(p * 3.0 + _Clock) - 0.5) * 0.35;
                    float hole = lerp(2.5, -0.55, _Ink) + torn * 0.8;
                    ink = smoothstep(hole - 0.03, hole + 0.10, length(p));
                    float rim = exp(-Sq((length(p) - hole) / 0.05)) * (1.0 - ink * 0.6);
                    col = col * (1.0 - ink) + _Deep.rgb * 0.4 * ink + _Edge.rgb * rim * 0.24 * step(0.02, _Ink) * (1.0 - _Ink);
                }
                return Out(col, max(cover, ink));
            }

            // A piece of polished silver, lit from within the reach.
            float4 Figure(v2f i)
            {
                float3 n = i.normal / max(length(i.normal), 1e-4), e = _WorldSpaceCameraPos - i.world;
                float f = saturate(abs(dot(n, e / max(length(e), 1e-4))));
                float rim = pow(1.0 - f, 2.2);
                if (_Kind > 1.5)
                {
                    // Himself: blued steel with a bright edge, only what is not behind the rest of him (nothing writes depth here).
                    float2 uv = i.screen.xy / i.screen.w;
                    clip(LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(uv, 0, 0)).r) + 0.05 - i.screen.w);
                    float key = saturate(dot(n, normalize(float3(0.45, -0.70, -0.40))) * 0.5 + 0.5);
                    return Out(_Edge.rgb * (0.05 + 0.30 * key * key * key) + _Lip.rgb * rim * 0.60, 0.92);
                }
                if (_Kind > 0.5) return Out(_Edge.rgb * (rim * 0.34 + 0.03), rim * 0.20 + 0.10);
                float beat = _Fill * (0.55 + 0.45 * sin(_Clock * 20.0));
                float slide = i.world.y * 0.5 + (i.world.x + i.world.z) * 0.35;
                float gleam = exp(-Sq((frac(slide - _Clock * 0.55) - 0.5) / 0.06)) * 0.26;
                float side = saturate(dot(n, normalize(float3(-0.55, 0.30, -0.78))) * 0.5 + 0.5);
                float lit = 0.05 + 0.62 * side * side * side + gleam + beat * 0.22;
                float3 col = _Edge.rgb * lit + _Lip.rgb * (rim * (0.40 + 0.35 * _Fill) + beat * 0.08);
                return Out(col, 0.94);
            }

            float4 Under(v2f i)
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p), a = atan2(p.x, p.y) / 6.28319 + 0.5, u = saturate(_Fill);
                float w = fwidth(r) * 1.2 + 0.004;
                float2 xa = Turned(p, 0.7854), xb = Turned(p, -0.7854);
                if (_Kind > 0.5)
                {
                    // The square under a foe's feet, filled once it is inside the reach.
                    float box = max(abs(p.x), abs(p.y)), at = 0.70;
                    float thin = lerp(0.014, 0.022, u), edge = 1.0 - smoothstep(thin, thin + w, abs(box - at));
                    float wash = (1.0 - smoothstep(at - 0.02, at, box)) * (0.05 + 0.20 * u);
                    float beat = 0.85 + 0.15 * sin(_Clock * 20.0);
                    float3 c = _Edge.rgb * (edge * lerp(0.55, 0.80, u) + wash * beat) + _Lip.rgb * edge * 0.25 * u * beat;
                    return Out(c, saturate(edge * 0.35 + wash));
                }
                // His reach: a ring worn thin where his time has gone.
                float left = smoothstep(-0.004, 0.004, _Left - a) * step(0.005, _Left);
                float thick = lerp(0.006, 0.019, left);
                float rim = 1.0 - smoothstep(thick, thick + w, abs(r - _Reach));
                float inner = 1.0 - smoothstep(0.003, 0.003 + w, abs(r - _Reach * 0.93));
                float end = exp(-Sq(length(p - _Reach * float2(sin((_Left - 0.5) * 6.28319), cos((_Left - 0.5) * 6.28319))) / 0.035)) * step(0.005, _Left);
                // The two cuts he will come up with: short in his hands, out to the reach once the spot is fixed.
                float len = _Reach * lerp(0.24, 0.98, 1.0 - Sq(1.0 - u)), wide = lerp(0.012, 0.026, u);
                float s = min(Slit(xa, len, wide), Slit(xb, len, wide));
                float cut = 1.0 - smoothstep(-0.003, w, s), glow = exp(-min(SlitFar(xa, len, wide), SlitFar(xb, len, wide)) / 0.04);
                float inside = 1.0 - smoothstep(_Reach - 0.02, _Reach, r);
                float beat = 0.7 + 0.3 * sin(_Clock * 28.0);
                float3 col = _Edge.rgb * (rim * lerp(0.42, 1.0, left) + inner * 0.22 + glow * (0.12 + 0.16 * u) * inside + inside * (0.03 + 0.09 * u * beat)) + _Lip.rgb * (cut * (0.50 + 0.25 * u) + end * 0.8);
                return Out(col, saturate(rim * 0.35 + cut * 0.4 + inside * 0.06));
            }

            float4 frag(v2f i) : SV_Target
            {
            #if defined(SHADE_SHADOW)
                return Shadow(i);
            #elif defined(SHADE_SPOT)
                return Spot(i);
            #elif defined(SHADE_RIBBON)
                return Ribbon(i);
            #elif defined(SHADE_CUT)
                return Cut(i);
            #elif defined(SHADE_SCAR)
                return Scar(i);
            #elif defined(SHADE_SIGHT)
                return Sight(i);
            #elif defined(SHADE_SEEN)
                return Figure(i) * Window(i);
            #elif defined(SHADE_UNDER)
                return Under(i) * Window(i);
            #else
                return Pool(i);
            #endif
            }
            ENDCG
        }
    }
}
