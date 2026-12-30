// Royal alchemy lab (R1122): what shines by itself - the melt in the cauldron's cracks, the gold in the receiving flask. The
// colour is the mesh's own (linear, al_crack.py and al_flask.py), times _Glow, which RoyalAlchemyLabDressing.Still.cs breathes for the melt; the niches' silver and green drinks take _Hue.
Shader "ChessFight/AlchemyGlow"
{
    Properties
    {
        _Glow ("Glow", Float) = 1
        _Hue ("Another colour, and how much of it (a)", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Hue;
        float _Glow;
        CBUFFER_END
        struct Attributes { float4 at : POSITION; float3 normal : NORMAL; float4 colour : COLOR; };
        struct Varyings { float4 at : SV_POSITION; float3 normal : TEXCOORD0; half4 colour : TEXCOORD1; };
        Varyings vert(Attributes v)
        {
            Varyings o;
            o.at = TransformObjectToHClip(v.at.xyz);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.colour = half4(v.colour.rgb, ComputeFogFactor(o.at.z));
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Varyings i) : SV_Target
            {
                half3 c = lerp(i.colour.rgb, _Hue.rgb * dot(i.colour.rgb, half3(.55, .40, .05)), _Hue.a);
                return half4(MixFog(c * _Glow, i.colour.a), 1);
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
            half frag(Varyings i) : SV_Target { return i.at.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normal), 0); }
            ENDHLSL
        }
    }
}
