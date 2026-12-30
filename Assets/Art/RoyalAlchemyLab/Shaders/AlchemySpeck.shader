// Royal alchemy lab (R1122): what the devices throw (2026-12-29): drops of molten metal out of a circle's burst and a pot's boil, sparks
// off the slug and the joints, ash, embers and the lines of the bellows' wind. Streaks along their own way, as long as they are fast.
// normal = its speed at the start (m/s); uv0 = the corner, which event (_AlchemyEvents: s since it, how much), how late (s); uv1 = how long it lives
// (s), its size (m), its length (s of its way), its weight (g); uv2.x = 1 it is drawn in to where it starts from instead (uv2.yzw its speed's
// drag, a chance, nothing); colour = linear, alpha 0 only light, else how much it covers.
Shader "ChessFight/AlchemySpeck"
{
    Properties { _Glow ("Light", Float) = 3 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+15" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Speck"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _AlchemyEvents[32];
            float _AlchemyClock;
            CBUFFER_START(UnityPerMaterial)
            float _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float3 go : NORMAL; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; };
            struct Varyings { float4 at : SV_POSITION; float3 uv : TEXCOORD0; half4 colour : TEXCOORD1; };
            float3 Way(float t, float3 from, float3 go, float drag, float weight, float drawn, float life)
            {
                if (drawn > .5) { float q = saturate(1 - t / life); return from + go * (q * q * life); }
                float s = drag > .01 ? (1 - exp(-drag * t)) / drag : t;
                return from + go * s + float3(0, -4.905 * weight * t * t, 0);
            }
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                float4 e = _AlchemyEvents[(int)(v.a.z + .5)];
                float t = e.x - v.a.w, life = v.b.x, q = t / life;
                float there = e.y * step(0.0, t) * smoothstep(0.0, .08, q) * (1 - smoothstep(.55, 1.0, q));
                if (there <= .004) { o.at = float4(2, 2, 2, 1); return o; }
                float3 p = Way(t, v.at.xyz, v.go, v.c.y, v.b.w, v.c.x, life), was = Way(max(t - v.b.z, 0), v.at.xyz, v.go, v.c.y, v.b.w, v.c.x, life);
                float3 world = TransformObjectToWorld(p), before = TransformObjectToWorld(was), eye = _WorldSpaceCameraPos - world;
                float far_ = length(eye), size = v.b.y, least = far_ * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float wide = max(size, least);
                there *= size / wide;
                float3 way = world - before;
                float long_ = length(way);
                way = long_ > 1e-4 ? way / long_ : float3(0, 1, 0);
                float3 side = cross(way, eye / far_);
                side /= max(length(side), 1e-3);
                float3 mid = (world + before) * .5;
                world = mid + way * (v.a.x * (long_ * .5 + wide)) + side * (v.a.y * wide);
                o.at = TransformWorldToHClip(world);
                o.uv = float3(v.a.xy, v.c.w);
                o.colour = half4(v.colour.rgb * (v.colour.a > 0 ? 1 : _Glow * (.75 + .5 * frac(v.c.z * 7.3 + t * 9.0))), v.colour.a) * (there * smoothstep(.7, 2.2, far_));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half thin = i.uv.z > .5 ? lerp(.10, 1.0, smoothstep(-1.0, .75, i.uv.x)) : 1;                     // drawn out to a point behind
                half y = i.uv.y / thin, across = saturate(1 - y * y), along = 1 - i.uv.x * i.uv.x;
                half a = across * across * saturate(along * (1.4 + .8 * i.uv.x));                                 // its head brighter than its tail
                return half4(i.colour.rgb * a * (i.colour.a > 0 ? i.colour.a : 1), i.colour.a * a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
