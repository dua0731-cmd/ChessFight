// R1227: the bishop's holy water lying on the floor (PawnRushSkillFx.RealBishopWater.cs): a wet pool on a sheet laid along the floor
// (PawnRushSkillPool: uv the world's x and z, z the metres to where the floor ends). Its
// edge wanders and stands up in a thin bright lip as water's does, the floor shows darker and bluer through it, rings run
// out where drops fall in, small waves cross it, and the sun and the sky glint off them. Round the lip a line of its
// team's light (_Edge). _Size: the quad's side (m); _Radius: the pool's; _Fade: 1 there .. 0 dried up. Blended over the
// floor, so it needs no copy of the picture behind it.
Shader "ChessFight/Skill Water"
{
    Properties
    {
        _Deep ("Water", Color) = (0.16, 0.36, 0.46, 0.5)
        [HDR] _Sky ("Sky in it", Color) = (0.75, 0.9, 1.0, 1)
        [HDR] _Edge ("Edge light", Color) = (0.6, 0.9, 1.2, 1)
        _Size ("Quad", Float) = 3
        _Radius ("Pool", Float) = 1.5
        _Fade ("Fade", Range(0, 1)) = 1
        _Seed ("Shape", Float) = 0
        _Drop0 ("Drop 1 (x, z, age)", Vector) = (0, 0, 9, 0)
        _Drop1 ("Drop 2", Vector) = (0, 0, 9, 0)
        _Drop2 ("Drop 3", Vector) = (0, 0, 9, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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

            float4 _Deep, _Sky, _Edge, _Drop0, _Drop1, _Drop2;
            float _Size, _Radius, _Fade, _Seed;
            float4 _MainLightPosition;   // URP's
            half4 _MainLightColor;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 uv : TEXCOORD0;
                float4 floorAt : TEXCOORD1;
                float3 up : TEXCOORD2;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = SkillFloorClip(mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz, o.floorAt);
                o.uv = v.texcoord.xyz;
                o.up = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            // (pow of something below 0 is nothing at all: a hole in the pool)
            float Sq(float x) { return x * x; }

            // A ring running out from a drop: its slope at p.
            float2 Ring(float2 p, float4 drop)
            {
                float2 d = p - drop.xy;
                float r = length(d) + 1e-4, at = drop.z * 0.75;
                float w = exp(-Sq((r - at) / 0.09)) * saturate(1 - drop.z / 1.1) * saturate(drop.z * 20);
                return d / r * cos((r - at) * 42) * w;
            }

            float4 frag (v2f i) : SV_Target
            {
                SkillFloorCut(i.floorAt, i.pos.xy);
                float3 world = i.floorAt.xyz;
                float2 p = (i.uv.xy - 0.5) * _Size;
                float r = length(p), ang = atan2(p.y, p.x);
                // The edge: a round pool with a few soft lobes.
                float2 way = p / max(r, 1e-4);
                float lobe = SkillNoise(float3(way * 1.3, _Seed)) * 0.09 + SkillNoise(float3(way * 3.1, _Seed + 7)) * 0.035;
                float inside = (_Radius * (1 + lobe) - r) / max(_Radius, 0.05);   // 0 at the edge, up to 1 in the middle
                inside = min(inside, i.uv.z / max(_Radius, 0.05));   // (and it ends where the floor does)
                float aa = fwidth(inside) * 1.2 + 1e-4;
                float body = smoothstep(0, aa, inside);
                float halo = exp(-Sq(max(0, -inside) / 0.06)) * (1 - body);
                if (body + halo < 0.004) discard;

                // Its surface: small waves, the drops' rings, and the lip curling down at the edge.
                float t = _Time.y;
                float2 slope = 0;
                slope += float2(SkillNoise(float3(p * 2.1, t * 0.5)), SkillNoise(float3(p * 2.1 + 9, t * 0.5))) * 0.05;
                slope += float2(SkillNoise(float3(p * 6.3, t * 0.9)), SkillNoise(float3(p * 6.3 + 5, t * 0.9))) * 0.025;
                slope += (Ring(p, _Drop0) + Ring(p, _Drop1) + Ring(p, _Drop2)) * 0.3;
                float lip = exp(-Sq((inside - 0.02) / 0.028));
                slope += way * lip * 0.75;
                float3 n = normalize(normalize(i.up) + float3(slope.x, 0, slope.y));
                float3 v = normalize(_WorldSpaceCameraPos - world);
                float ndv = saturate(dot(n, v));
                float fresnel = 0.03 + 0.97 * pow(1 - ndv, 5);
                float3 l = normalize(_MainLightPosition.xyz + 1e-5), h = normalize(l + v);
                float spec = pow(saturate(dot(n, h)), 900) * 2.4;
                float broad = pow(saturate(dot(n, h)), 40) * 0.05;
                float depth = smoothstep(0, 0.45, inside);
                float cover = _Deep.a * lerp(0.6, 1, depth);
                float3 col = _Deep.rgb * cover;
                col += _Sky.rgb * (fresnel * 0.75 + saturate(slope.x * 1.8 + slope.y * 1.2) * 0.1 + lip * 0.16);
                col += _MainLightColor.rgb * (spec + broad);
                float a = saturate(cover + fresnel * 0.6 + lip * 0.12);
                // Where the light comes through the water it gathers in slow bright threads on the floor.
                float web = 1 - abs(SkillNoise(float3(p * 2.6 + slope * 3, t * 0.45)));
                col += _Sky.rgb * pow(saturate(web), 9) * 0.09 * depth;
                float line1 = exp(-Sq((inside + 0.012) / 0.014));
                float3 edge = _Edge.rgb * (line1 + halo * 0.4) * _Edge.a;
                float4 res = float4(col, a) * body;
                res.rgb = res.rgb * (1 - saturate(line1 * _Edge.a * 0.85)) + edge;
                res.a = max(res.a, saturate(line1 + halo * 0.35) * _Edge.a * 0.85);
                return res * _Fade;
            }
            ENDCG
        }
    }
}
