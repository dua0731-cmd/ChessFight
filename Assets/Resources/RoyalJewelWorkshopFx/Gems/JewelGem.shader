// R1123 12-22 · a cut jewel with a light in it (RoyalJewelWorkshopGems.cs; the user: "빛이 보석에 투영되는 반사 프로트콜 및 투과
// 되는 연출도 디테일하게 잡아"). The jewel is the model's own facets, given as planes, so light is followed through it, not
// painted: at a facet part of it is mirrored (Fresnel) and the rest bent in, each colour by its own index (dispersion); inside
// it is tinted by the way it has gone (Beer-Lambert) and mirrored whole where it meets a facet too flatly (total reflection),
// else part leaves and part goes on, up to BOUNCES times. Each leg also passes the light in the jewel's heart, so that light
// shows again in facet after facet. What leaves sees the hall and its lights (JewelEnv.hlsl).
Shader "ChessFight/Jewel Gem"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.55, 0.2, 0.85, 1)
        _Absorb ("Absorption (1/m)", Vector) = (1.2, 3.2, 0.33, 0)
        _Ior ("Index: red, green, blue", Vector) = (1.74, 1.79, 1.86, 0)
        [HDR] _Heart ("The light in it", Color) = (3.4, 3.1, 2.55, 1)
        _HeartSize ("Its size (m)", Float) = 0.036
        _Floor ("The floor under it (hall's y)", Float) = 0
        _Bounces ("Bounces followed", Float) = 6
        _Bright ("What it shows of the hall", Float) = 1.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "JewelEnv.hlsl"
            #include "../JewelSun.hlsl"
            #define BOUNCES 6
            #define FACETS 128

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Heart;
                float4 _Absorb, _Ior;
                float _HeartSize, _Floor, _Bright, _Bounces;
            CBUFFER_END
            float4 _Facets[FACETS];     // outward normal, distance (the jewel's own frame)
            float _FacetCount;
            float4 _InnerA[5], _InnerB[5];   // the light's ways inside it
            float _InnerCount;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                nointerpolation float3 n : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert (float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.p = positionOS.xyz;
                o.n = normalOS;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // the light in its heart as one leg (from o along d for len) passes it
            float Heart(float3 o, float3 d, float len)
            {
                float tc = clamp(dot(-o, d), 0, len);
                float3 c = o + d * tc;
                float cc = dot(c, c), r2 = _HeartSize * _HeartSize;
                float sum = 1.5 * exp(-cc / r2) + 0.035 * r2 * 4 / (cc + r2 * 4);
                int n = (int)_InnerCount;
                [loop] for (int j = 0; j < n; j++)
                {
                    float t, s, dd, sinT, side;
                    JW_Nearest(o, d, _InnerA[j].xyz, _InnerB[j].xyz, t, s, dd, sinT, side);
                    if (t > len) continue;
                    const float r = 0.022;
                    sum += (0.6 * exp(-dd * dd / (r * r)) + 0.02 * exp(-dd * dd / (r * r * 12))) * min(1 / max(sinT, 0.2), 2.5);
                }
                return sum;
            }

            float Follow(float3 p, float3 rd, float3 n, float ior, int k)
            {
                float c0 = saturate(dot(-rd, n)), through = 1 - JW_FresnelIn(c0, ior), seen = 0;
                float3 d = refract(rd, n, 1 / ior), o = p - n * 1e-4;
                int count = (int)_FacetCount;
                [loop] for (int b = 0; b < BOUNCES && b < (int)_Bounces; b++)
                {
                    float t = 1e3;
                    float3 m = 0;
                    [loop] for (int i = 0; i < count; i++)
                    {
                        float4 f = _Facets[i];
                        float dn = dot(f.xyz, d);
                        if (dn < 1e-4) continue;
                        float ti = (f.w - dot(f.xyz, o)) / dn;
                        if (ti < t) { t = ti; m = f.xyz; }
                    }
                    t = clamp(t, 0, 2);
                    seen += through * Heart(o, d, t) * _Heart[k] * exp(-_Absorb[k] * t * 0.5);
                    through *= exp(-_Absorb[k] * t);
                    o += d * t;
                    float3 leave = refract(d, -m, ior);
                    if (dot(leave, leave) > 0.5)
                    {
                        float back = JW_FresnelIn(saturate(dot(leave, m)), ior);
                        seen += through * (1 - back) * _Bright * JW_Seen(TransformObjectToWorld(o), TransformObjectToWorldDir(leave), _Floor)[k];
                        through *= back;
                    }
                    if (through < 0.03) break;
                    d = reflect(d, m);
                    o -= m * 1e-4;
                }
                return seen + through * _Tint[k] * 0.12;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), rd = normalize(i.p - TransformWorldToObject(_WorldSpaceCameraPos));
                if (dot(rd, n) > -1e-3) rd = normalize(rd - n * (dot(rd, n) + 1e-3));
                half3 col = half3(Follow(i.p, rd, n, _Ior.x, 0), Follow(i.p, rd, n, _Ior.y, 1), Follow(i.p, rd, n, _Ior.z, 2));

                // the ground edges between facets: a hair's width, catching the light
                float edge = 1;
                int count = (int)_FacetCount;
                [loop] for (int j = 0; j < count; j++)
                    if (dot(_Facets[j].xyz, n) < 0.999) edge = min(edge, (_Facets[j].w - dot(_Facets[j].xyz, i.p)) / sqrt(max(1 - pow(dot(_Facets[j].xyz, n), 2), 1e-4)));
                float3 posWS = TransformObjectToWorld(i.p), V = normalize(_WorldSpaceCameraPos - posWS);
                float px = 2 * length(_WorldSpaceCameraPos - posWS) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float worn = saturate(1 - edge / max(0.0035, px)) * min(1, 0.0035 / px) * 0.22;

                // mirrored off its face
                float3 nWS = TransformObjectToWorldNormal(n), R = reflect(-V, nWS);
                float F = JW_FresnelIn(saturate(dot(nWS, V)), _Ior.y);
                half3 mirrored = JW_Seen(posWS + nWS * 0.01, R, _Floor) * _Bright;
                Light sun = GetMainLight(TransformWorldToShadowCoord(posWS));
                sun.shadowAttenuation *= JW_SunIn(posWS, 0).g;      // only where the glass lets it in
                float nh = saturate(dot(nWS, normalize(sun.direction + V)));
                mirrored += sun.color * sun.shadowAttenuation * pow(nh, 900) * 60;
                col += mirrored * F;
                // where the light goes in and comes out: its spot on the facet
                float3 spot = 0;
                int ways = (int)_InnerCount;
                [loop] for (int k = 0; k < ways; k++)
                {
                    float3 u = normalize(_InnerB[k].xyz);
                    float s = dot(i.p, u);
                    float3 off = i.p - u * s;
                    float r2 = dot(off, off);
                    spot += (s > 0 ? 1 : 0) * (0.55 * exp(-r2 / (0.05 * 0.05)) + 0.04 * exp(-r2 / (0.13 * 0.13)));
                }
                col += spot * _Heart.rgb * lerp(1, _Tint.rgb, 0.35);
                half3 air = SampleSH(half3(0, 1, 0));
                col += worn * (0.16 + air * 0.55 + _Heart.rgb * 0.10) * lerp(_Tint.rgb, 1, 0.6);
                col += _Tint.rgb * air * 0.05;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Heart;
                float4 _Absorb, _Ior;
                float _HeartSize, _Floor, _Bright, _Bounces;
            CBUFFER_END
            float4 vert (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
    Fallback Off
}
