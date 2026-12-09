// R1033 (Sword Fight, the bishop's 성검 소환; 사용자 12-09 "비숍 칼 원기둥 쉐이더 그래픽 더 좋게 해"): the shaft of light
// from the gate in the clouds down onto the board, and the pillar at the blow. Was the cylinder with Skill Glow's beam
// texture on it, which drew as a flat pale slab with hard sides. This one draws it as a volume of light: each pixel follows
// its view ray through the cylinder (radius 1 round its own y axis, y 0..1 - PawnRushSkillFx's Cylinder, turned upside
// down so y 0 is the gate) and adds up a light that is densest on the axis (a Gaussian across, _Width; integrated with
// erf, so its edges melt away and a thin slice of it is faint), with a white-hot core (_Core), rays that stand in it round
// the axis and turn slowly (_Rays, fixed in the world, not on the screen) and light pouring down them (_Flow), the gate's
// glare at the top (_TopGlow) and where it strikes the board (_FootGlow). What stands inside it (the camera's depth)
// cuts the ray short, so a piece in the light is lit in front and hides the light behind; it fades near the camera
// (_Near). Added on (light only). Built-in style like Skill Glow (URP draws it unlit; the URP assets keep the depth
// texture on).
Shader "ChessFight/Skill Light Shaft"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _NoiseTex ("Noise (tiles)", 2D) = "gray" {}
        _Width ("Falloff across (higher = thinner)", Range(1, 16)) = 4.5
        _Core ("White-hot core", Range(0, 4)) = 1
        _CoreWidth ("Core's falloff", Range(4, 80)) = 28
        _Rays ("Rays round it (whole number)", Float) = 9
        _RayAmount ("Rays' strength", Range(0, 1)) = 0.65
        _Flow ("Light pouring down (m/s, below 0 up)", Float) = 1.6
        _TopGlow ("Glare at the top", Range(0, 4)) = 1.2
        _FootGlow ("Glare at the foot", Range(0, 4)) = 0.8
        _Near ("Fades within this of the camera (m)", Float) = 3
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

            sampler2D _NoiseTex;
            float4 _Color;
            float _Width, _Core, _CoreWidth, _Rays, _RayAmount, _Flow, _TopGlow, _FootGlow, _Near;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 obj : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.obj = v.vertex.xyz;
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                return o;
            }

            // erf, near enough (within 0.0005).
            float Erf (float x) { return tanh(x * (1.128379 + 0.1009 * x * x)); }

            float Noise (float2 uv) { return tex2Dlod(_NoiseTex, float4(uv, 0, 0)).r; }

            // The rays at a point on the cylinder's wall (its angle round, its height in metres): long bright streaks
            // standing round the axis, the light running down them, a finer shimmer pouring faster.
            float Rays (float3 p, float metres, float t)
            {
                float around = atan2(p.z, p.x) * 0.15915494 * _Rays + t * 0.012;
                float y = p.y * metres;
                float slow = Noise(float2(around, y * 0.018 - t * _Flow * 0.018));
                float fine = Noise(float2(around * 2 + 0.37, y * 0.07 - t * _Flow * 0.07));
                return smoothstep(0.28, 0.78, slow) * 0.75 + smoothstep(0.35, 0.8, fine) * 0.45;
            }

            float4 frag (v2f i) : SV_Target
            {
                // The view ray in the cylinder's own space, from the camera (t 0) through this point on its near wall (t 1).
                float3 ro = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 d = i.obj - ro;
                float a = max(dot(d.xz, d.xz), 1e-6);
                float tm = -dot(ro.xz, d.xz) / a;                 // where it passes nearest the axis
                float2 q = ro.xz + d.xz * tm;
                float r2 = saturate(dot(q, q));                   // how near (0 on the axis, 1 the wall)
                float half_ = sqrt(1 - r2) / sqrt(a);
                float tIn = max(0, tm - half_), tOut = tm + half_;
                // Out through the top or the foot (looking along it).
                if (abs(d.y) > 1e-5)
                {
                    float ty0 = -ro.y / d.y, ty1 = (1 - ro.y) / d.y;
                    tIn = max(tIn, min(ty0, ty1));
                    tOut = min(tOut, max(ty0, ty1));
                }
                // Cut short by what stands in it (eye depth grows with t along the ray: t 1 is this point).
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float tEnd = min(tOut, scene / max(i.screen.z, 1e-4));
                if (tEnd <= tIn) return 0;

                // The light along what is left of the ray: exp(-w r^2) across, integrated (erf) from tIn to tEnd.
                float sa = sqrt(_Width * a), sc = sqrt(_CoreWidth * a);
                float seen = 0.5 * (Erf((tEnd - tm) * sa) - Erf((tIn - tm) * sa));
                float seenCore = 0.5 * (Erf((tEnd - tm) * sc) - Erf((tIn - tm) * sc));
                float body = exp(-_Width * r2) * seen;
                float core = exp(-_CoreWidth * r2) * seenCore * _Core;

                float metres = length(unity_ObjectToWorld._m01_m11_m21);
                float t = _Time.y;
                // Its height where the light is densest on this ray (0 the gate, 1 the board).
                float3 peak = ro + d * clamp(tm, tIn, tEnd);
                float y = saturate(peak.y);
                float along = 0.35 + 0.5 * pow(1 - y, 1.5)
                    + _TopGlow * exp(-y * metres / 2.5)
                    + _FootGlow * exp(-(1 - y) * metres / 1.2);
                along *= smoothstep(0, 0.02, y);

                // The rays where it goes in and where it comes out, so they stand round the axis in the world.
                float rays = 0.5 * (Rays(ro + d * tIn, metres, t) + Rays(ro + d * tEnd, metres, t));
                rays = lerp(1, 0.25 + 1.3 * rays, _RayAmount);

                float breathe = 0.93 + 0.07 * sin(t * 2.1) + 0.03 * sin(t * 5.3);
                float3 world = mul(unity_ObjectToWorld, float4(peak, 1)).xyz;
                float near = saturate((distance(world, _WorldSpaceCameraPos) - 0.5 * _Near) / max(0.01, _Near));

                float3 white = dot(_Color.rgb, float3(0.3, 0.45, 0.25)) * 1.3;
                float3 light = _Color.rgb * body * rays + lerp(_Color.rgb, white, 0.75) * core * (0.7 + 0.3 * rays);
                return float4(light * along * breathe * near, 0);
            }
            ENDCG
        }
    }
}
