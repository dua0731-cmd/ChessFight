// R1097 (2026-12-20; the user, with a picture of the stone sinks by the drums - a glossy navy slab with long pale streaks,
// read as satin, not water: "물 넣어주고"): the scullery sinks' dishwater, drawn on the grey box's water slab
// (RoyalKitchenFx.SinkWater; its top face only).
//   through:   the sink's stone under it, bent by the ripples (the opaque scene texture, never what stands in front of the
//              water), and the deeper the water over it the more of its light is taken (grey-green dishwater: red goes
//              first) and turned into the water's own murk - in the corners and along the walls the stone shows plain;
//   surface:   slow, small, uneven ripples (a height field from the 3D noise, its normal by differences: no scrolling
//              stripes), the room mirrored by Schlick's Fresnel - the kitchen's own light, as RoyalKitchenFx's models get
//              it (KitchenLit.shader's globals): the vault and the fire-lit floor as the two halves of the sky, and the
//              fires (hearth, ash pit, burner row) and the high windows as tubes of light, so their glints lie on it;
//   suds:      islands of soap scum drifting very slowly, fine bubbles in them, and a white line where the water meets the
//              stone (the depth texture: where the water is only a few centimetres from what is under it);
//   then the kitchen's smoke under the vault and the scene's fog, as every kitchen surface gets them.
// Needs URP's depth and opaque textures (both on in PC_RPAsset, as the stables' flume and the moat).
Shader "ChessFight/VFX/Kitchen Water"
{
    Properties
    {
        _Noise ("3D noise (r g b: three fbm fields)", 3D) = "" {}
        _Murk ("Murk colour (lit by the room)", Color) = (0.11, 0.13, 0.115, 1)
        _Absorb ("Light taken per metre (rgb)", Vector) = (6.0, 4.2, 3.6, 0)
        _Turbid ("Murk per metre", Float) = 6.5
        _Ripple ("Ripple strength", Range(0, 2)) = 1.0
        _Refraction ("Refraction", Range(0, 0.2)) = 0.04
        _Suds ("Soap suds", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _Murk;
                float4 _Absorb;
                float _Turbid, _Ripple, _Refraction, _Suds;
            CBUFFER_END

            // the kitchen's light (RoyalKitchenLighting sets these every frame; KitchenLit.shader reads the same)
            #define RK_LINES 3
            #define RK_WINDOWS 6
            float4 _RKLineA[RK_LINES];
            float4 _RKLineB[RK_LINES];
            float4 _RKLineColor[RK_LINES];
            float4 _RKWinA[RK_WINDOWS];
            float4 _RKWinB[RK_WINDOWS];
            float4 _RKWinN[RK_WINDOWS];
            float4 _RKWinColor;
            float4 _RKSky;
            float4 _RKGround;
            float4 _RKSmoke;
            float4 _RKSmokeLayer;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float3 N3(float3 p) { return SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p, 0).rgb; }

            // ---- the same light math as KitchenLit.shader (Karis 2013 windowed inverse square, line integral, tube
            //      specular; GGX with Smith visibility; the two-halved sky)
            float RangeWindow(float d, float reach)
            {
                float x = d / max(reach, 1e-3);
                x *= x;
                x *= x;
                float w = saturate(1.0 - x);
                return w * w;
            }

            float LineIntegral(float3 P, float3 A, float3 B, out float3 nearest, out float dist)
            {
                float3 ab = B - A;
                float len = max(length(ab), 1e-3);
                float3 u = ab / len;
                float s = dot(P - A, u);
                float h = max(length(P - (A + u * s)), 0.3);
                nearest = A + u * clamp(s, 0.0, len);
                dist = length(nearest - P);
                return (atan((len - s) / h) + atan(s / h)) / h;
            }

            float SpecularLobe(float3 N, float3 V, float3 L, float a, float norm)
            {
                float3 H = normalize(V + L);
                float nh = saturate(dot(N, H)), nv = max(dot(N, V), 1e-4), nl = saturate(dot(N, L)), vh = saturate(dot(V, H));
                float a2 = a * a;
                float d = nh * nh * (a2 - 1.0) + 1.0;
                float D = a2 / (PI * d * d + 1e-7);
                float gv = nl * (nv * (1.0 - a) + a), gl = nv * (nl * (1.0 - a) + a);
                float Vis = 0.5 / max(gv + gl, 1e-5);
                float f = 1.0 - vh, f2 = f * f;
                float F = 0.02 + 0.98 * (f2 * f2 * f);                   // water: 2 % head on
                return D * norm * Vis * F;
            }

            float TubeSpecular(float3 P, float3 N, float3 V, float3 R, float3 A, float3 B, float radius, float a)
            {
                float3 L0 = A - P, L1 = B - P, Ld = L1 - L0;
                float rd = dot(R, Ld);
                float t = (dot(R, L0) * rd - dot(L0, Ld)) / max(dot(Ld, Ld) - rd * rd, 1e-4);
                float3 L = L0 + saturate(t) * Ld;
                float3 toRay = dot(L, R) * R - L;
                L += toRay * saturate(radius / max(length(toRay), 1e-4));
                float d = max(length(L), 1e-3);
                float aWide = saturate(a + radius / (2.0 * d));
                return SpecularLobe(N, V, L / d, a, a / max(aWide, 1e-4));
            }

            float3 Hemisphere(float3 n) { return lerp(_RKGround.rgb, _RKSky.rgb, saturate(n.y * 0.5 + 0.5)); }

            float ExpRatio(float x) { return abs(x) < 1e-3 ? 1.0 + 0.5 * x : (exp(x) - 1.0) / x; }

            float SmokeTransmittance(float3 P)
            {
                float3 C = GetCameraPositionWS();
                float top = _RKSmokeLayer.x, k = _RKSmokeLayer.y;
                float cy = min(C.y, top), py = min(P.y, top);
                float len = min(length(P - C), _RKSmokeLayer.z);
                float tau = _RKSmoke.a * exp(k * (cy - top)) * len * ExpRatio(k * (py - cy));
                return exp(-max(tau, 0.0));
            }

            // the water's height (m) at xz: a slow swell and finer ripples, evolving in place
            float Height(float2 xz, float t)
            {
                float a = N3(float3(xz / 2.6, t * 0.035)).g;
                float b = N3(float3(xz / 0.9 + 0.37, t * 0.07 + 0.5)).r;
                float c = N3(float3(xz / 0.34 + 0.71, t * 0.13 + 0.2)).b;
                return 0.012 * a + 0.006 * b + 0.0022 * c;
            }

            // The room mirrored in it: the reflected ray walked in steps that grow, each step looked up in the depth
            // texture; the first place it passes behind what the camera sees is what it meets, and its colour is taken
            // from the opaque texture (the walls, the drums, the pump over the sink). `found` 0 .. 1 (faded at the
            // screen's edges and with distance); where it finds nothing the two-halved sky stands in.
            half3 Mirrored(float3 P, float3 R, out float found)
            {
                found = 0.0;
                float stepLen = 0.06;
                float3 X = P + R * 0.02;
                [loop] for (int k = 0; k < 28; k++)
                {
                    X += R * stepLen;
                    stepLen *= 1.16;
                    float4 cs = TransformWorldToHClip(X);
                    if (cs.w <= 0.0) break;
                    float4 sp = ComputeScreenPos(cs);
                    float2 uv = sp.xy / sp.w;
                    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) break;
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float behind = cs.w - scene;
                    if (behind > 0.0)
                    {
                        if (behind > stepLen * 3.0 + 0.1) break;          // went behind something in front: unknown
                        float2 edge = min(uv, 1.0 - uv);
                        found = saturate(min(edge.x, edge.y) * 12.0) * (1.0 - k / 28.0);
                        return SampleSceneColor(uv);
                    }
                }
                return 0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.normalWS.y < 0.5) discard;                          // the slab's top face only
                float3 P = i.positionWS;
                float t = _Time.y;

                // the ripples' normal, by differences
                const float e = 0.03;
                float h0 = Height(P.xz, t);
                float hx = Height(P.xz + float2(e, 0.0), t), hz = Height(P.xz + float2(0.0, e), t);
                float3 N = normalize(float3(-(hx - h0) / e * _Ripple, 1.0, -(hz - h0) / e * _Ripple));
                float3 V = GetWorldSpaceNormalizeViewDir(P);
                float3 R = reflect(-V, N);
                float nv = max(dot(N, V), 1e-4);

                // what is under it, bent (never what stands in front of the water)
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 bend = TransformWorldToViewDir(N - float3(0.0, 1.0, 0.0));
                float2 ruv = suv + bend.xy * _Refraction * saturate((sceneEye - eye) * 4.0);
                float bentEye = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (bentEye < eye) { ruv = suv; bentEye = sceneEye; }
                half3 under = SampleSceneColor(ruv);
                // the path through the water to it (eye depth over the view's slant through the water's top)
                float deep = max(bentEye - eye, 0.0);
                float path = deep;
                half3 kept = exp(-_Absorb.rgb * path);
                float murk = 1.0 - exp(-_Turbid * path);
                half3 room = Hemisphere(float3(0.0, 1.0, 0.0)) * _RKSky.a;
                half3 body = under * kept * (1.0 - murk) + _Murk.rgb * room * murk;

                // the room in it: the sky's two halves, the fires' and the windows' glints
                float rough = 0.06, a = rough * rough;
                float fres = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                float found;
                half3 mirrored = Mirrored(P, R, found);
                float3 spec = lerp(Hemisphere(R) * _RKSky.a, mirrored, found) * fres / max(_RKSky.a, 1e-3);
                float3 lightOn = room;                                    // light on the suds (diffuse), from above
                [unroll] for (int k = 0; k < RK_LINES; k++)
                {
                    float3 fire = _RKLineColor[k].rgb;
                    if (dot(fire, fire) <= 0.0) continue;
                    float3 A = _RKLineA[k].xyz, B = _RKLineB[k].xyz, nearest;
                    float d;
                    float en = LineIntegral(P, A, B, nearest, d) * RangeWindow(d, _RKLineA[k].w);
                    if (en <= 1e-5) continue;
                    float3 L = (nearest - P) / max(d, 1e-3);
                    float nl = saturate(dot(N, L));
                    lightOn += fire * en * saturate(L.y * 0.6 + 0.4) * _RKSky.a;
                    spec += fire * en * nl * TubeSpecular(P, N, V, R, A, B, _RKLineB[k].w, a) * _RKGround.a;
                }
                [unroll] for (int w = 0; w < RK_WINDOWS; w++)
                {
                    float open = _RKWinB[w].w;
                    if (open <= 0.0) continue;
                    float3 A = _RKWinA[w].xyz, B = _RKWinB[w].xyz, nearest;
                    float d;
                    float en = LineIntegral(P, A, B, nearest, d) * RangeWindow(d, _RKWinA[w].w);
                    float3 L = (nearest - P) / max(d, 1e-3);
                    float leave = saturate(dot(_RKWinN[w].xyz, -L));
                    float3 day = _RKWinColor.rgb * (open * en * leave);
                    lightOn += day * saturate(L.y) * _RKSky.a;
                    spec += day * saturate(dot(N, L)) * TubeSpecular(P, N, V, R, A, B, 0.6, a) * _RKGround.a;
                }
                half3 col = body * (1.0 - fres) + spec * _RKSky.a;

                // soap: drifting islands of scum, broken up, and a white line along the stone (nothing finer than the noise
                // volume holds at this distance: finer bubbles drawn with it shimmered into rows of dashes)
                float2 drift = P.xz + float2(t * 0.011, t * 0.007);
                float isle = N3(float3(drift / 1.9, 0.31 + t * 0.004)).g;
                float lace = N3(float3(drift / 0.55, 0.77 + t * 0.006)).r;
                float scum = smoothstep(0.68, 0.76, isle + 0.35 * (lace - 0.5)) * lerp(0.45, 1.0, smoothstep(0.4, 0.65, lace));
                float edge = (1.0 - smoothstep(0.02, 0.07, deep + 0.04 * (lace - 0.5))) * lerp(0.5, 1.0, lace);
                float suds = saturate(max(scum * 0.7, edge * 0.8)) * _Suds;
                half3 sudsLit = half3(0.86, 0.87, 0.84) * lightOn;
                col = lerp(col, sudsLit, suds);

                col = lerp(_RKSmoke.rgb, col, SmokeTransmittance(P));
                col = MixFog(col, i.fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
