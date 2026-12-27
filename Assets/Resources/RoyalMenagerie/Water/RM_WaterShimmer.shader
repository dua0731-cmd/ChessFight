// R1121 12-21 · the royal menagerie's water on the stone round it (RoyalMenagerieWater.cs): a strip 2 cm in front of the
// waterfall pool's walls and the tiers' faces over it, drawn only where a surface stands right behind it (the depth
// texture), in two passes:
//  - the wet band: the stone darker for a hand's breadth over the water (where the waves wash), the film right over the
//    water line following the waves; the north wall soaked high by the waterfall's spray (the strip's uv.x);
//  - the shimmer: sunlight the moving water throws back onto the stone. The light reaching a wall point P left the water
//    at xs = P + L (above / L.y) (the mirror point for the sun's direction L), and the surface's curvature there spreads
//    or focuses it: the reflected rays land displaced by 2 D grad h over the path D, so the light on the wall goes as
//    1 / |det(I - 2 D Hess h)| - bright threads where a trough of the water is a concave mirror. Times the water's
//    reflectance at the sun's angle (Fresnel), the sun on the water at xs (its shadow), how squarely the light meets the
//    wall; none where the jet churns the water to white.
Shader "ChessFight/Royal Menagerie Water Shimmer"
{
    Properties
    {
        _Strength ("Shimmer", Range(0, 6)) = 2.2
        _WallTint ("The stone's colour", Color) = (0.78, 0.76, 0.7, 1)
        _WetDark ("Wet stone darker by", Range(0, 0.8)) = 0.36
        [HideInInspector] _Grid ("x0, z0, cell, 1/cell", Vector) = (0, 0, 0.08, 12.5)
        [HideInInspector] _Size ("width, depth (m), cells across x, z", Vector) = (60, 19, 752, 240)
        [HideInInspector] _Level ("level, floor", Vector) = (-0.6, -1.8, 0, 0)
        [HideInInspector] _WaterTime ("The water's time (s)", Float) = 0
        // the pool's grids (declared so the SRP Batcher binds this material's own, as RM_PoolWater's)
        [HideInInspector][NoScaleOffset] _State ("waves (height, its speed)", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _Info ("water, damping, still offset, churn", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest LEqual
        Cull Back
        Offset -1, -1

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "RM_WaterCommon.hlsl"

        TEXTURE2D(_State); SAMPLER(sampler_State);
        TEXTURE2D(_Info); SAMPLER(sampler_Info);
        CBUFFER_START(UnityPerMaterial)
            half4 _WallTint;
            float4 _Grid, _Size, _Level;
            float _Strength, _WetDark, _WaterTime;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionOS : TEXCOORD0;
            float3 normalOS : TEXCOORD1;
            float4 screenPos : TEXCOORD2;
            float spray : TEXCOORD3;
        };

        Varyings vert(Attributes a)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
            o.positionOS = a.positionOS.xyz;
            o.normalOS = a.normalOS;
            o.screenPos = ComputeScreenPos(o.positionCS);
            o.spray = a.uv.x;
            return o;
        }

        // nothing right behind the strip here (air, the sky, something far): nothing drawn
        void OnTheStone(Varyings i)
        {
            float2 suv = i.screenPos.xy / i.screenPos.w;
            float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
            clip(0.12 - (sceneEye - i.screenPos.w));
        }

        float2 WaterUV(float2 xz) { return (xz - _Grid.xy) / _Size.xy; }
        float WaterH(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).x + SAMPLE_TEXTURE2D_LOD(_Info, sampler_Info, uv, 0).z; }
        ENDHLSL

        Pass
        {
            Name "WetBand"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend DstColor Zero
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            half4 frag(Varyings i) : SV_Target
            {
                OnTheStone(i);
                // the water's height right in front of this point of the wall
                float2 front = i.positionOS.xz + i.normalOS.xz * 0.12;
                float water = _Level.x + WaterH(WaterUV(front));
                float above = i.positionOS.y - water;
                float band = smoothstep(0.2, 0.0, i.positionOS.y - _Level.x);          // the dried line a hand over the still water
                float film = smoothstep(0.06, 0.0, above) * step(-0.02, above);       // the film the last wave left
                float soaked = i.spray * smoothstep(3.6, 0.2, i.positionOS.y - _Level.x);
                float wet = saturate(band * 0.75 + film + soaked * 0.85);
                return half4((1 - _WetDark * wet).xxx, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Shimmer"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            half4 frag(Varyings i) : SV_Target
            {
                OnTheStone(i);
                Light sun = GetMainLight();
                float3 L = normalize(TransformWorldToObjectDir(sun.direction));
                float above = i.positionOS.y - _Level.x;
                clip(above - 0.01);
                clip(L.y - 0.05);
                // where on the water the sun's reflection to this point leaves
                float D = above / L.y;
                float2 xs = i.positionOS.xz + L.xz * D;
                float2 uv = WaterUV(xs);
                float4 info = SAMPLE_TEXTURE2D_LOD(_Info, sampler_Info, uv, 0);
                clip(info.x - 0.5);
                clip(0.5 - max(abs(uv.x - 0.5), abs(uv.y - 0.5)));
                // the surface's curvature there (the solved waves, the wind's among them)
                float2 t = 1.0 / _Size.zw;
                float h = WaterH(uv);
                float hE = WaterH(uv + float2(t.x, 0)), hW = WaterH(uv - float2(t.x, 0));
                float hN = WaterH(uv + float2(0, t.y)), hS = WaterH(uv - float2(0, t.y));
                float hNE = WaterH(uv + t), hSW = WaterH(uv - t), hNW = WaterH(uv + float2(-t.x, t.y)), hSE = WaterH(uv + float2(t.x, -t.y));
                float i2 = _Grid.w * _Grid.w;
                float hxx = (hE - 2 * h + hW) * i2, hzz = (hN - 2 * h + hS) * i2, hxz = (hNE - hNW - hSE + hSW) * 0.25 * i2;
                float a = 1 - 2 * D * hxx, d = 1 - 2 * D * hzz, b = -2 * D * hxz;
                float focus = min(1 / max(abs(a * d - b * b), 0.12), 6.0);
                // how much the water reflects at the sun's angle, how squarely it meets the wall, the sun on the water
                float F = 0.02 + 0.98 * pow(1 - L.y, 5);
                float3 r = float3(-L.x, L.y, -L.z);
                float facing = saturate(dot(normalize(i.normalOS), -r));
                float sunThere = MainLightRealtimeShadow(TransformWorldToShadowCoord(TransformObjectToWorld(float3(xs.x, _Level.x + h, xs.y))));
                float calm = 1 - saturate(info.w * 1.5);
                half3 light = sun.color * (F * focus * facing * sunThere * calm * _Strength) * saturate(1.2 - above / 7.0);
                return half4(light * _WallTint.rgb, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
