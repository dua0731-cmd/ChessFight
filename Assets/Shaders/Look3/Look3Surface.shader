// Every still surface of the palace in JY's look (2026-12-27): stone, polished floor, metal, wood, cloth.
// Recipes and numbers are the approved picture's (ArtSource/PawnRush/GrandStairHall/look3). Vertex data, written by the picture importer:
// normal.w piece number, colour (open, worn edge, -, has a place in the light picture), uv0 wood/cloth, uv1 light picture, uv2 light at the corner.
Shader "ChessFight/Look3 Surface"
{
    Properties
    {
        [KeywordEnum(Stone, Floor, Metal, Wood, Cloth)] _Kind ("Kind", Float) = 0
        [Header(Colour)]
        _Base ("Colour", Color) = (0.66, 0.585, 0.475, 1)
        _Cool ("Clouds", Color) = (0.6, 0.595, 0.63, 1)
        _Vein ("Veins", Color) = (0.36, 0.34, 0.38, 1)
        _Warm ("Warm patches", Color) = (0.62, 0.5, 0.36, 1)
        _Dirt ("In the corners", Color) = (0.42, 0.345, 0.27, 1)
        _Worn ("On worn edges", Color) = (0.9, 0.885, 0.86, 1)
        _Side ("Sides of a slab, fronts of the steps (floor)", Color) = (0.611, 0.584, 0.552, 1)
        [NoScaleOffset] _Pattern ("Pattern (marble: cloud, vein, warm, blot; wood and cloth: colour, gloss)", 2D) = "white" {}
        [NoScaleOffset] _Waves ("Waves of the polish (floor)", 2D) = "grey" {}
        [NoScaleOffset] _Noise ("Solid noise (stone, metal)", 3D) = "" {}
        _Scale ("Pattern size", Float) = 0.42
        _Marbling ("Marbling", Range(0, 1.5)) = 0.55
        _DirtAmount ("Corner dirt", Range(0, 1)) = 0.5
        _WornAmount ("Edge wear", Range(0, 1)) = 0.22
        _Drift ("Slow change of tone", Range(0, 1)) = 1
        [Header(Gloss)]
        _Rough ("Roughness", Range(0, 1)) = 0.52
        _RoughDrift ("Roughness changes by", Range(0, 1)) = 0.3
        _F0 ("Reflects head on", Range(0, 0.2)) = 0.04
        _Mirrored ("Strength of the reflection", Range(0, 1.5)) = 1
        _Calm ("Reflection without its colour", Range(0, 1)) = 0
        _Coat ("Varnish", Range(0, 1)) = 0
        _Sheen ("Cloth sheen", Range(0, 1)) = 0
        _SheenColor ("Sheen colour", Color) = (1, 0.22, 0.24, 1)
        _Vary ("Petals and leaves: how unlike each other (cloth)", Range(0, 1)) = 0
        [Toggle] _Checker ("Chessboard way", Float) = 0
        [Header(Light)]
        [NoScaleOffset] _LightPicture ("Baked light", 2D) = "black" {}
        [NoScaleOffset] _SunPicture ("Baked sun, open", 2D) = "white" {}
        [NoScaleOffset] _Room0 ("Reflections, room 1", Cube) = "" {}
        [NoScaleOffset] _Room1 ("Reflections, room 2", Cube) = "" {}
        [NoScaleOffset] _Room2 ("Reflections, room 3", Cube) = "" {}
        [NoScaleOffset] _Room3 ("Reflections, room 4", Cube) = "" {}
        [NoScaleOffset] _Room4 ("Reflections, room 5", Cube) = "" {}
        [NoScaleOffset] _Room5 ("Reflections, room 6", Cube) = "" {}
        [NoScaleOffset] _Room6 ("Reflections, room 7", Cube) = "" {}
        [NoScaleOffset] _Room7 ("Reflections, room 8", Cube) = "" {}
        [HDR] _Sun ("Sun", Color) = (3.342, 3.108, 2.807, 1)
        _SunWay ("Where the baked sun stands (section)", Vector) = (0.441, 0.792, 0.421, 0)
        _Foot ("Chessboard begins (x, z) and runs (x, z)", Vector) = (0, 0, 0, 0)
        _Line ("Gold line in the steps: from, to (m of each metre along the hall), half as long as, up to height", Vector) = (0, 0, 0, 0)
        _LineNot ("None on the flat between (along the hall)", Vector) = (0, 0, 0, 0)
        [Toggle(_THIN)] _Thin ("Glazing bars: never thinner than a pixel", Float) = 0
        [NoScaleOffset] _Panorama ("Sky behind thin bars", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 0.78
        _Curve ("The picture's own film curve", Range(0, 1)) = 1
        _Haze ("Haze per metre", Float) = 0.0014
        _HazeColor ("Haze colour", Color) = (0.93, 0.96, 1, 1)
        _Mirror ("Reflection left to the mirror pass", Range(0, 1)) = 0
        _Tread ("Depth of a step (m), 0: no steps", Float) = 0
        [Toggle(_OVER)] _Over ("Thin strips", Float) = 0
        _Far ("Where thinner than a pixel, laid over (1) or as they are (0)", Float) = 0
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Look3Light.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Base, _Cool, _Vein, _Warm, _Dirt, _Worn, _Side, _SheenColor, _Sun, _HazeColor;
        float4 _SunWay, _Foot, _Line, _LineNot;
        half _Scale, _Marbling, _DirtAmount, _WornAmount, _Drift, _Rough, _RoughDrift, _F0, _Coat, _Sheen, _Checker, _Exposure, _Curve, _Haze, _Mirror, _Mirrored, _Calm, _Tread, _Far, _Vary;
        CBUFFER_END

        // Gilt strips and grating are drawn twice: as they are where they are thicker than a pixel (with the still things, so that the floor
        // mirrors them), and where they are thinner fattened round their middle to a pixel and laid over what is behind, as much fainter.
        // Returns how much of its pixel the strip fills (over 1: thicker).
        float Look3Strip(inout float3 p, float3 n, float halfWide, float3 push)
        {
            float metres = 2.0 * TransformObjectToHClip(p).w / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1])), wide = max(halfWide, 0.001);
            float3 toEye = TransformWorldToObject(GetCameraPositionWS()) - p;
            float want = 0.62 * metres / max(length(cross(normalize(toEye), push)), 0.5);              // seen edge on, that way is foreshortened
            p += push * (max(want - wide, 0) / max(dot(push, n), 0.5));
            return wide / want;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst], One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _KIND_STONE _KIND_FLOOR _KIND_METAL _KIND_WOOD _KIND_CLOTH
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma shader_feature_local _ _THIN _OVER
            #include "Look3Floor.hlsl"
            #include "Look3Stone.hlsl"

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            TEXTURE2D(_Waves); SAMPLER(sampler_Waves);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 place : TEXCOORD1;
                half4 light : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalOS : TEXCOORD2;
                float4 uv : TEXCOORD3;          // wood or cloth, place in the light picture
                half4 light : TEXCOORD4;
                half4 color : COLOR;
                nointerpolation half piece : TEXCOORD5;
