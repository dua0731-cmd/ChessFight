// R1121 12-22 · the royal menagerie's waterfall's spray cloud: what 8 tonnes of water a second striking the pool at 13 m/s
// throws up round its foot - a white cloud of the finest drops, dense at the water, billowing up its lower third and out
// over the pool (RoyalMenagerieWater.cs). The user's clip of a game's waterfall has it: where the water lands is never
// seen, only a glow the fall sinks into ("동영상 처럼 폭포수를 입체감 있게"). The mist's sprites alone stood there as a few
// blots, and cost more than everything else of the water put together (near the fall 14 ms on the weakest machine).
// One box round the foot; the ray through each of its pixels is marched to the scene's depth (4 - 16 steps), the cloud's
// density at each step an envelope that follows the plunge's arc - highest just in front of the fall, gone 3 m out - eaten
// away by billows (a tiling volume the compute shader makes once, RM_Water.compute CloudNoise) that rise and roll outward.
// One more look at the density toward the sky at each step shades its undersides. Lit like the white water it comes from
// (RM_Waterfall.shader), so the two run into each other.
Shader "ChessFight/Royal Menagerie Spray Cloud"
{
    Properties
    {
        _FoamColor ("White water", Color) = (0.93, 0.96, 0.97, 1)
        _Size ("Out over the pool (m), back to the wall (m), its height (m), past the fall's ends (m)", Vector) = (2.3, 1.7, 3.3, 1.5)
        _Dense ("Extinction (1/m), how much the billows eat away, a tile of them (m), their shade", Vector) = (2.4, 1.1, 3.6, 0.32)
        _Roll ("The billows roll outward, up (m/s); the finer ones' tile (m), their share", Vector) = (1.25, 0.95, 1.45, 0.35)
        [HideInInspector] _Billows ("The billows", 3D) = "grey" {}
        [HideInInspector] _Foot ("the plunge's radius, the pool's level, the fall's ends along it (m)", Vector) = (32.9, -0.6, -2, 11)
        [HideInInspector] _BoxAt ("the box's middle, the sine of its bearing", Vector) = (0, 0, 0, 0)
        [HideInInspector] _BoxHalf ("its half sizes, the cosine of its bearing", Vector) = (1, 1, 1, 1)
        [HideInInspector] _WaterTime ("The water's time (s)", Float) = 0
        [HideInInspector][NoScaleOffset] _Land ("where the water lands: how much, how far out (m)", 2D) = "white" {}
        [HideInInspector] _CourseSpan ("its first bearing, 1 / their span", Vector) = (0, 1, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "RM_WaterCommon.hlsl"

            TEXTURE3D(_Billows); SAMPLER(sampler_Billows);
            TEXTURE2D(_Land); SAMPLER(sampler_Land);
            CBUFFER_START(UnityPerMaterial)
                half4 _FoamColor;
                float4 _Size, _Dense, _Roll, _Foot, _BoxAt, _BoxHalf, _CourseSpan;
                float _WaterTime;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // how thick the cloud is at a point (the section's frame), 0..1; `step` how far apart the looks at it are (m):
            // billows finer than that are taken blurred (their mips), or they would come out as the dither's screen pattern
            float Cloud(float3 p, bool fine, float step_)
            {
                float2 rel = float2(p.x, p.z - RM_CZ);
                float r = length(rel);
                float bearing = atan2(rel.x, rel.y);
                // where the water lands along the foot: the rocks throw it out and part it (RoyalMenagerieWaterCourse.cs)
                float2 land = SAMPLE_TEXTURE2D_LOD(_Land, sampler_Land, float2((degrees(bearing) - _CourseSpan.x) * _CourseSpan.y, 0.5), 0).rg;
                float d = _Foot.x - land.y - r, s = bearing * _Foot.x, h = p.y - _Foot.y;     // out over the pool, along the foot, up
                float ends = smoothstep(-_Size.w, 0.7, min(s - _Foot.z, _Foot.w - s));
                float from = (d - 0.35) / (d > 0.35 ? _Size.x : _Size.y);
                float close = exp(-from * from * 1.3);
                float body = ends * close * saturate(1 - h / (_Size.z * (0.3 + 0.7 * close) * (0.45 + 0.55 * min(land.x, 1.2))));
                if (body < 0.02) return 0;
                float3 q = float3(s, h - _Roll.y * _WaterTime, d - _Roll.x * _WaterTime * (d > 0 ? 1 : -0.5));
                float n = SAMPLE_TEXTURE3D_LOD(_Billows, sampler_Billows, q / _Dense.z, max(log2(step_ * 64 / _Dense.z) - 1, 0)).r;
                if (fine)
                {
                    float3 q2 = float3(s + 0.4 * _WaterTime, h - _Roll.y * 1.5 * _WaterTime, d - _Roll.x * 1.4 * _WaterTime * (d > 0 ? 1 : -0.5));
                    n = lerp(n, SAMPLE_TEXTURE3D_LOD(_Billows, sampler_Billows, q2 / _Roll.z + 0.31, max(log2(step_ * 64 / _Roll.z) - 1, 0)).r, _Roll.w);
                }
                return saturate(body * 1.7 - (1 - n) * _Dense.y);
            }

            float4 March(float3 ro, float3 rd, float3 eyeWS, float3 dirWS, float t0, float t1, float3 Z, float2 pixel)
            {
                int steps = (int)clamp(ceil((t1 - t0) / 0.36), 4, 16);
                float dt = (t1 - t0) / steps;
                float2 block = floor(pixel * 0.5), in_ = floor(pixel) - block * 2;
                float start = 0.25 * frac(52.9829189 * frac(dot(block, float2(0.06711056, 0.00583715)))) + (in_.y > 0.5 ? 0.75 - 0.5 * in_.x : 0.5 * in_.x);
                float t = t0 + dt * start;
                float T = 1, shade = 0, where_ = 0;
                float3 up = normalize(TransformWorldToObjectDir(float3(0, 1, 0)) - Z * 0.5);       // the open sky: up, away from the wall
                [loop] for (int k = 0; k < steps; k++, t += dt)
                {
                    float3 p = ro + rd * t;
                    float c = Cloud(p, true, dt) * smoothstep(0.2, 1.6, t);
                    [branch] if (c > 0.01)
                    {
                        float gone = 1 - exp(-c * _Dense.x * dt);
                        float over = Cloud(p + up * 0.42, false, dt);
                        shade += T * gone * exp(-over * _Dense.w * 3);
                        where_ += T * gone * t;
                        T *= 1 - gone;
                        if (T < 0.03) break;
                    }
                }
                float alpha = 1 - T;
                if (alpha < 0.004) return 0;
                shade /= alpha;
                float3 mid = eyeWS + dirWS * (where_ / alpha);
                // the sun's shadow in it, looked for twice by each of the block's four pixels (frag takes their mean), all eight at
                // heights and sides of their own over a metre and more: light goes round in a cloud, so the tier's shade lies in
                // it, soft, but not the line of a bar of the cage (with four looks the one patch where the cloud rises into the
                // sun, under the rock that throws the water out, stood there as a blotch of dots)
                Light sun = GetMainLight();
                float3 beside = normalize(cross(sun.direction, float3(0, 1, 0)));
                float2 look = in_.x + 2 * in_.y + float2(0, 4), side8 = frac((look * 3 + 1) / 8);
                float2 upBy = (look + 0.5) / 8 * 1.3 - 0.85, sideBy = side8 * 1.1 - 0.48;
                half att = GetMainLight(TransformWorldToShadowCoord(mid + float3(0, upBy.x, 0) + beside * sideBy.x)).shadowAttenuation
                         + GetMainLight(TransformWorldToShadowCoord(mid + float3(0, upBy.y, 0) + beside * sideBy.y)).shadowAttenuation;
                half lit = lerp(0.35, 1.0, att * 0.5);
                half through = pow(saturate(dot(dirWS, sun.direction)), 3) * 0.8;
                // (most of the sun's colour taken out of it: the billows that rise out of the fall's shade stood yellow on its white)
                half3 white = lerp(sun.color, Luminance(sun.color), 0.75);
                half3 col = _FoamColor.rgb * (SampleSH(half3(0, 1, 0)) * 1.1 + white * (0.62 + through) * lit) * lerp(0.62, 1.0, shade);
                col = lerp(Luminance(col).xxx, col, 0.7) * 1.03;            // (in the fall's own tone: RM_Waterfall.shader's _Tone)
                col = MixFog(col, ComputeFogFactor(TransformWorldToHClip(mid).z));
                return float4(col * alpha, alpha);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 eyeWS = _WorldSpaceCameraPos, dirWS = i.positionWS - eyeWS;
                dirWS /= length(dirWS);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) / max(dot(dirWS, -UNITY_MATRIX_V[2].xyz), 0.05);
                float3 ro = TransformWorldToObject(eyeWS), rd = normalize(TransformWorldToObjectDir(dirWS));
                // the ray through the box
                float3 X = float3(_BoxHalf.w, 0, -_BoxAt.w), Z = float3(_BoxAt.w, 0, _BoxHalf.w), at = ro - _BoxAt.xyz;
                float3 o = float3(dot(at, X), at.y, dot(at, Z)), d = float3(dot(rd, X), rd.y, dot(rd, Z));
                d = abs(d) < 1e-5 ? 1e-5 : d;
                float3 a = (-_BoxHalf.xyz - o) / d, b = (_BoxHalf.xyz - o) / d;
                float3 lo = min(a, b), hi = max(a, b);
                float t0 = max(max(lo.x, max(lo.y, lo.z)), 0.1), t1 = min(min(hi.x, min(hi.y, hi.z)), scene);
                float4 seen = 0;
                [branch] if (t1 - t0 > 0.02) seen = March(ro, rd, eyeWS, dirWS, t0, t1, Z, i.positionCS.xy);
                // the four pixels of a block look a quarter of a step apart; each shows their mean - sixty looks for the price
                // of sixteen, or the steps' dither stands on the screen as a mesh (there is no temporal smoothing here)
                float2 side = 1 - 2 * fmod(floor(i.positionCS.xy), 2);
                seen += 0.5 * side.x * ddx_fine(seen);
                seen += 0.5 * side.y * ddy_fine(seen);
                return half4(seen);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
