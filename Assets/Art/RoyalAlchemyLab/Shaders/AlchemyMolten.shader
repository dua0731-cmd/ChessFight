// Royal alchemy lab (R1122): liquid gold and white-hot metal (2026-12-29). uv0.z says what a piece is: 0 as it stands (the flask's splash), 1 the hot
// slug that climbs the cooling worm (uv1 = the worm's foot; _AlchemySlug.x = its height, y = there), 2 a drop on its way along a throw
// (position = where it starts, normal = out of the drop, uv0.xy = its place in the row, its size, uv1 = the throw's speed and seconds),
// 3 one of the two threads that wind down on to a landing, a caduceus's snakes (uv0.xy = along, round it, w = which; uv1 = height, how far
// out, how thick, a chance). Colour = its own (linear), alpha = how hot.
Shader "ChessFight/AlchemyMolten"
{
    Properties { _Glow ("Light of its own", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+30" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Molten"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _AlchemySlug;
            float _AlchemyClock;
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 normal : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 at : SV_POSITION; float3 normal : TEXCOORD0; float3 eye : TEXCOORD1; half4 colour : TEXCOORD2; float4 own : TEXCOORD3; float fog : TEXCOORD4; };
            float Hash(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + float2(1, 1)), f.x), f.y);
            }
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                float beat = _AlchemyClock * 6.2832 / 240.0;
                float3 p = v.at.xyz, n = v.normal;
                half4 colour = v.colour;
                if (v.a.z < .5) colour = half4(1.0, .60, .12, .22);
                else if (v.a.z < 1.5)
                {
                    if (_AlchemySlug.y < .5) { o.at = float4(2, 2, 2, 1); return o; }
                    p += n * (.035 * sin(v.a.x * 5.0 + beat * 720.0) + .022 * sin(v.a.x * 11.0 - beat * 1080.0 + v.a.y));
                    p += v.b.xyz + float3(0, _AlchemySlug.x, 0);
                }
                else if (v.a.z < 2.5)
                {
                    float k = frac(_AlchemyClock / 2.4 + v.a.x), t = k * v.b.w, size = v.a.y * saturate(min(k, 1 - k) / .08);
                    float3 way = v.b.xyz + float3(0, -9.81 * t, 0);
                    p += v.b.xyz * t + float3(0, -4.905 * t * t, 0);
                    way = normalize(way);
                    float along = dot(n, way), tail = saturate(-along);
                    float3 off = n - way * along;
                    p += off * (size * (1 - .62 * tail)) + way * (along * size * (1 + 2.0 * tail));
                    n = normalize(off + way * (along * .5));
                }
                else
                {
                    float3 middle = TransformObjectToWorld(p + float3(0, 2.6, 0));
                    float far_ = distance(_WorldSpaceCameraPos, middle), shown = saturate((far_ - 7.0) / 3.0);         // LandingLight's
                    if (shown <= 0) { o.at = float4(2, 2, 2, 1); return o; }
                    float h = v.a.x, turn = 6.2832 * (1.5 * h + .5 * v.a.w) + beat * 30.0, reach = v.b.y * (1 - .55 * h);
                    float staff = step(1.5, v.a.w);
                    reach *= 1 - staff;
                    float3 out_ = float3(cos(turn), 0, sin(turn)), way = normalize(float3(-out_.z * reach * 9.42, v.b.x, out_.x * reach * 9.42));
                    float3 round_ = cross(way, out_);
                    n = out_ * cos(v.a.y) + round_ * sin(v.a.y);
                    float lump = sin(h * 19.0 + beat * 300.0 + v.b.w * 6.0);                                    // beads of it run down
                    float thick = max(v.b.z, far_ * .0021) * (1 + .75 * lump * lump * lump) * shown * smoothstep(1.0, .82, h);
                    p += out_ * reach + float3(0, h * v.b.x, 0) + n * thick;
                }
                float3 world = TransformObjectToWorld(p);
                o.at = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(n);
                o.eye = _WorldSpaceCameraPos - world;
                o.colour = colour;
                o.own = v.a;
                o.fog = ComputeFogFactor(o.at.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 v = normalize(i.eye), n = normalize(i.normal);
                n = dot(n, v) < 0 ? -n : n;
                half3 r = reflect(-v, n), own = i.colour.rgb;
                half facing = saturate(dot(n, v)), hot = i.colour.a;
                // a hall to mirror: a dark floor lit by the melt, stone, the open sky over it (AlchemyLiquid's)
                half3 seen = lerp(lerp(own * own * .45, own * .05, smoothstep(-.70, -.15, r.y)), half3(.75, .88, 1.0), smoothstep(.28, .50, r.y) * (1 - .75 * smoothstep(.62, .80, r.y)));
                half3 metal = lerp(own * (.45 + .55 * own), 1, pow(1 - facing, 4) * .6);
                half sun = pow(saturate(dot(r, _MainLightPosition.xyz)), 40), shine = smoothstep(.40, .50, r.y) * (1 - smoothstep(.56, .66, r.y));
                half3 c = seen * metal * 1.3 + (_MainLightColor.rgb * sun * .9 + shine * .5) * lerp(metal, 1, .5);
                c += own * (.10 + .30 * facing) * _Glow;
                if (i.own.z > .5 && i.own.z < 1.5)
                {
                    // white-hot, a thin crust that breaks as it rolls
                    float2 q = float2(i.own.x * 4.0, i.own.y * 1.3 - _AlchemyClock * 1.2);
                    q = float2(q.x * .80 - q.y * .60, q.x * .60 + q.y * .80);
                    q += (float2(Noise(q * 1.7 + 3.0), Noise(q * 1.7 + 17.0)) - .5) * 1.5;                       // (bent, or its cells show)
                    half crust = smoothstep(.44, .80, Noise(q * 1.3) * .5 + Noise(float2(q.y, -q.x) * 2.9 + 9.0) * .32 + Noise(q * 6.1) * .18);
                    half3 light = lerp(half3(1.0, .20, .02), half3(1.0, .74, .30), saturate(facing * 1.35 - .30)) * (1.0 + 1.1 * facing * facing);
                    c = lerp(light, c * .4 + half3(.42, .06, .005), crust * .80);
                }
                else c += lerp(own, 1, .25) * (hot * 1.5 * facing * facing * _Glow);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
