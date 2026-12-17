// The portrait gallery's warning rim (pg-shell 2026-12-13, PortraitGalleryWarnLook): drawn over a warned model with its own
// mesh, pushed out a hair along the normals, bright where the surface turns away from the eye (a fresnel edge) and nothing
// face-on, added on top (HDR: the bloom takes it). The model's own material is untouched under it, grain and all.
Shader "ChessFight/PG Warn Rim"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (2.4, .8, .22, 1)
        _Width ("Push out (m)", Float) = .006
        _Power ("Edge sharpness", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "WarnRim"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _Power;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                float3 p = TransformObjectToWorld(input.positionOS.xyz) + n * _Width;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = n;
                o.viewWS = GetWorldSpaceViewDir(p);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                float edge = pow(1.0 - facing, _Power);
                return half4(_Color.rgb * edge, 0);
            }
            ENDHLSL
        }
    }
}
