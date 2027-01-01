// The ultimates of Sword Fight drawn again as its skills are (2027-01-01, R1028; the user: "지금 궁극기는 수학 도형 같아서 스킬과 따로
// 놀아 … 빛으로 그린 고리 · 부채꼴 · 곧은 띠 대신 갈라진 판 · 칼자국 · 나무 조각 · 연기 · 두께 있는 초승달"): the board itself breaks, and
// the piece's light leaks out of it. The king's first (킹 워크); PawnRushSkillFx.UltBreak.cs drives it. A keyword a look:
// FLOOR   - one flat quad over the whole board (uv = its place on it). _MainTex is baked (Tools/make-sword-ult-cracks.py): R how
//           far the nearest split's edge is, G how hard the board must be struck there for that split to open (0 the seams between
//           the squares .. 1 the finest), B how a plate of wood leans, A each plate's own number. How hard it IS struck comes from
//           three places: the key (_Cast: from the caster's feet out along the seams), the blows left on it (_Map, 128 x 128 over
//           the board: R how hard, G how hot) and the fan of a wave (_FanAt, _FanWay, _FanNow: the exact reach the rule uses, its
//           outline a split of its own).
// RIM     - a quad over one square: only its edge, iron out of the fire (the square an enemy stands on). _Heat 1 fresh .. 0 cold.
// PIT     - a quad over one square that has lifted out: down into the hole, light at the bottom.
// CROWN   - a ring wall (u in a crown's points, v in metres of its own height): the crown of 왕명 (SwordDecree.shader's), going out
//           with the wave and broken where it hits someone (_Broken: u, how far 0..1, how wide in points; three of them).
// MOON    - the thick crescent his sword throws. The mesh is a plain grid (uv: -1..1 along it, 0..1 round its section); the
//           vertices are placed here. _Front m: how far it has gone; _Half: half its angle; _Thick m: how wide and how tall.
// METAL   - pieces of the crown (any mesh, its normals).
// GROOVE  - a ribbon on the floor (uv: 0..1 across, m along; colour.r how fresh 1..0): what his sword's tip leaves behind it.
// Light is added over a cover of dark, premultiplied, as Sword Third. The colours are properties, so a foe's turns red on the other
// side's screens by itself (SkillTeamTint); what is wood or red-hot iron is a vector and stays.
Shader "ChessFight/Sword Ult Break"
{
    Properties
    {
        _MainTex ("Splits (baked, linear)", 2D) = "gray" {}
        _Map ("Blows left on the board", 2D) = "black" {}
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Deep ("Deep", Color) = (0.34, 0.2, 0.05, 1)
        _Warm ("How much redder weak light is (1 fire, 0 steel)", Range(0, 1)) = 1
        _Wood ("Torn wood", Vector) = (0.68, 0.6, 0.5, 1)
        _Lit ("How much light the wood gets", Range(0, 1)) = 1
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Heat ("Heat", Float) = 0
        _Flare ("Flare", Float) = 0
        _Front ("Front (m)", Float) = 0
        _Half ("Half (floor: the board's half side, m; moon: half its angle)", Float) = 8
        _Thick ("Moon (width, height, up, sweep); floor (its middle x, z, how far the fan's outline is out, m)", Vector) = (0.9, 0.5, 1, 0.3)
        _Cast ("The key (x, z, front m, strength)", Vector) = (0, 0, 0, 0)
        _Now ("The caster (x, z, near light, far light)", Vector) = (0, 0, 0, 0)
        _FanAt ("Fan (x, z, reach m, half angle)", Vector) = (0, 0, 8, 0.61)
        _FanWay ("Fan (way x, z, front m, how hard)", Vector) = (0, 1, 0, 0)
        _FanNow ("Fan (heat, its outline's heat, a flash, how far out the flash is, m)", Vector) = (0, 0, 0, 0)
        _Here ("Squares there are (16 bits each two ranks)", Vector) = (65535, 65535, 65535, 65535)
        _Broken0 ("Crown broken (u, how far, how wide, 0)", Vector) = (0, 0, 0, 0)
        _Broken1 ("", Vector) = (0, 0, 0, 0)
        _Broken2 ("", Vector) = (0, 0, 0, 0)
        _Burst ("Burst", Range(0, 1)) = 0
        _Clock ("Clock (s)", Float) = 0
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
            #pragma target 4.0
            #pragma multi_compile_local BREAK_FLOOR BREAK_RIM BREAK_PIT BREAK_CROWN BREAK_MOON BREAK_METAL BREAK_GROOVE
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Map;
            float4 _MainTex_TexelSize;
            float4 _Edge, _Lip, _Deep, _Wood, _Thick, _Cast, _Now, _FanAt, _FanWay, _FanNow, _Here, _Broken0, _Broken1, _Broken2;
            float _Warm, _Lit, _Alpha, _Heat, _Flare, _Front, _Half, _Burst, _Clock;

            // The bake's own number (m).
            static const float Spread = 0.10;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 color : TEXCOORD3;
            };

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

            float Sq(float x) { return x * x; }

            // Light as embers give it: what is only just warm is redder than what is hot (a gold turned down is olive, not fire).
            float3 Burn(float h) { return _Edge.rgb * h * lerp(float3(1.0, 1.0, 1.0), lerp(float3(1.0, 0.62, 0.36), float3(1.0, 1.0, 1.0), saturate(h * 0.95)), _Warm); }
            // 0 in the show's night .. 1 with the room's lights on: what glows is not brighter than the room.
            float Day() { return saturate((_Lit - 0.17) / 0.55); }

            v2f vert(appdata v)
            {
                v2f o;
                float3 at = v.vertex.xyz, n = v.normal;
            #if defined(BREAK_MOON)
                // Along it u -1..1, round its section v 0..1 (0 its cutting edge, 0.5 its back). Widest a little ahead of the
                // middle, nothing at its tips; its tips hang back behind its middle.
                float u = v.uv.x, turn = v.uv.y * 6.2831853;
                float body = pow(saturate(1.0 - u * u), 0.72);
                float a = u * _Half;
                float across = cos(turn);                                    // 1 the edge .. -1 the back
                float edge = across > 0.0 ? across : across * 1.25;
                float lift = sin(turn) * pow(saturate(1.0 - abs(across) * 0.86), 0.65);
                float r = _Front - _Thick.w * u * u - _Thick.x * 0.5 * body * (1.0 - edge) + _Thick.x * 0.06 * sin(u * 9.0) * body * saturate(-across);
                r = max(r, 0.05);
                float up = _Thick.z + lift * _Thick.y * 0.5 * body - u * 0.22 * _Thick.z;
                float3 way = float3(sin(a), 0.0, cos(a));
                at = way * r + float3(0, up, 0);
                n = normalize(way * across * 0.5 + float3(0, sign(lift + 1e-4) * (0.35 + abs(lift)), 0));
            #endif
                o.world = mul(unity_ObjectToWorld, float4(at, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, n) + 1e-5);
                o.color = v.color;
                return o;
            }

            // Gold by what it mirrors: a dark room below, a warm ceiling above, a bright strip between (as 왕명's crown).
            float3 Gold(float3 n, float3 view)
            {
                float3 m = reflect(-view, n);
                float sky = smoothstep(-0.25, 0.75, m.y);
                float strip = exp(-Sq((m.y - 0.42) / 0.10)) + 0.6 * exp(-Sq((m.y + 0.05) / 0.06));
                float rim = pow(1.0 - saturate(abs(dot(n, view))), 3.0);
                return lerp(_Deep.rgb * 0.75, _Edge.rgb * 0.52, sky) + _Lip.rgb * strip * 0.34 + _Edge.rgb * rim * 0.32;
            }

            // ------------------------------------------------------------------------------------------ the board

            float There(float2 w)
            {
                float2 c = floor(w / (_Half * 0.25)) + 4.0;
                if (min(c.x, c.y) < 0.0 || max(c.x, c.y) > 7.0) return 0.0;
                uint row = (uint)c.y, bits = (uint)(row < 2 ? _Here.x : row < 4 ? _Here.y : row < 6 ? _Here.z : _Here.w);
                return (bits >> ((row & 1) * 8 + (uint)c.x)) & 1;
            }

            // The wave's fan at a place: x how hard it is struck there, y m to its outline (jagged), z whether the outline has come
            // that far, w m from the king.
            float4 Fan(float2 w)
            {
                float2 d = w - _FanAt.xy;
                float2 way = _FanWay.xy;
                float along = dot(d, way), over = dot(d, float2(way.y, -way.x));
                float r = length(d), a = atan2(over, along);
                // Torn, not ruled: the outline wanders a hand's breadth either way of the true one.
                float jag = (Noise(d * 2.3 + 11.0) - 0.5) * 0.13 + (Noise(d * 7.1) - 0.5) * 0.07;
                float side = r * sin(min(abs(abs(a) - _FanAt.w), 1.5707)), arc = abs(r - _FanAt.z);
                float past = max(r - _FanAt.z, r * sin(clamp(abs(a) - _FanAt.w, -1.5707, 1.5707)));   // below 0 in the fan
                float behind = _FanWay.z - r;
                float in01 = 1.0 - smoothstep(-0.05, 0.10, past + jag);
                float hard = in01 * smoothstep(0.0, 0.7, behind + (Noise(d * 1.7) - 0.5) * 0.8) * (0.94 - 0.30 * r / max(_FanAt.z, 0.1));
                float outline = past > 0.0 ? past : min(side, arc);
                return float4(hard * saturate(_FanWay.w), abs(outline + jag * 0.5), smoothstep(-0.1, 0.4, _Thick.z - r + (arc < side ? 0.3 : 0.0)), r);
            }

            float4 Floor(v2f i)
            {
                float2 w = i.world.xz - _Thick.xy;
                float2 uv = i.uv;
                if (There(w) < 0.5) discard;
                float4 s = tex2D(_MainTex, uv);
                float2 wob = float2(Noise(w * 3.7) - 0.5, Noise(w * 3.7 + 31.0) - 0.5) * 0.012;
                float4 blow = tex2D(_Map, uv + wob);

                // How hard it is struck here.
                float2 fc = abs(w - _Cast.xy);
                float rc = length(fc);
                // (along the seams: a split goes round the squares, not across them)
                float seamway = max(fc.x, fc.y) * 0.45 + (fc.x + fc.y) * 0.55 + (Noise(w * 0.9) - 0.5) * 1.4;
                float behindC = _Cast.z - seamway;
                float hardC = smoothstep(0.0, 1.0, behindC) * (0.15 + 0.62 * exp(-Sq(rc / 1.5))) * _Cast.w;
                float4 fan = Fan(w);
                float hard = max(max(hardC, blow.r * 1.1), fan.x);

                // How far the split's edge is, for what has opened: a split whose strength has not been met stays shut.
                float shut = 1.0 - smoothstep(0.0, 0.10, hard - s.g * 0.98);
                float hot = 0.0;
                float nearC = _Now.z * exp(-length(w - _Now.xy) / 2.6) + _Now.w;
                float breath = 0.84 + 0.16 * sin(_Clock * 5.0 - rc * 1.7 + s.a * 4.0);
                hot += nearC * breath * smoothstep(0.0, 1.0, behindC) * saturate(_Cast.w * 3.0);
                float tip = exp(-Sq((behindC - 0.35) / 0.45)) * step(0.01, _Cast.z) * _Cast.w;
                hot += tip * 1.5;
                hot += blow.g * 2.0 * (0.9 + 0.1 * breath);
                float fanTip = exp(-Sq((fan.w - _FanNow.w + 0.25) / 0.45)) * fan.x;
                hot += fan.x * _FanNow.x * (0.75 + 0.5 * s.a) + fanTip * _FanNow.z;

                float swell = 0.006 * saturate(hot - 0.4);
                float d = (0.5 - s.r) * 2.0 * Spread + 0.055 * shut - swell;
                // The fan's own outline: a split where none was baked.
                float cut = fan.y - (0.013 + 0.012 * Noise(w * 9.0) + 0.006 * _FanNow.y) + 0.06 * (1.0 - fan.z * saturate(_FanWay.w * 4.0));
                float isCut = step(cut, d);
                d = min(d, cut);
                hot = lerp(hot, max(hot, _FanNow.y), isCut);
                float open = lerp(1.0 - shut, fan.z * saturate(_FanWay.w * 4.0), isCut);
                hot *= lerp(1.0, 0.45, Day());

                float aa = max(fwidth(w.x) + fwidth(w.y), 1e-4) * 0.55;
                float inside = 1.0 - smoothstep(-aa, aa, d);

                // Down the split along the eye's way: where that comes out under the far lip there is a wall, else the depth.
                float3 eye = _WorldSpaceCameraPos - i.world;
                float2 slide = -eye.xz / max(eye.y, 0.35 * length(eye));
                float db = (0.5 - tex2D(_MainTex, uv + slide * 0.05 / (2.0 * _Half)).r) * 2.0 * Spread + 0.055 * shut - swell;
                db = lerp(db, d + 0.02, isCut);
                float wall = inside * smoothstep(-0.004, 0.006, db), deep = inside - wall;
                float down = saturate(-d / max(db - d, 1e-3));

                // Which way the edge faces: a pale torn lip on the side the light reaches, a dark one on the other.
                float2 e = float2(_MainTex_TexelSize.x * 1.5, 0.0);
                float2 g = float2(tex2D(_MainTex, uv - e.xy).r - tex2D(_MainTex, uv + e.xy).r, tex2D(_MainTex, uv - e.yx).r - tex2D(_MainTex, uv + e.yx).r);
                float lit = -dot(normalize(g + 1e-5), normalize(float2(-0.6, 0.8)));
                float grain = 0.75 + 0.5 * Noise(w * float2(90.0, 34.0));
                float lip = (1.0 - inside) * (1.0 - smoothstep(0.001, 0.012 * grain, d)) * open;
                float far0 = max(d, 0.0);
                float shade = (1.0 - inside) * exp(-far0 / 0.045) * open;
                float3 wood = _Wood.rgb * _Lit;

                float3 col = 0.0;
                float cover = 0.0;
                // The plates first, where it was struck hard: leaning to the light a little paler, away from it a little darker, and
                // lit from below at their edges.
                float loose = smoothstep(0.45, 0.8, hard);
                float leans = (s.b - 0.5) * 2.0 * loose * (1.0 - inside);
                col += wood * saturate(leans) * 0.30;
                cover += saturate(-leans) * 0.55 + shade * 0.55;
                cover = lerp(cover, 0.85, lip);
                col = lerp(col, wood * (0.48 + 0.60 * lit) + Burn(hot) * 0.10, lip * 0.9);
                // In the split: raw wood lit from below, the bottom dark and then all light.
                cover = lerp(cover, 1.0, inside);
                float core = deep * (0.12 + 0.88 * smoothstep(0.002, 0.018, -db));
                float3 side = wood * lerp(0.30 + 0.34 * saturate(lit), 0.05, smoothstep(0.0, 0.55, down)) + Burn(hot) * 0.8 * down * down;
                col = lerp(col, _Wood.rgb * float3(0.05, 0.035, 0.02) * deep + side * wall, inside);
                col += Burn(hot) * core * 1.45 + _Lip.rgb * core * saturate(hot - 0.8) * 0.9;
                // What leaks out lies on the wood beside it.
                float lies = 0.42 * exp(-far0 / 0.016) + 0.20 * max(exp(-far0 / 0.045) - 0.11, 0.0);
                col += Burn(lies * open * hot * 1.1) * (1.0 - inside) * 0.62;
                return float4(col, saturate(cover));
            }

            // ------------------------------------------------------------------------------------------ one square

            float4 Rim(v2f i)
            {
                // m from the square's middle; how far in from its edge.
                float2 q = (i.uv - 0.5) * 2.0 * _Half;
                float side = _Thick.x;                       // half the square's side
                float in0 = side - max(abs(q.x), abs(q.y));
                float along = abs(q.x) > abs(q.y) ? q.y : q.x;
                float2 cell = float2(along, abs(q.x) > abs(q.y) ? sign(q.x) * 3.0 : sign(q.y) * 7.0);
                if (_Thick.y > 0.5)
                {
                    // Round (where the knight comes down): the same iron, broken as the board breaks; on the board only (_Broken0).
                    float turn = atan2(q.y, q.x);
                    cell = float2(turn * side, 11.0);
                    in0 = side - length(q) + 0.10 * (Noise(float2(turn * 3.2, 5.0)) - 0.5) + 0.05 * (Noise(float2(turn * 9.0, 2.0)) - 0.5);
                    clip(min(min(i.world.x - _Broken0.x, i.world.z - _Broken0.y), min(_Broken0.z - i.world.x, _Broken0.w - i.world.z)));
                }
                float torn = 0.030 * (Noise(cell * float2(7.0, 5.0)) - 0.5) + 0.022 * (Noise(cell * float2(23.0, 5.0)) - 0.5);
                float wide = 0.105 + torn + 0.02 * _Flare;
                float aa = max(fwidth(in0), 1e-4);
                float on = smoothstep(-aa, aa, in0) * (1.0 - smoothstep(wide - aa - 0.012, wide + aa, in0));
                // The heat: the fire is in the gap between the squares, so the outer edge is hottest; patches cool sooner; scale on it.
                float patches = 0.55 + 0.75 * Noise(cell * float2(2.6, 3.0) + _Clock * 0.25);
                float t = _Heat * patches * (1.0 - 0.55 * saturate(in0 / max(wide, 0.01)));
                float scale = smoothstep(0.52, 0.72, Noise(q * 38.0)) * 0.6 + smoothstep(0.6, 0.8, Noise(q * 90.0)) * 0.3;
                t *= 1.0 - scale * 0.7;
                float3 glow = float3(1.35, 0.10, 0.015) * smoothstep(0.05, 0.75, t) + float3(1.1, 0.42, 0.04) * smoothstep(0.55, 1.15, t) + float3(0.9, 0.8, 0.35) * smoothstep(1.0, 1.7, t);
                float3 iron = float3(0.045, 0.04, 0.04) * (0.6 + 0.8 * Noise(q * 60.0)) * (0.35 + 0.65 * _Lit);
                float live = saturate(_Heat * 3.0);
                float3 col = (iron + glow) * on;
                float past = in0 < 0.0 ? -in0 : max(in0 - wide, 0.0);
                float lies = (1.0 - on) * (0.30 * exp(-past / 0.05) + 0.10 * max(exp(-past / 0.16) - 0.05, 0.0));
                col += float3(1.2, 0.13, 0.02) * lies * saturate(t + 0.3 * _Heat) * live;
                return float4(col, on * 0.94 + (1.0 - on) * 0.35 * exp(-past / 0.03)) * live;
            }

            float4 Pit(v2f i)
            {
                float2 q = (i.uv - 0.5) * 2.0 * _Half;
                float side = _Thick.x;
                float torn = 0.05 * (Noise(q * 5.0) - 0.5) + 0.03 * (Noise(q * 19.0) - 0.5);
                float in0 = side + torn - max(abs(q.x), abs(q.y));
                float aa = max(fwidth(in0), 1e-4);
                float on = smoothstep(-aa, aa, in0);
                float3 dir = normalize(i.world - _WorldSpaceCameraPos);
                dir.y = min(dir.y, -0.02);
                // The eye's way down into a box _Thick.y deep.
                float2 tw = ((dir.xz > 0.0 ? side : -side) - q) / (abs(dir.xz) > 1e-4 ? dir.xz : 1e-4);
                float hitWall = min(max(tw.x, 0.0), max(tw.y, 0.0)), hitFloor = _Thick.y / -dir.y;
                float reach = min(hitWall, hitFloor);
                float3 p = float3(q.x, 0.0, q.y) + dir * reach;
                float deep01 = saturate(-p.y / _Thick.y);
                float grainy = 0.7 + 0.5 * Noise(float2((p.x + p.z) * 14.0, p.y * 60.0));
                float embers = Noise(p.xz * 3.1 + 3.0) * Noise(p.xz * 11.0 + float2(0.0, _Clock * 0.35));
                float3 wall = _Wood.rgb * float3(1.0, 0.80, 0.60) * (0.010 + 0.20 * _Lit * Sq(Sq(saturate(1.0 - deep01 * 1.6)))) * grainy + Burn(_Heat * grainy * deep01 * deep01 * deep01 * 0.55);
                float3 bottom = _Wood.rgb * 0.012 + Burn(_Heat * (0.02 + 2.2 * embers * embers));
                float3 col = hitWall < hitFloor ? wall : bottom;
                float lip = on * (1.0 - smoothstep(0.0, 0.02, in0));
                col = lerp(col, _Wood.rgb * (0.12 + 0.5 * _Lit), lip * 0.7) + Burn(_Heat * 0.30 * exp(-in0 / 0.05)) * on;
                return float4(col * on, on);
            }

            // ------------------------------------------------------------------------------------------ the crown

            static const float Step = 1.5707963;
            float Top(float x)
            {
                float low = abs(abs(x) - Step * 0.5);
                float a = 0.52 * pow(saturate(1.0 - abs(x) / 0.46), 1.75);
                float b = 0.25 * pow(saturate(1.0 - low / 0.32), 1.6);
                return 0.235 + max(a, b);
            }

            // Below 0 on the crown; and how far it stands out of its own wall there (relief). As SwordDecree.shader's.
            float Body(float2 p, out float relief)
            {
                float t = Top(p.x), t2 = Top(p.x + 0.01);
                float slope = (t2 - t) / 0.01;
                float d = (p.y - t) / sqrt(1.0 + slope * slope);
                float low = abs(abs(p.x) - Step * 0.5);
                float ball = length(float2(p.x, p.y - 0.80)) - 0.062;
                float small = length(float2(low, p.y - 0.515)) - 0.042;
                float e = min(d, min(ball, small));
                e = max(e, -p.y);
                float edge = 1.0 - smoothstep(0.0, 0.045, abs(d + 0.034));
                float bands = (1.0 - smoothstep(0.0, 0.026, abs(p.y - 0.032))) + (1.0 - smoothstep(0.0, 0.022, abs(p.y - 0.205)));
                float orb = sqrt(saturate(1.0 - Sq((ball + 0.062) / 0.062))) + sqrt(saturate(1.0 - Sq((small + 0.042) / 0.042)));
                float2 g = float2(p.x / 0.085, (p.y - 0.118) / 0.052);
                float2 k = float2(low / 0.05, (p.y - 0.118) / 0.04);
                float set = (1.0 - smoothstep(0.0, 0.3, abs(length(g) - 1.12))) + (1.0 - smoothstep(0.0, 0.35, abs(length(k) - 1.15)));
                relief = 0.016 * edge + 0.018 * saturate(bands) + 0.05 * saturate(orb) + 0.012 * saturate(set);
                return e;
            }

            // Gone round where it met someone: broken off along straight breaks, the break's face bright.
            float Break(float2 p, float4 b)
            {
                if (b.y <= 0.0) return 9.0;
                float2 q = float2((p.x - b.x) * Step, p.y - 0.30);
                float ang = atan2(q.y, q.x);
                float jag = 0.16 * (abs(frac(ang * 1.75 + b.x) - 0.5) * 2.0) + 0.10 * Noise(q * 7.0 + b.x * 5.0);
                return length(q) + jag - b.z * (1.0 - Sq(1.0 - b.y));
            }

            float4 Crown(v2f i, float face)
            {
                float2 p = float2((frac(i.uv.x) - 0.5) * Step, i.uv.y);
                float relief, rx, ry;
                float d = Body(p, relief);
                Body(p + float2(0.006, 0.0), rx);
                Body(p + float2(0.0, 0.006), ry);
                float aa = max(fwidth(p.y), 1e-4);
                float on = 1.0 - smoothstep(-aa, aa, d);
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 N = i.normal * (face > 0.0 ? 1.0 : -1.0);
                if (dot(N, view) < 0.0) N = -N;
                float3 round3 = normalize(cross(float3(0, 1, 0), i.normal));
                float2 bump = float2(relief - rx, relief - ry) / 0.006;
                float3 n = normalize(N + round3 * bump.x * 0.9 + float3(0, 1, 0) * bump.y * 0.9);
                float3 col = Gold(n, view);
                float low = abs(abs(p.x) - Step * 0.5);
                float gem = 1.0 - smoothstep(0.9, 1.0, length(float2(p.x / 0.085, (p.y - 0.118) / 0.052)));
                gem = max(gem, 1.0 - smoothstep(0.9, 1.0, length(float2(low / 0.05, (p.y - 0.118) / 0.04))));
                col = lerp(col, _Deep.rgb * 0.5 + _Lip.rgb * (0.7 + _Heat * 0.4), gem);
                // Lit from the splits it runs over, and as it is struck.
                col += _Edge.rgb * exp(-p.y / 0.16) * (_Heat * 0.55 + _Flare * 1.3) + _Lip.rgb * _Flare * 0.2;
                float broke = min(Break(i.uv, _Broken0), min(Break(i.uv, _Broken1), Break(i.uv, _Broken2)));
                float keep = smoothstep(0.0, 0.012, broke);
                col += _Lip.rgb * exp(-Sq((broke - 0.02) / 0.022)) * 0.9;
                // Its two ends, and at the last all of it, crumble away.
                float flake = Noise(float2(i.uv.x * Step * 9.0, i.uv.y * 9.0)) * 0.6 + Noise(float2(i.uv.x * Step * 27.0, i.uv.y * 27.0)) * 0.25 + (1.0 - i.uv.y / 0.86) * 0.35;
                float ends = 1.0 - smoothstep(0.0, 0.7, min(i.uv.x, _Thick.w - i.uv.x));
                float gone = max(_Burst * 1.3, ends * 1.15) - flake;
                keep *= 1.0 - smoothstep(-0.02, 0.0, gone);
                col += _Lip.rgb * exp(-Sq((gone + 0.05) / 0.045)) * 0.8;
                float far = smoothstep(0.7, 2.0, length(_WorldSpaceCameraPos - i.world));
                float a = on * keep * far;
                return float4(col * a, a * 0.93);
            }

            // ------------------------------------------------------------------------------------------ the crescent

            float4 Moon(v2f i, float face)
            {
                float u = i.uv.x, v = i.uv.y;
                float across = cos(v * 6.2831853);                 // 1 the edge .. -1 the back
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 n = normalize(i.normal);
                if (dot(n, view) < 0.0) n = -n;
                // Drawn out along its sweep, as brushed steel is; torn at its back. Dark gold but for where it mirrors the light and
                // its thin cutting edge.
                float streak = Noise(float2(u * 5.0 - _Clock * 1.5, across * 9.0)) * 0.6 + Noise(float2(u * 13.0, across * 31.0)) * 0.4;
                float3 bent = normalize(n + (streak - 0.5) * 0.70 * float3(0, 1, 0));
                float3 m = reflect(-view, bent);
                float strip = exp(-Sq((m.y - 0.48) / 0.16)) + 0.35 * exp(-Sq((m.y + 0.10) / 0.08));
                float3 col = lerp(_Deep.rgb * 0.45, _Edge.rgb * 0.30, smoothstep(-0.2, 0.8, m.y)) * (0.45 + 0.9 * streak);
                col += (_Edge.rgb * 0.55 + _Lip.rgb * 0.12) * strip * (0.35 + 0.8 * streak);
                float edge = smoothstep(0.80, 0.985, across);
                col = lerp(col, _Lip.rgb * (0.75 + 0.55 * _Flare), edge);
                col += _Edge.rgb * (smoothstep(0.35, 0.95, across) * 0.30 + _Flare * 0.22);
                float back = saturate(-across);
                float tear = Noise(float2(u * 16.0 + 5.0, across * 5.0 + _Clock * 2.0)) * 0.65 + Noise(float2(u * 47.0, across * 13.0)) * 0.35;
                float gone = back * 0.85 + _Burst * 1.25 + Sq(u) * Sq(u) * 0.35 - tear * 0.95 - 0.18;
                float keep = 1.0 - smoothstep(-0.10, 0.04, gone);
                col += _Edge.rgb * exp(-Sq((gone + 0.06) / 0.06)) * 0.55;
                float far = smoothstep(0.6, 1.8, length(_WorldSpaceCameraPos - i.world));
                float a = keep * far;
                return float4(col * a * lerp(1.0, 0.6, back), a * lerp(0.92, 0.45, back));
            }

            float4 Metal(v2f i)
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 n = normalize(i.normal);
                if (dot(n, view) < 0.0) n = -n;
                float3 col = Gold(n, view) + _Edge.rgb * _Heat * 0.5 + _Lip.rgb * _Flare * 0.5;
                return float4(col, 1.0);
            }

            float4 Groove(v2f i)
            {
                // Two lips of torn wood with a cut between them, white where the tip has only just been.
                float along = i.uv.y, x = (i.uv.x - 0.5) * 2.0;
                float wander = (Noise(float2(along * 6.0, 1.0)) - 0.5) * 0.30 + (Noise(float2(along * 23.0, 5.0)) - 0.5) * 0.22;
                float wide = 0.24 + 0.22 * Noise(float2(along * 11.0, 9.0));
                float d = abs(x + wander) - wide;
                float aa = max(fwidth(x), 1e-3);
                float inside = 1.0 - smoothstep(-aa, aa, d);
                float splinter = 0.10 + 0.34 * Noise(float2(along * 31.0, x > 0.0 ? 3.0 : 8.0));
                float lip = (1.0 - inside) * (1.0 - smoothstep(splinter * 0.4, splinter, d));
                float fresh = i.color.r, hot = i.color.g;
                float3 wood = _Wood.rgb * _Lit;
                float3 col = wood * 0.75 * lip * (x > 0.0 ? 1.0 : 0.6);
                float cover = max(inside, lip * 0.8);
                float core = smoothstep(0.0, 0.22, -d);
                col = lerp(col, _Wood.rgb * float3(0.05, 0.035, 0.02), inside);
                col += (_Edge.rgb * hot * 1.3 + _Lip.rgb * saturate(hot - 0.6) * 0.9) * core;
                col += _Edge.rgb * hot * 0.5 * exp(-max(d, 0.0) / 0.22) * (1.0 - inside) * saturate(1.0 - abs(x));
                return float4(col, saturate(cover)) * fresh;
            }

            float4 frag(v2f i, float face : VFACE) : SV_Target
            {
            #if defined(BREAK_RIM)
                float4 c = Rim(i);
            #elif defined(BREAK_PIT)
                float4 c = Pit(i);
            #elif defined(BREAK_CROWN)
                float4 c = Crown(i, face);
            #elif defined(BREAK_MOON)
                float4 c = Moon(i, face);
            #elif defined(BREAK_METAL)
                float4 c = Metal(i);
            #elif defined(BREAK_GROOVE)
                float4 c = Groove(i);
            #else
                float4 c = Floor(i);
            #endif
                // (one pixel that is not a number and the bloom spreads it over the whole screen: PITFALLS 247)
                c = max(c, 0.0);
                return min(c * saturate(_Alpha), 60.0);
            }
            ENDCG
        }
    }
}
