// The look of the pawn and the chess pieces (JY 11-09: Tripo's cartoon shader, "카툰 느낌을 유지하되 조금만 더
// 부드러우면", then the studio render that matched the design sheet: a big soft key light, warm shadows, low contrast).
// A soft cel shade, lit the same on every map:
//   - the main light wraps round the form and steps softly into shade (_Wrap, _ShadeEdge, _ShadeSoftness); the shade is
//     not dark grey but the colour times a warm tint (_ShadeColor), and cast shadows fall into that same shade
//   - the sky's ambient on top, held down (_Ambient), a soft highlight (_Gloss) and a thin rim on the lit side
//   - other lights add their own soft step, without the shade floor
//   - with the stripe atlas (RigWork/scripts/pieces/game_export.py: eight stripes across u - body, hands and feet, eye,
//     glint, blush, brow, two spare) the face reads as drawn: eyes glossy (_EyeGloss), eyes, glints and blush partly
//     self-lit (_EyeEmit, _GlintEmit, _BlushEmit) so they keep their colour on the shaded side. _Stripes off for a
//     painted texture (the king's and queen's).
// Look A (JY 11-12, "a로 갈게", against the old textured pieces: the new ones looked "too new"): the cream a tone
// toward the old beige (_BodyTint), deeper and softer shade, hands and feet in a warm dark grey whose highlight shows
// their round shape (_LimbColor, _LimbGloss) instead of flat black. The defaults are the white team's; CharacterLook
// sets each team's. The teams are two materials on the same mesh: white (cream body, black eyes, white glints) and
// black (charcoal body), Resources/PieceModels/Black. Shadows and depth as ChessFight's other URP shaders.
// JY-gfx (2026-11-24, JY: "캐릭터도 ... 스무스 쉐이딩 ... 캐릭터 쉐이더도 더 잘 어울리게, 예쁘게"): a second light, on while
// the global _GfxCharacter is 1 (ChessFight.Game.GameCharacters, which also gives the pieces smooth normals): a wide
// soft shade over the round form, a warm band where light turns to shade, the world's own sky light in the shade (the
// map's), ambient occlusion, a lacquer highlight, the place's reflections at the edges, and the sun's rim on the
// silhouette when it is behind the piece (the round's cameras look into the light). _GfxCharacterLook: x sky light,
// y highlight, z rim, w reflections. 0 keeps Look A as it was.
// R1237 (the user 12-31, Sword Fight): _HitFlash whitens a cut piece's whole body for a moment (SwordFightSkillFx.BodyFlash),
// and the global _CharacterRimLift (rgb, 0 but in Sword Fight: SwordFightMatch) adds a rim without any light, more on a dark
// body, so that it does not sink into a dark background.
// R1239 R1241 (the user 12-31): behind whatever hides it the follow camera's copy of the piece (CameraSilhouette) is blended a
// little, by _Seen; everywhere else the defaults leave it opaque.
Shader "ChessFight/Character"
{
    Properties
    {
        [MainTexture] _BaseMap ("Colours (stripe atlas or texture)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade (multiplies the colour)", Color) = (0.58, 0.48, 0.46, 1)
        _ShadeEdge ("Where the shade starts", Range(0, 1)) = 0.45
        _ShadeSoftness ("Shade edge softness", Range(0.01, 0.5)) = 0.35
        _Wrap ("Light wrap", Range(0, 1)) = 0.15
        _Ambient ("Sky ambient", Range(0, 1)) = 0.3
        _Gloss ("Highlight", Range(0, 1)) = 0.1
        _GlossSize ("Highlight tightness", Range(4, 128)) = 24
        _RimColor ("Rim colour", Color) = (1, 0.95, 0.88, 1)
        _Rim ("Rim", Range(0, 1)) = 0.1
        [ToggleUI] _Stripes ("Stripe atlas (face details)", Float) = 1
        _BodyTint ("Body tint (stripe atlas)", Color) = (0.94, 0.91, 0.95, 1)
        _LimbColor ("Hands and feet colour (alpha: use it)", Color) = (0.19, 0.17, 0.165, 1)
        _LimbGloss ("Hands and feet highlight", Range(0, 1)) = 0.45
        _EyeGloss ("Eye highlight (a small spot)", Range(0, 2)) = 0.6
        _EyeEmit ("Eyes self-lit", Range(0, 1)) = 0.2
        _GlintEmit ("Glints self-lit", Range(0, 1)) = 0.5
        _BlushEmit ("Blush self-lit", Range(0, 1)) = 0.15
        [ToggleUI] _OwnLights ("Only the lights that share a rendering layer (the lobby's party)", Float) = 0
        [HideInInspector] _HitFlash ("Hit flash", Range(0, 1)) = 0
        [HideInInspector] _Seen ("How much of it is drawn over what is there", Range(0, 1)) = 1
        [HideInInspector] _SeenSrc ("Source blend", Float) = 1
        [HideInInspector] _SeenDst ("Destination blend", Float) = 0
        [HideInInspector] _SeenRef ("Only on this stencil bit", Float) = 0
        [HideInInspector] _SeenComp ("Stencil compare (8: anywhere)", Float) = 8
        _SkyShare ("Share of the place's sky light and reflections (0: only its own lamps)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _ShadeColor, _RimColor, _BodyTint, _LimbColor;
        half _ShadeEdge, _ShadeSoftness, _Wrap, _Ambient, _Gloss, _GlossSize, _Rim;
        half _Stripes, _LimbGloss, _EyeGloss, _EyeEmit, _GlintEmit, _BlushEmit, _OwnLights, _SkyShare, _HitFlash, _Seen;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SeenSrc] [_SeenDst], One OneMinusSrcAlpha
            Stencil { Ref [_SeenRef] ReadMask [_SeenRef] WriteMask 0 Comp [_SeenComp] }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            float _GfxCharacter;
            float4 _GfxCharacterLook;
            float4 _GfxCharacterTone;
            float4 _CharacterRimLift;
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // One light, softly stepped. The main light's shade keeps the colour times _ShadeColor (the warm fill the
            // design's studio light gives); another light adds nothing on its far side. The eyes' highlight is four
            // times tighter: as wide as the body's, it lit a whole flat eye grey.
            half3 Shade(Light light, float3 n, float3 v, half3 albedo, half gloss, half size, half floorShade)
            {
                half wrapped = (dot(n, light.direction) + _Wrap) / (1 + _Wrap);
                half lit = smoothstep(_ShadeEdge - _ShadeSoftness, _ShadeEdge + _ShadeSoftness, wrapped) * light.shadowAttenuation;
                half3 diffuse = albedo * lerp(_ShadeColor.rgb * floorShade, half3(1, 1, 1), lit);
                float3 h = SafeNormalize(light.direction + v);
                half spec = pow(saturate(dot(n, h)), size) * gloss * lit;
                half rim = pow(1 - saturate(dot(n, v)), 4) * _Rim * lit;
                return (diffuse + spec + rim * _RimColor.rgb) * light.color * light.distanceAttenuation;
            }

            // JY-gfx: one light over the round form. A wide soft step (the smooth normals carry the shape), a warm band
            // where light turns to shade, a lacquer highlight, and the light's rim on the silhouette when it is behind
            // the piece (rimK: the main light only).
            half3 ShadeGfx(Light light, float3 n, float3 v, half3 albedo, half gloss, half size, half rimK)
            {
                half nl = dot(n, light.direction);
                half lit = smoothstep(-0.15, 0.65, nl) * light.shadowAttenuation;
                half band = saturate(lit * (1.0 - lit) * 4.0);
                half3 diffuse = albedo * (lit + band * 0.12 * half3(1.0, 0.55, 0.4));
                float3 h = SafeNormalize(light.direction + v);
                half spec = pow(saturate(dot(n, h)), size) * gloss * lit;
                half back = saturate(dot(-v, light.direction));
                half rim = pow(1.0 - saturate(dot(n, v)), 3.0) * back * rimK * light.shadowAttenuation;
                return (diffuse + spec + rim * (albedo * 1.2 + 0.4)) * light.color * light.distanceAttenuation;
            }

            // R1135: with _OwnLights a piece takes only the lights that share a rendering layer with it, so the lobby lights its
            // party apart from the hall. Off (everywhere else) every light counts, as before.
            half Mine(Light light)
            {
                return _OwnLights < 0.5 || (light.layerMask & GetMeshRenderingLayer()) != 0 ? 1 : 0;
            }

            // R1237: the rim that needs no light, then the hit's white over everything.
            half3 Lifted(half3 c, half3 albedo, float3 n, float3 v)
            {
                half edge = pow(1.0 - saturate(dot(n, v)), 3.0);
                half dark = 1.0 - 0.7 * saturate(dot(albedo, half3(0.299, 0.587, 0.114)) * 1.6);
                c += _CharacterRimLift.rgb * edge * dark;
                return lerp(c, half3(1.0, 0.97, 0.9), saturate(_HitFlash) * (0.75 + 0.25 * edge));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.uv, _BaseMap)).rgb * _BaseColor.rgb;
                float3 n = NormalizeNormalPerPixel(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // the parts by the stripe their faces sit on
                half stripe = _Stripes > 0.5 ? floor(saturate(i.uv.x) * 7.999) : -1;
                half body = stripe == 0 ? 1 : 0;
                half limb = stripe == 1 ? 1 : 0;
                half eye = (stripe == 2 || stripe == 5) ? 1 : 0;
                half emit = eye * _EyeEmit + (stripe == 3 ? _GlintEmit : 0) + (stripe == 4 ? _BlushEmit : 0);
                albedo = lerp(albedo, albedo * _BodyTint.rgb, body);
                albedo = lerp(albedo, _LimbColor.rgb, limb * _LimbColor.a);
                half gloss = lerp(lerp(_Gloss, _EyeGloss, eye), _LimbGloss, limb);
                half size = _GlossSize * (1 + 3 * eye);

                half4 shadowMask = half4(1, 1, 1, 1);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, shadowMask);

                if (_GfxCharacter > 0.5)
                {
                    half4 look = _GfxCharacterLook;
                    // The body's colour as the Tripo-textured pieces had it: part of the way to grey, toward a warm grey
                    // beige (_GfxCharacterTone: x how far to grey, yzw the tint). Eyes, glints, blush, hands and feet keep theirs.
                    half toneK = _Stripes > 0.5 ? body : 0.5;
                    half luma = dot(albedo, half3(0.299, 0.587, 0.114));
                    albedo = lerp(albedo, lerp(albedo, luma.xxx, _GfxCharacterTone.x) * _GfxCharacterTone.yzw, toneK);
                    half glossG = lerp(lerp(look.y, _EyeGloss, eye), _LimbGloss, limb);
                    half sizeG = lerp(40.0, _GlossSize * 4.0, eye);
                    float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half3 g = ShadeGfx(mainLight, n, v, albedo, glossG, sizeG, look.z) * Mine(mainLight);
                    #if defined(_ADDITIONAL_LIGHTS)
                    InputData gi = (InputData)0;
                    gi.positionWS = i.positionWS;
                    gi.normalWS = n;
                    gi.viewDirectionWS = v;
                    gi.normalizedScreenSpaceUV = screenUV;
                    uint gCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light lamp = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                        g += ShadeGfx(lamp, n, v, albedo, glossG, sizeG, 0) * Mine(lamp);
                    }
                    #endif
                    {
                        InputData inputData = gi;
                        uint pixelLightCount = gCount;
                        LIGHT_LOOP_BEGIN(pixelLightCount)
                            Light lamp = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                            g += ShadeGfx(lamp, n, v, albedo, glossG, sizeG, 0) * Mine(lamp);
                        LIGHT_LOOP_END
                    }
                    #endif
                    half ao = 1.0;
                    #if defined(_SCREEN_SPACE_OCCLUSION)
                    ao = GetScreenSpaceAmbientOcclusion(screenUV).indirectAmbientOcclusion;
                    #endif
                    // The world's sky light in the shade, a little warmer than the sky (the warm ground and walls bounce
                    // into it), so a cream piece stays cream on its shaded side.
                    g += (SampleSH(n) * half3(1.08, 1.0, 0.9) + half3(0.07, 0.06, 0.05)) * albedo * look.x * ao * _SkyShare;
                    // The place's reflections at the edges, as lacquer (less on the hands and feet).
                    half fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                    half3 env = GlossyEnvironmentReflection(reflect(-v, n), i.positionWS, 0.35, ao, screenUV);
                    g += env * (0.04 + 0.96 * fresnel) * look.w * (1.0 - 0.5 * limb) * _SkyShare;
                    g = lerp(g, albedo, saturate(emit));
                    g = Lifted(g, albedo, n, v);
                    g = MixFog(g, i.fog);
                    return half4(g, _Seen);
                }

                half3 c = Shade(mainLight, n, v, albedo, gloss, size, 1);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    c += Shade(GetAdditionalLight(lightIndex, i.positionWS, shadowMask), n, v, albedo, gloss, size, 0);
                }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    c += Shade(GetAdditionalLight(lightIndex, i.positionWS, shadowMask), n, v, albedo, gloss, size, 0);
                LIGHT_LOOP_END
                #endif

                c += SampleSH(n) * albedo * _Ambient;
                c = lerp(c, albedo, saturate(emit));
                c = Lifted(c, albedo, n, v);
                c = MixFog(c, i.fog);
                return half4(c, _Seen);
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
    FallBack Off
}
