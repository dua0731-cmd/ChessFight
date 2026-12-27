// R1120 12-25, the user: "얼음은 오른쪽 모래는 왼쪽에 배치해주고 얼음이 나오는 구멍 모래가 덮히는 연출 디테일 살려서 만들어줘" - what the two carts
// beside the glazed bridge throw over its deck (IP_GlazeCommon.hlsl's frame and clock): the slush out of the sprinkler's
// mouth on the right, a fan that lands where the wave rises; the sand down the hopper's chute on to the spreading disc and
// off it across the deck, landing where the bank rises. Every point is a parcel thrown at a moment of the obstacle clock
// while its cart ran, so the fan grows out of the hole, rides along with the cart and tears off when the cart stops.
// POSITION: across the fan 0 - 1, along the flight 0 - 1, across the mouth -1 - 1. uv: what it is (0 slush, 1 sand off the disc,
// 2 sand down the chute), its layer's own number.
Shader "ChessFight/Royal Ice Pond Glaze Pour"
{
    Properties
    {
        _SandColor ("Sand", Color) = (0.80, 0.70, 0.55, 1)
        _WaterColor ("Slush", Color) = (0.16, 0.55, 0.68, 1)
        _Mouth ("The mouth: across, over the deck, behind the cart (m)", Vector) = (1.868, 0.65, 0.114, 0)
        _Disc ("The disc: across, over the deck, behind the cart (m)", Vector) = (-1.86, 0.37, 0.057, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+12" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "IP_GlazeCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SandColor, _WaterColor;
                float4 _Mouth, _Disc;
            CBUFFER_END
            struct Attributes { float3 v : POSITION; float2 kind : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 a : TEXCOORD1; float4 b : TEXCOORD2; float3 n : TEXCOORD3; };

            // a parcel's place (across, over the deck, below the crown); born: s after the cart set off it was thrown
            float3 Slush(float3 v, out float born)
            {
                float fly = lerp(0.24, 0.56, v.x), t = v.y * fly;
                born = _Glaze.x - t;
                float y0 = _Mouth.y + (v.x - 0.5) * 0.09, land = lerp(1.62, -1.90, v.x);
                float x = lerp(_Mouth.x, land, v.y), y = y0 + (4.905 * fly - y0 / fly) * t - 4.905 * t * t;
                float gust = (GN(float2(born * 9, v.x * 3)) - 0.5) * v.y;
                return float3(x, y + gust * 0.10, _Glaze.x * _Glaze.y + _Mouth.z + v.z * 0.25 * (1 + 0.5 * v.y) - 0.40 * v.y + gust * 0.16);
            }
            float3 Slung(float3 v, out float born)
            {
                float g = _Glaze.x - _Glaze.z, fly = lerp(0.20, 0.58, v.x), t = v.y * fly;
                born = g - t;
                float y0 = _Disc.y, land = lerp(-1.62, 1.94, v.x);
                float x = lerp(_Disc.x, land, v.y), y = y0 + (4.905 * fly - y0 / fly) * t - 4.905 * t * t;
                float gust = (GN(float2(born * 13 + 5, v.x * 4)) - 0.5) * v.y;
                return float3(x, y + gust * 0.12, g * _Glaze.w + _Disc.z + v.z * (0.10 + 0.24 * v.y) - 0.30 * v.y + gust * 0.14);
            }
            // out under the gate, down the iron chute, over its foot on to the disc
            float3 Chute(float3 v, out float born)
            {
                float g = _Glaze.x - _Glaze.z, s = v.y, x, y;
                born = g - s * 0.34;
                if (s < 0.16) { float k = s / 0.16; x = lerp(0.075, 0.125, k); y = lerp(0.70, 0.605, k * k); }
                else if (s < 0.78) { float k = (s - 0.16) / 0.62; x = lerp(0.125, 0.455, k); y = lerp(0.605, 0.462, k); }
                else { float k = (s - 0.78) / 0.22; x = lerp(0.455, 0.545, k); y = lerp(0.462, 0.355, k * k); }
                float lie = 0.022 * (1 - v.z * v.z) * smoothstep(0, 0.1, s) + 0.012 * GN(float2(v.z * 4, born * 26));
                return float3(-2.55 + x, y + lie, g * _Glaze.w + 0.092 + v.z * lerp(0.15, 0.115, s));
            }
            // (branches, not ? : - that runs all three, and the last one's `born` stayed)
            float3 Place(float3 v, float kind, out float born)
            {
                float b0, b1, b2;
                float3 a = Slush(v, b0), b = Slung(v, b1), c = Chute(v, b2);
                born = kind < 0.5 ? b0 : kind < 1.5 ? b1 : b2;
                return kind < 0.5 ? a : kind < 1.5 ? b : c;
            }
            // grains without a lattice: three sizes, each turned its own way, gone before a pixel is as wide as they are
            float Grains(float2 p, float px)
            {
                float2 a = float2(0.80 * p.x + 0.60 * p.y, 0.80 * p.y - 0.60 * p.x), b = float2(0.35 * p.x - 0.94 * p.y, 0.94 * p.x + 0.35 * p.y);
                float3 keep = saturate(1.5 - px * float3(28, 70, 170) * 1.3);
                return 0.5 + (GN(a * 28) - 0.5) * 0.45 * keep.x + (GN(b * 70 + 9) - 0.5) * 0.55 * keep.y + (GN(a * 170 + b * 9) - 0.5) * 0.65 * keep.z;
            }

            Varyings vert (Attributes i)
            {
                Varyings o;
                float born, x;
                float3 p = Place(i.v, i.kind.x, born);
                float3 q = Place(i.v + float3(0.02, 0, 0), i.kind.x, x), r = Place(i.v + float3(0, 0.03, 0), i.kind.x, x), w = Place(i.v + float3(0, 0, 0.1), i.kind.x, x);
                float3 side = i.kind.y > 0.5 ? w - p : q - p;                    // (layers over 0.5 lie across the mouth)
                o.ws = TransformObjectToWorld(OnDeck(p.xz, max(p.y, 0.015)));
                o.positionCS = TransformWorldToHClip(o.ws);
                o.a = i.v;
                o.b = float4(born, i.kind.x, i.kind.y, ComputeFogFactor(o.positionCS.z));
                o.n = TransformObjectToWorldNormal(normalize(cross(OnDeck(side.xz, side.y) - OnDeck(0, 0), OnDeck((r - p).xz, r.y - p.y) - OnDeck(0, 0)) + 1e-6));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float born = i.b.x, kind = i.b.y, own = i.b.z * 37, run = _Deck.x / (kind < 0.5 ? _Glaze.y : _Glaze.w);
                float across = i.b.z > 0.5 && kind < 1.5 ? i.a.z * 0.10 + i.a.x : i.a.x, s = i.a.y;
                float ends = (GN(float2(across * 14 + own, 3)) - 0.5) * 0.05;     // the first and the last of it: ragged
                clip(min(born + ends * s, run - born + ends) + (kind > 1.5 ? 0.12 : 0));
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws), N = normalize(i.n);
                N *= dot(N, V) < 0 ? -1 : 1;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 c; float a;
                // strands: fixed to the parcels, so they fly with them
                float2 m = float2(across, born);
                float ropes = GN(m * float2(17, 6) + own) * 0.42 + GN(m * float2(43, 13) + own * 3) * 0.33 + GN(m * float2(96, 27) + own * 5) * 0.25;
                float clumps = GN(m * float2(11, 34) + own * 7);
                float layerEdge = 1 - smoothstep(0.75, 1.0, abs(i.a.z)) * (i.b.z > 0.5 ? 1 : 0);
                if (kind < 0.5)
                {
                    // slush: whole at the mouth, ropes and rags of it further out, knocked to bits as it lands
                    float thr = lerp(-0.12, 0.50, pow(abs(s), 0.65)) + 0.10 * smoothstep(0.82, 1, s);
                    float body = ropes * 0.72 + clumps * 0.28;
                    a = smoothstep(thr, thr + 0.16, body) * layerEdge;
                    float torn = 1 - smoothstep(thr + 0.06, thr + 0.24, body);
                    float2 e = float2(0.004, 0.006);
                    float gx = GN((m + float2(e.x, 0)) * float2(43, 13) + own * 3) - GN((m - float2(e.x, 0)) * float2(43, 13) + own * 3);
                    float gy = GN((m + float2(0, e.y)) * float2(17, 34) + own) - GN((m - float2(0, e.y)) * float2(17, 34) + own);
                    float3 X = normalize(cross(N, float3(0, 1, 0)) + 1e-4), n = normalize(N + X * gx * 2.2 + cross(X, N) * gy * 1.6);
                    // the ice in it: splinters and lumps, each its own facet
                    float3 bits = GCells(m * float2(38, 26) + own);
                    float bit = step(0.60, bits.z) * smoothstep(0.34, 0.24, bits.x);
                    float facet = frac(bits.z * 57.3);
                    float3 nb = normalize(n + (float3(facet, frac(bits.z * 91.7), frac(bits.z * 23.1)) - 0.5) * 1.5);
                    n = normalize(lerp(n, nb, bit));
                    float white = saturate(torn * 0.85 + smoothstep(0.52, 0.72, ropes) * 0.45 + s * s * 0.35);
                    half3 body_ = lerp(_WaterColor.rgb, half3(0.92, 0.97, 1), white);
                    body_ = lerp(body_, half3(0.70, 0.92, 0.98) * (0.75 + 0.45 * facet), bit * 0.85);
                    float through = 0.5 + 0.5 * saturate(-dot(n, sun.direction));
                    half3 light = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * 0.75 + through * 0.35) * lerp(0.45, 1, sun.shadowAttenuation);
                    float fres = 0.04 + 0.96 * pow(1 - saturate(dot(n, V)), 5);
                    c = lerp(body_ * light, GlossyEnvironmentReflection(reflect(-V, n), 0.15, 1), fres * (1 - white * 0.7) * 0.8);
                    c += sun.color * pow(saturate(dot(n, normalize(sun.direction + V))), 120) * (1.2 + 2.4 * bit) * sun.shadowAttenuation;
                    a *= lerp(lerp(0.62, 0.90, white), 0.96, bit) * smoothstep(1.0, 0.93, s);
                }
                else
                {
                    float2 at = kind > 1.5 ? float2(i.a.z * 0.15, born * 1.6) : float2(m.x * 3.6, born * 5) + own;
                    float px = max(length(ddx(at)), length(ddy(at)));
                    float grain = Grains(at, px), coarse = GN(at * 11);
                    if (kind > 1.5)
                    {
                        a = smoothstep(1.0, 0.80, abs(i.a.z) + (grain - 0.5) * 0.35 + (GN(float2(i.a.z * 2, born * 18)) - 0.5) * 0.16) * smoothstep(1, 0.96, s);
                        ropes = GN(float2(i.a.z * 7, born * 11));
                    }
                    else
                    {
                        // a curtain of it off the disc, thinning into streaks of single grains
                        float thr = lerp(0.02, 0.50, pow(abs(s), 0.8));
                        float body = ropes * 0.70 + clumps * 0.30 + (grain - 0.5) * 0.34;
                        a = smoothstep(thr, thr + 0.11, body) * layerEdge * smoothstep(1.0, 0.95, s) * 0.95;
                    }
                    // (yellow as the load while it leaves the hopper, the deck's own colour as it lands)
                    half3 own_ = lerp(half3(0.80, 0.62, 0.30), _SandColor.rgb, kind > 1.5 ? 0.35 * s : 0.35 + 0.65 * s);
                    half3 base = own_ * (0.70 + 0.44 * grain + 0.20 * (coarse - 0.5)) * (0.88 + 0.24 * ropes);
                    float wrap = saturate(dot(N, sun.direction) * 0.5 + 0.5);
                    c = base * (SampleSH(N) * 0.95 + sun.color * (0.30 + 0.55 * wrap) * lerp(0.45, 1, sun.shadowAttenuation));
                }
                clip(a - 0.01);
                return half4(MixFog(c, i.b.w), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
