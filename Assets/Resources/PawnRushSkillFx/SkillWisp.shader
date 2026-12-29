// R1227: a soft streak of dust or wind left behind something moving (PawnRushSkillFx.RealKit.cs, on SkillInkKit.Strip's
// ribbon: u 0 at its tail .. 1 at its head, v across it): no edge, no ink, no glow. Thick in the middle, combed into
// threads along its way, frayed and gone toward the tail, lit by the sun as dust is. The property names are Skill Band's,
// so the same ribbon sets them. Built-in style pass, drawn by URP as SRPDefaultUnlit.
Shader "ChessFight/Skill Wisp"
{
    Properties
    {
        _Core ("Middle", Color) = (1, 1, 1, 1)
        _Mid ("Colour", Color) = (0.9, 0.86, 0.78, 1)
        _Opacity ("Covers", Range(0, 1)) = 0.6
        _Both ("Thins out at both ends", Range(0, 1)) = 0
        _Clean ("One smooth sheet, no threads", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SkillFloor.cginc"
            #include "SkillNoise.cginc"

            float4 _Core, _Mid;
            float _Opacity, _Fade, _Both, _Clean;
            float4 _MainLightPosition;   // URP's
            half4 _MainLightColor;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 floorAt : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = SkillFloorClip(mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz, o.floorAt);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                SkillFloorCut(i.floorAt, i.pos.xy);
                float u = saturate(i.uv.x), v = abs(i.uv.y - 0.5) * 2;
                // Threads along its way, and slower lumps that break its outline.
                float3 w = i.floorAt.xyz;
                float thread = SkillNoise(float3(i.uv.y * 9, u * 1.6, 2.7)) * 0.6 + SkillNoise(float3(i.uv.y * 21, u * 2.8, 8.1)) * 0.4;
                float lump = SkillNoise(w * 4.3) * (1 - _Clean);
                thread *= 1 - _Clean;
                float across = saturate(1.25 - v * (1.25 + 0.35 * lump));
                float a = across * across * (3 - 2 * across);
                a *= saturate(0.88 + 0.8 * thread + 0.12 * _Clean);
                float ends = smoothstep(0, 0.55 + 0.25 * lump, u) * (1 - smoothstep(0.9, 1, u));
                float arc = 1 - abs(u - 0.5) * 2;
                a *= lerp(ends, smoothstep(0, 0.35 + 0.2 * lump, arc), _Both);
                a = saturate(a) * _Opacity * _Fade;
                if (a < 0.003) discard;
                float sun = saturate(normalize(_MainLightPosition.xyz + 1e-5).y) * dot(_MainLightColor.rgb, 0.333);
                float3 col = lerp(_Mid.rgb, _Core.rgb, smoothstep(0.6, 1, across) * 0.45) * min(0.58 + 0.36 * sun, 1.02) * (1 + 0.14 * thread);
                return float4(col * a, a);
            }
            ENDCG
        }
    }
}
