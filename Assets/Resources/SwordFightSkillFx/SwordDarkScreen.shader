// 암전 on the screen of whoever is caught in it (2026-12-31, the reworked version SwordVariant.Trio; the user: "암전을 쓸 때
// 상대 화면에는 검은 화면과 암전 눈 밖에 보이지 않아야 해"). One full picture, drawn into a texture of its own
// (SwordFightSkillFx.DarkScreen.cs) and laid over everything, the HUD too:
//  - ink runs in from the edges until the picture is black (_Close 0..1; at 1 every pixel is black, whatever the noise);
//  - in it only the eyes, where she will come out (_Eye.xy, in half screen heights from the middle; _Eye.z their size;
//    _Eye.w the picture's width over its height), opening, narrowing, coming on;
//  - then the cut: a line of light across the black (_Slash.x 0..1), and the two halves of the dark part along it.
// The second pass is her sword as she swings it in there (the user, the same day: "칼을 휘두르면 상대 화면에 칼 휘두르는 게 보이게"):
// light added to that picture, its alpha left as it is, so the black goes on hiding everything else.
// The third pass is what gives that light, solid ("검 베기 잔상이 3D화"): her sword's own model (DARK_SWORD) and the crescent it
// leaves (uv: across, how old, how hard, m along), lit from her eyes and from over them, with depth. Its alpha is left too.
// Out: plain (not premultiplied) colour and alpha, for GUI.DrawTexture.
Shader "ChessFight/Sword Dark Screen"
{
    Properties
    {
        _MainTex ("(unused)", 2D) = "black" {}
        _Edge ("Eyes", Color) = (0.95, 0.035, 0.02, 1)
        _Lip ("Hot", Color) = (1, 0.62, 0.26, 1)
        _Deep ("Deep", Color) = (0.20, 0, 0, 1)
        _Blade ("The cut's light", Color) = (1, 0.93, 0.78, 1)
        _Gold ("The queen's own", Color) = (0.95, 0.66, 0.20, 1)
        _Lit ("Her sword, how much", Range(0, 1)) = 1
        _EyeAt ("Seen from (world)", Vector) = (0, 0, 0, 0)
        _GlowAt ("Lit from (world)", Vector) = (0, 1, 0, 0)
        _Close ("Ink", Range(0, 1)) = 1
        _Open ("Lids", Range(0, 1)) = 1
        _Fierce ("Narrowed", Range(0, 1)) = 0
        _Lunge ("Coming on", Range(0, 1)) = 0
        _Fade ("All of it", Range(0, 1)) = 1
        _Eye ("Eyes: x, y, size, aspect", Vector) = (0, 0, 0.5, 1.7778)
        _Look ("Irises: x, y", Vector) = (0, 0, 0, 0)
        _Slash ("Cut: progress, angle, light", Vector) = (0, -0.4, 1, 0)
        _Clock ("Clock (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SwordDarkEyes.cginc"

            float4 _Edge, _Lip, _Deep, _Blade, _Eye, _Look, _Slash;
            float _Close, _Open, _Fierce, _Lunge, _Fade, _Clock;

            float4 frag(v2f_img i) : SV_Target
            {
                float aspect = max(_Eye.w, 0.1);
                float2 p = (i.uv * 2.0 - 1.0) * float2(aspect, 1.0);
                float size = max(_Eye.z, 0.02);

                // The ink: in from the edges, its front torn into fingers. Closed, nothing of the noise is left in it.
                float2 even = p / float2(aspect, 1.0);
                float reach = length(even);
                float fingers = DkFbm(even * 2.6 + float2(_Clock * 0.7, -_Clock * 0.9)) - 0.5;
                float front = lerp(2.05, -0.75, saturate(_Close));
                float ink = smoothstep(front - 0.16, front + 0.16, reach + fingers * 0.9);
                ink = _Close >= 0.999 ? 1.0 : ink;

                // The eyes, with the way they have come left behind them as they lunge.
                float2 q = (p - _Eye.xy) / size;
                float aa = fwidth(q.y) + 1e-4;
                float4 eyes = DkEyes(q, _Open, _Fierce, _Look.xy, _Clock, aa, _Edge.rgb, _Lip.rgb, _Deep.rgb);
                float lunge = saturate(_Lunge);
                if (lunge > 0.001)
                {
                    eyes.rgb += DkEyes(q * (1.0 + 0.28 * lunge), _Open, _Fierce, _Look.xy, _Clock - 0.02, aa, _Edge.rgb, _Lip.rgb, _Deep.rgb).rgb * 0.42 * lunge;
                    eyes.rgb += DkEyes(q * (1.0 + 0.62 * lunge), _Open, _Fierce, _Look.xy, _Clock - 0.04, aa, _Edge.rgb, _Lip.rgb, _Deep.rgb).rgb * 0.20 * lunge;
                }

                // The cut, through the eyes: first its line runs across, then the black opens along it.
                float t = saturate(_Slash.x);
                float s = sin(_Slash.y), c = cos(_Slash.y);
                float2 off = p - _Eye.xy;
                float along = off.x * c + off.y * s, over = off.y * c - off.x * s;
                float line01 = saturate(t / 0.26), part = saturate((t - 0.20) / 0.80);
                float head = lerp(-3.4, 3.4, line01);
                float drawn = 1.0 - smoothstep(head - 0.25, head, along);
                float torn = (DkFbm(float2(along * 3.2, over * 1.5 + 7.0)) - 0.5) * 0.55 * part;
                float gap = pow(part, 1.55) * 3.9;
                float past = abs(over) - gap - torn * smoothstep(0.0, 0.25, part);
                float open = t > 0.0 ? 1.0 - smoothstep(0.0, 0.02 + 0.10 * part, past) : 0.0;
                open *= step(0.0001, part);
                float width = lerp(0.010, 0.030, part);
                float blade = exp(-DkSq(max(past, 0.0) / width)) * drawn * (1.0 - smoothstep(0.55, 1.0, t)) * step(0.0001, t);
                float ember = exp(-max(past, 0.0) / 0.09) * drawn * (1.0 - smoothstep(0.45, 1.0, t)) * step(0.0001, t);
                float seen = 1.0 - smoothstep(0.0, 0.42, t);

                float3 col = eyes.rgb * seen * ink + (_Blade.rgb * blade + _Edge.rgb * ember * 0.55) * saturate(_Slash.z);
                float a = ink * (1.0 - open);
                return float4(saturate(col), saturate(a) * saturate(_Fade));
            }
            ENDCG
        }

        Pass
        {
            Blend SrcAlpha One, Zero One

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SwordDarkEyes.cginc"

            float4 _Edge, _Blade;
            float _Clock;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float along = saturate(i.uv.x), hard = saturate(i.color.a);
                float3 col;
                if (i.uv.z > 1.5)
                {
                    // The line its point has drawn.
                    float across = abs(i.uv.y), left = 1.0 - along;
                    float core = 1.0 - smoothstep(0.10, 0.26, across);
                    float glow = exp(-across * 3.6) * (1.0 - smoothstep(0.55, 1.0, across));
                    col = (_Blade.rgb * core * left * left * 0.5 + _Edge.rgb * glow * left * 0.9) * smoothstep(0.0, 0.14, along);   // (out of the blade softly)
                }
                else
                {
                    // The blade: a hard line of light, thin at its point, and its glow.
                    float across = abs(i.uv.y);
                    float taper = (1.0 - smoothstep(0.80, 1.0, along)) * 0.75 + 0.25;
                    float ends = smoothstep(0.0, 0.10, along) * (1.0 - smoothstep(0.93, 1.0, along));
                    float core = 1.0 - smoothstep(0.07 * taper, 0.13 * taper + 0.02, across);
                    float glow = exp(-across * 4.2) * (1.0 - smoothstep(0.6, 1.0, across));
                    col = (_Blade.rgb * core + _Edge.rgb * glow * 0.6) * ends;
                }
                return float4(saturate(col), hard);
            }
            ENDCG
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ DARK_SWORD
            #include "UnityCG.cginc"
            #include "SwordDarkEyes.cginc"

            float4 _Edge, _Blade, _Gold, _EyeAt, _GlowAt;
            float _Clock, _Lit;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 uv : TEXCOORD2; };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 n = i.normal / max(length(i.normal), 1e-4);
                float3 e = _EyeAt.xyz - i.world;
                e /= max(length(e), 1e-4);
                n *= dot(n, e) < 0.0 ? -1.0 : 1.0;
                float3 g = _GlowAt.xyz - i.world;
                float far = length(g);
                g /= max(far, 1e-4);
                // Gold from over it, red from her eyes; what is turned from both is nearly the black it stands in.
                float3 above = normalize(float3(0.25, 1.0, 0.1));
                float top = saturate(dot(n, above));
                float red = saturate(dot(n, g) * 0.6 + 0.4) / (1.0 + far * far * 0.6);
                float rim = pow(1.0 - saturate(dot(n, e)), 3.0);
                float shine = pow(saturate(dot(n, normalize(e + above))), 26.0);
            #if defined(DARK_SWORD)
                float3 col = _Gold.rgb * (0.10 + 0.80 * top * top) + _Edge.rgb * red * 0.60 + lerp(_Gold.rgb, _Blade.rgb, 0.6) * rim * 0.95 + _Blade.rgb * shine;
                return float4(saturate(col), saturate(_Lit));
            #else
                float across = saturate(i.uv.x), left = 1.0 - saturate(i.uv.y), hard = saturate(i.uv.z);
                // Eaten away from its oldest and from its inner side, in shreds that run along it.
                float shreds = DkFbm(float2(across * 9.0, i.uv.w * 1.7 + 3.0));
                float eaten = left * 1.25 + across * 0.35 - 0.18 - shreds * 0.62 + (hard - 1.0) * 0.5;
                clip(eaten);
                float ember = exp(-max(eaten, 0.0) / 0.07);
                float edge = smoothstep(0.86, 0.99, across), ridge = exp(-DkSq((across - 0.66) / 0.035));
                float streak = 0.65 + 0.35 * DkNoise(float2(across * 34.0, i.uv.w * 2.2));
                top = saturate(top + (DkNoise(float2(across * 27.0, i.uv.w * 1.3)) - 0.5) * 0.42 * (1.0 - edge));   // grooves along it
                // Gold at its edge, the crimson of her eyes at its back.
                float3 body = lerp(_Edge.rgb * 0.40, _Gold.rgb, saturate(0.06 + 1.05 * top) * smoothstep(-0.10, 0.72, across));
                float3 col = body * (0.12 + 0.95 * top + 0.50 * red) * streak * lerp(0.45, 1.0, left);
                col += _Gold.rgb * (ridge * 0.55 + rim * 0.40 + edge * 0.45) * left + _Blade.rgb * (edge * left * left * 0.75 + shine * 0.7 * left);
                col += _Edge.rgb * (edge * 0.20 + ember * 0.9);
                return float4(saturate(col), saturate(_Lit) * smoothstep(0.0, 0.10, hard));
            #endif
            }
            ENDCG
        }
    }
}
