// Royal alchemy lab (R1122): molten silver, gold and emerald that the still draws off the floor (2026-12-29, the user: "연금술실 처럼 멋있게
// 빨려 들어가면 좋겠어"). Pipes along the ways of RoyalAlchemyLabDressing.Draught.cs: a vertex lies on its way's middle and is pushed out as
// far as there is liquid there at this moment - a swollen head, a rope full of lumps behind it, drops at its end - for each of the still's
// charges (_AlchemyCharges, AlchemyZone.hlsl). uv0 = metres along, when a charge passes (s before it is out), thickness (m), a chance;
// uv1 = the way, its speed there (m/s; negative where the way begins); normal = out of the middle; colour = the quarter's (linear).
Shader "ChessFight/AlchemyLiquid"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Glow ("Light of its own", Float) = .55
        _Thick ("Thickness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+8" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Liquid"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Glow, _Thick;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings
            {
                float4 at : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 eye : TEXCOORD1;
                half4 colour : TEXCOORD2;              // its own; how hot
                float4 run : TEXCOORD3;                // metres along, s since the head, fog, eye depth
            };

            // How much of the thickness there is, d seconds behind the head; the head is a round drop, w seconds from its tip to its middle.
            float Much(float d, float s, float w)
            {
                float body = smoothstep(.8 * w, 3.0 * w, d) * (1 - smoothstep(.45, 1.75, d));
                float lumps = .5 + .5 * sin(d * 34.0 + s * 41.0) * sin(d * 13.0 + s * 17.0);
                float q = d / w - 1;
                // towards its end the rope breaks into drops
                float torn = smoothstep(.7, 1.6, d);
                return max(body * lerp(.30 + .80 * lumps, 1.6 * smoothstep(.45, .8, lumps), torn), .95 * sqrt(max(1 - q * q, 0)));
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float much = 0, next = 0, since = 9, speed = max(abs(v.b.w), .5), w = clamp(1.5 * v.a.z * _Thick / speed, .012, .06), ahead = .06 / speed;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float d = v.a.y - _AlchemyCharges[k].x, m = Much(d, v.a.w + k * .31, w);
                    if (m > much) { much = m; since = d; next = Much(d - ahead, v.a.w + k * .31, w); }
                }
                // (nothing there: the pipe has no thickness, and no triangle is left of it)
                much *= step(0.0, v.b.w) * smoothstep(.03, .10, much);
                float thick = v.a.z * _Thick, slope = (next - much) * thick / .06;
                float3 centre = v.at.xyz;
                float t = _AlchemyClock * 6.2832 / 240.0;
                centre += normalize(cross(v.b.xyz, float3(.2, 1, .1))) * (.10 * sin(v.a.x * .9 - t * 150.0 + v.a.w * 9.0));
                float3 world = TransformObjectToWorld(centre + v.normal * much * thick);
                o.normal = TransformObjectToWorldNormal(normalize(v.normal - v.b.xyz * clamp(slope, -2, 2)));
                o.at = TransformWorldToHClip(world);
                o.eye = _WorldSpaceCameraPos - world;
                o.colour = half4(v.colour.rgb, max(exp(-max(since, 0.0) * 3.2), .9 * (1 - smoothstep(.07, .15, v.a.z))));      // (a thread is all light: mirrored, it was a black wire)
                o.run = float4(v.a.x, since, ComputeFogFactor(o.at.z), -mul(UNITY_MATRIX_V, float4(world, 1)).z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(i.run.w - .8);
                half3 v = normalize(i.eye), n = normalize(i.normal);
                n = dot(n, v) < 0 ? -n : n;
                half ripple = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.run.x * .21 + i.run.y * 1.9, n.y * .35 + n.x * .2)).b - .5;
                n = normalize(n + ripple * half3(.55, .25, .55));
                half3 r = reflect(-v, n);
                half facing = saturate(dot(n, v));
                // a hall to mirror: a dark floor lit by the quarter's melt, stone, the open sky over it
                half3 low = i.colour.rgb * i.colour.rgb * .42, wall = i.colour.rgb * .035, sky = half3(.75, .88, 1.0);
                half3 seen = lerp(lerp(low, wall, smoothstep(-.70, -.15, r.y)), sky, smoothstep(.28, .50, r.y) * (1 - .75 * smoothstep(.62, .80, r.y)));
                half3 metal = lerp(i.colour.rgb * (.35 + .65 * i.colour.rgb), 1, pow(1 - facing, 4) * .6);
                half sun = pow(saturate(dot(r, _MainLightPosition.xyz)), 40), shine = smoothstep(.40, .50, r.y) * (1 - smoothstep(.56, .66, r.y));
                half3 c = seen * metal * 1.35 + (_MainLightColor.rgb * sun * .9 + shine * .55) * lerp(metal, 1, .55);
                half pale = min(i.colour.r, min(i.colour.g, i.colour.b));                   // silver shows by what it mirrors, not by its own light
                // still hot inside, hottest at the head
                half3 hot = lerp(i.colour.rgb, 1, .30 * i.colour.a * facing * facing);
                c += hot * ((.05 + .24 * facing * facing + .75 * i.colour.a * facing * facing) * _Glow * _AlchemyQuarters * (1 - .80 * pale));
                return half4(MixFog(c, i.run.z), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
