// Royal alchemy lab (R1122): the molten metal in the floor's rivers and cracks, and its thin veils over the slabs (al_floor.py).
// The mesh's colour is the melt's (linear), its alpha how much it covers; uv: across -1 .. 1, metres along. Threads of light run
// along it, _Run metres on (RoyalAlchemyLabDressing.Still.cs, the device clock, 0 .. 64: the noise repeats every 64), cooler crust between.
Shader "ChessFight/AlchemyFlow"
{
    Properties
    {
        _Glow ("Glow", Float) = 1
        _Run ("Metres run", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-200" }
        Pass
        {
            Name "Flow"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Glow, _Run;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; float4 colour : COLOR; };
            struct Varyings { float4 at : SV_POSITION; float2 uv : TEXCOORD0; float4 colour : TEXCOORD1; float3 world : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.at.xyz);
                o.at = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.colour = v.colour;
                return o;
            }
            float Hash(float2 c)
            {
                c.x = fmod(fmod(c.x, 64.0) + 64.0, 64.0);          // repeats along the run
                float3 p = frac(float3(c.xyx) * float3(.1031, .1030, .0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + float2(1, 1)), f.x), f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float along = i.uv.y, across = i.uv.x;
                // whole steps a metre, so that 64 metres on the noise is back where it was
                float bend = Noise(float2(along - _Run, 3.0)) - .5;
                float a = across + bend * .7;
                float wide = Noise(float2(along - _Run, a * 2.2 + 11.0));
                float fine = Noise(float2(along * 2.0 - _Run * 3.0, a * 6.5 + 37.0));
                float thread = 1 - abs(2 * Noise(float2(along - _Run * 2.0, a * 4.3 + 71.0)) - 1);
                thread = thread * thread * thread;
                float hot = wide * .55 + fine * .25 + thread * .75;
                float edge = 1 - smoothstep(.45, 1.0, abs(across));
                half3 c = i.colour.rgb * (.10 + .95 * hot * hot * hot) * (.35 + .65 * edge) + thread * edge * .35 * (i.colour.rgb * .6 + .4 * dot(i.colour.rgb, half3(.3, .5, .2)));
                half cover = i.colour.a * smoothstep(0.0, .35, 1 - abs(across));
                cover *= lerp(1, saturate(hot * 1.5), step(i.colour.a, .6));      // a veil is only its threads
                float fog = ComputeFogFactor(TransformWorldToHClip(i.world).z);
                return half4(MixFog(c * _Glow, fog) * cover, cover * .9);
            }
            ENDHLSL
        }
    }
}
