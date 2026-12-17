// R1072 12-17 · the water splash particles (WaterSplashParticles.cs). Each particle is one quad of a fixed index mesh;
// the vertex shader reads particle (vertex / 4) from the buffer and builds it by its kind:
//  - drops and the jet: a quad facing the eye, stretched along the drop's motion by a short shutter (the streak a
//    moving drop leaves in a frame), shaded as a small sphere of water - sky reflected at its rim (Fresnel), a point
//    of sun, the body faint;
//  - sheet flakes: lying in the curtain (along the flake's motion and round the rim), so overlapping flakes draw the
//    sheet; brighter at a grazing look, thinning as the curtain falls;
//  - mist: a soft puff facing the eye, growing and fading, bright looking toward the sun (forward scattering);
//  - foam: a flat ragged disc on the surface, fading.
// Never smaller than about a pixel: a far or tiny one is drawn a pixel wide and fainter by as much, so the spray reads
// as a haze, not as noise. Blended in no order (all near white); no depth written; not yet born or dead: nothing.
Shader "ChessFight/Water Splash Particles"
{
    Properties
    {
        _WaterColor ("Water", Color) = (0.86, 0.95, 1.0, 1)
        _FoamColor ("Foam", Color) = (0.96, 0.98, 0.97, 1)
        _DropAlpha ("Drop opacity", Range(0, 1)) = 0.8
        _SheetAlpha ("Sheet opacity", Range(0, 1)) = 0.26
        _MistAlpha ("Mist opacity", Range(0, 1)) = 0.07
        _FoamAlpha ("Foam opacity", Range(0, 1)) = 0.55
        _Shutter ("Motion streak (s)", Float) = 0.008
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            // the shadow is read per particle in the vertex shader: the shadow map only (the screen-space one samples
            // with derivatives, which a vertex shader has not)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WS_SplashCommon.hlsl"

            StructuredBuffer<WS_Particle> _Particles;
            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor, _FoamColor;
                float _DropAlpha, _SheetAlpha, _MistAlpha, _FoamAlpha, _Shutter;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;          // -1 .. 1 across the quad
                half4 color : COLOR;            // lit colour, opacity
                float4 info : TEXCOORD1;        // kind, seed, fresnel weight, stretch
                float fog : TEXCOORD2;
            };

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                uint pid = vid >> 2;
                uint corner = vid & 3;
                WS_Particle P = _Particles[pid];
                if (P.age < 0 || P.age >= P.life)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    return o;
                }
                int kind = (int)P.kind;
                float seed = Hash(pid + 0.37);
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                float3 c = P.p;
                float3 V = normalize(_WorldSpaceCameraPos - c);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(c).w, 1e-3);
                float grow = clamp(0.9 / max(P.shown * pxPerM, 1e-6), 1.0, 12.0);
                float sz = P.shown * grow;
                Light sun = GetMainLight(TransformWorldToShadowCoord(c));
                half lit = sun.shadowAttenuation;
                half3 sky = SampleSH(half3(0, 1, 0));
                float3 posWS;
                half3 col;
                half alpha;
                float stretch = 1;
                if (kind == WS_SHEET)
                {
                    float sp = length(P.v);
                    float3 along = sp > 0.01 ? P.v / sp : float3(0, 1, 0);
                    float3 across = cross(float3(0, 1, 0), along);
                    float al = length(across);
                    across = al > 1e-3 ? across / al : float3(1, 0, 0);
                    sz = P.shown;
                    posWS = c + along * q.x * sz * 1.25 + across * q.y * sz;
                    float3 n = normalize(cross(across, along));
                    half graze = 1.0 - abs(dot(n, V));
                    col = _WaterColor.rgb * (sky * 0.9 + sun.color * lit * (0.25 + 0.75 * saturate(dot(n, sun.direction) * 0.5 + 0.5)));
                    col += sun.color * lit * pow(saturate(dot(reflect(-sun.direction, n), V)), 24.0) * 0.6;
                    alpha = _SheetAlpha * (0.55 + 0.9 * graze) * lerp(1.0, 0.4, saturate(P.age / 0.8));
                }
                else if (kind == WS_FOAM)
                {
                    float t = P.age / P.life;
                    sz = P.shown * (1.0 + 0.6 * t);
                    posWS = float3(c.x + q.x * sz, P.floorY + 0.004 + 0.002 * seed, c.z + q.y * sz);
                    col = _FoamColor.rgb * (sky + sun.color * lit * 0.8);
                    alpha = _FoamAlpha * pow(1.0 - t, 1.3) * saturate(P.age / 0.15);
                }
                else if (kind == WS_MIST)
                {
                    float t = P.age / P.life;
                    sz *= 1.0 + 1.5 * t;
                    float3 side = normalize(cross(V, float3(0, 1, 0)) + 1e-5);
                    float3 up = cross(side, V);
                    posWS = c + side * q.x * sz + up * q.y * sz;
                    half forward = pow(saturate(dot(-V, sun.direction)), 6.0);
                    col = _WaterColor.rgb * (sky + sun.color * lit * (0.35 + 1.6 * forward));
                    alpha = _MistAlpha * (1.0 - t) * (1.0 - t) * saturate(P.age / 0.1) / grow;
                }
                else
                {
                    // a drop (or the jet's column): facing the eye, streaked along its motion
                    float3 vs = P.v - V * dot(P.v, V);
                    float sp = length(vs);
                    float3 along = sp > 0.01 ? vs / sp : normalize(cross(V, float3(1, 0, 0)) + 1e-5);
                    float3 side = normalize(cross(along, V));
                    float streak = sp * _Shutter;
                    stretch = sz / (sz + streak);
                    posWS = c + along * q.x * (sz + streak) + side * q.y * sz;
                    col = _WaterColor.rgb * sky * 0.35 + sun.color * lit * 0.12;
                    alpha = _DropAlpha * stretch / grow;
                    o.info.z = 1;   // sphere shading in the fragment
                }
                o.positionCS = TransformWorldToHClip(posWS);
                o.q = q;
                o.color = half4(col, alpha);
                o.info.x = kind;
                o.info.y = seed;
                o.info.w = stretch;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float d2 = dot(i.q, i.q);
                if (d2 > 1.0) discard;
                int kind = (int)i.info.x;
                half3 c = i.color.rgb;
                half a = i.color.a;
                if (i.info.z > 0.5)
                {
                    // a small sphere of water: the sky at its rim, a point of sun, the body faint
                    float nz = sqrt(1.0 - d2);
                    half fres = 0.04 + 0.96 * pow(1.0 - nz, 5.0);
                    half3 sky = SampleSH(half3(i.q.x, nz, i.q.y));
                    Light sun = GetMainLight();
                    half spot = pow(saturate(1.0 - length(i.q - float2(-0.35, 0.35)) * 2.2), 3.0);
                    c = c + sky * fres * 1.2 + sun.color * spot * 1.4;
                    a *= saturate(0.35 + 0.65 * fres + spot) * smoothstep(1.0, 0.8, d2);
                }
                else if (kind == WS_FOAM)
                {
                    // ragged: a few lobes and holes from the seed
                    float ang = atan2(i.q.y, i.q.x);
                    float edge = 0.75 + 0.18 * sin(ang * 5.0 + i.info.y * 40.0) + 0.07 * sin(ang * 11.0 + i.info.y * 91.0);
                    float r = sqrt(d2);
                    a *= smoothstep(edge, edge - 0.25, r) * (0.6 + 0.4 * sin(r * 14.0 + i.info.y * 20.0));
                }
                else if (kind == WS_MIST)
                {
                    a *= exp(-3.0 * d2);
                }
                else
                {
                    a *= smoothstep(1.0, 0.55, d2);
                }
                c = MixFog(c, i.fog);
                return half4(c, saturate(a));
            }
            ENDHLSL
        }
    }
}
