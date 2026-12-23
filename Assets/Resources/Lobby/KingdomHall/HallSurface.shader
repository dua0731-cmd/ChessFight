// R1136: every surface of the lobby's kingdom hall (LobbyStage.Hall.Paint.cs). The hall stands still, so its light - the sky
// through the vault, the windows, the low sun through them, the lanterns and all that bounces between the stones - is traced
// in Blender (ArtSource/Lobby/KingdomInterior/HallV2) and only read here:
//   the plain faces read it from the light map (uv1), the carved pieces from their corners' colours (uv1.x < 0);
//   rgb: all that is still, a: the lanterns' own light, so that they can flicker (_HallFlicker)
// and the material is a pair of tiling pictures in metres: colour with smoothness, normal with hollows. The relief is lit by
// the way the light mostly comes at that place, worked out from where it is (Towards). What moves is worked out live: the
// sunbeam of the great rose on the floor with the armillary's and the party's shadows in it (_Floor), the light from the
// opened gate, and the reflections, read from pictures of the hall taken once: for the floor from under it, where the lobby
// camera's mirror image stands, so that from the lobby's view it is the floor's true mirror picture.
// No light of the scene is looped over, so the whole hall costs less than its old shadow maps did.
Shader "ChessFight/Lobby Hall Surface"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Colour, smoothness in alpha", 2D) = "white" {}
        [NoScaleOffset] _Relief ("Normal (rg), hollows (b)", 2D) = "bump" {}
        [NoScaleOffset] _LightTex ("Baked light", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Metal ("Metal", Range(0, 1)) = 0
        _Gloss ("Smoothness, times the picture's", Range(0, 2)) = 1
        _Bump ("Relief", Range(0, 3)) = 1
        _Pile ("Velvet: how much its pile catches light from the side", Range(0, 2)) = 0
        _Loose ("What turns (the armillary sphere): its light, from all round; a: on", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _Loose;
            half _Metal, _Gloss, _Bump, _Pile;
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
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            // HALL_SUNLIT: lies on the floor, where the great rose's sunbeam falls. HALL_MIRROR: polished (marble, gold, wood);
            // stone and cloth do without both, and they are most of the picture
            #pragma multi_compile_local_fragment _ HALL_SUNLIT
            #pragma multi_compile_local_fragment _ HALL_MIRROR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "HallLight.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_Relief);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float4 uv : TEXCOORD3;      // the pictures', the light map's
                half4 light : TEXCOORD4;    // the corners' baked light
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.uv = float4(v.uv, v.uv1);
                o.light = Unpacked(v.color);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                half3 relief = SAMPLE_TEXTURE2D(_Relief, sampler_MainTex, i.uv.xy).rgb;
                half4 baked = Unpacked(SAMPLE_TEXTURE2D_LOD(_LightTex, sampler_LightTex, i.uv.zw, 0));
                if (i.uv.z < 0) baked = i.light;
                if (_Loose.a > 0) baked = half4(_Loose.rgb, 0);

                float3 p = i.positionWS, way = p - GetCameraPositionWS();
                float far = length(way);
                half3 toEye = way / -far, flat_ = normalize(i.normalWS);
                half2 slope = (relief.rg * 2 - 1) * _Bump;
                half3 n = normalize(flat_ + slope.x * i.tangentWS.xyz + slope.y * (cross(flat_, i.tangentWS.xyz) * i.tangentWS.w));
                half facing = saturate(dot(n, toEye)), graze = 1 - facing;

                half3 albedo = paint.rgb * _Tint.rgb;
                half smooth = paint.a * _Gloss;

                // the baked light, bent by the relief
                half3 light = baked.rgb * Relief(Towards(p, flat_), n, flat_);
                if (baked.a > 0.01)
                {
                    float3 flame;
                    float size;
                    half flicker;
                    NearestFlame(p, flame, size, flicker);
                    baked.a *= flicker * Relief(normalize(flame - p), n, flat_);
                }
                light += _HallLampColor.rgb * baked.a;
            #if defined(HALL_SUNLIT)
                // the sunbeam, live: the rings and the party stand in it
                half3 beam = RoseLight(p);
                half nl = saturate(dot(n, -_HallSunDir.xyz));
                if (max(beam.r, max(beam.g, beam.b)) > 0.002)
                {
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    float4 c = TransformWorldToShadowCoord(p);
                    if (!BEYOND_SHADOW_FAR(c)) nl *= SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c.xyz);
                #endif
                    light += beam * (nl * _HallSunColor.a);
                }
            #endif
                if (_HallGateColor.a > 0) light += GateLight(p, n);

                // velvet: the pile stands up, so it is brightest where it is looked at along the cloth
                half graze2 = graze * graze;
                albedo *= 1 + _Pile * graze2 * 1.6;

            #if defined(HALL_MIRROR)
                half3 dir = reflect(-toEye, n);
                #if defined(HALL_SUNLIT)
                    dir.y = abs(dir.y);
                    half3 mirror = FloorMirrored(p, dir, 1 - smooth);
                #else
                    half3 mirror = Mirrored(p, dir, 1 - smooth);
                #endif
                if (_HallGateColor.a > 0) mirror += GateMirrored(p, dir, 1 - smooth);
                // gold stays gold where a whole window stands in it: the brightest of what it mirrors levels off
                mirror /= 1 + _Metal * 0.35 * Luminance(mirror);
                half3 colour = albedo * ((1 - _Metal) * 0.96 * relief.b) * light;
                // the hall itself mirrored in it; dim where no light reaches
                half open = saturate(Luminance(light) * lerp(3.2, 2.2, _Metal)) * relief.b;
                colour += mirror * Share(graze2, smooth, lerp(0.04, albedo, _Metal)) * open;
                #if !defined(HALL_SUNLIT)
                    if (_Loose.a > 0) colour += SunGlint(p, n, toEye, smooth, lerp(0.04, albedo, _Metal));
                #endif
            #else
                // stone and cloth: only a sheen of the hall's mean light along them
                half open = saturate(Luminance(light) * 3.2) * (_Pile > 0 ? 0.35 : 1);
                half3 colour = (albedo * light + _HallHaze.rgb * (0.6 * Share(graze2, smooth, 0.04) * open)) * relief.b;
            #endif
                return half4(Haze(colour, way, far), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex CFShadowVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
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

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
