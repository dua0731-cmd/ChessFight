// R1028 ⑮ (Sword Fight, every piece's ultimate; 사용자 12-09 "기물 궁극기 공통 작업 궁극기가 끝날 때 쯤 이 빛 기둥 그래픽 더
// 좋게 만들어"): the judgement's pattern pillars (PawnRushSkillFx.SwordPillars.cs) as light standing in the night air, not
// two glowing tubes. One shader, two shapes (_Pool):
//   the beam (0): a strip turned to the camera about its upright, x -1..1 across (×_Size.x m) and y 0..1 up (×_Size.y m,
//     from 0.15 m under the foot). Across it the light of a round column seen through: a white-hot thread, a teal body and
//     a wide bluer haze (Gaussians), wider where it meets the floor. Along it brightest at the foot, thinning upward and
//     melting away ragged at the top. Streaks pour up it and a brighter surge runs up it now and then; it wavers a little.
//     _Beat.x draws it up (its tip, 0..1.15 of the height, a hot head riding it: _Glow.x), _Beat.y lifts its foot off the
//     floor (the light drawn up into the sky as it goes), _Beat.z thins it, _Beat.w its brightness; _Glow.y the flare where
//     it strikes the floor.
//   the pool (1): a flat quad on the floor, x and y -1..1 (×_Size.z m): a hot spot under the foot, a soft glow round it in
//     uneven rays and a ring running out (_Glow.z its radius 0..1, _Glow.w the pool's brightness).
// _Size.w a seed for this pillar, _Clock the show's clock (its flow slows with the show's slow motion). It fades within
// about 3 m of the camera. Light added on (Blend One One), _Color brighter than white at the core for the bloom.
Shader "ChessFight/Skill Pillar"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.12, 1, 0.8, 1)
        _Beat ("Tip, foot lift, thinning, brightness", Vector) = (1.15, -0.2, 1, 1)
        _Glow ("Head, foot flare, ring, pool", Vector) = (0, 1, 0, 1)
        _Size ("Radius, height, pool radius (m), seed", Vector) = (1.6, 14, 1.5, 0.3)
        _Clock ("Clock (s)", Float) = 0
        _Pool ("Pool (1) or beam (0)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" "PreviewType" = "Plane" }
        Blend One One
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

            float4 _Color, _Beat, _Glow, _Size;
            float _Clock, _Pool;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;      // beam: x -1..1, metres up from the foot; pool: x and z -1..1
                float3 world : TEXCOORD1;
                float4 floorAt : TEXCOORD2;   // R1211: SkillFloor.cginc
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 foot = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float3 w;
                if (_Pool > 0.5)
                {
                    w = foot + float3(v.vertex.x * _Size.z, 0.02, v.vertex.z * _Size.z);
                    o.p = v.vertex.xz;
                }
                else
                {
                    // Turned to the camera about the upright through the foot.
                    float3 to = _WorldSpaceCameraPos - foot;
                    to.y = 0;
                    float3 side = dot(to, to) > 1e-6 ? normalize(float3(to.z, 0, -to.x)) : float3(1, 0, 0);
                    float y = v.vertex.y * (_Size.y + 0.15) - 0.15;
                    w = foot + side * (v.vertex.x * _Size.x) + float3(0, y, 0);
                    o.p = float2(v.vertex.x, y);
                }
                o.world = w;
                o.pos = SkillFloorClip(w, o.floorAt);
                return o;
            }

            float3 Beam (float2 p, float t)
            {
                float H = max(_Size.y, 0.1), seed = _Size.w;
                float yy = max(p.y, 0), y = yy / H;
                float n1 = SkillNoise(float3(p.x * 1.6 + seed * 13, yy * 0.14 - t * 1.8, t * 0.3));
                float n2 = SkillNoise(float3(p.x * 4.5 + seed * 5, yy * 0.5 - t * 4.0, t * 0.8 + seed));
                float wob = 0.05 * SkillNoise(float3(yy * 0.3 - t * 2.5, seed * 7, t * 0.6)) * (0.3 + y);
                float spread = 1 + 0.45 * exp(-yy / 0.9);
                float x = (p.x + wob) / (max(_Beat.z, 0.05) * spread), x2 = x * x;
                float win = 1 - smoothstep(0.55, 1.0, abs(p.x));
                float core = exp(-x2 / 0.0022), body = exp(-x2 / 0.04), haze = exp(-x2 / 0.3);
                float streak = clamp(0.55 + 0.5 * n1 + 0.25 * n2, 0.05, 1.5);
                // A surge every 8 m or so running up at 13 m/s.
                float pq = (frac(yy * 0.12 - t * 1.6 + seed) - 0.5) / 0.07;
                float surge = exp(-pq * pq) * 0.8;
                float fall = exp(-yy / (0.5 * H));
                float top = 1 - smoothstep(0.5, 1.0, y + 0.12 * n1);
                float along = (0.3 + 0.7 * fall) * top;
                float below = 1 - smoothstep(_Beat.x - 0.05, _Beat.x + 0.01, y);
                float lifted = smoothstep(_Beat.y - 0.1, _Beat.y, y + 0.04 * n2);
                float dq = (y - _Beat.x) * H / 0.6;
                float head = exp(-dq * dq) * _Glow.x;
                float footGlow = exp(-yy / 0.45) * _Glow.y;
                float3 hot = lerp(_Color.rgb, float3(1, 1, 1) * max(max(_Color.r, _Color.g), _Color.b), 0.75);
                float3 deep = _Color.rgb * float3(0.45, 0.75, 1.15);
                float3 c = _Color.rgb * body * streak * 1.1 * (1 + surge)
                         + deep * haze * win * (0.18 + 0.25 * exp(-yy / 1.6)) * (0.75 + 0.25 * n1)
                         + hot * core * (2.4 + 0.6 * n2) * (1 + 0.5 * surge);
                c *= along * below * lifted;
                c += hot * (head * lifted + footGlow) * (core * 2.5 + body * 1.4 + haze * win * 0.45);
                return c * _Beat.w;
            }

            float3 Pool (float2 p, float t)
            {
                float r = length(p), a = atan2(p.y, p.x);
                float pool = exp(-r * r / 0.05), glow = exp(-r * r / 0.35) * 0.5;
                float dr = (r - _Glow.z) / 0.045;
                float ring = exp(-dr * dr) * (1 - _Glow.z) * (1 - _Glow.z) * 2.4 * step(0.001, _Glow.z);
                float rays = 0.55 + 0.45 * SkillNoise(float3(cos(a) * 2.5 + _Size.w * 9, sin(a) * 2.5, t * 0.6));
                float3 hot = lerp(_Color.rgb, float3(1, 1, 1) * max(max(_Color.r, _Color.g), _Color.b), 0.75);
                float3 c = _Color.rgb * (glow * rays + ring) + hot * pool * 1.8;
                return c * _Glow.w * (1 - smoothstep(0.85, 1, r));
            }

            float4 frag (v2f i) : SV_Target
            {
                SkillFloorCut(i.floorAt, i.pos.xy);
                float t = _Clock;
                float3 c = _Pool > 0.5 ? Pool(i.p, t) : Beam(i.p, t);
                float near = saturate((distance(i.world, _WorldSpaceCameraPos) - 1.0) / 2.2);
                return float4(c * near, 0);
            }
            ENDCG
        }
    }
}
