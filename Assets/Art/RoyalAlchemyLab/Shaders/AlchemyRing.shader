// Royal alchemy lab (R1122): the ring of steam out of the helmet's vents that one dives under (2026-12-29): a flat roll of it just where it hits,
// 1.0 .. 1.5 m over the deck, its lower side clean, a torn veil behind it, its shadow on the deck; and the soot that jumps before it comes.
// Position = the still's axis at the deck; uv0 = the bearing (radians), across (what it is says how), 0 roll 1 veil 2 shadow 3 soot, how near
// an end of its arc (0 at the end). _AlchemyRing = radius (0: none), s since it came, how far on the warning is (0 .. 1), half its band.
Shader "ChessFight/AlchemyRing"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much it covers", Range(0, 1)) = .95
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+13" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Ring"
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
            float4 _AlchemyRing;
            float _AlchemyClock;
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float4 a : TEXCOORD0; };
            struct Varyings { float4 at : SV_POSITION; float4 own : TEXCOORD0; float3 normal : TEXCOORD1; float4 eye : TEXCOORD2; float2 place : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float kind = v.a.z, r = _AlchemyRing.x, y = 0;
                float3 out_ = float3(cos(v.a.x), 0, sin(v.a.x)), n = float3(0, 1, 0);
                float there = kind > 2.5 ? _AlchemyRing.z : _AlchemyRing.x;
                if (there <= .001) { o.at = float4(2, 2, 2, 1); return o; }
                if (kind < .5)
                {
                    float c = cos(v.a.y), s = sin(v.a.y), thin = smoothstep(0.0, .5, v.a.w), up = max(s, -.72) / .86;
                    float torn = .5 + .5 * sin(v.a.x * 23.0 + _AlchemyRing.y * 21.0) * sin(v.a.x * 37.0 - _AlchemyRing.y * 13.0);
                    // its front in lobes, inside where it hits
                    float lobe = sin(v.a.x * 19.0 + sin(v.a.x * 7.0) * 2.0) * .5 + sin(v.a.x * 41.0 - _AlchemyRing.y * 5.0) * .5;
                    r += c * _AlchemyRing.w * lerp(.5, 1.0, thin) - saturate(-c) * .35 * torn + saturate(c) * (.10 * lobe - .08);
                    y = 1.25 + up * .25 * lerp(.4, 1.0, thin) + saturate(s) * .10 * torn;
                    n = normalize(out_ * c * .6 + float3(0, s, 0));
                }
                else if (kind < 1.5) { r = max(r - .25 - 1.75 * v.a.y, 4.02); y = 1.25 + .10 * sin(v.a.x * 11.0 + v.a.y * 4.0 + _AlchemyRing.y * 9.0); }
                else if (kind < 2.5) { r += v.a.y * .70; y = .045; }
                else { r = 4.3 + .8 * (.5 + .5 * v.a.y) * lerp(.35, 1.0, _AlchemyRing.z); y = .045; }
                float3 world = TransformObjectToWorld(v.at.xyz + out_ * r + float3(0, y, 0));
                o.at = TransformWorldToHClip(world);
                o.own = v.a;
                o.normal = TransformObjectToWorldNormal(n);
                o.eye = float4(_WorldSpaceCameraPos - world, ComputeFogFactor(o.at.z));
                o.place = float2(v.a.x * 6.0, r);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float kind = i.own.z;
                half ends = smoothstep(0.0, .35, i.own.w);
                if (kind > 2.5)
                {
                    // soot shaken loose: grains that jump, thicker as it comes
                    float jump = floor(_AlchemyClock * 24.0);
                    half n = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.place * .9 + frac(jump * float2(.37, .61)) * .05).b, big = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, i.place * .21).r;
                    half cover = smoothstep(.66 - .24 * _AlchemyRing.z, .78 - .20 * _AlchemyRing.z, n * .7 + big * .3) * (1 - i.own.y * i.own.y) * ends * .85 * _AlchemyRing.z;
                    return half4(MixFog(half3(.42, .33, .22), i.eye.w) * cover, cover);
                }
                if (kind > 1.5)
                {
                    half s = 1 - i.own.y * i.own.y;
                    return half4(0, 0, 0, .55 * s * s * ends);
                }
                half3 v = normalize(i.eye.xyz), n = normalize(i.normal);
                half near_ = smoothstep(.7, 2.2, length(i.eye.xyz));
                if (kind > .5)
                {
                    half t = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.place.x * .55, i.place.y * .05)).r * .55 + SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.place.x * 1.3, i.place.y * .10 + .3)).b * .5;
                    half cover = smoothstep(.42 + .30 * i.own.y, .66 + .34 * i.own.y, t) * (1 - i.own.y) * ends * .55 * near_;
                    return half4(MixFog(half3(.80, .82, .84) * (.55 + .4 * t), i.eye.w) * cover, cover);
                }
                n = dot(n, v) < 0 ? -n : n;
                float roll = i.own.y / 6.2832 - _AlchemyRing.y * 1.7;
                // drawn out the way it goes: streaks from the back of the roll over it to its front
                half a = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.place.x * .34, roll * .30)).r, b = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.place.x * .62 + .2, roll * .45)).b;
                half d = a * .55 + b * .5, facing = saturate(dot(n, v)), under = saturate(-i.normal.y * 1.4), front = saturate(.5 + .62 * cos(i.own.y));
                half cover = smoothstep(.05, .55, facing + (d - .5) * .9) * lerp(smoothstep(.34, .80, d) * .60, 1.0, front) * ends * _Thick * near_;
                half sunny = saturate(dot(n, _MainLightPosition.xyz) * .5 + .5);
                half3 c = half3(.95, .97, 1.0) * (.46 + .60 * sunny * (.80 + .30 * smoothstep(.36, .70, d))) * (.75 + .25 * _MainLightColor.rgb);
                c *= lerp(1, .42, under);                                                                    // dark below: that is where one goes
                half lip = smoothstep(.72, .97, cos(i.own.y) + (d - .5) * .25);                              // its front: a blade of the still's hot gold
                c = lerp(c * .92, half3(1.0, .62, .17) * (1.25 + .9 * smoothstep(.93, 1.0, cos(i.own.y))), lip * .85);
                return half4(MixFog(c, i.eye.w) * cover, cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
