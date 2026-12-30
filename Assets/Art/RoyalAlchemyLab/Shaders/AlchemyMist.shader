// Royal alchemy lab (R1122): the smoke that lies on the hall's floor (2026-12-29, the user: "바닥에 색 별로 연기가 깔리는 거랑 맞닿는
// 구역에 조화를 이루는 색"): white in the west, gold in the east, green in the north, a third colour of both where two of them run into each
// other (AlchemyZone.hlsl), and dark by the entry's wall (concept C). One flat ring lies at the smoke's top; the ray through each of its
// pixels is followed down to the floor or whatever stands on it (_Steps looks), through billows that one picture (AL_Smoke, al_mineral.py)
// carries along: round the still, the other way round the two towers. The picture is carried twice, half a turn apart, each
// drawn anew while the other shows. Everything by _AlchemyClock.
Shader "ChessFight/AlchemyMist"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Dense ("How thick (1/m)", Float) = 1.1
        _Cover ("How much of the floor it covers", Range(0, 1)) = .62
        _Steps ("Looks along a ray", Float) = 6
        [HideInInspector] _Slab ("the floor, the smoke's top (m)", Vector) = (-9, -7.1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mist"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AlchemyZone.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST, _Slab;
            float _Dense, _Cover, _Steps;
            CBUFFER_END
            struct Varyings { float4 at : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings vert(float4 at : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(at.xyz);
                o.at = TransformWorldToHClip(o.world);
                return o;
            }

            float2 Round(float2 p, float2 c, float r0, float wide)
            {
                float2 d = p - c;
                float r = max(length(d), 1.0), k = (r - r0) / wide;
                return float2(-d.y, d.x) / r * exp(-k * k);
            }

            half4 frag(Varyings i) : SV_Target
            {
                const float Turn = 12.0;                        // s: a twentieth of the clock's 240
                float3 eye = mul(_AlchemyHall, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 dirWS = i.world - _WorldSpaceCameraPos;
                float reach = length(dirWS);
                dirWS /= reach;
                float3 ray = mul((float3x3)_AlchemyHall, dirWS);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams) / max(dot(dirWS, -UNITY_MATRIX_V[2].xyz), .05);
                float t0 = eye.y > _Slab.y ? reach : .1;
                float t1 = min(ray.y < -1e-4 ? (_Slab.x - eye.y) / ray.y : reach, scene);
                t1 = max(t1, t0 + .001);

                float2 mid = (eye + ray * (t0 + min(t1 - t0, 9.0) * .5)).xz;
                float far_ = length(mid);
                // where it lies: thick along the walls and the towers, thin over the emblem and by the still
                float sign_ = 1 - smoothstep(13.0, 20.0, length(mid - float2(0, -21)));
                float side = smoothstep(-34.0, -14.0, mid.y);
                float much = _Cover * (1 - .42 * sign_) * lerp(smoothstep(20.0, 33.0, far_) * .95, 1.0, side) * (.80 + .35 * smoothstep(22.0, 36.0, far_));
                float2 v = 1.25 * Round(mid, float2(0, 6), 15.0, 9.0) - 1.3 * Round(mid, float2(-29, 10), 9.5, 4.5) - 1.3 * Round(mid, float2(29, 2), 9.5, 4.5)
                         + .7 * smoothstep(20.0, 34.0, far_) * float2(-mid.y, mid.x) / max(far_, 1.0) + float2(.16, .22);
                // the still draws it in: round its foot the smoke is always a slow whirl, drawn out into threads, and a faster and denser one for every charge
                float2 from = mid - float2(0, 6);
                float off = max(length(from), 1.0), near_ = (off - 14.5) / 5.0;
                v -= from / off * 1.15 * exp(-near_ * near_);
                float pull = 0;
                [unroll] for (int c_ = 0; c_ < 3; c_++)
                {
                    float left_ = _AlchemyCharges[c_].x;
                    pull = max(pull, smoothstep(11.0, 9.6, left_) * smoothstep(6.2, 7.8, left_));
                }
                // arms of a whirl: the picture laid along spirals (turns round the still, the logarithm of how far out), run inwards
                // (where the ray meets the smoke's middle, whatever stands before it: the threads run on behind the legs)
                from = (eye + ray * clamp((_Slab.x + .8 - eye.y) / min(ray.y, -.03), 0, 90)).xz - float2(0, 6);
                off = max(length(from), 1.0);
                float whirl = smoothstep(9.0, 12.5, off) * (1 - smoothstep(16.0, 26.0, off)) * (.46 + .24 * pull);
                much *= smoothstep(9.6, 13.2, length(mid - float2(0, 6)));            // drunk dry close by it
                float turn_ = atan2(from.y, from.x) * .15915494, deep = log(off / 10.0), arm = turn_ + .62 * deep - _AlchemyClock * 6.0 / 240.0, in__ = _AlchemyClock * 33.0 / 240.0;
                float see = max(log2(reach * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) * 512.0 / 9.0), 0);
                float thread = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, float2(arm * 5.0, deep * .9 + in__), see + .5).r * .74
                             + SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, float2(arm * 9.0, deep * 1.6 + in__ + .4), see + 1.5).b * .32;
                thread = saturate((thread - .20) * 1.22);
                much += (.10 * pull - .08) * whirl;
                float beat = _AlchemyClock / Turn, f0 = frac(beat), f1 = frac(beat + .5);
                float2 jump0 = fmod(floor(beat), 20.0) * float2(.37, .61), jump1 = fmod(floor(beat + .5), 20.0) * float2(.53, .29) + .5;
                float2 run0 = v * Turn * (f0 - .5), run1 = v * Turn * (f1 - .5);
                float swap = abs(2 * f0 - 1);
                float2 fine = _AlchemyClock / 240.0 * float2(26, -19);

                int steps = (int)_Steps;
                float dt = (t1 - t0) / steps;
                // the four pixels of a block look a quarter of a step apart; each shows their mean (RM_SprayCloud.shader's way)
                float2 pixel = floor(i.at.xy), block = floor(pixel * .5), in_ = pixel - block * 2;
                float t = t0 + dt * (.25 * frac(52.9829189 * frac(dot(block, float2(.06711056, .00583715)))) + (in_.y > .5 ? .75 - .5 * in_.x : .5 * in_.x));
                float per = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) * 512.0;      // texels a metre of picture, a metre away
                float left = 1, high = 0, told = 0, where_ = 0;
                [loop] for (int k = 0; k < steps; k++, t += dt)
                {
                    float3 p = eye + ray * t;
                    float h = saturate((p.y - _Slab.x) / (_Slab.y - _Slab.x));
                    float lod = max(log2(t * per / 19.0), 0);
                    // higher up another cloud than at the floor: one cloud all the way up is columns, one pushed aside with height is slanted ones, and either draws streaks
                    float2 a2 = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, (p.xz - run0) / 19.0 + jump0, lod).rg;
                    float2 b2 = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, (p.xz - run1) / 19.0 + jump1, lod).gr;
                    float a = lerp(a2.x, a2.y, h), b = lerp(b2.x, b2.y, h);
                    float2 c2 = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, (p.xz - .35 * (run0 * (1 - swap) + run1 * swap)) / 9.0 + fine, lod + 1.0).ba;
                    float c = lerp(c2.x, c2.y, h);
                    float n = lerp(lerp(a, b, swap) * .72 + c * .34 - .03, thread * .92 + .10 * (c - .5), whirl);
                    // thickest on the floor, its top uneven: only where the cloud is dense does it stand up
                    float d = (saturate((n - (1 - much)) * 2.3 + .10) + .07 * much) * saturate((n * 1.5 + .20 - h) * 1.7);
                    float gone = 1 - exp(-d * _Dense * dt);
                    high += left * gone * saturate(.12 + .52 * h + 1.1 * (n - .5) + .7 * (c - .5));
                    told += left * gone * n;
                    where_ += left * gone * t;
                    left *= 1 - gone;
                }
                float cover = 1 - left;
                half4 seen = 0;
                [branch] if (cover > .004)
                {
                    high /= cover; told /= cover; where_ /= cover;
                    float3 at = eye + ray * where_;
                    // tongues of one colour reach into the next; between them the colour of both
                    float2 q = at.xz + (told - .5) * float2(17, -15);
                    half north = smoothstep(4.0, 27.0, q.y), sides = smoothstep(-32.0, -15.0, q.y) * (1 - north), east = smoothstep(-11.0, 11.0, q.x) * sides;
                    half3 amounts = half3(sides - east, east, north);
                    half3 deep = AlchemyMix(amounts, half3(.26, .31, .44), half3(.46, .17, .018), half3(.008, .19, .10), half3(.04, .30, .33), half3(.16, .25, .03), half3(.40, .27, .19));
                    half3 pale = AlchemyMix(amounts, half3(.93, .97, 1.0), half3(1.0, .69, .24), half3(.22, .90, .55), half3(.52, 1.0, .92), half3(.82, .96, .36), half3(1.0, .90, .70));
                    half lit = amounts.x + amounts.y + amounts.z;
                    half3 c = lerp(lerp(half3(.030, .024, .040), deep, lit), lerp(half3(.17, .145, .20), pale, lit), high);
                    float fog = ComputeFogFactor(mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + dirWS * where_, 1)).z);
                    seen = half4(MixFog(c, fog) * cover, cover);
                }
                float2 beside = 1 - 2 * in_;
                seen += .5 * beside.x * ddx_fine(seen);
                seen += .5 * beside.y * ddy_fine(seen);
                return seen;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
