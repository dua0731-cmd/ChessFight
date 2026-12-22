// R1080 (12-17, the flag drill yard's own light): the yard's surfaces lit as the concept sheets light them (FD_C1 - C3,
// EP_1 v2): a clear late morning on a high limestone yard - a warm sun high behind the left shoulder, a blue sky over
// everything, short soft shadows that never go black because the sand and the cream stone throw the sun back up, a gloss
// on the brass finials, the far hills stepped back into blue air. FlagDrillYardLighting swaps the yard's URP Lit and
// ChessFight/WorldTiled materials for twins on this shader in Play (the assets are never touched) and sets the yard's
// globals below every frame; the scene-wide parts (the sun's colour and strength, the sky's ambient light, the linear haze)
// stay the shared mixer's (Game ZoneLight, R734), so this shader reads them as they are and adds only what is the yard's,
// each term times the yard's weight (_FDY_Light.x): at weight 0 it is plain Lambert + Blinn-Phong under the scene's light.
//
// The math (all in the forward pass, per pixel; URP's convention: a light's colour already carries the pi of Lambert):
//   sun diffuse      wrapped Lambert, energy-normalised:  (N.L + w) / (1 + w)^2, clamped at 0  (w = _FDY_Light.y)
//                    - the sun creeps a little past the terminator, as on the sheets' rounded toy figures
//   sun specular     normalised Blinn-Phong:  (n + 8) / 8 * (N.H)^n * F(L.H) * N.L,  n = 2^(10 s + 1)  (s smoothness)
//   Fresnel          Schlick:  F = F0 + (1 - F0)(1 - cos)^5,  F0 = lerp(0.04, albedo, metallic)
//   sky diffuse      the scene's ambient spherical harmonics (the mixer's: the sky's own, so neighbours match exactly)
//   ground bounce    the sunlit sand and limestone as one Lambert plane of albedo rho at the yard's floor: its radiosity
//                    B = rho * E_sun * max(L.y, 0), seen by a surface with normal N under the view factor F = (1 - N.y) / 2
//                    (the lower hemisphere's cosine-weighted share): + F * B * k  (k = _FDY_Light.z, the share of the floor
//                    in sun) - the warm light under the hats' brims, the galleries' soffits and the people's chins
//   sky reflection   the probe at the reflected ray, Schlick at the view angle (URP's own environment term: the reflectivity
//                    lerps to the grazing value by (1 - N.V)^4, over roughness^2 + 1)
//   cloud shadows    the sun's ray through the point carried up to a cloud deck H metres over the floor: q = p.xz + L.xz *
//                    (H - p.y) / L.y, drifted with the flags' wind (FlagDrillYardWind; C# integrates the drift so a change of
//                    wind never jumps), three octaves of value noise (1/2, 1/4, 1/8, each turned 37 degrees), a cloud where
//                    the noise passes 1 - coverage (smoothstep over the softness): the sun times 1 - cloud * darkness
//   height haze      exponential height fog of density a * e^(-b (y - floor)); its optical depth along the eye ray (length d,
//                    rise dy, eye height h0 over the floor) is tau = a d e^(-b h0) (1 - e^(-b dy)) / (b dy), transmittance
//                    e^(-tau); what it scatters in: the sky with a Rayleigh phase 3/4 (1 + cos^2) and the sun with a
//                    Henyey-Greenstein lobe (1 - g^2) / (1 + g^2 - 2 g cos)^(3/2) - blue air with a warm glow toward the sun
// Surfaces: either the URP Lit set the yard's models carry (_BaseMap, _BumpMap, _MetallicGlossMap - the local 3D kit's
// textures, the imported FBX materials, the grey box's colours) or, with _FDY_WORLD, the world-tiled ashlar of the yard's
// walls (ChessFight/WorldTiled's mapping, R1080 12-15 / 12-17: each face reads the picture along its own plane, rows slid,
// two-step parallax, joint shade, broad patches, the tops' own slabs) so the walls and everything on them share one light.
// Passes as the game's own lit shaders: ShadowCaster and DepthOnly (CFShadowCaster.hlsl), DepthNormals (the renderer's
// SSAO reads normals; URP Lit's rule, the normal map included).
Shader "ChessFight/Flag Drill Yard Lit"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal (URP Lit: packed normal map; world-tiled: plain RGB)", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _MetallicGlossMap ("Metallic R, smoothness A", 2D) = "white" {}
        _UseMetalMap ("Read the metallic map", Float) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _EmissionMap ("Emission", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission colour", Color) = (0, 0, 0, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        // World-tiled walls (_FDY_WORLD; ChessFight/WorldTiled's own numbers, copied over by FlagDrillYardLighting)
        _TileSize ("Tile size (m): x along, y up", Vector) = (4.8, 2.4, 0, 0)
        _HeightAO ("Joint shade from height (normal alpha)", Range(0, 1)) = 0
        _Parallax ("Parallax depth (m) from height", Range(0, 0.06)) = 0
        _RowShift ("Slide each tile row sideways", Range(0, 1)) = 0
        _Patches ("Broad patches over metres", Range(0, 1)) = 0
        _UseTop ("Tops read their own pictures", Range(0, 1)) = 0
        _TopMap ("Top albedo", 2D) = "white" {}
        _TopNormalMap ("Top normal (plain RGB)", 2D) = "bump" {}
        _TopTileSize ("Top tile size (m): x, z", Vector) = (6.4, 6.4, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // One material block for every pass (the SRP batcher wants the same in each).
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale, _UseMetalMap, _Metallic, _Smoothness;
            half4 _EmissionColor;
            half _Cull;
            float4 _TileSize, _TopTileSize;
            half _HeightAO, _Parallax, _RowShift, _Patches, _UseTop;
        CBUFFER_END

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap);
        TEXTURE2D(_EmissionMap);
        TEXTURE2D(_TopMap);           SAMPLER(sampler_TopMap);
        // The DepthNormals pass strips the top albedo, so its sampler cannot be reused here.
        TEXTURE2D(_TopNormalMap);     SAMPLER(sampler_TopNormalMap);

        struct FDYAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct FDYVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half fog : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        FDYVaryings FDYVertex(FDYAttributes v)
        {
            FDYVaryings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }

        // Smooth value noise, 0 .. 1: a hash at the lattice's corners, blended by the smoothstep 3t^2 - 2t^3.
        float FDYHash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float FDYNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(FDYHash(i), FDYHash(i + float2(1, 0)), f.x), lerp(FDYHash(i + float2(0, 1)), FDYHash(i + 1.0), f.x), f.y);
        }

        // The surface the lighting works on.
        struct FDYSurface
        {
            half3 albedo;
            half3 normalWS;
            half metallic, smoothness, hollow;
            half3 emission;
        };

    #if defined(_FDY_WORLD)
        // ---- the walls' world-tiled ashlar (ChessFight/WorldTiled's mapping, R1080 12-15 / 12-17) ----
        // One plane of the three: its picture coordinates, the mip gradients of the plain (unslid) coordinates, and the eye
        // in the plane's frame (along u, along v, out of the face), from the surface towards the camera.
        struct FDYPlane { float2 uv; float2 gx, gy; float3 eye; };

        FDYPlane FDYMakePlane(float2 uv, float3 uAxis, float3 vAxis, float3 outAxis, float3 view)
        {
            FDYPlane q;
            q.uv = uv;
            q.gx = ddx(uv);
            q.gy = ddy(uv);
            q.eye = float3(dot(view, uAxis), dot(view, vAxis), abs(dot(view, outAxis)));
            return q;
        }

        // Each tile row slides sideways by its own amount (the bed joint hides the step), then two parallax steps read the
        // picture where the eye's ray meets the height (offset-limited: faces stay put, joints sink).
        float2 FDYWhere(FDYPlane q, float row, float2 scale)
        {
            float2 uv = q.uv;
            if (row >= 0.0 && _RowShift > 0.0)
                uv.x += FDYHash(float2(floor(uv.y), row)) * _RowShift;
            if (_Parallax > 0.0)
            {
                float2 sink = q.eye.xy / (q.eye.z + 0.42) * _Parallax * scale;
                half h = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv, q.gx, q.gy).a;
                half h2 = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv + (h - 1.0) * sink, q.gx, q.gy).a;
                uv += ((h + h2) * 0.5 - 1.0) * sink;
            }
            return uv;
        }

        // Broad patches over metres (CFSurface's two-octave macro noise).
        float FDYMacro(float2 p)
        {
            return FDYNoise(p) * 0.6 + FDYNoise(p * 2.7 + 17.3) * 0.4;
        }

        FDYSurface FDYSurfaceOf(FDYVaryings i)
        {
            FDYSurface s;
            float3 p = i.positionWS;
            float3 n = normalize((float3)i.normalWS);
            float3 w = pow(abs(n), 4.0);
            w /= (w.x + w.y + w.z);
            float2 scale = 1.0 / max(_TileSize.xy, 0.01);
            float3 view = GetWorldSpaceNormalizeViewDir(p);

            // Each plane's u runs so the picture reads the right way round from outside the face.
            float sx = n.x >= 0 ? -1.0 : 1.0, sz = n.z >= 0 ? 1.0 : -1.0;
            FDYPlane qX = FDYMakePlane(float2(p.z * sx, p.y) * scale, float3(0, 0, sx), float3(0, 1, 0), float3(1, 0, 0), view);
            FDYPlane qZ = FDYMakePlane(float2(p.x * sz, p.y) * scale, float3(sz, 0, 0), float3(0, 1, 0), float3(0, 0, 1), view);
            bool top = _UseTop > 0.5;
            float2 scaleY = top ? 1.0 / max(_TopTileSize.xy, 0.01) : scale;
            FDYPlane qY = FDYMakePlane(float2(p.x, p.z) * scaleY, float3(1, 0, 0), float3(0, 0, 1), float3(0, 1, 0), view);
            float2 uvX = FDYWhere(qX, 1.0 + (sx > 0 ? 0.5 : 0.0), scale);
            float2 uvZ = FDYWhere(qZ, 2.0 + (sz > 0 ? 0.5 : 0.0), scale);
            float2 uvY = top ? qY.uv : FDYWhere(qY, -1.0, scale);

            half3 albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvX, qX.gx, qX.gy).rgb * w.x
                         + (top ? SAMPLE_TEXTURE2D_GRAD(_TopMap, sampler_TopMap, uvY, qY.gx, qY.gy).rgb
                                : SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvY, qY.gx, qY.gy).rgb) * w.y
                         + SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvZ, qZ.gx, qZ.gy).rgb * w.z;

            // Each plane's tangent normal tipped onto its world axes and added to the face's normal.
            half4 mX = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvX, qX.gx, qX.gy);
            half4 mY = top ? SAMPLE_TEXTURE2D_GRAD(_TopNormalMap, sampler_TopNormalMap, uvY, qY.gx, qY.gy)
                           : SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvY, qY.gx, qY.gy);
            half4 mZ = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvZ, qZ.gx, qZ.gy);
            half3 tX = mX.rgb * 2.0 - 1.0, tY = mY.rgb * 2.0 - 1.0, tZ = mZ.rgb * 2.0 - 1.0;
            tX.xy *= _BumpScale; tY.xy *= _BumpScale; tZ.xy *= _BumpScale;
            float3 dX = float3(0, tX.y, tX.x * sx);
            float3 dZ = float3(tZ.x * sz, tZ.y, 0);
            float3 dY = float3(tY.x, 0, tY.y);
            s.normalWS = normalize(n + dX * w.x + dY * w.y + dZ * w.z);

            half smoothness = _Smoothness;
            half hollow = 1.0;
            if (_HeightAO > 0.0)
            {
                // the joints hold light back and are duller than the faces
                half h = mX.a * w.x + mY.a * w.y + mZ.a * w.z;
                hollow = lerp(1.0, 0.45 + 0.55 * smoothstep(0.0, 0.45, h), _HeightAO);
                smoothness *= lerp(1.0, 0.4 + 0.6 * h, _HeightAO);
            }
            if (_Patches > 0.0)
            {
                float3 q = p / 4.5;
                half m = FDYMacro(q.zy) * w.x + FDYMacro(q.xz + 31.7) * w.y + FDYMacro(q.xy + 63.1) * w.z;
                half c = FDYMacro(q.zy * 0.6 + 7.1) * w.x + FDYMacro(q.xz * 0.6 + 41.3) * w.y + FDYMacro(q.xy * 0.6 + 19.9) * w.z;
                albedo *= (1.0 + (m - 0.5) * 0.45 * _Patches) * lerp(half3(1, 1, 1), lerp(half3(1.04, 1.0, 0.94), half3(0.95, 0.98, 1.03), c), _Patches);
                smoothness = saturate(smoothness + (0.5 - m) * 0.1 * _Patches);
            }
            // WorldTiled darkened the albedo in the joints; here half of it stays in the albedo and the rest is an
            // occlusion (it holds the sky and the bounce back, and the sun by half), so a joint in full sun still reads.
            s.albedo = albedo * _BaseColor.rgb * lerp(1.0, hollow, 0.5);
            s.metallic = _Metallic;
            s.smoothness = smoothness;
            s.hollow = hollow;
            s.emission = 0;
            return s;
        }
    #else
        // ---- the URP Lit set: the models' textures (the twin copies URP Lit's numbers and maps) ----
        FDYSurface FDYSurfaceOf(FDYVaryings i)
        {
            FDYSurface s;
            half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            s.albedo = base.rgb * _BaseColor.rgb;
            half3 n = normalize(i.normalWS);
            // A mesh with no tangents (some of the code-built ones) keeps its face normal.
            half tangentLength = dot(i.tangentWS.xyz, i.tangentWS.xyz);
            if (tangentLength > 1e-4)
            {
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 t = i.tangentWS.xyz * rsqrt(tangentLength);
                half3 b = (i.tangentWS.w > 0.0 ? 1.0 : -1.0) * cross(n, t);
                n = normalize(nt.x * t + nt.y * b + nt.z * n);
            }
            s.normalWS = n;
            half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, i.uv);
            // URP Lit: with the map, metallic = map.r and smoothness = map.a x _Smoothness; without it, the two numbers
            s.metallic = lerp(_Metallic, ms.r, _UseMetalMap);
            s.smoothness = _Smoothness * lerp(1.0, ms.a, _UseMetalMap);
            s.hollow = 1.0;
            s.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).rgb * _EmissionColor.rgb;
            return s;
        }
    #endif
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FDYVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            // the skills light the pieces alone by rendering layers (PipelineSettings.LightPiecesOnly), as GfxLit.shader
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // multi_compile, not shader_feature: the twins are made in Play, so no material asset keeps the variant
            #pragma multi_compile_local _ _FDY_WORLD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // ---- the yard's globals (FlagDrillYardLighting, every frame; all 0 outside Play: the extras are off) ----
            float4 _FDY_Light;    // x the yard's weight 0..1 (ZoneLight), y diffuse wrap, z ground-bounce share, w -
            float4 _FDY_Ground;   // rgb the floor's albedo (linear: sand and limestone), w the floor's height (world y)
            float4 _FDY_Cloud;    // x the deck's height over the floor (m), y 1 / a cloud's size (1/m), z coverage, w darkness
            float4 _FDY_Wind;     // xy the deck's drift (m, world xz), z the edges' softness, w -
            float4 _FDY_Haze;     // x density a at the floor (1/m), y fall-off b (1/m), z Henyey-Greenstein g, w strength
            float4 _FDY_HazeSky;  // rgb the sky's in-scattered colour (linear)
            float4 _FDY_HazeSun;  // rgb the sun's forward glow, times the sun's colour (linear)

            // Schlick's Fresnel.
            half3 FDYFresnel(half3 f0, half cosine)
            {
                half m = 1.0 - saturate(cosine);
                half m2 = m * m;
                return f0 + (1.0 - f0) * (m2 * m2 * m);
            }

            // One light's direct share: wrapped Lambert (wrap only for the diffuse) + normalised Blinn-Phong under Schlick.
            half3 FDYDirect(half3 diffuse, half3 f0, half exponent, half3 n, half3 v, half3 l, half3 radiance, half wrap)
            {
                half nl = dot(n, l);
                half wrapped = saturate((nl + wrap) / ((1.0 + wrap) * (1.0 + wrap)));
                half3 h = SafeNormalize(l + v);
                half nh = saturate(dot(n, h));
                half spec = (exponent + 8.0) * 0.125 * pow(nh, exponent) * saturate(nl);
                return radiance * (diffuse * wrapped + FDYFresnel(f0, dot(l, h)) * spec);
            }

            // How much of the sun the cloud deck lets through at p (1 with no clouds).
            half FDYCloudShade(float3 p, half3 l)
            {
                half amount = _FDY_Cloud.w * _FDY_Light.x;
                if (amount <= 0.001) return 1.0;
                float rise = max(l.y, 0.2);   // a low sun's ray runs far before the deck: keep the step bounded
                float2 q = (p.xz + l.xz * ((_FDY_Ground.w + _FDY_Cloud.x - p.y) / rise) - _FDY_Wind.xy) * _FDY_Cloud.y;
                const float2x2 turn = float2x2(0.7986, -0.6018, 0.6018, 0.7986);   // 37 degrees
                float2 q2 = mul(turn, q) * 2.03 + 17.1;
                float2 q3 = mul(turn, q2) * 2.01 + 41.7;
                float n = 0.5714 * FDYNoise(q) + 0.2857 * FDYNoise(q2) + 0.1429 * FDYNoise(q3);
                half edge = 1.0 - _FDY_Cloud.z;
                half cloud = smoothstep(edge - _FDY_Wind.z, edge + _FDY_Wind.z, n);
                return 1.0 - cloud * amount;
            }

            // The light the sunlit floor throws up onto a surface facing n.
            half3 FDYGroundBounce(half3 n, half3 sunRadiance, half3 l)
            {
                half viewFactor = 0.5 - 0.5 * n.y;
                return _FDY_Ground.rgb * sunRadiance * saturate(l.y) * (viewFactor * _FDY_Light.z * _FDY_Light.x);
            }

            // The yard's own air between the eye and p.
            half3 FDYHaze(half3 colour, float3 p, half3 l, half3 sunColour)
            {
                half strength = _FDY_Haze.w * _FDY_Light.x;
                if (strength <= 0.001) return colour;
                float3 eye = GetCameraPositionWS();
                float3 ray = p - eye;
                float d = length(ray);
                float b = max(_FDY_Haze.y, 1e-4);
                float h0 = clamp(eye.y - _FDY_Ground.w, -20.0, 200.0);
                float k = b * ray.y;
                float shape = abs(k) > 1e-3 ? (1.0 - exp(-k)) / k : 1.0 - 0.5 * k;
                float tau = _FDY_Haze.x * d * exp(-b * h0) * shape;
                half amount = (1.0 - exp(-tau)) * strength;
                half c = dot(ray / max(d, 1e-3), l);
                half rayleigh = 0.75 * (1.0 + c * c);
                half g = _FDY_Haze.z;
                half hg = min((1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * c, 1e-3), 1.5), 8.0);
                half3 inscatter = _FDY_HazeSky.rgb * rayleigh + _FDY_HazeSun.rgb * sunColour * hg;
                return lerp(colour, inscatter, amount);
            }

            half4 frag(FDYVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                FDYSurface s = FDYSurfaceOf(i);
                half3 n = s.normalWS;
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half3 f0 = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metallic);
                half3 diffuse = s.albedo * (0.96 - 0.96 * s.metallic);
                half exponent = exp2(10.0 * s.smoothness + 1.0);
                half wrap = _FDY_Light.y * _FDY_Light.x;

            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                half aoIndirect = ao.indirectAmbientOcclusion, aoDirect = ao.directAmbientOcclusion;
            #else
                half aoIndirect = 1.0, aoDirect = 1.0;
            #endif
                half occlusion = s.hollow * aoIndirect;

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = v;
                d.normalizedScreenSpaceUV = screenUV;
                d.shadowMask = half4(1, 1, 1, 1);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #if defined(_LIGHT_LAYERS)
                uint layers = GetMeshRenderingLayer();
            #endif

                // The sun (the scene's, as the mixer has it), through the clouds.
                Light sun = GetMainLight(shadowCoord, i.positionWS, d.shadowMask);
                half3 sunRadiance = sun.color * sun.distanceAttenuation;
                half cloud = FDYCloudShade(i.positionWS, sun.direction);
                half3 colour = 0;
            #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(sun.layerMask, layers))
            #endif
                {
                    colour += FDYDirect(diffuse, f0, exponent, n, v, sun.direction,
                                        sunRadiance * (sun.shadowAttenuation * cloud * aoDirect * lerp(1.0, s.hollow, 0.5)), wrap);
                }

                // The sky and the floor's bounce.
                half3 indirect = SampleSH(n) + FDYGroundBounce(n, sunRadiance * cloud, sun.direction);
                colour += diffuse * indirect * occlusion;
                half nv = saturate(dot(n, v));
                half perceptualRoughness = 1.0 - s.smoothness;
                half roughness = max(perceptualRoughness * perceptualRoughness, 0.002);
                half grazing = saturate(s.smoothness + (0.04 + 0.96 * s.metallic));
                half fresnel = Pow4(1.0 - nv);
                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), i.positionWS, perceptualRoughness, occlusion, screenUV);
                colour += reflection * lerp(f0, grazing.xxx, fresnel) / (roughness * roughness + 1.0);

                // The yard's lamps and anything else that lights it (URP's own loop: Forward+ clusters or the per-object list).
            #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                AmbientOcclusionFactor noAo;
                noAo.indirectAmbientOcclusion = 1.0;
                noAo.directAmbientOcclusion = aoDirect;
                InputData inputData = d;   // URP's loop macros read `inputData`
            #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, noAo);
                #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                #endif
                        colour += FDYDirect(diffuse, f0, exponent, n, v, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation), 0.0);
                }
            #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, noAo);
                #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(light.layerMask, layers))
                #endif
                        colour += FDYDirect(diffuse, f0, exponent, n, v, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation), 0.0);
                LIGHT_LOOP_END
            #endif

                colour += s.emission;
                colour = FDYHaze(colour, i.positionWS, sun.direction, sun.color);
                colour = MixFog(colour, i.fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull [_Cull]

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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        // The renderer's SSAO reads the normals from here (URP Lit's DepthNormals rule, the surface's own normal included).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FDYVertex
            #pragma fragment fragNormals
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _FDY_WORLD
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            void fragNormals(FDYVaryings i, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = FDYSurfaceOf(i).normalWS;
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normalize(n));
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
    FallBack Off
}
