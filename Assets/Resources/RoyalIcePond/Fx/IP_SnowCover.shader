// R1120 12-22 - the snow lying on the pavilion's roof (RoyalIcePondSnow.cs): a fine ring grid lifted off the roof's height map
// by SnowDepth (IP_SnowCommon.hlsl). Where the plough has just been it lies under the shingles and they show; it comes back
// a flake at a time. The pond's own snow (IP_Snow) up close, blue in its hollows, a glint here and there.
Shader "ChessFight/Royal Ice Pond Snow Cover"
{
    Properties
    {
        _BaseMap ("Snow", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Hollow ("Light through it", Color) = (0.10, 0.17, 0.30, 1)
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "IP_SnowCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BumpMap_ST;
        half4 _BaseColor, _Hollow;
    CBUFFER_END
    float Top(float2 xz) { return RoofAt(xz).x + SnowDepth(xz); }
    // v.y: 0 on the snow, -1 the skirt under its edge
    float3 Lift(float3 v)
    {
        float y = Top(v.xz);
        return float3(v.x, v.y < -0.5 ? y - 0.16 : y, v.z);
    }
    float3 Up(float2 xz)
    {
        const float e = 0.035;
        return normalize(float3(Top(xz - float2(e, 0)) - Top(xz + float2(e, 0)), 2 * e, Top(xz - float2(0, e)) - Top(xz + float2(0, e))));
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
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 os : TEXCOORD1; float3 n : TEXCOORD2; float2 depthFog : TEXCOORD3; };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                float3 p = Lift(v.xyz);
                o.os = p;
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = v.y < -0.5 ? float3(normalize(v.xz), 0).xzy : Up(v.xz);
                o.depthFog = float2(SnowDepth(v.xz), ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 uv = i.os.xz;
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy).rgb * _BaseColor.rgb;
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * _BumpMap_ST.xy * 2));
                float3 n = normalize(i.n);
                // crumbs: a fine grain, coarser in the heap
                // (turned off the grid's axes, and gone before it is smaller than a pixel)
                float seen = distance(_WorldSpaceCameraPos, i.ws), px = seen * 2.0 / abs(UNITY_MATRIX_P._m11) / _ScreenParams.y;
                float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8);
                float2 ua = mul(turn, uv) * 21, ub = mul(turn, ua) * 2.17 + 7;
                float ka = saturate(1.4 - px * 21 * 1.6), kb = saturate(1.4 - px * 46 * 1.6) * 0.5;
                float a0 = SnowNoise(ua) * ka + SnowNoise(ub) * kb;
                float2 crumb = float2(SnowNoise(ua + float2(0.35, 0)) * ka + SnowNoise(ub + float2(0.76, 0)) * kb - a0,
                                      SnowNoise(ua + float2(0, 0.35)) * ka + SnowNoise(ub + float2(0, 0.76)) * kb - a0);
                n = normalize(n + float3(nt.x, 0, nt.y) * 0.5 - float3(crumb.x, 0, crumb.y) * (0.16 + 0.9 * saturate((i.depthFog.x - 0.12) * 6)));
                float3 nw = TransformObjectToWorldNormal(n);
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.positionCS;
                d.normalWS = nw;
                d.viewDirectionWS = V;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.depthFog.y;
                d.bakedGI = SampleSH(nw);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = base;
                s.smoothness = 0.22;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                Light sun = GetMainLight(d.shadowCoord);
                // light goes a way into snow: its shaded side stays bright and blue
                half away = saturate(0.55 - 0.55 * dot(nw, sun.direction));
                s.emission = _Hollow.rgb * away * sun.color * lerp(0.35, 0.8, sun.shadowAttenuation);
                // a grain here and there throws the sun back
                float2 cell = floor(uv * 90);
                float h = SnowHash(cell);
                float3 facet = normalize(float3(SnowHash(cell + 3.1) - 0.5, 0.7, SnowHash(cell + 7.7) - 0.5));
                half spark = step(0.93, h) * pow(saturate(dot(facet, normalize(sun.direction + V))), 90) * sun.shadowAttenuation;
                s.emission += sun.color * spark * 1.4 * saturate(8 / max(distance(_WorldSpaceCameraPos, i.ws), 1));
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.depthFog.y);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert (float4 v : POSITION) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(Lift(v.xyz));
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, float3(0, 1, 0), _LightDirection)));
            }
            half4 frag () : SV_Target { return 0; }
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
            float4 vert (float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(Lift(v.xyz)); }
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
                V2 o; o.cs = TransformObjectToHClip(Lift(v.xyz)); o.n = TransformObjectToWorldNormal(Up(v.xz)); return o;
            }
            half4 frag (V2 i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
