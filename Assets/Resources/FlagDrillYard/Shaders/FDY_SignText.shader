// R1080 12-13 (Z1): the flag drill yard's words (TextMesh signs). The font's own material (GUI/Text Shader) draws both
// faces and does not test depth in the world, so a sign read mirrored from behind and showed through stone. This one
// draws the front face only (the side the sign is read from) and is hidden by whatever stands in front of it.
// Loaded by WorldText (Resources: FlagDrillYard/Shaders/FDY_SignText); vertex colour = TextMesh.color.
// R1192: _Reach - still drawn through what stands less than this before the words (m): their depth is taken that much nearer.
Shader "ChessFight/FDY Sign Text"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Text Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Reach ("Drawn through this much (m)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Cull;
                float _Reach;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                if (_Reach > 0)
                {
                    float3 toward = GetWorldSpaceViewDir(world);
                    float away = max(length(toward), 1e-3);
                    float4 nearer = TransformWorldToHClip(world + toward / away * min(_Reach, away * .5));
                    o.positionCS.z = nearer.z / nearer.w * o.positionCS.w;
                }
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = i.color;
                c.a *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                return c;
            }
            ENDHLSL
        }
    }
}
