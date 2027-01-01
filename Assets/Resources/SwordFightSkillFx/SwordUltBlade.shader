// The giant sword of the bishop's 성검 소환 (2027-01-01, R1033; the user: "성검은 비숍의 칼을 닮은 거대한 은빛 칼 … 날에 두께와 결 …
// 성검이 먹물처럼 녹아 가라앉고"): his own sword's model as steel - no hologram, no rings - that comes out of a hole of ink overhead,
// and at the end turns to ink from the board up and runs down into it. PawnRushSkillFx.UltBreak.Bishop.cs drives it.
// It always stands upright, so its grain runs along the world's height. Steel by what it mirrors (a dark room, a pale ceiling, a
// bright strip between), as 왕명's crown is gold; not lit by the room, which the show has made dark.
Shader "ChessFight/Sword Ult Blade"
{
    Properties
    {
        _MainTex ("Its own paint (only how light it is)", 2D) = "white" {}
        [HDR] _Edge ("Light", Color) = (0.98, 1.03, 1.12, 1)
        [HDR] _Lip ("Hot", Color) = (1.55, 1.6, 1.68, 1)
        _Deep ("Ink", Color) = (0.03, 0.032, 0.04, 1)
        _Foot ("Its middle on the board (world)", Vector) = (0, 0, 0, 0)
        _Across ("Its flat's way (world x, z), its tip's height, how long it is", Vector) = (1, 0, 0, 10)
        _Roof ("The hole overhead (world y)", Float) = 10000
        _Ink ("How far up it is ink (m)", Float) = -10
        _Melt ("Running down", Range(0, 1)) = 0
        _Heat ("Lit from the board", Float) = 0
        _Flare ("Flare", Float) = 0
        _Clock ("Clock (s)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+20" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        ZWrite On
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Edge, _Lip, _Deep, _Foot, _Across;
            float _Roof, _Ink, _Melt, _Heat, _Flare, _Clock;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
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
                float3 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                // Running down: what is ink sags and sways, and spreads where it meets the board.
                float h = w.y - _Foot.y, wet = saturate((_Ink - h) * 0.8) * _Melt;
                float2 out2 = w.xz - _Foot.xz;
                float low = saturate(1.0 - h / 1.5);
                out2 *= 1.0 + wet * (low * low * 1.9 + 0.10 * sin(h * 2.3 + _Clock * 2.6));
                out2 += float2(sin(h * 1.7 + _Clock * 3.1), cos(h * 1.3 + _Clock * 2.3)) * 0.05 * wet;
                w.xz = _Foot.xz + out2;
                o.world = w;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1.0));
                o.uv = v.uv;
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-5);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float h = i.world.y - _Foot.y;
                float across = dot(i.world.xz - _Foot.xz, _Across.xy), along = i.world.y - _Across.z;
                clip(h);
                float roof = _Roof - i.world.y - (Noise(float2(across * 3.0, _Clock * 1.4)) - 0.5) * 0.35;
                clip(roof);
                // Drops: what has run off leaves gaps at its edges as it goes.
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 n = normalize(i.normal);
                if (dot(n, view) < 0.0) n = -n;

                // Its grain: long draws of the stone down the blade, a few deep, and hairlines.
                float grain = Noise(float2(across * 9.0, along * 0.35)) * 0.5 + Noise(float2(across * 31.0, along * 0.9 + 7.0)) * 0.3 + Noise(float2(across * 97.0, along * 2.2)) * 0.2;
                float nick = smoothstep(0.80, 0.94, Noise(float2(across * 14.0 + along * 1.2, along * 5.0)));
                float3 bent = normalize(n + (grain - 0.5) * 0.55 * float3(_Across.x, 0.6, _Across.y));
                float3 m = reflect(-view, bent);
                // (the ceiling's strip slides down it as it comes)
                float up = m.y + 0.30 * sin(along * 0.42 + 0.6) + (grain - 0.5) * 0.22;
                float sky = smoothstep(-0.45, 0.85, up);
                float strip = exp(-Sq((up - 0.40) / 0.13)) + 0.45 * exp(-Sq((up + 0.18) / 0.07));
                float rim = pow(1.0 - saturate(abs(dot(n, view))), 3.0);
                float paint = dot(tex2D(_MainTex, i.uv).rgb, float3(0.3, 0.55, 0.15));
                float3 col = lerp(_Deep.rgb * 2.4, _Edge.rgb * 0.66, sky) * (0.62 + 0.62 * grain) + (_Edge.rgb * 0.55 + _Lip.rgb * 0.16) * strip * (0.45 + 0.8 * grain) + _Edge.rgb * rim * 0.34;
                col *= lerp(0.72, 1.22, saturate(paint * 1.3)) * (1.0 - 0.45 * nick);
                // Lit from under by the split it makes, and as it strikes.
                col += _Edge.rgb * (_Heat * exp(-h / 1.3) * 0.55 + _Flare * (0.20 + 0.7 * exp(-h / 2.2)));
                // Out of the hole overhead: ink still running off it.
                float fresh = exp(-max(roof, 0.0) / 1.1);
                float runs = smoothstep(0.35, 0.75, Noise(float2(across * 7.0, i.world.y * 0.5 + _Clock * 1.1)) + fresh * 0.55 - 0.25);

                // Ink: from the board up, tongues of it first.
                float tongue = Noise(float2(across * 4.0, 3.0 + _Clock * 0.25)) * 1.5 + Noise(float2(across * 15.0, 9.0)) * 0.6;
                float d = h - _Ink - tongue + 1.0;
                float ink = max(1.0 - smoothstep(-0.10, 0.03, d), runs * fresh);
                float gloss = exp(-Sq((up - 0.40) / 0.05)) * 0.30 + rim * 0.14;
                float flow = smoothstep(0.62, 0.86, Noise(float2(across * 11.0, i.world.y * 1.2 + _Clock * 3.2)));
                float3 wet = _Deep.rgb * 0.55 + _Edge.rgb * (gloss + flow * 0.05);
                col = lerp(col, wet, ink);
                col += _Edge.rgb * exp(-Sq(d / 0.05)) * 0.55 * step(-5.0, _Ink);
                col += _Edge.rgb * exp(-Sq(roof / 0.07)) * 0.9;
                return float4(min(max(col, 0.0), 6.0), 1.0);
            }
            ENDCG
        }
    }
}
