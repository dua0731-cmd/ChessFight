// R1120 12-22 - the strip an ice saw cuts (RoyalIcePondSaws.cs builds its mesh). All of it is a function of the obstacle clock
// (IP_SawCommon.hlsl), so every PC sees the same.
// 12-25, the user: "반으로 쪼개져서 그 잔여 금간 표시 처럼 나와야 하는데 지금은 막 쪼개져" - it goes in two, along the blade's cut, and what
// is left of the breaking is cracks (RoyalIcePondSaws.Halves.cs): whole; the blade's groove with crushed ice beside it and
// cracks running out from it; OpenDelay behind the cart the two halves drop towards the cut, a metre of thick ice at a time,
// and go under; in the last 0.6 s they come up as they went and meet again: a white weld where the cut was, the cracks
// frosted over, both fading to a faint mark that stays until the saw comes again. How far they are open is exactly
// RoyalIcePondTimes.StripOpen, the colliders' own: each block goes by its collider's one time.
// Then the user: "반으로 갈려지지만 빙판이 물렁해 보여" - points of a plate had opened each at its own time, so it bent, and swayed
// like a mattress. Now every block is rigid: one time, one turn, flat faces; it jumps as it breaks loose, knocks once as it
// lands in the water, and its broken faces show how thick it is. Drawn with the band's own ice (IP_Ice).
Shader "ChessFight/Royal Ice Pond Saw Strip"
{
    Properties
    {
        _BaseMap ("Ice (a: smoothness)", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smooth ("Smoothness", Range(0, 1)) = 1
        _Frost ("Crushed ice", Color) = (0.93, 0.98, 1.0, 1)
        _Inside ("Light through broken ice", Color) = (0.10, 0.42, 0.55, 1)
        [NoScaleOffset] _Cracks ("Cracks (near, from the cut, wide)", 2D) = "black" {}
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "IP_SawCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    TEXTURE2D(_Cracks); SAMPLER(sampler_Cracks);
    TEXTURE2D(_State); SAMPLER(sampler_State);
    TEXTURE2D(_Push); SAMPLER(sampler_Push);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BumpMap_ST;
        half4 _BaseColor, _Frost, _Inside;
        float _Smooth;
        float4 _Grid;        // the rail's start on the water's grid (m), its way out along it
        float _HasWater;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 tangentOS : TANGENT;
        float2 uv : TEXCOORD0;
        float4 pane : TEXCOORD1;     // a block: its half's middle x, its collider's place z, its seed, its face (0 broken, 1 top, 2 sawn, 3 a chipped edge); a lump: how far in from its edge (0 - 1)
        float4 fling : TEXCOORD2;    // a lump thrown off: its velocity, 1; a block: what comes off here as it parts (across, along, down: m), 0
    };

    float Wave(float2 xz)
    {
        if (_HasWater < 0.5) return 0;
        float2 g = (_Grid.xy + _Grid.zw * xz.y + float2(_Grid.w, -_Grid.z) * xz.x) / 88.0;
        return clamp(SAMPLE_TEXTURE2D_LOD(_State, sampler_State, g, 0).x - 1.4 + SAMPLE_TEXTURE2D_LOD(_Push, sampler_Push, g, 0).x, -0.12, 0.12);
    }

    float3 Turned(float3 v, float3 axis, float ang)
    {
        float s, c;
        sincos(ang, s, c);
        return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1 - c);
    }

    // One of the lumps the break throws off (`fling`: its velocity): up, over, and down - on the ice beside the strip, where it
    // slides and lies until it melts, or in the open water, where it floats until the slab comes up.
    void Lump(inout float3 p, inout float3 n, float4 pane, float3 fling, out float4 look)
    {
        float r = pane.z, r2 = frac(r * 17.31);
        float3 mid = float3(pane.x, -0.05, pane.y);
        float2 went = SawPasses(pane.y);
        float d0 = _Rail1.z + 0.16 * abs(pane.x) + 0.10 * r;
        float op = went.x - d0;
        if (op < 0) op = went.y - d0;                               // still the one from the pass before
        float up = (fling.y + sqrt(max(fling.y * fling.y - 0.98, 0))) / 9.81;
        bool ice = abs(pane.x + fling.x * up) > SAW_HALF + 0.05;
        float down = ice ? up : (fling.y + sqrt(fling.y * fling.y + 4.9)) / 9.81;
        float t = min(op, down), after = max(op - down, 0);
        float3 at = mid + fling * t + float3(0, -4.905 * t * t, 0);
        at.xz += fling.xz * (ice ? 0.16 : 0.10) * (1 - exp(-6 * after));
        if (!ice)
        {
            at.x = clamp(at.x, -SAW_HALF + 0.07, SAW_HALF - 0.07);
            if (op > down) at.y = SAW_WATER + Wave(at.xz) + 0.012 * sin(op * 4 + r * 30) - 0.10 * sin(min(after * 9, 3.14159));
        }
        float life = ice ? 5.0 + 2.5 * r2 : _Rail1.w - _Rail1.z - 0.75 - 0.4 * r2;
        float sc = smoothstep(0, 0.05, op) * (1 - smoothstep(life - 1.3, life, op));
        float3 axis = normalize(float3(cos(r * 40), 0.4 * sin(r * 90), sin(r * 40)));
        float ang = (5 + 9 * r2) * min(op, down) + (ice ? 0 : 0.25 * sin(op * 2.4 + r * 9));
        p = at + Turned((p - mid) * sc, axis, ang);
        n = Turned(n, axis, ang);
        look = float4(0, 1, 0, op);
    }

    // Where a point of a block is now: the whole block turned about its half's outer top edge, its cut edge going down.
    // `look`: 1 for a block, 0 a lump; how far open (0 - 1); frost (0 - 1); seconds since the pass
    void Place(inout float3 p, inout float3 n, inout float4 t, float4 pane, float4 fling, out float4 look)
    {
        if (fling.w > 0.5) { Lump(p, n, pane, fling.xyz, look); return; }
        float side = pane.x < 0 ? -1 : 1, r = pane.z, r2 = frac(r * 17.31), r3 = frac(r * 41.77), r4 = frac(r * 73.19);
        float delay = _Rail1.z, open = _Rail1.w;
        float2 went = SawPasses(pane.y);
        float f = max(SawOpenAfter(went.x), SawOpenAfter(went.y));
        // still open from the pass before when this one would open it: it goes on from that one
        bool still = went.x < delay || went.y - went.x + delay < open;
        float since = still ? went.y : went.x, op = max(since - delay, 0);
        // it breaks loose a beat before it goes: a jump of a centimetre, all of it at once
        float jump = SawEase((went.x - delay + 0.13) / 0.025) * step(went.x, delay + 0.5) * (1 - f);
        // its edges chip off as it parts from its neighbours, and are whole again once it is back
        float part = saturate(max(f * 6, jump * 0.3));
        p += float3(fling.x, -fling.z, fling.y) * part;
        // landing in the water it knocks, hard and short
        float hit = max(op - 0.22, 0), knock = f * exp(-9 * hit) * sin(27 * hit);
        float roll = side * (f * (0.46 + 0.030 * (r - 0.5)) + 0.085 * knock + 0.014 * jump);
        float pitch = f * 0.050 * (r2 - 0.5) + 0.06 * (r3 - 0.5) * knock + 0.012 * (r2 - 0.5) * jump;
        float yaw = f * 0.026 * (r4 - 0.5);
        float3 hinge = float3(side * SAW_HALF, 0, pane.y), d = p - hinge;
        const float3 X = float3(1, 0, 0), Y = float3(0, 1, 0), Z = float3(0, 0, 1);
        d = Turned(Turned(Turned(d, Z, roll), X, pitch), Y, yaw);
        n = Turned(Turned(Turned(n, Z, roll), X, pitch), Y, yaw);
        t.xyz = Turned(Turned(Turned(t.xyz, Z, roll), X, pitch), Y, yaw);
        // it goes in deeper than it floats, and lies there; it comes up from below, and stops against the ice
        float deep = 0.20 + 0.17 * SawEase((op - 0.15) / 0.35) + 0.05 * (r3 - 0.5) + 0.006 * sin(op * 2.2 + pane.y * 0.5) * saturate(hit);
        p = hinge + d;
        p.y -= f * deep + 0.045 * knock + 0.010 * jump;
        float back = since - open;
        if (!still || back > 0) p.y -= 0.009 * exp(-16 * max(back, 0)) * sin(45 * max(back, 0));
        float left = open - since;
        look = float4(1, f, left > 0 ? SawEase((1.0 - left) / 0.8) : exp(left * 0.5), since);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 t : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 look : TEXCOORD4;
                float4 flat_ : TEXCOORD5;    // the whole slab's x, z here; its pane's w (Attributes); the face up (1) or not (0)
                float fog : TEXCOORD6;
                float low : TEXCOORD7;       // its height now, on the rail's own frame (m)
            };
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                float4 h = frac(sin(float4(dot(i, float2(127.1, 311.7)), dot(i + float2(1, 0), float2(127.1, 311.7)), dot(i + float2(0, 1), float2(127.1, 311.7)), dot(i + 1, float2(127.1, 311.7)))) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }
            Varyings vert (Attributes a)
            {
                Varyings o;
                float3 p = a.positionOS.xyz, n = a.normalOS;
                float4 t = a.tangentOS;
                Place(p, n, t, a.pane, a.fling, o.look);
                o.ws = TransformObjectToWorld(p);
                o.low = p.y;
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(n);
                o.t = float4(TransformObjectToWorldDir(t.xyz), t.w);
                o.uv = a.uv;
                o.flat_ = float4(a.positionOS.xz, a.pane.w, a.normalOS.y > 0.5 && (a.fling.w > 0.5 || a.pane.w < 2.5) ? 1 : 0);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // broken ice: flat facets, each turned its own way (its tilt: xy), bright where two meet (z)
            float3 Facets(float2 p)
            {
                float2 c = floor(p), f = p - c;
                float a = 9, b = 9; float2 who = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = c + float2(x, y), h = frac(sin(float2(dot(g, float2(127.1, 311.7)), dot(g, float2(269.5, 183.3)))) * 43758.5453);
                        float l = length(float2(x, y) + h - f);
                        if (l < a) { b = a; a = l; who = h; } else if (l < b) b = l;
                    }
                return float3(frac(who * 7.13) - 0.5, smoothstep(0.10, 0.02, b - a));
            }
            // the crack nearest a point of the slab's top, where the cracks have run `grown` metres out from the cut: its line
            // (x; under a pixel wide it fades instead of breaking into dots) and the light it scatters round it (y)
            float2 Crack(float2 at, float grown, float px)
            {
                float4 c = SAMPLE_TEXTURE2D(_Cracks, sampler_Cracks, float2(at.x * 0.5 + 0.5, at.y / _Rail1.y));
                float far = (1 - c.r) * 0.10, w = lerp(0.0022, 0.0085, c.b * c.b);
                float there = saturate((grown - c.g * 2) * 9) * step(0.02, c.r);
                float line_ = smoothstep(max(w, px) + px, max(w - px, 0), far) * saturate(w / max(px, 1e-5) * 1.6);
                return float2(line_, c.r * c.r * c.r * (0.25 + 0.75 * c.b)) * there;
            }
            half4 frag (Varyings i) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv * _BumpMap_ST.xy + _BumpMap_ST.zw));
                float3 N = normalize(i.n), Tn = normalize(i.t.xyz - N * dot(N, i.t.xyz)), B = cross(N, Tn) * i.t.w;
                float3 n = normalize(Tn * nt.x + B * nt.y + N * nt.z);
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);
                half3 albedo = base.rgb * _BaseColor.rgb;
                half smooth_ = base.a * _Smooth;
                float up = i.flat_.w, x = abs(i.flat_.x), slab = i.look.x, open = i.look.y, frost = i.look.z;
                float grain = Noise(i.flat_.xy * 23) * 0.6 + Noise(i.flat_.xy * 61) * 0.4;
                float px = max(fwidth(i.flat_.x), fwidth(i.flat_.y)) * 0.7;
                // (by the metre: the groove follows the blade; it never reaches the rail's first 0.4 m)
                float cut = SawPasses(i.flat_.y - _Rail2.w).x;
                float fresh = slab * (1 - open) * step(cut, _Rail1.z + 0.6) * step(0.42, i.flat_.y);

                // the cut: a wet dark groove, crushed ice thrown up either side of it, from the blade until the halves go
                float groove = fresh * up * smoothstep(0.030, 0.016, x + 0.008 * grain);
                float ridge = fresh * up * smoothstep(0.15, 0.03, x + 0.09 * grain) * (1 - groove);
                // the cracks: run out from the cut behind the blade, all there while the halves are open, frosted over as they
                // meet, then faint until the next time. Each goes down into the ice: seen again, dimmer, below its line
                float rest = 0.34 + 0.66 * frost, sharp = saturate(max(fresh, open * 3)), grown = cut * 4.2 + open * 9;
                float2 crack = max(Crack(i.flat_.xy, 9, px) * rest, Crack(i.flat_.xy, grown, px) * sharp);
                float2 down = float2(-dot(V, Tn), dot(V, B)) / max(dot(V, N), 0.25);      // (B runs down the rail)
                float sheet = 0;
                [unroll] for (int k = 1; k <= 3; k++)
                    sheet += Crack(i.flat_.xy + down * (0.022 * k * k), sharp > 0 ? grown : 9, px + 0.004 * k).x * (0.62 - 0.17 * k);
                sheet *= slab * up * max(rest * 0.6, sharp);
                float lines_ = slab * up * saturate(crack.x + 0.22 * crack.y);
                // a sawn face: frosted, scored by the teeth; a broken one: clear facets, veins of white, a white skin along its
                // top; a chipped edge: crushed white, faceted
                float chipped = slab * step(2.5, i.flat_.z), sawn = slab * step(1.5, i.flat_.z) * (1 - chipped), score = 0.5 + 0.5 * sin(length(float2(i.uv.x - _Rail1.y * 0.5, (i.uv.y + 0.9) * 6)) * 70);
                float crush = slab * (1 - up) * step(i.flat_.z, 0.5), broke = crush * smoothstep(-0.13, 0.0, i.uv.y + 0.08 * grain);
                float3 facet = Facets(i.uv * float2(5.5, 7.5)), small = Facets(i.uv * float2(15, 19) + 3.7);
                n = normalize(n + (Tn * (facet.x + 0.4 * small.x) + B * (facet.y + 0.4 * small.y)) * (crush * 0.95 + chipped * 1.1));
                albedo *= 1 + (crush + chipped) * (0.5 * facet.x + 0.25 * small.y);
                broke = max(broke, crush * max(0.65 * facet.z, 0.35 * small.z * smoothstep(-0.45, -0.05, i.uv.y)));

                // the halves' edges along the cut, chewed white; the weld when they have met again, then only its mark
                float lip = open * up * slab * smoothstep(0.085, 0.015, x + 0.055 * grain);
                float weld = slab * up * (1 - open) * (1 - fresh) * max(smoothstep(0.055, 0.012, x + 0.030 * grain) * (0.30 + 0.70 * frost), smoothstep(0.22, 0.02, x + 0.12 * grain) * 0.6 * frost);
                float rime = frost * up * slab * 0.40 * smoothstep(0.42, 0.85, grain);
                // a lump: crushed white along its edges
                float lump = (1 - slab) * up * smoothstep(0.30, 0.0, i.flat_.z) * 0.8;
                float white = max(max(max(ridge, lines_), max(lip, weld)), max(max(rime, lump), max(sawn * (0.45 + 0.3 * score), max(broke * 0.8, chipped * (0.72 + 0.28 * small.z)))));
                white = saturate(white + sheet * 0.55);
                albedo = lerp(albedo, _Frost.rgb, white);
                smooth_ = lerp(smooth_, 0.25, white);
                albedo = lerp(albedo, half3(0.03, 0.20, 0.30), groove * 0.9);
                n = normalize(lerp(n, N, white * 0.6 * (1 - chipped) * (1 - crush)));
                // the open halves go down into the water: the pond's own water is so clear over a hand's depth that they read
                // as dry ice to stand on. Below its line they take the cold water's colour by their depth, wet dark ice just
                // over it, a thin lapping line between
                float under = SAW_WATER + 0.012 * sin(i.flat_.y * 5.1 + _Time.y * 1.7 + 3 * grain) - i.low;
                float sunk = slab * open * smoothstep(0, 0.02, under), deep = 1 - exp(-max(under, 0) * 7.5);
                albedo *= 1 - 0.35 * slab * open * smoothstep(-0.10, 0, under) * (1 - white);
                albedo = lerp(albedo, half3(0.015, 0.085, 0.17), sunk * (0.30 + 0.62 * deep));
                albedo = lerp(albedo, _Frost.rgb, slab * open * smoothstep(0.016, 0.004, abs(under) - 0.006 * grain) * 0.75);
                smooth_ = lerp(smooth_, 0.92, sunk);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = V;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = smooth_;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                Light sun = GetMainLight(d.shadowCoord);
                half through = saturate(dot(-n, sun.direction) * 0.5 + 0.5) * lerp(0.4, 1, sun.shadowAttenuation);
                s.emission = _Inside.rgb * (1 - up * 0.65) * (0.25 + 0.55 * open) * through * (1 - white);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb *= 6.0 / max(6.0, max(c.r, max(c.g, c.b)));      // the band's ice (Lit Glint) caps the sun's glint so too
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert (Attributes a) : SV_POSITION
            {
                float3 p = a.positionOS.xyz, n = a.normalOS; float4 t = a.tangentOS, look;
                Place(p, n, t, a.pane, a.fling, look);
                float3 ws = TransformObjectToWorld(p), nw = TransformObjectToWorldNormal(n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l = normalize(_LightPosition - ws);
                #else
                    float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nw, l)));
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (Attributes a) : SV_POSITION
            {
                float3 p = a.positionOS.xyz, n = a.normalOS; float4 t = a.tangentOS, look;
                Place(p, n, t, a.pane, a.fling, look);
                return TransformObjectToHClip(p);
            }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V vert (Attributes a)
            {
                V o; float3 p = a.positionOS.xyz, n = a.normalOS; float4 t = a.tangentOS, look;
                Place(p, n, t, a.pane, a.fling, look);
                o.cs = TransformObjectToHClip(p); o.n = TransformObjectToWorldNormal(n); return o;
            }
            half4 frag (V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
