// What the polished floor mirrors (JY's look, 2026-12-27). First, at half size (Look3MirrorPass): each reflection is followed through the
// finished frame (residents, statues and all), and where the frame does not show what is mirrored, through the hall's coarse cubes and the
// room's round picture; then it is softened as far as the stone's polish and the distance ask, up and down more than across, as a floor
// does. Last, in full size, it is laid on the floor, which was drawn without it (_Mirror 1).
Shader "ChessFight/Look3 Mirror"
{
    Properties
    {
        [NoScaleOffset] _Pattern ("Marble (cloud, vein, warm, blot)", 2D) = "grey" {}
        [NoScaleOffset] _Waves ("Waves of the polish", 2D) = "grey" {}
        _Scale ("Pattern size", Float) = 1
        _Rough ("Roughness", Range(0, 1)) = 0.035
        _RoughDrift ("Roughness changes by", Range(0, 1)) = 0.12
        _F0 ("Reflects head on", Range(0, 0.2)) = 0.0465
        _Exposure ("Exposure", Float) = 0.78
        _Reach ("Follows a reflection for (m)", Float) = 70
        [NoScaleOffset] _Field ("What stands in the hall (coarse)", 3D) = "" {}
        _FieldLow ("Its low corner, cell", Vector) = (-37, -5, -15, 0.5)
        _FieldSize ("Its size (cells)", Vector) = (148, 100, 352, 0)
        [NoScaleOffset] _Room0 ("Reflections, room 1", Cube) = "" {}
        [NoScaleOffset] _Room1 ("Reflections, room 2", Cube) = "" {}
        [NoScaleOffset] _Room2 ("Reflections, room 3", Cube) = "" {}
        [NoScaleOffset] _Room3 ("Reflections, room 4", Cube) = "" {}
        [NoScaleOffset] _Room4 ("Reflections, room 5", Cube) = "" {}
        [NoScaleOffset] _Room5 ("Reflections, room 6", Cube) = "" {}
        [NoScaleOffset] _Room6 ("Reflections, room 7", Cube) = "" {}
        [NoScaleOffset] _Room7 ("Reflections, room 8", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-450" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 5.0
        #include "Look3Light.hlsl"
        #include "Look3Floor.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half _Scale, _Rough, _RoughDrift, _F0, _Exposure;
        float _Reach;
        float4 _FieldLow, _FieldSize;
        CBUFFER_END
        TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
        TEXTURE2D(_Waves); SAMPLER(sampler_Waves);
        TEXTURE3D(_Field); SAMPLER(sampler_Field);
        // the half size picture: rgb light, a = 1 + how far it is to be softened (its own pixels), 0 where there is no floor; and where: height, share across
        TEXTURE2D(_Look3MirrorPicture); TEXTURE2D(_Look3MirrorWhere);
        float4 _Look3MirrorSize;
        float _Look3MirrorOn;

        struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; half3 normalOS : TEXCOORD1; nointerpolation half piece : TEXCOORD2; float deep : TEXCOORD3; float4 joint : TEXCOORD4; };

        Varyings vert(float3 positionOS : POSITION, float4 normalOS : NORMAL, float4 joint : TEXCOORD2)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(positionOS);
            o.positionOS = positionOS;
            o.normalOS = normalOS.xyz;
            o.piece = normalOS.w * 0.5 + 0.5;
            o.deep = o.positionCS.w;
            o.joint = joint;
            return o;
        }

        struct Face { float3 p; half3 n, v; half rough, nv; };

        Face Read(Varyings i)
        {
            Face f;
            f.p = i.positionOS;
            half3 n = normalize(i.normalOS);
            // a slab's rounded rim is a centimetre wide: where that is less than a pixel (of the half size picture) it is flat floor, or single pixels mirror the skirting
            n = normalize(lerp(n, half3(0, 1, 0), saturate(i.deep * 4 / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1])) / 0.012 - 0.3)));
            half side = 1 - smoothstep(0.86, 0.995, n.y);
            float k = i.piece * 97.0;
            half4 m = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, Look3Slab(f.p, k, _Scale));
            f.rough = Look3FloorRough(m, k, _Rough, _RoughDrift, side);
            f.n = Look3FloorFace(n, SAMPLE_TEXTURE2D(_Waves, sampler_Waves, f.p.xz / 5.0).rg, k, side);
            f.v = normalize(TransformWorldToObject(GetCameraPositionWS()) - f.p);
            f.nv = saturate(dot(f.n, f.v));
            return f;
        }

        float Grain(float2 at) { return frac(52.9829189 * frac(dot(floor(at), float2(0.06711056, 0.00583715)))); }
        ENDHLSL

        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Offset 0, -2                 // the same corners as the floor below; no slope, or it would come through the thin inlays

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            half4 frag(Varyings i) : SV_Target
            {
                Face f = Read(i);
                half env = Look3EnvBrdf(_F0, f.rough, f.nv).r;
                float2 here = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 seen = 0;
                float sure = 0;
                UNITY_BRANCH if (_Look3MirrorOn > 0.5)
                {
                    // the four small pixels round this one that lie on the same floor
                    float2 q = here * _Look3MirrorSize.xy - 0.5, b = floor(q), t = q - b;
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        int2 o = int2(k & 1, k >> 1), at = clamp((int2)b + o, 0, (int2)_Look3MirrorSize.xy - 1);
                        half4 c = LOAD_TEXTURE2D(_Look3MirrorPicture, at);
                        float w = (o.x ? t.x : 1 - t.x) * (o.y ? t.y : 1 - t.y) + 0.001;
                        w *= c.a > 0.5 && abs(LOAD_TEXTURE2D(_Look3MirrorWhere, at).r - f.p.y) < 0.06 ? 1 : 0;
                        seen += c.rgb * w;
                        sure += w;
                    }
                    seen /= max(sure, 1e-4);
                }
                UNITY_BRANCH if (sure < 0.0005) seen = Look3BlueRoom(Look3Room(f.p, reflect(-f.v, f.n), max(f.rough, 0.1)), 1);
                half2 joint = Look3Joint(i.joint);
                half3 floorLight = Look3Unscreen(SampleSceneColor(here), _Exposure);
                env *= 1 - Look3Away(distance(TransformObjectToWorld(f.p), GetCameraPositionWS()));      // the floor lies behind the far air, its mirror too
                return half4(Look3Screen(floorLight + seen * env * (1 - joint.y * 0.55 - joint.x * 0.40), _Exposure, 1), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Follow"
            Tags { "LightMode" = "Look3Follow" }
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment follow

            float2 Seen(float4 clip) { float2 uv = clip.xy / clip.w * 0.5 + 0.5;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
            #endif
                return uv; }

            // Along the reflection in even steps across the frame. Returns the frame's place (xy), how sure (z), how far (w).
            float4 Follow(float3 from, float3 way, float reach, float grain)
            {
                float4 a = TransformWorldToHClip(from);
                float ahead = dot(way, -UNITY_MATRIX_V[2].xyz);
                if (ahead < 0) reach = min(reach, 0.96 * a.w / -ahead);                      // never behind the eye
                float4 b = TransformWorldToHClip(from + way * reach);
                float2 ua = Seen(a), ub = Seen(b), d = ub - ua;
                float cut = 1;                                                                // stop at the frame's edge
                if (ub.x < 0) cut = min(cut, ua.x / -d.x); if (ub.x > 1) cut = min(cut, (1 - ua.x) / d.x);
                if (ub.y < 0) cut = min(cut, ua.y / -d.y); if (ub.y > 1) cut = min(cut, (1 - ua.y) / d.y);
                float pixels = length(d * cut * _ScreenParams.xy);
                int steps = clamp((int)(pixels / 10.0), 8, 64);
                float ka = 1 / a.w, kb = 1 / b.w, last = 0;
                [loop] for (int i = 1; i <= steps; i++)
                {
                    float s = cut * min((i - grain * 0.9) / steps, 1);
                    float2 uv = ua + d * s;
                    float ray = 1 / lerp(ka, kb, s), scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    if (ray > scene * 1.0005 + 0.005)
                    {
                        float lo = last, hi = s;
                        [unroll] for (int j = 0; j < 5; j++)
                        {
                            float m = (lo + hi) * 0.5, r = 1 / lerp(ka, kb, m);
                            if (r > LinearEyeDepth(SampleSceneDepth(ua + d * m), _ZBufferParams) + 0.002) hi = m; else lo = m;
                        }
                        uv = ua + d * hi; ray = 1 / lerp(ka, kb, hi); scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                        if (ray - scene < 0.12 + ray * 0.02)
                        {
                            float2 e = smoothstep(0, 0.09, uv) * smoothstep(0, 0.09, 1 - uv);
                            float t = hi * kb / max(lerp(ka, kb, hi), 1e-6);                  // the share of the way in the world
                            return float4(uv, e.x * e.y, t * reach);
                        }
                    }
                    last = s;
                }
                return 0;
            }

            struct Out { half4 light : SV_Target0; half2 where : SV_Target1; };

            Out follow(Varyings i)
            {
                float2 here = i.positionCS.xy * _Look3MirrorSize.zw;
                // something stands before the floor here? (the frame's depth is that of a pixel beside this one: seen flat, metres nearer)
                clip(LinearEyeDepth(SampleSceneDepth(here), _ZBufferParams) * 1.004 + 0.02 + fwidth(i.deep) - i.deep);
                Face f = Read(i);
                float3 r = reflect(-f.v, f.n);
                r.y = max(r.y, 0.004);
                float how;
                half4 stands = Look3Standing(TEXTURE3D_ARGS(_Field, sampler_Field), f.p + float3(0, 0.30, 0), r, f.rough, _FieldLow, _FieldSize.xyz, 9, 0.06, how);
                half3 seen = stands.rgb;
                UNITY_BRANCH if (stands.a > 0.02) seen += stands.a * Look3Room(f.p, r, f.rough);
                seen = Look3BlueRoom(seen, Look3Unwarned(TransformObjectToWorld(f.p), 1));      // (the frame below is blue where it has to be)
                UNITY_BRANCH if (f.rough < 0.35)
                {
                    float4 hit = Follow(TransformObjectToWorld(f.p + i.normalOS * 0.01), TransformObjectToWorldDir(r), _Reach, Grain(i.positionCS.xy));
                    UNITY_BRANCH if (hit.z > 0.01)
                    {
                        seen = lerp(seen, Look3Unscreen(min(Look3Neighbour(SampleSceneColor(hit.xy), f.p + r * hit.w), 5.0), _Exposure), hit.z);
                        how = lerp(how, hit.w, hit.z);
                    }
                }
                // the lobe of the polish, as wide as it looks from here (GGX, half its height)
                float wide = 1.28 * f.rough * f.rough * how / (how + i.deep) * 0.5 * _Look3MirrorSize.y * abs(UNITY_MATRIX_P[1][1]);
                Out o;
                o.light = half4(min(seen, 12), 1 + min(wide, 40));
                o.where = half2(f.p.y, clamp(f.nv, 0.08, 1));
                return o;
            }
            ENDHLSL
        }

        HLSLINCLUDE
        struct Whole { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Whole whole(uint id : SV_VertexID) { Whole o; o.positionCS = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o; }
        TEXTURE2D(_Look3MirrorFrom);

        // taps out to three times the lobe's half width, weighted by its long tails; only over the same floor
        half4 Soften(float2 at, float2 way, float share, int taps, float reach)
        {
            int2 p = (int2)at, last = (int2)_Look3MirrorSize.xy - 1;
            half4 c = LOAD_TEXTURE2D(_Look3MirrorFrom, p);
            if (c.a < 0.5) return c;
            half2 w0 = LOAD_TEXTURE2D(_Look3MirrorWhere, p).rg;
            if (share < 0.5 && taps > 5)
            {
                // a lone pixel that met something its neighbours did not (a joint's far corner, a bar's edge) is a speck, not a reflection
                half3 low = 100, high = 0;
                [unroll] for (int m = 0; m < 4; m++)
                {
                    int2 q = clamp(p + int2(m == 0 ? 1 : m == 1 ? -1 : 0, m == 2 ? 1 : m == 3 ? -1 : 0), 0, last);
                    half4 t = LOAD_TEXTURE2D(_Look3MirrorFrom, q);
                    if (t.a > 0.5) { low = min(low, t.rgb); high = max(high, t.rgb); }
                }
                if (high.r + high.g + high.b > 0) c.rgb = clamp(c.rgb, low, high);
            }
            float s = (c.a - 1) * lerp(1, w0.y, share);
            if (s < 0.3) return c;
            float grain = Grain(at * float2(1.7, 1.3) + 11.0) - 0.5, n = 1;
            float3 sum = c.rgb;
            [loop] for (int k = 1; k <= taps; k++)
            {
                [unroll] for (int side = -1; side <= 1; side += 2)
                {
                    float x = max((k + grain * 0.8) * reach / taps, 0.2);
                    int2 q = p + (int2)round(way * (x * s * side));
                    if (any(q < 0) || any(q > last)) continue;
                    half4 t = LOAD_TEXTURE2D(_Look3MirrorFrom, q);
                    float w = t.a > 0.5 && abs(LOAD_TEXTURE2D(_Look3MirrorWhere, q).r - w0.x) < 0.06 ? pow(1 + x * x, -1.5) : 0;
                    sum += t.rgb * w;
                    n += w;
                }
            }
            return half4(sum / n, c.a);
        }
        ENDHLSL

        Pass
        {
            Name "Up and down"
            Tags { "LightMode" = "Look3Soften" }       // or the pipeline would draw it as an unlit pass of the floor
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(0, 1), 0, 9, 3.2); }
            ENDHLSL
        }
        Pass
        {
            Name "Across"
            Tags { "LightMode" = "Look3Soften" }       // or the pipeline would draw it as an unlit pass of the floor
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(1, 0), 1, 4, 2.6); }
            ENDHLSL
        }
        Pass
        {
            Name "Smooth"
            Tags { "LightMode" = "Look3Soften" }       // or the pipeline would draw it as an unlit pass of the floor
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex whole
            #pragma fragment frag
            half4 frag(Whole i) : SV_Target { return Soften(i.positionCS.xy, float2(0, 1), 0, 3, 0.55); }
            ENDHLSL
        }
    }
    FallBack Off
}
