// R1121 12-21 · the royal menagerie's waterfall: the crocodiles' pond pouring over its lip into the pool below
// (RoyalMenagerieWater.cs). A free overfall: the water leaves the brink level at the brink's speed and falls freely, so
// every column of it is the parabola RM_SheetAt (in toward the cage's middle at v0, down g t^2 / 2), 8 m in 1.3 s, striking
// the pool at 12.9 m/s. What is drawn on it goes by (where along the brink, when this water left it), so it rides with the
// water and stretches as it speeds up.
// 12-22, the user with a clip of a game's waterfall: "동영상 처럼 폭포수를 입체감 있게 만들고 싶어 ... 우리게임에 맞게 설정을 ...
// 지금 동물원맵 폭포수를 보면 얇아 보여서 마음에 안들어", then of the first bluer try "색은 전이 더 나았어" - so the shape is new and
// the colours are 12-21's. Until then it was one sheet as thick as continuity makes it (22 cm at the brink, 4 cm at the
// pool): right for clear water, and a cloth from the side. Water falling this far is torn and full of air, a body several
// times as thick as its water, so now it is one:
//  - a closed body (the mesh's front, round ends and back - TEXCOORD1.x the angle round it), as thick as the water at the
//    brink and a metre at the pool (_Body), and a core sheet inside it, seen where the front opens;
//  - its front gathered in ropes standing side by side (RM_Ropes: round backs, sharp hollows between - a smooth wave reads
//    as a curtain), further out the further down, their swellings riding down with the water;
//  - on them the water itself (_Water, rm_fall_water.py: millions of parcels dropped from the brink with its turbulence -
//    those that converge heap into strands, those that part leave gaps, at four moments of the fall): smooth by the brink,
//    strands under it, heaps and gaps lower down. It stands out in the geometry and, finer, in the shading;
//  - it opens in the hollows, more the further down, onto the core in the front's shade; its outline and ends fray;
//  - clear for the first half metre (the wall behind through it, the sky and the pool on its face), white by 3 m;
//  - over the menagerie's rocks (12-22, the user: "돌에 따라 계산 되게 하는 건?"): RoyalMenagerieWaterCourse.cs drops the water
//    over their mesh as the level loads, and the body goes where that water went - out over a ledge and always in front of
//    it, its strands bent aside round it, open in its lee, heaped at its sides, late and white from where it struck.
// White water is a cloud of bubbles: light goes round in it, so its shadows have no edges - the sun's shadow (the tier's,
// the cage's bars') is read at the vertices, from outside the body on the sun's side. In a round the sun stands behind the
// fall (GameSky.SunWay) and nearly the whole of it lies in the tier's shade: its form comes from how open each point lies
// to the sky, not from the sun.
// Drawn with the opaque things (alpha-tested), so the pool below reflects and refracts it; the core casts its shadow.
Shader "ChessFight/Royal Menagerie Waterfall"
{
    Properties
    {
        [NoScaleOffset] _Water ("How the falling water gathers, at four moments (rm_fall_water.py)", 2D) = "grey" {}
        _Glass ("The clear sheet", Color) = (0.1, 0.19, 0.17, 1)
        _FoamColor ("White water", Color) = (0.93, 0.96, 0.97, 1)
        _Hollow ("White water's hollows: their tint, how dark (w)", Vector) = (0.82, 0.91, 1.0, 0.14)
        _Behind ("The wall behind the sheet (albedo)", Color) = (0.78, 0.72, 0.66, 1)
        _PoolSeen ("The pool below, as the sheet reflects it (lit by 1)", Color) = (0.09, 0.4, 0.38, 1)
        _ScatterColor ("Light scattered by the water", Color) = (0.045, 0.12, 0.11, 1)
        _Deep ("Absorption a metre (r, g, b), scattering a metre (w)", Vector) = (0.46, 0.105, 0.16, 0.12)
        _Body ("The body: thick at the brink (m), at the pool (m), how it grows, how round its ends", Vector) = (0.224, 0.95, 1.25, 0.9)
        _Rope ("Ropes: the wide ones (m), the narrow ones (m), how far out at the brink (m), at the pool (m)", Vector) = (1.5, 0.55, 0.03, 0.46)
        _Relief ("The water's relief: in the geometry (m), in the shading (m), how strongly it shades", Vector) = (0.16, 0.10, 1, 0)
        _Tear ("Open: the front at the pool, the core, the outline's fraying, the ends'", Vector) = (0.34, 0.24, 0.24, 0.12)
        _Flutter ("Flutter (m)", Range(0, 0.6)) = 0.12
        _Tone ("Tone: how much of its colour it keeps, how bright the white water, the clear", Vector) = (0.6, 1.64, 1.1, 0)
        [HideInInspector] _Fall ("brink radius, its height, speed in, speed down", Vector) = (36, 7.5, 2.5, 0.2)
        [HideInInspector] _Fall2 ("bearings b0, b1, the time to the pool, discharge", Vector) = (-4, 20, 1.29, 0.6)
        [HideInInspector] _WaterTime ("The water's time (s)", Float) = 0
        [HideInInspector][NoScaleOffset] _Course ("over the rocks: how much water, how far out (m), aside (m), late (s)", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _Struck ("how much of it struck a rock, how much water", 2D) = "black" {}

        [HideInInspector] _CourseSpan ("its first bearing, 1 / their span, its lowest height, 1 / their span", Vector) = (0, 1, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "RM_WaterCommon.hlsl"

        TEXTURE2D(_Water); SAMPLER(sampler_Water);
        TEXTURE2D(_Course); SAMPLER(sampler_Course);
        TEXTURE2D(_Struck); SAMPLER(sampler_Struck);
        CBUFFER_START(UnityPerMaterial)
            half4 _Glass, _FoamColor, _Behind, _PoolSeen, _ScatterColor;
            float4 _Fall, _Fall2, _Body, _Rope, _Relief, _Tear, _Deep, _Hollow, _CourseSpan, _Tone;
            float _Flutter, _WaterTime;
        CBUFFER_END

        // one tile of the texture (rm_fall_water.py LS, LT: metres along the brink, seconds of water), and the second
        // laying of it - wider, the other way round - that takes turns with the first so no repeat shows. Both go round in
        // 9.6 s of water
        #define WATER_TILE float2(4.8, 2.4)
        #define WATER_TILE2 float2(-6.4, 3.2)
        #define WATER_ROUND 9.6

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 ring : TEXCOORD1; };

        struct Water
        {
            float3 positionOS, sheetOS, normalOS, aroundOS, downOS, frontOS;
            float s, tw, g, rope, speed, thick, turn, aside;
            float3 at;           // where it reads its course (CourseUV), how near the fall's end it is (z)
        };

        float2 CourseUV(float b, float y) { return float2((b - _CourseSpan.x) * _CourseSpan.y, (y - _CourseSpan.z) * _CourseSpan.w); }
        float4 CourseAt(float b, float y) { return SAMPLE_TEXTURE2D_LOD(_Course, sampler_Course, CourseUV(b, y), 0); }
        // how much of the water struck a rock, how much there is
        float2 BrokenAt(float2 at) { return SAMPLE_TEXTURE2D_LOD(_Struck, sampler_Struck, at, 0).rg; }


        // the texture's four moments (0.12, 0.38, 0.68, 1 of the way down in time), blended for this one
        float4 Moments(float g)
        {
            float k = g < 0.38 ? (g - 0.12) / 0.26 : g < 0.68 ? 1 + (g - 0.38) / 0.30 : 2 + (g - 0.68) / 0.32;
            return saturate(1 - abs(clamp(k, 0, 3) - float4(0, 1, 2, 3)));
        }

        // how much water there is about a point (some 8 cm across), 0..1, on average a half
        float WaterAbout(float s, float tw, float turn, float4 moments)
        {
            float a = dot(SAMPLE_TEXTURE2D_LOD(_Water, sampler_Water, float2(s, tw) / WATER_TILE, 4), moments);
            float b = dot(SAMPLE_TEXTURE2D_LOD(_Water, sampler_Water, float2(s, tw) / WATER_TILE2 + 0.37, 4), moments);
            return lerp(a, b, turn);
        }

        // and at it
        float WaterAt(float s, float tw, float turn, float4 moments)
        {
            float a = dot(SAMPLE_TEXTURE2D(_Water, sampler_Water, float2(s, tw) / WATER_TILE), moments);
            float b = dot(SAMPLE_TEXTURE2D(_Water, sampler_Water, float2(s, tw) / WATER_TILE2 + 0.37), moments);
            return lerp(a, b, turn);
        }

        // near the eye the strands are made of finer ones (the same water, five times as fine across)
        float Finer(float at, float s, float tw, float4 moments)
        {
            return saturate(at + (dot(SAMPLE_TEXTURE2D(_Water, sampler_Water, float2(s * 5.1, tw * 2.0) / WATER_TILE + 0.21), moments) - 0.5) * 0.45);
        }
        // (beside a rock's lee the little water there is comes from a narrow strip of the brink: its strands are drawn out wide,
        // so the finer ones go by the place itself there, not by where at the brink it left)
        float FineS(float s, float aside, float much) { return s + aside * smoothstep(0.9, 0.4, much); }
        float Strands(float s, float tw, float turn, float4 moments, float aside, float much) { return Finer(WaterAt(s, tw, turn, moments), FineS(s, aside, much), tw, moments); }
        // off a rock's edge and in its lee the water hangs in threads, long and two or three centimetres wide; at the fall's
        // two ends, where they stand apart before the rocks, half as wide (as wide as the others they looked like strips of
        // paper hung there)
        float Threads(float s, float aside, float tw, float4 moments, float end)
        {
            float a = dot(SAMPLE_TEXTURE2D(_Water, sampler_Water, float2((s + aside) * 3.1, tw * 0.5) / WATER_TILE + 0.63), moments);
            float b = dot(SAMPLE_TEXTURE2D(_Water, sampler_Water, float2((s + aside) * 7.3, tw * 0.7) / WATER_TILE + 0.17), moments);
            return lerp(a, b, end);
        }

        // where a vertex of the body is now: uv = (0..1 along the brink, seconds since it left the brink); ring = (the angle
        // round the body: 0 its front, +-90 deg the ends, +-180 its back; 0 the body, 1 the core)
        Water WaterVertex(float2 uv, float2 ring)
        {
            Water o;
            float tau = uv.y, t0 = _WaterTime - tau;
            o.g = saturate(tau / _Fall2.z);
            o.tw = fmod(_WaterTime, WATER_ROUND) - tau;
            o.thick = lerp(_Body.x, _Body.y, pow(o.g, _Body.z));
            float half_ = o.thick * 0.5, bulge = half_ * _Body.w;
            float s0 = radians(_Fall2.x) * _Fall.x + bulge, s1 = radians(_Fall2.y) * _Fall.x - bulge;
            float s = lerp(s0, s1, uv.x);
            float sa = sin(ring.x), ca = cos(ring.x), side = ring.x < 0 ? -1.0 : 1.0;
            float b = degrees(s / _Fall.x);
            float3 vel = RM_SheetVelocity(_Fall, b, tau);
            o.speed = length(vel);
            o.downOS = vel / o.speed;
            float2 ob = RM_Out(b);
            float3 across = float3(ob.y, 0, -ob.x);
            float3 n = normalize(cross(across, o.downOS));        // the side facing the cage's middle
            o.frontOS = n;
            float3 p = RM_SheetAt(_Fall, b, tau);
            // its course over the rocks
            float y = p.y;
            float4 course = CourseAt(b, y);
            o.at = float3(CourseUV(b, y), smoothstep(1.7, 0.7, min(s - s0, s1 - s)));
            o.aside = course.z;
            p -= float3(ob.x, 0, ob.y) * course.y;
            float2 lean = 0;          // how the pushed front slopes: along the brink, down the fall
            if (course.y > 0.004)
            {
                float db = degrees(0.09 / _Fall.x), dy = 0.08;
                lean = float2(CourseAt(b + db, y).y - CourseAt(b - db, y).y, (CourseAt(b, y + dy).y - CourseAt(b, y - dy).y) * o.downOS.y) / float2(0.18, 0.16);
                lean = clamp(lean, -2.5, 2.5);
            }
            t0 -= course.w;
            o.tw -= course.w;
            // the whole of it sways a little, the more the further down
            p += n * (_Flutter * o.g * o.g * 2 * (RM_Noise3(float3(s / 2.6, t0 * 0.8, 0.5)) - 0.5));
            o.sheetOS = p;
            // how far round the body this point is (m): what is drawn on it goes on round the ends and along the back
            bool back = abs(ring.x) > 3.0;
            o.s = s - course.z + side * (abs(ring.x) * half_ + (back ? 2 * (side > 0 ? s1 - s : s - s0) : 0));
            float3 dir;
            if (ring.y < 0.5)
            {
                dir = n * ca + across * sa;
                p += across * (bulge * sa) - n * (half_ * (1 - ca));
                o.aroundOS = across * ca - n * sa;
            }
            else
            {
                dir = n;
                p -= n * half_;
                o.s += 1.7;
                o.tw += 0.9;
                o.aroundOS = across;
            }
            // the ropes, and the water riding down them (they stand out of the front; the back is flatter, and flat where its
            // two halves meet in the middle)
            float2 r1 = RM_Ropes(o.s, t0, _Rope.x, 11u + (uint)ring.y * 64u), r2 = RM_Ropes(o.s, t0 * 1.3, _Rope.y, 31u + (uint)ring.y * 64u);
            o.rope = r1.x * 0.7 + r2.x * 0.3;
            float out_ = ring.y > 0.5 ? 0.45 : back ? 0.5 * saturate(abs(uv.x - 0.5) * 12) : lerp(0.55, 1.0, saturate(ca + 0.6));
            float stand = lerp(_Rope.z, _Rope.w, pow(o.g, 1.2)) * out_ * smoothstep(0.0, 0.08, o.g);
            o.turn = smoothstep(0.4, 0.6, RM_Noise3(float3(o.s / 1.9, t0 * 0.9, 3.7)));
            float about = WaterAbout(o.s, o.tw, o.turn, Moments(o.g));
            p += dir * (o.rope * stand + (about - 0.5) * _Relief.x * smoothstep(0.0, 0.35, o.g) * out_ * 2);
            // its front's first row dips under the pond's surface, behind the edge: no slit opens between the two as the
            // pond's waves pass over the lip
            if (tau <= 0 && ring.y < 0.5 && !back) p += float3(ob.x * 0.1, -0.07, ob.y * 0.1);
            o.normalOS = normalize(dir - o.aroundOS * clamp((r1.y * 0.7 + r2.y * 0.3) * stand, -1.5, 1.5) - (across * lean.x + o.downOS * lean.y) * saturate(ca + 0.2));
            o.positionOS = p;
            return o;
        }

        // > 0 where there is water: it opens first in the hollows between the ropes and between the strands
        // (much: 1 as much water as in the free fall, less in a rock's lee, more beside it; in a lee it does not tear into
        // rags but thins to threads, fewer the less water there is)
        float Mask(float rope, float about, float at, float g, float2 ring, float facing, float much, float thread)
        {
            float full = rope * 0.45 + about * 0.35 + at * 0.3 + (much < 1 ? (much - 1) * 0.6 : min(much - 1, 1) * 0.3);
            float down = smoothstep(0.2, 1.0, g);
            float m = full - (ring.y < 0.5 ? _Tear.x : _Tear.y) * down;
            if (ring.y < 0.5)
            {
                // the ends and the back are whole (one sees how thick it is), but in a rock's lee
                m = lerp(m, max(m, 0.2), smoothstep(0.75, 1.3, abs(ring.x)) * smoothstep(0.6, 0.85, much));
                float round_ = abs(sin(ring.x));
                m -= _Tear.w * down * round_ * round_ * (1.1 - at - 0.5 * about);              // the ends fray a little
            }
            float edge = 1 - facing;
            m -= _Tear.z * edge * edge * (1.2 - at) * smoothstep(0.05, 0.4, g);             // so does the outline
            return lerp(m, (thread - lerp(0.40, 0.95, smoothstep(0.8, 0.2, much))) * 0.5, smoothstep(0.95, 0.65, much));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_vertex _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 aroundWS : TEXCOORD2;
                float3 downWS : TEXCOORD3;
                float4 water : TEXCOORD4;      // s, tw, g, rope
                float4 more : TEXCOORD5;       // ring (xy), speed, how far aside a rock pushed it (m)
                float3 light : TEXCOORD6;      // the sun's shadow, fog, which laying of the texture
                float3 frontWS : TEXCOORD7;
                float3 at : TEXCOORD8;
            };

            Varyings vert(Attributes a)
            {
                Water w = WaterVertex(a.uv, a.ring);
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(w.positionOS);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = TransformObjectToWorldNormal(w.normalOS);
                o.aroundWS = TransformObjectToWorldDir(w.aroundOS);
                o.downWS = TransformObjectToWorldDir(w.downOS);
                o.frontWS = TransformObjectToWorldNormal(w.frontOS);
                o.at = w.at;
                o.water = float4(w.s, w.tw, w.g, w.rope);
                o.more = float4(a.ring, w.speed, w.aside);
                // the sun's shadow from just outside the body on its side: what stands between it and the sun, not itself
                float front = dot(o.frontWS, GetMainLight().direction);
                float3 from = TransformObjectToWorld(w.sheetOS) + o.frontWS * (front > 0 ? 0.75 : -(w.thick + 0.45));
                // four looks a hand's breadth or two apart: the shadow of a bar of the cage is spread, not a line - and does not
                // show the mesh's cells along its edge
                float3 sideWS = cross(o.frontWS, o.downWS) * 0.2, upWS = o.downWS * 0.2;
                half att = GetMainLight(TransformWorldToShadowCoord(from + sideWS + upWS)).shadowAttenuation
                         + GetMainLight(TransformWorldToShadowCoord(from - sideWS + upWS)).shadowAttenuation
                         + GetMainLight(TransformWorldToShadowCoord(from + sideWS - upWS)).shadowAttenuation
                         + GetMainLight(TransformWorldToShadowCoord(from - sideWS - upWS)).shadowAttenuation;
                o.light = float3(att * 0.25, ComputeFogFactor(v.positionCS.z), w.turn);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float s = i.water.x, tw = i.water.y, g = i.water.z, rope = i.water.w, turn = i.light.z;
                float2 ring = i.more.xy;
                float4 moments = Moments(g);
                float at = WaterAt(s, tw, turn, moments), about = WaterAbout(s, tw, turn, moments);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 nm = normalize(i.normalWS);
                float2 broken = BrokenAt(i.at.xy);
                float fine = Finer(at, FineS(s, i.more.w, broken.y), tw, moments);
                float m = Mask(rope, about, fine, g, ring, abs(dot(nm, V)), broken.y, Threads(s, i.more.w, tw, moments, i.at.z));
                clip(m);
                bool body = ring.y < 0.5, back = body && abs(ring.x) > 1.9;
                bool inside = back && dot(nm, V) < 0;        // the back's inner side, seen through the front

                // the strands' relief on the ropes' (3 cm along the brink, 8 cm up the fall)
                float beside = WaterAt(s + 0.03, tw, turn, moments), above = WaterAt(s, tw + 0.08 / i.more.z, turn, moments);
                float tau = g * _Fall2.z;
                float fallen = _Fall.w * tau + 0.5 * RM_G * tau * tau;
                float relief = _Relief.y * smoothstep(-0.1, 0.4, g);
                float3 across = normalize(i.aroundWS), along = normalize(i.downWS);
                float3 n = normalize(nm - across * clamp((beside - at) * relief / 0.03, -1.2, 1.2) + along * clamp((above - at) * relief / 0.08, -1.0, 1.0));
                if (dot(nm, V) < 0) n = n - 2 * dot(n, nm) * nm;

                // how open this point lies: deep between the ropes and between the strands it does not (the wide ropes' shade
                // makes the form, the strands' little: fine dark lines read as gaps, not as thickness)
                half hollow = lerp(1, smoothstep(0.26, 0.92, rope), smoothstep(0.0, 0.35, g));
                half strand = saturate(0.5 + (fine - 0.5) * 1.1 + (about - 0.5) * 1.2);
                half open = (0.20 + 0.80 * hollow) * (0.64 + 0.46 * strand);
                half depth = body ? (inside ? 0.6 : 1.0) : 0.72;       // the core lies in the front's shade, the back in both's

                // the air in it: from the brink's clear glass to white water by the metres fallen, first along the strands, the
                // thin water between them last - white through by 3 m, as 12-21's sheet (left glassy all the way down, the gaps
                // made the upper half a dark blind: 20 of 255 darker than the colour the user had liked better)
                half aer = saturate(smoothstep(0.3, 2.5, fallen) * 1.25 + ((fine - 0.5) * 2.2 + (about - 0.5) * 1.3) * smoothstep(0.15, 1.1, fallen) * smoothstep(3.4, 1.2, fallen) - 0.05);
                aer = max(aer, smoothstep(0.12, 0.0, m) * 0.95 * smoothstep(0.1, 0.5, fallen));      // a torn edge breaks white
                aer = max(aer, smoothstep(0.05, 0.4, broken.x));                                      // and so does water a rock broke

                Light sun = GetMainLight();
                half att = i.light.x, lit = lerp(0.35, 1.0, att);
                half3 ambient = SampleSH(n), up = SampleSH(half3(0, 1, 0));
                half3 allRound = (up + ambient) * 0.5;
                // white water scatters: the sky's light from all round; the sun's through the whole cloud of bubbles (a part
                // whatever side it falls on, more on the lit side), brighter with the sun behind it
                half wrap = saturate((dot(n, sun.direction) + 0.6) / 1.6);
                half through = pow(saturate(dot(-V, sun.direction)), 3) * 0.8;
                half3 white = _FoamColor.rgb * (allRound * 1.15 + sun.color * (0.46 + 0.5 * wrap + through) * lit);
                half shade = lerp(1, min(open, 1.12), _Relief.z);
                white *= lerp(_Hollow.rgb * _Hollow.w, 1, shade) * depth;
                float3 H = normalize(sun.direction + V);
                half gloss = saturate(dot(n, H));
                white += sun.color * att * smoothstep(0.7, 0.95, at) * pow(gloss, 24.0) * 1.2;

                half3 col = white;
                [branch] if (aer < 0.995)
                {
                    // the clear sheet: the wall behind through it (Beer-Lambert along the view through the sheet's thickness by
                    // continuity), the light the water in it scatters, and its face's reflection - the sky above the horizon,
                    // the sunlit pool below
                    half NdotV = saturate(abs(dot(n, V)));
                    half F = 0.02 + 0.98 * pow(1 - NdotV, 5);
                    float thick = _Fall2.w / max(i.more.z, 0.5);
                    half3 Tv = exp(-(_Deep.xyz + _Deep.w) * thick / max(NdotV, 0.25));
                    half3 Tsun = exp(-(_Deep.xyz + _Deep.w) * thick / max(abs(dot(n, sun.direction)), 0.25));
                    float3 wallN = normalize(float3(i.frontWS.x, 0, i.frontWS.z));      // the wall's face, not the water's: at the lip that one looks at the sky
                    half3 behind = _Behind.rgb * (SampleSH(wallN) + sun.color * saturate(dot(wallN, sun.direction)) * att * Tsun) * (0.62 + 0.76 * at);
                    half3 inScatter = _ScatterColor.rgb * (ambient + sun.color * 0.6 * lit) * (1 - Tv) * 3.0;
                    float3 R = reflect(-V, n);
                    half3 env = GlossyEnvironmentReflection(R, i.positionWS, 0.08, 1);
                    half3 refl = lerp(_PoolSeen.rgb * (ambient + sun.color * 0.7 * lit), env, smoothstep(-0.05, 0.12, R.y));
                    half3 glass = (behind * Tv + inScatter) * (1 - F) + refl * F + sun.color * pow(gloss, 220.0) * 6.0 * att;
                    col = lerp(glass * depth, white, aer);
                }
                // (the user of the first try, 12-22: "색은 전이 더 나았어" - a body has shaded parts the thin sheet had not, and the
                // game's grade turns whatever is darker bluer: so much of the colour is taken out again, and the ropes' backs are
                // that much brighter, by the old pictures' numbers - height by height as bright and as blue as the old sheet)
                col = lerp(Luminance(col).xxx, col, _Tone.x) * lerp(_Tone.z, _Tone.y, aer);
                return half4(MixFog(col, i.light.y), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            struct Varyings { float4 positionCS : SV_POSITION; float4 water : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                // the core alone casts it (the whole body would, four times over)
                if (a.ring.y < 0.5)
                {
                    o.positionCS = float4(-10, -10, -10, 1);
                    o.water = 0;
                    return o;
                }
                Water w = WaterVertex(a.uv, a.ring);
                float3 ws = TransformObjectToWorld(w.positionOS);
                float3 nws = TransformObjectToWorldNormal(w.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - ws);
            #else
                float3 L = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, L));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.water = float4(w.s, w.tw, w.g, BrokenAt(w.at.xy).y);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(i.water.w - 0.45);
                // it lets the sun through: its clear top most of it, the white body a quarter (scattered on through the
                // bubbles) - a dither in the shadow map's texels that the soft shadow's filter averages into a partial shadow
                float tau = i.water.z * _Fall2.z;
                float fallen = _Fall.w * tau + 0.5 * RM_G * tau * tau;
                float through = lerp(0.8, 0.25, smoothstep(0.3, 3.0, fallen));
                clip(frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - through);
                return 0;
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
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float4 water : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float4 ring : TEXCOORD3; float3 at : TEXCOORD4; };

            Varyings vert(Attributes a)
            {
                Water w = WaterVertex(a.uv, a.ring);
                Varyings o;
                o.positionWS = TransformObjectToWorld(w.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.water = float4(w.s, w.tw, w.g, w.rope);
                o.normalWS = TransformObjectToWorldNormal(w.normalOS);
                o.ring = float4(a.ring, w.turn, w.aside);
                o.at = w.at;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float facing = abs(dot(normalize(i.normalWS), normalize(GetWorldSpaceViewDir(i.positionWS))));
                float4 moments = Moments(i.water.z);
                float much = BrokenAt(i.at.xy).y;
                clip(Mask(i.water.w, WaterAbout(i.water.x, i.water.y, i.ring.z, moments), Strands(i.water.x, i.water.y, i.ring.z, moments, i.ring.w, much), i.water.z, i.ring.xy, facing, much,
                          Threads(i.water.x, i.ring.w, i.water.y, moments, i.at.z)));
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // (the PC renderer's ambient occlusion and decals take the camera's depth from this prepass)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float4 water : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float4 ring : TEXCOORD3; float3 at : TEXCOORD4; };

            Varyings vert(Attributes a)
            {
                Water w = WaterVertex(a.uv, a.ring);
                Varyings o;
                o.positionWS = TransformObjectToWorld(w.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.water = float4(w.s, w.tw, w.g, w.rope);
                o.normalWS = TransformObjectToWorldNormal(w.normalOS);
                o.ring = float4(a.ring, w.turn, w.aside);
                o.at = w.at;
                return o;
            }

            void frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS)), n = normalize(i.normalWS);
                float facing = dot(n, V);
                float4 moments = Moments(i.water.z);
                float much = BrokenAt(i.at.xy).y;
                clip(Mask(i.water.w, WaterAbout(i.water.x, i.water.y, i.ring.z, moments), Strands(i.water.x, i.water.y, i.ring.z, moments, i.ring.w, much), i.water.z, i.ring.xy, abs(facing), much,
                          Threads(i.water.x, i.ring.w, i.water.y, moments, i.at.z)));
                if (facing < 0) n = -n;
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                outNormalWS = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(n), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
