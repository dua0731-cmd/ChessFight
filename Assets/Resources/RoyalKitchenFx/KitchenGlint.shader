// The royal kitchen's cleavers: their warning (R1097, 2026-12-16; the user, with a Unity picture of a cleaver lit flat
// orange: "칼 예고를 금 빛이 아닌 다른 연출로 교체"). The blade's own steel drawn again over it, additively, a hair out along
// its normals: a band of cold light runs down the blade from the tip to the heel as the knife comes down to start its
// strokes - the glint a raised cleaver throws - brightest on the flats facing the eye and hottest along the edge.
// RoyalKitchenFx sets per knife: _Frame (world -> the knife's frame: x across, y up from the edge, z along; the tip at
// -z), _Sweep (where the band is, 0 tip .. 1 heel; off outside -0.3 .. 1.3) and _Strength.
Shader "ChessFight/VFX/Kitchen Glint"
{
    Properties
    {
        [HDR] _Color ("Glint", Color) = (2.6, 2.7, 2.9, 1)
        _Sweep ("Band (0 tip .. 1 heel)", Float) = -1
        _Strength ("Strength", Float) = 0
        _Blade ("Blade: length, height, tip z (knife frame, m)", Vector) = (2.4, 1.2, -1.2, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glint"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4x4 _Frame;
            half4 _Color;
            float _Sweep, _Strength;
            float4 _Blade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(a.normalOS);
                float3 p = TransformObjectToWorld(a.positionOS.xyz) + n * .004;
                o.positionWS = p;
                o.normalWS = n;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = mul(_Frame, float4(i.positionWS, 1)).xyz;
                float3 nw = normalize(i.normalWS);
                float3 n = normalize(mul((float3x3)_Frame, nw));
                float along = (p.z - _Blade.z) / _Blade.x;              // 0 tip .. 1 heel
                float up = saturate(p.y / _Blade.y);
                float s = along + (up - .5) * .5;                       // the band leans back up the blade
                float d = s - _Sweep;
                // a soft sheen with a thin hot core: the window's light sliding over the steel, not a painted stripe
                float band = .55 * exp(-d * d / (.12 * .12)) + .45 * exp(-d * d / (.022 * .022));
                float flat = smoothstep(.55, .9, abs(n.x));             // the two flats
                // the flats are brushed along the blade: the sheen breaks into fine streaks across its height
                float brushed = .62 + .38 * sin(p.y * 210 + sin(p.y * 31 + p.z * 3) * 2.5);
                float edge = 1 - smoothstep(0, .06, p.y);               // the honed cutting edge carries the brightest line
                float facing = abs(dot(normalize(GetCameraPositionWS() - i.positionWS), nw));
                float k = band * (flat * brushed * (.12 + .3 * facing) + edge * 1.6) * _Strength * step(along, 1.0);
                return half4(_Color.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
