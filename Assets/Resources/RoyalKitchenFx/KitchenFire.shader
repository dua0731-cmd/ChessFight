// R1097 (2026-12-16; the user: "불 vfx가 지금은 작은 것들을 이어 붙여서 불 같이 보이게 하는데 그런 방식보다 불 그래픽을
// 더 좋게 해봐"): the royal kitchen's fire as a volume - no sprites, no cards. Each fire is a box standing on its bed of coals
// (RoyalKitchenFx.FireBox); every pixel of the box marches its view ray through it and gathers the fire it passes: a heat
// field over the bed, falling with height, torn into tongues by 3D noise (three fbm fields in one tiling Texture3D) that
// flows up through it and is warped sideways by a slower one. Its colour follows its heat (deep red tips, orange body, a
// yellow-white core low down) and it is optically thick - thick fire shows its own colour, it does not add up to white;
// just over the tongues a thin soot darkens what is behind. Looked at from any side or from above it is the same fire.
// The ray stops at whatever opaque is in the way (the camera depth texture, on in both RP assets), so walls, roasts and
// pans cut it where they stand; it is drawn from the box's back faces, so it still shows with the camera inside the box.
//   _Reach: the flames' usual height (m); _Power: all of it taller (a pan's warning); _FlareS/_FlareK: up to four places
//   along the box (m from its west end) where the fire leaps up for a moment (a roast turned over); _Round: a round bed (a
//   burner, an ember heap) instead of a long one; _Hole: a round bed's middle left out (a ring of fire licking up round a
//   pan, not burning in it).
//   _Wall (m; w 0 off): a pan's ring laid out along its wall instead - x the ring's inside at the pan's foot, y at its
//   rim, z the rim's height, w the ring's width - so the fire comes out from under the pan and follows its flaring wall
//   up and out, never over the rim into it. _Slot: a gap that wide (m, each side of the middle) left out of the ring on its
//   west side, where the pan's handle goes out over it. R1097 12-20 (the user, after hard-edged tongues on shells were
//   tried: "불은 전이 더 나은 것 같아 전에서 후라이팬에서는 안 닿게 해"; then, the ring cleared 2.17 m out round the pan:
//   "아니 이상해졌잖아 후라이팬 아래에서 불이 나와야지").
//   _SmokeLow/_SmokeTop/_SmokeDensity: a layer of smoke in the same volume (the hearth's: its top is the KillVolume's top,
//   so where a fall ends is the rolling top of the smoke) - dark, slow billows with gaps between them, their undersides lit
//   orange by the fire under them (as far as no other smoke is in the way), their tops by the room; being in the same
//   march as the fire it hides the flames' tips that reach into it, and a leaping fire burns a hole up through it.
//   Small fires (a short _Reach) get smaller, quicker tongues: the noise is scaled to the flames' size.
Shader "ChessFight/VFX/Kitchen Fire"
{
    Properties
    {
        _Noise ("3D noise (r g b: three fbm fields)", 3D) = "" {}
        _Intensity ("Brightness (HDR)", Float) = 1
        _Soot ("Soot over the tips (per m)", Range(0, 3)) = 0.5
        _Speed ("Time scale", Float) = 1
        _Reach ("Flame height (m)", Float) = 2.4
        _Power ("Power (1 burning, 2+ leaping)", Float) = 1
        _Round ("Round bed (0 long, 1 round)", Float) = 0
        _FlareS ("Flares: places along the box (m)", Vector) = (0, 0, 0, 0)
        _FlareK ("Flares: strength 0..1", Vector) = (0, 0, 0, 0)
        _Hole ("A round bed's middle left out (0..1)", Float) = 0
        _Wall ("A pan's ring along its wall (m: in at foot, in at rim, rim height, width; w 0 off)", Vector) = (0, 0, 0, 0)
        _Slot ("A gap on the ring's west side (m each side, 0 none)", Float) = 0
        _SmokeLow ("Smoke layer: bottom (m over the bed)", Float) = 0
        _SmokeTop ("Smoke layer: top (m over the bed)", Float) = 0
        _SmokeDensity ("Smoke layer: density (0 none)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlareS, _FlareK;
                half _Intensity, _Soot, _Speed, _Reach, _Power, _Round, _Hole;
                float _SmokeLow, _SmokeTop, _SmokeDensity;
                float4 _Wall;
                float _Slot;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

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

            float3 N3(float3 p) { return SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p, 0).rgb; }

            // Heat to colour: deep red -> orange -> yellow -> near white.
            half3 Ramp(float T)
            {
                half3 c = lerp(half3(0.3, 0.02, 0.0), half3(0.92, 0.2, 0.02), smoothstep(0.0, 0.35, T));
                c = lerp(c, half3(1.0, 0.46, 0.07), smoothstep(0.3, 0.62, T));
                c = lerp(c, half3(1.0, 0.74, 0.3), smoothstep(0.6, 0.95, T));
                c = lerp(c, half3(1.0, 0.84, 0.52), smoothstep(1.05, 1.45, T));
                return c;
            }

            // How much a flare lifts the fire at `s` metres along the box (0 none .. ~1).
            float Boost(float s)
            {
                float4 d = (s - _FlareS) / 3.2;
                return dot(_FlareK, exp(-d * d));
            }

            // The smoke layer at `p`: its density per metre (0 outside it); `crest` 1 at its rolling top (lit by the room),
            // `lump` 0 in its thin parts .. 1 in its thick billows.
            float Smoke(float3 p, float3 size, float3 seed, float t, float boost, out float crest, out float lump)
            {
                crest = 0.0;
                lump = 0.0;
                // R1097 12-17 (the user: "연기가 여기 머물러 있어" - the layer's billows only drifted sideways, a sheet
                // hanging still over the fire): plumes that rise off the flames' tips (about 1.4 m/s), swirl, lean back
                // towards the chimney breast (+z, the box's north) as they go up, and thin out to nothing by _SmokeTop -
                // drawn up the chimney, never pooling. The KillVolume under it is unchanged.
                if (_SmokeDensity <= 0.0 || p.y < _SmokeLow - 0.5 || p.y > _SmokeTop + 0.6) return 0.0;
                float3 q = p + seed * 1.7;
                float h = (p.y - _SmokeLow) / max(_SmokeTop - _SmokeLow, 0.5);   // 0 at its foot .. 1 at its top
                q.z -= 1.2 * saturate(h) * saturate(h);                           // leaning back as it rises
                float3 swirl = N3((q + float3(0.0, -t * 0.6, t * 0.1)) / 5.0) - 0.5;
                float3 rise = float3(t * 0.1, -t * 1.4, -t * 0.25);               // the pattern moves up (and back)
                float plume = N3((q + rise + swirl * 2.4) / float3(3.2, 6.0, 3.2)).g;   // tall columns
                float wisp = N3((q + rise * 1.25 + swirl * 1.4) / 1.7).r;
                lump = smoothstep(0.4, 0.78, plume + 0.4 * (wisp - 0.5));
                float fade = smoothstep(-0.2, 0.25, h) * (1.0 - smoothstep(0.45, 1.0, h + 0.3 * (wisp - 0.5)));
                float back = lerp(0.45, 1.0, smoothstep(0.0, size.z, p.z));      // more of it at the chimney's side
                float ends = smoothstep(0.0, 1.0, p.x) * smoothstep(0.0, 1.0, size.x - p.x) * smoothstep(0.0, 0.4, p.z) * smoothstep(0.0, 0.4, size.z - p.z);
                crest = 0.35 * smoothstep(0.5, 1.0, h);                            // its thin high wisps a little lighter
                return lump * fade * back * ends * (1.0 - 0.6 * saturate(boost)) * _SmokeDensity;
            }

            // The fire at `p` (metres in the box: x along it from its west end, y up from the bed, z across it); `seed`
            // the box's own place in the world, so two boxes never burn alike.
            void Field(float3 p, float3 size, float3 seed, float t, float boost, out float heat, out float soot)
            {
                heat = -1.0;
                soot = 0.0;
                float s = p.x, y = p.y;
                if (y > min(2.6 * _Reach * 1.63 * max(_Power, 0.2) * (1.0 + 1.6 * boost), size.y * 1.1)) return;

                // taller and lower stretches, slowly breathing; the power and a flare lift them (never past the box)
                float big = N3(float3((s + seed.x + seed.z * 1.37) / 13.0, t * 0.03, (p.z + seed.z * 0.5) / 31.0)).g;
                big = saturate((big - 0.5) * 2.1 + 0.5);
                float reach = _Reach * (0.38 + 1.25 * big) * max(_Power, 0.2) * (1.0 + 1.6 * boost);
                reach = min(reach, size.y * 0.42);
                float h = y / max(reach, 0.05);
                if (h > 2.6) return;

                // the tongues: noise flowing up, warped sideways; a small fire's are smaller and quicker
                float k = clamp(_Reach / 2.4, 0.3, 1.0), v = sqrt(k);
                float3 q = p + seed;
                float3 warp = N3((q + float3(0.0, -t * 1.3 * v, 0.0)) / (9.0 * k)) - 0.5;

                // the bed's shape is read where the slow warp sways it, more so higher up: the flames' sides are never
                // straight lines (a box's, a cylinder's)
                float2 pd = float2(s, p.z) + warp.xz * (k * (0.4 + 1.6 * saturate(h)));
                float2 c = (pd - size.xz * 0.5) / (size.xz * 0.5);
                float r = lerp(abs(c.y), length(c), _Round);              // 0 over the bed's middle .. 1 at the box's side
                float ends = lerp(smoothstep(0.0, 1.6, pd.x) * smoothstep(0.0, 1.6, size.x - pd.x), 1.0, _Round);

                float across;
                if (_Hole > 0.0)
                {
                    // a ring round the pan, drawing in over its rim as it rises
                    float in0 = _Hole * (1.0 - 0.3 * saturate(h * 0.7)), out0 = 0.92 - 0.3 * saturate(h * 0.7);
                    across = smoothstep(in0 - 0.04, in0 + 0.1, r) * (1.0 - smoothstep(out0 - 0.14, out0, r));
                    if (_Wall.w > 0.0)
                    {
                        // out from under the pan's foot, up and out along its wall, a little further out above the rim
                        float rm = length(pd - size.xz * 0.5);
                        float inner = lerp(_Wall.x, _Wall.y, saturate(y / _Wall.z)) + 0.2 * saturate((y - _Wall.z) / 1.5);
                        across = smoothstep(inner - 0.05, inner + 0.12, rm) * (1.0 - smoothstep(inner + _Wall.w * 0.6, inner + _Wall.w, rm));
                    }
                    // the handle's way (read where the flame stands, not where the sway moves it: it never reaches in)
                    if (_Slot > 0.0 && s < size.x * 0.5)
                        across *= smoothstep(_Slot, _Slot + 0.3, abs(p.z - size.z * 0.5));
                }
                else
                {
                    // the flames draw in towards the bed's middle as they rise
                    float width = lerp(0.95, 0.35, saturate(h * 0.6));
                    across = (1.0 - smoothstep(width * 0.45, width, r)) * ends;
                }
                if (across < 0.002) return;

                float n = N3((q + warp * (2.6 * k) + float3(0.0, -t * 3.1 * v, 0.0)) / (3.3 * k)).r;
                float fine = N3((q + warp * (1.3 * k) + float3(0.0, -t * 5.6 * v, 0.0)) / (1.15 * k)).b;
                heat = (1.1 - 1.1 * h + (n - 0.5) * (1.4 + 1.6 * h) + (fine - 0.5) * 0.6) * across;
                heat *= smoothstep(0.0, 0.1, y) * (1.0 - smoothstep(size.y * 0.6, size.y, y));
                heat += boost * 0.12 * saturate(1.0 - h);                // a leaping fire burns hotter low down
                soot = smoothstep(-0.55, -0.08, heat) * (1.0 - smoothstep(-0.08, 0.08, heat)) * smoothstep(0.55, 1.1, h) * across;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float3 dirW = normalize(i.positionWS - cam);
                // the ray in the box's own space (a unit cube), t still in world metres
                float3 o = TransformWorldToObject(cam);
                float3 d = TransformWorldToObjectDir(dirW, false);
                d = (d >= 0.0 ? 1.0 : -1.0) * max(abs(d), 1e-6);
                float3 t0 = (-0.5 - o) / d, t1 = (0.5 - o) / d;
                float3 lo = min(t0, t1), hi = max(t0, t1);
                float tIn = max(max(lo.x, lo.y), max(lo.z, 0.0));
                float tOut = min(min(hi.x, hi.y), hi.z);

                // stop at the first opaque thing in the way
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float eye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                tOut = min(tOut, eye / max(dot(dirW, fwd), 1e-4));
                if (tOut <= tIn) return 0;

                float4x4 m = GetObjectToWorldMatrix();
                float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                float3 seed = float3(m._m03, 0.0, m._m23) * 0.731;

                // steps of 0.4 m, finer in a small fire (its tongues are smaller)
                float len = tOut - tIn;
                int n = (int)clamp(ceil(len / (0.4 * clamp(_Reach / 2.4, 0.5, 1.0))), 6.0, 32.0);
                float stepT = len / n;
                // a different start for every pixel (no bands); the steps fill in each other's gaps
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                float t = _Time.y * _Speed;

                half3 acc = 0;
                float tr = 1.0;
                [loop]
                for (int k = 0; k < 32; k++)
                {
                    if (k >= n) break;
                    float tt = tIn + (k + jitter) * stepT;
                    float3 p = (o + d * tt + 0.5) * size;
                    float boost = Boost(p.x);
                    // the smoke layer: dark, its underside lit by the fire (the thin parts more than the thick billows,
                    // more so over a leaping fire), its top by the room
                    float crest, lump;
                    float sm = Smoke(p, size, seed, t, boost, crest, lump);
                    if (sm > 0.0)
                    {
                        float lit = exp(-max(p.y - _SmokeLow, 0.0) * 1.1) * (1.0 - 0.55 * lump) * (1.0 + 1.5 * boost);
                        half3 col = half3(0.07, 0.066, 0.062) + half3(0.16, 0.155, 0.15) * crest + half3(0.9, 0.36, 0.09) * lit;
                        float a = 1.0 - exp(-sm * stepT);
                        acc += tr * col * a;
                        tr *= 1.0 - a;
                    }
                    float heat, soot;
                    Field(p, size, seed, t, boost, heat, soot);
                    float flame = smoothstep(0.0, 0.28, heat);
                    if (flame > 0.0)
                    {
                        float a = 1.0 - exp(-flame * 1.7 * stepT);           // optically thick: it shows its own colour
                        half3 col = Ramp(heat) * (_Intensity * (0.3 + 0.75 * saturate(heat)) * (1.0 + 0.6 * boost));
                        acc += tr * col * a;
                        tr *= 1.0 - a * 0.55;
                    }
                    tr *= exp(-soot * _Soot * stepT);
                    if (tr < 0.01) break;
                }
                return half4(acc, 1.0 - tr);
            }
            ENDHLSL
        }
    }
}
