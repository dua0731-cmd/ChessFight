// R1227: a skill's mark set into the floor (PawnRushSkillFx.RealTones.cs): a square or a ring of its team's own stuff -
// ivory with a line of silver let into it, ebony with a line of gold - its edge worn round, lying in a dark seam and lit
// as the floor is: it gives off no light. The colours are the marks' own from before (SkillInkKit.TeamDress); what is new
// is what they are made of. _Warn: the red line round it on the screens of the side it is aimed at. Seen through a map's carpets
// (SkillFloor.cginc). Built-in style pass, drawn by URP as SRPDefaultUnlit.
Shader "ChessFight/Skill Inlay"
{
    Properties
    {
        _Fill ("Face (a: how solid)", Color) = (0.95, 0.9, 0.83, 0.6)
        _Line ("Metal line", Color) = (0.76, 0.79, 0.83, 1)
        _Seam ("Seam", Color) = (0.1, 0.09, 0.1, 0.8)
        _Warn ("Warning line (a: how much)", Color) = (0.9, 0.2, 0.15, 0)
        _Size ("Quad (m)", Float) = 1.5
        _Half ("Half its size (m)", Float) = 0.575
        _Inner ("Ring: inside radius (m), 0 a square", Float) = 0
        _Arrow ("Arrow let into it", Range(0, 1)) = 0
        _ArrowColor ("Its colour", Color) = (0.14, 0.14, 0.18, 1)
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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

            float4 _Fill, _Line, _Seam, _Warn, _ArrowColor;
            float _Size, _Half, _Inner, _Arrow, _Fade;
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

            float Sq(float x) { return x * x; }

            // How much of a line w wide, its middle where d is 0, covers this pixel.
            float Band(float d, float w, float aa) { return saturate((w * 0.5 - abs(d)) / aa + 0.5); }

            float4 frag (v2f i) : SV_Target
            {
                SkillFloorCut(i.floorAt, i.pos.xy);
                float2 p = (i.uv - 0.5) * _Size;
                float d, thin = 0.06;   // d: metres outside its edge (less than 0 inside)
                float2 out2 = 0;        // the way to its nearest edge
                if (_Inner > 0.001)
                {
                    float r = length(p), mid = (_Half + _Inner) * 0.5;
                    d = abs(r - mid) - (_Half - _Inner) * 0.5;
                    thin = (_Half - _Inner) * 0.3;
                    out2 = p / max(r, 1e-4) * (r > mid ? 1 : -1);
                }
                else
                {
                    float2 q = abs(p) - (_Half - 0.03);
                    d = length(max(q, 0)) + min(max(q.x, q.y), 0) - 0.03;
                    out2 = q.x > q.y ? float2(sign(p.x), 0) : float2(0, sign(p.y));
                }
                float aa = max(fwidth(d), 1e-4);
                float body = saturate(0.5 - d / aa);

                // Its stuff: a slow figure and a fine grain, polished, the sun and the sky on it.
                float figure = SkillNoise(float3(p.x * 2.2, p.y * 7.5, 3.1)) * 0.06 + SkillNoise(float3(p * 26, 8.4)) * 0.035;
                float3 world = i.floorAt.xyz, v = normalize(_WorldSpaceCameraPos - world);
                float3 l = normalize(_MainLightPosition.xyz + 1e-5), h = normalize(l + v);
                float sun = saturate(l.y) * dot(_MainLightColor.rgb, 0.333);
                float lit = min(0.5 + 0.42 * sun, 1.05);
                // Its edge worn round: the side toward the sun catches it, the far side falls into shade.
                float worn = saturate(1 + d / 0.028) * body;
                float3 side = normalize(unity_ObjectToWorld._m00_m10_m20) * out2.x + normalize(unity_ObjectToWorld._m01_m11_m21) * out2.y;
                float3 n = normalize(float3(figure * 0.35, 1, figure * 0.25) + side * worn * 0.9);
                lit *= lerp(1, 0.45 + 0.62 * saturate(dot(n, l)) / max(l.y, 0.25), worn);
                float sheen = pow(saturate(dot(n, h)), 60) * 0.35 * sun + pow(1 - saturate(v.y), 4) * 0.22;
                float3 face = _Fill.rgb * (1 + figure) * lit + sheen * (0.3 + 0.7 * _Fill.rgb);

                // The metal let into it: brighter and darker along its length as polished metal is.
                float brush = 0.78 + 0.5 * Sq(sin(dot(p, float2(3.1, 2.3)) + dot(v.xz, float2(5, 7))));
                float3 metal = _Line.rgb * lit * brush + pow(saturate(dot(float3(0, 1, 0), h)), 24) * 0.6 * _Line.rgb;
                float metalOn = Band(d + thin, 0.03, aa) * _Line.a;
                if (_Arrow > 0.01)
                {
                    // (the opening's two squares: an arrow the way it goes, +v)
                    float2 a = float2(abs(p.x), p.y);
                    float along = a.y - (_Half * 0.3 - a.x);
                    float arrow = Band(along * 0.7071, 0.1, aa) * saturate((_Half * 0.36 - a.x) / aa);
                    metal = lerp(metal, _ArrowColor.rgb * lit, arrow);
                    metalOn = max(metalOn, arrow * _Arrow * 0.85);
                }

                // The seam it lies in, the floor's shade falling into it.
                float seam = Band(d, 0.022, aa) * _Seam.a;
                float shade = d > 0 ? exp(-d / 0.04) * 0.42 * _Seam.a : 0;

                float4 res = float4(face, 1) * (_Fill.a * body);
                res = lerp(res, float4(metal, 1), metalOn * saturate(_Fill.a * 1.3 + 0.35) * body);
                float warn = _Warn.a * Band(d + thin * 0.4, thin * 0.8, aa);
                res = lerp(res, float4(_Warn.rgb, 1), saturate(warn));
                res = lerp(res, float4(_Seam.rgb, 1), seam);
                res = res + float4(0, 0, 0, shade) * (1 - res.a);

                res *= _Fade * saturate((_Size * 0.5 - max(abs(p.x), abs(p.y))) / 0.04);
                if (res.a < 0.003) discard;
                return res;
            }
            ENDCG
        }
    }
}
