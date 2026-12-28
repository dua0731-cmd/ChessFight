// Lamp glass and flames of the palace (JY's look, 2026-12-27): what they give is in the baked light, here they only shine.
Shader "ChessFight/Look3 Glow"
{
    Properties
    {
        [HDR] _Glow ("Glow", Color) = (3.2, 2.56, 1.76, 1)
        _Rim ("Brighter in the middle", Range(0, 1)) = 0.35
        [HDR] _Edge ("Glow at the edge (glass)", Color) = (0.9, 0.55, 0.25, 1)
        _Glass ("Glass round it: mirrors the room", Range(0, 1)) = 0
        [NoScaleOffset] _Room0 ("Reflections, room 1", Cube) = "" {}
        [NoScaleOffset] _Room1 ("Reflections, room 2", Cube) = "" {}
        [NoScaleOffset] _Room2 ("Reflections, room 3", Cube) = "" {}
        [NoScaleOffset] _Room3 ("Reflections, room 4", Cube) = "" {}
        [NoScaleOffset] _Room4 ("Reflections, room 5", Cube) = "" {}
        [NoScaleOffset] _Room5 ("Reflections, room 6", Cube) = "" {}
        [NoScaleOffset] _Room6 ("Reflections, room 7", Cube) = "" {}
        [NoScaleOffset] _Room7 ("Reflections, room 8", Cube) = "" {}
        _Exposure ("Exposure", Float) = 0.78
        _Curve ("The picture's own film curve", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Look3Light.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Glow, _Edge;
        half _Rim, _Glass, _Exposure, _Curve;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; };
            Varyings vert(float3 positionOS : POSITION, float4 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS.xyz);
                o.positionOS = positionOS;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half nv = saturate(dot(n, v));
                half3 c = _Glow.rgb * lerp(1, 0.45 + 0.75 * nv, _Rim);
                UNITY_BRANCH if (_Glass > 0)
                {
                    // milk glass with a light in it: warmer and dimmer to the edge, and the room on it
                    c = lerp(_Edge.rgb, _Glow.rgb, nv * nv);
                    c += Look3Room(i.positionOS, TransformWorldToObjectDir(reflect(-v, n)), 0.10) * ((0.05 + 0.95 * pow(1 - nv, 5)) * _Glass);
                }
                return half4(Look3Screen(c, _Exposure, _Curve), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
