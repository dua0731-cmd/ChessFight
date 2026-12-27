// R1121 12-27 - loose grains lying on the crabs' beach (RoyalMenagerieSand.cs): a quad each, its place, size and colour from its
// own number alone. They lie in a square that goes with the camera, each always at the same spots of the beach, so that there
// are enough of them where one looks. As deep as the sand is now: down in a print, up on its ridge.
Shader "ChessFight/Royal Menagerie Sand Grains"
{
    Properties
    {
        _SandColor ("Sand", Color) = (0.86, 0.66, 0.40, 1)
        [HideInInspector] [NoScaleOffset] _Bed ("Bed", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _Tracks ("Tracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            float4 _Eye;                  // the square's middle (x, z), half its side (m)
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(-10, -10, -10, 1);
                uint id = vid >> 2, corner = vid & 3, s = id * 7919u + 29u;
                float a = SandRnd(s), b = SandRnd(s), c = SandRnd(s), d = SandRnd(s), side = 2 * _Eye.z;
                float2 xz = float2(a, b) * side;
                xz += side * round((_Eye.xy - xz) / side);
                float off = length(xz - _Eye.xy) / _Eye.z;
                if (off > 1 || any(abs(xz) > SAND_HALF)) return o;
                float2 bed = Bed(xz);
                if (bed.y < 0.004) return o;
                float trod = Dent(bed, Trod(xz));
                if (trod < -0.012 && c > 0.5) return o;                 // a foot has pressed most of them in
                float size = lerp(0.0032, 0.0074, d * d * d) * (1 + 22 * max(trod, 0));
                return Grain(float3(xz.x, bed.x + trod + size * 0.35, xz.y), size, corner, c, 0.92 * saturate((1 - off) * 4));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