#if defined(_THIN)
                half4 pane : TEXCOORD6;         // the pane behind the bar (its normal), how much of its pixel the bar covers
#elif defined(_OVER)
                float cover : TEXCOORD6;        // how much of its pixel the strip covers
#endif
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
#if defined(_THIN)
                // A bar thinner than a pixel breaks into dots: it is drawn a pixel wide, and as much fainter.
                float metres = 2.0 * TransformObjectToHClip(v.positionOS).w / (_ScreenParams.y * abs(UNITY_MATRIX_P[1][1])), want = 0.62 * metres, wide = max(v.uv.x, 0.003);
                v.positionOS += v.normalOS.xyz * max(want - wide, 0);
                float solid = v.uv.y > 1.5 ? 1 : 0;
                half2 f = half2(v.color.b, v.uv.y - 2 * solid) * 2 - 1;
                half3 q = half3(f.x, f.y, 1 - abs(f.x) - abs(f.y));
                if (q.z < 0) q.xy = (1 - abs(q.yx)) * (q.xy >= 0 ? 1.0 : -1.0);
                o.pane = half4(normalize(q), saturate(wide / want) * (solid > 0.5 ? -1 : 1));
#endif
#if defined(_OVER)
                o.cover = Look3Strip(v.positionOS, v.normalOS.xyz, v.uv.x, v.color.a > 0.5 ? (float3)v.light.xyz : Look3Oct(v.place));
