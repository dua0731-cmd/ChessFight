// R1028 (Sword Fight, the king's walk; 사용자 12-08: "커질 때 뭔가 홀로그램 처럼 보이는 자이언트 처럼 되게 연출을 넣어줘",
// "홀로그램 거인 연출 한 후에 다시 되돌아가기"): a piece drawn as a projected hologram - light only (added), brightest at
// its edges, a faint body, bands of light climbing it in world height over a fine line pattern, a flicker now and then,
// slices of it jumping sideways (_Glitch). _Cut: nothing under that world height and a bright band at it - the hologram
// turning back into the piece from its feet up, drawn over the piece. Worn in place of a piece's materials (the giant's
// paint, PawnRushSkillFx.PromotionRun.cs) or over them (its outline). Built-in style like Skill Glow (URP draws it unlit).
Shader "ChessFight/Skill Holo"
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
            };

            float Hash(float x) { return frac(sin(x * 127.1) * 43758.5453); }

            v2f vert (appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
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
                return float4(_Color.rgb * (k * above + band), 0.0);
            }
            ENDCG
        }
    }
}
