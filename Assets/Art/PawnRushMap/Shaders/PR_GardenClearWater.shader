// Royal garden water (R278 clear water; R279 boats/falls; R280 Gerstner swell; R281 승규 11-01: "no white where
// things meet the water, a livelier, calculated boat interaction, cleaner and fresher blue"; R283 승규 11-02: "more
// alive and bluer, waves that spread harder, falls that meet the water naturally, boats that rock and push waves";
// R284 승규 11-02: colour E from the mockup (one bright blue, no turquoise crests: they read as a second colour),
// a stronger boat interaction).
// See-through: the opaque scene behind the surface is refracted through the waves and tinted by how much water lies
// in front of it (scene depth minus surface depth, plus a body depth so the shallow moat still reads as blue water
// and not as a tinted floor), so it turns deeper blue with depth; light through the crests makes them a lighter blue.
// Very shallow water (the 3 cm tanks) uses PR_GardenWaterShallow: the same shader with a swell of millimetres, so the
// floor never pokes through in the troughs.
// The swell is four Gerstner waves from one heading whose speeds follow the finite-depth dispersion relation
// w^2 = g k tanh(k h); vertices move with them and every pixel takes their exact normal.
// Everything that meets the water only bends or tints its surface (no white foam): GardenWaterInteraction sets
// global arrays for
//  - boats: a Kelvin wake (transverse and divergent crests inside the 19.47 degree wedge, wavelength 2 pi U^2 / g
//    for the boat's speed U), bow and stern waves round the hull, rings that grow with its bobbing and rolling,
//    and water heaped against the hull, lit through like a crest;
//  - waterfall landing lines: churned, bubbly water (a lighter blue, rougher, more refraction) that fades out
//    over a metre or two, and rings leaving them at the dispersion speed;
//  - bobbing platforms: rings leaving them at the dispersion speed.
// With no script (other scenes) the counts are 0 and nothing changes. Needs the URP depth and opaque textures.
Shader "ChessFight/Pawn Rush Garden Clear Water"
{
    Properties
    {
        _ShallowColor ("Shallow tint", Color) = (0.75, 0.92, 1.0, 1)
        _DeepColor ("Deep colour", Color) = (0.08, 0.42, 0.72, 1)
        _Clarity ("Clear depth (m)", Float) = 1.8
        _BodyDepth ("Extra colour depth (m)", Float) = 1.3
        _CrestColor ("Light through the crests", Color) = (0.30, 0.62, 0.92, 1)
        _ChurnColor ("Churned water at the falls", Color) = (0.66, 0.86, 1.0, 1)
        _ChurnReach ("Churn reach (m)", Float) = 1.6
        _SkyColor ("Sky tint", Color) = (0.70, 0.86, 1.0, 1)
        [Normal] _WaveMap ("Wave normals", 2D) = "bump" {}
        _WaveScale ("Wave size (per metre)", Float) = 0.15
        _WaveStrength ("Wave strength", Range(0, 2)) = 0.55
        _WaveSpeed ("Wave speed", Float) = 0.06
        _DetailScale ("Ripple size (per metre)", Float) = 0.85
        _DetailStrength ("Ripple strength", Range(0, 2)) = 0.28
        _WaveHeight ("Swell height (m)", Float) = 0.065
        _WaveLength ("Main wavelength (m)", Float) = 10
        _WaveHeading ("Swell heading (deg, from +x toward +z)", Float) = 75
        _WaterDepth ("Water depth for wave speed (m)", Float) = 0.6
        _Choppiness ("Gerstner steepness", Range(0, 1)) = 0.6
        _RippleHeight ("Ring ripple height (m)", Float) = 0.035
        _WakeHeight ("Boat wave height (m)", Float) = 0.13
        _BoatRingHeight ("Rings off a rocking boat (m)", Float) = 0.045
        _BoatGlow ("Light through the water piled at a hull", Range(0, 1)) = 0.35
        _Refraction ("Refraction", Range(0, 0.2)) = 0.04
        _Reflection ("Reflection", Range(0, 1)) = 0.7
        _FresnelPower ("Fresnel power", Range(1, 8)) = 5
        _Glint ("Sun glint", Range(0, 12)) = 7
        _GlintSharpness ("Glint sharpness", Range(16, 2048)) = 900
        _Sparkle ("Sparkle", Range(0, 4)) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        // The scene behind is sampled and blended here, so the result is written as is; writing depth hides the
        // underwater part of anything transparent drawn later (the waterfalls' feet, queued after the water).
        Blend One Zero
        ZWrite On
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            // 12-04: the strip of pool water over a weir's crest (RoyalWaterGardenBuilder.CrestWater turns it on in its own
            // copy of the pool's material). Its UV1.x scales the swell, 1 where it joins the pool and 0 at the brink: the
            // water is pinned there, and the nappe starting at the brink does not move with the swell. Every other water
            // is drawn without it, as before.
            #pragma multi_compile_local _ _CREST_STRIP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _CrestColor, _ChurnColor, _SkyColor;
                float4 _WaveMap_ST;
                float _Clarity, _BodyDepth, _ChurnReach;
                float _WaveScale, _WaveStrength, _WaveSpeed, _DetailScale, _DetailStrength;
                float _WaveHeight, _WaveLength, _WaveHeading, _WaterDepth, _Choppiness, _RippleHeight, _WakeHeight;
                float _BoatRingHeight, _BoatGlow;
                float _Refraction, _Reflection, _FresnelPower;
                float _Glint, _GlintSharpness, _Sparkle;
            CBUFFER_END

            // R482: the v31 garden's boats (GardenBoatWater, its Max); renamed from R287's three-long _GardenHull*
            // (the old Blender garden's GardenWaterInteraction) because Unity keeps a global array's first size for the
            // editor session. R486: twelve - the reservoir's eight and the lake's three (GardenLakeBoat) - so renamed
            // again from R482's eight-long _GardenHulls*.
            float4 _GardenBoatHulls[12];       // world x, waterline y, z, speed (m/s)
            float4 _GardenBoatHullsAxis[12];   // heading xz, half length, half width (0: no hull)
            float4 _GardenBoatHullsInfo[12];   // x: vertical speed (m/s), y: roll + pitch rate (rad/s)
            float _GardenBoatHullsCount;
            float4 _GardenLanding[24];    // landing line: start xz, end xz
            float4 _GardenLandingInfo[24];// x: water height, y: strength
            float _GardenLandingCount;
            float4 _GardenBobber[8];      // world xyz of a bobbing platform, radius
            float4 _GardenBobberInfo[8];  // x: vertical speed (m/s), y: water height
            float _GardenBobberCount;
            // R442, R444: the splashes and the rings of the drops falling back (GardenSplashFx): world xz, start (_Time.y),
            // strength; the info: its pool's height, its wavelengths' scale, how much it churns. 16 long (renamed from
            // R442's 8-long _GardenSplash*: Unity keeps a global array's first size for the editor session).
            float4 _GardenSplashes[16];
            float4 _GardenSplashesInfo[16];
            float _GardenSplashesCount;

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL;
                #if defined(_CREST_STRIP)
                    float2 swell : TEXCOORD1;
                #endif
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            // Angular frequency of a wave of wavenumber k on water of the given depth (finite-depth dispersion).
            float Omega(float k) { return sqrt(9.81 * k * tanh(k * _WaterDepth)); }

            // Four Gerstner waves from one heading: x heading offset (deg), y wavelength and z height (fractions of
            // the main wave), w phase. Returns the displacement at p (world xz); `normal` is the exact surface normal.
            float3 Gerstner(float2 p, out float3 normal)
            {
                static const float4 waves[4] = { float4(0, 1.0, 1.0, 0.0), float4(23, 0.62, 0.55, 1.7),
                                                 float4(-29, 0.41, 0.33, 4.1), float4(48, 0.26, 0.18, 2.6) };
                float3 offset = 0;
                float sx = 0, sz = 0, sy = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float a = radians(_WaveHeading + waves[k].x);
                    float2 d = float2(cos(a), sin(a));
                    float kk = 6.2831853 / max(_WaveLength * waves[k].y, 0.1);
                    float A = _WaveHeight * waves[k].z;
                    float Q = _Choppiness / max(kk * A * 4, 1e-4);
                    float f = kk * dot(d, p) - Omega(kk) * _Time.y + waves[k].w;
                    float c = cos(f), s = sin(f);
                    offset.xz += Q * A * d * c;
                    offset.y += A * s;
                    sx += d.x * kk * A * c;
                    sz += d.y * kk * A * c;
                    sy += Q * kk * A * s;
                }
                normal = normalize(float3(-sx, 1 - sy, -sz));
                return offset;
            }

            // Rings of wavelength `len` leaving a source at distance r (m) at the dispersion speed: d(height)/dr.
            float RingSlope(float r, float len, float height, float reach)
            {
                float k = 6.2831853 / len;
                float f = k * r - Omega(k) * _Time.y;
                return height * exp(-r / reach) * (k * cos(f) - sin(f) / reach);
            }

            // Height of one boat's waves at p; `near` (0..1) is how much water is pushed up against the hull here.
            float BoatWaves(float2 p, float4 boat, float4 axis, float4 info, out float near)
            {
                float2 f = normalize(axis.xy), side = float2(-f.y, f.x);
                float2 r = p - boat.xz;
                float along = dot(r, f), across = dot(r, side);
                float hl = axis.z, hw = axis.w;
                float U = max(boat.w, 0.0);
                float pace = saturate(U / 1.6);
                // The wave that keeps pace with the boat: lambda = 2 pi U^2 / g (no shorter than 0.5 m, so a slow boat
                // does not shimmer).
                float k0 = min(9.81 / max(U * U, 0.05), 12.0);
                float e = length(float2(along / hl, across / hw));
                float rim = max(e - 1.0, 0) * hw;          // metres out from the hull
                float h = 0;
                // Bow wave ahead, a trough along the sides, a stern wave behind (R284: wider, so it reads from the
                // quay).
                float shell = exp(-(rim * rim) / 0.9);
                float bow = saturate(along / hl), stern = saturate(-along / hl);
                h += _WakeHeight * pace * shell * (1.3 * bow * bow - 0.5 * (1 - bow - stern) + 0.7 * stern * stern);
                // Kelvin wake behind the stern: transverse crests across the track and divergent crests on the arms.
                float x = -along - hl * 0.7;
                if (x > 0)
                {
                    float y = abs(across);
                    float wedge = x * 0.3536 + hw * 0.6;   // tan 19.47 degrees
                    float inside = saturate(1 - y / wedge);
                    float fade = _WakeHeight * pace * pace / sqrt(1 + x / 4.0);   // grows with speed squared
                    h += fade * 0.8 * inside * cos(k0 * x);
                    float off = (y - wedge) / (0.3 + 0.06 * x);
                    float arm = exp(-off * off);
                    h += fade * 1.2 * arm * cos(k0 * 2.2 * (0.94 * y + 0.34 * x));
                }
                // Rings leave the hull: always a little, and much more while it heaves and rocks; R284: their own
                // height and a longer reach, so they spread further across the reservoir.
                float stir = 0.6 + 14.0 * abs(info.x) + 6.0 * abs(info.y);
                float rk = 6.2831853 / 1.3, rk2 = 6.2831853 / 2.8;
                h += _BoatRingHeight * stir * exp(-rim / 7.0) * (0.6 * sin(rk * rim - Omega(rk) * _Time.y)
                                                                + 0.4 * sin(rk2 * rim - Omega(rk2) * _Time.y + 1.3));
                // Water heaped against the hull: more while the boat moves, heaves or rocks.
                near = saturate(exp(-rim / 0.9) * (0.35 + 0.2 * stir + 0.8 * pace));
                return h;
            }

            // R442: the rings off a splash `age` s old at distance r (m): a packet of waves of length `len` leaving at its
            // group speed (half the phase speed on deep water), as wide as it has spread, weaker as it spreads (1 / sqrt r)
            // and dying away (e-folding 1.6 s). d(height)/dr.
            float SplashRing(float r, float age, float len, float height)
            {
                float k = 6.2831853 / len;
                float w = Omega(k);
                float front = 0.5 * w / k * age;
                float width = 0.35 + 0.5 * age;
                float x = (r - front) / width;
                return height * exp(-x * x) * exp(-age / 1.6) / sqrt(1 + r) * k * cos(k * r - w * age);
            }

            // Extra surface slope from the waterfalls, the platforms and the boats at world point (p.xz, height y);
            // `landing` is the distance (m) to the nearest landing line at this height (large when there is none);
            // `hull` (0..1) is the water heaped against a boat.
            float2 Interaction(float2 p, float y, out float landing, out float hull)
            {
                float2 slope = 0;
                landing = 1e4;
                hull = 0;
                [loop] for (int k = 0; k < 24; k++)
                {
                    if (k >= (int)_GardenLandingCount) break;
                    // R440: the garden's pools are 0.85 m apart or more (R441: lake -0.55, moat -1.9): a landing stirs only its own pool.
                    if (abs(y - _GardenLandingInfo[k].x) > 0.3) continue;
                    float2 a = _GardenLanding[k].xy, ab = _GardenLanding[k].zw - a;
                    float h = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-4));
                    float2 q = p - (a + ab * h);
                    float d = length(q);
                    landing = min(landing, d);
                    // Short rings from the impact over longer ones that carry far, both at the dispersion speed.
                    float s = RingSlope(d, 0.9, 0.018, 2.5) + RingSlope(d, 2.4, 0.03, 6.0);
                    slope -= q / max(d, 1e-3) * s * _GardenLandingInfo[k].y;
                }
                [loop] for (int m = 0; m < 8; m++)
                {
                    if (m >= (int)_GardenBobberCount) break;
                    if (abs(y - _GardenBobberInfo[m].y) > 1.0) continue;
                    float2 q = p - _GardenBobber[m].xz;
                    float dist = length(q);
                    float r = max(dist - _GardenBobber[m].w, 0);
                    float stir = 0.25 + saturate(abs(_GardenBobberInfo[m].x) / 0.35);
                    slope -= q / max(dist, 1e-3) * RingSlope(r, 1.6, _RippleHeight * stir, 5.0);
                }
                // R442: a piece's splash - short and long rings leaving it, and for about a second the churned patch the
                // cavity leaves (through `landing`, so it reads as the falls' churn: a lighter blue, never white).
                // R444: and the small rings where its drops fall back in (shorter waves, no churn); none quite round -
                // three lobes stronger and weaker at a turn of its own.
                [loop] for (int s = 0; s < 16; s++)
                {
                    if (s >= (int)_GardenSplashesCount) break;
                    float4 si = _GardenSplashesInfo[s];
                    if (abs(y - si.x) > 0.3) continue;
                    float4 sp = _GardenSplashes[s];
                    float age = _Time.y - sp.z;
                    if (age < 0 || age > 5) continue;
                    float2 q = p - sp.xy;
                    float d = length(q);
                    float turn = d > 1e-4 ? atan2(q.y, q.x) : 0;
                    float lobes = 1 + 0.25 * sin(3 * turn + frac(sp.z * 7.31) * 6.2831853);
                    float scale = max(si.y, 0.1);
                    float rings = SplashRing(d, age, 0.45 * scale, 0.03) + SplashRing(d, age, 1.2 * scale, 0.045);
                    slope -= q / max(d, 1e-3) * rings * sp.w * lobes;
                    if (si.z > 0)
                    {
                        float patch = max(0, d - (0.35 + 0.9 * sqrt(age))) + 2.2 * age;
                        landing = min(landing, patch / max(sp.w * si.z, 0.35));
                    }
                }
                [loop] for (int b = 0; b < 12; b++)
                {
                    if (b >= (int)_GardenBoatHullsCount) break;
                    float4 boat = _GardenBoatHulls[b], axis = _GardenBoatHullsAxis[b], info = _GardenBoatHullsInfo[b];
                    // R482: its own pool only, and near enough for its wake and rings to show (they fade out by ~30 m)
                    if (axis.z <= 0 || abs(y - boat.y) > 1.5 || dot(p - boat.xz, p - boat.xz) > 1600) continue;
                    const float e = 0.04;
                    float near, unused;
                    float h0 = BoatWaves(p, boat, axis, info, near);
                    float hx = BoatWaves(p + float2(e, 0), boat, axis, info, unused);
                    float hz = BoatWaves(p + float2(0, e), boat, axis, info, unused);
                    slope -= float2(hx - h0, hz - h0) / e;
                    hull = max(hull, near);
                }
                return slope;
            }

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                // Only the top face swells; the sides of water boxes keep still.
                float up = saturate(nws.y * 2 - 1);
                #if defined(_CREST_STRIP)
                    up *= saturate(v.swell.x);
                #endif
                float3 gn;
                ws += Gerstner(ws.xz, gn) * up;
                nws = normalize(lerp(nws, gn, up));
                o.positionWS = ws;
                o.normalWS = nws;
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 p = i.positionWS.xz;
                half up = saturate(i.normalWS.y);
                float landing, hull;
                float2 touched = Interaction(p, i.positionWS.y, landing, hull) * up;
                hull *= up;
                // Churned water where the falls land: rougher, bubbly, fading out over the churn reach.
                float churn = up * exp(-landing / max(_ChurnReach, 0.05));
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p * _WaveScale + float2(t, t * 0.6)), _WaveStrength);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p * _WaveScale * 1.9 + float2(-t * 0.7, t * 0.4)), _WaveStrength);
                half3 c = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p * _DetailScale + float2(t * 2.1, -t * 1.6)), _DetailStrength);
                half3 boil = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p * 2.6 + float2(_Time.y * 0.35, -_Time.y * 0.28)), 0.9);
                float2 slope = a.xy + b.xy + c.xy + boil.xy * (churn + 0.5 * hull) + touched;
                // The swell's exact normal at this pixel (smooth); the maps and the interactions bend it.
                float3 gn;
                float swell = Gerstner(p, gn).y;
                float crest = saturate(swell / max(_WaveHeight * 1.4, 1e-3) * 0.5 + 0.5);
                float3 base = normalize(lerp(normalize(i.normalWS), gn, up));
                float3 n = normalize(lerp(base, normalize(float3(base.x + slope.x, base.y, base.z + slope.y)), up));

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float surface = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float thick = max(0, scene - surface);

                // Refract: bend the lookup by the waves (more in the churn and at a hull), but never pick up something
                // standing in front of the water.
                float2 ruv = uv + n.xz * _Refraction * (1 + 2 * churn + 1.5 * hull) * saturate(thick);
                float rscene = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (rscene < surface) { ruv = uv; rscene = scene; }
                float rthick = max(0, rscene - surface);
                // The view ray crosses more water than the vertical depth when looking down at a slant; the body depth
                // keeps a shallow floor from showing through as a flat tint, and is thinner in the crests.
                float depth = rthick * saturate(abs(V.y) + 0.15) + _BodyDepth * up * (1.15 - 0.3 * crest);
                half3 behind = SampleSceneColor(ruv);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shade = lerp(0.8, 1, sun.shadowAttenuation);
                half lambert = saturate(dot(n, sun.direction)) * 0.3 + 0.7;
                half absorb = 1 - exp(-depth / max(_Clarity, 0.05));
                half3 deep = _DeepColor.rgb * lambert * shade * sun.color;
                half3 body = lerp(behind * _ShallowColor.rgb, deep, absorb);
                // Sunlight through the thin top of each crest.
                half through = crest * crest * (0.55 + 0.45 * saturate(dot(-V, sun.direction) * 0.5 + 0.5));
                body = lerp(body, _CrestColor.rgb * shade * sun.color, through * 0.45 * up);
                // Water heaped against a hull: lit through like a crest, so the boat visibly pushes the water.
                body = lerp(body, _CrestColor.rgb * shade * sun.color, hull * _BoatGlow);
                // Bubbles in the churn: a lighter blue in drifting patches, never white.
                half bubbles = saturate(churn * (0.55 + 0.6 * (length(boil.xy) - 0.3)));
                body = lerp(body, _ChurnColor.rgb * lambert * shade * sun.color, bubbles * 0.6);

                half ndv = saturate(dot(n, V));
                half fres = 0.02 + 0.98 * pow(1 - ndv, _FresnelPower);
                half3 env = GlossyEnvironmentReflection(reflect(-V, n), 0.06h, 1.0h);
                half3 sky = lerp(_SkyColor.rgb, env, 0.65);
                half3 col = lerp(body, sky, saturate(fres * _Reflection));

                float3 h = normalize(sun.direction + V);
                half ndh = saturate(dot(n, h));
                half glint = pow(ndh, _GlintSharpness) * _Glint;
                // Sparkle: a broader highlight cut to sharp flecks on the steepest ripples (and in the churn, at a hull).
                half rough = length(c.xy) / max(_DetailStrength, 0.01) + (churn + 0.5 * hull) * length(boil.xy);
                half fleck = smoothstep(0.55, 0.9, rough) * pow(ndh, 64) * _Sparkle;
                col += sun.color * (glint + fleck) * sun.shadowAttenuation;

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
