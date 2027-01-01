// The night of an ultimate torn open along its last sword cut (2027-01-01, R1028; the user: "밤이 걷힐 때는 마지막 칼자국을 따라 어둠이
// 갈라지게"): the whole picture under one dark sheet that parts along a line and is gone. A quad over the screen, whatever its object.
// _Line: the cut's two ends on the screen (x, y each -1..1); _Line2, _Line3: more cuts across it (the bishop's X), the sheet falling
// into as many pieces. _Open: how far each side has drawn back, in half screen heights.
// _Run: how much of each cut has been drawn (x, y, z 0..1), how many there are (w). _Dark: what is left of the picture under the sheet. _Flash: 번쩍임 줄이기.
Shader "ChessFight/Sword Ult Night"
{
    Properties
    {
        [HDR] _Edge ("Light", Color) = (1.5, 1.05, 0.4, 1)
        [HDR] _Lip ("Hot", Color) = (2.1, 1.85, 1.3, 1)
        _Line ("Cut", Vector) = (-1, -0.2, 1, 0.3)
        _Line2 ("Second cut", Vector) = (1, -0.3, -1, 0.4)
        _Line3 ("Third cut", Vector) = (-1, 0, 1, 0)
        _Warm ("How red its hem burns (1 fire, 0 steel)", Range(0, 1)) = 1
        _Dark ("Left under the sheet", Range(0, 1)) = 0.2
        _Sheet ("The sheet", Range(0, 1)) = 0
        _Open ("Open", Float) = 0
        _Run ("Drawn (each cut), how many", Vector) = (0, 0, 0, 1)
        _Flash ("Flash", Range(0, 1)) = 1
        _Clock ("Clock (s)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+890" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One SrcAlpha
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

            float4 _Edge, _Lip, _Line, _Line2, _Line3, _Run;
            float _Dark, _Sheet, _Open, _Warm, _Flash, _Clock;

            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.p = vertex.xy;
                o.pos = float4(o.p.x, o.p.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1.0);
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // How far a torn edge strays at x (m-like units along the cut): long tears, broken fibres, loose threads; angular, not a wave.
            float Tear(float x, float side)
            {
                float2 seed = float2(side * 7.0 + 11.0, side * 3.0);
                float big = Noise(float2(x * 1.7, seed.x)) - 0.5;
                float t = frac(x * 4.3 + big * 1.4 + seed.y), tooth = abs(t - 0.62) * (t < 0.62 ? 1.6 : 2.6) - 0.5;   // (each tooth leans)
                float fibre = Hash(float2(floor(x * 46.0), seed.x)) - 0.5, thread = Noise(float2(x * 120.0, seed.y)) - 0.5;
                return big * 0.30 + tooth * 0.075 * (0.4 + 1.2 * Noise(float2(x * 2.9, seed.y))) + fibre * 0.026 + thread * 0.014;
            }

            // One cut at a place: x how far it is from where the sheet has drawn back to (below 0: open), y its blade mark, z along it,
            // w which side.
            float4 Cut(float2 q, float2 k, float4 ends, float run)
            {
                float2 a = ends.xy * k, b = ends.zw * k;
                float2 way = normalize(b - a + 1e-5);
                float len = max(length(b - a), 1e-3), along = dot(q - a, way), t = along / len;
                // A swing, not a ruled line: the cut bows, deepest in its middle.
                float over = dot(q - a, float2(-way.y, way.x)) + 0.26 * (4.0 * (t - 0.5) * (t - 0.5) - 0.35);
                float side = over > 0.0 ? 1.0 : -1.0;
                // The parting is widest where the sword went in and closes to its ends.
                float lens = 1.0 - 0.45 * saturate((t - 0.5) * (t - 0.5) * 4.0);
                float d = abs(over) - _Open * lens - Tear(along, side) * saturate(_Open * 4.0);
                // The cut: a thin blade mark drawn across, broad in its middle and running out to points; gone as soon as it opens.
                float head = lerp(-0.35, 1.35, run);
                float drawn = (1.0 - smoothstep(head - 0.10, head, t)) * step(1e-4, run) * (1.0 - saturate(_Open * 45.0));
                float belly = saturate(1.0 - 4.0 * (t - 0.5) * (t - 0.5) * 0.92);
                float wide = 0.0075 * belly * belly * (0.75 + 0.5 * Noise(float2(along * 13.0, 2.0)));
                float mark = saturate((wide - abs(over + wide * 0.5)) / 0.0022) * drawn;
                return float4(d, mark, along, side);
            }

            float4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float2 k = float2(aspect, 1.0), q = i.p * k;
                float4 c = Cut(q, k, _Line, _Run.x);
                float mark = c.y;
                if (_Run.w > 1.5)
                {
                    float4 c2 = Cut(q, k, _Line2, _Run.y);
                    mark = max(mark, c2.y);
                    c = c2.x < c.x ? c2 : c;
                }
                if (_Run.w > 2.5)
                {
                    float4 c3 = Cut(q, k, _Line3, _Run.z);
                    mark = max(mark, c3.y);
                    c = c3.x < c.x ? c3 : c;
                }
                float d = c.x, along = c.z, side = c.w;
                float opened = step(1e-4, _Open);
                float parted = (1.0 - smoothstep(-0.004, 0.004, d)) * opened;
                float sheet = _Sheet * (1.0 - parted);
                // The cloth is thicker at its torn edge: a dark hem just behind the burning thread.
                float hem = exp(-max(d, 0.0) / 0.030) * saturate(_Open * 12.0);
                float keep = lerp(1.0, _Dark * (1.0 - 0.75 * hem), sheet);
                // Its edges burn like cloth: a hair of ember, brighter where a tear has just caught, out in places.
                float caught = smoothstep(0.30, 0.85, Noise(float2(along * 5.0 + side * 3.0, 4.0 + _Clock * 0.35)));
                float ember = exp(-abs(d) / (0.0022 + 0.0030 * caught)) * saturate(_Open * 12.0) * _Sheet;
                float warm = exp(-max(d, 0.0) / 0.045) * saturate(_Open * 12.0) * _Sheet * (1.0 - parted) * (0.3 + 0.7 * caught);
                float3 deep = _Edge.rgb * lerp(float3(0.75, 0.75, 0.75), float3(1.0, 0.42, 0.18), _Warm);
                float3 col = _Lip.rgb * mark * 0.62;
                col += lerp(deep * 0.55, _Edge.rgb * 0.75, caught * caught) * ember * (0.35 + 0.65 * caught) + deep * warm * 0.045;
                return float4(min(max(col * _Flash, 0.0), 20.0), keep);
            }
            ENDCG
        }
    }
}
