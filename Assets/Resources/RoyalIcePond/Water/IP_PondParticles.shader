// R1120 12-21 · the royal ice pond's 250,000 particles (RoyalIcePondWater.cs, moved by IP_PondSWE.compute). Each particle
// is one quad of a fixed index mesh; the vertex shader reads the particle from the buffer by the vertex's number (4 a
// particle) and builds the quad:
//  - slush grains (the first _SlushCount): a worn, roundish flat plate lying on the surface, a whiter rim and the
//    water's blue through its middle, lit by the sun (with its shadow) and the sky; a few catch the sun;
//  - bubbles (up to _BubbleEnd): a few millimetres, faint, a bright rim and a point of sun;
//  - spray: a drop facing the eye, stretched along its velocity by a short shutter, sky-lit, bright against the sun.
// A far one is drawn about a pixel wide and fainter by as much (a crowd of them far off reads as a sheen). Dead particles
// collapse to nothing. Blended in no order (all near white); no depth written.
// (12-21) Grains and bubbles ride the waves: drawn where the compute put them (p + v: swung along the wave, on the drawn
// sheet there, never under it), their plate in the surface's plane and lit with its normal (the slope it stored), so a
// wave going by lifts, tips and swings them and their glints come and go with it.
Shader "ChessFight/Royal Ice Pond Particles"
{
    Properties
    {
        _GrainColor ("Slush grains", Color) = (0.86, 0.92, 0.95, 1)
        _SprayColor ("Spray", Color) = (0.86, 0.93, 0.97, 1)
        _GrainAlpha ("Grain opacity", Range(0, 1)) = 0.75
        _BubbleAlpha ("Bubble opacity", Range(0, 1)) = 0.25
        _SprayAlpha ("Spray opacity", Range(0, 1)) = 0.5
        _Shutter ("Motion streak (s)", Float) = 0.02
        [HideInInspector] _SlushCount ("Slush grains", Float) = 150000
        [HideInInspector] _BubbleEnd ("Bubbles up to", Float) = 200000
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IP_PondCommon.hlsl"

            StructuredBuffer<IP_Particle> _Particles;
            CBUFFER_START(UnityPerMaterial)
                half4 _GrainColor, _SprayColor;
                float _GrainAlpha, _BubbleAlpha, _SprayAlpha, _Shutter, _SlushCount, _BubbleEnd;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                half4 color : COLOR;
                float fog : TEXCOORD1;
                float kind : TEXCOORD2;         // the kind (0 grain, 1 bubble, 2 spray) + its seed / 2
            };

            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                uint pid = vid >> 2;
                uint corner = vid & 3;
                IP_Particle P = _Particles[pid];
                if (P.age >= P.life)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    return o;
                }
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                bool grain = pid < (uint)_SlushCount, bubble = !grain && pid < (uint)_BubbleEnd;
                float fade = saturate(P.age / (grain ? 0.8 : 0.12)) * saturate((P.life - P.age) / ((grain ? 0.2 : 0.35) * P.life));
                float3 at = P.p + ((grain || bubble) ? P.v : float3(0, 0, 0));
                float3 centre = TransformObjectToWorld(at);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                // at least a pixel and a quarter (12-21: under a pixel, one moving smoothly still blinked on and off pixels)
                float grow = clamp(1.25 / max(P.size * pxPerM, 1e-6), 1.0, 8.0);
                float sz = P.size * grow;
                float3 posWS;
                float3 nWS;
                if (grain || bubble)
                {
                    // a plate turned by its seed (grains are not all lined up), lying in the surface's plane (its slope):
                    // lifted by the slope over its own span, and clear of the sheet's flat triangles by a little more
                    float ang = P.shade * 6.2831853;
                    float2 dir = float2(cos(ang), sin(ang)), side = float2(-dir.y, dir.x);
                    float2 off = dir * q.x * sz * (grain ? 1.0 + 0.5 * frac(P.shade * 7.3) : 1.0) + side * q.y * sz;
                    float3 nOS = normalize(float3(-P.slope.x, 1, -P.slope.y));
                    float lift = 0.004 + 1.5 * sz * min(length(P.slope), 0.5);
                    posWS = TransformObjectToWorld(at + float3(off.x, dot(P.slope, off), off.y) + nOS * lift);
                    nWS = TransformObjectToWorldNormal(nOS);
                }
                else
                {
                    float3 vWS = TransformObjectToWorldDir(P.v, false);
                    float sp = length(vWS);
                    float3 along = sp > 0.01 ? vWS / sp : float3(0, 1, 0);
                    float3 side = cross(along, V);
                    float sl = length(side);
                    side = sl > 1e-4 ? side / sl : float3(1, 0, 0);
                    posWS = centre + along * q.x * (sz + sp * _Shutter) + side * q.y * sz;
                    nWS = V;
                }
                o.positionCS = TransformWorldToHClip(posWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                half shadow = sun.shadowAttenuation;
                half3 sky = SampleSH(half3(0, 1, 0));
                float3 H = normalize(sun.direction + V);
                half3 c;
                half alpha;
                if (grain)
                {
                    half diffuse = 0.2 + 0.8 * saturate(dot(nWS, sun.direction));
                    // a few catch the sun - more as a wave tips them through it (12-21: less sharp, so a glint lasts a
                    // little while rather than flashing a frame)
                    half glint = pow(saturate(dot(nWS, H)), 140) * shadow * step(0.86, frac(P.shade * 13.7));
                    c = _GrainColor.rgb * (sky * 0.8 + sun.color * diffuse * lerp(0.3, 1, shadow)) * lerp(0.85, 1.05, P.shade) + sun.color * glint * 2.5;
                    alpha = _GrainAlpha * fade * lerp(0.5, 1.0, P.shade);
                    o.kind = 0;
                }
                else if (bubble)
                {
                    half glint = pow(saturate(dot(nWS, H)), 60) * shadow;
                    c = (sky * 0.6 + sun.color * (0.2 + 2.5 * glint) * lerp(0.25, 1, shadow)) * lerp(0.9, 1.1, P.shade);
                    alpha = _BubbleAlpha * fade * lerp(0.6, 1.0, P.shade);
                    o.kind = 1;
                }
                else
                {
                    half through = pow(saturate(dot(-V, sun.direction)), 6);
                    c = _SprayColor.rgb * (sky * 1.1 + sun.color * (0.45 + 1.4 * through) * shadow) * lerp(0.85, 1.1, P.shade);
                    alpha = _SprayAlpha * fade;
                    o.kind = 2;
                }
                o.color = half4(c, alpha / (grow * grow));
                o.kind += P.shade * 0.49;
                o.q = q;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q);
                float kind = floor(i.kind), seed = frac(i.kind) * 2.0;
                if (kind < 0.5)     // a grain of slush is a worn plate, roundish but no circle (12-21: lobed ones read as stars)
                {
                    float ang = atan2(i.q.y, i.q.x);
                    r *= 1.0 + 0.15 * sin(ang * 2.0 + seed * 40.0) + 0.09 * sin(ang * 3.0 + seed * 17.0) + 0.05 * sin(ang * 7.0 + seed * 5.0);
                }
                clip(1 - r);
                half3 c = i.color.rgb;
                half a;
                if (kind < 0.5)
                {
                    // like pancake ice: a whiter raised rim, the middle wet and sitting in the water (the water shows through)
                    half body = smoothstep(1.0, 0.72, r);
                    half rim = smoothstep(0.55, 0.85, r) * smoothstep(1.0, 0.86, r);
                    c *= 0.86 + 0.3 * rim;
                    a = i.color.a * saturate(body * 0.62 + rim * 0.45);
                }
                else if (kind < 1.5)
                    a = i.color.a * smoothstep(1.0, 0.15, r) * (0.6 + 0.4 * smoothstep(0.6, 0.0, abs(i.q.y)));
                else a = i.color.a * smoothstep(1.0, 0.1, r);
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
