// The rook rampart's ground (R1153, 2026-12-25): the lawn, the attackers' bank of bare earth, the ditch and the land round
// the castle, out of two painted pictures (grass, earth) that stay sharp under a runner's feet. One picture over the whole
// lawn was 3.4 cm to a texel, blurred from close by; here every spot mixes three looks at a picture 2 to 7 m across, each
// shifted and turned by its own corner of a grid of triangles, so no repeat is seen (ArtSource/PawnRush/RookRampartModels/
// join/ground.py does the same for the look pictures). The grass keeps its blades upright: it turns only a little.
//   _Edge says how far the edge of the earth is (0.5: on it, 1: 1.5 m inside, 0: 1.5 m out on the lawn), and high blades
//   reach over the earth. No picture is all grass, _Bare 1 all earth. uv = metres in the section's own frame.
//   Steep earth is painted from the side, so that nothing is stretched.
//   The slow light and dark over a wide lawn is the earth picture's own mottling, looked at very large; so are the soft
//   bands of light a few steps wide. A tuft is one green, lighter or darker (channel by channel its picture turned to
//   yellow and teal specks), and drawn taller than in the picture, because a runner sees the lawn at a slant; from afar
//   the tufts fade, so that the lawn lies calm.
// URP: lit like URP's Lit (Shaders/URP/CFLit.hlsl: the sun and its shadows, the section's second light, sky, fog).
Shader "ChessFight/Rook Rampart Ground"
{
    Properties
    {
        [NoScaleOffset] _Grass ("Grass (sRGB, repeats)", 2D) = "gray" {}
        [NoScaleOffset] _Earth ("Earth (sRGB, repeats)", 2D) = "gray" {}
        [NoScaleOffset] _Edge ("Metres to the earth's edge (linear; none: all grass)", 2D) = "black" {}
        _EdgeBox ("That picture's west and south side (m), 1 / width, 1 / height", Vector) = (0, 0, 1, 1)
        _GrassMean ("Grass: the picture's mean (linear), its size (m)", Vector) = (0.5, 0.5, 0.5, 2.8)
        _GrassColor ("Grass: the mean it shall have (linear), its contrast", Vector) = (0.168, 0.283, 0.065, 1.1)
        _GrassSwing ("Grass: how far red, green and blue go with light and dark", Vector) = (1.3, 0.88, 1.2, 0)
        _GrassLook ("Grass: how much taller its tufts are; its soft light and dark: how strong, how large (m); how far the tufts fade from afar", Vector) = (1.8, 1.8, 5, 0.7)
        _EarthMean ("Earth: the picture's mean (linear), its size (m)", Vector) = (0.5, 0.5, 0.5, 5)
        _EarthColor ("Earth: the mean it shall have (linear), its contrast", Vector) = (0.38, 0.23, 0.12, 0.7)
        _Slow ("Slow light and dark on the grass: how strong, how large (m)", Vector) = (1, 38, 0, 0)
        [ToggleUI] _Bare ("All of it is earth", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _EdgeBox;
        float4 _GrassMean, _GrassColor, _GrassSwing, _GrassLook, _EarthMean, _EarthColor;
        float4 _Slow;
        half _Bare, _Smoothness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CFLitVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define CF_SURFACE_NONE
            #include "Assets/Shaders/URP/CFLit.hlsl"

            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_Earth); SAMPLER(sampler_Earth);
            TEXTURE2D(_Edge); SAMPLER(sampler_Edge);

            // How light a colour is to the eye, roughly.
            float Light01(float3 c) { return dot(c, float3(0.3, 0.6, 0.1)); }

            // Three numbers between 0 and 1 that belong to one corner of the grid.
            float3 Own(int2 corner, uint seed)
            {
                uint n = (asuint(corner.x) * 73856093u) ^ (asuint(corner.y) * 19349663u) ^ (seed * 83492791u);
                n = (n ^ (n >> 15)) * 2246822519u;
                n = (n ^ (n >> 13)) * 3266489917u;
                n = n ^ (n >> 16);
                return float3(n & 1023u, (n >> 10) & 1023u, (n >> 20) & 1023u) / 1023.0;
            }

            // The picture (its mean, `size` metres across) at p metres, without a repeat to be seen. turn: how far a look may
            // be turned (radians); dx, dy: how p changes from one pixel to the next.
            float3 Looks(TEXTURE2D_PARAM(picture, itsSampler), float3 mean, float size, float2 p, float2 dx, float2 dy, float turn, uint seed)
            {
                float2 q = p / (size * 0.6);
                float2 a = float2(q.x - q.y * 0.57735027, q.y * 1.15470054);
                float2 f = frac(a);
                int2 c = int2(floor(a));
                bool up = f.x + f.y < 1.0;
                int2 corners[3];
                corners[0] = up ? c : c + int2(1, 1);
                corners[1] = up ? c + int2(1, 0) : c + int2(0, 1);
                corners[2] = up ? c + int2(0, 1) : c + int2(1, 0);
                float3 w = up ? float3(1.0 - f.x - f.y, f.x, f.y) : float3(f.x + f.y - 1.0, 1.0 - f.x, 1.0 - f.y);
                w = w * w * w;
                w = w * w;
                w /= max(w.x, max(w.y, w.z));
                float3 sum = 0.0;
                UNITY_UNROLL
                for (int k = 0; k < 3; k++)
                {
                    UNITY_BRANCH
                    if (w[k] > 0.01)   // most spots lie well inside one look
                    {
                        float3 own = Own(corners[k], seed);
                        float s, t;
                        sincos((own.z * 2.0 - 1.0) * turn, s, t);
                        float2x2 m = float2x2(t, -s, s, t);
                        sum += w[k] * (SAMPLE_TEXTURE2D_GRAD(picture, itsSampler, mul(m, p) / size + own.xy, mul(m, dx) / size, mul(m, dy) / size).rgb - mean);
                    }
                }
                return mean + sum / sqrt(dot(w, w));
            }

            float3 Bare(float3 p, float3 dx, float3 dy, float3 n)
            {
                float level = saturate((abs(n.y) - 0.55) * 4.0);
                float3 c = 0.0;
                UNITY_BRANCH
                if (level > 0.0)
                    c += level * Looks(TEXTURE2D_ARGS(_Earth, sampler_Earth), _EarthMean.rgb, _EarthMean.w, p.xz, dx.xz, dy.xz, 3.14159, 2u);
                UNITY_BRANCH
                if (level < 1.0)
                {
                    bool east = abs(n.x) > abs(n.z);
                    float2 q = east ? p.zy : p.xy, qx = east ? dx.zy : dx.xy, qy = east ? dy.zy : dy.xy;
                    c += (1.0 - level) * Looks(TEXTURE2D_ARGS(_Earth, sampler_Earth), _EarthMean.rgb, _EarthMean.w, q + float2(31.7, 0.0), qx, qy, 3.14159, 3u);
                }
                return (_EarthMean.rgb + (c - _EarthMean.rgb) * _EarthColor.w) * _EarthColor.rgb / _EarthMean.rgb;
            }

            // The lawn's soft light and dark at p, about 0: the earth picture's mottling, never finer than a 32nd of its size.
            float Soft(float2 p, float2 dx, float2 dy)
            {
                float least = _GrassLook.z / 32.0;
                dx *= max(1.0, least / max(length(dx), 1e-5));
                dy *= max(1.0, least / max(length(dy), 1e-5));
                float3 c = Looks(TEXTURE2D_ARGS(_Earth, sampler_Earth), _EarthMean.rgb, _GrassLook.z, p, dx, dy, 3.14159, 5u);
                return Light01(c) / Light01(_EarthMean.rgb) - 1.0;
            }

            half4 frag(CFLitVaryings i) : SV_Target
            {
                float3 p = i.positionWS;
                float3 dx = ddx(p), dy = ddy(p);
                float3 n = normalize(i.normalWS);
                float inside = SAMPLE_TEXTURE2D(_Edge, sampler_Edge, (i.uv - _EdgeBox.xy) * _EdgeBox.zw).r * 3.0 - 1.5 + 3.0 * _Bare;   // metres
                float soft = 0.12 + fwidth(inside);
                float bare = inside > 1.4 ? 1.0 : 0.0;
                float3 c = 0.0;
                UNITY_BRANCH
                if (bare < 0.5)
                {
                    float2 tall = float2(1.0, 1.0 / _GrassLook.x);
                    c = Looks(TEXTURE2D_ARGS(_Grass, sampler_Grass), _GrassMean.rgb, _GrassMean.w, p.xz * tall, dx.xz * tall, dy.xz * tall, 0.35, 1u);
                    float high = Light01(c) / Light01(_GrassMean.rgb) - 1.0;   // a blade's light tip stands high
                    bare = saturate((inside - high * 0.45) / soft + 0.5);
                    float2 wide = p.xz / _Slow.y;
                    float slow = Light01(SAMPLE_TEXTURE2D_LOD(_Earth, sampler_Earth, wide, 5.0).rgb
                                         + SAMPLE_TEXTURE2D_LOD(_Earth, sampler_Earth, wide.yx * 2.7 + 0.37, 5.0).rgb) / Light01(_EarthMean.rgb) - 2.0;
                    float px = max(min(length(dx.xz), length(dy.xz)), 1e-4);   // metres: the tufts are whole up to 2 cm, faded from 32 cm on
                    float tufts = high * _GrassColor.w * (1.0 - _GrassLook.w * saturate(log2(px * 50.0) * 0.25));
                    float3 tone = max(1.0 + tufts * _GrassSwing.rgb, 0.0) * (1.0 + Soft(p.xz, dx.xz, dy.xz) * _GrassLook.y * _GrassSwing.rgb);
                    c = _GrassColor.rgb * tone * (1.0 + slow * _Slow.x);
                }
                UNITY_BRANCH
                if (bare > 0.0)
                    c = lerp(c, Bare(p, dx, dy, n), bare);
                return CFShade(i, half3(max(c, 0.0)), 0.0, _Smoothness, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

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

            HLSLPROGRAM
            #pragma vertex CFDepthVertex
            #pragma fragment CFShadowFragment
            #pragma multi_compile_instancing
            #include "Assets/Shaders/URP/CFShadowCaster.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
}
