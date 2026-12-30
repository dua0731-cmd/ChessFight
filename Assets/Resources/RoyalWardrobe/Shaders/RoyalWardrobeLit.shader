// The royal wardrobe's own stuffs in the royal wardrobe's own light (R1154, 2026-12-26). URP 17.3's Lit (its vertex stage, its
// surface input, its light and reflection functions) with what this room needs over it:
//   the room's bounced light   from two small 3D pictures (RoyalWardrobeGlow, ArtSource/PawnRush/RoyalWardrobe/join/bounce.py): for
//                              every metre of the room how much light its walls, floor and vault give back there, from where, and how
//                              much of the chandeliers can be seen from there. So the pits between the lanes and the closets' insides
//                              are dark and the vault is bright, without a baked map on any model. Outside Play, and wherever the
//                              pictures are not there, it is the scene's own ambient light.
//   the shade things stand in  on the two walked floors, from a picture of them seen from above (contact.py); and everywhere, from how near
//                              the next surface is a little further out into the room and overhead (corners.py): shelves, corners, folds
//   what polish mirrors        a floor: what stands there on the way its mirror looks, followed through the same picture, in that thing's own light;
//                              everything else: the room, as far as nothing near stands before it
//   velvet                     its pile catches the light where one looks along it (the metal picture's green)
//   jewels and glass           a hard clear skin over a stone the light goes into and comes out of on its far side (its blue): the
//                              tiara's look the user liked on 12-26 ("보석 쉐이더가 엄청 예뻤고"); and its far facets send the room back
//                              once more, each facet another part of it, so that stones and scent bottles glitter as one walks past
//   polished wood              has a little more of a mirror than paint and cloth do: shellac
//   polished floors            show the closets' lamps as streaks toward the one who looks, as wax on marble does
//   chandeliers, wall lights   stand in the light of their own candles, which hang too close to them to be lights of the game: _EmissionColor.
//                              Wax and cloth take it as they are, brass shows it only where it mirrors what is over it
//   fine gold                  gets duller where its relief is finer than the screen's points, so that it does not flicker
//   signal lamps               glass balls with a light in them: a pale heart, a deep rim
// _SpecColor is the one place in Lit's own numbers that this shader has no use for (the SRP batcher wants them as they are); in it stand
// four of ours: from how near a lamp burns at most (a chandelier's arms hang a metre from its light), how much of the lamps' own
// highlights a polished floor shows, how much of the room it mirrors straight on, and whether it is a lit glass ball.
// Chandeliers are the lights that hang above _RwHigh: only their light is weighed by how much of them can be seen; a lamp in a
// closet or over a shelf lights its own nook whatever hangs above. No light is painted on the models themselves.
Shader "ChessFight/Royal Wardrobe/Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _MetallicGlossMap ("Metal (R), velvet (G), jewel (B), polish (A)", 2D) = "white" {}
        _Metallic ("Metal", Range(0, 1)) = 0
        _Smoothness ("Polish", Range(0, 1)) = 0.5
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Relief strength", Float) = 1
        [HDR] _EmissionColor ("Its own candles' light on it, times its colour", Color) = (0, 0, 0, 1)
        _SpecColor ("Nearest lamp (m), lamps' highlights, mirror, glass ball", Vector) = (0.8, 1, 0, 0)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _DetailNormalMapScale ("The robe on the ironing board (RoyalWardrobeRobe)", Float) = 0
        [HideInInspector] _MainTex ("Colour (old name)", 2D) = "white" {}
        [HideInInspector] _Color ("Tint (old name)", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RoomVertex
            #pragma fragment RoomFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _CLEARCOAT

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            // What RoyalWardrobeGlow sets for the whole room: never a material's own, so outside the material's buffer.
            TEXTURE3D(_RwGlow);         // rgb: the light that comes from all round, on the average; a: how much of the chandeliers' light counts there (over 1 far below them)
            TEXTURE3D(_RwWay);          // xyz: from where most of it comes, and how much of it does (0 .5 .. 1); a: how little of a nook it is there (1: none)
            TEXTURE2D(_RwContact);      // the two walked floors seen from above, 48 x 192 m: how much of the room over them is free; red: down in the hall, green: the lanes
            float4x4 _RwToRoom;         // the world -> the room's frame (metres)
            float4 _RwCorner, _RwSize;  // the pictures' corner in that frame, their size; _RwCorner.w: how far before a surface they are read, _RwSize.w: _RwContact is there
            TEXTURE3D(_RwNear);         // how far away the nearest standing surface is, 1: _RwNearCorner.w metres or more; green: the same without the polished floors
            TEXTURE3D(_RwShown);        // from the same corner: what stands there looks like in the lamps' light, times a, and a: how much of the way it stops; coarser and coarser
            float4 _RwNearCorner, _RwNearSize; // their corner in the room's frame, _RwNear's size; _RwNearCorner.w 0: they are not there
            float4 _RwShownSize;        // _RwShown's size, w: its finest cells to a metre
            float4 _RwShade;            // x: how dark corners are, y: how dark it is under things
            float4 _RwAir;              // rgb: what the darkest corner still gives off; w: how many times a lamp of the fifth rendering layer counts here (RoyalWardrobeLighting.WholeLayer)
            float4 _RwPolish;           // how bright all lamps' highlights together get at most, x: on a polished floor, y: on wood, paint and cloth; z: how blurred a floor's mirror is, w: how strong
            float4 _RwStreak;           // the streaks a lamp leaves on a polished floor: 1 / how far they run toward the one who looks, 1 / how wide they are (as slopes), z: how bright
            float4 _RwTune;             // x: the bounced light's strength (0: no pictures), y: how much darker nooks dull a reflection, z: velvet, w: jewels
            float4 _RwRobeWay, _RwRobeLight; // the lamp for the robe on the ironing board and its irons: the way to it (world), w: how much less they take of the chandeliers; what falls from it (rgb), a: lit
            float4 _RwCloth;            // the robe on the ironing board, x: more sheen on a fold's crest, y: how dark its foot is; freshly ironed, z: how much of the room it mirrors, w: how much paler it is
            float4 _RwWarm;             // rgb: what red velvet's own colour is multiplied with where its pile catches the light
            float _RwHigh;              // above this height (world) a light is a chandelier

            // Lit's own, and in the place of the probes' light, which this room has no use for, how the robe's cloth lies there (RoyalWardrobeRobe.dye).
            Varyings RoomVertex(Attributes input, half4 dye : COLOR)
            {
                Varyings output = LitPassVertex(input);
                output.vertexSH = dye.rgb;
                return output;
            }

            // How a surface answers a light.
            struct Skin
            {
                BRDFData body, coat;
                half coatMask, most, brightest, wax;
                half3 velvet, inside, tint;
                float reach;            // how far a polished floor's mirror looks: a lamp beyond that leaves no highlight
            };

            // The room's own light round a place, for a surface facing n (as much as falls on it, as SampleSH gives it).
            half3 RoomLight(float3 positionWS, half3 n, out half open, out half nook, out half clear)
            {
                open = 1.0h;
                nook = 1.0h;
                clear = 1.0h;
                if (_RwTune.x <= 0.0) return SampleSH(n);
                float3 m = mul((float3x3)_RwToRoom, (float3)n);
                float3 room = mul(_RwToRoom, float4(positionWS, 1.0)).xyz, at = (room + m * _RwCorner.w - _RwCorner.xyz) / _RwSize.xyz;
                float4 glow = SAMPLE_TEXTURE3D_LOD(_RwGlow, sampler_LinearClamp, at, 0);
                float4 from = SAMPLE_TEXTURE3D_LOD(_RwWay, sampler_LinearClamp, at, 0);
                float3 way = from.xyz * 2.0 - 1.0;
                open = (half)max(glow.a, 0.0);
                nook = (half)lerp(1.0, from.a, _RwTune.y);
                if (_RwSize.w > 0.0 && m.y > 0.8)
                {
                    half2 over = (half2)SAMPLE_TEXTURE2D_LOD(_RwContact, sampler_LinearClamp, float2(room.x / 48.0 + 0.5, room.z / 192.0), 0).rg;
                    clear = abs(room.y) < 0.2 ? over.r : abs(room.y - 7.2) < 0.2 ? over.g : 1.0h;
                }
                // Light from one side falls off round a body faster than the plain first harmonics say (Hazel, Geomerics 2015).
                float k = clamp(length(way), 1e-3, 0.98);
                float q = saturate(dot(way, m) / k * 0.5 + 0.5), p = 1.0 + 2.0 * k, a = (1.0 - k) / (1.0 + k);
                return (half3)(glow.rgb * (_RwTune.x * (a + (1.0 - a) * (p + 1.0) * pow(q, p))));
            }

            // Places and ways from here on: in the picture's box (metres), m: the surface's way without its relief.
            half2 NearBy(float3 at)
            {
                return (half2)(SAMPLE_TEXTURE3D_LOD(_RwNear, sampler_LinearClamp, at / _RwNearSize.xyz, 0).rg * _RwNearCorner.w);
            }

            half NearAt(float3 at)
            {
                return NearBy(at).r;
            }

            // What stands about a place, so many metres wide, in the lamps' light: that light times a, and a: how much of the way through there it stops.
            half4 ShownAt(float3 at, float wide)
            {
                return (half4)SAMPLE_TEXTURE3D_LOD(_RwShown, sampler_TrilinearClamp, at / _RwShownSize.xyz, log2(max(wide * _RwShownSize.w, 1.0)));
            }

            // What a polished floor's mirror meets on its way through the room, and its light; a: how much of the mirror that fills. No floor is flat like glass: the
            // further away, the more of what stands there runs together. The first metres go by how near things are, from then on by how much of the way they stop.
            // reach: how far the mirror looks before most of it is filled.
            half4 Met(float3 at, float3 way, out float reach)
            {
                const float Close = 4.0;
                float t = 0.15, wide;
                // the way in before the doorway ends with this floor too (SectionPassage, R1192): from there the mirror looks in through the doorway
                if (at.z < 0.0 && way.z > 0.05) t = max(t, (0.01 - at.z) / way.z);
                reach = 1000.0;
                half3 light = 0.0h;
                half left = 1.0h;
                [loop] for (int i = 0; i < 16 && t < Close && left > 0.03h; i++)
                {
                    float3 p = at + way * t;
                    if (any(p < 0.0) || any(p > _RwNearSize.xyz)) return half4(light, 1.0h - left);
                    float d = NearBy(p).g;
                    wide = (0.14 + 0.07 * t) * _RwPolish.z;
                    half there = left * (half)saturate((wide - d) / (wide * 0.8));
                    if (there > 0.0h)
                    {
                        half4 c = ShownAt(p + way * (d * 0.5), 1.0);
                        light += c.rgb * (there / max(c.a, 0.05h));
                        left -= there;
                        if (left < 0.5h) reach = min(reach, t);
                    }
                    t += max(d * 0.85, wide * 0.55);
                }
                [loop] for (t = min(t, Close); t < 90.0 && left > 0.03h; t += wide)    // along a wall the first steps are short and end sooner
                {
                    float3 p = at + way * t;
                    if (any(p < 0.0) || any(p > _RwNearSize.xyz)) break;
                    wide = (0.14 + 0.07 * t) * _RwPolish.z;
                    half4 c = ShownAt(p, 2.0 * wide);
                    half there = left * (1.0h - sqrt(saturate(1.0h - c.a)));      // half as far as what is looked at is wide
                    light += c.rgb * (there / max(c.a, 0.01h));
                    left -= there;
                    if (left < 0.5h) reach = min(reach, t);
                }
                return half4(light, 1.0h - left);
            }

            // How much of what a surface mirrors comes past the things near it.
            half Past(float3 at, float3 m, float3 way)
            {
                float rise = saturate(dot(way, m));
                float3 far = float3(0.4, 1.0, 2.0), own = 0.1 + far * rise;     // so far from it that way has gone by then: a surface does not shade itself
                float3 from = at + m * 0.1;
                half3 d = half3(NearAt(from + way * far.x), NearAt(from + way * far.y), NearAt(from + way * far.z)) / (half3)min(own * 0.85, far * 0.5);
                return saturate(min(d.x, min(d.y, d.z)));
            }

            // How much of the light comes to a place past the things that stand near it.
            half Free(float3 at, float3 m)
            {
                // an open wall is as far away as one has gone from it; whatever stands beside it is nearer
                half3 about = saturate(half3(NearAt(at + m * 0.34) / 0.31h, NearAt(at + m * 0.8) / 0.75h, NearAt(at + m * 1.9) / 1.8h));
                about = 1.0h - (1.0h - about) * half3(0.45, 0.35, 0.25);
                // toward the chandeliers; what looks down is lit from below
                float3 up = normalize(m * (0.45 + 1.6 * saturate(-m.y)) + float3(0.0, 1.0, 0.0)), from = at + m * 0.1;
                half3 over = saturate(half3(NearAt(from + up * 0.45) / 0.27h, NearAt(from + up) / 0.6h, NearAt(from + up * 2.0) / 1.2h));
                return lerp(1.0h, about.x * about.y * about.z, (half)_RwShade.x) * lerp(1.0h, min(over.x, min(over.y, over.z)), (half)_RwShade.y);
            }

            // Polish that a relief finer than the screen's points would only make flicker is taken away.
            half Calmed(half3 n, half smoothness)
            {
                float3 dx = ddx((float3)n), dy = ddy((float3)n);
                float rough = 1.0 - smoothness, spread = min(0.25 * (dot(dx, dx) + dot(dy, dy)), 0.18);
                return (half)(1.0 - sqrt(sqrt(saturate(rough * rough * rough * rough + spread))));
            }

            // Wax on marble is never quite even: a lamp in it runs out into a long streak toward the one who looks and stays narrow across.
            half Streak(half3 n, half3 l, half3 v)
            {
                float3 h = (float3)l + (float3)v;
                float2 lean = h.xz / max(h.y, 0.05) - (float2)n.xz / max((float)n.y, 0.3), to = normalize((float2)v.xz + 1e-4);
                float along = dot(lean, to) * _RwStreak.x, across = (lean.x * to.y - lean.y * to.x) * _RwStreak.y, q = 1.0 + along * along + across * across;
                return (half)(1.0 / (q * q));
            }

            // open: how much of the light comes there; mirrored: whether the lamp itself is seen in the surface; shine: the highlights so far.
            half3 Answer(Skin s, Light light, half3 n, half3 v, half open, half mirrored, inout half3 shine)
            {
                light.distanceAttenuation = min(light.distanceAttenuation, s.most);
                half3 power = light.color * (light.distanceAttenuation * light.shadowAttenuation * open);
                light.shadowAttenuation *= open;
                half3 c;
                if (s.coatMask > 0.0h) c = LightingPhysicallyBased(s.body, s.coat, light, n, v, s.coatMask, false);
                else
                {
                    half3 falls = power * saturate(dot(n, light.direction));
                    shine += falls * s.body.specular * (mirrored * DirectBRDFSpecular(s.body, n, light.direction, v));
                    if (s.wax * mirrored > 0.0h) shine += power * (s.wax * mirrored * Streak(n, light.direction, v));
                    c = falls * s.body.diffuse;
                }
                half side = dot(n, light.direction) * 0.5h;
                c += power * s.velvet * (0.5h + side);
                half through = 0.5h - side;
                return c + power * s.inside * (through * through);
            }

            float3 LampAt(uint lightIndex)
            {
            #if !USE_CLUSTER_LIGHT_LOOP
                lightIndex = GetPerObjectLightIndex(lightIndex);
            #endif
            #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                return _AdditionalLightsBuffer[lightIndex].position.xyz;
            #else
                return _AdditionalLightsPosition[lightIndex].xyz;
            #endif
            }

        #if defined(_CLEARCOAT)
            #define LOOKS 5
        #else
            #define LOOKS 3
        #endif

            half4 RoomFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                half2 kind = 0.0h;      // velvet, jewel
            #if defined(_METALLICSPECGLOSSMAP)
                kind = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv).gb;
            #endif
                half crest = 0.0h, foot = 0.0h, satin = 0.0h;
                if (_DetailNormalMapScale > 0.5h)
                {
                    crest = saturate(input.vertexSH.r * 2.0h - 1.0h);
                    foot = saturate(1.0h - input.vertexSH.r * 2.0h);
                    satin = input.vertexSH.g * saturate(kind.x * 1.5h);     // its velvet, not its gold
                    surface.normalTS = lerp(surface.normalTS, half3(0.0, 0.0, 1.0), 0.7h * satin);
                    surface.albedo *= (1.0h + satin * (half)_RwCloth.w) * lerp(half3(1.0, 1.0, 1.0), (half3)_RwWarm.rgb, saturate(crest * kind.x * 1.5h + satin));
                    surface.smoothness = lerp(surface.smoothness, 0.62h, satin);
                }

                InputData inputData;
                InitializeInputData(input, surface.normalTS, inputData);
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surface, inputData);
            #endif
                half3 n = inputData.normalWS, v = inputData.viewDirectionWS;
                half facing = saturate(dot(n, v));
                surface.smoothness = Calmed(n, surface.smoothness);

                Skin skin;
                half away = 1.0h - facing;
                // The ends of a pile's threads are paler than its depth; red ones turn salmon there, as in the concept art, not pink.
                half most = max(surface.albedo.r, 0.01h), red = saturate(1.2h - 4.0h * surface.albedo.g / most) * saturate(2.5h - 2.5h * surface.albedo.b / most);
                skin.velvet = lerp(surface.albedo, sqrt(surface.albedo), 0.5h) * (kind.x * away * away * away * (half)_RwTune.z * (1.0h + crest * (half)_RwCloth.x) * (1.0h - 0.7h * satin));
                skin.velvet *= lerp(half3(1.0, 1.0, 1.0), (half3)_RwWarm.rgb, red);
                skin.most = rcp(max(_SpecColor.x * _SpecColor.x, 0.01h));
                // enamel (.2) has only a stone's clear skin: no light from behind comes through it, as it does through stones (1) and pearls (.3)
                skin.inside = sqrt(surface.albedo) * (kind.y * smoothstep(0.2h, 0.28h, kind.y) * facing * (half)_RwTune.w);
                // Polished wood right in the lamps' mirror glows in its own colour, however many of them there are: it does not burn white. A floor shows them as they are.
                bool floors = _SpecColor.z > 0.0h;
                skin.brightest = lerp(max((half)(floors ? _RwPolish.x : _RwPolish.y) * (1.0h + 2.0h * satin), 0.01h), 16.0h, surface.metallic);
                skin.tint = floors ? 1.0h : lerp(sqrt(surface.albedo / max(Max3(surface.albedo.r, surface.albedo.g, surface.albedo.b), 0.01h)), 1.0h, surface.metallic);
                skin.reach = 1000.0;
                skin.wax = 0.0h;
                skin.coatMask = 0.0h;
                skin.coat = (BRDFData)0;
            #if defined(_CLEARCOAT)
                surface.clearCoatMask = skin.coatMask = smoothstep(0.05h, 0.25h, kind.y);
                surface.clearCoatSmoothness = 0.96h;
            #endif
                InitializeBRDFData(surface, skin.body);
                skin.coat = CreateClearCoatBRDFData(surface, skin.body);

                bool measured = _RwTune.x > 0.0 && _RwNearCorner.w > 0.0;
                float3 place = mul(_RwToRoom, float4(inputData.positionWS, 1.0)).xyz - _RwNearCorner.xyz;
                float3 m = mul((float3x3)_RwToRoom, normalize((float3)input.normalWS));

                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
                half open, nook, clear;
                half3 around = RoomLight(inputData.positionWS, n, open, nook, clear);
                half fresnel = Pow4(away);
                half3 mirrored = reflect(-v, n), plain = skin.body.specular + 0.045h * smoothstep(0.4h, 0.6h, surface.smoothness) * (1.0h - surface.metallic) + satin * (half)_RwCloth.z;
                skin.body.specular = max(plain, _SpecColor.z * (half)_RwPolish.w);
                if (floors) skin.body.diffuse *= 1.0h - lerp(skin.body.specular, 1.0h, fresnel);    // what it mirrors it does not show of itself
                float3 look = mul((float3x3)_RwToRoom, (float3)mirrored);
                half past = 1.0h;
                half4 met = 0.0h;
                if (measured && floors && m.y > 0.9) met = Met(place + m * 0.1, look, skin.reach);
                else if (measured) past = Past(place, m, look);
                // The looks into the room's pictures (its reflection probes) that this place needs, each with its way, its roughness and its share. They are taken together
                // in one loop: each is a loop through the probes near by, and seven of them written out made the shader half as long again.
                half4 ways[LOOKS];
                half shares[LOOKS];
                ways[0] = ways[1] = ways[2] = half4(mirrored, skin.body.perceptualRoughness);
                shares[0] = shares[1] = shares[2] = 0.0h;
                if (!floors) shares[0] = nook;
                else if (met.a < 0.9h)
                {
                    // where the chandeliers are seen from, the floor shows them, however little light comes back to it from the walls
                    half seen = min(open, 1.0h);
                    if (measured && m.y > 0.9)
                    {
                        // what the mirror met nothing on is a way out through a doorway: of the room's picture, taken from its middle, only the light that comes from there
                        ways[0].w = 0.85h;
                        shares[0] = seen;
                    }
                    else
                    {
                        ways[1].xyz = normalize(half3(mirrored.x, mirrored.y * 0.55h, mirrored.z));
                        ways[2].xyz = normalize(half3(mirrored.x, mirrored.y * 1.7h, mirrored.z));
                        shares[0] = 0.4h * seen;
                        shares[1] = shares[2] = 0.3h * seen;
                    }
                }
            #if defined(_CLEARCOAT)
                // on a stone's skin; and into the stone, back from its far side and out again: a facet turned a little shows a place far away from what its neighbour shows
                ways[3] = half4(mirrored, skin.coat.perceptualRoughness);
                ways[4] = half4(normalize(v + 3.0h * (n - v * dot(n, v))), 0.22h);
                shares[3] = skin.coatMask > 0.0h ? past * nook : 0.0h;
                shares[4] = skin.coatMask > 0.0h ? smoothstep(0.45h, 0.7h, kind.y) * 0.55h * (half)_RwTune.w * nook : 0.0h;
            #endif
                half3 shown = 0.0h, onSkin = 0.0h, within = 0.0h;
                [loop] for (int k = 0; k < LOOKS; k++)
                {
                    if (shares[k] <= 0.0h) continue;
                    half3 seen = shares[k] * GlossyEnvironmentReflection(ways[k].xyz, inputData.positionWS, ways[k].w, 1.0h, inputData.normalizedScreenSpaceUV);
                    if (k < 3) shown += seen;
                    else if (k == 3) onSkin = seen;
                    else within = seen;
                }
                if (floors) shown = met.a < 0.9h ? shown * (1.0h - met.a) + met.rgb : met.rgb / max(met.a, 0.9h);
                else if (past < 1.0h)
                {
                    half4 thing = ShownAt(place + m * 0.1 + look * 0.7, 1.0);
                    shown = lerp(thing.rgb / max(thing.a, 0.05h), shown, past);
                }
                // the concept art's brass stands out from the dark wood it is set in; on paint, wood and cloth the pale vault, mirrored whole, would lie as a grey veil
                shown *= floors ? 1.0h : lerp(0.8h, 1.6h, surface.metallic);
                // and it stays brass where one looks along it: a bare mirror there would lie as a white rim round every handle
                shown *= lerp(1.0h, plain / max(Max3(plain.r, plain.g, plain.b), 0.01h), surface.metallic * fresnel);
                half3 c = EnvironmentBRDF(skin.body, around, shown, fresnel);
                c += around * (skin.velvet + skin.inside * 0.4h);
            #if defined(_CLEARCOAT)
                // without a condition, for all but stones it changes nothing: with one more "has it a clear skin?" here the DirectX 11 compiler took a minute for a variant, not four seconds
                c = (c + surface.albedo * within) * (1.0h - (kDielectricSpec.x + kDielectricSpec.a * fresnel) * skin.coatMask) + EnvironmentBRDFClearCoat(skin.coat, skin.coatMask, onSkin, fresnel);
            #endif
                c *= ao.indirectAmbientOcclusion;
                half heart = facing * facing, over = saturate(mirrored.y * 0.5h + 0.5h);
                half3 own = _EmissionColor.rgb * lerp(1.0h, 0.08h + 0.92h * over * over * over, surface.metallic) * lerp(surface.albedo, surface.albedo * (0.25h + 1.1h * heart) + 0.05h * heart * heart * heart, _SpecColor.w);
                skin.body.specular = plain * (_SpecColor.y * past);
                // A chandelier is metres wide, not a point: from polished stone or lacquer it comes back as a soft glow, never as one small white spot. Metal keeps its
                // sparks, and so does a stone's clear skin.
                half broad = max(skin.body.roughness, 0.12h * (1.0h - surface.metallic));
                skin.body.roughness2 = broad * broad;
                skin.body.roughness2MinusOne = skin.body.roughness2 - 1.0h;
                skin.body.normalizationTerm = broad * 4.0h + 2.0h;

                half3 shine = 0.0h;
                half4 shadowMask = half4(1, 1, 1, 1);
                Light sun = GetMainLight(inputData, shadowMask, ao);    // no streak of its own: it stands behind the doorway
            #if defined(_LIGHT_LAYERS)
                uint layers = GetMeshRenderingLayer();
                if (IsMatchingLightLayer(sun.layerMask, layers))
            #endif
                    c += Answer(skin, sun, n, v, 1.0h, 1.0h, shine);

            #if defined(_LIGHT_LAYERS)
                // The chandeliers hang right above the robe and the irons: in their light no fold shows, so these take only a part of it.
                if ((layers & 8u) != 0u) open *= 1.0h - (half)_RwRobeWay.w;
                // The robe's lamp (RoyalWardrobeLighting.RobeLayer): not hung in the scene, or it would burn the pieces that run over the robe white.
                if ((layers & 8u) != 0u && _RwRobeLight.a > 0.0)
                {
                    Light robe = (Light)0;
                    robe.direction = (half3)_RwRobeWay.xyz;
                    robe.color = (half3)_RwRobeLight.rgb * ao.directAmbientOcclusion;
                    robe.distanceAttenuation = 1.0;
                    robe.shadowAttenuation = 1.0h;
                    c += Answer(skin, robe, n, v, 1.0h, 1.0h, shine);
                }
            #endif

            #if defined(_ADDITIONAL_LIGHTS)
                // The closets' lamps alone run out into streaks: the great ones cast shadows, and those would cut hard shapes into a glow that wide.
                half waxed = floors && n.y > 0.8h ? _SpecColor.y * (half)_RwStreak.z * (0.15h + 0.85h * away * away) : 0.0h;
                uint pixelLightCount = GetAdditionalLightsCount();
                // no loop for further suns, as Lit has one: a course has a single one (ZoneLightMixer)
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
                    #if defined(_LIGHT_LAYERS)
                    bool closets = (light.layerMask & 16u) != 0u;
                    if (closets) light.color *= (half)max(_RwAir.w, 1.0);
                    skin.wax = closets ? waxed : 0.0h;
                    if (IsMatchingLightLayer(light.layerMask, layers))
                    #endif
                    {
                        // how much of a chandelier is seen from here is reckoned; the small lamps burn close to what they light
                        float3 lamp = LampAt(lightIndex);
                        half seen = floors ? 1.0h - (half)smoothstep(0.8, 2.5, distance(lamp, inputData.positionWS) - skin.reach) : 1.0h;
                        c += Answer(skin, light, n, v, lamp.y > _RwHigh ? open : 1.0h, seen, shine);
                    }
                LIGHT_LOOP_END
            #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                c += inputData.vertexLighting * skin.body.diffuse;
            #endif

                shine *= skin.tint;
                c += shine / (1.0h + Max3(shine.r, shine.g, shine.b) / skin.brightest);
                c = c * ((measured ? clear * Free(place, m) : clear) * (1.0h - foot * (half)_RwCloth.y)) + own + (half3)_RwAir.rgb;
                return half4(MixFog(c, inputData.fogCoord), 1.0h);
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
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
