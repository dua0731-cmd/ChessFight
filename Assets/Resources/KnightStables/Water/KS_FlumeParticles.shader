// R1072 12-17 · the knight stables' loft ramp water: its 250,000 particles (KnightStablesFlume.cs, moved by
// KS_FlumeSWE.compute). Each particle is one quad of a fixed index mesh; the vertex shader reads the particle from the
// buffer by the vertex's number (4 a particle) and builds the quad:
//  - foam flecks (the first _FoamCount): a flat disc lying on the water's surface, a little longer along the flow,
//    lit by the sun (with its shadow) and the sky; a soft body with a brighter rim;
//  - bubbles (up to _BubbleEnd): a few millimetres, faint, a bright rim and a point of sun on each - the specks that
//    show the sheet's speed;
//  - spray: a drop facing the eye, stretched along its velocity by a short shutter (the streak a moving drop leaves in
//    a frame), sky-lit, bright where the sun shines through it towards the eye.
// Dead particles collapse to nothing. Blended in no order (all near white: the order does not show); no depth written.
Shader "ChessFight/Knight Stables Flume Particles"
{
    Properties
    {
        _FoamColor ("Foam", Color) = (0.95, 0.97, 0.96, 1)
        _SprayColor ("Spray", Color) = (0.86, 0.93, 0.97, 1)
        _FoamAlpha ("Foam opacity", Range(0, 1)) = 0.6
        _BubbleAlpha ("Bubble opacity", Range(0, 1)) = 0.16
        _SprayAlpha ("Spray opacity", Range(0, 1)) = 0.45
        _Shutter ("Motion streak (s)", Float) = 0.02
        _SurfaceShutter ("Streak of what rides the surface (s)", Float) = 0.012
        [HideInInspector] _FoamCount ("Foam particles", Float) = 100000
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
            #include "KS_FlumeCommon.hlsl"

            StructuredBuffer<KS_Particle> _Particles;
            CBUFFER_START(UnityPerMaterial)
                half4 _FoamColor, _SprayColor;
                float _FoamAlpha, _BubbleAlpha, _SprayAlpha, _Shutter, _SurfaceShutter, _FoamCount, _BubbleEnd;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                half4 color : COLOR;
                float fog : TEXCOORD1;
                float kind : TEXCOORD2;         // the kind (0 foam, 1 bubble, 2 spray) + its seed / 2
            };

            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                uint pid = vid >> 2;
                uint corner = vid & 3;
                KS_Particle P = _Particles[pid];
                if (P.age >= P.life)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    return o;
                }
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                float fade = saturate(P.age / 0.12) * saturate((P.life - P.age) / (0.35 * P.life));
                bool foam = pid < (uint)_FoamCount, bubble = !foam && pid < (uint)_BubbleEnd;
                float3 centre = TransformObjectToWorld(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                // never smaller than about a pixel: a far one is drawn a pixel wide and fainter by as much, so a crowd of
                // them far off reads as a soft sheen instead of the noise of a few lucky pixels
                // (abs: the projection is flipped when drawing into a texture; without it every one grew screen-wide and hung
                // the GPU. The cap keeps a far one from ever growing past a few centimetres.)
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float grow = clamp(0.9 / max(P.size * pxPerM, 1e-6), 1.0, 12.0);
                float sz = P.size * grow;
                float3 posWS;
                float3 nWS;
                half stretch = 1;
                if (foam || bubble)
                {
                    float2 u = P.v.xz;
                    float sp = length(u);
                    float2 dir = sp > 0.02 ? u / sp : float2(1, 0);
                    float2 side = float2(-dir.y, dir.x);
                    // drawn streaked along the flow as the eye sees it at 2 - 3 m/s, fainter for it
                    float streak = sp * _SurfaceShutter * (foam ? 0.5 : 1.0);
                    float2 off = dir * q.x * (sz + streak) + side * q.y * sz;
                    stretch = sz / (sz + streak);
                    posWS = TransformObjectToWorld(float3(P.p.x + off.x, P.p.y + 0.003, P.p.z + off.y));
                    nWS = TransformObjectToWorldNormal(float3(0, 1, 0));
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
                half3 c;
                half alpha;
                if (foam)
                {
                    half diffuse = 0.15 + 0.85 * saturate(dot(nWS, sun.direction));
                    c = _FoamColor.rgb * (sky * 0.85 + sun.color * diffuse * lerp(0.25, 1, shadow)) * lerp(0.82, 1.06, P.shade);
                    alpha = _FoamAlpha * fade * lerp(0.55, 1.0, P.shade) * lerp(0.5, 1, stretch);
                    o.kind = 0;
                }
                else if (bubble)
                {
                    // a bubble: mostly see-through; the sky in its rim, the sun's point on its cap
                    float3 H = normalize(sun.direction + V);
                    half glint = pow(saturate(dot(nWS, H)), 60) * shadow;
                    c = (sky * 0.6 + sun.color * (0.2 + 2.5 * glint) * lerp(0.25, 1, shadow)) * lerp(0.9, 1.1, P.shade);
                    alpha = _BubbleAlpha * fade * lerp(0.6, 1.0, P.shade) * lerp(0.35, 1, stretch);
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
                if (kind < 0.5)     // a fleck of foam is no circle
                {
                    float ang = atan2(i.q.y, i.q.x);
                    r *= 1.0 + 0.2 * sin(ang * 3.0 + seed * 40.0) + 0.12 * sin(ang * 5.0 + seed * 17.0);
                }
                clip(1 - r);
                half3 c = i.color.rgb;
                half a;
                if (kind < 0.5)
                {
                    half body = smoothstep(1.0, 0.45, r);
                    half rim = smoothstep(0.5, 0.8, r) * smoothstep(1.0, 0.82, r);
                    c *= 0.9 + 0.3 * rim;
                    a = i.color.a * saturate(body * 0.7 + rim * 0.5);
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
