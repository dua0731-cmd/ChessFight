// What moves, swings, breaks or hangs free in the grand stair hall, in the hall's own marble, gold, crystal and wax (JY, 2026-12-28: the pieces the
// reception added "looked plain, not fitted to the final graphics yet"). The hall itself is a still picture with its light baked in; these are drawn by the
// game where they are, and with a plain material they got one light from everywhere at every height and the game's curve instead of the picture's.
// Here they get what the hall's stone gets: the light that arrives where they are (Hall3_Around: from six sides, every 2 m of the hall), the sun with
// the live shadows, the rooms in their reflections, the haze and the picture's film curve.
Shader "ChessFight/Look3 Moving"
{
    Properties
    {
        [KeywordEnum(Stone, Metal, Wax, Crystal, Flame, Slab)] _Kind ("Kind", Float) = 0
        [Header(Colour)]
        _Base ("Colour", Color) = (0.927, 0.921, 0.911, 1)
        _Cool ("Clouds (stone), second tone (metal)", Color) = (0.87, 0.87, 0.886, 1)
        _Vein ("Veins", Color) = (0.661, 0.657, 0.702, 1)
        _Warm ("Warm patches", Color) = (0.899, 0.874, 0.838, 1)
        _Dark ("The dark squares (slab)", Color) = (0.23, 0.22, 0.27, 1)
        _Gilt ("The gold (slab)", Color) = (0.978, 0.834, 0.571, 1)
        [NoScaleOffset] _Noise ("Solid noise", 3D) = "" {}
        _Scale ("Pattern size", Float) = 0.42
        _Marbling ("Marbling, change of tone (metal)", Range(0, 1.5)) = 1
        [NoScaleOffset] _Picture ("Pattern (slab): colour", 2D) = "white" {}
        [NoScaleOffset] _PictureMetal ("Pattern (slab): what is metal", 2D) = "black" {}
        [NoScaleOffset] _PictureGlow ("Pattern (slab): what glows", 2D) = "black" {}
        [Header(Gloss)]
        _Rough ("Roughness", Range(0, 1)) = 0.32
        _RoughDrift ("Roughness changes by", Range(0, 1)) = 0.12
        _F0 ("Reflects head on", Range(0, 0.2)) = 0.04
        _Calm ("Reflection without its colour", Range(0, 1)) = 0
        _Cut ("How unlike the facets are (crystal)", Range(0, 1)) = 0.6
        [HDR] _Glow ("Own light", Color) = (0, 0, 0, 1)
        [Header(Light)]
        [NoScaleOffset] _Around ("Light in the air", 3D) = "" {}
        _AroundLow ("Its low corner, cell", Vector) = (-37, -5, -15, 2)
        _AroundSize ("Its size (cells, six sides one after the other)", Vector) = (40, 24, 528, 0)
        [NoScaleOffset] _Room0 ("Reflections, room 1", Cube) = "" {}
        [NoScaleOffset] _Room1 ("Reflections, room 2", Cube) = "" {}
        [NoScaleOffset] _Room2 ("Reflections, room 3", Cube) = "" {}
        [NoScaleOffset] _Room3 ("Reflections, room 4", Cube) = "" {}
        [NoScaleOffset] _Room4 ("Reflections, room 5", Cube) = "" {}
        [NoScaleOffset] _Room5 ("Reflections, room 6", Cube) = "" {}
        [NoScaleOffset] _Room6 ("Reflections, room 7", Cube) = "" {}
        [NoScaleOffset] _Room7 ("Reflections, room 8", Cube) = "" {}
        [HDR] _Sun ("Sun", Color) = (3.342, 3.108, 2.807, 1)
        _SunWay ("Where the sun stands (section)", Vector) = (0.441, 0.792, 0.421, 0)
        _Exposure ("Exposure", Float) = 0.78
        _Curve ("The picture's own film curve", Range(0, 1)) = 1
        _Haze ("Haze per metre", Float) = 0.0014
        _HazeColor ("Haze colour", Color) = (0.93, 0.96, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Look3Light.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Base, _Cool, _Vein, _Warm, _Dark, _Gilt, _Glow, _Sun, _HazeColor;
        float4 _SunWay, _AroundLow, _AroundSize;
        half _Scale, _Marbling, _Rough, _RoughDrift, _F0, _Calm, _Cut, _Exposure, _Curve, _Haze;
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
            #pragma shader_feature_local_fragment _KIND_STONE _KIND_METAL _KIND_WAX _KIND_CRYSTAL _KIND_FLAME _KIND_SLAB
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Look3Floor.hlsl"
            #include "Look3Stone.hlsl"

            TEXTURE3D(_Around); SAMPLER(sampler_Around);
            TEXTURE2D(_Picture); SAMPLER(sampler_Picture);
            TEXTURE2D(_PictureMetal); TEXTURE2D(_PictureGlow);
            float4x4 _Look3ToHall;                                      // from the world into the hall's own frame (Look3Rooms.cs)

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;                                   // in the hall
                float3 positionWS : TEXCOORD1;
                half3 n : TEXCOORD2;                                    // in the hall
                float3 grain : TEXCOORD3;                               // in the thing itself, metres: its veins go with it
                float2 uv : TEXCOORD4;
            };

            Varyings vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.p = mul(_Look3ToHall, float4(o.positionWS, 1)).xyz;
                o.n = mul((float3x3)_Look3ToHall, TransformObjectToWorldNormal(normalOS));
                // each thing is cut from another place of the block (by where it stands along and across the hall, which none of them leaves)
                float4x4 m = UNITY_MATRIX_M;
                float3 at = mul(_Look3ToHall, float4(m._m03_m13_m23, 1)).xyz;
                o.grain = positionOS * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)) + float3(round(at.x / 3) * 5.3, 0, round(at.z / 3) * 3.7);
                o.uv = uv;
                return o;
            }

            // The light that arrives at p on a surface looking to n, before it is lit anew; a: how much of the sun comes through there (soft).
            half4 Around(float3 p, half3 n)
            {
                float3 at = (p + n * 0.5 - _AroundLow.xyz) / (_AroundLow.w * float3(_AroundSize.xy, _AroundSize.z / 6));
                float half_ = 3.0 / _AroundSize.z;                                                          // half a cell of one slab
                at.z = clamp(at.z, half_, 1 - half_);
                half3 share = n * n;
                half4 x = SAMPLE_TEXTURE3D_LOD(_Around, sampler_Around, float3(at.xy, (at.z + (n.x > 0 ? 0 : 1)) / 6), 0);
                half4 y = SAMPLE_TEXTURE3D_LOD(_Around, sampler_Around, float3(at.xy, (at.z + (n.y > 0 ? 2 : 3)) / 6), 0);
                half4 z = SAMPLE_TEXTURE3D_LOD(_Around, sampler_Around, float3(at.xy, (at.z + (n.z > 0 ? 4 : 5)) / 6), 0);
                return half4((x.rgb * x.rgb * share.x + y.rgb * y.rgb * share.y + z.rgb * z.rgb * share.z) * 4, y.a);
            }

            // How much of the sun reaches it: the live shadows near by; where there are none (far off, shadows turned off) what the hall lets through.
            half SunHere(float3 positionWS, half through)
            {
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                return lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS)), through, GetMainLightShadowFade(positionWS));
#else
                return through;
