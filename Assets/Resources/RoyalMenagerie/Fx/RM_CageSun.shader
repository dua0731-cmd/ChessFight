// R1121 12-27 (the user: "동물원 전용 조명 세팅해줘") · the great birdcage's shadow, seen along the sun's way, one texel a ray:
// white where the ray meets nothing, darker where it comes in past one of the dome's sixteen ribs, a ring, an upright bar or
// the gold crown (rm_z6_cage.py's own numbers). The sun is a disc half a degree wide, so a bar's shade is as wide as the
// bar and .0093 of the way it falls, and as much paler: crisp by the bars' feet, a faint broad band under the dome's top.
// Drawn once (again only as the light fades in and out, or if the sun or the zoo turns) and hung on the sun as its cookie
// by RoyalMenagerieLighting: it lies over the whole zoo, not only the 40 m that shadows are drawn in.
Shader "Hidden/ChessFight/VFX/Menagerie Cage Sun"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "Mask"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _At, _Right, _Up, _Way;     // the zoo's frame: the picture's middle, its half sides (m), the sun's way
            float4 _Cage;                      // its middle z, radius, the wall's top, the crown's height
            float4 _Look;                      // how dark (0 - 1), the floor the shade is reckoned on (y), softness (x the sun's), the uprights'
            float4 _Shade;                     // what is left of the sun's colour in the shade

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

            // the shade of a rod `wide` across, `off` from the ray, its light spread over `blur`
            float Rod(float off, float wide, float blur)
            {
                return min(1, wide / blur) * (1 - smoothstep(0, (wide + blur) * 0.5, abs(off) - max(0, wide - blur) * 0.5));
            }
            // how far the ray passes a rod that runs along `run`, `away` from it on the cage's face
            float Off(float3 away, float3 run, float3 way) { float3 n = cross(way, run); return dot(away, n / max(length(n), 1e-3)); }

            half4 frag(Out i) : SV_Target
            {
                float2 q = i.uv * 2 - 1;
                float3 p = _At.xyz + _Right.xyz * q.x + _Up.xyz * q.y, d = _Way.xyz;
                float R = _Cage.y, wall = _Cage.z, rise = _Cage.w - _Cage.z;
                p.z -= _Cage.x;                                               // from the cage's middle
                float fall = 1 / max(-d.y, 0.05), lit = 1;
                #define BLUR(high) max(0.05, 0.0093 * _Look.z * max(1.5, ((high) - _Look.y) * fall))

                // the gold crown on the top
                float3 crown = float3(0, _Cage.w + 0.7, 0) - p;
                float blur = BLUR(_Cage.w);
                float round_ = 1 - smoothstep(2.45 - blur * 0.5, 2.45 + blur * 0.5, length(cross(crown, d)));

                // in through the dome ...
                float3 s = 1 / float3(R, rise, R), o = (p - float3(0, wall, 0)) * s, v = d * s;
                float a = dot(v, v), b = dot(o, v), c = dot(o, o) - 1, h = b * b - a * c;
                float shade = 0;
                bool dome = false;
                if (h > 0)
                {
                    float3 at = p + d * ((-b - sqrt(h)) / a);
                    if (at.y >= wall)
                    {
                        dome = true;
                        float r = length(at.xz), turn = atan2(at.x, at.z), step_ = TWO_PI / 16, rib = round(turn / step_) * step_;
                        float2 out_ = float2(sin(rib), cos(rib));
                        float up = (at.y - wall) / rise, along = max(dot(at.xz, out_), 1e-3);
                        float3 run = normalize(float3(-out_.x * R * up, rise * along / R, -out_.y * R * up));
                        float3 away = float3(at.x - out_.x * along, 0, at.z - out_.y * along);
                        shade = Rod(Off(away, run, d), 0.18, BLUR(at.y)) * step(3, r);
                    }
                }
                // ... or through the bars of its wall
                float a2 = dot(d.xz, d.xz), b2 = dot(p.xz, d.xz), c2 = dot(p.xz, p.xz) - R * R, h2 = b2 * b2 - a2 * c2;
                if (h2 > 0)
                {
                    float3 at = p + d * ((-b2 - sqrt(h2)) / a2);
                    float2 out_ = at.xz / R;
                    float3 round3 = float3(out_.y, 0, -out_.x);
                    float ring = 0;
                    [unroll] for (int k = 1; k <= 3; k++) ring = max(ring, Rod(Off(float3(0, at.y - 6 * k, 0), round3, d), 0.16, BLUR(6.0 * k)));
                    shade = max(shade, ring);
                    if (!dome && at.y > 0 && at.y < wall)
                    {
                        float turn = atan2(at.x, at.z), step_ = TWO_PI / 140;
                        float off = (turn / step_ - round(turn / step_)) * step_ * R;
                        shade = max(shade, Rod(Off(round3 * off, float3(0, 1, 0), d), 0.11, BLUR(at.y)) * _Look.w);
                    }
                }
                lit = (1 - shade) * (1 - round_);
                return half4(lerp(half3(1, 1, 1), lerp(_Shade.rgb, half3(1, 1, 1), lit), _Look.x), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
