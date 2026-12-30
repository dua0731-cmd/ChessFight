// Royal alchemy lab (R1122): the receiving flask's amber glass and the niches' clear glass, as al_flask.py's see_through draws
// them. The picture (colour, and how much of it covers) is read by the way the skin faces the eye: along the eye's own right and
// up at that point, not the camera's, or the reflections slide off the ball at the picture's edge. What is behind is seen through _Tint: the
// first pass multiplies it, the second lays the picture over. No light of the room's; one layer (the back faces are not drawn).
Shader "ChessFight/AlchemyGlass"
{
    Properties
    {
        _BaseMap ("Picture by facing", 2D) = "white" {}
        _Tint ("Seen through", Color) = (1, 1, 1, 1)
        _Glow ("Of its own light", Float) = .95
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Back
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Tint;
        float _Glow;
        CBUFFER_END
        struct Attributes { float4 at : POSITION; float3 normal : NORMAL; };
        struct Varyings { float4 at : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; float fog : TEXCOORD2; };
        Varyings vert(Attributes v)
        {
            Varyings o;
            o.world = TransformObjectToWorld(v.at.xyz);
            o.at = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.fog = ComputeFogFactor(o.at.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "SeenThrough"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend DstColor Zero
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return half4(_Tint.rgb, 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Picture"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world), n = normalize(i.normal);
                float3 side = normalize(cross(eye, float3(0, 1, 0))), over = cross(side, eye);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(dot(n, side), dot(n, over)) * .495 + .5);
                return half4(MixFog(c.rgb * _Glow, i.fog), c.a);
            }
            ENDHLSL
        }
    }
}
