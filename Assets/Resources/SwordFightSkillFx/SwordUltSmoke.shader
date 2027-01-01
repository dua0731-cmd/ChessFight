// The knight's 나이트메어 in Sword Fight (2027-01-01, R1038; the user: "뒤에 호박색 연기로 된 큰 말 그림자 … 갈기는 찢긴 연기, 눈만 밝게 … 밟은
// 자리는 둥근 고리 대신 말굽 모양으로 파이고"). PawnRushSkillFx.UltBreak.Knight.cs drives it. A keyword a look:
// SMOKE_FIGURE - a horse of smoke (Resources/SwordFightSkillFx/NightHorse, Tools/make-sword-night-horse.py; vertex colour: r its mane and
//                tail, g its eyes, b how high on it, 0 hooves .. 1 the top). It gathers from the hooves up (_Form 0..1) and is torn apart
//                (_Gone 0..1); amber light comes up from the splits under it (_Heat); only its eyes are bright (_Eyes).
// SMOKE_STRAND - a ribbon (uv.x 0 its end .. 1 its root, uv.y -1 .. 1 across, _Reach m long): a lock of mane, torn smoke lit at its root.
// SMOKE_HOOF   - a quad on the board: a hoof's print beaten into the wood (_Reach: half its length, m), hot (_Heat) and then a dark hole.
// Premultiplied: smoke covers, embers add. Colours are properties: SkillTeamTint reddens a foe's.
Shader "ChessFight/Sword Ult Smoke"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.2, 0.62, 0.15, 1)
        [HDR] _Lip ("Hot", Color) = (1.4, 1.1, 0.6, 1)
        _Deep ("Shadow", Color) = (0.10, 0.045, 0.012, 1)
        _Warm ("How much redder weak light is", Range(0, 1)) = 1
        _Wood ("Torn wood", Vector) = (0.68, 0.6, 0.5, 1)
        _Lit ("How much light the wood gets", Range(0, 1)) = 1
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Form ("Gathered", Range(0, 1)) = 1
        _Gone ("Torn apart", Range(0, 1)) = 0
        _Heat ("Heat", Float) = 0
        _Eyes ("Its eyes", Float) = 1
        _Wind ("Where its mane blows (m)", Vector) = (0, 0.3, 0, 0)
        _Ahead ("Where it looks (world)", Vector) = (0, 0, 1, 0)
        _Tall ("How big it is (1: a horse)", Float) = 1
        _Half ("Half the quad (m)", Float) = 1
        _Reach ("Half the print (m)", Float) = 0.5
        _Room ("The board (min x, min z, max x, max z)", Vector) = (-10000, -10000, 10000, 10000)
        _Seed ("Seed", Float) = 0
        _Clock ("Clock (s)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+16" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local SMOKE_FIGURE SMOKE_HOOF SMOKE_STRAND
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep, _Wood, _Wind, _Ahead, _Room;
            float _Warm, _Lit, _Alpha, _Form, _Gone, _Heat, _Eyes, _Tall, _Half, _Reach, _Seed, _Clock;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float3 local : TEXCOORD3; float4 color : COLOR; };

            float Sq(float x) { return x * x; }
            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }
            float Hash3(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.x + p.y) * p.z); }
            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            // Light by how hot it is: weak light is redder.
            float3 Burn(float t)
            {
                float3 c = _Edge.rgb * float3(1.0, lerp(1.0, saturate(0.35 + t * 0.6), _Warm), lerp(1.0, saturate(t * 0.7), _Warm));
                return c * saturate(t) + _Lip.rgb * saturate((t - 0.9) * 0.7);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float3 n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-5);
                o.local = v.vertex.xyz;
            #if defined(SMOKE_FIGURE)
                float hair = v.color.r, eye = v.color.g;
                float3 q = v.vertex.xyz * 1.7 + float3(_Seed, _Seed * 1.7 - _Clock * 0.55, 0.0);
                float slow = Noise3(q), quick = Noise3(q * 2.7 + 9.0);
                // It breathes and boils a little; its mane and tail stream; torn apart, it swells and goes up with the wind.
                w += n * ((slow - 0.5) * 0.16 + (quick - 0.5) * 0.11) * _Tall * (1.0 - eye);
                float3 sway = float3(sin(_Clock * 4.1 + o.local.y * 3.0 + _Seed), 0.3 * sin(_Clock * 5.3 + o.local.z * 4.0), cos(_Clock * 3.7 + o.local.y * 2.0));
                w += (_Wind.xyz * (0.25 + 0.9 * slow) + sway * 0.10 * _Tall) * hair;
                float torn = _Gone * _Gone * (3.0 - 2.0 * _Gone);
                w += (n * (0.25 + 0.75 * quick) * 0.8 + _Wind.xyz * 0.9 * slow + float3(0.0, 0.55 * slow, 0.0)) * torn * _Tall * (1.0 - eye);
            #endif
                o.world = w;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1.0));
                o.uv = v.uv;
                o.normal = n;
                o.color = v.color;
                return o;
            }

            float4 Figure(v2f i)
            {
                float3 away = _WorldSpaceCameraPos - i.world, view = normalize(away), n = normalize(i.normal);
                float face = saturate(dot(n, view)), high = i.color.b, hair = i.color.r, eye = smoothstep(0.45, 0.6, i.color.g);
                // Smoke going up through it, folded over itself.
                float3 q = i.local * 1.9 + float3(_Seed * 3.0, -_Clock * 0.9, _Seed);
                q += (Noise3(q * 0.8 + 3.0) - 0.5) * 1.6;
                float cloud = Noise3(q) * 0.46 + Noise3(q * 2.2 + 5.0) * 0.28 + Noise3(q * 4.7 + 2.0) * 0.17 + Noise3(q * 9.5) * 0.09;
                // Thick where it is looked at squarely, frayed to nothing at its outline: smoke has no edge.
                float body = smoothstep(0.02, 0.50, face * 1.1 + (cloud - 0.55) * 1.3);
                float legs = smoothstep(0.0, 0.30, high + (cloud - 0.5) * 0.35);
                float gather = _Form * 1.35 - high - cloud * 0.35 + 0.05, tear = cloud - _Gone * 1.0 + 0.06;
                float a = body * lerp(0.35, 1.0, legs) * smoothstep(-0.10, 0.10, gather) * smoothstep(-0.08, 0.16, tear) * lerp(0.92, 0.55, hair) * (1.0 - 0.6 * _Gone);
                a *= smoothstep(0.9, 2.6, length(away));   // (not in the eye's face)
                // Black smoke with embers glowing through it, and lit along its frayed outline: that is what it is seen by at night.
                float line0 = smoothstep(0.04, 0.26, face) * (1.0 - smoothstep(0.26, 0.72, face)), folds = smoothstep(0.52, 0.74, cloud);
                float3 col = _Deep.rgb * (0.25 + 0.6 * cloud) + _Edge.rgb * (line0 * (0.05 + 0.42 * folds) + 0.10 * folds * folds + 0.07 * hair * cloud);
                col += _Edge.rgb * _Heat * exp(-high * 4.5) * 0.30 * cloud * cloud;
                float seam = exp(-Sq(gather / 0.06)) * step(_Form, 0.995) + exp(-Sq(tear / 0.045)) * step(0.02, _Gone);
                col += _Edge.rgb * seam * 0.30 * (1.0 - _Gone);
                // Its eyes: embers, seen from in front and from the side, out before the rest of it goes.
                float seen = smoothstep(-0.45, 0.15, dot(view, normalize(_Ahead.xyz + 1e-5))), open = eye * seen * step(0.01, _Eyes) * saturate(_Eyes) * smoothstep(-0.05, 0.1, gather) * (1.0 - smoothstep(0.02, 0.30, _Gone));
                col = lerp(col, _Edge.rgb * float3(1.25, 0.95, 0.6) * (0.55 + 0.9 * Sq(face)), open);
                a = lerp(a * (1.0 - 0.8 * eye), 1.0, open);
                return float4(max(col, 0.0) * a, a * 0.92) * _Alpha;
            }

            float4 Strand(v2f i)
            {
                float s = 1.0 - i.uv.x, y = i.uv.y, far = i.uv.x * _Reach;
                float2 q = float2(far * 1.5 + _Clock * 2.6, _Seed);
                y += (Noise(q * float2(0.8, 1.0)) - 0.5) * (0.3 + 1.1 * s);
                float cloud = Noise(q + float2(0.0, y * 1.9)) * 0.55 + Noise(q * 2.3 + float2(4.0, y * 4.6)) * 0.30 + Noise(q * 5.0 + float2(1.0, y * 9.0)) * 0.15;
                float lock0 = Noise(float2(y * 4.2 + _Seed * 1.7, far * 0.7 + _Clock * 1.1)) * 0.7 + Noise(float2(y * 9.5 + _Seed, far * 1.3 + _Clock * 1.7)) * 0.3;
                float across = 1.0 - smoothstep(0.20, 1.0, abs(y));
                float a = across * smoothstep(0.10, 0.42, cloud * 0.55 + lock0 * 0.65 - 0.18 - s * 0.30) * smoothstep(1.0, 0.72, s) * smoothstep(0.0, 0.06, s);
                a *= smoothstep(0.8, 2.2, length(_WorldSpaceCameraPos - i.world));
                float hot = Sq(1.0 - s), hairs = smoothstep(0.52, 0.80, lock0);
                float3 col = _Deep.rgb * (0.35 + 0.7 * cloud) + _Edge.rgb * (0.05 * cloud + hairs * (0.06 + 0.50 * hot) + 0.10 * hot * cloud);
                return float4(max(col, 0.0) * a, a * 0.82) * _Alpha;
            }

            float4 Hoof(v2f i)
            {
                clip(min(min(i.world.x - _Room.x, i.world.z - _Room.y), min(_Room.z - i.world.x, _Room.w - i.world.z)));
                float2 q = (i.uv - 0.5) * 2.0 * _Half;
                float tear = (Noise(q * float2(11.0, 34.0) + _Seed) - 0.5) * 0.055 + (Noise(q * 23.0 + _Seed * 2.0) - 0.5) * 0.035;
                float2 p = q / max(_Reach, 0.05);
                float r = length(p * float2(1.10, 0.94) + float2(0.0, -0.02)) + tear, a = atan2(abs(p.x), -p.y);   // a: 0 its open heel .. pi its toe
                // The wall of the hoof, open at the heel, and the frog's wedge in it: how far in from their edges (1 = the print's half length).
                float wall = min(min(r - 0.50, 0.90 - r), (a - 0.50) * r);
                float wedge = min(0.24 * saturate((0.16 - p.y) / 0.80) - abs(p.x) - tear * 0.5, p.y + 0.66);
                float d = max(wall, wedge) * _Reach;
                float aa = max(fwidth(d), 1e-4), in0 = smoothstep(-aa, aa, d), down = saturate(d / (0.13 * _Reach));
                float sole = 1.0 - smoothstep(0.80, 0.92, r);
                float bits = Noise(q * 31.0 + _Seed), embers = Noise(q * 7.0 + 3.0 + _Seed) * Noise(q * 19.0 + float2(0.0, _Clock * 0.4));
                float3 wood = _Wood.rgb * float3(1.0, 0.80, 0.60);
                // Down the side of the print: torn wood at its lip, then dark, embers at the bottom while it is fresh.
                float3 hole = wood * (0.012 + 0.34 * _Lit * Sq(1.0 - down)) * (0.6 + 0.8 * bits) + Burn(_Heat * (0.55 * exp(-Sq((down - 0.16) / 0.16)) + 1.7 * embers * down));
                float3 col = hole * in0;
                float cover = in0;
                // Pressed flat inside it, splinters standing round it.
                float press = sole * (1.0 - in0);
                cover += press * 0.42;
                col += Burn(_Heat * 0.5) * press * 0.10;
                float past = max(-d, 0.0) / _Reach, turn = a * 9.0 + Noise(q * 5.0) * 1.5;
                float spike = smoothstep(0.52, 0.80, Noise(float2(turn * 2.1, r * 3.0 + _Seed))) * exp(-past / 0.10) * (1.0 - in0) * step(0.46, r);
                col += wood * spike * (0.05 + 0.55 * _Lit) * (0.6 + 0.7 * bits) + Burn(_Heat) * spike * 0.16;
                cover = max(cover, spike * 0.85);
                float char0 = exp(-past / 0.16) * (1.0 - in0) * step(0.7, r) * 0.40;
                cover = max(cover, char0);
                col += Burn(_Heat * 0.8) * char0 * 0.18;
                return float4(max(col, 0.0), saturate(cover)) * _Alpha;
            }

            float4 frag(v2f i) : SV_Target
            {
            #if defined(SMOKE_HOOF)
                return Hoof(i);
            #elif defined(SMOKE_STRAND)
                return Strand(i);
            #else
                return Figure(i);
            #endif
            }
            ENDCG
        }
    }
}
