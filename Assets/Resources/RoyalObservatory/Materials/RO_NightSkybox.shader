// R725 (the user, before merging into main: "천문대 안에서만 밤하늘"): the night the Royal Observatory's slit and balcony
// look out on. RoyalObservatorySky puts it in the scene's skybox while the camera is in the observatory and puts the
// scene's own back after. Worked out from the view direction alone - no texture, so nothing stretches at any heading:
// a deep navy sky lighter toward the horizon, two layers of stars on a direction grid (small and many, few and large),
// each twinkling on its own, and a faint violet Milky Way along a tilted band. Drawn behind everything (Background).
Shader "ChessFight/RoyalObservatory/NightSkybox"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.012, 0.018, 0.07, 1)
        _Horizon ("Horizon", Color) = (0.05, 0.06, 0.17, 1)
        _Below ("Below the horizon", Color) = (0.01, 0.012, 0.04, 1)
        _Band ("Milky Way", Color) = (0.22, 0.15, 0.40, 1)
        _BandAxis ("Milky Way axis", Vector) = (0.35, 0.55, 0.76, 0)
        _Density ("Star density", Range(0, 1)) = 0.55
        _Bright ("Star brightness", Range(0, 4)) = 1.8
        _Twinkle ("Twinkle", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Top, _Horizon, _Below, _Band, _BandAxis;
            float _Density, _Bright, _Twinkle;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            #include "RO_NightSky.hlsl"

            fixed4 frag (v2f i) : SV_Target { return fixed4(night(i.dir), 1.0); }
            ENDCG
        }
    }
    Fallback Off
}
