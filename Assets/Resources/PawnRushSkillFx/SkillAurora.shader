// R1028 (사용자 12-09 "공통작업 밤화면에 오로라도 실제로 멋있게 보이게 해줘"; then "오로라 그래픽을 더 좋게 해" and "이렇게
// 빽빽하게 되있는게 아니라 약간만 있는 걸 원해"): a ribbon of the northern lights for Sword Fight's ultimate night
// (PawnRushSkillFx.SwordAurora.cs). Pure light added on top (no fog: it hangs past the fog's start), drawn on a ribbon whose
// uv.x is metres along it, uv.y 0 at its foot and 1 at its top, uv.z a seed for this curtain, uv.w its height there (m);
// vertex colour r its brightness and a its ends' fade. Sparse, not a wall of light: lit only in stretches along each
// ribbon (dark sky between), a sharp ragged lower edge with a thin rose fringe, soft rays rising from it with a few
// brighter streaks, a short green body and a faint violet above, the ribbon folding and swaying. Where a fold turns
// edge-on to the eye it is brighter (more of the sheet in the line of sight, as a real curtain). _Reveal draws it up from
// the foot (each ray at its own pace, its tip bright); _Flare brightens the foot as it breaks out and a surge runs along
// each ribbon (_Since, seconds since then).
Shader "ChessFight/Skill Aurora"
{
    Properties
    {
        [HDR] _Color ("Brightness and tint", Color) = (1, 1, 1, 1)
        _Reveal ("Drawn up so far (0..1)", Range(0, 1.5)) = 1
        _Flare ("Break-out flare at the foot", Range(0, 4)) = 0
        _Since ("Seconds since it broke out", Float) = 30
        _Fold ("Fold sway (m)", Float) = 0.8
    }
    SubShader
    {
        // After the night's dome (2900) and stars (2901), before every effect: only where nothing solid is in front.
        Tags { "Queue" = "Transparent-95" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" "PreviewType" = "Plane" }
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
            #include "SkillNoise.cginc"

            float4 _Color;
            float _Reveal, _Flare, _Since, _Fold;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                // (the ragged foot's height (m), how lit this stretch is, the broad ray bundles: all along the ribbon only)
                float4 along : TEXCOORD3;
            };

            // The folds at a point along the ribbon (m, before _Fold): three waves running along it, their sum's size
            // itself wandering.
            float Fold(float s, float seed, float t)
            {
                float amp = 0.65 + 0.35 * SkillNoise(float3(s * 0.013, seed * 5.0, t * 0.03));
                return amp * (2.6 * sin(s * 0.075 + t * 0.23 + seed * 6.1)
                            + 1.3 * sin(s * 0.21 - t * 0.41 + seed * 2.3)
                            + 0.55 * sin(s * 0.47 + t * 0.7 + seed * 9.7));
            }

            v2f vert (appdata v)
            {
                v2f o;
                float t = _Time.y, s = v.uv.x, h = v.uv.y, seed = v.uv.z;
                float a = _Fold * (0.75 + 0.25 * h);
                // Swayed across the ribbon, and the normal turned with the fold's slope (for the edge-on glow).
                float slope = (Fold(s + 0.5, seed, t) - Fold(s - 0.5, seed, t)) * a;
                float3 alongDir = cross(v.normal, float3(0, 1, 0));
                v.vertex.xyz += v.normal * (Fold(s, seed, t) * a);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(normalize(v.normal - alongDir * slope));
                o.uv = v.uv;
                o.color = v.color;
                float foot = 0.8 + 0.8 * SkillNoise(float3(s * 0.045, seed * 7.0, t * 0.07))
                                 + 0.35 * SkillNoise(float3(s * 0.23 - t * 0.5, seed * 3.0 + 5.0, t * 0.25));
                // Lit only in stretches (about 40 m each, drifting slowly), dark between: the "약간만".
                float lit = smoothstep(0.12, 0.6, SkillNoise(float3(s * 0.024, seed * 3.1, t * 0.04)));
                float wave = 0.78 + 0.22 * sin(s * 0.16 - t * 1.15 + seed * 4.0);
                float broad = saturate(0.55 + 0.6 * SkillNoise(float3(s * 0.17 + t * 0.3, h * 0.35, t * 0.06 + seed * 2.0)));
                o.along = float4(foot, lit * wave, broad, 0);
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _Time.y, s = i.uv.x, h = i.uv.y, seed = i.uv.z, height = i.uv.w;
                float y = h * height, up = y - i.along.x, u = max(up, 0);

                // Rays: soft streaks rising from the foot, a few brighter, drifting along and flickering.
                float n1 = SkillNoise(float3(s * 0.45 + t * 0.5, y * 0.025, t * 0.15 + seed * 3.0));
                float ray = pow(saturate(1 - abs(n1)), 4.0);
                float rays = (0.4 + 0.6 * i.along.z) * (0.45 + 0.75 * ray);

                // Up the ribbon (m): a sharp lower edge with a bright line at it, a short green body; a faint violet higher.
                float rise = smoothstep(-0.25, 0.3, up);
                float green = rise * (0.45 * exp(-u * u / 0.4) + exp(-u / (0.13 * height)) + 0.15 * exp(-u / (0.4 * height)));
                float hr = u / height;
                float red = rise * smoothstep(0.15, 0.5, hr) * exp(-max(hr - 0.5, 0) / 0.2) * 0.25;
                // (its top ragged, tied to the rays)
                float top = 1 - smoothstep(0.45, 0.9, h + 0.2 * (ray - 0.5));

                // Breaking out: the rays shoot up from the foot each at its own pace, their tips bright; a surge runs
                // along the ribbon.
                float tip = _Reveal * 1.25 * (0.8 + 0.35 * ray);
                float shown = smoothstep(0, 0.06, tip - h);
                float dq = (tip - h) / 0.05;
                float tipGlow = exp(-dq * dq) * (1 - smoothstep(0.7, 1.0, _Reveal)) * 1.5;
                float ds = (s - _Since * 40.0) / 12.0;
                float surge = 1.6 * exp(-ds * ds) * exp(-_Since / 2.5);

                // A fold seen edge-on glows brighter.
                float facing = abs(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                float gain = lerp(1.0, rsqrt(facing * facing + 0.06), 0.75);

                // Colour: a thin rose fringe at the foot, the green body, the violet above.
                float pink = exp(-u / 0.35) * smoothstep(-0.25, 0.1, up);
                float3 c = lerp(float3(0.08, 1.0, 0.36), float3(1.0, 0.18, 0.5), 0.6 * pink) * green * rays
                         + float3(0.6, 0.12, 0.9) * red * rays;
                float k = i.along.y * top * shown * i.color.a * i.color.r * gain * (1 + _Flare * exp(-u * 0.8) + surge + tipGlow);
                return float4(c * k * _Color.rgb, 0);
            }
            ENDCG
        }
    }
}
