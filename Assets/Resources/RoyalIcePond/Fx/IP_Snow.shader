// R1120 12-22 - the snow's grains (RoyalIcePondSnow.cs, moved by IP_Snow.compute): a quad each, read by the vertex's number. A
// grain is a soft white ball lit by the sun and the sky (what the plough throws reads as clods, the falling flakes as
// fluff); powder is a soft cloud that fades into what is behind it.
Shader "ChessFight/Royal Ice Pond Snow"
{
    Properties
    {
        _SnowColor ("Snow", Color) = (0.95, 0.975, 1.0, 1)
        _Shade ("In shade", Color) = (0.74, 0.83, 0.97, 1)
        _Puff ("Powder: how thick", Float) = 0.21
        _PuffGrow ("Powder: how much it spreads", Float) = 2.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+22" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            // 12-26: the avalanche's (RoyalIcePondSlide): the living ones only, by their list; its powder's noise from a tile
            #pragma multi_compile_local _ IP_PACKED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #ifdef IP_PACKED
            #include "IP_SlideCommon.hlsl"
            Texture2D<float4> _FieldNow;
            #else
            #include "IP_SnowCommon.hlsl"
            #endif
            StructuredBuffer<IP_Flake> _Flakes;
            #ifdef IP_PACKED
            StructuredBuffer<uint> _Alive;
            float4x4 _SlideAt;
            Texture2D<float4> _Grain;
            SamplerState snow_trilinear_repeat_sampler;
            #define TO_WORLD(p) mul(_SlideAt, float4(p, 1)).xyz
            #define DIR_TO_WORLD(v) mul((float3x3)_SlideAt, v)
            #else
            #define TO_WORLD(p) TransformObjectToWorld(p)
            #define DIR_TO_WORLD(v) TransformObjectToWorldDir(v, false)
            #endif
            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor, _Shade;
                float _Puff, _PuffGrow;
            CBUFFER_END
            #define PUFF_THICK 0.40      // how thick the powder's big clouds may get
            #define PUFF_THIN 0.10       // the surge out over the dark water: a haze, no clouds one by one
            #define PUFF_LEAST 0.08      // at least so many of them stay
            #define LUMP_SHARE 0.28      // of the lumps lying on the moving snow; twice as many of the big ones
            struct Varyings                     // (all but the place is the same over a quad: 12-26, nothing to work out a pixel)
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                nointerpolation float3 more : TEXCOORD1;        // alpha, kind, eye depth
                nointerpolation half3 sunVS : TEXCOORD2;        // the sun in the quad's own frame
                nointerpolation half3 lit : TEXCOORD3;          // (the fog in both already)
                nointerpolation half3 dim : TEXCOORD4;
                nointerpolation float2 own : TEXCOORD5;         // its seed, its age (0 - 1)
            };
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                #ifdef IP_PACKED
                IP_Flake P = _Flakes[_Alive[vid >> 2]];
                #else
                IP_Flake P = _Flakes[vid >> 2];
                #endif
                if (P.age >= P.life) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                uint corner = vid & 3;
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                bool mass = P.kind > 2.5, puff = P.kind > 1.5 && !mass, clod = P.kind > 0.5 && P.kind < 1.5;
                float k = P.age / P.life;
                float3 centre = TO_WORLD(P.p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float size = puff ? P.size * (1 + _PuffGrow * k) : mass ? P.size * (1 + 0.8 * k) : P.size;
                float thin = 1;
                #ifdef IP_PACKED
                if (puff)
                {
                    // Close by, a hundred and more clouds of powder lay over each other all over the screen, most of them
                    // too thin to see one by one. Of those that are big on the screen there are fewer (by their seed), each
                    // as much thicker, up to PUFF_THICK; one at the very eye fades; the last tenth of its life is under
                    // half a step of the screen's colours.
                    float w = TransformWorldToHClip(centre).w, tall = size * abs(UNITY_MATRIX_P._m11) * 0.5 / max(w, 1e-3);
                    float share = lerp(1, clamp(_Puff * (1 - k) * (1 - k) / (P.rest > 0.5 ? PUFF_THIN : PUFF_THICK), PUFF_LEAST, 1), smoothstep(0.05, 0.15, tall));
                    float keep = saturate((share * 1.25 - frac(P.seed * 91.7)) / (share * 0.25)) * smoothstep(0.3, 1.4, w);
                    if (k > 0.9 || keep <= 0.004) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                    thin = keep / min(share * 1.125, 1);
                }
                if (mass && P.rest < 0.5)
                {
                    // the lumps lying on the moving snow are five deep; those in the air are all there
                    float r = length(P.p.xz), s = SlideS(P.p.xz);
                    float over = r > SLIDE_IN ? P.p.y - P.size * 0.5 - SlideBase(r) - _FieldNow.SampleLevel(snow_linear_clamp_sampler, SlideUV(s, r), 0).x : 1;
                    float stay = lerp(LUMP_SHARE * (1 + smoothstep(0.08, 0.13, P.size)), 1, smoothstep(0.01, 0.07, over));
                    thin = saturate((stay - frac(P.seed * 53.3)) * 6 + 1);
                    if (thin <= 0.004) { o.positionCS = float4(-10, -10, -10, 1); return o; }
                }
                #endif
                float grow = clamp(1.1 / max(size * pxPerM, 1e-6), 1.0, 5.0);
                float sz = size * grow;
                float3 pos = centre + right * q.x * sz + up * q.y * sz;
                if (!puff)
                {
                    // drawn out along its way as it goes fast
                    float3 vw = DIR_TO_WORLD(P.v) * (P.rest > 0.5 ? 0 : 1);
                    pos += vw * (dot(pos - centre, vw) > 0 ? 1 : -1) * (clod ? 0.004 : mass ? 0.009 : 0.006);
                }
                o.positionCS = TransformWorldToHClip(pos);
                o.q = q;
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre));
                half3 sky = SampleSH(half3(0, 1, 0));
                half lightOn = lerp(0.3, 1, sun.shadowAttenuation);
                o.lit = _SnowColor.rgb * (sky * 0.82 + sun.color * 0.60 * lightOn);
                o.dim = _Shade.rgb * (sky * 0.72 + sun.color * 0.26 * lightOn);
                // in the slide some lie in the others' shade: from above too it is lumps, not one white sheet
                if (clod || mass) o.lit *= half3(0.70, 0.77, 0.88) + half3(0.30, 0.23, 0.12) * smoothstep(0.1, 0.75, frac(P.seed * 7.31));
                o.own = float2(P.seed, k);
                o.sunVS = half3(dot(sun.direction, right), dot(sun.direction, up), dot(sun.direction, V));
                float alpha;
                if (puff) alpha = min(_Puff * saturate(k * 6) * (1 - k) * (1 - k) * thin, 0.85);
                else if (mass) alpha = 0.85 * thin * saturate(k * 12) * saturate((1 - k) * 4);
                else if (clod) alpha = 0.97 * saturate((1 - k) * 6);
                else alpha = 0.92 * saturate(P.age * 1.5) * saturate((P.life - P.age) * 2.5) * saturate((11.8 - P.p.y) * 0.8);
                o.more = float3(alpha / (puff || mass ? 1 : lerp(1, grow, 0.7)), P.kind, o.positionCS.w);
                float fog = ComputeFogFactor(o.positionCS.z);
                o.lit = MixFog(o.lit, fog);
                o.dim = MixFog(o.dim, fog);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q);
                clip(1 - r);
                half a = i.more.x;
                half3 n = half3(i.q, sqrt(saturate(1 - r * r)));
                half wrap = saturate(dot(n, i.sunVS) * 0.6 + 0.45);
                half3 c;
                if (i.more.y > 1.5)
                {
                    // eaten away by noise from its edge in, more as it ages: torn cloud, not a ball
                    bool mass = i.more.y > 2.5;
                    float2 at = i.q * (mass ? 2.6 : 1.7) + i.own.x * 57;
                    #ifdef IP_PACKED
                    float torn = _Grain.Sample(snow_trilinear_repeat_sampler, at / 16).r;
                    #else
                    float torn = SnowNoise(at) * 0.5 + SnowNoise(at * 2.3 + 5) * 0.3 + SnowNoise(at * 5.1 + 9) * 0.2;
                    #endif
                    half body = saturate((1 - r) * (mass ? 1.5 : 1.25) + (torn - 0.62) * (mass ? 1.3 : 1.5 + i.own.y));
                    a *= mass ? smoothstep(0.05, 0.5, body) : body * body * (3 - 2 * body);
                    #ifdef IP_PACKED
                    clip(a - 0.004);                        // half of a cloud is nothing: not blended at all
                    #endif
                    float scene = LinearEyeDepth(LoadSceneDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                    a *= saturate((scene - i.more.z) / (mass ? 0.08 : 0.3));
                    half3 n2 = normalize(half3(i.q * 0.8 + (torn - 0.5) * 1.6, 0.9));
                    half w2 = saturate(dot(n2, i.sunVS) * 0.55 + 0.42);
                    c = lerp(i.dim, i.lit, mass ? w2 : 0.35 + 0.5 * w2);
                }
                else
                {
                    // a crumb: its outline uneven by its seed; a falling flake: fluff, no ball's shading
                    bool clod = i.more.y > 0.5;
                    float ang = atan2(i.q.y, i.q.x), s = i.own.x * 40;
                    float out_ = clod ? 0.80 + 0.13 * sin(ang * 3 + s) + 0.07 * sin(ang * 5 + s * 1.7) : 1;
                    a *= smoothstep(out_, out_ * (clod ? 0.55 : 0.1), r);
                    c = lerp(i.dim, i.lit, clod ? wrap : 0.7 + 0.2 * wrap);
                }
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
