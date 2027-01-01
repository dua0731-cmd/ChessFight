// A skill that has struck the player, on their own screen (R1229, 2027-01-01; the user: "이제 상대방 화면에 맞으면 그려지는 드로우 콜이랑
// 타격감 넣어줘 전에 한 번 넣었는데 새 스킬이 나왔으니까 업데이트 해야 해"). SwordHitView.cs drives it: one draw over the whole picture of one
// camera, under the HUD, after everything of the world and before the bloom. Half a second, then nothing.
//  - the edges go red and an arc says from where (R1107, as they were): _Red, whatever struck;
//  - what the skill does to the picture, one for each skill: a cut opened across it (_Cut, _How: up to two), the picture on either
//    side of it slipped apart; the floor split open under them, on the floor itself (_Crack, _Floor); the shadow's blades from below
//    (_Rise); the picture dragged along by what ran into them (_Rush); two hoofs stamped in it (_Hoof); thorned chains drawn tight
//    round them and breaking (_Chain); a thrown sword's star (_Star).
// Places are half screen heights from the picture's middle, y up. Colours are the skill's own; for a foe's skill online they come
// here red already (SwordHitView: the same rule as SkillTeamTint's).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Hit Screen"
{
    Properties
    {
        _CrackTex ("Cracks (baked, linear)", 2D) = "black" {}
        _Edge ("Light", Color) = (1, 0.6, 0.2, 1)
        _Lip ("Hot", Color) = (1, 0.9, 0.7, 1)
        _Deep ("Deep", Color) = (0.05, 0.02, 0.01, 1)
        _Blood ("Edges", Color) = (0.60, 0.045, 0.035, 1)
        _BloodArc ("Arc", Color) = (1, 0.16, 0.10, 1)
        _Red ("Edges: how much; the arc: which way (rad, 0 up, clockwise), how much", Vector) = (0, 0, 0, 0)
        _When ("Seconds since, seed, how much", Vector) = (99, 0, 0, 0)
        _CutA ("Cut 1: from, to", Vector) = (0, 0, 0, 0)
        _HowA ("Cut 1: bow, half width, after (s), rough", Vector) = (0, 0, 0, 0)
        _CutB ("Cut 2: from, to", Vector) = (0, 0, 0, 0)
        _HowB ("Cut 2: bow, half width, after (s), rough", Vector) = (0, 0, 0, 0)
        _Crack ("Cracks in the floor: which way (rad), -, their size (1: 4.25 m each way), how much", Vector) = (0, 0, 1, 0)
        _Floor ("The floor under them (world)", Vector) = (0, 0, 0, 0)
        _Rise ("From below: how much", Float) = 0
        _Rush ("Rush: aside (+ to the right), away (+ into the picture), how much", Vector) = (1, 0, 0, 0)
        _Hoof ("Two hoofs: how much", Float) = 0
        _Chain ("Chains: slack 1..0, broken 0..1, how much", Vector) = (1, 0, 0, 0)
        _Star ("Star: at, size, how much", Vector) = (0, 0, 0.3, 0)
        _Top ("Never brighter than", Float) = 2.2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+900" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _CrackTex, _CameraOpaqueTexture, _CameraDepthTexture;
            float4 _Edge, _Lip, _Deep, _Blood, _BloodArc, _Red, _When, _CutA, _HowA, _CutB, _HowB, _Crack, _Floor, _Rush, _Chain, _Star;
            float _Rise, _Hoof, _Top;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // The whole picture, whatever the camera does (-1..1 is its mesh).
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = float4(vertex.x, vertex.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1.0);
                o.uv = vertex.xy * 0.5 + 0.5;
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

            // What a mark has put on the picture so far: light, how much of the picture it hides, and where the picture has slipped.
            struct Look
            {
                float3 col;
                float cover;
                float2 slip;
                float slipped;
            };

            void Over(inout Look k, float3 col, float cover)
            {
                cover = saturate(cover);
                k.col = k.col * (1.0 - cover) + col;
                k.cover = k.cover + cover * (1.0 - k.cover);
            }

            // A cut: it runs across in a twentieth of a second, stands open with its lips burning, and closes from its ends.
            void Cut(float2 p, float4 ab, float4 how, float t, float px, inout Look k)
            {
                t -= how.z;
                if (t <= 0.0) return;
                float seed = _When.y + how.z * 31.0;
                float2 d = ab.zw - ab.xy;
                float len = max(length(d), 1e-3);
                d /= len;
                float2 n = float2(-d.y, d.x);
                float s = dot(p - ab.xy, d) / len, x = dot(p - ab.xy, n) - how.x * (1.0 - Sq(2.0 * s - 1.0));
                float front = t / 0.055;
                float drawn = 1.0 - smoothstep(front - 0.12, front, s);
                float taper = pow(saturate(4.0 * s * (1.0 - s)), 0.6);
                float gone = smoothstep(0.09, 0.40, t);
                float full = saturate(taper - gone * 1.02);
                float rough = how.w;
                float torn = 1.0 + rough * 1.5 * (Noise(float2(s * len * 5.0 + seed, x > 0.0 ? 11.0 : 3.0)) - 0.42)
                                 + (0.16 + 0.5 * rough) * (Noise(float2(s * len * 23.0 + seed, x > 0.0 ? 5.0 : 17.0)) - 0.5);
                float w = how.y * full * max(torn, 0.15) * smoothstep(0.0, 0.02, t);
                float e = abs(x) - w;
                float slit = (1.0 - smoothstep(-px, px, e)) * drawn * step(0.002, full);
                float hot = exp(-t / 0.05), burns = exp(-t / 0.18);
                float lipw = 0.0045 + 0.30 * w;
                float lip = exp(-Sq(e / lipw)) * drawn * saturate(full * 5.0);
                // Not an even glow: what the blade drags along with it, in fine lines beside the cut.
                float drag_ = 0.18 + 0.95 * Sq(Noise(float2(s * len * 1.7 - t * 5.0 + seed, x * 58.0))) + 0.35 * Noise(float2(s * len * 3.1 - t * 9.0, x * 140.0 + seed));
                float glow = exp(-max(e, 0.0) / (0.045 + 0.5 * w)) * drag_ * drawn * full;

                // The picture is cut too: its two sides slip along it and come back.
                float near = exp(-abs(x) / 0.24) * drawn * saturate(taper * 1.6) * exp(-t / 0.085);
                k.slip += d * (x > 0.0 ? 1.0 : -1.0) * 0.075 * near;
                k.slipped = max(k.slipped, smoothstep(0.03, 0.30, near));

                Over(k, _Edge.rgb * glow * (0.35 + 0.95 * hot) * 0.95, glow * (0.16 + 0.26 * burns));
                Over(k, lerp(_Deep.rgb * 0.8, _Lip.rgb * 1.25, saturate(hot * 1.35)) * slit, slit);
                Over(k, (_Lip.rgb * (0.35 + 0.75 * burns) + _Edge.rgb * 0.45) * lip, lip * 0.75);

                // Splinters of it off either side.
                [loop] for (int i = 0; i < 9; i++)
                {
                    float a = Hash(float2(i * 7.31 + seed, 2.7)), b = Hash(float2(i * 3.17 + 5.1, seed + 9.2)), c = Hash(float2(seed + i * 1.93, 41.0));
                    float at01 = 0.14 + 0.72 * c, age = t - at01 * 0.055;
                    if (age <= 0.0 || age > 0.34) continue;
                    float side = i % 2 == 0 ? 1.0 : -1.0;
                    float2 v = n * side * (0.5 + 1.5 * a) + d * (0.5 + 1.5 * b);
                    float slow = exp(-age * 6.0);
                    float2 q = p - (ab.xy + d * (len * at01) + n * (how.x * (1.0 - Sq(2.0 * at01 - 1.0))) + v * ((1.0 - slow) / 6.0) + float2(0.0, -0.8 * age * age));
                    float2 go = v * slow + float2(0.0, -1.6 * age);
                    float fast = length(go);
                    go /= max(fast, 1e-3);
                    float thin = lerp(0.0035, 0.0085, a * a) * (1.0 + rough), along = 0.012 + 0.055 * fast * thin * 60.0 * 0.5;
                    float m = saturate(1.25 - Sq(dot(q, go) / along) - Sq((q.x * go.y - q.y * go.x) / thin)) * (1.0 - smoothstep(0.14, 0.34, age));
                    Over(k, (_Lip.rgb * 0.9 + _Edge.rgb * 0.7) * m, m * 0.7);
                }
            }

            // The floor under them gives: thin dark cracks run out from their feet over the floor itself (from the picture's depth, so
            // never over a piece or a wall), the skill's light down in them for a moment; the slabs between them tip and carry their
            // piece of the picture.
            void Cracks(float2 p, float2 uv0, float aspect, float t, inout Look k)
            {
                const float Spread = 0.10, Far = 4.6, Half = 4.25;
                // Where in the world this pixel is.
                float deep = LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(uv0, 0.0, 0.0)).r);
                float3 ray = UNITY_MATRIX_V[0].xyz * (p.x / aspect / UNITY_MATRIX_P[0][0]) + UNITY_MATRIX_V[1].xyz * (p.y / abs(UNITY_MATRIX_P[1][1])) - UNITY_MATRIX_V[2].xyz;
                float3 there = _WorldSpaceCameraPos + ray * deep - _Floor.xyz;
                float on = 1.0 - smoothstep(0.05, 0.11, abs(there.y));
                float c = cos(_Crack.x), sn = sin(_Crack.x);
                float2 q = float2(c * there.x - sn * there.z, sn * there.x + c * there.z) / (Half * _Crack.z), uv = q * 0.5 + 0.5;
                // (its own size on the picture, not the derivatives: those jump where a piece stands before the floor)
                float metre = deep * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y), slant = max(-ray.y / length(ray), 0.12);
                float4 s = tex2Dlod(_CrackTex, float4(uv, 0.0, max(log2(metre / sqrt(slant) / (2.0 * Half * _Crack.z) * 1024.0), 0.0)));
                if (max(abs(q.x), abs(q.y)) >= 1.0 || on <= 0.0) return;
                float edge = (1.0 - smoothstep(0.62, 0.98, length(q))) * on;
                float behind = Far * 1.06 * (1.0 - exp(-t * 13.0)) - s.g * Far, close = smoothstep(0.26, 0.58, t);
                float d = (0.5 - s.r) * 2.0 * Spread + 0.05 * (1.0 - smoothstep(0.0, 0.32, behind)) - 0.004 + 0.045 * close;
                float aa = metre / sqrt(slant) * 0.8;
                float inside = 1.0 - smoothstep(-aa, aa, d), open = step(0.0, behind) * (1.0 - close) * edge;
                float heat = exp(-t / 0.075), core = smoothstep(0.012, 0.034, -d);
                float tilt = (s.a - 0.5) * 2.0, plate = smoothstep(0.0, 0.5, behind) * exp(-t / 0.20) * edge;
                k.slip += float2(tilt, -0.6 * tilt) * 0.085 * plate;
                k.slipped = max(k.slipped, saturate(abs(tilt) * 7.0) * plate);
                float much = _Crack.w, out_ = max(d, 0.0), near = saturate(1.0 - out_ / (Spread * 0.8));
                Over(k, 0.0, exp(-out_ / 0.026) * near * open * (1.0 - inside) * 0.55 * much);
                // The broken lip on the far side catches a little light.
                float lip = exp(-Sq((d - 0.006) / 0.006)) * open * saturate(tilt * 3.0);
                Over(k, (_Lip.rgb * 0.22 + 0.10) * lip * much, lip * 0.30 * much);
                Over(k, _Edge.rgb * exp(-out_ / 0.05) * near * heat * open * (1.0 - inside) * 0.22 * much, 0.0);
                Over(k, (_Deep.rgb * 0.10 + (_Edge.rgb * 0.9 + _Lip.rgb * 0.5 * heat) * core * heat) * inside * open * much, inside * open * 0.94 * much);
            }

            // Out of the floor under them: the shadow's blades leap up the picture, black, their edges lit, and sink back.
            void Rise(float2 p, float aspect, float t, float px, inout Look k)
            {
                float low = p.y + 1.04, seed = _When.y;
                float pool = (1.0 - exp(-t * 20.0)) * (1.0 - smoothstep(0.16, 0.50, t));
                Over(k, 0.0, exp(-low / (0.16 + 0.05 * Noise(float2(p.x * 3.0 + seed, t * 3.0)))) * pool * 0.75 * _Rise);
                [loop] for (int i = 0; i < 9; i++)
                {
                    float a = Hash(float2(i * 5.13 + seed, 8.1)), b = Hash(float2(seed + 3.3, i * 2.71)), c = Hash(float2(i * 1.37, seed + 17.0));
                    float age = t - 0.035 * c;
                    if (age <= 0.0) continue;
                    float x0 = ((i * 5 % 9) / 4.0 - 1.0 + 0.16 * (a - 0.5)) * aspect * 0.94, mid = exp(-Sq(x0 / 0.75));
                    float tall = (0.40 + 0.42 * b + 0.42 * mid) * (1.0 - exp(-age * 30.0)) * (1.0 - smoothstep(0.17 + 0.06 * a, 0.44, age));
                    float s = low / max(tall, 1e-3);
                    if (s >= 1.0) continue;
                    float x = p.x - x0 + sign(x0) * (0.05 + 0.13 * a) * s * s;
                    float wide = (0.030 + 0.034 * c) * pow(1.0 - s, 0.72) * (1.0 + 0.25 * s);
                    float in_ = 1.0 - smoothstep(-px, px, abs(x) - wide);
                    if (in_ <= 0.0) continue;
                    // A blade: a ridge down its middle, one side catching a little light, both edges a line of it.
                    float side = x > 0.0 ? 1.0 : 0.0, rim = exp(-Sq((abs(x) - wide + 0.0028) / 0.0030));
                    float shine = side * (0.35 + 0.65 * Noise(float2(low * 9.0 + i * 3.0, 2.0))) * smoothstep(0.0, 0.5, s);
                    float3 col = _Deep.rgb * (0.25 + 1.9 * shine) + (_Edge.rgb * 0.75 + _Lip.rgb * 0.35) * rim * (0.25 + 0.75 * s) * (0.6 + 0.8 * exp(-age / 0.08));
                    Over(k, col * in_ * _Rise, in_ * _Rise);
                }
            }

            // Something ran into them: the picture is dragged along with the push, more towards its edges - aside, or past them.
            float4 Rush(float2 p, float2 uv, float aspect, float t)
            {
                float much = _Rush.z * exp(-t / 0.075) * (1.0 - smoothstep(0.16, 0.26, t)), b = saturate(much * 2.2) * smoothstep(0.22, 0.95, length(p / float2(aspect, 1.0)) * 1.25);
                if (b < 0.01) return 0.0;
                float2 way = float2(_Rush.x, 0.0) - p * _Rush.y * 0.75;
                float3 sum = 0.0;
                float jitter = Hash(uv * _ScreenParams.xy) - 0.5;
                [loop] for (int i = 0; i < 9; i++)
                {
                    float2 at = uv - way * ((i + jitter) / 8.0) * 0.16 * much * 0.5 / float2(aspect, 1.0);
                    sum += min(tex2Dlod(_CameraOpaqueTexture, float4(at, 0.0, 0.0)).rgb, 6.0);
                }
                return float4(sum / 9.0 * b, b);
            }

            // A hoof's iron driven at the eye: a worn shoe, its rounded bar lit from above, the groove the nails sit in, there for as long
            // as a kick is; the picture is pressed in under it.
            void Hoof(float2 p, float side, float t, float px, inout Look k)
            {
                if (t <= 0.0) return;
                const float R = 0.235;
                float grow = 1.0 + 0.45 * exp(-t * 45.0) - 0.10 * smoothstep(0.05, 0.26, t), fade = 1.0 - smoothstep(0.10, 0.26, t);
                if (fade <= 0.0) return;
                float2 q = p - float2(side * 0.36, -0.05 - 0.07 * side);
                float turn = side * 0.26, c = cos(turn), s = sin(turn);
                q = float2(c * q.x - s * q.y, s * q.x + c * q.y) / grow;
                q.y *= 0.86 + 0.10 * q.y;          // (it comes heel up: narrower at the toe's end)
                q.x *= 1.06;
                float r = length(q), a = atan2(q.x, q.y);   // 0 at the toe
                float along = abs(a) / 2.50, bar = 0.050 * (1.0 - 0.46 * along * along);
                float2 out2 = q / max(r, 1e-3);
                float u = (r - R) / bar, dist = max(abs(r - R) - bar, (along - 1.0) * R * 2.2);
                float in_ = (1.0 - smoothstep(-px, px, dist)) * fade;
                float hot = exp(-t / 0.045);
                // Its bar: round at both rims, flat between, the groove along the middle of the flat.
                float round_ = sign(u) * smoothstep(0.42, 1.0, abs(u)), groove = exp(-Sq((u - 0.08) / 0.15)) * smoothstep(0.10, 0.22, along) * (1.0 - smoothstep(0.72, 0.86, along));
                float slope = clamp(round_ - 1.5 * (u - 0.08) * groove * 2.6, -1.0, 1.0);
                float3 n = normalize(float3(out2 * slope, 0.75));
                float worn = Noise(q * 46.0 + side * 7.0), scratch = Noise(float2(a * 5.0 + 20.0, r * 210.0));
                n.xy += (float2(worn, scratch) - 0.5) * 0.30;
                n = normalize(n);
                float key = saturate(dot(n, normalize(float3(-0.42, 0.72, 0.55)))), spark = pow(saturate(dot(n, normalize(float3(-0.24, 0.42, 0.87)))), 22.0);
                float3 iron = float3(0.070, 0.064, 0.060) * (0.75 + 0.5 * worn);
                float3 metal = iron * (0.30 + 2.1 * key) * (1.0 - 0.62 * groove) + (0.32 + 0.30 * _Lip.rgb) * spark * (0.35 + 0.35 * scratch)
                             + _Edge.rgb * (0.10 * saturate(-n.y * 1.6) + 0.55 * hot * saturate(abs(u) * 1.2 - 0.3));
                // Nails: four down each side, square heads in the groove.
                float cell = abs(a) / 0.40 - 0.75, id = floor(cell);
                float2 at = float2((frac(cell) - 0.5) * 0.40 * R, r - R - 0.08 * bar);
                float nail = id >= 0.0 && id < 4.0 ? 1.0 - smoothstep(0.0095, 0.0125, max(abs(at.x), abs(at.y))) : 0.0;
                metal = lerp(metal, iron * 3.2 * (0.6 + 0.8 * saturate(0.5 + at.y * 60.0)), nail);
                float press = exp(-max(dist, 0.0) / 0.06) * fade * exp(-t / 0.15);
                k.slip += out2 * sign(r - R) * 0.045 * press;
                k.slipped = max(k.slipped, saturate(1.5 * press));
                Over(k, 0.0, exp(-Sq(max(dist + 0.012 * out2.y, 0.0) / 0.034)) * 0.55 * fade * (1.0 - in_) * _Hoof);
                Over(k, metal * in_ * _Hoof, in_ * _Hoof);
            }

            // One chain across the picture: two strands wound round each other, thorns off it either side. broken: its two halves fly apart.
            void Vine(float2 p, float2 a, float2 b, float bow, float broken, float seed, float px, inout Look k)
            {
                float2 d = b - a;
                float len = max(length(d), 1e-3);
                d /= len;
                float2 n = float2(-d.y, d.x);
                float s = dot(p - a, d), half_ = s > 0.5 * len ? 1.0 : -1.0;
                float x = dot(p - a, n) - bow * (1.0 - Sq(2.0 * s / len - 1.0));
                float gap = abs(s - 0.5 * len) - broken * 0.62 * len;
                x += broken * half_ * 0.55 * exp(-max(gap, 0.0) / 0.5) * (seed > 1.0 ? 1.0 : -1.0);
                float there = smoothstep(0.0, 0.01, gap + (broken > 0.0 ? 0.0 : 1.0));
                if (there <= 0.0 || abs(x) > 0.20) return;
                const float R = 0.021;
                float turn = s * 27.0 + seed;
                float high = -9.0, u = 0.0, on = 0.0;
                [loop] for (int i = 0; i < 2; i++)
                {
                    float c = R * 0.95 * sin(turn + i * 3.14159), z = cos(turn + i * 3.14159), v = (x - c) / R;
                    float in_ = 1.0 - smoothstep(1.0 - px / R, 1.0 + px / R, abs(v)), h = z + 0.8 * sqrt(saturate(1.0 - v * v));
                    if (in_ > 0.01 && h > high) { high = h; u = v; on = max(on, in_); }
                }
                // Thorns: hooked back the way the chain is drawn.
                float cell = s / 0.115 + seed * 0.37, id = floor(cell), f = (frac(cell) - 0.5) * 0.115;
                float side = frac(id * 0.5) < 0.25 ? 1.0 : -1.0, tall = 0.050 + 0.026 * Hash(float2(id, seed));
                float h01 = (x * side - R * 0.9) / tall, wide = 0.0135 * (1.0 - h01) * step(0.0, h01) * step(h01, 1.0);
                float hook = f - 0.030 * h01 * h01, thorn = wide > 0.0 ? 1.0 - smoothstep(wide - px, wide + px * 0.5, abs(hook)) : 0.0;

                // Its shadow on what is behind it, then itself: dark metal with the rose's light along it.
                float under = exp(-Sq((x + 0.022) / 0.040)) * there;
                Over(k, 0.0, under * 0.42 * _Chain.z);
                float nx = u, nz = sqrt(saturate(1.0 - u * u));
                float light = saturate(0.55 * nx * n.y - 0.30 * nx * n.x + 0.62 * nz), spark = pow(saturate(0.80 * nz + 0.52 * nx), 14.0);
                float grain = 0.80 + 0.35 * Noise(float2(s * 60.0, x * 160.0 + seed));
                // Dark iron; the rose is only the light on it (her chain's own look, SwordFightSkillFx.RoseChain.cs).
                float3 iron = lerp(float3(0.062, 0.054, 0.058), _Deep.rgb, 0.35);
                float3 metal = iron * (0.35 + 1.5 * light) * grain + (0.30 + 0.70 * _Lip.rgb) * spark * 0.62 + _Edge.rgb * (0.42 * pow(1.0 - nz, 2.5) + 0.10 * light);
                metal *= 0.38 + 0.62 * smoothstep(-0.9, 0.7, high);
                Over(k, metal * on * there * _Chain.z, on * there * _Chain.z);
                float3 point_ = iron * (0.5 + 1.6 * saturate(0.5 - hook / max(wide, 1e-4) * 0.5)) + _Edge.rgb * (0.10 + 0.55 * Sq(saturate(h01))) + _Lip.rgb * Sq(Sq(saturate(h01))) * 0.35;
                Over(k, point_ * thorn * there * _Chain.z, thorn * there * _Chain.z);
            }

            float4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y, px = 2.0 / _ScreenParams.y, t = _When.x, much = saturate(_When.z);
                float2 p = (i.uv * 2.0 - 1.0) * float2(aspect, 1.0);
                float4 o = 0.0;
                if (much > 0.003)
                {
                    Look k = (Look)0;
                    if (_Rush.z > 0.0) o = Rush(p, i.uv, aspect, t);
                    if (_Crack.w > 0.0) Cracks(p, i.uv, aspect, t, k);
                    if (_Rise > 0.0) Rise(p, aspect, t, px, k);
                    if (_Hoof > 0.0) { Hoof(p, -1.0, t, px, k); Hoof(p, 1.0, t - 0.028, px, k); }
                    if (_Chain.z > 0.0)
                    {
                        // Wound round them: two across the lower half, from corner to corner, pulled up tight out of their slack.
                        float slack = _Chain.x, sway = 0.012 * slack * sin(t * 70.0);
                        Vine(p, float2(-aspect - 0.15, -0.98 - 0.5 * slack), float2(aspect + 0.15, -0.20 - 0.7 * slack), -0.05 - 0.55 * slack + sway, _Chain.y, 0.7, px, k);
                        Vine(p, float2(-aspect - 0.15, -0.10 - 0.7 * slack), float2(aspect + 0.15, -0.90 - 0.5 * slack), -0.09 - 0.55 * slack - sway, _Chain.y, 2.9, px, k);
                    }
                    if (_HowA.y > 0.0) Cut(p, _CutA, _HowA, t, px, k);
                    if (_HowB.y > 0.0) Cut(p, _CutB, _HowB, t, px, k);
                    if (_Star.w > 0.0)
                    {
                        float2 q = (p - _Star.xy) / _Star.z;
                        float r = length(q), burn = exp(-t / 0.055) * _Star.w;
                        float ray = exp(-abs(q.x) * 34.0) * exp(-abs(q.y) * 3.4) + 0.7 * exp(-abs(q.y) * 34.0) * exp(-abs(q.x) * 4.6);
                        float star = (ray * 1.1 + exp(-r * r * 60.0) * 1.2) * burn;
                        Over(k, (_Lip.rgb + _Edge.rgb * 0.4) * star, star * 0.6);
                    }
                    float b = saturate(k.slipped) * much;
                    if (b > 0.004)
                    {
                        float3 behind = min(tex2Dlod(_CameraOpaqueTexture, float4(i.uv - k.slip * 0.5 / float2(aspect, 1.0), 0.0, 0.0)).rgb, 6.0);
                        o = o * (1.0 - b) + float4(behind * b, b);
                    }
                    float a = saturate(k.cover) * much;
                    o = o * (1.0 - a) + float4(min(max(k.col, 0.0), _Top) * much, a);
                }

                // The red at the edges, clear in the middle, and the arc on the side it came from.
                float2 e = abs(i.uv - 0.5) * 2.0;
                float edge = saturate((max(e.x, e.y) * 0.7 + length(e) * 0.3 - 0.6) / 0.4);
                edge = edge * edge * (3.0 - 2.0 * edge) * _Red.x;
                o = o * (1.0 - edge) + float4(_Blood.rgb, 1.0) * edge;
                if (_Red.z > 0.0)
                {
                    float off = atan2(p.x, p.y) - _Red.y;
                    off = abs(off - 6.2831853 * round(off / 6.2831853));
                    float band = saturate(1.0 - abs(length(p) - 0.72) / 0.030);
                    float arc = band * band * sqrt(saturate(1.0 - off / 0.60)) * _Red.z;
                    o = o * (1.0 - arc) + float4(_BloodArc.rgb, 1.0) * arc;
                }
                return o;
            }
            ENDCG
        }
    }
}
