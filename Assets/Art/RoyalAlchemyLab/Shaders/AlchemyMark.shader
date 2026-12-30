// Royal alchemy lab (R1122): what light draws on a surface (2026-12-29): 0 where a throw comes down, the philosophers' stone's sign - a circle, a
// square and a triangle one in the other - in lines of molten gold that run; 1 the cooling worm's coil, red-hot where the slug is and
// cooling behind it. uv0 = place (-1 .. 1; or across, metres up), which, a chance. _AlchemySlug.x = the slug's height, y = there.
Shader "ChessFight/AlchemyMark"
{
    Properties { _Glow ("Light", Float) = 1.6 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mark"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _AlchemySlug;
            float _AlchemyClock;
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float4 a : TEXCOORD0; };
            struct Varyings { float4 at : SV_POSITION; float4 own : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.at = TransformObjectToHClip(v.at.xyz);
                o.own = v.a;
                return o;
            }
            float Triangle(float2 p, float r)                                                              // to the sides of one whose corners are r out, tip along +y
            {
                float d = max(max(dot(p, float2(.8660254, .5)), dot(p, float2(-.8660254, .5))), -p.y);
                return abs(d - r * .5);
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (i.own.z > .5)
                {
                    float d = _AlchemySlug.x - i.own.y;
                    half heat = (d > 0 ? exp(-d * 1.35) : exp(d * 6.0));
                    float q = (frac((i.own.y - .525) / .419 + .5) - .5) * .419 / .185;                       // al_tower.py's nine turns
                    half pipe = saturate(1 - q * q);
                    half3 c = lerp(half3(1.0, .10, .01), half3(1.0, .52, .12), heat) * (heat * (.12 + pipe * 1.5) * smoothstep(1.0, .86, abs(i.own.x)));
                    return half4(c * _Glow, 0);
                }
                float2 p = i.own.xy;
                float r = length(p), w = max(fwidth(r), 1e-4);
                if (r > 1) discard;
                float square_ = max(abs(p.x), abs(p.y + .09)), d;
                d = min(abs(r - .93), abs(r - .80));
                d = min(d, Triangle(p, .80));
                d = min(d, abs(square_ - .305));
                d = min(d, abs(length(p + float2(0, .09)) - .20));
                half line_ = smoothstep(.020 + w, .020 - w * .5, d), soft = exp(-d * 26.0) * .28;
                float turn = atan2(p.y, p.x), beat = _AlchemyClock * 6.2832 / 240.0;
                half run = .5 + .5 * sin(turn * 2.0 + r * 9.0 - beat * 160.0);
                half3 gold = half3(1.0, .56, .10);
                half much = line_ * (.55 + 1.1 * run * run) + soft;
                half edge = smoothstep(1.0, .96, r);
                return half4((gold * much + line_ * run * run * run * .5) * _Glow * edge, saturate(line_ * .8 + soft * .4) * edge);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
