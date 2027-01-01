// The caster's own body while his ultimate is on (2027-01-01, R1028; the user: "상아 몸 그대로 커지고 왕관과 몸 이음새에만 금빛"): his
// skin drawn once more over itself, only light. What a vertex carries is worked out from the model once (BreakSeamsOf): uv2 its height
// and its distance from the piece's axis (parts of its height; an arm: below 0). _Outline is the piece's outline down its height: R how
// much of a seam is there (narrower than just above and just below), G how wide it is, B the seam's light lying on what is beside it.
// _CrownOnly: nothing but the crown (the queen, R1030). _BladeAt/_BladeWay: a sword's blade instead of a body - its light by how far up
// it is and how it is turned, and a gleam running up it.
// _Hurt: a body the walking king ran into (2027-01-01, R1028): cracks opening over it from where he struck, white-hot, cooling to a
// charred line. They lie in the model as it stands at rest (uv3, parts of its height), so they stay on the body however it is thrown.
// Also a square of the board as it floats (_Under set): lit from below, up its sides from the torn underside.
Shader "ChessFight/Sword Ult Seams"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Heat ("Light", Float) = 0
        _Climb ("The light climbing him (y, how wide, how bright)", Vector) = (0, 1, 0, 0)
        _Feet ("His feet's height", Float) = 0
        _Under ("A lifted square: its underside's plane (0: a body)", Vector) = (0, 0, 0, 0)
        _Outline ("Outline down its height", 2D) = "black" {}
        _CrownOnly ("Only the crown", Float) = 0
        _BladeAt ("A blade: its grip, how long it is (0: no blade)", Vector) = (0, 0, 0, 0)
        _BladeWay ("A blade: its way, the gleam's place 0..1 (below 0 none)", Vector) = (0, 0, 1, -1)
        _Hurt ("A struck body: where (at rest), how far the cracks reach (0: none)", Vector) = (0, 0, 0, 0)
        _Char ("Its cracks' charred line 0..1", Float) = 0
        _Clock ("Clock (s)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha   // (light only, alpha 0, but for the struck body's charred cracks)
        ZWrite Off
        ZTest LEqual
        Cull Back
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Outline;
            float4 _Edge, _Lip, _Climb, _Under, _BladeAt, _BladeWay, _Hurt;
            float _Heat, _Feet, _Clock, _CrownOnly, _Char;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 at : TEXCOORD2; float3 rest : TEXCOORD3; };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 at : TEXCOORD2; float3 rest : TEXCOORD3; };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                o.at = v.at;
                o.rest = v.rest;
                return o;
            }

            float Hash(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash(i), Hash(i + float3(1, 0, 0)), Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)));
                float4 b = float4(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)));
                a = lerp(a, b, f.z);
                a.xy = lerp(a.xz, a.yw, f.x);
                return lerp(a.x, a.y, f.y);
            }

            float3 Hash3(float3 p) { return float3(Hash(p), Hash(p + 17.3), Hash(p + 41.9)); }
            // How far from the nearest edge between two cells, and a number of the cell it is in.
            float Crack(float3 p)
            {
                float3 cell = floor(p), f = frac(p), best = 0;
                float near = 9.0, edge = 9.0;
                int x, y, z;
                [unroll] for (z = -1; z <= 1; z++) [unroll] for (y = -1; y <= 1; y++) [unroll] for (x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z), r = g + Hash3(cell + g) - f;
                    float d = dot(r, r);
                    if (d < near) { near = d; best = r; }
                }
                [unroll] for (z = -1; z <= 1; z++) [unroll] for (y = -1; y <= 1; y++) [unroll] for (x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z), r = g + Hash3(cell + g) - f, to = r - best;
                    if (dot(to, to) > 0.0001) edge = min(edge, dot(0.5 * (r + best), normalize(to)));
                }
                return edge;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Hurt.w > 0.001)
                {
                    float3 p = i.rest;
                    float away = distance(p, _Hurt.xyz) / _Hurt.w + (Noise(p * 11.0) - 0.5) * 0.35;
                    float on = 1.0 - smoothstep(0.72, 1.0, away);
                    if (on <= 0.0) discard;
                    float3 bent = p + (float3(Noise(p * 14.0), Noise(p * 14.0 + 9.1), Noise(p * 14.0 + 23.7)) - 0.5) * 0.05;
                    float edge = Crack(bent * 5.6 + 3.7), soft = max(fwidth(edge), 0.004);
                    // (wide where he struck, a hair at their ends)
                    // (and broken off here and there: not a net)
                    float live = smoothstep(0.34, 0.58, Noise(p * 8.0 + 31.0) + 0.42 * (1.0 - saturate(away * 1.3)));
                    float wide = lerp(0.13, 0.016, saturate(sqrt(away))) * on * live;
                    float gap = (1.0 - smoothstep(wide - soft, wide + soft, edge)) * live;
                    float burnt = (1.0 - smoothstep(wide, wide * 2.6 + 0.03, edge)) * live;
                    float spill = exp(-edge / 0.09) * on * live;
                    float struck = exp(-away * away * 9.0);
                    float3 col = _Edge.rgb * (gap * 1.5 + spill * 0.30 + struck * 0.45) * _Heat;
                    col += _Lip.rgb * (gap * 0.9 + struck * 0.35) * _Heat * _Heat;
                    return float4(min(max(col, 0.0), 30.0), saturate(max(gap, burnt * 0.6)) * on * _Char);
                }
                if (dot(_Under.xyz, _Under.xyz) > 0.1)
                {
                    // Up its sides from the torn underside, unevenly, as light off embers; the underside charred, with patches still live.
                    float over = max(dot(_Under.xyz, i.world) + _Under.w, 0.0);
                    float3 flat01 = i.world - _Under.xyz * over;
                    float n = Noise(flat01 * 3.1 + 7.0) * 0.6 + Noise(flat01 * 9.0) * 0.4;
                    float below = smoothstep(0.55, 0.9, -dot(normalize(i.normal), _Under.xyz));
                    float reach = 0.050 + 0.055 * n;
                    float side = (exp(-over / reach) * (0.34 + 0.32 * n) + exp(-over / 0.012) * 0.35) * (1.0 - below);
                    float live = smoothstep(0.52, 0.80, Noise(flat01 * 5.0 + float3(0.0, _Clock * 0.25, 0.0)) * 0.6 + Noise(flat01 * 17.0) * 0.4);
                    float h = (side + below * (0.05 + 0.8 * live)) * _Heat;
                    // (redder where it is only just warm)
                    float3 lit = _Edge.rgb * h * lerp(float3(1.0, 0.62, 0.36), float3(1.0, 1.0, 1.0), saturate(h * 1.1)) + _Lip.rgb * below * live * live * 0.35 * _Heat;
                    return float4(min(max(lit, 0.0), 30.0), 0.0);
                }
                if (_BladeAt.w > 0.01)
                {
                    float3 to = normalize(_WorldSpaceCameraPos - i.world);
                    float s = dot(i.world - _BladeAt.xyz, _BladeWay.xyz) / _BladeAt.w;
                    float steel = smoothstep(0.12, 0.24, s);
                    float lean = 1.0 - saturate(abs(dot(normalize(i.normal), to)));
                    float breath = 0.86 + 0.14 * sin(s * 9.0 - _Clock * 5.0);
                    float h = steel * (0.16 + 0.62 * lean * lean) * (0.65 + 0.55 * s) * breath * _Heat;
                    float g = _BladeWay.w < 0.0 ? 0.0 : steel * exp(-(s - _BladeWay.w * 1.1) * (s - _BladeWay.w * 1.1) / 0.0032);
                    return float4(min(max(_Edge.rgb * h + _Lip.rgb * (g * 1.3 + 0.22 * h * h), 0.0), 30.0), 0.0);
                }
                if (i.at.y < 0.0) discard;
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float up = i.world.y - _Feet;
                float4 line4 = tex2D(_Outline, float2(i.at.x, 0.5));
                // His crown (the top third): its own hollows between the ribs, and its edges.
                float crown = smoothstep(0.63, 0.67, i.at.x);
                float hollow = smoothstep(0.004, 0.030, line4.g - i.at.y) * crown * (1.0 - smoothstep(0.86, 0.90, i.at.x));
                float graze = pow(1.0 - saturate(abs(dot(normalize(i.normal), view))), 2.0);
                float here = lerp(1.0, crown, _CrownOnly);
                line4.r *= here;
                line4.b *= here;
                float seam = max(line4.r, hollow * 0.8);
                float run = 0.80 + 0.20 * sin(up * 4.5 - _Clock * 3.2);
                float climb = _Climb.z * exp(-(up - _Climb.x) * (up - _Climb.x) / max(_Climb.y * _Climb.y, 1e-4));
                float how = _Heat * run + climb;
                float3 col = _Edge.rgb * (seam * 1.15 + line4.b * 0.16) * how;
                col += _Lip.rgb * seam * seam * saturate(how - 0.55) * 0.6;
                col += _Edge.rgb * crown * (graze * 0.40 + 0.03) * how * (1.0 + 0.9 * _CrownOnly);
                return float4(min(max(col, 0.0), 30.0), 0.0);
            }
            ENDCG
        }
    }
}
