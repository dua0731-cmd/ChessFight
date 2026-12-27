// R1121 12-27 - the sand a foot throws up on the crabs' beach (RoyalMenagerieSand.Tracks.cs): KICKS throws of EACH grains, each
// grain's flight worked out from its number and the throw's age alone. They come down on the sand as it lies there and stay a
// moment before they are part of it.
Shader "ChessFight/Royal Menagerie Sand Kick"
{
    Properties
    {
        _SandColor ("Sand", Color) = (0.86, 0.66, 0.40, 1)
        [HideInInspector] [NoScaleOffset] _Bed ("Bed", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _Tracks ("Tracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "RM_SandGrain.hlsl"
            #define KICKS 128
            #define EACH 48
            #define LIES 0.55
            #define GOES 1.15
            float4 _KickAt[KICKS];        // where (beach's frame), when
            float4 _KickGo[KICKS];        // the way it is thrown (m/s), how hard (0 - 1)
            float _Clock;
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(-10, -10, -10, 1);
                uint id = vid >> 2, corner = vid & 3, k = id / EACH;
                float4 at = _KickAt[k], go = _KickGo[k];
                float age = _Clock - at.w;
                if (go.w <= 0 || age < 0 || age > 3) return o;
                uint s = id * 7919u + (uint)(frac(at.w * 7.31) * 65536) * 31u + 17u;
                float a = SandRnd(s) * 6.2831853, b = SandRnd(s), c = SandRnd(s), d = SandRnd(s), f = SandRnd(s), h = SandRnd(s);
                if (f > 0.40 + 0.60 * go.w) return o;                    // fewer for a light one
                age -= 0.045 * h;                                        // a crown, not a burst
                if (age < 0) return o;
                float2 round_ = float2(cos(a), sin(a));
                float hard = sqrt(go.w);
                float3 v = float3(round_.x, 0, round_.y) * (0.15 + 0.75 * sqrt(b)) * hard;
                v += go.xyz * (0.35 + 0.65 * c);
                v.y += (0.45 + 2.15 * c * c) * hard;
                float3 from = float3(at.x + round_.x * 0.05, at.y, at.z + round_.y * 0.05);
                // where and when it comes down: on the sand as it lies there
                float floor_ = 0.05, down = 0;
                for (int n = 0; n < 2; n++)
                {
                    down = (v.y + sqrt(max(v.y * v.y + 19.62 * max(from.y - floor_, 0), 1e-4))) / 9.81;
                    float2 there = from.xz + v.xz * down, bed = Bed(there);
                    floor_ = bed.y < 0.004 ? -0.4 : bed.x + Dent(bed, Trod(there));
                }
                float t = min(age, down);
                float3 p = from + v * t;
                p.y = age >= down ? floor_ : p.y - 4.905 * t * t;
                float alpha = 1 - smoothstep(LIES, GOES, age - down);
                if (alpha <= 0) return o;
                float size = lerp(0.0060, 0.0155, d * d);
                return Grain(float3(p.x, p.y + size * 0.4, p.z), size, corner, frac(c * 31.7 + f), 0.96 * alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
