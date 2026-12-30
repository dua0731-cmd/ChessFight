// Royal alchemy lab (R1122): a pot still boils over (2026-12-29): a froth of molten gold out of its mouth, down its belly and over the tower's
// top, a rolling front as far out as the pot throws (3.2 m), over the edge where the top ends. Position = the pot's foot; uv0 = from its
// mouth (0) to the front (1), round it, which pot, a chance; uv1 = the tower's middle (x, z) and its edge (m).
// _AlchemyPots: how far out (m), how high, how much covers, s since it boiled (RoyalAlchemyLabDressing.Devices.cs).
Shader "ChessFight/AlchemyBoil"
{
    Properties { _Glow ("Light of its own", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+4" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Boil"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _AlchemyPots[3];
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings { float4 at : SV_POSITION; float3 normal : TEXCOORD0; float3 eye : TEXCOORD1; float4 own : TEXCOORD2; float4 where_ : TEXCOORD3; };
            float2 Hash2(float2 p) { float3 q = frac(float3(p.xyx) * float3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(c).x, Hash2(c + float2(1, 0)).x, f.x), lerp(Hash2(c + float2(0, 1)).x, Hash2(c + float2(1, 1)).x, f.x), f.y);
            }
            // (the hit test reads this shape too, without the bubbles: RoyalAlchemyLabTimes.FoamHeight - change both together)
            float3 Skin(float k, float turn, float4 s, float3 foot, float3 tower, float seed)
            {
                float3 out_ = float3(cos(turn), 0, sin(turn));
                float r, y, edge = 1;
                if (k < .22) { float q = k / .22; r = .90 + .66 * sqrt(q); y = lerp(1.92, .74, q * q); }
                else
                {
                    // towards the rim it runs on over the edge (RoyalAlchemyLabTimes.FoamStretch; tower.z is .12 m inside it)
                    float2 pot = foot.xz - tower.xy;
                    float along = dot(pot, out_.xz), rim = tower.z + .12, far = sqrt(max(along * along + rim * rim - dot(pot, pot), 0)) - along;
                    float stretch = 1 + (max(1, (far + .25) / 3.2) - 1) * smoothstep(.26, .71, along / max(length(pot), .001));
                    float q = (k - .22) / .78, reach = max(s.x * stretch * (1 - .05 * Noise(float2(turn * 3.0 + seed * 9.0, s.w * 2.0))), 1.60);
                    r = lerp(1.56, reach, q);
                    edge = sqrt(saturate(1 - pow(q, 9.0)));
                    y = .74 * pow(1 - q, 1.6) + .40 + .32 * exp(-pow((q - .84) / .13, 2));
                }
                float2 p = out_.xz * r;
                y += (.34 * (Noise(p * 1.9 + float2(s.w * 1.7, seed * 31.0)) - .5) + .18 * (Noise(p * 4.3 - s.w * 2.3) - .5));
                float3 at = float3(foot.x + p.x, 0, foot.z + p.y);
                float out_r = distance(at.xz, tower.xy), lip = tower.z + .12;   // the top's rim: a metal ring flush with the walk
                float high = max(max(y, .05) * edge * s.y, .08 * s.y * smoothstep(lip - .45, lip - .15, out_r));   // over it, not through it
                at.y = foot.y + high - max(out_r - lip, 0) * 2.2;                                          // past the edge it hangs down
                return at;
            }
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float4 s = _AlchemyPots[(int)(v.a.z + .5)];
                if (s.z <= .01) { o.at = float4(2, 2, 2, 1); return o; }
                float seed = v.a.z * .37;
                float3 p = Skin(v.a.x, v.a.y, s, v.at.xyz, v.b.xyz, seed);
                float3 a = Skin(min(v.a.x + .02, 1), v.a.y, s, v.at.xyz, v.b.xyz, seed) - Skin(max(v.a.x - .02, 0), v.a.y, s, v.at.xyz, v.b.xyz, seed);
                float3 b = Skin(v.a.x, v.a.y + .05, s, v.at.xyz, v.b.xyz, seed) - Skin(v.a.x, v.a.y - .05, s, v.at.xyz, v.b.xyz, seed);
                float3 n = normalize(cross(b, a) + float3(0, 1e-4, 0)), world = TransformObjectToWorld(p);
                o.at = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(n.y < -.2 ? -n : n);
                o.eye = _WorldSpaceCameraPos - world;
                o.own = float4(v.a.x, s.w, s.z, ComputeFogFactor(o.at.z));
                o.where_ = float4(p - v.at.xyz, s.y);
                return o;
            }
            // The nearest bubble: out of its middle (xy), how much of it (z), its chance (w); they swell and burst.
            float4 Bubble(float2 p, float t)
            {
                float2 c = floor(p);
                float4 best = float4(0, 0, 0, 0);
                [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = c + float2(x, y), h = Hash2(g);
                    float life = frac(t * (.7 + h.x * .9) + h.y), r = (.30 + .32 * h.x) * smoothstep(0.0, .55, life) * step(life, .93);
                    float2 d = p - (g + .25 + .5 * h);
                    float in_ = 1 - length(d) / max(r, 1e-3);
                    if (in_ > best.z) best = float4(d / max(r, 1e-3), in_, h.x);
                }
                return best;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 v = normalize(i.eye), n = normalize(i.normal);
                float2 p = i.where_.xz + normalize(i.where_.xz + 1e-3) * i.where_.y * -.8;                   // down a steep side as on the flat
                p -= normalize(i.where_.xz + 1e-3) * i.own.y * .9;                                         // it runs outwards
                float4 a = Bubble(p * 3.1, i.own.y), b = Bubble(p * 7.3 + 5.0, i.own.y * 1.3);
                float4 q = a.z > .02 ? a : b;
                half round_ = saturate(q.z * 3.0);
                n = normalize(n + half3(q.x, 0, q.y) * round_ * .75);
                half facing = saturate(dot(n, v)), sun = saturate(dot(n, _MainLightPosition.xyz));
                half rim = smoothstep(.34, .04, q.z) * step(.02, q.z);                                          // a bubble: clear in its middle, bright round it
                half froth = saturate(rim * .75 + .60 * smoothstep(.55, .78, Noise(p * 2.2)) + .55 * smoothstep(.74, .97, i.own.x) + .5 * smoothstep(.20, .10, i.own.x));
                half3 brew = lerp(half3(.46, .11, .005), half3(.95, .40, .035), facing), cream = half3(1.0, .74, .36);
                half3 c = lerp(brew, cream, froth) * (.20 + .55 * sun * _MainLightColor.rgb + .22 * saturate(n.y));
                half3 h = normalize(v + _MainLightPosition.xyz);
                c += pow(saturate(dot(n, h)), 60) * .9 * _MainLightColor.rgb;
                c += brew * ((1 - froth * .8) * (.42 + .30 * facing) * smoothstep(.05, .6, i.where_.w)) * _Glow;                 // hot while it is thick
                half cover = i.own.z * smoothstep(1.0, .97, i.own.x);
                return half4(MixFog(c, i.own.w) * cover, cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
