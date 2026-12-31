// The king's third skill, 왕명 (2026-12-31, the reworked version SwordVariant.Trio; the user: "칼을 들지 말고 칼을 바닥에다가
// 내려 치고 그로 인한 잔금과 플레이어들이 땅에 엎드려 있어야 해 알아서 퀄리티를 높여봐"): the board's wood splitting from where
// his sword struck it, the gold in the splits, the circle it all happens in, the crown that comes down on it, and the light
// that stands up out of the splits as the sword goes in the second time. SwordFightSkillFx.KingDecree.cs drives it.
// Four looks, a keyword each:
// CRACKS - a flat quad centred on the blow. _MainTex is baked (Tools/make-sword-decree-cracks.py): R how far the nearest
//             split's edge is, G how far along the splits a place is (when the split gets there), B hairlines, A the plates
//             of wood between them, tipped. _Front m: how far the splits have run. They have a depth (the sample is
//             shifted along the eye's way down), torn pale lips, and what is under the floor shines out of them.
// CIRCLE - a flat quad centred on the king: an inlaid line round the circle with a crown's points on its inside.
//             _Front 0..1: how much of it is drawn (both ways round from the way he faces).
// CROWN  - a ring wall (u round it, v up it, in metres of its own height): a crown's outline, relief and stones worked
//             out here, so its edge stays sharp. _Burst 0..1 burns it away.
// LIGHT  - sheets of light standing on the main splits (uv.x = how far along, uv.y = up). _Rise m: how high; _Circle.xy is
//             the circle's middle in the world (x, z) here.
// Light is added over a cover of dark, premultiplied, as Sword Third. The three colours are properties, so a foe's turns red
// on the other side's screens by itself (SkillTeamTint). The torn wood's own colour is a vector, not a colour: it stays wood.
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Decree"
{
    Properties
    {
        _MainTex ("Cracks (baked, linear)", 2D) = "gray" {}
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Deep ("Deep", Color) = (0.34, 0.2, 0.05, 1)
        _Wood ("Torn wood", Vector) = (0.68, 0.6, 0.5, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Front ("Front (m; circle: 0..1)", Float) = 0
        _Heat ("Steady light", Float) = 0
        _Flare ("Flare", Float) = 0
        _Draw ("Light drawn back to the blow (m from it, below 0 none)", Float) = -1
        _Close ("Closing", Range(0, 1)) = 0
        _Half ("Half side (m)", Float) = 4.25
        _Circle ("Circle (xy its middle in the quad's plane, z its radius, m)", Vector) = (0, 0, 3, 0)
        _Rise ("Rise (m)", Float) = 0
        _Burst ("Burst", Range(0, 1)) = 0
        _Clock ("Clock (s)", Float) = 0
        _Floor ("The board (x, z from; x, z to)", Vector) = (-10000, -10000, 10000, 10000)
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
            // One look a material (a keyword each, set by the script), so a pixel only pays for its own.
            #pragma multi_compile_local DECREE_CRACKS DECREE_CIRCLE DECREE_CROWN DECREE_LIGHT
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Edge, _Lip, _Deep, _Wood, _Circle, _Floor;
            float _Alpha, _Front, _Heat, _Flare, _Draw, _Close, _Half, _Rise, _Burst, _Clock;

            static const float TwoPi = 6.2831853;
            // The bake's own numbers.
            static const float Spread = 0.10, Far = 4.6;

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
                float3 eye : TEXCOORD3;      // to the eye, in the object's own axes (metres)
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

            v2f vert(appdata v)
            {
                v2f o;
                float3 at = v.vertex.xyz;
                // The sheets: up along the object's z (its plane is the floor), each stretch its own height, higher where the
                // split is young, dancing.
            #if defined(DECREE_LIGHT)
                float along = v.uv.x * Far;
                float tall = 0.45 + 0.55 * Noise(float2(along * 3.1 + v.normal.x * 17.0, _Clock * 5.0));
                at.z += v.uv.y * _Rise * tall * saturate(1.15 - along / Far);
            #endif
                o.world = mul(unity_ObjectToWorld, float4(at, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-5);
                float3 to = _WorldSpaceCameraPos - o.world;
                float3 ax = normalize(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 ay = normalize(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float3 az = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
                o.eye = float3(dot(to, ax), dot(to, ay), dot(to, az));
                return o;
            }

            // How far a place is from the nearest split's edge now (m, below 0 = in it): as baked, less what has not opened
            // yet, less what the circle's rim and the closing take.
            float Split(float4 s, float2 q)
            {
                float d = (0.5 - s.r) * 2.0 * Spread;
                float behind = _Front - s.g * Far;
                d += 0.05 * (1.0 - smoothstep(0.0, 0.32, behind)) - 0.004;
                float out01 = length(q - _Circle.xy) / _Circle.z;
                d += 0.035 * smoothstep(0.72, 1.0, out01) + step(1.0, out01);
                return d + 0.055 * _Close - 0.004 * saturate(_Flare);
            }

            float4 Cracks(v2f i)
            {
                float2 q = (i.uv - 0.5) * 2.0 * _Half;
                float4 s = tex2D(_MainTex, i.uv);
                float along = s.g * Far;
                float behind = _Front - along;
                float d = Split(s, q);
                float aa = max(fwidth(q.x) + fwidth(q.y), 1e-4) * 0.6;
                float inside = 1.0 - smoothstep(-aa, aa, d);
                float open = smoothstep(0.0, 0.32, behind) * (1.0 - _Close);
                float within = 1.0 - smoothstep(0.93, 1.0, length(q - _Circle.xy) / _Circle.z);

                // Down the split along the eye's way: where that comes out on the far side there is a wall, else the depth.
                float2 slide = -i.eye.xy / max(i.eye.z, 0.35 * length(i.eye));
                float2 qb = q + slide * 0.06;
                float db = Split(tex2D(_MainTex, qb / (2.0 * _Half) + 0.5), qb);
                float wall = inside * smoothstep(-0.004, 0.006, db);
                float deep = inside - wall;
                float down = saturate(-d / max(db - d, 1e-3));      // how far down that wall the eye meets it

                // Which way the edge faces: a pale torn lip on the side the lamp reaches, a dark one on the other.
                float2 e = float2(_MainTex_TexelSize.x * 1.5, 0.0);
                float2 g = float2(tex2D(_MainTex, i.uv - e.xy).r - tex2D(_MainTex, i.uv + e.xy).r,
                                  tex2D(_MainTex, i.uv - e.yx).r - tex2D(_MainTex, i.uv + e.yx).r);
                float lit = -dot(normalize(g + 1e-5), normalize(float2(-0.6, 0.8)));   // a groove: the side across from the lamp is the bright one
                float grain = 0.75 + 0.5 * Noise(q * float2(90.0, 34.0));
                float lip = (1.0 - inside) * (1.0 - smoothstep(0.001, 0.011 * grain, d)) * open;
                float shade = (1.0 - inside) * exp(-max(d, 0.0) / 0.045) * open;

                // What is under the floor: steady, higher as the split runs, breathing a little; drawn back to the blow in one
                // bright band; flaring as the sword goes in again.
                float breath = 0.86 + 0.14 * sin(_Clock * 7.0 - along * 2.6) ;
                float band = _Draw < 0.0 ? 0.0 : exp(-Sq((along - _Draw) / 0.5));
                float left = _Draw < 0.0 ? 1.0 : lerp(0.42, 1.0, 1.0 - smoothstep(_Draw - 0.25, _Draw + 0.7, along));
                float heat = (_Heat * breath * left + band * 1.5 + _Flare * exp(-along * 0.22)) * open;
                float tip = exp(-Sq((behind - 0.10) / 0.16)) * step(0.02, _Front) * within * (1.0 - _Close);
                float near = exp(-max((0.5 - s.r) * 2.0 * Spread, 0.0) / 0.007);

                float core = deep * (0.10 + 0.90 * smoothstep(0.004, 0.026, -db));
                float spill = (1.0 - inside) * (0.40 * exp(-max(d, 0.0) / 0.018) + 0.22 * exp(-max(d, 0.0) / 0.09)) * saturate(heat - 0.25) * within;

                float3 col = 0.0;
                float cover = 0.0;
                // The plates first: tipped to the lamp a little paler, away from it a little darker.
                float tipped = (s.a - 0.5) * 2.0 * smoothstep(0.0, 0.5, behind) * (1.0 - _Close) * (1.0 - inside);
                col += _Wood.rgb * saturate(tipped) * 0.30;
                cover += saturate(-tipped) * 0.55 + shade * 0.62;
                // Hairlines.
                float hair = s.b * smoothstep(0.0, 0.25, behind) * within * (1.0 - _Close) * (1.0 - inside);
                cover += hair * 0.6;
                col += _Edge.rgb * hair * heat * 0.4;
                // The lips.
                cover = lerp(cover, 0.85, lip);
                col = lerp(col, _Wood.rgb * (0.48 + 0.60 * lit), lip * 0.9);
                // In the split: the walls are raw wood lit from below, the bottom is dark and then all light.
                cover = lerp(cover, 1.0, inside);
                float3 pit = _Wood.rgb * float3(0.07, 0.05, 0.035);
                float3 side = _Wood.rgb * lerp(0.30 + 0.34 * saturate(lit), 0.05, smoothstep(0.0, 0.55, down)) + _Edge.rgb * heat * 0.75 * down * down * down;
                col = lerp(col, pit * deep + side * wall, inside);
                col += _Edge.rgb * core * heat * 1.5 + _Lip.rgb * core * saturate(heat - 0.75) * 0.9;
                col += _Edge.rgb * spill * 0.75;
                col += (_Lip.rgb * 1.2 + _Edge.rgb * 0.7) * tip * near;
                return float4(col, saturate(cover));
            }

            float4 Ring(v2f i)
            {
                float2 q = (i.uv - 0.5) * 2.0 * _Half;
                float r = length(q), R = _Circle.z;
                float turn = abs(atan2(q.x, q.y)) / 3.14159265;     // 0 the way he faces, 1 behind him
                float drawn = 1.0 - smoothstep(_Front * 1.06 - 0.05, _Front * 1.06, turn);
                float aa = max(fwidth(r), 1e-4);
                // Two lines laid into the wood, a crown's points standing on the inner one, a bead between each two.
                float d = min(abs(r - (R - 0.02)) - 0.017, abs(r - (R - 0.115)) - 0.007);
                float n = 24.0;
                float cell = (frac(atan2(q.y, q.x) / TwoPi * n) - 0.5) * TwoPi / n * r;     // m from the point's middle
                float h = (R - 0.122) - r;                                                 // m in from the inner line
                float tall = 0.235 * pow(saturate(1.0 - abs(cell) / 0.24), 1.6);
                float tooth = max(-h, (h - tall) * 0.62);
                d = min(d, max(tooth, -(tooth + 0.016)));
                float2 bead = float2(cell, h - 0.265);
                d = min(d, length(bead) - 0.019);
                float2 stud = float2(abs(cell) - TwoPi / n * r * 0.5, (R - 0.068) - r);
                d = min(d, length(stud) - 0.014);
                float on = (1.0 - smoothstep(-aa, aa, d)) * drawn;
                // Metal set in the floor: a bright side and a dark side, a dark seam round it.
                float seam = (1.0 - smoothstep(0.0, 0.014, d)) * drawn - on;
                float2 way = q / max(r, 1e-3);
                float sheen = 0.5 + 0.5 * dot(way, normalize(float2(-0.5, 0.85)));
                float head = exp(-Sq((turn - _Front * 1.03) / 0.05)) * step(_Front, 0.985) * on;
                float glow = exp(-max(d, 0.0) / 0.035) * drawn * (_Heat * 0.3 + _Flare * 0.6);
                float3 metal = lerp(_Deep.rgb * 1.3, _Edge.rgb * 0.62, 0.35 + 0.65 * sheen);
                float3 col = metal * on * (0.8 + _Heat * 0.9) + _Edge.rgb * (glow + on * _Flare * 1.2) + _Lip.rgb * head * 0.9;
                return float4(col, saturate(on * 0.94 + seam * 0.55 + glow * 0.15));
            }

            // The crown's wall: how high its outline stands x m from a tall point's middle (points every 1.571 m, a low one
            // between).
            static const float Step = 1.5707963;
            float Top(float x)
            {
                float low = abs(abs(x) - Step * 0.5);
                float a = 0.52 * pow(saturate(1.0 - abs(x) / 0.46), 1.75);
                float b = 0.25 * pow(saturate(1.0 - low / 0.32), 1.6);
                return 0.235 + max(a, b);
            }

            // Below 0 on the crown; and how far it stands out of its own wall there (relief).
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
                // Round along its edge; two raised bands at its foot; a stone in the middle of each.
                float edge = 1.0 - smoothstep(0.0, 0.045, abs(d + 0.034));
                float bands = (1.0 - smoothstep(0.0, 0.026, abs(p.y - 0.032))) + (1.0 - smoothstep(0.0, 0.022, abs(p.y - 0.205)));
                float orb = sqrt(saturate(1.0 - Sq((ball + 0.062) / 0.062))) + sqrt(saturate(1.0 - Sq((small + 0.042) / 0.042)));
                float2 g = float2(p.x / 0.085, (p.y - 0.118) / 0.052);
                float2 k = float2(low / 0.05, (p.y - 0.118) / 0.04);
                float set = (1.0 - smoothstep(0.0, 0.3, abs(length(g) - 1.12))) + (1.0 - smoothstep(0.0, 0.35, abs(length(k) - 1.15)));
                relief = 0.016 * edge + 0.018 * saturate(bands) + 0.05 * saturate(orb) + 0.012 * saturate(set);
                return e;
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
                // Gold by what it mirrors: a dark room below, the lamp's warm ceiling above, a bright strip between.
                float3 m = reflect(-view, n);
                float sky = smoothstep(-0.25, 0.75, m.y);
                float strip = exp(-Sq((m.y - 0.42) / 0.10)) + 0.6 * exp(-Sq((m.y + 0.05) / 0.06));
                float rim = pow(1.0 - saturate(abs(dot(n, view))), 3.0);
                float3 col = lerp(_Deep.rgb * 0.75, _Edge.rgb * 0.66, sky) + _Lip.rgb * strip * 0.42 + _Edge.rgb * rim * 0.35;
                // The stones: the light itself.
                float low = abs(abs(p.x) - Step * 0.5);
                float gem = 1.0 - smoothstep(0.9, 1.0, length(float2(p.x / 0.085, (p.y - 0.118) / 0.052)));
                gem = max(gem, 1.0 - smoothstep(0.9, 1.0, length(float2(low / 0.05, (p.y - 0.118) / 0.04))));
                col = lerp(col, _Deep.rgb * 0.5 + _Lip.rgb * (0.35 + 0.65 * strip) * (0.6 + _Heat * 0.5), gem);
                // Lit from the floor it presses on, and as it lands.
                col += _Edge.rgb * exp(-p.y / 0.16) * (_Heat * 0.55 + _Flare * 1.3);
                col += _Lip.rgb * _Flare * 0.25;
                // Burning away: from the points down, in flakes, hot along their edges.
                float flake = Noise(float2(i.uv.x * Step * 9.0, i.uv.y * 9.0)) * 0.6 + Noise(float2(i.uv.x * Step * 27.0, i.uv.y * 27.0)) * 0.25 + (1.0 - i.uv.y / 0.86) * 0.35;
                float gone = _Burst * 1.3 - flake;
                float keep = 1.0 - smoothstep(-0.02, 0.0, gone);
                col += _Lip.rgb * exp(-Sq((gone + 0.05) / 0.045)) * step(0.001, _Burst) * 1.3;
                // Never a wall before the eye: what is close to it is let through.
                float far = smoothstep(0.9, 2.6, length(_WorldSpaceCameraPos - i.world));
                float a = on * keep * far;
                return float4(col * a * 0.92, a * 0.78);
            }

            float4 Light(v2f i)
            {
                float along = i.uv.x * Far;
                // Clamped: along a sheet's top edge the interpolated uv comes out a hair past 1, pow() of what is then below 0
                // is NaN, and the bloom spreads one such pixel over the whole screen as white (PITFALLS 247).
                float up = saturate(i.uv.y);
                float open = smoothstep(0.0, 0.3, _Front - along);
                float streak = 0.55 + 0.9 * Noise(float2(along * 14.0, up * 1.2 - _Clock * 2.4)) * Noise(float2(along * 41.0, 3.0));
                float soft = pow(1.0 - up, 2.2) * smoothstep(0.0, 0.05, up + 0.03);
                float2 q = i.world.xz - _Circle.xy;
                float within = 1.0 - smoothstep(0.86, 1.0, length(q) / _Circle.z);
                float a = open * soft * streak * within * _Heat;
                return float4(_Edge.rgb * a * 0.85 + _Lip.rgb * a * a * 0.5, a * 0.10);
            }

            float4 frag(v2f i, float face : VFACE) : SV_Target
            {
                // Past the board's edge there is no floor to be on.
                clip(min(min(i.world.x - _Floor.x, i.world.z - _Floor.y), min(_Floor.z - i.world.x, _Floor.w - i.world.z)));
            #if defined(DECREE_CIRCLE)
                float4 c = Ring(i);
            #elif defined(DECREE_CROWN)
                float4 c = Crown(i, face);
            #elif defined(DECREE_LIGHT)
                float4 c = Light(i);
            #else
                float4 c = Cracks(i);
            #endif
                return c * saturate(_Alpha);
            }
            ENDCG
        }
    }
}
