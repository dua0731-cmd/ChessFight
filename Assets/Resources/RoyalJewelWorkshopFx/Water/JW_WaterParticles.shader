// R1123 12-22 · the thrown water and the bubbles of the workshop's troughs (RoyalJewelWorkshopWater.cs, moved by
// JW_WaterSWE.compute), read from their buffer: one quad of a fixed index mesh each.
//  - a drop faces the eye, drawn out along its flight by a short shutter; a little lens: the hall upside down in it - bright
//    at its foot, dark at its rim - with a point of light at its shoulder, brighter against the sun;
//  - a bubble lies on the solved surface, a bright rim and a glint.
// Under a pixel and a quarter it is drawn that wide and as much fainter, so a crowd far off reads as mist and none blinks.
Shader "ChessFight/Jewel Water Particles"
{
    Properties
    {
        _DropAlpha ("Drops", Float) = 0.95
        _BubbleAlpha ("Bubbles", Float) = 0.42
        _Shutter ("Shutter (s)", Float) = 0.014
        [HideInInspector] _DropCount ("Drops up to", Float) = 32768
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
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
            #include "JW_WaterCommon.hlsl"
            #include "../JewelSun.hlsl"

            StructuredBuffer<JW_Particle> _Particles;
            CBUFFER_START(UnityPerMaterial)
                float _DropAlpha, _BubbleAlpha, _Shutter, _DropCount;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 q : TEXCOORD0;           // the quad, + 0 drop, 1 bubble
                half4 color : COLOR;
                half3 light : TEXCOORD1;
                float2 fogUp : TEXCOORD2;       // fog; how far the quad's long side points up
            };

            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                uint pid = vid >> 2, corner = vid & 3;
                JW_Particle P = _Particles[pid];
                if (P.age >= P.life) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                bool drop = pid < (uint)_DropCount;
                float3 centre = TransformObjectToWorld(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float w = TransformWorldToHClip(centre).w;
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(w, 1e-3);
                float grow = clamp(1.25 / max(P.size * pxPerM, 1e-6), 1.0, 9.0), sz = P.size * grow;
                float fade = saturate(P.age / 0.03) * saturate((P.life - P.age) / (0.3 * P.life)) * saturate(w * 2.5 - 0.5);
                float3 posWS, nWS;
                if (drop)
                {
                    float3 vWS = TransformObjectToWorldDir(P.v, false);
                    float sp = length(vWS);
                    float3 along = sp > 0.01 ? vWS / sp : float3(0, 1, 0), side = cross(along, V);
                    float sl = length(side);
                    side = sl > 1e-4 ? side / sl : float3(1, 0, 0);
                    float run = sz + sp * _Shutter;
                    posWS = centre + along * q.x * run + side * q.y * sz;
                    grow *= sqrt(run / sz);          // drawn out it is as much thinner
                    nWS = V;
                    o.fogUp.y = along.y;
                }
                else
                {
                    float ang = P.shade * 6.2831853;
                    float2 dir = float2(cos(ang), sin(ang)), off = (dir * q.x + float2(-dir.y, dir.x) * q.y) * sz;
                    float3 nOS = normalize(float3(-P.slope.x, 1, -P.slope.y));
                    posWS = TransformObjectToWorld(P.p + float3(off.x, dot(P.slope, off), off.y) + nOS * (0.004 + sz * min(length(P.slope), 0.5)));
                    nWS = TransformObjectToWorldNormal(nOS);
                    o.fogUp.y = 1;
                }
                o.positionCS = TransformWorldToHClip(posWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                sun.shadowAttenuation *= JW_SunIn(centre, 2).g;      // only where the glass lets it in
                half shadow = sun.shadowAttenuation;
                half3 air = SampleSH(half3(0, 1, 0));
                half through = pow(saturate(dot(-V, sun.direction)), 5);
                if (drop) o.color.rgb = half3(0.86, 0.94, 0.98) * (0.16 + air * 1.7 + sun.color * (0.12 + (0.4 + 1.6 * through) * shadow)) * lerp(0.8, 1.15, P.shade);
                else
                {
                    half glint = pow(saturate(dot(nWS, normalize(sun.direction + V))), 50) * shadow;
                    o.color.rgb = (air * 0.85 + sun.color * (0.18 * shadow + 2.2 * glint)) * lerp(0.9, 1.1, P.shade);
                }
                o.light = 0.35 + air * 1.6 + sun.color * (0.3 + shadow * 1.6);
                o.color.a = (drop ? _DropAlpha : _BubbleAlpha) * fade / grow;
                bool mist = drop && P.size > 0.03;
                if (mist) o.color.a = 0.10 * fade;
                o.q = float3(q, mist ? 2 : drop ? 0 : 1);
                o.fogUp.x = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q.xy);
                clip(1 - r);
                half3 c = i.color.rgb;
                half a;
                if (i.q.z > 1.5) a = i.color.a * exp(-r * r * 3.5) * (1 - r);
                else if (i.q.z < 0.5)
                {
                    half rim = smoothstep(0.45, 0.95, r);
                    half foot = 0.5 - 0.5 * i.q.x * i.fogUp.y;
                    float2 g = i.q.xy - float2(0.34 * i.fogUp.y, 0.3);
                    half star = exp(-dot(g, g) * 22);
                    c = c * lerp(0.62, 1.25, foot) * (1 - 0.35 * rim) + i.light * star * 0.9;
                    a = i.color.a * smoothstep(1.0, 0.7, r) * (0.34 + 0.5 * rim + 0.6 * star);      // clear in the middle
                }
                else
                {
                    half rim = smoothstep(0.55, 0.82, r) * smoothstep(1.0, 0.86, r);
                    float2 g = i.q.xy - float2(0.35, 0.35);
                    c += i.light * exp(-dot(g, g) * 26) * 0.6;
                    a = i.color.a * (0.22 + 0.78 * rim) * smoothstep(1.0, 0.9, r);
                }
                return half4(MixFog(c, i.fogUp.x) * a, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
