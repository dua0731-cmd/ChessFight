// R1123 12-22 · the royal jewel workshop's lights (RoyalJewelWorkshopLight.cs). The user: "빛 쉐이더도 그래픽 올려" and "빛은 흰색에
// 약간의 금빛을 섞어줘서 조화를 이루게 하고 너가 할 수 있는 최대 그래픽을 해봐". They were opaque white boxes.
// The grey box's stretched cube stays the renderer (its z axis is the light, its x scale the light's thickness); here the
// cube only bounds what is worked out for each pixel from the light's own segment:
//  - the light in the haze, integrated along the eye's ray in closed form (JewelLight.hlsl): a white core, a pale gold sheath,
//    a wide thin gold bloom - red reaches out furthest and blue least, so the rim goes gold by itself;
//  - faint threads and clouds in the haze and motes of jewel dust lit in it, all drifting the way the light carries one;
//  - what the light falls on: the opaque scene near it, lit as by a line lamp (its closed form too), by its facing;
//  - hidden softly behind what stands in front (the depth texture); let go within NearHide of the camera (LightLine).
//  - (12-26, the user: "빛이 끝 부분 처리를 자연스럽게") a light that ends in a frame (_EndAt) no longer stops as a cut rod: over its
//    last _EndFade metres the core thins out and the sheath opens and lets go, and what it brings lies round its end as a
//    soft glow on the frame's floor, its posts and the lip behind.
// _Spread: a prism's branches come apart a little into colours across. _Point: a round flare (a light's end, a jewel, a mirror).
Shader "ChessFight/Jewel Beam"
{
    Properties
    {
        [HDR] _Core ("Core", Color) = (3.2, 3.05, 2.7, 1)
        [HDR] _Sheath ("Sheath", Color) = (1.0, 0.90, 0.71, 1)
        [HDR] _Bloom ("Bloom", Color) = (1.0, 0.82, 0.55, 1)
        _SheathAmount ("Sheath amount", Float) = 0.55
        _BloomAmount ("Bloom amount", Float) = 0.085
        _Cast ("Light on what is near", Float) = 1.1
        _Spread ("Colours apart (m)", Float) = 0
        _Flow ("Drift along it (m/s)", Float) = 1.1
        _Motes ("Motes", Float) = 1
        _Point ("A flare rather than a line", Float) = 0
        _NearHide ("Let go within (m)", Float) = 4
        _Reach ("Bounds round it (m)", Float) = 1.5
        _EndAt ("Where it ends (world; w 1: it lets go there)", Vector) = (0, 0, 0, 0)
        _EndFade ("Lets go over its last (m)", Float) = 2.0
        _On ("Lit (a prism's wrong branch goes out)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Name "Light"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "JewelLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Sheath, _Bloom;
                float4 _EndAt;
                float _EndFade;
                float _SheathAmount, _BloomAmount, _Cast, _Spread, _Flow, _Motes, _Point, _NearHide, _Reach, _On;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                nointerpolation float4 a : TEXCOORD1;   // the light's start, its thickness
                nointerpolation float3 b : TEXCOORD2;
            };

            Varyings vert (float4 positionOS : POSITION)
            {
                Varyings o;
                float3 mid = TransformObjectToWorld(float3(0, 0, 0));
                float3 x = TransformObjectToWorldDir(float3(1, 0, 0), false), y = TransformObjectToWorldDir(float3(0, 1, 0), false), z = TransformObjectToWorldDir(float3(0, 0, 1), false);
                float3 half3z = _Point > 0.5 ? float3(0, 0, 0) : z * 0.5;
                float3 c = sign(positionOS.xyz);
                float3 p = mid + half3z * c.z + (normalize(x) * c.x + normalize(y) * c.y + normalize(z) * c.z) * _Reach;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.a = float4(mid - half3z, length(x));
                o.b = mid + half3z;
                return o;
            }

            // how much of the haze round t (a gaussian r wide, crossed at an angle) is in front of the scene
            float InFront(float sceneT, float t, float r)
            {
                return smoothstep(-1, 1, (sceneT - t) / max(r, 1e-3));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(suv);
                #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 P = ComputeWorldSpacePosition(suv, raw, UNITY_MATRIX_I_VP);
                float3 ro = _WorldSpaceCameraPos, rd = normalize(i.positionWS - ro);
                bool sky = Linear01Depth(raw, _ZBufferParams) > 0.9999;
                float sceneT = sky ? 1e5 : dot(P - ro, rd);
                float time = _Time.y;
                float3 A = i.a.xyz, B = i.b;
                float thick = i.a.w;
                float perPixel = 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                half3 col = 0;
                half alpha = 0;

                if (_Point > 0.5)
                {
                    float t = max(dot(A - ro, rd), 0);
                    float3 off = ro + rd * t - A;
                    float d = length(off);
                    float r = max(thick * 0.42, perPixel * t * 1.5);
                    float window = saturate(1 - d / _Reach);
                    window *= window;
                    float seen = InFront(sceneT, t - r, r * 1.5) * smoothstep(_NearHide * 0.45, _NearHide * 0.9, t);
                    float3 camX = UNITY_MATRIX_V[0].xyz, camY = UNITY_MATRIX_V[1].xyz;
                    float2 q = float2(dot(off, camX), dot(off, camY));
                    float shimmer = 0.88 + 0.12 * sin(time * 2.3 + A.x * 3 + A.z);
                    float core = exp(-d * d / (r * r));
                    float glow = r * r / (d * d + r * r);
                    // the eye's own star: four long fine rays, four short
                    float2 k = float2(q.x + q.y, q.x - q.y) * 0.7071;
                    float fine = max(r * 0.16, perPixel * t * 0.8), run = r * 4.2;
                    float star = exp(-abs(q.x) / fine) * exp(-abs(q.y) / run) + exp(-abs(q.y) / fine) * exp(-abs(q.x) / run)
                               + 0.5 * (exp(-abs(k.x) / fine) * exp(-abs(k.y) / (run * 0.5)) + exp(-abs(k.y) / fine) * exp(-abs(k.x) / (run * 0.5)));
                    col = (_Core.rgb * (core * 1.3 + star * 0.55) + _Sheath.rgb * glow * 0.75 + _Bloom.rgb * glow * 0.35 * shimmer) * window * seen * shimmer;
                    alpha = saturate(core) * seen * 0.9;
                }
                else
                {
                    float t, s, d, sinT, side;
                    JW_Nearest(ro, rd, A, B, t, s, d, sinT, side);
                    float len = length(B - A);
                    float3 u = (B - A) / max(len, 1e-4);
                    float slant = min(1 / max(sinT, 0.05), 2.2);         // looking along it one sees more of it
                    float near = smoothstep(_NearHide - 0.2, _NearHide + 1.8, t);
                    float pixel = perPixel * t;
                    float rCore = thick * 0.36, rSheath = thick * 1.35, rBloom = thick * 4.4;
                    float rc = max(rCore, pixel * 0.9);
                    float thin = rCore / rc;                              // far off it is a pixel wide and as much fainter
                    // the haze it goes through, drifting on with it
                    float3 at = ro + rd * t, drift = u * (time * _Flow);
                    float cloud = JW_Noise((at - drift * 0.5) * 1.7) * 0.6 + JW_Noise((at - drift) * 5.3 + 7.1) * 0.4;
                    float thread = JW_Noise(float3(s * 0.55 - time * _Flow * 1.1, side / thick * 3.2, 3.7))
                                 * 0.6 + JW_Noise(float3(s * 1.7 - time * _Flow * 1.6, side / thick * 7.0, 9.1)) * 0.4;
                    float along = 0.93 + 0.07 * sin(s * 1.3 - time * _Flow * 2.6);
                    // the colours apart (a prism's branches), more so the further it has gone
                    float left = _EndAt.w > 0.5 ? saturate(distance(A + u * s, _EndAt.xyz) / max(_EndFade, 0.01)) : 1;
                    float keep = left * left * (3 - 2 * left), open = 1 - keep;
                    float apart = _Spread * (0.45 + 0.55 * saturate(s / 6));
                    float out2 = max(d * d - side * side, 0);
                    float3 dc = side + float3(-apart, 0, apart);
                    float3 d2 = out2 + dc * dc;
                    float3 core = exp(-d2 / (rc * rc)) * thin * slant * keep * keep;
                    float3 reach = rSheath * float3(1.12, 1.0, 0.86) * (1 + 1.5 * open);
                    float3 sheath = exp(-d2 / (reach * reach)) * slant * (0.5 + 0.9 * cloud) * (0.72 + 0.56 * thread) * keep;
                    float edge = saturate(1 - d / _Reach);
                    float bloom = exp(-d / rBloom) * edge * edge * (0.6 + 0.8 * cloud) * keep;
                    col = (_Core.rgb * core * (0.9 + 0.2 * thread) * along * InFront(sceneT, t, rc)
                           + _Sheath.rgb * sheath * _SheathAmount * InFront(sceneT, t, rSheath)
                           + _Bloom.rgb * bloom * _BloomAmount * InFront(sceneT, t, rBloom)) * near;
                    alpha = saturate(core.g * 1.15) * InFront(sceneT, t, rc) * near * 0.92;

                    // motes of jewel dust in it: one or two a hand's width, carried along
                    float3 n1 = normalize(cross(u, abs(u.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), n2 = cross(u, n1);
                    const float cell = 0.22;
                    float go = time * _Flow * 0.32, sm = s - go, first = floor(sm / cell);
                    float lit = 0;
                    [unroll] for (int k = -1; k <= 1; k++)
                    {
                        float id = first + k, h0 = JW_Hash(id + A.x * 7.7), h1 = JW_Hash(id * 1.7 + 3.1 + A.z), h2 = JW_Hash(id * 2.3 + 8.9);
                        float where = (id + h0) * cell + go;
                        if (where < 0 || where > len) continue;
                        float turn = h1 * 6.2831853 + time * (h2 - 0.5) * 0.7, wide = thick * (0.5 + 2.0 * h2);
                        float3 m = A + u * where + (n1 * cos(turn) + n2 * sin(turn)) * wide;
                        float tm = dot(m - ro, rd);
                        if (tm < 0.2 || tm > sceneT) continue;
                        float3 o = ro + rd * tm - m;
                        float rm = 0.006 + 0.007 * h1, rp = max(rm, perPixel * tm * 0.8);
                        float twinkle = 0.35 + 0.65 * pow(saturate(0.5 + 0.5 * sin(time * (1.5 + 3 * h0) + h2 * 40)), 3);
                        lit += exp(-dot(o, o) / (rp * rp)) * (rm * rm) / (rp * rp) * twinkle * exp(-wide / (thick * 1.8))
                             * (_EndAt.w > 0.5 ? saturate(distance(m, _EndAt.xyz) / 0.6) : 1);
                    }
                    col += (_Core.rgb * 0.6 + _Sheath.rgb) * lit * 2.2 * _Motes * near;

                    // the light on what is near: a line lamp's light at the surface there, by its facing, on its own colour
                    if (!sky && _Cast > 0)
                    {
                        float sp = dot(P - A, u), sq = clamp(sp, 0, len);
                        float3 to = A + u * sq - P;
                        float far = length(to);
                        if (far < _Reach)
                        {
                            float3 ex = ddx(P), ey = ddy(P);
                            float3 n = cross(ey, ex);
                            n /= max(length(n), 1e-6);
                            if (dot(n, rd) > 0) n = -n;
                            float r1 = max(far, thick * 0.6);
                            float lamp = (atan((len - sp) / r1) + atan(sp / r1)) / 3.14159 * (0.22 / r1);
                            float fall = saturate(1 - far / _Reach);
                            float faces = 0.25 + 0.75 * saturate(dot(n, to / max(far, 1e-3)));
                            half3 own = min(SampleSceneColor(suv), 1.2);
                            col += (own * 0.85 + 0.015) * half3(1.0, 0.92, 0.75) * lamp * fall * fall * faces * _Cast * keep * (1 - alpha);
                        }
                    }

                    // where it ends: a soft glow in the air and on what stands round it (by the piece that reaches the end)
                    if (_EndAt.w > 0.5 && distance(B, _EndAt.xyz) < 0.05)
                    {
                        float te = max(dot(_EndAt.xyz - ro, rd), 0);
                        float de = length(ro + rd * te - _EndAt.xyz);
                        float round = saturate(1 - de / _Reach), awake = smoothstep(_NearHide - 0.2, _NearHide + 1.8, te);
                        col += _Bloom.rgb * exp(-de * de / 0.36) * round * round * 0.30 * (0.7 + 0.6 * cloud) * InFront(sceneT, te, 0.6) * awake;
                        if (!sky)
                        {
                            float3 to = _EndAt.xyz - P;
                            float far = length(to), fall = saturate(1 - far / _Reach);
                            float3 n = cross(ddy(P), ddx(P));
                            n /= max(length(n), 1e-6);
                            if (dot(n, rd) > 0) n = -n;
                            half3 own = min(SampleSceneColor(suv), 1.2);
                            col += (own * 0.9 + 0.02) * half3(1.0, 0.90, 0.70) * fall * fall * (0.35 + 0.65 * saturate(dot(n, to / max(far, 1e-3)))) * 3.0 * awake * (1 - alpha);
                        }
                    }
                }
                float fogged = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(ro + rd * max(dot((A + B) * 0.5 - ro, rd), 0.1)).z));
                col *= lerp(1, fogged, 0.6);
                return half4(max(col, 0), alpha) * _On;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