#endif
                o.positionOS = v.positionOS;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalOS = v.normalOS.xyz;
                o.uv = float4(v.uv, v.place);
                o.light = v.light;
                // the rounded edge of a step: where the light of the riser below it is, in two numbers each
                if (v.color.a > 0.5 && v.color.b > 0.002) o.light = float4(v.light.xy + v.light.zw / 1024.0, 0, 0);
                o.color = v.color;
                o.piece = v.normalOS.w * 0.5 + 0.5;
                return o;
            }

            half3 Marble(half4 m, half3 base, half amount)
            {
                half3 c = lerp(base, _Cool.rgb, m.r * 0.70 * amount);
                c = lerp(c, _Warm.rgb, m.b * 0.20 * amount);
                return lerp(c, _Vein.rgb, m.g * amount);
            }

            half3 Room(float3 p, float3 r, half rough) { return Look3Room(p, r, rough); }

            half4 frag(Varyings i) : SV_Target
            {
#if defined(_OVER)
                clip(_Far > 0.5 ? 0.9999 - i.cover : i.cover - 1);
#endif
                float3 p = i.positionOS;
                half3 n = normalize(i.normalOS);
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 toEye = eye - p;
                float far = length(toEye);
                half3 v = toEye / far;
                half3 sunWay = normalize(_SunWay.xyz), sunLight = _Sun.rgb * Look3SunTimes(p.z);
                Look3Baked baked = Look3Bake(i.uv.zw, i.light, i.color.r, i.color.a);

                half3 albedo, f0 = _F0;
                half rough, metal = 0, coat = 0, coatRough = 0.25;
                half dirt = 1 - smoothstep(0.30, 0.92, baked.open), worn = i.color.g;
                half3 gn = n;
                half2 joint = 0;
                half whole = 1;

#if defined(_KIND_FLOOR)
                float k = i.piece * 97.0;
                half4 m = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, Look3Slab(p, k, _Scale));
                half3 base = _Base.rgb;
                half side = 1 - smoothstep(0.86, 0.995, n.y), strip = 0;
                float drop = i.color.b * 0.08, tall = max(fwidth(drop), 1e-4);       // the rounded edge of a step: metres below its top, metres in a pixel
                UNITY_BRANCH if (_Tread > 0 && i.color.b > 0.002)
                {
                    // Its lit upper part is a centimetre high: from a few steps off that is a line thinner than a pixel, and drawn as it is it
                    // breaks into dashes that crawl. It is reckoned instead: a line one pixel high, as much fainter as it is thinner.
                    float high = max(0.012, tall);
                    half top = 0.012 / high * saturate((high - drop) / tall + 0.5);
                    Look3Baked low = Look3Bake(i.light.xy, 0, 1, 1);
                    baked.around = lerp(low.around, baked.around, top); baked.sun = lerp(low.sun, baked.sun, top); baked.open = lerp(low.open, baked.open, top); baked.sky = lerp(low.sky, baked.sky, top);
                    side = 1 - top;
                }
                if (_Checker > 0.5)
                {
                    float2 cuv = p.xz, fw = max(fwidth(cuv), 1e-4);
                    float2 tri = 2.0 * (abs(frac((cuv - 0.5 * fw) * 0.5) - 0.5) - abs(frac((cuv + 0.5 * fw) * 0.5) - 0.5)) / fw;
                    half dark = saturate(0.5 - 0.5 * tri.x * tri.y);
                    // where the way leaves the marble foot: the first metre plain, a gold strip across, then the chessboard
                    float2 gone = p.xz - _Foot.xy;
                    float along = dot(gone, _Foot.zw), w = max(fwidth(along), 1e-4);
                    half near = dot(gone, gone) < 49.0 && dot(_Foot.zw, _Foot.zw) > 0.5 ? 1 : 0;
                    dark *= lerp(1, saturate(0.5 + along / w), near);
                    strip = near * saturate(0.5 + along / w) * saturate(0.5 + (0.12 - along) / w);
                    albedo = lerp(Marble(m, base, _Marbling), Marble(m, half3(0.045, 0.043, 0.055), 0.35), dark);
                    albedo = lerp(albedo, half3(0.95, 0.665, 0.285), strip);
                }
                else albedo = Marble(m, base, _Marbling) * lerp(half3(0.90, 0.895, 0.90), half3(1.02, 1.01, 1.0), Look3Hash(k + 3.1));
                rough = lerp(Look3FloorRough(m, k, _Rough, _RoughDrift, side), 0.24, strip);
                metal = strip;
                albedo = lerp(albedo, _Side.rgb, side * 0.75 * (1 - _Checker));
                // a step seen edge on is less than a pixel deep: it fades into the riser instead of breaking into dashes
                if (_Tread > 0 && i.color.b <= 0.002) { whole = lerp(1, saturate(_Tread / max(length(fwidth(p.xz)), 1e-4)), saturate(n.y)); albedo = lerp(_Side.rgb * 1.1, albedo, whole); baked.around *= lerp(0.6, 1, whole); baked.sun *= whole; }
                if (_Tread > 0 && i.color.b > 0.002) rough = lerp(rough, 0.75, saturate(tall / 0.03));
                // a gold line let into every step along its edge: reckoned, for it is less than a pixel seen from below
                UNITY_BRANCH if (_Line.w > 0 && p.y < _Line.w && n.y > 0.5)
                {
                    float at = frac(p.z), w = max(fwidth(p.z), 1e-5);
                    half gilt = saturate((min(at + 0.5 * w, _Line.y) - max(at - 0.5 * w, _Line.x)) / w) * (abs(p.x) < _Line.z && (p.z < _LineNot.x || p.z > _LineNot.y) ? 1 : 0);
                    albedo = lerp(albedo, half3(0.93, 0.655, 0.285), gilt);
                    metal = max(metal, gilt); rough = lerp(rough, 0.28, gilt);
                }
                UNITY_BRANCH if (i.color.a > 0.5 && _Tread <= 0) joint = Look3Joint(i.light);
                n = Look3FloorFace(n, SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p.xz / 5.0).rg, k, side);
