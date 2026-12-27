// The panes of the glass roof (JY's look, 2026-12-27). A pane shows the game's sky itself: nothing behind the hall, no other
// section and no bare outside, can be seen through the roof, and it costs no see-through layer. A little of the room is reflected.
Shader "ChessFight/Look3 Glass"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Sky (equirectangular, Blender's frame)", 2D) = "black" {}
        _Bright ("Sky brightness", Float) = 3.2
        _Colour ("Sky saturation", Range(0, 1.5)) = 0.74
        _Tint ("Glass", Color) = (0.955, 0.985, 1, 1)
        _Mirrors ("Mirrors the room", Range(0, 1)) = 1
        _Solid ("Seen from inside the glass (the dome)", Range(0, 1)) = 0
        _Haze ("Haze per metre", Float) = 0.0014
        _HazeColor ("Haze colour", Color) = (0.93, 0.96, 1, 1)
        _Exposure ("Exposure", Float) = 0.78
        _Curve ("The picture's own film curve", Range(0, 1)) = 1
        [NoScaleOffset] _Room0 ("Reflections, room 1", Cube) = "" {}
        [NoScaleOffset] _Room1 ("Reflections, room 2", Cube) = "" {}
        [NoScaleOffset] _Room2 ("Reflections, room 3", Cube) = "" {}
        [NoScaleOffset] _Room3 ("Reflections, room 4", Cube) = "" {}
        [NoScaleOffset] _Room4 ("Reflections, room 5", Cube) = "" {}
        [NoScaleOffset] _Room5 ("Reflections, room 6", Cube) = "" {}
        [NoScaleOffset] _Room6 ("Reflections, room 7", Cube) = "" {}
        [NoScaleOffset] _Room7 ("Reflections, room 8", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+40" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Look3Light.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Tint, _HazeColor;
        half _Bright, _Colour, _Mirrors, _Solid, _Haze, _Exposure, _Curve;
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
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; half3 normalOS : TEXCOORD1; };

            Varyings vert(float3 positionOS : POSITION, float4 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.positionOS = positionOS;
                o.normalOS = normalOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 toEye = TransformWorldToObject(GetCameraPositionWS()) - i.positionOS;
                float far = length(toEye);
                float3 v = toEye / far;
                half3 c = Look3Sky(TransformObjectToWorldDir(-v), _Bright, _Colour) * _Tint.rgb;
                UNITY_BRANCH if (_Mirrors > 0)
                {
                    half3 n = normalize(i.normalOS);
                    n = dot(n, v) < 0 ? -n : n;
                    c = lerp(c, Look3Room(i.positionOS, reflect(-v, n), 0.12), Look3PaneMirror(saturate(dot(n, v)), _Solid) * _Mirrors);
                    half clear = exp(-_Haze * far);
                    c = c * clear + _HazeColor.rgb * (1 - clear);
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
