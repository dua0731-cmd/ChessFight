// R1120 12-25, the user: "얼음 연못에 산타랑 루돌프 루돌프 썰매가 하늘에서 움직이면서 무지개 다리를 만들면서 그 연출을 하고 싶은데" - what
// the flying sleigh leaves in the sky (RoyalIcePondSanta.cs), all of it a function of where the sleigh is on its round:
//  _Part 0  the rainbow bridge: a strip along the whole round, there only where the sleigh passed less than _Life seconds
//           ago (and not before _Laid: an empty sky at first). It is laid flat under the runners and leans over towards the pond behind them, so whoever looks up from the
//           ice sees its colours, red outside; at the end it breaks up into flakes. POSITION the round's point, NORMAL up,
//           TANGENT inwards (to the pond), uv: how far round (0 - 1), across (0 outside, 1 inside).
//  _Part 1  the sparkling powder shaken off the runners: small stars that drift down and go out. POSITION where on
//           the round, NORMAL its own way out, uv the corner, uv2: how far round, its own number.
//  _Part 2  the glow round Rudolph's nose: one quad, uv the corner.
Shader "ChessFight/Royal Ice Pond Rainbow"
{
    Properties
    {
        _Part ("Bridge 0, powder 1, nose 2", Float) = 0
        _Head ("How far round the sleigh is", Float) = 0
        _Period ("A round (s)", Float) = 40
        _Life ("How long the bridge stays (s)", Float) = 24
        _Tilt ("The bridge leans: at the runners, later (degrees)", Vector) = (20, 78, 0, 0)
        _Width ("The bridge's width: at the runners, later (m)", Vector) = (3.6, 6.4, 0, 0)
        _Strength ("How dense", Range(0, 1)) = 0.66
        _Laid ("How long it has been laid here (s)", Float) = 99
        _Size ("The nose's glow (m)", Float) = 0.9
        _Now ("The clock in the round (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tilt, _Width;
                float _Part, _Head, _Period, _Life, _Strength, _Size, _Now, _Laid;
            CBUFFER_END
            struct Attributes { float3 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 more : TEXCOORD1; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float4 c : TEXCOORD3; float fog : TEXCOORD4; };

            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y);
            }
            float Age(float u) { return frac(_Head - u) * _Period; }
            // red outside to violet inside, seven soft bands; linear light, kept a little milky as a rainbow is
            half3 Bands(float v)
            {
                const half3 hue[7] = { half3(0.95, 0.08, 0.10), half3(1.0, 0.30, 0.04), half3(1.0, 0.72, 0.06), half3(0.14, 0.72, 0.16),
                                       half3(0.05, 0.50, 0.95), half3(0.10, 0.16, 0.85), half3(0.45, 0.11, 0.80) };
                float x = saturate(v) * 6.999, i = floor(x), f = x - i;
                half3 a = hue[(int)i], b = hue[(int)min(i + 1, 6)];
                return lerp(a, b, smoothstep(0.62, 1, f));
            }

            Varyings vert(Attributes a)
            {
                Varyings o = (Varyings)0;
                float3 ws;
                if (_Part < 0.5)
                {
                    float age = Age(a.uv.x);
                    if (age > _Life + 2) age = 0;                                     // still ahead of the sleigh
                    float lean = radians(lerp(_Tilt.x, _Tilt.y, smoothstep(0.3, 3.5, age)));
                    float wide = lerp(_Width.x, _Width.y, smoothstep(0, 4, age));
                    float3 across = a.t.xyz * cos(lean) - a.n * sin(lean);
                    float3 p = a.p + across * (a.uv.y - 0.5) * wide - a.n * 0.12;
                    p.y += 0.16 * sin(a.uv.x * 157.08 + _Now * 0.9424778) * smoothstep(1, 6, age);   // it sways a little (whole turns a round)
                    ws = TransformObjectToWorld(p);
                    o.n = TransformObjectToWorldDir(a.t.xyz * sin(lean) + a.n * cos(lean));
                    o.uv = a.uv;
                }
                else if (_Part < 1.5)
                {
                    float age = Age(a.more.x), seed = a.more.y, life = lerp(2.2, 6.5, frac(seed * 7.13));
                    float3 p = a.p + a.n * (0.25 + 1.1 * (1 - exp(-age * 0.8))) - float3(0, 0.35 * age + 0.02 * age * age, 0);
                    ws = TransformObjectToWorld(p);
                    float on = step(age, life) * step(age, _Laid) * smoothstep(0, 0.1, age) * (1 - smoothstep(0.55, 1, age / life));
                    float blink = pow(saturate(0.5 + 0.5 * sin(age * lerp(5, 11, frac(seed * 3.7)) + seed * 40)), 3);
                    float eye = max(abs(TransformWorldToHClip(ws).w), 0.01), px = eye * 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float size = max(lerp(0.12, 0.42, frac(seed * 5.3)), px * 2.2) * (0.45 + 0.55 * blink) * step(0.001, on);
                    float2 k = a.uv * 2 - 1;
                    ws += (UNITY_MATRIX_V[0].xyz * k.x + UNITY_MATRIX_V[1].xyz * k.y) * size;
                    half3 tint = lerp(half3(1, 0.86, 0.55), Bands(frac(seed * 9.7)) + 0.25, 0.45);
                    o.c = float4(tint * (0.35 + 1.15 * blink), on);
                    o.uv = a.uv;
                }
                else
                {
                    ws = TransformObjectToWorld(float3(0, 0, 0));
                    float2 k = a.uv * 2 - 1;
                    float beat = 0.88 + 0.12 * sin(_Now * 6.2831853 * 0.6);
                    ws += (UNITY_MATRIX_V[0].xyz * k.x + UNITY_MATRIX_V[1].xyz * k.y) * _Size * beat;
                    ws += normalize(GetCameraPositionWS() - ws) * 0.25;                // in front of the nose itself
                    o.c = float4(1, 0.06, 0.03, beat);
                    o.uv = a.uv;
                }
                o.ws = ws;
                o.cs = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 k = i.uv * 2 - 1;
                if (_Part > 1.5)
                {
                    float r = length(k), far = saturate(1 - r);
                    half glow = far * far * 0.6 + smoothstep(0.36, 0.05, r) * 0.35;
                    return half4((i.c.rgb * glow + half3(1, 0.16, 0.08) * smoothstep(0.24, 0, r) * 0.5) * i.c.a, far * far * 0.35 * i.c.a);
                }
                if (_Part > 0.5)
                {
                    float r = length(k), cross = max(0, 1 - abs(k.x) * 9 * (0.25 + r)) * saturate(1 - abs(k.y)) + max(0, 1 - abs(k.y) * 9 * (0.25 + r)) * saturate(1 - abs(k.x));
                    float star = saturate(cross) * saturate(1 - r) * 1.5 + smoothstep(0.22, 0, r);
                    return half4(i.c.rgb * star * i.c.a, 0);
                }
                float age = Age(i.uv.x), v = i.uv.y, along = i.uv.x * 390;                    // metres round, about
                float alpha = smoothstep(0, 0.35, age) * step(age, _Life) * smoothstep(0, 0.8, _Laid - age);   // nothing from before it began
                // it goes in flakes, the outside first
                float flake = 0.6 * N(float2(along * 0.9, v * 7)) + 0.4 * N(float2(along * 2.7 + 9, v * 19));
                float left = (_Life - age) / 6 + (v - 0.5) * 0.25;
                float gone = smoothstep(flake - 0.10, flake + 0.10, left * 1.25);
                float brim = saturate(1 - abs(left * 1.25 - flake) * 9) * step(left, 0.95);
                // soft at both edges, a thin bright rail along each
                float edge = min(v, 1 - v) * lerp(_Width.x, _Width.y, smoothstep(0, 4, age));
                alpha *= smoothstep(0, 0.35, edge) * gone;
                float rail = smoothstep(0.10, 0.22, edge) * smoothstep(0.42, 0.26, edge);
                half3 c = Bands((v - 0.03) / 0.94);
                float3 view = normalize(GetCameraPositionWS() - i.ws);
                float facing = abs(dot(normalize(i.n), view));
                // light runs back along it from the sleigh, and slow silk on it
                float run = exp(-age * 0.9) * 0.9;
                float pulse = pow(saturate(0.5 + 0.5 * sin(along * 0.16 + _Now * 6.2831853 * 0.35)), 12) * 0.35;
                float silk = N(float2(along * 0.22 + 3, v * 3)) * 0.35 + 0.80;
                float dust = pow(H(floor(float2(along * 5, v * 34))), 60) * (0.5 + 0.5 * sin(_Now * 6.2831853 * 1.5 + along * 3));
                c = c * silk * (0.92 + run + pulse) + half3(1, 0.97, 0.9) * (rail * 0.22 + saturate(dust) * 0.7 + brim * 0.5 + run * 0.12);
                alpha *= _Strength * lerp(1, 0.86, facing * facing);
                c = MixFog(c, i.fog);
                return half4(c * alpha, alpha * 0.94);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