#elif defined(_KIND_METAL)
                half4 m = Look3Noise(p * (2.4 * _Scale)) * 1.2 + 0.5;
                albedo = lerp(_Base.rgb, _Cool.rgb, Look3Ramp(m.r, 0.35, 0.68) * _Marbling);
                albedo = lerp(albedo, _Dirt.rgb, dirt * _DirtAmount);
                albedo = lerp(albedo, _Worn.rgb, worn * _WornAmount);
                rough = max(_Rough + (m.g * 0.65 + m.b * 0.35 - 0.42) * _RoughDrift + dirt * 0.35 - worn * 0.10, 0.10);
                metal = _Base.a;
#elif defined(_KIND_WOOD)
                half4 m = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.xy);
                albedo = m.rgb * _Base.rgb * lerp(half3(0.78, 0.76, 0.76), half3(1.16, 1.12, 1.08), Look3Hash(i.piece * 97.0 + 5.5));
                albedo = lerp(albedo, _Dirt.rgb, dirt * _DirtAmount);
                albedo = lerp(albedo, _Worn.rgb, worn * _WornAmount);
                rough = m.a + dirt * 0.25;
                coat = _Coat; coatRough = 0.19 + 0.13 * m.a;
#elif defined(_KIND_CLOTH)
                half4 m = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.xy);
                albedo = m.rgb * _Base.rgb;
                rough = _Rough;
                UNITY_BRANCH if (_Vary > 0)
                {
                    // flowers: no two alike, their petals paler to the rim, and (the corners' dirt) deep in the heart
                    half4 k = Look3Noise(p * _Scale) * 1.7 + 0.5;
                    albedo = lerp(albedo, _Cool.rgb, Look3Ramp(k.r, 0.40, 0.85) * _Vary) * lerp(1, lerp(0.62, 1.34, saturate(k.g)), _Vary);
                    albedo = lerp(albedo, _Worn.rgb, worn * _WornAmount);
                    rough = saturate(rough + (k.b - 0.5) * _RoughDrift);
                }
                albedo = lerp(albedo, _Dirt.rgb, dirt * _DirtAmount);
