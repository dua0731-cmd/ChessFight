// R1120 12-26 - the grains the pavilion's snow floor is made of (RoyalIcePondSnow.cs), in place of the snow that fell: a quad
// each, all from its own number (nothing kept, no compute). They lie on the cover (IP_SnowCover.shader) as deep as it is now -
// gone where the plough has just been, pressed down in a footprint, thrown up on its rim. The chute's grains
// (IP_ChuteSnowGrains.shader) over the roof.
Shader "ChessFight/Royal Ice Pond Snow Floor"
{
    Properties
    {
        _SnowColor ("Snow", Color) = (0.95, 0.975, 1.0, 1)
        _Shade ("In shade", Color) = (0.74, 0.83, 0.97, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define SNOW_TRACKS
            #include "IP_SnowCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor, _Shade;
            CBUFFER_END
            uint Pcg(uint v) { uint s = v * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
            float Rnd(inout uint s) { s = Pcg(s); return (s >> 8) / 16777216.0; }
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 q : TEXCOORD0;
                float2 more : TEXCOORD1;        // alpha, fog
                half3 sunVS : TEXCOORD2;
                half3 lit : TEXCOORD3;
                half3 dim : TEXCOORD4;
                float seed : TEXCOORD5;
            };
            Varyings vert (uint vid : SV_VertexID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(-10, -10, -10, 1);
                uint id = vid >> 2, corner = vid & 3, s = id * 7919u + 29u;
                float a = Rnd(s) * 2 * SNOW_PI, b = Rnd(s), c = Rnd(s), d = Rnd(s);
                // one in six slips down off the crown into the lane, now and then: where the lane's new snow comes from
                float slip = frac(c * 91.3) < 0.16 ? frac(b + _Fall.w / (_Sweep.z * 100) * floor(40 + 45 * frac(c * 57.1))) : -1;
                float r = slip < 0 ? lerp(0.45, EAVE + 0.04, sqrt(b)) : lerp(0.5, LANE_OUT, slip);
                float2 xz = float2(cos(a), sin(a)) * r;
                float2 roof = RoofAt(xz);
                // farther off fewer do: they are smaller than a pixel there
                if (frac(c * 23.7) * distance(_WorldSpaceCameraPos, TransformObjectToWorld(float3(xz.x, roof.x, xz.y))) > 8) return o;
                float trod = Trod(xz), deep = SnowLies(SnowDepth(xz), trod);
                if (deep < 0.006 && c > 0.06) return o;
                if (trod < -0.4 && c > 0.35) return o;            // a sole leaves it smooth
                float size = lerp(0.0055, 0.015, d * d * d) * (1 + 14 * max(trod, 0));
                float3 p = float3(xz.x, roof.x + max(deep, 0) + size * 0.4, xz.y);
                float2 q = float2(corner & 1, corner >> 1) * 2.0 - 1.0;
                float3 centre = TransformObjectToWorld(p);
                float3 V = normalize(_WorldSpaceCameraPos - centre);
                float3 right = normalize(cross(float3(0, 1, 0), V) + 1e-4), up = cross(V, right);
                float pxPerM = abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / max(TransformWorldToHClip(centre).w, 1e-3);
                float grow = clamp(1.0 / max(size * pxPerM, 1e-6), 1.0, 4.0);
                o.positionCS = TransformWorldToHClip(centre + (right * q.x + up * q.y) * size * grow);
                o.q = q;
                Light sun = GetMainLight(TransformWorldToShadowCoord(centre + V * 0.03));
                half3 sky = SampleSH(half3(0, 1, 0));
                half lightOn = lerp(0.05, 1, sun.shadowAttenuation);
                o.lit = _SnowColor.rgb * (sky * 0.92 + sun.color * 0.80 * lightOn) * (half3(0.86, 0.90, 0.96) + half3(0.14, 0.10, 0.04) * smoothstep(0.1, 0.75, frac(c * 7.31)));
                o.dim = _Shade.rgb * (sky * 0.74 + sun.color * 0.40 * lightOn);
                o.sunVS = half3(dot(sun.direction, right), dot(sun.direction, up), dot(sun.direction, V));
                o.more = float2(0.96 / lerp(1, grow, 0.8), ComputeFogFactor(o.positionCS.z));
                o.seed = c;
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float r = length(i.q), ang = atan2(i.q.y, i.q.x), s = i.seed * 40;
                float out_ = 0.84 + 0.07 * sin(ang * 4 + s) + 0.08 * sin(ang * 7 + s * 1.7);
                half a = i.more.x * smoothstep(out_, out_ * 0.55, r);
                clip(a - 0.004);
                half3 n = half3(i.q, sqrt(saturate(1 - r * r)));
                half3 c = lerp(i.dim, i.lit, saturate(dot(n, i.sunVS) * 0.6 + 0.45));
                return half4(MixFog(c, i.more.y), a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
