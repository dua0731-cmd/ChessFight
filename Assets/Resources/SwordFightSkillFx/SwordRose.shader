// The queen's 장미 사슬검 (2026-12-31, the reworked version SwordVariant.Trio; the user: "사슬이 처음에 사슬처럼 감싸쥐며 적을
// 붙잡고 돌아야 하며 주위에 장미색이 풍겨야 해"): what is rose about it. SwordFightSkillFx.RoseChain.cs drives it; the chain's own
// links are plain lit steel. Three looks, a keyword each:
// ROSE_PETAL - a petal (uv.x -1..1 across, uv.y 0 at its foot .. 1 at its tip): its outline cut here, lit on both sides, the
//              light through it. The petals in the air and the roses that open on the coils. Vertex colour: rgb tints it, a
//              fades it.
// ROSE_AURA  - rose-coloured air rising and turning round the piece in the coils: a shell round it (uv.x once round, uv.y up),
//              thinned out where the shell is seen edge on, so it has no outline.
// ROSE_GLOW  - a soft rose light along the chain, brighter beats running down it to the piece (uv.x m along, uv.y -1..1 across).
// The colours are properties, so a foe's turn red on the other side's screens by itself (SkillTeamTint).
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Rose"
{
    Properties
    {
        [HDR] _Edge ("Rose", Color) = (0.88, 0.2, 0.4, 1)
        [HDR] _Lip ("Pale", Color) = (1, 0.74, 0.82, 1)
        _Deep ("Deep", Color) = (0.36, 0.02, 0.1, 1)
        _Leaf ("Gold leaf (a petal whose vertex green is twice its red)", Color) = (0.96, 0.74, 0.42, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Heat ("Its own light", Float) = 0.2
        _Clock ("Clock (s)", Float) = 0
        _Src ("Src", Float) = 1
        _Dst ("Dst", Float) = 10
        _Write ("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+14" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend [_Src] [_Dst]
        ZWrite [_Write]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local ROSE_PETAL ROSE_AURA ROSE_GLOW
            #include "UnityCG.cginc"

            float4 _Edge, _Lip, _Deep, _Leaf;
            float _Alpha, _Heat, _Clock;
            float4 _MainLightPosition;   // URP's
            half4 _MainLightColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = normalize(mul((float3x3)unity_ObjectToWorld, v.normal) + 1e-6);
                o.color = v.color;
                return o;
            }

            float Sq(float x) { return x * x; }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Noise that comes round again after _wide_ cells across: no seam where the shell closes.
            float Noise(float2 p, float wide)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = i.x - wide * floor(i.x / wide), b = i.x + 1.0 - wide * floor((i.x + 1.0) / wide);
                return lerp(lerp(Hash(float2(a, i.y)), Hash(float2(b, i.y)), f.x), lerp(Hash(float2(a, i.y + 1.0)), Hash(float2(b, i.y + 1.0)), f.x), f.y);
            }

            float4 Petal(v2f i, float face)
            {
                float x = i.uv.x, v = i.uv.y;
                // Narrow at the foot, widest two thirds up, a small notch in the tip.
                float wide = v < 0.62 ? sqrt(saturate(1.0 - Sq((v - 0.62) / 0.62))) : sqrt(saturate(1.0 - Sq((v - 0.62) / 0.36)));
                wide *= 0.96;
                float d = wide - abs(x);
                d = min(d, 0.985 - 0.10 * exp(-Sq(x / 0.16)) - v);
                float aa = max(fwidth(d), 1e-4);
                float a = saturate(d / aa + 0.5) * i.color.a;
                clip(a - 0.02);

                float3 n = normalize(i.normal) * (face >= 0.0 ? 1.0 : -1.0);
                float3 l = normalize(_MainLightPosition.xyz + 1e-5), e = normalize(_WorldSpaceCameraPos - i.world);
                // Dark at the foot, rose over most of it, pale along its lip; fine veins fanning out of the foot.
                float vein = 0.5 + 0.5 * sin(x / max(wide, 0.05) * 21.0);
                float3 body = lerp(_Deep.rgb, _Edge.rgb, smoothstep(0.02, 0.55, v)) * (0.93 + 0.07 * vein);
                body = lerp(body, _Lip.rgb, 0.55 * exp(-max(d, 0.0) / 0.07) * smoothstep(0.35, 0.8, v)) * i.color.r;
                float leaf = step(i.color.r * 1.5, i.color.g);
                body = lerp(body, _Leaf.rgb * lerp(0.35, 1.0, smoothstep(0.02, 0.55, v)) * (0.9 + 0.1 * vein) * i.color.r, leaf);
                float ndl = dot(n, l);
                float3 lit = _MainLightColor.rgb * (saturate(ndl * 0.65 + 0.35) + 0.45 * saturate(-ndl)) + max(ShadeSH9(float4(n, 1.0)), 0.08);
                float sheen = pow(saturate(dot(n, normalize(l + e))), 18.0) * 0.18 + pow(1.0 - saturate(abs(dot(n, e))), 3.0) * 0.16;
                float3 col = body * lit + _Lip.rgb * sheen * dot(_MainLightColor.rgb, 0.33) + _Edge.rgb * _Heat;
                return float4(col * a, a);
            }

            float4 Aura(v2f i)
            {
                float u = i.uv.x, v = i.uv.y;
                float turn = u * 7.0 + v * 2.2 - _Clock * 1.7;
                float n = Noise(float2(turn, v * 2.6 - _Clock * 1.3), 7.0) * 0.62 + Noise(float2(turn * 2.0 + 3.0, v * 6.0 - _Clock * 2.3), 14.0) * 0.38;
                float dens = smoothstep(0.34, 0.80, n);
                float3 e = normalize(_WorldSpaceCameraPos - i.world);
                float soft = smoothstep(0.05, 0.75, abs(dot(normalize(i.normal), e)));
                float tall = smoothstep(0.0, 0.16, v) * (1.0 - smoothstep(0.35, 1.0, v));
                float a = dens * soft * tall;
                float3 col = lerp(_Deep.rgb * 1.2, _Edge.rgb, 0.3 + 0.7 * dens) + _Lip.rgb * Sq(dens) * 0.25;
                return float4(col * a * (0.50 + _Heat), a * 0.34);
            }

            float4 Glow(v2f i)
            {
                float y = abs(i.uv.y);
                float core = exp(-y * y * 7.0) * (1.0 - smoothstep(0.8, 1.0, y));
                float beat = frac(i.uv.x * 0.42 - _Clock * 2.6);
                beat = pow(beat, 5.0) * (1.0 - smoothstep(0.96, 1.0, beat));
                float a = core * (0.34 + 1.25 * beat) * i.color.a;
                return float4((_Edge.rgb * 0.9 + _Lip.rgb * beat * 0.7) * a, a * 0.12);
            }

            float4 frag(v2f i, float face : VFACE) : SV_Target
            {
            #if defined(ROSE_AURA)
                return Aura(i) * saturate(_Alpha);
            #elif defined(ROSE_GLOW)
                return Glow(i) * saturate(_Alpha);
            #else
                return Petal(i, face) * saturate(_Alpha);
            #endif
            }
            ENDCG
        }
    }
}
