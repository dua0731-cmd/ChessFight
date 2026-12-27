// R1121 12-27 - the bridge's planks wetted from below by a crocodile about to bite there (RoyalMenagerieFx.Devices.cs), the
// warning in place of the grey box's red ring: water pressed up between the planks darkens a round of them whose edge is how
// far the jaws take somebody (_Edge of the quad's half: T.CrocGripR), a little splashed round it, and it shines as wet wood
// does. After the bite it dries: from the thin places in (_Dry).
Shader "ChessFight/VFX/Menagerie Wet Patch"
{
    Properties
    {
        _Wet ("How wet", Range(0, 1)) = 1
        _Dry ("How far dried", Range(0, 1)) = 0
        _Edge ("The bite's edge (of the quad's half)", Float) = 0.62
        _Dark ("Wet wood (what is left of its colour)", Range(0, 1)) = 0.30
        _Seed ("Which one", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Wet"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Wet, _Dry, _Edge, _Dark, _Seed;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(v.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.p = v.xz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 43.17); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 q = i.p + _Seed * 7.3 + 40;
                float r = length(i.p), n = Noise(q * 5) * 0.65 + Noise(q * 13) * 0.35;
                float pool = 1 - smoothstep(-0.05, 0.05, r - _Edge - (n - 0.5) * 0.16);
                // splashed round it: a few round spots
                float2 cell = floor(q * 7), at = frac(q * 7) - 0.5;
                float2 off = float2(Hash(cell + 3.1), Hash(cell + 9.7)) - 0.5;
                float spot = Hash(cell + 17.3), big = 0.10 + 0.22 * Hash(cell + 5.9);
                float spots = step(0.62, spot) * (1 - smoothstep(big - 0.08, big, length(at - off * 0.5))) * (1 - smoothstep(_Edge + 0.05, 0.98, r));
                float wet = max(pool, spots * 0.8) * _Wet;
                wet *= smoothstep(_Dry * 1.25 - 0.25, _Dry * 1.25, n * 0.75 + (1 - r) * 0.25 + 0.001);
                clip(wet - 0.004);
                // water lying on it: the sky and the sun in it, more at a low look
                float e = 0.02;
                float2 lean = float2(Noise((q + float2(e, 0)) * 9) - Noise((q - float2(e, 0)) * 9), Noise((q + float2(0, e)) * 9) - Noise((q - float2(0, e)) * 9)) * 0.55;
                float3 N = normalize(float3(-lean.x, 1, -lean.y)), V = GetWorldSpaceNormalizeViewDir(i.ws);
                float fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(N, V)), 5);
                float lies = saturate(wet * (1 - _Dry * 1.6)) * pool;
                half3 sky = GlossyEnvironmentReflection(reflect(-V, N), 0.18, 1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 H = normalize(sun.direction + V);
                half3 shine = sky * fresnel + sun.color * sun.shadowAttenuation * pow(saturate(dot(N, H)), 260) * 0.9;
                half a = wet * (1 - _Dark);
                return half4(MixFog(shine, i.fog) * lies, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
