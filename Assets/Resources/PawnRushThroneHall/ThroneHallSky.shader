// The sky seen from inside the throne hall (ThroneHallSection): its great window's pane, its skylight and a wall of
// sky outside each row of side windows. So the hall has its own time of day (JY 2026-12-06: "배경은 밤이나 노을 질
// 무렵으로") while the round's scene keeps its morning sky, and nothing outside the hall has to be dressed.
// A sunset in three colours, low to high, with the clouds of the intro's sunset picture (Resources/Intro/SunsetSky.png,
// placed by the direction the camera looks in, in the hall's own frame, as if the panes were holes onto a sky dome):
//   by the pane   the great window: the colours run up the window itself, sill to apex, with a hot core low in its
//                 middle, behind the throne. From anywhere in the hall the window is a blaze low down (JY's light
//                 reference: the throne backlit by its window) under a sunset's orange and rose
//   by the view   the side windows and the skylight: the colours run up the sky, horizon to overhead: the dusk
//                 away from the sun, cooler and dimmer than the great window
// All in HDR, so the bloom takes the window's core and the panes read as light even with bloom switched off.
Shader "ChessFight/Throne Hall Sky"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sunset sky: the clouds (110 degrees wide, 3:1)", 2D) = "gray" {}
        _SunUV ("Sun in the picture (u, v)", Vector) = (0.70, 0.535, 0, 0)
        _TileWidth ("Picture width (degrees)", Float) = 110
        [HDR] _Low ("Colour low", Color) = (2.6, 1.5, 0.62, 1)
        [HDR] _Mid ("Colour between", Color) = (1.5, 0.62, 0.42, 1)
        [HDR] _High ("Colour high", Color) = (0.6, 0.3, 0.52, 1)
        _Stops ("Where the middle colour stands (0 .. 1); degrees up to the high colour (by the view)", Vector) = (0.45, 45, 0, 0)
        _Pane ("By the pane (1) or by the view (0)", Float) = 0
        _Cloud ("Clouds", Range(0, 1.5)) = 0.6
        [HDR] _Core ("The pane's core", Color) = (0, 0, 0, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (the walls of sky: back, so nothing shows from outside)", Float) = 0
        [HideInInspector] _SkyRight ("Hall right (world)", Vector) = (1, 0, 0, 0)
        [HideInInspector] _SkyUp ("Hall up (world)", Vector) = (0, 1, 0, 0)
        [HideInInspector] _SkyForward ("Hall forward, toward the throne (world)", Vector) = (0, 0, 1, 0)
        [HideInInspector] _SunAngles ("The picture's sun: azimuth (from forward toward right), elevation (degrees)", Vector) = (-3.5, 16, 0, 0)
        [HideInInspector] _PaneBase ("Middle of the pane's sill (world); its height (m)", Vector) = (0, 6.2, 49, 21.2)
        [HideInInspector] _CoreAt ("The core: across and up from the sill's middle, its radii (m)", Vector) = (0, 6, 4.5, 7)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        // One material block for every pass (the SRP batcher wants the same in each).
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _SunUV, _SunAngles, _Low, _Mid, _High, _Stops, _Core;
            float4 _SkyRight, _SkyUp, _SkyForward, _PaneBase, _CoreAt;
            float _TileWidth, _Pane, _Cloud;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 view = normalize(i.positionWS - GetCameraPositionWS());
                float3 d = float3(dot(view, _SkyRight.xyz), dot(view, _SkyUp.xyz), dot(view, _SkyForward.xyz));
                float el = degrees(asin(clamp(d.y, -1, 1)));
                float az = degrees(atan2(d.x, d.z));
                float u = _SunUV.x + (az - _SunAngles.x) / _TileWidth;
                float v = _SunUV.y + (el - _SunAngles.y) / (_TileWidth / 3);   // the picture is 3:1
                float t = frac(u * 0.5) * 2;
                u = t < 1 ? t : 2 - t;                                           // mirrored beyond its edges
                // the clouds: the picture against its own blur (its sky's colours are not used, the three are)
                float2 uv = float2(u, clamp(v, 0.003, 0.997));
                float3 sharp = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
                float3 broad = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 7).rgb;
                float3 cloud = clamp(sharp / max(broad, 0.04), 0.4, 1.3);   // the clouds, not the picture's sun
                cloud = lerp(float3(1, 1, 1), cloud, _Cloud * saturate(1.5 - abs(v - 0.5) * 2));   // none past the picture

                float3 rel = i.positionWS - _PaneBase.xyz;
                float2 pane = float2(dot(rel, _SkyRight.xyz), dot(rel, _SkyUp.xyz));
                float h = _Pane > 0.5 ? saturate(pane.y / _PaneBase.w) : saturate(el / _Stops.y);
                float s = _Stops.x;
                float3 c = h < s ? lerp(_Low.rgb, _Mid.rgb, smoothstep(0, 1, h / s)) : lerp(_Mid.rgb, _High.rgb, smoothstep(0, 1, (h - s) / (1 - s)));
                c *= cloud;
                float2 k = (pane - _CoreAt.xy) / _CoreAt.zw;
                c += _Core.rgb * exp(-dot(k, k));
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