#else
                half slow;
                half4 m = Look3Marble(p, _Scale, slow);
                albedo = Marble(m, _Base.rgb, _Marbling);
                albedo *= lerp(1, lerp(half3(0.90, 0.895, 0.91), half3(1.03, 1.015, 0.99), Look3Ramp(slow, 0.30, 0.70)), _Drift);
                albedo = lerp(albedo, _Dirt.rgb, dirt * _DirtAmount * lerp(0.35, 1, m.a));
                albedo = lerp(albedo, _Worn.rgb, worn * _WornAmount);
                rough = saturate(_Rough + (m.a - 0.5) * _RoughDrift + dirt * 0.18 - worn * 0.10);
#endif
                // ---- light
                half nl = saturate(dot(gn, sunWay)), nv = saturate(dot(n, v));
                // what a pixel sees of a round thing at its outline is not only the very edge: without this the edge's mirror drew a dotted white line
                nv = saturate(nv + 0.5 * fwidth(nv));
#if !defined(_KIND_FLOOR)
                // nor does a rounded piece turn farther away than the face it is made of
                nv = max(nv, abs(dot(normalize(cross(ddx(p), ddy(p))), v)));
                // and one that turns quickly from pixel to pixel is seen as a whole: never quite edge on
                nv = max(nv, min(1.5 * length(fwidth(i.normalOS)), 0.5));
#endif
                half near = Look3Near(i.positionWS);
                half sun = min(baked.sun, near * max(nl, 0.02));
                half seen = saturate(sun / max(nl, 0.08));
                // the corners of the hall are in the baked light; this is for what stands and moves on it
                half contact = Look3Contact(i.positionWS, TransformObjectToWorldNormal(gn));
#if defined(_SCREEN_SPACE_OCCLUSION)
                // Asked for this way the answer is 1 while the effect is off. A build keeps only this side of the switch (the PC renderer
                // has the effect on, the player's settings turn it off), and reading the effect's picture straight darkened its walls.
                contact = min(contact, lerp(1, GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion, 0.6));
#endif
                half plain = Look3Plain(albedo) * Look3Unwarned(i.positionWS, n.y);
                baked.around = Look3BlueShade(baked.around, baked.sky, plain, sun) * contact;
                half3 lit = baked.around + sunLight * sun;
#if defined(_KIND_CLOTH)
                // pile throws the sun back to where it came from, and less of it to the other side (Oren-Nayar, as in the picture's recipe)
                half back = dot(sunWay, v) - nl * nv;
                lit -= sunLight * sun * (0.28 - 0.38 * (back > 0 ? back / max(max(nl, nv), 0.05) : back));
#endif
                half3 glow = 0, shine = 0;
#if defined(_CLUSTER_LIGHT_LOOP) || defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half3 nW = TransformObjectToWorldNormal(n), vW = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        half a = saturate(dot(nW, l.direction)) * l.distanceAttenuation;
                        glow += l.color * a;
                        shine += l.color * a * Look3Shine(nW, vW, l.direction, max(rough, 0.2));
                    LIGHT_LOOP_END
                }