#endif
            }

            half3 Marble(half4 m, half3 base, half amount)
            {
                half3 c = lerp(base, _Cool.rgb, m.r * 0.70 * amount);
                c = lerp(c, _Warm.rgb, m.b * 0.20 * amount);
                return lerp(c, _Vein.rgb, m.g * amount);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 toEye = mul(_Look3ToHall, float4(GetCameraPositionWS(), 1)).xyz - i.p;
                float far = length(toEye);
                half3 v = toEye / far, n = normalize(i.n);
                half nv = saturate(dot(n, v)), within = Look3Within(i.p.z);     // the court behind the hall wears its stone, but not its shade and its air
#if defined(_KIND_FLAME)
                // white in the middle, its colour towards the edge
                half3 burn = lerp(_Glow.rgb, dot(_Glow.rgb, 0.3333) * half3(1.5, 1.25, 0.9), nv * nv);
                return half4(Look3Screen(Look3Hazed(burn, far, _Haze, _HazeColor.rgb, within), _Exposure, _Curve), 1);
#else
                half4 air = Around(i.p, n);
                half3 around = Look3Relit(air.rgb), sunLight = _Sun.rgb * Look3SunTimes(i.p.z), sunWay = normalize(_SunWay.xyz);
#if defined(_SCREEN_SPACE_OCCLUSION)
                around *= lerp(1, GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion, 0.6);
#endif
                half lit = SunHere(i.positionWS, air.a), nl = dot(n, sunWay), sun = saturate(nl) * lit;
                half3 albedo = _Base.rgb, glow = _Glow.rgb;
                half rough = _Rough, metal = 0;
#if defined(_KIND_METAL)
                half4 m = Look3Noise(i.grain * (2.4 * _Scale)) * 1.2 + 0.5;
                albedo = lerp(_Base.rgb, _Cool.rgb, Look3Ramp(m.r, 0.35, 0.68) * _Marbling);
                rough = max(_Rough + (m.g * 0.65 + m.b * 0.35 - 0.42) * _RoughDrift, 0.10);
                metal = 1;
#elif defined(_KIND_STONE)
                half slow;
                half4 m = Look3Marble(i.grain, _Scale, slow);
                albedo = Marble(m, _Base.rgb, _Marbling);
                rough = saturate(_Rough + (m.a - 0.5) * _RoughDrift);
#elif defined(_KIND_SLAB)
                // the pattern is the slab's own picture: its gold is gold here, its light squares the hall's marble, its dark ones polished dark stone
                half slow;
                half4 m = Look3Marble(i.grain, _Scale, slow);
                half3 look = SAMPLE_TEXTURE2D(_Picture, sampler_Picture, i.uv).rgb, shines = SAMPLE_TEXTURE2D(_PictureGlow, sampler_Picture, i.uv).rgb;
                half gold = max(SAMPLE_TEXTURE2D(_PictureMetal, sampler_Picture, i.uv).r, smoothstep(0.02, 0.10, shines.r)), dark = 1 - smoothstep(0.06, 0.22, dot(look, 0.3333));
                metal = gold * (1 - dark);
                albedo = lerp(lerp(Marble(m, _Base.rgb, _Marbling), Marble(m, _Dark.rgb, 0.35 * _Marbling), dark), _Gilt.rgb, metal);
                rough = lerp(saturate(_Rough + (m.a - 0.5) * _RoughDrift), 0.24, metal);
                glow = _Glow.rgb * shines;
#endif
                half3 hot = 0, shine = 0;
#if defined(_CLUSTER_LIGHT_LOOP) || defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half3 nW = mul(n, (float3x3)_Look3ToHall), vW = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        half a = saturate(dot(nW, l.direction)) * l.distanceAttenuation;
                        hot += l.color * a;
                        shine += l.color * a * Look3Shine(nW, vW, l.direction, max(rough, 0.2));
                    LIGHT_LOOP_END
                }
