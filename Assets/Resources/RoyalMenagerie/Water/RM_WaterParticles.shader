// R1121 12-21 · the royal menagerie's water: its particles (RoyalMenagerieWater.cs, moved by RM_Water.compute), one quad
// each of a fixed index mesh; the vertex shader reads the particle (vertex / 4) and builds its quad:
//  - spray (thrown up where the waterfall strikes the pool) and drops (torn from the lower sheet): a drop facing the eye,
//    stretched along its velocity by a short shutter (the streak a moving drop leaves in a frame), sky-lit, bright where
//    the sun shines through it toward the eye; never smaller than about a pixel (a far one a pixel wide and fainter by as
//    much, so a crowd of them reads as a soft sheen);
//  - foam flecks: little clusters of bubbles (0.5 - 1.8 cm) lying on the water, carried by the current, their rims brighter;
//  - mist: soft sprites carried off by the waterfall's wind, faded where they meet the scene (the depth texture), near
//    the eye and where one would fill much of the screen (a veil, not a wall: 12-21 evening, a white blob before; a little
//    denser 12-21 night, the veil had gone), lit
//    from behind (forward scattering, Henyey-Greenstein g 0.55) - and a faint rainbow in them where the eye looks 42
//    degrees from the point opposite the sun (the primary bow, red outside 40.6 - 42.3 deg; the secondary 50.4 - 53.4,
//    reversed and much fainter; brighter inside the primary, darker between the two - Alexander's band).
// Dead and invisible particles collapse to nothing. Blended in no order (near white: the order does not show); no depth
// written.
Shader "ChessFight/Royal Menagerie Water Particles"
{
    Properties
    {
        _SprayColor ("Spray", Color) = (0.86, 0.93, 0.97, 1)
        _FoamColor ("Foam flecks", Color) = (0.95, 0.97, 0.96, 1)
        _MistColor ("Mist", Color) = (0.9, 0.94, 0.97, 1)
        _SprayAlpha ("Spray opacity", Range(0, 1)) = 0.5
        _DropAlpha ("Sheet drops opacity", Range(0, 1)) = 0.55
        _FoamAlpha ("Foam fleck opacity", Range(0, 1)) = 0.24
        _MistAlpha ("Mist opacity", Range(0, 0.5)) = 0.08
        _Shutter ("Motion streak (s)", Float) = 0.016
        _Rainbow ("Rainbow in the mist", Range(0, 3)) = 0.06
        [HideInInspector] _Counts ("Where the spray, drops, flecks, mist end", Vector) = (210000, 280000, 344000, 348000)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "RM_WaterCommon.hlsl"

            StructuredBuffer<RM_Particle> _Particles;
            CBUFFER_START(UnityPerMaterial)
                half4 _SprayColor, _FoamColor, _MistColor;
                float4 _Counts;
                float _SprayAlpha, _DropAlpha, _FoamAlpha, _MistAlpha, _Shutter, _Rainbow;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                half4 color : COLOR;
                float fog : TEXCOORD1;
                float kind : TEXCOORD2;         // kind (0 spray, 1 drop, 2 fleck, 3 mist) + its seed / 2
                float4 screenPos : TEXCOORD3;   // the mist's: for its soft edge on the scene
                float3 positionWS : TEXCOORD4;
            };

            // violet (0) .. red (1)
            half3 Spectrum(float x)
            {
                float h = 0.78 * (1 - saturate(x));
                return saturate(abs(frac(h + float3(1, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1);
            }

            Varyings vert(uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                uint pid = vid >> 2;
                uint corner = vid & 3;
                RM_Particle P = _Particles[pid];
                if (P.age >= P.life)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    return o;
                }
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                uint kind = pid < (uint)_Counts.x ? 0u : pid < (uint)_Counts.y ? 1u : pid < (uint)_Counts.z ? 2u : pid < (uint)_Counts.w ? 3u : 0u;     // (past the mist: the crocodiles' drops, as the spray's)
                float3 centre = TransformObjectToWorld(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float eye = max(TransformWorldToHClip(centre).w, 1e-3);
                // (abs: the projection is flipped when drawing into a texture; the cap keeps a far one from ever growing
                // past a few centimetres)
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / eye;
                float grow = kind == 3u ? 1.0 : clamp(0.9 / max(P.size * pxPerM, 1e-6), 1.0, 12.0);
                float sz = P.size * grow;
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                half shadow = sun.shadowAttenuation;
                half3 sky = SampleSH(half3(0, 1, 0));
                float3 posWS;
                half3 c;
                half alpha;
                if (kind == 2u)
                {
                    // a fleck of foam lying on the water, a little longer along the current
                    float2 u = P.v.xz;
                    float sp = length(u);
                    float2 dir = sp > 0.02 ? u / sp : float2(1, 0);
                    float2 side = float2(-dir.y, dir.x);
                    float streak = sp * 0.006;
                    float2 off = dir * q.x * (sz + streak) + side * q.y * sz;
                    posWS = TransformObjectToWorld(float3(P.p.x + off.x, P.p.y + 0.01, P.p.z + off.y));
                    float fade = saturate(P.age / 0.6) * saturate((P.life - P.age) / (0.3 * P.life));
                    half diffuse = 0.15 + 0.85 * saturate(sun.direction.y);
                    c = _FoamColor.rgb * (sky * 0.85 + sun.color * diffuse * lerp(0.25, 1, shadow)) * lerp(0.82, 1.06, P.seed);
                    alpha = _FoamAlpha * fade * lerp(0.5, 1.0, P.seed) * lerp(1.0, 0.35, saturate(P.age / 18));    // bursting as it ages
                }
                else if (kind == 3u)
                {
                    // mist: a soft sprite facing the eye; faded near the eye (it never fills the screen)
                    float3 right = normalize(cross(float3(0, 1, 0), -V));
                    float3 up = cross(-V, right);
                    float ang = P.seed * 6.2831853 + P.age * (P.seed - 0.5) * 0.4;
                    float2 rq = float2(q.x * cos(ang) - q.y * sin(ang), q.x * sin(ang) + q.y * cos(ang));
                    posWS = centre + (right * rq.x + up * rq.y) * sz;
                    float near = saturate((eye - 1.0) / 2.5);
                    float onScreen = sz * pxPerM;                     // its radius in pixels: past 300 it is not drawn
                    float fade = saturate(P.age / 0.3) * saturate((P.life - P.age) / (0.5 * P.life)) * near * saturate((300 - onScreen) / 160);
                    // light through it: Henyey-Greenstein (g 0.55) against the even scatter of a cloud (1 / 4 pi)
                    const float g = 0.55;
                    float cosT = dot(-V, sun.direction);
                    float hg = min((1 - g * g) / pow(max(1 + g * g - 2 * g * cosT, 0.2), 1.5), 1.6);
                    // young, it is the plunge's spray cloud: dense, white with the light scattered over and over in it; then it
                    // thins to a haze lit by single scattering
                    // (the dense cloud as white as foam - its light scattered many times, no longer by the one-bounce phase - so
                    // the boil under it still reads white; 12-21 night it was the haze's blue-grey and hid the boil)
                    float young = exp(-P.age / 0.9);
                    // (little more sun out of the fall's shade than in it, and none of its colour, 12-22: what rises out of the
                    // blue shade, plain white by the numbers, stood beside it as a yellow blot)
                    half3 white = lerp(sun.color, Luminance(sun.color), 0.75);
                    half3 haze = sky * 0.95 + white * (0.25 + 0.35 * hg) * lerp(0.35, 0.55, shadow);
                    half3 cloud = sky * 1.05 + white * (0.45 + 0.4 * saturate(sun.direction.y)) * lerp(0.4, 0.6, shadow);
                    c = _MistColor.rgb * lerp(haze, cloud, young);
                    alpha = _MistAlpha * fade * lerp(0.6, 1.0, P.seed) * (1 + 3 * young);
                }
                else
                {
                    // a drop: stretched along its velocity by the shutter
                    float3 vWS = TransformObjectToWorldDir(P.v, false);
                    float sp = length(vWS);
                    float3 along = sp > 0.01 ? vWS / sp : float3(0, 1, 0);
                    float3 side = cross(along, V);
                    float sl = length(side);
                    side = sl > 1e-4 ? side / sl : float3(1, 0, 0);
                    posWS = centre + along * q.x * (sz + sp * _Shutter * 0.5) + side * q.y * sz;
                    float fade = saturate(P.age / 0.04);
                    half through = pow(saturate(dot(-V, sun.direction)), 6);
                    // (in the shade it keeps a third of the sun, as the white water it comes from does - RM_Waterfall.shader; the
                    // sky's blue alone made the foot of the fall a blue grain, 12-22)
                    c = _SprayColor.rgb * (sky * 1.1 + sun.color * (0.6 + 1.6 * through) * lerp(0.35, 1, shadow)) * lerp(0.85, 1.1, P.seed);
                    float stretch = sz / (sz + sp * _Shutter * 0.5);
                    alpha = (kind == 0u ? _SprayAlpha : _DropAlpha) * fade * lerp(0.45, 1.0, stretch);
                }
                // a drop the solver moves stands for a parcel of the spray's many (470,000 a second of them for the plunge's
                // 10^7 - 10^8 real drops): seen from afar, drawn a pixel across, it covers what its parcel's drops would
                float parcel = kind == 0u ? 16.0 : kind == 1u ? 6.0 : 1.0;
                alpha *= min(1.0, parcel / (grow * grow));
                if (alpha < 0.002)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    return o;
                }
                o.positionCS = TransformWorldToHClip(posWS);
                o.color = half4(c, alpha);
                o.kind = kind + P.seed * 0.49;
                o.q = q;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.positionWS = posWS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.q);
                float kind = floor(i.kind), seed = frac(i.kind) * 2.0;
                if (kind > 1.5 && kind < 2.5)       // a fleck of foam is no circle
                {
                    float ang = atan2(i.q.y, i.q.x);
                    r *= 1.0 + 0.2 * sin(ang * 3.0 + seed * 40.0) + 0.12 * sin(ang * 5.0 + seed * 17.0);
                }
                clip(1 - r);
                half3 c = i.color.rgb;
                half a;
                if (kind < 1.5) a = i.color.a * smoothstep(1.0, 0.1, r);
                else if (kind < 2.5)
                {
                    // a cluster of bubbles: see-through in the middle, its rim bright
                    half body = smoothstep(1.0, 0.45, r);
                    half rim = smoothstep(0.45, 0.78, r) * smoothstep(1.0, 0.8, r);
                    c *= 0.88 + 0.35 * rim;
                    a = i.color.a * saturate(body * 0.45 + rim * 0.7);
                }
                else
                {
                    // mist: a soft ball, soft where it meets the scene
                    float2 suv = i.screenPos.xy / i.screenPos.w;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    float soft = saturate((sceneEye - i.screenPos.w) / 0.7);
                    a = i.color.a * pow(saturate(1 - r * r), 1.5) * soft;
                    // the rainbow: by the angle between this point, seen from the eye, and the point opposite the sun
                    Light sun = GetMainLight();
                    float3 Vd = normalize(i.positionWS - _WorldSpaceCameraPos);
                    float theta = degrees(acos(clamp(dot(Vd, -sun.direction), -1, 1)));
                    float x1 = (theta - 40.6) / 1.7;
                    float x2 = (53.4 - theta) / 3.0;
                    half3 bow = Spectrum(x1) * smoothstep(-0.25, 0.1, x1) * smoothstep(1.25, 0.9, x1)
                              + Spectrum(x2) * smoothstep(-0.2, 0.1, x2) * smoothstep(1.2, 0.9, x2) * 0.15;
                    half inside = smoothstep(42.0, 36.0, theta) * 0.1 - smoothstep(43.0, 44.5, theta) * smoothstep(50.0, 48.5, theta) * 0.05;
                    c += sun.color * _Rainbow * (bow * 1.4 + inside) * saturate(sun.direction.y * 4 + 0.3);
                }
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
