// R1136: the kingdom hall's glass (LobbyStage.Hall.Paint.cs): it is seen by its own light alone, so it costs next to nothing.
//   the side windows and the great rose: a picture of the leaded panes with the evening behind them (hall_textures.py)
//   the lanterns (_Lamp): frosted honey glass round a live flame, brightest where the eye looks past the flame itself
//   the vault (_Sky): the sunset's picture by direction, as HallSunsetSky.shader lays it, behind pale blue glass (R588)
//   the far end of the passage behind the gate (_Gate): the light the party runs into (HallLight.hlsl GateEnd)
Shader "ChessFight/Lobby Hall Glass"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("What is seen in it", 2D) = "white" {}
        [HDR] _Glow ("Its light", Color) = (1, 1, 1, 1)
        [HDR] _Core ("Lantern: the flame's own light", Color) = (6, 4, 2, 1)
        _Lamp ("Lantern: the flame's size in it (m), 0 for other glass", Float) = 0
        _Gate ("Behind the gate: 1", Range(0, 1)) = 0
        [HideInInspector] _EmissionColor ("LobbyStage.Castle.cs TickGate sets it; not read, _HallGateColor is", Color) = (0, 0, 0, 1)
        _Sky ("Vault: the sunset by direction", Range(0, 1)) = 0
        _Pane ("Vault: the glass's own colour, how much of it", Color) = (0.27, 0.51, 0.85, 0.3)
        _SunUV ("Sun in the sunset picture (u, v)", Vector) = (0.70, 0.535, 0, 0)
        _SunAngles ("Sun azimuth, elevation (degrees)", Vector) = (7, 17.5, 0, 0)
        _TileWidth ("The sunset picture's width (degrees)", Float) = 110
        _True ("How many times brighter it is than it is drawn, less one: gold and marble mirror it so", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Glow, _Core, _Pane, _EmissionColor;                // all the properties, for the SRP batcher
            float4 _SunUV, _SunAngles;
            float _Lamp, _TileWidth, _True;
            half _Sky, _Gate;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "HallLight.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            half _HallTrue;                                           // while the hall is taken for its mirrors (TickReflections)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                return o;
            }

            half3 Sunset(float3 d)
            {
                float el = degrees(asin(clamp(d.y, -1, 1))), az = degrees(atan2(d.x, d.z));
                float u = _SunUV.x + (az - _SunAngles.x) / _TileWidth, v = _SunUV.y + (el - _SunAngles.y) / (_TileWidth / 3);
                float t = frac(u * 0.5) * 2;
                u = t < 1 ? t : 2 - t;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(u, clamp(v, 0.003, 0.997)), 0).rgb;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 eye = GetCameraPositionWS(), d = normalize(i.positionWS - eye);
                half3 c;
                if (_Lamp > 0)
                {
                    float3 flame;
                    float size;
                    half flicker;
                    NearestFlame(i.positionWS, flame, size, flicker);
                    float3 off = flame - eye;
                    off -= d * dot(off, d);                          // from the line of sight to the flame
                    off.y *= 0.5;                                    // a flame is taller than it is wide
                    float r = dot(off, off) / (_Lamp * _Lamp * size * size);
                    c = _Glow.rgb * (0.35 + 0.9 / (1 + 0.12 * r)) + _Core.rgb * exp(-r);
                    c *= flicker;
                }
                else if (_Gate > 0) c = GateEnd(i.positionWS.xy);
                else if (_Sky > 0) c = lerp(Sunset(d), _Pane.rgb, _Pane.a) * _Glow.rgb;
                else c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * _Glow.rgb;
                c *= 1 + _HallTrue * _True;
                return half4(Haze(c, i.positionWS), 1);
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
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(positionOS.xyz)); }
            half4 frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
    Fallback Off
}
