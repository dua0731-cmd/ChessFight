// R1123 12-22 · the workshop's mirrors (the hanging ones, the polished floors of the prisms' rings): they show the hall and
// its lights (JewelEnv.hlsl), each light with the soft glow a hand-polished silver gives it.
Shader "ChessFight/Jewel Mirror"
{
    Properties { _Silver ("Silver", Color) = (0.90, 0.905, 0.91, 1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Silver;
        CBUFFER_END
        ENDHLSL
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "JewelEnv.hlsl"
            #include "../JewelSun.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert (float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.p = TransformObjectToWorld(positionOS.xyz);
                o.n = TransformObjectToWorldNormal(normalOS);
                o.positionCS = TransformWorldToHClip(o.p);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.p), n = normalize(i.n);
                // hand polish: the glass is never quite flat
                float3 w = i.p * 1.3;
                n = normalize(n + (float3(JW_Noise(w), JW_Noise(w + 31), JW_Noise(w + 67)) - 0.5) * 0.012);
                float3 R = reflect(-V, n);
                half3 c = JW_HallSeen(i.p, R, -1.5);
                c += JW_LightsAlong(i.p, R, 60, 0.004) + JW_LightsAlong(i.p, R, 60, 0.06) * 0.35;
                c *= _Silver.rgb;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.p));
                sun.shadowAttenuation *= JW_SunIn(i.p, 0).g;      // only where the glass lets it in
                c += sun.color * sun.shadowAttenuation * pow(saturate(dot(n, normalize(sun.direction + V))), 1500) * 30;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
    Fallback Off
}