#endif
#if defined(_KIND_CRYSTAL)
                // A cut stone is a few pixels: every facet shows another piece of the room, mirrored outside and bent through it, some bright, some dark.
                half3 f = normalize(cross(ddy(i.p), ddx(i.p)));
                f = dot(f, v) < 0 ? -f : f;
                n = normalize(lerp(n, f, 0.7)); nv = saturate(dot(n, v));
                half chance = Look3Hash(dot(round(n * 7), float3(1.7, 5.3, 9.1))), fresnel = 0.05 + 0.95 * pow(1 - nv, 5);
                float3 in_ = refract(-v, n, 0.64), back = reflect(in_, normalize(float3(-n.x, n.y * 0.4, -n.z) + 1e-3));
                half3 seen;                                                                                // three colours, each bent a little more
                seen.r = Look3Room(i.p, normalize(lerp(in_, back, 0.60)), 0.05).r;
                seen.g = Look3Room(i.p, normalize(lerp(in_, back, 0.62)), 0.05).g;
                seen.b = Look3Room(i.p, normalize(lerp(in_, back, 0.64)), 0.05).b;
                seen *= _Base.rgb * lerp(1, 0.25 + 1.5 * chance * chance, _Cut);
                half3 c = lerp(seen, Look3Room(i.p, reflect(-v, n), 0.05), fresnel) + sunLight * lit * Look3Shine(n, v, sunWay, 0.16) * 0.06 * saturate(nl * 4) + shine * 0.05 + glow;
#else
                half plain = Look3Plain(albedo) * within;
                around = Look3BlueShade(around, Look3SkyShare(air.rgb), plain, sun);
                half3 spec0 = lerp(_F0, albedo, metal), r = reflect(-v, n);
                nv = saturate(nv + 0.5 * fwidth(nv));                    // as in Look3 Surface: no dotted white line at a round thing's outline
                nv = max(nv, min(1.5 * length(fwidth(i.n)), 0.5));
                half3 env = Look3EnvBrdf(spec0, rough, nv), arrives = around + sunLight * sun + hot;
#if defined(_KIND_WAX)
                // the sun goes a way into wax and comes out warmer round the bend
                arrives += sunLight * lit * half3(0.30, 0.20, 0.10) * saturate(0.5 - abs(nl)) * 1.2;
#endif
                half3 room = Look3Room(i.p, r, rough);
                room = lerp(room, dot(room, 0.3333).xxx, _Calm);
                room = Look3BlueRoom(room, lerp(within, plain, metal));
                half3 c = albedo * (1 - metal) * (1 - env.g * (1 - metal)) * arrives + room * env + sunLight * sun * Look3Shine(n, v, sunWay, rough) * spec0 + shine * spec0 + glow;
#endif
                return half4(Look3Screen(Look3Hazed(c, far, _Haze, _HazeColor.rgb, within), _Exposure, _Curve), 1);
#endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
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
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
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
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vert(float3 positionOS : POSITION, float3 normalOS : NORMAL) { V o; o.positionCS = TransformObjectToHClip(positionOS); o.normalWS = TransformObjectToWorldNormal(normalOS); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
