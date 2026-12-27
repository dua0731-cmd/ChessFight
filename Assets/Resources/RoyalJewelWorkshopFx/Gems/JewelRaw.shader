// R1123 12-25 · the workshop's raw crystals (the yard's bins, the pits, the loose stones on the sieves; the user: "맵의 디테일
// 적인 부분 신경 써줘"). URP's Lit made plaster of them: no light went in. Here a facet mirrors the hall and its lights
// (JewelEnv.hlsl, as the mirrors do), light seen through the stone comes bent and coloured by it, the sun shines through
// from behind, and the bright windows flash in a facet as it turns. Its own colour and veins stay the texture's. Far off
// (_Near) only the plain light and one look at the hall are worked out.
Shader "ChessFight/Jewel Raw"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colour (rgb), polish (a)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0.35
        _Clear ("How much is seen through it", Range(0, 1)) = 0.5
        _Mirror ("How much a facet mirrors, head on", Range(0, 1)) = 0.09
        _Near ("Worked out in full up to (m)", Float) = 32
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Clear;
            half _Mirror;
            float _Near;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        #include "JewelPasses.hlsl"
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex JewelVert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "JewelEnv.hlsl"
            #include "../JewelSun.hlsl"

            half4 frag (JewelOut i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos - i.p;
                float away = length(eye);
                float3 V = eye / max(away, 1e-4), cut = normalize(i.n);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 side = cross(cut, i.t.xyz) * i.t.w;
                float3 n = normalize(i.t.xyz * bump.x + side * bump.y + cut * max(bump.z, 0.05));
                // what it mirrors and shows keeps to the flat of the cut: the veins' normal broke the windows into scratches
                float3 m = normalize(lerp(cut, n, 0.06));
                half3 own = tex.rgb;
                half top = max(own.r, max(own.g, own.b));
                half3 hue = own / max(top, 0.04);            // its colour without its veins
                half3 deep = hue * hue;                       // twice through it

                float occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                #endif
                half3 air = SampleSH(n) * occlusion;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.p));
                sun.shadowAttenuation *= JW_SunIn(i.p, 0).g;      // only where the glass lets it in
                half3 shine = sun.color * sun.shadowAttenuation;
                half lit = saturate(dot(n, sun.direction));

                half fresnel = _Mirror + (1 - _Mirror) * pow(1 - saturate(dot(m, V)), 5);
                float3 R = reflect(-V, m);
                half3 seen = JW_HallSeen(i.p, R, -1.5);
                half full = saturate((_Near - away) * 0.25);
                [branch] if (full > 0) seen += JW_LightsAlong(i.p, R, 60, 0.05) * 0.6 * full;
                // a window or the sky in a facet flashes, the wall beside it does not
                half glare = dot(seen, half3(0.3, 0.5, 0.2));
                seen *= 1 + 5 * glare * glare / (1 + glare);

                // in at this facet, off one behind it (which one wanders with the facet's own turn), out and coloured
                half3 through = air * 0.8;
                [branch] if (full > 0)
                {
                    float3 inside = refract(-V, m, 0.65);
                    float3 back = normalize(-cut + 0.55 * sin(cut.zxy * 5 + i.p.yzx * 1.7));
                    float3 way = reflect(inside, back);
                    half3 hall = JW_HallSeen(i.p, way, -1.5);
                    half h = dot(hall, half3(0.3, 0.5, 0.2));
                    through = lerp(through, hall * (1.5 + 2.5 * h), full);
                }
                // the sun behind it glows in it, most where it is thin (its edges)
                half behind = pow(saturate(dot(-V, sun.direction) * 0.5 + 0.5), 3) * 0.35 + pow(1 - saturate(dot(cut, V)), 2) * 0.2;
                through += shine * behind;

                half3 colour = own * (air + shine * lit) * (1 - _Clear * 0.45);
                colour += through * deep * (0.35 + 0.65 * top) * _Clear;
                colour = lerp(colour, seen, fresnel);
                float3 H = normalize(sun.direction + V);
                colour += shine * pow(saturate(dot(n, H)), 260) * 5 * (0.35 + 0.65 * tex.a);
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex JewelShadowVert
            #pragma fragment JewelShadowFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex JewelDepthVert
            #pragma fragment JewelDepthFrag
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex JewelNormalVert
            #pragma fragment JewelNormalFrag
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
