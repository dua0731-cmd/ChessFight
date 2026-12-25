// R1135: motes drifting in the lobby's sunbeam (LobbyStage.Hall.Front.cs). One mesh of small quads: a quad's place in the box
// is its vertices' position (0..1), its corner the uv; the drift, the turn towards the camera and the light - only inside
// the slanted cylinder the rose window's light fills - are worked out here, so they cost the CPU nothing.
Shader "ChessFight/Lobby Beam Dust"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.84, 0.6, 1)
        _Size ("Size (m)", Float) = 0.016
        _Near ("Fades nearer the camera than (m)", Float) = 1.5
        [HideInInspector] _WinCentre ("", Vector) = (0, 7.8, 15.5, 0)
        [HideInInspector] _SunDir ("", Vector) = (0, -0.3, -0.95, 0)
        [HideInInspector] _WinHalf ("", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _WinCentre, _SunDir;
                float _Size, _Near, _WinHalf;
            CBUFFER_END

            struct Attributes { float3 seed : POSITION; float2 corner : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half light : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y;
                float3 s = v.seed;
                float3 at = frac(s + float3(0.006, 0.011, -0.004) * t * (0.5 + s.yzx));
                at += 0.012 * float3(sin(t * 0.7 + s.y * 40), sin(t * 0.5 + s.z * 40), sin(t * 0.6 + s.x * 40));
                float3 p = TransformObjectToWorld(at - 0.5);
                // where its light came through the window, as RoseShafts does
                float3 rel = p - _WinCentre.xyz;
                float2 w = rel.xy - _SunDir.xy * (rel.z / _SunDir.z);
                half inside = smoothstep(_WinHalf, _WinHalf * 0.8, length(w));
                float3 eye = TransformWorldToView(p);
                half near = smoothstep(_Near, _Near * 2.2, -eye.z);
                half twinkle = 0.55 + 0.45 * sin(t * (0.8 + s.x) + s.z * 60);
                float size = _Size * (0.45 + s.y);
                eye.xy += v.corner * size;
                o.positionCS = mul(UNITY_MATRIX_P, float4(eye, 1));
                o.corner = v.corner;
                o.light = inside * near * twinkle;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = saturate(1 - dot(i.corner, i.corner));
                return half4(_Color.rgb * (a * a * i.light), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
