// R1033 ② 다듬기 3 (Sword Fight, the bishop's 성검 소환; 사용자 12-08: "칼이 먼지 같이 슬며시 살아져야 해"): R1028's
// Skill Holo (the same projected-hologram look: light only, bright edges, a faint body, climbing bands, a flicker, slices
// jumping) with one thing more - the hologram crumbling away like dust. _Dissolve 0..1 eats it in fine grains (_DustScale
// grains a metre) gathered in soft patches, from its top (_DustHigh, world y) down to its foot (_DustLow) as _DustSweep
// says; each grain's last moment glows (_DustEdge) before it goes. _Dissolve 0 draws exactly what Skill Holo draws. A copy
// of its own so R1028's shader stays as the king's session left it. Built-in style like Skill Glow (URP draws it unlit).
Shader "ChessFight/Skill Holo Dust"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.6, 1.2, 0.6, 1)
        _Alpha ("Strength", Range(0, 2)) = 1
        _Fill ("Body (not edge) light", Range(0, 1)) = 0.2
        _RimPower ("Edge power", Range(0.5, 8)) = 2.2
        _Lines ("Bands a metre", Float) = 4
        _Speed ("Bands' climb (m/s)", Float) = 0.8
        _Flicker ("Flicker", Range(0, 1)) = 0.35
        _Glitch ("Slices jumping (m)", Range(0, 0.5)) = 0.06
        _Cut ("Gone below (world y)", Float) = -10000
        _Band ("The cut's bright band", Range(0, 6)) = 0
        _Dissolve ("Crumbled away (0 whole, 1 gone)", Range(0, 1)) = 0
        _DustScale ("Grains a metre", Float) = 7
        _DustEdge ("A grain's last glow", Range(0, 8)) = 0
        [HDR] _DustColor ("Its colour", Color) = (1, 1, 1, 1)
        _DustSweep ("From the top down (0 everywhere at once)", Range(0, 1)) = 0.3
        _DustLow ("Its foot (world y)", Float) = 0
        _DustHigh ("Its top (world y)", Float) = 10
        _DustPivot ("What it is drawn bigger round (world)", Vector) = (0, 0, 0, 0)
        _DustRescale ("1 / how much bigger (a glow shell over the body: the same grains)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Color;
            float _Alpha, _Fill, _RimPower, _Lines, _Speed, _Flicker, _Glitch, _Cut, _Band;
            float _Dissolve, _DustScale, _DustEdge, _DustSweep, _DustLow, _DustHigh, _DustRescale;
            float4 _DustPivot, _DustColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 rest : TEXCOORD2;   // (where it is before the slices jump, a shell's brought back onto the body: the grains stay put on it)
            };

            float Hash(float x) { return frac(sin(x * 127.1) * 43758.5453); }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // Value noise 0..1, smooth between whole-number points.
            float Noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            v2f vert (appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.rest = _DustPivot.xyz + (w - _DustPivot.xyz) * _DustRescale;
                // Slices 20 cm tall jump sideways now and then (picked afresh 14 times a second).
                float tick = floor(_Time.y * 14.0), slice = floor(w.y * 5.0);
                if (Hash(slice * 7.13 + tick) > 0.82) w.x += (Hash(slice + tick * 3.1) - 0.5) * 2.0 * _Glitch;
                o.wpos = w;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1.0));
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 view = normalize(_WorldSpaceCameraPos - i.wpos);
                float edge = pow(1.0 - saturate(abs(dot(n, view))), _RimPower);
                float y = i.wpos.y;
                float bands = pow(saturate(0.5 + 0.5 * sin((y - _Time.y * _Speed) * _Lines * 6.2831853)), 6.0);
                float fine = 0.75 + 0.25 * sin(y * 220.0 - _Time.y * 40.0);
                float flick = 1.0 - _Flicker * step(0.8, Hash(floor(_Time.y * 20.0)));
                float k = (_Fill + edge * 1.4 + bands * 0.6) * fine * flick * _Alpha;
                float above = saturate((y - _Cut) / 0.05);
                float band = exp(-abs(y - _Cut) / 0.04) * _Band;
                // The dust: grains of their own (the middle noise) gathered in patches (the coarse one), a finer one
                // fraying their edges, the top going first.
                float3 p = i.rest * _DustScale;
                float grain = 0.45 * Noise3(p * 0.16) + 0.4 * Noise3(p) + 0.15 * Noise3(p * 2.3 + 17.0);
                float high = saturate((i.rest.y - _DustLow) / max(0.01, _DustHigh - _DustLow));
                grain = lerp(grain, 1.0 - high, _DustSweep);
                // (Crisp holes, so each grain reads; a ring of light round each hole: the grains about to go.)
                const float soft = 0.04, ring = 0.1;
                float t = _Dissolve * (1.0 + soft) - soft;   // (-soft at 0: nothing gone; 1 at 1: all of it)
                float keep = saturate((grain - t) / soft);
                float last = keep * saturate(1.0 - (grain - t) / ring) * _DustEdge * _Alpha;
                return float4((_Color.rgb * k * keep + _DustColor.rgb * last) * above + _Color.rgb * band, 0.0);
            }
            ENDCG
        }
    }
}
