// The royal kitchen's stock pots (R1097, 2026-12-16; the user, with a Unity picture of the pot - a flat brown disc strewn
// with green, white and orange squares, its picture never moving: "실제 국물 같은 효과를 낼 것"). The soup's surface worked
// out where it is drawn, on the world's x and z from each pot's middle (RoyalKitchenFx sets _Pot0 / _Pot1: the middle and
// the radius of the soup), lit as URP's Lit (Shaders/URP/CFLit.hlsl):
//  - the broth: a golden stock, its colour drifting in slow clouds, darker down the wall (the pot's shadow, depth), a
//    slow swell and fine ripples on it (a lamp's highlight breaks into glints, not one long line);
//  - fat: a few round eyes of it, gathered where the broth is richer, lighter and glassier, each a low dome;
//  - what the boards tip in: leek rings (their layers; sliced at a slant, some come apart), carrot coins (their core)
//    and parsley, afloat or just under, wet with broth, turning with the pot and bobbing;
//  - the simmer: bubbles come up here and there (more over the middle, over the fire), swell, burst and send a small
//    ring out (kept inside the cells looked at: a wider ring was cut off into square patches);
//  - scum at the wall: a broken beige rim of foam, fine bubbles in it;
//  - a board tipped in (_Splash0 / _Splash1: where, how long ago on the devices' clock, how hard): rings run out from
//    where it fell and the broth is churned there for a second.
// Lighting: the pot's walls hide most of the room, so the sky's light and reflection are held back (Occlusion). The sun
// leaks through a hairline crack in the room's shadow map onto the deep-shadowed broth as one bright dotted line: Shade
// takes the sun back out wherever a hand's width around is in shadow.
// The simmer runs on _Now (RoyalKitchenFx: Time.time). 3D noise: _Noise, RoyalKitchenFx's Tex.Noise3 (the fire's).
Shader "ChessFight/VFX/Kitchen Soup"
{
    Properties
    {
        _Noise ("3D noise (tiling; r, g, b independent)", 3D) = "" {}
        _Pot0 ("Pot 1: middle (world) and the soup's radius", Vector) = (0, 0, 0, 3.5)
        _Pot1 ("Pot 2: middle (world) and the soup's radius", Vector) = (0, 0, 0, 3.5)
        _Splash0 ("Pot 1 splash: world x, z, age (s), strength", Vector) = (0, 0, -1, 0)
        _Splash1 ("Pot 2 splash: world x, z, age (s), strength", Vector) = (0, 0, -1, 0)
        _Now ("Time (s)", Float) = 0
        _Boil ("How hard it simmers", Range(0, 2)) = 1
        _Occlusion ("Sky light and reflection let in", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Pot0, _Pot1, _Splash0, _Splash1;
        float _Now, _Boil, _Occlusion;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CFLitVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define CF_SURFACE_NONE
            #include "Assets/Shaders/URP/CFLit.hlsl"

            TEXTURE3D(_Noise); SAMPLER(sampler_Noise);

            half4 N3(float3 p) { return SAMPLE_TEXTURE3D(_Noise, sampler_Noise, p); }

            // Three independent 0..1 values for a whole-numbered cell and a salt (pcg3d, Jarzynski & Olano 2020). A float
            // hash (Hoskins) was tried first: near the pot's middle (cells about 0) its values came out alike cell after
            // cell, and the simmer's bubbles lined up into one bright dotted line from the middle out.
            float3 Hc(float2 c, int salt)
            {
                uint3 v = uint3(int3(int2(c) + 4096, salt));
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
                v ^= v >> 16u;
                v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
                return float3(v) * (1.0 / 4294967296.0);
            }

            float2 Rot(float2 v, float a)
            {
                float c = cos(a), s = sin(a);
                return float2(c * v.x - s * v.y, s * v.x + c * v.y);
            }

            float Sqr(float x) { return x * x; }   // (Sq is Core RP's)

            // colours are picked as sRGB, worked in linear
            half3 Lin(half3 c) { return pow(c, 2.2); }

            half4 Shade(CFLitVaryings i, half3 albedo, half smoothness)
            {
                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = NormalizeNormalPerPixel(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.smoothness = smoothness;
                s.occlusion = _Occlusion;
                s.alpha = 1;
                half4 c = UniversalFragmentPBR(d, s);
                // The sun through a crack in the shadow map: lit here but shadowed a hand's width (12 cm) to every side -
                // take that light back out (only such a thin leak; the sun on the broth in the open stays).
                Light sun = GetMainLight(d.shadowCoord, d.positionWS, d.shadowMask);
                half shut = sun.shadowAttenuation;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float2 o = (k < 2 ? float2(k * 2 - 1, 0) : float2(0, k * 2 - 5)) * .12;
                    shut = min(shut, MainLightRealtimeShadow(TransformWorldToShadowCoord(d.positionWS + float3(o.x, 0, o.y))));
                }
                half leak = sun.shadowAttenuation - shut;
                if (leak > 0)
                {
                    BRDFData b;
                    InitializeBRDFData(s, b);
                    sun.shadowAttenuation = leak;
                    c.rgb = max(c.rgb - LightingPhysicallyBased(b, sun, d.normalWS, d.viewDirectionWS), 0);
                }
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }

            half4 frag(CFLitVaryings i) : SV_Target
            {
                float3 pw = i.positionWS;
                float2 d0 = pw.xz - _Pot0.xz, d1 = pw.xz - _Pot1.xz;
                bool two = dot(d1, d1) < dot(d0, d0);
                float2 q = two ? d1 : d0;                       // metres from the pot's middle
                float R = max(two ? _Pot1.w : _Pot0.w, .5);
                float4 sp = two ? _Splash1 : _Splash0;
                float seed = two ? 37.0 : 0.0;
                int sd = two ? 7919 : 0;
                float t = _Now;
                float rr = length(q) / R;

                // ---- the broth
                float ang = t * .035 + seed;                    // the whole pot turns slowly with the simmer
                float2 qs = Rot(q, ang);
                half4 nb = N3(float3(qs * .16 + seed, t * .018));
                half4 nf = N3(float3(qs * .55 - seed, t * .05));
                half3 albedo = lerp(Lin(half3(.5, .27, .08)), Lin(half3(.78, .5, .17)), saturate((nb.r - .3) * 1.8));
                albedo *= lerp(1.0, .62, smoothstep(.78, 1.0, rr));
                half smooth = .8;
                // a soft swell over the whole surface (height's slope) and fine ripples on it, so a lamp's highlight
                // breaks into glints instead of lying on the broth as one long line
                half4 nr = N3(float3(qs * 2.3 + 11.0, t * .22));
                float2 g = (nf.rg - .5) * .04 + (nr.rg - .5) * .05;

                // ---- fat: round eyes, more where the broth is richer
                {
                    const float cs = .28;
                    float2 f = qs / cs + float2(t * .05, t * .02);
                    float2 c0 = floor(f);
                    half eye = 0;
                    float2 eg = 0;
                    [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 c = c0 + float2(x, y);
                        float3 hh = Hc(c, sd + 1);
                        float2 h = hh.xy;
                        float rad = lerp(.07, .3, h.y * h.y);   // cells
                        float2 o = f - (c + .2 + .6 * h);
                        float dd = length(o);
                        half m = (1 - smoothstep(rad - .035, rad, dd)) * step(hh.z, .12 + .3 * nb.g);
                        if (m > eye) { eye = m; eg = -o / max(rad, 1e-3) * smoothstep(.5, 1.0, dd / rad) * .22; }
                    }
                    albedo = lerp(albedo, albedo * half3(1.25, 1.18, .85) + Lin(half3(.12, .09, .01)), eye * .6);
                    smooth = lerp(smooth, .93, eye);
                    g += Rot(eg, -ang) * eye;
                }

                // ---- leek rings, carrot coins and parsley afloat, turning with the pot and bobbing
                {
                    const float cs = 1.15;
                    float2 f = qs / cs;
                    float2 c0 = floor(f);
                    half best = 0, under = 0;
                    half3 col = 0;
                    float2 ig = 0;
                    [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 c = c0 + float2(x, y);
                        float3 h1 = Hc(c, sd + 2), h2 = Hc(c, sd + 3);
                        float2 h = h1.xy;
                        float kind = h1.z;
                        float2 mid = c + .25 + .5 * h + .05 * float2(sin(t * .6 + h.x * 6.3), cos(t * .5 + h.y * 6.3));
                        float2 o = (f - mid) * cs;              // m
                        float dd = length(o);
                        half m = 0;
                        half3 cc = 0;
                        float2 og = 0;
                        if (kind < .3)                          // a leek ring: its layers, green outside, pale within
                        {
                            // sliced at a slant (an oval, turned any way), some come apart (an arc left)
                            float2 oe = Rot(o, h.x * 6.283 + t * .1 * (h.y - .5));
                            oe.x /= lerp(1.0, 1.45, h2.x);
                            dd = length(oe);
                            float ro = lerp(.16, .32, h.x * h.x), ri = ro * lerp(.4, .6, h.y);
                            m = (1 - smoothstep(ro - .025, ro, dd)) * smoothstep(ri - .02, ri + .01, dd);
                            float layer = saturate((dd - ri) / (ro - ri));
                            float lines = abs(frac(layer * 3.0) - .5);
                            cc = lerp(Lin(half3(.85, .88, .64)), Lin(half3(.42, .6, .2)), smoothstep(.55, 1.0, layer));
                            cc *= lerp(.8, 1.0, smoothstep(.0, .2, lines));
                            float arc = h2.y;
                            if (arc < .35) m *= smoothstep(-.02, .02, oe.y + (arc - .17) * ro * 3.0);
                            og = -o / max(dd, 1e-3) * (smoothstep(.7, 1.0, layer) - smoothstep(.0, .3, layer)) * .35;
                        }
                        else if (kind < .5)                     // a carrot coin: its paler core, a darker skin
                        {
                            float rc = lerp(.12, .21, h.x), k = dd / rc;
                            m = 1 - smoothstep(rc - .02, rc, dd);
                            cc = lerp(Lin(half3(.9, .4, .07)), Lin(half3(.97, .6, .22)), (1 - smoothstep(.35, .55, k)) * .7);
                            cc *= lerp(1.0, .75, smoothstep(.8, 1.0, k));
                            og = -o / max(dd, 1e-3) * smoothstep(.65, 1.0, k) * .35;
                        }
                        else if (kind < .62)                    // a parsley leaf
                        {
                            float a = atan2(o.y, o.x);
                            float rl = lerp(.07, .11, h.x) * (1 + .3 * sin(a * 5 + h.y * 6.3));
                            m = 1 - smoothstep(rl - .015, rl, dd);
                            cc = Lin(half3(.16, .33, .08));
                        }
                        if (m > best)
                        {
                            best = m;
                            col = cc;
                            ig = og;
                            under = h2.z * .8;  // many ride just under the surface, dimmed by the broth
                        }
                    }
                    half3 seen = lerp(col * lerp(half3(1, 1, 1), albedo * 2.2, .25), albedo * 1.1, under);   // wet: a little broth over them
                    albedo = lerp(albedo, seen, best);
                    smooth = lerp(smooth, lerp(.62, .88, under), best);
                    g += Rot(ig, -ang) * best * (1 - under);
                }

                // ---- scum at the wall: a broken rim of foam, fine bubbles in it
                {
                    float edge = smoothstep(.84, .97, rr + (nf.b - .5) * .12);
                    half patch = smoothstep(.3, .62, N3(float3(qs * .9 + 5.3, t * .03)).r);
                    half foam = edge * lerp(.4, 1.0, patch);
                    float2 f = qs / .07;
                    float2 h = Hc(floor(f), sd + 4).xy;
                    float dd = length(frac(f) - .5 - (h - .5) * .5);
                    half bub = (1 - smoothstep(.16, .3, dd)) * saturate(1.5 - fwidth(f.x) * 2.0);
                    albedo = lerp(albedo, Lin(half3(.84, .74, .55)) * lerp(1.0, .75, bub), foam * .9);
                    smooth = lerp(smooth, .5, foam);
                }

                // ---- the simmer: bubbles swell, burst and send a ring out (fixed to the pot: the fire is under it)
                {
                    const float cs = .5;
                    float2 f = q / cs;
                    float2 c0 = floor(f);
                    half dome = 0;
                    float2 bg = 0, dg = 0;
                    [unroll] for (int y = -1; y <= 1; y++)
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 c = c0 + float2(x, y);
                        float2 h = Hc(c, sd + 5).xy;
                        float rate = _Boil * (.4 + .6 * saturate(1.0 - length((c + .5) * cs) / R));
                        float period = lerp(1.1, 2.4, h.x);
                        float k = t / period + h.y;
                        float u = frac(k);
                        float3 hk = Hc(c, sd + 16 + (int)floor(k) * 8);   // a new spot (and maybe none) each time
                        float2 mid = c + .2 + .6 * hk.xy;
                        float live = step(hk.z, rate);
                        float2 o = (f - mid) * cs;
                        float dd = length(o);
                        float br = lerp(.05, .11, h.y);
                        if (u < .5)                             // swelling
                        {
                            float rb = br * smoothstep(0, .5, u) + 1e-3;
                            half m = (1 - smoothstep(rb * .8, rb, dd)) * live;
                            if (m > dome) { dome = m; dg = -o * (.7 * br / (rb * rb)); }
                        }
                        else                                    // burst: a ring runs out and fades
                        {
                            float a = (u - .5) / .5;
                            // the ring stays inside the 3 x 3 cells looked at (a wider one was cut off square)
                            float ring = br + a * .2, s = .03;
                            float w = exp(-Sqr((dd - ring) / s)) * Sqr(1 - a) * .0045 * live;
                            bg += o / max(dd, 1e-3) * (-2 * (dd - ring) / (s * s)) * w;
                        }
                    }
                    g += bg + dg * dome;
                    albedo *= 1 + dome * .15;
                    smooth = lerp(smooth, .98, dome);
                }

                // ---- a board tipped in: rings run out from where it fell, the broth churned there for a second
                {
                    float age = sp.z;
                    if (age > 0 && age < 3.5 && sp.w > 0)
                    {
                        float2 o = pw.xz - sp.xy;
                        float dd = length(o);
                        float k = dd - (.3 + age * 2.4);
                        float env = exp(-Sqr(k / .8)) * exp(-age * 1.0) * sp.w;
                        float dw = (11.0 * cos(k * 11.0) - 2.0 * k / .64 * sin(k * 11.0)) * env;
                        g += o / max(dd, 1e-3) * dw * .03;
                        half churn = (1 - smoothstep(.3, 1.8, dd)) * saturate(1 - age / 1.4) * sp.w;
                        albedo = lerp(albedo, Lin(half3(.82, .68, .46)), churn * .65 * smoothstep(.35, .7, nf.b));
                        smooth = lerp(smooth, .7, churn * .5);
                    }
                }

                i.normalWS = normalize(float3(-g.x, 1.0, -g.y));
                return Shade(i, albedo, smooth);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex CFShadowVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }
    }
}
