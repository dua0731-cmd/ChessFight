// R1123 12-25 (the user: "세공실 전용 조명 넣어줘") · the royal jewel workshop's sunlight seen along the sun's way, one texel a ray:
// white where the ray misses the hall, dark where its roof or a wall stops it, and where it comes in through the glass roof
// or an east window the shadow of that opening's gold lattice (jw_map.py's own numbers), soft as the sun's disc makes it.
// The bars' edges are bevelled glass: the three colours are bent a little apart (a thin rainbow at the lattice's rims), and
// beside each opening a few narrow spectra fall on the shaded stone, as cut glass throws them.
//   0 Mask   drawn once (again only if the sun or the hall turns)
//   1 Fade   that picture `_Weight` of the way from plain white: the way in and out of the hall
Shader "Hidden/ChessFight/VFX/Jewel Sun Mask"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Out { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Out vert(uint id : SV_VertexID)
        {
            Out o;
            o.uv = float2((id << 1) & 2, id & 2);
            o.positionCS = float4(o.uv * 2 - 1, 0, 1);
            #if UNITY_UV_STARTS_AT_TOP
            o.positionCS.y = -o.positionCS.y;
            #endif
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Mask"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            float4 _At, _Right, _Up, _Way;     // the hall's frame: the picture's middle, its half sides (m), the sun's way
            float4 _Lo, _Hi;                   // the hall's box
            float4 _Sky;                       // the glass roof: x0, x1, z0, z1
            float4 _Panes;                     // across, along, thin bars a pane, its height y
            float4 _Window;                    // half width, sill, spring, bays
            float4 _Look, _Glass;              // softness (m), bend (m), spectra; the glass's colour

            float Bar(float x, float wide, float soft) { return smoothstep(wide * 0.5 - soft, wide * 0.5 + soft, abs(x)); }   // 0 in the bar
            float Line(float x, float pitch) { return (frac(x / pitch + 0.5) - 0.5) * pitch; }                               // to the nearest of a row

            float Roof(float2 xz, float soft)
            {
                float2 in2 = min(xz - _Sky.xz, _Sky.yw - xz);
                float open = smoothstep(0.25 - soft, 0.25 + soft, min(in2.x, in2.y));
                float2 pane = float2((_Sky.y - _Sky.x) / _Panes.x, (_Sky.w - _Sky.z) / _Panes.y), q = xz - _Sky.xz;
                open *= Bar(Line(q.x, pane.x), 0.34, soft) * Bar(Line(q.y, pane.y), 0.34, soft);
                open *= lerp(1, Bar(Line(q.x, pane.x / _Panes.z), 0.14, soft) * Bar(Line(q.y, pane.y / _Panes.z), 0.14, soft), 0.85);
                float2 knot = float2(Line(q.x, pane.x), Line(q.y, pane.y));
                return open * smoothstep(0.26 - soft, 0.26 + soft, length(knot));
            }

            float Window(float2 zy, float soft)
            {
                float half_ = _Window.x, sill = _Window.y, spring = _Window.z, bay = _Hi.z / _Window.w;
                float u = Line(zy.x - bay * 0.5, bay), y = zy.y;
                float inside = y > spring ? half_ - length(float2(u, y - spring)) : min(half_ - abs(u), y - sill);
                float open = smoothstep(0.13 - soft, 0.13 + soft, inside);
                float third = half_ / 3, row = (spring - sill) / 3;
                float lights = Bar(abs(u) - third, 0.17, soft) * Bar(Line(y - sill, row), 0.12, soft);
                // over the spring: a big round eye between two small ones
                float eye = Bar(length(float2(u, y - spring - half_ * 0.665)) - half_ * 0.285, 0.16, soft)
                          * Bar(length(float2(abs(u) - half_ * 0.53, y - spring - half_ * 0.5)) - half_ * 0.17, 0.12, soft);
                return open * (y > spring + 0.1 ? eye : lights);
            }

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            half3 Spectrum(float t)            // 0 red .. 1 violet
            {
                half3 c = half3(1 - smoothstep(0.30, 0.55, t) + 0.45 * smoothstep(0.82, 1.0, t),
                                smoothstep(0.08, 0.38, t) * (1 - smoothstep(0.58, 0.80, t)), smoothstep(0.48, 0.72, t));
                return c * smoothstep(0, 0.12, t) * (1 - smoothstep(0.88, 1, t));
            }
            // a few narrow rainbows along a line of the wall or roof (s along it, d away from the glass, m), none in the glass's light
            half3 Spectra(float s, float d, float pitch, float seed)
            {
                float n = floor(s / pitch);
                half3 sum = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float id = n * 7 + k * 3 + seed;
                    float2 at = float2((n + 0.18 + 0.64 * Hash(id)) * pitch, 0.7 + 2.2 * Hash(id + 1));
                    float turn = (Hash(id + 2) - 0.5) * 1.5;
                    float2 q = float2(s, d) - at, x = float2(cos(turn), sin(turn));
                    float across = dot(q, x), along = dot(q, float2(-x.y, x.x)), wide = 0.42 + 0.3 * Hash(id + 4), tall = 0.55 + 0.7 * Hash(id + 3);
                    sum += Spectrum(across / wide + 0.5) * smoothstep(1, 0.35, abs(along) / tall) * (0.45 + 0.55 * Hash(id + 5));
                }
                return sum;
            }

            half4 frag(Out i) : SV_Target
            {
                float2 q = i.uv * 2 - 1;
                float3 p = _At.xyz + _Right.xyz * q.x + _Up.xyz * q.y, d = _Way.xyz;
                float3 inv = 1 / (abs(d) < 1e-5 ? 1e-5 : d), a = (_Lo.xyz - p) * inv, b = (_Hi.xyz - p) * inv;
                float3 near3 = min(a, b), far3 = max(a, b);
                float enter = max(near3.x, max(near3.y, near3.z)), leave = min(far3.x, min(far3.y, far3.z));
                if (enter >= leave) return 1;
                float soft = _Look.x, bend = _Look.y;
                half3 light = 0;
                if (enter == near3.y && d.y < 0)
                {
                    float2 xz = (p + d * ((_Panes.w - p.y) * inv.y)).xz;
                    light = half3(Roof(xz + float2(bend, bend * 0.6), soft), Roof(xz, soft), Roof(xz - float2(bend, bend * 0.6), soft)) * _Glass.rgb;
                    float out_ = _Sky.x - xz.x;
                    if (out_ > 0) light += Spectra(xz.y, out_, 7.0, 3) * step(_Sky.z, xz.y) * step(xz.y, _Sky.w) * _Look.z;
                    out_ = xz.x - _Sky.y;
                    if (out_ > 0) light += Spectra(xz.y, out_, 9.0, 41) * step(_Sky.z, xz.y) * step(xz.y, _Sky.w) * _Look.z;
                }
                else if (enter == near3.x && d.x < 0)
                {
                    float2 zy = (p + d * ((_Hi.x - p.x) * inv.x)).zy;
                    light = half3(Window(zy + float2(bend * 0.6, bend), soft), Window(zy, soft), Window(zy - float2(bend * 0.6, bend), soft)) * _Glass.rgb;
                    float out_ = _Window.y - zy.y;
                    if (out_ > 0) light += Spectra(zy.x, out_, _Hi.z / _Window.w, 17) * _Look.z;
                }
                return half4(saturate(light), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Fade"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_Mask);
            float _Weight;
            half4 frag(Out i) : SV_Target { return half4(lerp(half3(1, 1, 1), SAMPLE_TEXTURE2D_LOD(_Mask, sampler_LinearClamp, i.uv, 0).rgb, _Weight), 1); }
            ENDHLSL
        }
    }
    Fallback Off
}
