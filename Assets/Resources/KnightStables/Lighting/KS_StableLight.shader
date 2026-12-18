// R1072 (2026-12-17; the user: the four new maps without a light of their own each get "a lighting shader from the concept
// art's lighting, with game math"): the knight stables' own light, drawn as volumes over what the camera already sees.
// The concept art (KnightStablesConcept / KnightStablesExact PROMPT and NOTES: "clear neutral daylight, soft shadows, clean
// blue sky", "soft warm grey-brown shade", "no fog, no light shafts, not dark, no yellow or sepia cast") lights the stables
// with the day's sun only; what a plain forward renderer leaves out is the light that sun throws back up off the sand, the
// straw and the hay under the roofs (the shade there reads warm brown, never black), and the few warm sources of the
// place: the forge's hearth behind its yard door, and the stall light coming up through a hay hatch while its lid hangs open.
//
// Each volume is a box (KnightStablesLighting.cs makes them, sets their strength every frame) drawn back faces only, so it
// works with the camera inside it. Per pixel the scene's depth gives the surface the camera sees there and its normal
// (from the depth's screen derivatives, the royal vault's window shafts' way); the light reaching that surface is worked
// out and laid on with Blend DstColor One:
//     out = dst * (1 + E)
// i.e. the surface's colour scaled by (its light + E) / its light: what a light does to a lit surface (colour = albedo x
// irradiance), with E counted in units of the shade's own irradiance - an approximation (a sunlit face gets the same
// fraction as a shaded one), cheap and with no G-buffer. Two kinds (keyword _KS_BOUNCE):
//   lamp    a point light at _LightPos, reach _Radius:
//             falloff  windowed inverse square (Karis 2013): saturate(1 - (d/r)^4)^2 / (d^2 + 1)
//                      - physical 1/d^2 near the light, exactly 0 at the reach, no singularity at the bulb
//             diffuse  wrapped Lambert: saturate((N.L + w) / (1 + w)), w = _Wrap - the soft stylized terminator of the
//                      concept's "soft shadows"
//             specular normalized Blinn-Phong (n + 8) / (8 pi) (N.H)^n N.L with Schlick's Fresnel F0 + (1 - F0)(1 - V.H)^5,
//                      F0 0.04 (wood, stone, straw are dielectrics), a small share (_Spec)
//   bounce  the floor under a roof, sunlit, lighting what faces it: the floor seen as an infinite Lambertian plane below the
//           point, whose view factor for a face with normal N is (1 - N.y) / 2 (1 facing straight down, 1/2 upright, 0 the
//           floor itself), thinned with the height over that floor as exp(-h / H) (an exponential height falloff, H =
//           _Height): the undersides of eaves, beams, horses' necks and the pawns' own lower halves lift out of black.
// The box's sides fade over _Edge metres (a smoothstep), so no volume ever shows its edge. Nothing here is a judgment:
// pictures only, every PC its own. Cost: one depth read and some 40 instructions per covered pixel, 9 small boxes.
Shader "ChessFight/Knight Stables Light"
{
    Properties
    {
        _Color ("Light colour (linear)", Color) = (1, 0.86, 0.66, 1)
        _Intensity ("Strength (set every frame: the zone's weight x flicker x the device's state)", Float) = 0
        _LightPos ("Lamp: position (world)", Vector) = (0, 0, 0, 0)
        _Radius ("Lamp: reach (m)", Float) = 3
        _Wrap ("Lamp: diffuse wrap (0 Lambert)", Range(0, 1)) = 0.25
        _Gloss ("Lamp: Blinn-Phong exponent", Float) = 24
        _Spec ("Lamp: specular share", Range(0, 1)) = 0.25
        _GroundY ("Bounce: the lit floor's height (world)", Float) = 0
        _Height ("Bounce: height over the floor it falls to 1/e (m)", Float) = 3
        _Edge ("Soft edge of the box (m)", Float) = 1.5
        _Max ("Largest gain (E)", Float) = 3
    }
    SubShader
    {
        // After the opaque pass and its depth copy (the renderers' copy depth: after opaques), before the transparent
        // things (water, smoke, flames at 3000): the light falls on the opaque surfaces only.
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-400" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "StableLight"
            Blend DstColor One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _KS_BOUNCE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _LightPos;
                float _Intensity, _Radius, _Wrap, _Gloss, _Spec, _GroundY, _Height, _Edge, _Max;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // The world point the scene's depth puts at this screen uv.
            float3 SceneAt(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            }

            // Karis' windowed inverse square: 1/(d^2 + 1) near the light, exactly 0 at the reach r (KnightStablesLighting.Falloff).
            float Falloff(float d2, float r)
            {
                float x = d2 / (r * r);              // (d/r)^2
                float win = saturate(1 - x * x);     // 1 - (d/r)^4
                return win * win / (d2 + 1);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 dir = normalize(i.positionWS - cam);
                // The surface the camera sees here (the scene's depth at this pixel) and its normal.
                // R1072 (12-18 Steam test, "이상한 줄무늬"): the normal from this pixel's nearer neighbour on each axis (4 more
                // depth reads), not ddx/ddy of the 2x2 pixel quad - a quad across a depth edge (a plank's edge, a bale's, a
                // piece's outline) mixed the near and the far surface into a normal at right angles to the view, and the
                // light lifted a dashed bright fringe along every edge.
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS), px = 1.0 / _ScaledScreenParams.xy;
                float3 P = SceneAt(uv);
                float3 xl = SceneAt(uv - float2(px.x, 0)), xr = SceneAt(uv + float2(px.x, 0));
                float3 yd = SceneAt(uv - float2(0, px.y)), yu = SceneAt(uv + float2(0, px.y));
                float3 ax = dot(xr - P, xr - P) < dot(P - xl, P - xl) ? xr - P : P - xl;
                float3 ay = dot(yu - P, yu - P) < dot(P - yd, P - yd) ? yu - P : P - yd;
                float3 N = SafeNormalize(cross(ay, ax));
                if (dot(N, dir) > 0) N = -N;

                // Inside the box, its sides soft: the distance (m) to the nearest face, smoothstepped over _Edge.
                float3 p = mul(GetWorldToObjectMatrix(), float4(P, 1)).xyz;
                float4x4 o2w = GetObjectToWorldMatrix();
                float3 size = float3(length(o2w._m00_m10_m20), length(o2w._m01_m11_m21), length(o2w._m02_m12_m22));
                float3 inner = (0.5 - abs(p)) * size;
                float edge = saturate(min(min(inner.x, inner.y), inner.z) / max(_Edge, 1e-3));
                if (edge <= 0 || _Intensity <= 0) return 0;
                edge = edge * edge * (3 - 2 * edge);

            #if defined(_KS_BOUNCE)
                // The sunlit floor below as an infinite Lambertian plane: view factor (1 - N.y) / 2, thinned with height.
                float h = max(P.y - _GroundY, 0);
                float E = 0.5 * (1 - N.y) * exp(-h / max(_Height, 1e-3));
            #else
                float3 L = _LightPos.xyz - P;
                float d2 = dot(L, L);
                float3 l = L * rsqrt(max(d2, 1e-6));
                float3 V = -dir;
                float nl = dot(N, l);
                float diffuse = saturate((nl + _Wrap) / (1 + _Wrap));
                float3 H = normalize(l + V);
                float nh = saturate(dot(N, H));
                float fresnel = 0.04 + 0.96 * pow(1 - saturate(dot(V, H)), 5);
                float specular = fresnel * (_Gloss + 8) / (8 * PI) * pow(nh, _Gloss) * saturate(nl);
                float E = Falloff(d2, _Radius) * (diffuse + _Spec * specular);
            #endif
                float3 gain = min(_Color.rgb * (_Intensity * E * edge), _Max);
                return half4(gain, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