#endif
                half3 spec0 = lerp(f0, albedo, metal);
                half3 r = reflect(-v, n);
                half3 env = Look3EnvBrdf(spec0, rough, nv);
                half3 diffuse = albedo * (1 - metal) * (1 - env.g * (1 - metal)) * (lit + glow);
                half hide = saturate(pow(nv + baked.open, exp2(-16 * rough - 1)) - 1 + baked.open);
                half3 room = 0;
                UNITY_BRANCH if (_Mirror < 0.99)
                {
                    room = Room(p, r, rough);
                    room *= _Mirrored; room = lerp(room, dot(room, 0.3333).xxx, _Calm);
                    room = Look3BlueRoom(room, lerp(1, plain, metal));
                }
                room = room * hide + (1 - hide) * lit * lerp(0.35, 0.5, metal);
                diffuse *= lerp(half3(1, 1, 1), half3(0.30, 0.29, 0.27), joint.x);
                env *= whole;
                half3 c = diffuse + room * env * (1 - _Mirror) + (sunLight * nl * seen) * Look3Shine(n, v, sunWay, rough) * spec0 * (1 - joint.y) * whole + shine * spec0;
#if defined(_KIND_WOOD)
                half fc = (0.04 + 0.96 * pow(1 - nv, 5)) * coat;
                c = c * lerp(1, half3(1, 0.93, 0.84), coat) * (1 - fc) + Room(p, r, coatRough) * hide * fc + (sunLight * nl * seen) * Look3Shine(n, v, sunWay, coatRough) * 0.04 * coat;
#elif defined(_KIND_CLOTH)
                half rim = pow(1 - nv, 3);
                c += _SheenColor.rgb * _Sheen * (0.10 + rim) * lit * 0.35;
#endif
                c = Look3Hazed(c, far, _Haze, _HazeColor.rgb);
#if defined(_THIN)
                half solid = i.pane.w < 0 ? 1 : 0;
                half3 pn = normalize(i.pane.xyz);
                half3 behind = Look3Sky(TransformObjectToWorldDir(-v), LOOK3_SKY, LOOK3_SKY_COLOUR) * half3(0.955, 0.985, 1);
                behind = lerp(behind, Look3Room(p, reflect(-v, dot(pn, v) < 0 ? -pn : pn), 0.12), Look3PaneMirror(abs(dot(pn, v)), solid));
                behind = Look3HazedSky(behind, far, _Haze, _HazeColor.rgb);
                c = Look3Mix(behind, c, abs(i.pane.w), _Exposure);
#endif
#if defined(_OVER)
                return half4(Look3Screen(c, _Exposure, _Curve), saturate(i.cover));
#else
                return half4(Look3Screen(c, _Exposure, _Curve), 1);
#endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _OVER
            struct V { float4 positionCS : SV_POSITION; float cover : TEXCOORD0; };
            V vert(float3 positionOS : POSITION, float4 normalOS : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0, float2 place : TEXCOORD1, half4 light : TEXCOORD2)
            {
                V o; o.cover = 1;
#if defined(_OVER)
                o.cover = Look3Strip(positionOS, normalOS.xyz, uv.x, color.a > 0.5 ? (float3)light.xyz : Look3Oct(place));
#endif
                o.positionCS = TransformObjectToHClip(positionOS); return o;
            }
            half4 frag(V i) : SV_Target
            {
#if defined(_OVER)
                clip(i.cover - 1);
#endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _OVER
            struct V { float4 positionCS : SV_POSITION; float4 normalWS : TEXCOORD0; };
            V vert(float3 positionOS : POSITION, float4 normalOS : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0, float2 place : TEXCOORD1, half4 light : TEXCOORD2)
            {
                V o; o.normalWS.w = 1;
#if defined(_OVER)
                o.normalWS.w = Look3Strip(positionOS, normalOS.xyz, uv.x, color.a > 0.5 ? (float3)light.xyz : Look3Oct(place));
#endif
                o.positionCS = TransformObjectToHClip(positionOS); o.normalWS.xyz = TransformObjectToWorldNormal(normalOS.xyz); return o;
            }
            half4 frag(V i) : SV_Target
            {
#if defined(_OVER)
                clip(i.normalWS.w - 1);
#endif
                return half4(normalize(i.normalWS.xyz), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
