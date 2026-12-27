// R1120 12-22 - an ice saw's teeth running together (RoyalIcePondDressing.SawSlot.cs): a see-through disc either side of the
// blade - the teeth's band smeared, faint streaks going round, a glint that stands still while the blade turns.
Shader "ChessFight/Royal Ice Pond Saw Blur"
{
    Properties { _Steel ("Steel", Color) = (0.72, 0.80, 0.86, 1) _Turn ("Turn (rad)", Float) = 0 _Speed ("Speed (0 - 1)", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Steel; float _Turn, _Speed;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert (A a)
            {
                Varyings o; o.ws = TransformObjectToWorld(a.p.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.q = a.uv; o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            float N(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(frac(sin(i * 12.99) * 43758.5), frac(sin((i + 1) * 12.99) * 43758.5), f); }
            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q);                       // 1 = the teeth's tips
                clip(1 - r);
                float ang = atan2(i.q.y, i.q.x);
                float round_ = (ang + _Turn) * 7 / 6.2831853;
                float streak = 0.5 * N(frac(round_ / 7) * 28 + 3) + 0.5 * N(r * 46);
                float teeth = smoothstep(0.84, 0.9, r) * smoothstep(1.0, 0.95, r);
                float plate = smoothstep(0.42, 0.5, r) * (1 - smoothstep(0.84, 0.9, r));
                float a = (teeth * (0.42 + 0.3 * streak) + plate * 0.22 * streak) * _Speed;
                float3 n = normalize(TransformObjectToWorldDir(float3(1, 0, 0))), V = normalize(_WorldSpaceCameraPos - i.ws);
                if (dot(n, V) < 0) n = -n;
                Light sun = GetMainLight();
                float cross_ = pow(abs(cos(ang * 1.0 - 0.9)), 24);          // light held in the brushed plate
                half3 c = _Steel.rgb * (SampleSH(n) + sun.color * (0.35 + 0.65 * saturate(dot(n, sun.direction)))) + sun.color * cross_ * 0.5 * (plate + teeth);
                return half4(MixFog(c, i.fog), saturate(a + cross_ * plate * 0.2 * _Speed));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
