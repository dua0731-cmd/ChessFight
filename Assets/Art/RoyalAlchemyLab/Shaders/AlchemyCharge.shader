// Royal alchemy lab (R1122): what a charge lights on its way (2026-12-29, the user: "바닥에 있는 연기나 잔여물이 가운데 증류관을 타고 올라가서 투구 뚜껑이랑
// 이 출구 쪽에 발사되는 연출 ... 가운데 통에 연금술 에너지가 올라가는 장면 과하지 않게"): the seams between the neck's staves, the helmet's and the beak
// pipe's metal glowing from inside as it passes, and the blast under the pipe's mouth. One mesh (RoyalAlchemyLabDressing.Charge.cs):
// uv0 = across (-1 .. 1) or out (0 .. 1), metres along, how many seconds before a charge is out it passes here, kind (0 seam, 1 pipe, 2 helmet,
// 3 jet, 4 floor, 5 the valve's jet, 6 a crack of the belly, 7 the signs round its foot, 8 the ring of them that turns, 9 the floor under a
// stream of AlchemyLiquid); colour = its own light (linear). _AlchemyCharges: seconds till each is out (negative: since), 1 full or 0 spent, chance.
Shader "ChessFight/AlchemyCharge"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Glow ("Glow", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Charge"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; };
            struct Varyings { float4 at : SV_POSITION; float4 a : TEXCOORD0; half3 colour : TEXCOORD1; float3 normal : TEXCOORD2; float3 eye : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.at.xyz;
                if (v.a.w > 6.5 && v.a.w < 8.5)
                {
                    // the signs are drawn in with what they called
                    float left = 99;
                    [unroll] for (int k = 0; k < 3; k++) if (_AlchemyCharges[k].x > 5.95) left = min(left, _AlchemyCharges[k].x);
                    float in_ = smoothstep(7.9, 6.4, left), a = (v.a.w > 7.5 ? _AlchemyClock * (6.2832 * 8.0 / 240.0) : 0) + .30 * in_ * in_;
                    float2 q = (p.xz - float2(0, 6)) * (1 - .16 * in_ * in_);
                    p.xz = float2(0, 6) + float2(cos(a) * q.x - sin(a) * q.y, sin(a) * q.x + cos(a) * q.y);
                }
                float3 world = TransformObjectToWorld(p);
                o.at = TransformWorldToHClip(world);
                o.a = v.a;
                o.colour = v.colour.rgb;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.eye = GetWorldSpaceViewDir(world);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float kind = i.a.w, x = i.a.x, along = i.a.y;
                half facing = abs(dot(normalize(i.normal), normalize(i.eye)));
                half sum = 0, shape;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float4 c = _AlchemyCharges[k];
                    float d = i.a.z - c.x, s = -c.x;
                    if (kind > 5.5)
                    {
                        float after = max(d, 0.0);
                        if (kind < 6.5) sum += smoothstep(-.05, .04, d) * (.95 * exp(-after * 3.0) + .42 * exp(-after * .95));
                        else if (kind < 8.5) sum += smoothstep(0.0, .14, d) * smoothstep(6.4, 7.6, c.x) * (.42 + 1.1 * exp(-after * 4.5));
                        else sum += smoothstep(-.12, .12, d) * exp(-after * 1.9);
                    }
                    else if (kind < 2.5)
                    {
                        // a bright head and a tail that cools behind it; a spent one goes no further than the helmet
                        half on = smoothstep(-.16, .05, d) * (.72 * exp(-max(d, 0.0) * 3.4) + .28 * exp(-max(d, 0.0) * 1.3));
                        on *= lerp(exp(-max(3.45 - i.a.z, 0.0) * 2.2) * .8, 1.0, c.y);
                        sum += on;
                    }
                    else if (kind > 4.5)
                    {
                        float up = 3.45 - c.x;
                        sum += lerp(1.0, .62, c.y) * smoothstep(0.0, .06, up) * (1 - smoothstep(.30, .75, up)) * step(along, up * 22.0);
                    }
                    else if (kind < 3.5) sum += c.y * smoothstep(0.0, .05, s) * (1 - smoothstep(.45, .85, s)) * step(along, s * 40.0);
                    else
                    {
                        float front = 1 - exp(-max(s, 0.0) * 5.5), ring = (x - front) / .15;
                        sum += lerp(.12, 1.0, c.y) * step(0.0, s) * exp(-s * 3.4) * (1.1 * exp(-ring * ring) + .55 * exp(-x * x * 9.0)) * (1 - smoothstep(.8, 1.0, x));
                    }
                }
                half n = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(x * .22 + along * .013, along * .09 - _AlchemyClock * (kind > 2.5 ? 1.5 : .35))).b;
                if (kind > 5.5)
                {
                    half soft = (1 - x * x) * (1 - x * x);
                    if (kind < 6.5) shape = (1.9 * exp(-x * x * 95.0) + .26 * soft) * (.5 + 1.0 * n);
                    else if (kind < 8.5) shape = (2.3 * exp(-x * x * 22.0) + .30 * soft) * (.6 + .8 * n);
                    else shape = .42 * soft * (.45 + 1.1 * n);
                }
                else if (kind < .5)
                {
                    half core = exp(-x * x * 42.0), halo = (1 - x * x) * (1 - x * x);
                    shape = (core * 2.0 + halo * .24) * (.55 + .9 * n);
                    sum += .045 * core;                                                  // it is never quite out
                }
                else if (kind < 2.5) shape = (.08 + .92 * facing * facing) * (.45 + .8 * n) * (kind < 1.5 ? .95 : .26);
                else if (kind < 3.5) shape = facing * facing * (.10 + 1.9 * n * n) * (1 - smoothstep(2.6, 4.1, along) * .75);
                else if (kind > 4.5) shape = facing * facing * (.10 + 1.9 * n * n) * (1 - smoothstep(.4, 2.9, along));
                else shape = .55 + .7 * n;
                half3 hot = lerp(i.colour, i.colour * .55 + .45, saturate(sum * shape - .45));       // whiter where it is brightest
                return half4(hot * (sum * shape * _Glow * _AlchemyQuarters), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
