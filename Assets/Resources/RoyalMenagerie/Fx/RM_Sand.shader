// R1121 12-27 - the sand of the crabs' beach (RoyalMenagerieSand.cs): a fine grid over the beach's model, lifted by its resting
// height and what the feet have pressed into it (RM_SandCommon.hlsl). The zoo's own sand (RM_Sand.mat's maps, laid as the
// model has them, so that the two meet unseen at the edges), of grains up close, the walls of the prints leant in the pixels,
// the damper sand at their bottom a little darker. (After the ice pond's IP_SnowCover.shader.)
Shader "ChessFight/Royal Menagerie Sand"
{
    Properties
    {
        _BaseMap ("Sand", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _Grain ("Grains", 2D) = "gray" {}
        _GrainPerM ("Tiles of grains a metre", Float) = 0.625
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Damp ("Under the top", Color) = (0.76, 0.70, 0.64, 1)
        _Gloss ("Smoothness (times the map's alpha)", Range(0, 1)) = 1
        [HideInInspector] [NoScaleOffset] _Bed ("Bed", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _Tracks ("Tracks", 2D) = "black" {}
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "RM_SandCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BumpMap_ST, _Turn;      // _Turn: the beach's frame -> the zoo's (cos, sin, x, z)
        half4 _BaseColor, _Damp;
        float _GrainPerM, _Gloss;
    CBUFFER_END
    float2 ZooXZ(float2 p) { return float2(p.x * _Turn.x + p.y * _Turn.y, -p.x * _Turn.y + p.y * _Turn.x) + _Turn.zw; }
    float Lies(float2 xz) { float2 bed = Bed(xz); return bed.x + Dent(bed, Trod(xz)); }
    float3 Up(float2 xz)
    {
        const float e = 0.06;
        float here = Bed(xz).x;
        return normalize(float3(here - Bed(xz + float2(e, 0)).x, e, here - Bed(xz + float2(0, e)).x));
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES          // the cage's shadow (RoyalMenagerieLighting)
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float2 xz : TEXCOORD1; float3 n : TEXCOORD2; float2 pressFog : TEXCOORD3; };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                float2 bed = Bed(v.xz);
                o.xz = v.xz;
                o.ws = TransformObjectToWorld(float3(v.x, bed.x + Dent(bed, Trod(v.xz)), v.z));
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = Up(v.xz);
                o.pressFog = float2(bed.y, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 zoo = ZooXZ(i.xz);
                half4 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, zoo * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 base = map.rgb * _BaseColor.rgb;
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, zoo * _BumpMap_ST.xy + _BumpMap_ST.zw));
                float seen = distance(_WorldSpaceCameraPos, i.ws), px = seen * 2.0 / abs(UNITY_MATRIX_P._m11) / _ScreenParams.y;
                // what the feet did: its slope, and how deep
                const float e = 0.018;
                float bed = max(i.pressFog.x, 0), here = clamp(Trod(i.xz), -bed, bed);
                float2 dent = float2(clamp(Trod(i.xz - float2(e, 0)), -bed, bed) - clamp(Trod(i.xz + float2(e, 0)), -bed, bed),
                                     clamp(Trod(i.xz - float2(0, e)), -bed, bed) - clamp(Trod(i.xz + float2(0, e)), -bed, bed)) / (2 * e);
                dent *= saturate(2 - px * 45);
                float turned = saturate(abs(here) * 90);                 // stirred sand: the wind's fine pattern is gone, its grains lie rough
                // of grains, turned off the grid's axes; their mips fade them out far off
                float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8);
                float3 fine = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, mul(turn, i.xz) * _GrainPerM).rgb;
                float2 lean = mul(fine.xy * 2 - 1.004, turn) * lerp(0.30, 0.55, turned);
                float2 wind = mul(float2x2(_Turn.x, -_Turn.y, _Turn.y, _Turn.x), nt.xy) * (1 - 0.75 * turned);
                float3 n = normalize(normalize(i.n) + float3(wind.x + lean.x + dent.x * 0.9, 0, wind.y + lean.y + dent.y * 0.9));
                base *= 0.92 + 0.13 * fine.z;
                float deep = saturate(-here / 0.024);
                base *= lerp(half3(1, 1, 1), _Damp.rgb, deep * 0.85);
                base *= 1 + 0.07 * saturate(here / 0.012);              // dry sand on the ridge
                float3 nw = TransformObjectToWorldNormal(n);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.positionCS;
                d.normalWS = nw;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.pressFog.y;
                d.bakedGI = SampleSH(nw);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = base;
                s.smoothness = map.a * _Gloss;
                s.occlusion = 1 - 0.35 * deep;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.pressFog.y);
                return half4(c.rgb, 1);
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
            float4 vert (float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(float3(v.x, Lies(v.xz), v.z)); }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V2 { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V2 vert (float4 v : POSITION)
            {
                V2 o; o.cs = TransformObjectToHClip(float3(v.x, Lies(v.xz), v.z)); o.n = TransformObjectToWorldNormal(Up(v.xz)); return o;
            }
            half4 frag (V2 i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
