// R1120 12-22 - the strip an ice saw cuts (RoyalIcePondSaws.cs builds its mesh: panes of ice either side of the cut line that
// fit together into the slab). All of it is a function of the obstacle clock (IP_SawCommon.hlsl), so every PC sees the same:
// whole; the blade's cut with crushed ice beside it and cracks running out; OpenDelay behind the cart the panes break, drop
// into the water, bob, are ground down and melt; in the last 0.6 s the slab comes up again from below, frosted, and its seams
// heal. Whole and coming up it stands exactly where IceSawStrip's collider does. Drawn with the band's own ice (IP_Ice).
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
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "IP_SawCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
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
        float4 pane : TEXCOORD1;     // the pane's middle x, z, its seed, how far in from the pane's edge (0 - 1)
        float4 fling : TEXCOORD2;    // a lump thrown off: its velocity, 1; a pane: 0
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

    // where a pane is now; `look`: seconds since the blade cut here, how broken (0 - 1), frost (0 - 1), seconds since the pass
    // The user, 12-22: "톱니의 경우 그 결을 따라 쪼개져야 하고 그에따른 부가적인 빙판 잔여물이 나올 수 있도록". The slab parts along the blade's
    // cut first, its two halves hinging down towards it, then splits along the grain - the long panes nearest the cut first.
    void Place(inout float3 p, inout float3 n, float4 pane, float4 fling, out float4 look)
    {
        if (fling.w > 0.5) { Lump(p, n, pane, fling.xyz, look); return; }
        float r = pane.z, r2 = frac(r * 17.31), r3 = frac(r * 41.77);
        float3 mid = float3(pane.x, -SAW_THICK * 0.5, pane.y);
        float2 went = SawPasses(pane.y);
        float2 cut = SawPasses(pane.y - _Rail2.w);
        float delay = _Rail1.z, open = _Rail1.w, late = 0.16 * abs(pane.x) + 0.05 * r;
        // the cart is over it again while it still lies open from the pass before: go on with that one
        bool still = went.x < delay && went.y < open;
        float since = still ? went.y : went.x;
        // broken twice over: there is no slab to break the second time
        float whole = still ? 1 : step(open, went.y - went.x + delay);
        float op = since - delay, left = open - since;
        look = float4(cut.x, 0, 0, since);
        if (op > 0 && left > 0.6)
        {
            float side = pane.x < 0 ? -1 : 1;
            // the half, down towards the cut about its outer edge
            float3 hinge = float3(side * SAW_HALF, -SAW_THICK * 0.5, p.z), along = float3(0, 0, 1);
            float dip = side * 0.30 * SawEase(op / 0.26);
            float3 ph = hinge + Turned(p - hinge, along, dip), nh = Turned(n, along, dip);
            // the pane, loose in the water, rolling about its own length
            op = max(op - late, 0);
            float k = SawEase(op / 0.26), melt = saturate((op - 1.2 - 0.6 * r2) / 1.1);
            float3 sc = float3(lerp(1, 0.66 + 0.20 * r3, k), lerp(1, 0.42 + 0.14 * r2, k), lerp(1, 0.78 + 0.16 * r3, k)) * (1 - melt * melt) * whole;
            float3 d = (p - mid) * sc;
            float3 axis = normalize(float3(0.30 * (r2 - 0.5), 0.10, 1));
            float ang = k * (0.8 * (r2 - 0.5) + side * 0.55 * exp(-1.5 * op) * cos(op * 7 + r * 2)) + 0.08 * k * sin(op * 2.6 + r * 9);
            d = Turned(d, axis, ang);
            float3 nf = Turned(n, axis, ang);
            float tip = k * 0.16 * sin(r * 50) * (1 + exp(-2 * op));
            d = Turned(d, float3(1, 0, 0), tip);
            nf = Turned(nf, float3(1, 0, 0), tip);
            float2 at = float2(pane.x + side * 0.12 * k * (0.98 - abs(pane.x)), pane.y + (r3 - 0.5) * 0.4 * saturate(op * 0.6));
            float float_ = SAW_WATER + Wave(at) - SAW_THICK * 0.5 * sc.y * 0.5;
            float y = lerp(mid.y, float_, 1 - exp(-7 * op)) - 0.18 * sin(min(op * 5.5, 3.14159)) * exp(-1.3 * op);
            p = lerp(ph, float3(at.x, y, at.y) + d, k);
            n = normalize(lerp(nh, nf, k));
            look.y = saturate(op * 4 + 0.35 * SawEase((since - delay) / 0.2));
        }
        else if (left <= 0.6 && left > 0)
        {
            float f = SawEase(left / 0.6);
            p = mid + (p - mid) * float3(1 - 0.10 * f, 1, 1 - 0.06 * f);
            p.y -= 0.9 * f;
            look.z = 1;
        }
        else if (left <= 0) look.z = exp(left * 0.75);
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
                float4 flat_ : TEXCOORD5;    // the whole slab's x, z here; in from the pane's edge; the face up (1) or a side (0)
                float fog : TEXCOORD6;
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
                Place(p, n, a.pane, a.fling, o.look);
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(n);
                o.t = float4(TransformObjectToWorldDir(a.tangentOS.xyz), a.tangentOS.w);
                o.uv = a.uv;
                o.flat_ = float4(a.positionOS.xz, a.pane.w, a.normalOS.y > 0.5 ? 1 : 0);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv * _BumpMap_ST.xy + _BumpMap_ST.zw));
                float3 N = normalize(i.n), Tn = normalize(i.t.xyz - N * dot(N, i.t.xyz)), B = cross(N, Tn) * i.t.w;
                float3 n = normalize(Tn * nt.x + B * nt.y + N * nt.z);
                half3 albedo = base.rgb * _BaseColor.rgb;
                half smooth_ = base.a * _Smooth;
                float up = i.flat_.w, x = i.flat_.x;
                float grain = Noise(i.flat_.xy * 23) * 0.6 + Noise(i.flat_.xy * 61) * 0.4;
                // (by the metre, not the pane: the groove follows the blade; it never reaches the rail's first 0.4 m)
                float sinceCut = SawPasses(i.flat_.y - _Rail2.w).x, broken = i.look.y, frost = i.look.z;

                // the cut: a wet dark groove, crushed ice thrown up either side of it, from the blade until the strip breaks
                float fresh = (1 - broken) * step(sinceCut, _Rail1.z + 0.6) * step(frost, 0.02) * step(0.42, i.flat_.y);
                float groove = fresh * up * smoothstep(0.030, 0.016, abs(x) + 0.008 * grain);
                float ridge = fresh * up * smoothstep(0.17, 0.03, abs(x) + 0.09 * grain) * (1 - groove);
                // cracks along the panes' edges, running out from the cut
                float reach = saturate((sinceCut * 5.5 - abs(x)) * 3);
                float line_ = smoothstep(0.10, 0.02, i.flat_.z + 0.03 * grain);
                float cracks = fresh * up * reach * line_;
                // the grain: hairlines the way the blade went, opening out from its cut before the slab goes
                float2 gr = float2(x * 7.5 + 3, i.flat_.y * 0.8), gf = float2(x * 19 + 9, i.flat_.y * 1.7);
                float grainLine = max(smoothstep(0.045, 0.0, abs(Noise(gr) - 0.5)), 0.6 * smoothstep(0.05, 0.0, abs(Noise(gf) - 0.5)));
                float split = up * grainLine * saturate(max(fresh * reach, broken * 0.7));
                // a sawn face: frosted, scored by the teeth
                float sawn = (1 - up) * step(abs(x), 0.004) * step(frost, 0.5);
                float score = 0.5 + 0.5 * sin(length(i.ws.xz + i.ws.y) * 150);
                // frozen over again: white along the seams at first, then only a little rime
                float seams = frost * up * smoothstep(0.34, 0.0, i.flat_.z - 0.10 * grain);
                float rime = saturate(ridge + seams * 0.85 + frost * up * 0.45 * smoothstep(0.35, 0.8, grain) + cracks * 0.45 + split * 0.8 + sawn * (0.45 + 0.3 * score));
                // broken ice: crushed white along its edges, lit through
                rime = max(rime, broken * smoothstep(0.30, 0.0, i.flat_.z) * up * 0.8);
                albedo = lerp(albedo, _Frost.rgb, rime);
                smooth_ = lerp(smooth_, 0.25, rime);
                albedo = lerp(albedo, half3(0.03, 0.20, 0.30), saturate(groove * 0.9 + cracks * smoothstep(0.05, 0.0, i.flat_.z) * 0.6));
                n = normalize(lerp(n, N, rime * 0.6));

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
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
                s.emission = _Inside.rgb * (1 - up * 0.65) * (0.25 + 0.55 * broken) * through * (1 - rime);
                half4 c = UniversalFragmentPBR(d, s);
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
                float3 p = a.positionOS.xyz, n = a.normalOS; float4 look;
                Place(p, n, a.pane, a.fling, look);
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
                float3 p = a.positionOS.xyz, n = a.normalOS; float4 look;
                Place(p, n, a.pane, a.fling, look);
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
                V o; float3 p = a.positionOS.xyz, n = a.normalOS; float4 look;
                Place(p, n, a.pane, a.fling, look);
                o.cs = TransformObjectToHClip(p); o.n = TransformObjectToWorldNormal(n); return o;
            }
            half4 frag (V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
