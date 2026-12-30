// Royal alchemy lab (R1122): the smoke and the sparks of the still's charges (2026-12-29; AlchemyCharge.shader has the user's words): drawn off
// the floor to the cauldron's foot, up its side and round the neck; out of the helmet's valve; down out of the beak pipe over the exit. One
// mesh of squares that face the eye (RoyalAlchemyLabDressing.Charge.cs). uv0 = corner and two chances; uv1 = where (0 drawn in, 1 the valve,
// 2 the exit, 3 what drips from the mouth before it; + 10 a spark), which of the three charges, how late behind it (s), its size (m);
// normal = the place it starts from; colour = its own (linear). Smoke covers, a spark only adds. Kind 4 is no square but a strip of smoke wound
// round the neck, where it is: uv0 = across, metres along, when a charge passes (s before it is out), a chance.
Shader "ChessFight/AlchemyPuff"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much the smoke covers", Range(0, 1)) = .6
        _Glow ("Sparks", Float) = 5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+12" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Puff"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick, _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 from : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings
            {
                float4 at : SV_POSITION;
                float4 uv : TEXCOORD0;                 // the corner; the picture's place
                float4 life : TEXCOORD1;               // how much of it there is, a spark, eye depth, fog
                half3 colour : TEXCOORD2;
                half3 sun : TEXCOORD3;
            };
            static const float2 Wall[8] = { float2(14.8, -8.5), float2(13.9, -5.6), float2(13.0, -1.8), float2(12.0, 1.2), float2(10.4, 2.4), float2(8.2, 3.6), float2(6.0, 5.0), float2(4.62, 6.7) };

            // In over the floor in a whirl (2.8 s), over the rail and the belly (2.2 s), round the neck (2.25 s to the helmet), turning about the still all the way.
            float3 Drawn(float t, float3 from, float2 s, float spark)
            {
                float angle = from.x, r, y;
                float in_ = saturate(t / 2.8), wall = saturate((t - 2.8) / 2.2), neck = saturate((t - 5.0) / 2.25);
                r = lerp(from.y, Wall[0].x, in_ * in_ * (1.6 - .6 * in_));
                y = lerp(-8.1, Wall[0].y, in_) + .25 * sin(6.2832 * (t * .5 + s.x)) * (1 - in_);
                if (wall > 0)
                {
                    float w = min(wall * 7.0, 6.999);
                    int k = (int)w;
                    float2 p = lerp(Wall[k], Wall[k + 1], w - k);
                    r = p.x; y = p.y;
                }
                if (neck > 0) { r = 4.62 - .18 * neck; y = lerp(6.7, 23.3, neck); }
                angle += 2.1 * in_ * in_ + .75 * wall + 1.5 * neck;
                float loose = lerp(.9, .22, saturate(t / 6.0)) * (spark > .5 ? 1.0 : .6);
                r += loose * (.3 + sin(6.2832 * (t * .7 + s.y)));
                angle += loose * .10 * sin(6.2832 * (t * .45 + s.x));
                return float3(cos(angle) * r, y, 6.0 + sin(angle) * r);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float spark = step(9.5, v.b.x), kind = v.b.x - 10 * spark, size = v.b.w, w = 6.2832;
                float2 s = v.a.zw;
                float4 charge = _AlchemyCharges[(int)(v.b.y + .5)];
                float before = charge.x, full = charge.y, there = 0, t, turn = s.x;
                float3 p = v.from;
                if (v.b.x > 3.5 && v.b.x < 4.5)
                {
                    float3 world = TransformObjectToWorld(v.at.xyz);
                    o.at = TransformWorldToHClip(world);
                    o.uv = v.a;
                    o.life = float4(1, 2, -mul(UNITY_MATRIX_V, float4(world, 1)).z, ComputeFogFactor(o.at.z));
                    o.colour = v.colour.rgb;
                    o.sun = saturate(dot(TransformObjectToWorldNormal(v.from), _MainLightPosition.xyz));
                    return o;
                }
                float2 round_ = float2(cos(w * s.x), sin(w * s.x));
                s = frac(s + charge.z);
                if (kind < .5)
                {
                    t = 11.0 - before - v.b.z;
                    p = Drawn(max(t, 0), v.from, s, spark);
                    there = smoothstep(0.0, .9, t) * (1 - (spark > .5 ? smoothstep(6.4, 7.25, t) : smoothstep(4.9, 5.9, t)));
                    float up = saturate((t - 3.4) / 2.0);
                    size *= spark > .5 ? 1 : lerp(1.0, .45, up);
                    there *= spark > .5 ? (.40 + .6 * sin(w * (t * 1.7 + s.x)) * sin(w * (t * 1.1 + s.y))) * lerp(1.0, .6, up) : .62;
                }
                else if (kind < 1.5)
                {
                    // the valve lets a full one by and takes a spent one's all
                    float big = lerp(1.0, .55, full), life;
                    t = 3.45 - before - v.b.z;
                    life = t / (spark > .5 ? 1.25 : 1.9);
                    if (spark > .5) p += float3(round_.x * (.4 + 2.2 * s.y) * t, (6.5 + 4.5 * s.y) * big * t - 4.9 * t * t, round_.y * (.4 + 2.2 * s.y) * t - .5 * t);
                    else
                    {
                        float left_ = 1 - saturate(life), up = 1 - left_ * left_ * left_;
                        p += float3(round_.x * (.12 + 1.5 * life * s.y), (3.6 + 4.6 * s.y) * big * up, round_.y * (.12 + 1.5 * life * s.y));
                        size *= lerp(.55, 1.9, sqrt(saturate(life))) * lerp(1.0, .72, full);
                    }
                    there = step(0.0, t) * smoothstep(0.0, .06, life) * (1 - smoothstep(.35, 1.0, life));
                }
                else if (kind < 2.5)
                {
                    float life;
                    t = -before - v.b.z;
                    life = t / (spark > .5 ? .95 : 1.75);
                    const float Fall = .17;
                    float down = saturate(t / Fall), on = max(t - Fall, 0.0);
                    p.y = lerp(p.y, 17.75, down * down);
                    if (spark > .5)
                    {
                        float2 fly = round_ * (2.0 + 4.0 * s.y);
                        p.xz += round_ * .3 + fly * on;
                        p.y = max(p.y + (1.5 + 3.8 * frac(s.y * 7.3)) * on - 4.9 * on * on, 17.65);
                    }
                    else
                    {
                        float reach = lerp(.7, 2.7, .35 + .65 * s.y) * (1 - exp(-on * 3.4));
                        p.xz += round_ * (.18 * down + reach);
                        p.y += .25 + (.35 + .8 * s.y) * on * on * .8;
                        size *= lerp(.55, 1.45, saturate(on * 1.3));
                    }
                    there = step(0.0, t) * smoothstep(0.0, .04, life) * (1 - smoothstep(.40, 1.0, life));
                    there *= full > .5 ? 1.0 : (frac(s.x * 5.7 + s.y) < .22 ? .55 : 0.0);                     // spent, it coughs
                }
                else
                {
                    t = 1.25 - before - v.b.z;
                    p.xz += round_ * (.10 + .30 * s.y);
                    p.y = max(p.y - .5 * t - 4.9 * t * t, 17.66);
                    there = step(0.0, t) * full * (1 - smoothstep(.80, 1.0, t));
                }
                if (there <= .003) { o.at = float4(2, 2, 2, 1); return o; }
                float4 eye = mul(UNITY_MATRIX_V, float4(TransformObjectToWorld(p), 1));
                float far_ = max(-eye.z, .05);
                if (spark > .5)
                {
                    float least = far_ * 3.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), wide = max(size, least);
                    there *= size * size / (wide * wide) * .5 + .5 * size / wide;
                    size = wide * 2.8;
                    there *= smoothstep(.6, 2.0, far_);
                }
                else there *= smoothstep(1.2, 4.0, far_);
                if (spark > .5 && kind < .5)
                {
                    // a flake on its way in is a streak along it, longer the faster it goes
                    float3 was = mul(UNITY_MATRIX_V, float4(TransformObjectToWorld(Drawn(max(t - .055, 0), v.from, s, spark)), 1)).xyz;
                    float2 run = (eye.xyz - was).xy - eye.xy * ((eye.z - was.z) / min(eye.z, -.05));
                    float long_ = min(length(run), 1.5);
                    float2 way = long_ > 1e-3 ? run / length(run) : float2(1, 0);
                    o.uv.xy = v.a.xy;
                    eye.xy += way * (v.a.x * (size + long_ * .5)) + float2(-way.y, way.x) * (v.a.y * size);
                    o.at = mul(UNITY_MATRIX_P, eye);
                    o.life = float4(there * .8, 1, far_, 0);
                    o.colour = v.colour.rgb;
                    return o;
                }
                float a = w * turn + (turn - .5) * 1.6 * t, c = cos(a), n = sin(a);
                o.uv.xy = v.a.xy;
                o.uv.zw = float2(c * v.a.x - n * v.a.y, n * v.a.x + c * v.a.y) * .19 + v.a.zw * float2(7.3, 3.1) + float2(0, -.10 * t);
                eye.xy += v.a.xy * size;
                o.at = mul(UNITY_MATRIX_P, eye);
                // (what is blown out is thicker than what drifts in)
                o.life = float4(there * (spark < .5 && kind > .5 ? 1.45 : 1.0), spark, far_, ComputeFogFactor(o.at.z));
                o.colour = v.colour.rgb;
                o.sun = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.uv.xy;
                half r = dot(q, q);
                if (i.life.y > 1.5)
                {
                    // smoke wound round the neck: it rises with the charge, thins out behind it
                    half on = 0;
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float d = i.uv.z - _AlchemyCharges[k].x;
                        on = max(on, smoothstep(-.45, .20, d) * (1 - smoothstep(.35, 1.75, d)));
                    }
                    float2 at = float2(q.x * .085 + i.uv.w, q.y * .045 - _AlchemyClock * 13.0 / 240.0);
                    half2 cloud = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, at).ra;
                    half fine = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, at * float2(2.0, 2.0) + .4).b;
                    half m = cloud.x * .55 + cloud.y * .2 + fine * .35, edge = 1 - q.x * q.x;
                    half much = saturate((edge * .75 + m * 1.25 - 1.12 + .22 * on) * 1.5) * on * edge * _Thick * smoothstep(1.2, 4.0, i.life.z);
                    half3 lit_ = (i.colour * (.42 + .38 * i.sun.x + .45 * m) + .10 * m) * (.85 + .15 * _MainLightColor.rgb) + i.colour * (.22 * on * _AlchemyQuarters);
                    return half4(MixFog(lit_, i.life.w) * much, much);
                }
                clip(1 - r);
                half there = i.life.x;
                if (i.life.y > .5)
                {
                    half soft = 1 - r;
                    return half4(i.colour * (there * _Glow * _AlchemyQuarters * (exp(-r * 14.0) + .13 * soft * soft * soft)), 0);
                }
                half4 a = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.zw);
                half4 b = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.uv.zw * 1.9 + .37);
                half n = a.a * .6 + b.a * .4;
                half body = saturate(((1 - r) * 1.5 + n * 1.1 - 1.08 - max(1 - there, 0) * .35) * 1.15);
                body *= body * (3 - 2 * body);
                half cover = body * min(there * _Thick, .95);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams);
                cover *= saturate((scene - i.life.z) / .5);
                half3 ball = normalize(half3(q * .9 + (half2(a.r, a.g) - .5) * .9, sqrt(1 - r) * .8 + .15));
                half sunny = saturate(dot(ball, i.sun) * .6 + .42);
                half light = saturate(.22 + sunny * sunny * (.2 + 1.1 * n));
                half3 c = lerp(i.colour * i.colour * half3(.40, .40, .48), i.colour * .85 + .14, light) * (.8 + .2 * _MainLightColor.rgb) * (.75 + .5 * n);
                c += i.colour * (.16 * there * _AlchemyQuarters);                          // some of the melt's light is still in it
                return half4(MixFog(c, i.life.w) * cover, cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
