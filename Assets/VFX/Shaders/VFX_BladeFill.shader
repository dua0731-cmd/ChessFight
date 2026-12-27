// The power that fills a charging sword (Sword Fight's charged cut, R1114 follow-up 12-27; the user: "칼이 색이 차야하는데
// 칼 주변에 막대같이 vfx가 생겨나", then of the first fill, a flat coat of one colour: "각 기물 전용 색으로 해서 좀 더 멋있게 차오르게
// 해봐 지금 텍스쳐는 그냥 색만 입혀보이는 느낌이라"): drawn on the sword's own mesh a second time, so it is the blade that takes it,
// whatever its outline (a skin's too) - not a strip of light beside it. The models stand along their mesh's +Y: filled from
// _From (metres, where the blade leaves the guard) as far as _Fill of the way to _To (the point).
// Not a coat of paint but a blade with power in it, from the bottom up:
//   the steel   turned to dark metal of the piece's hue; the sword's own picture (_BaseMap) and relief (_BumpMap) stay;
//   the relief  its engraving, its ornament and its edges take light;
//   the flow    veins of light run up it toward the point, branching and closing (ridged noise bent by noise);
//   the front   not a straight line but licking tongues, white hot in the piece's own light, thin veins feeling ahead of it;
//   full (_Charge) the veins thicken and waves of light run up to the point, one after another; _Flash = a level just reached.
// Premultiplied, so the light past 1 blooms in the piece's colour and does not wash to white as an added light over bright
// steel does. Everything but the last four of the properties is set per renderer (SwordChargeLook.BladeFill).
Shader "ChessFight/VFX/Blade Fill"
{
    Properties
    {
        [HDR] _Color ("Colour (HDR)", Color) = (1, 0.5, 0.07, 1)
        [HDR] _CoreColor ("Colour of the hottest light (HDR)", Color) = (1, 0.72, 0.26, 1)
        [NoScaleOffset] _BaseMap ("The sword's own picture", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _BumpMap ("The sword's own relief", 2D) = "bump" {}
        _Intensity ("Intensity", Float) = 1
        _Fade ("Fade", Range(0, 1)) = 1
        _From ("Where the blade starts (m, mesh +Y)", Float) = 0.15
        _To ("The point (m, mesh +Y)", Float) = 0.88
        _Fill ("How far up the blade the power has run", Range(0, 1)) = 1
        _Front ("Light at the running edge", Range(0, 1)) = 0
        _Charge ("Fully charged", Range(0, 1)) = 0
        _Flash ("A level just reached", Range(0, 1)) = 0
        _Cover ("How much of the steel it covers", Range(0, 1)) = 0.86
        _Veins ("Light of the veins", Float) = 1.5
        _Relief ("Light of the sword's own relief", Float) = 0.8
        _Speed ("How fast the veins run up (m/s)", Float) = 0.42
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half _Intensity;
                half _Fade;
                float _From;
                float _To;
                half _Fill;
                half _Front;
                half _Charge;
                half _Flash;
                half _Cover;
                half _Veins;
                half _Relief;
                float _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.uv = input.uv;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.17, 0.13));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // Smooth value noise, 0..1.
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // 1 along the middle line of the noise, falling away from it: a vein.
            float Ridge(float n, float sharp) { return pow(saturate(1.0 - abs(n * 2.0 - 1.0)), sharp); }

            half4 frag(Varyings input) : SV_Target
            {
                float3 p = input.positionOS;
                float reachM = max(_To - _From, 0.01);
                float u = (p.y - _From) / reachM;
                float t = _Time.y, run = t * _Speed * (1.0 + 0.7 * _Charge);

                // The flow: longer than wide, bent by a slower noise, running up the blade.
                float3 q = float3(p.x * 26.0, (p.y - run) * 9.0, p.z * 26.0);
                float bend = Noise(q * 0.55 + float3(0, t * 0.35, 3.7));
                float3 w = q + (bend - 0.5) * float3(2.6, 1.6, 2.6);
                float wide = Noise(w), fine = Noise(w * 2.3 + float3(5.1, -run * 6.0, 1.3));
                float veins = Ridge(wide, 6.0 - 1.2 * _Charge) + 0.5 * Ridge(fine, 8.0) * (0.35 + wide);

                // The front: tongues licking up out of it, and thin veins feeling their way ahead.
                float lick = Noise(float3(p.x * 34.0, p.y * 7.0 - t * 2.6, p.z * 34.0 + 9.0)) - 0.5;
                float left = min(1.0, (1.0 - _Fill) * 6.0);
                float reach = _Fill + lick * 0.13 * left + (1.0 - left) * 0.08;
                half root = smoothstep(0.0, 0.06, p.y - _From + lick * 0.04);
                half lit = root * smoothstep(reach + 0.012, reach - 0.012, u);
                float below = max(reach - u, 0.0);
                half front = _Front * lit * (exp(-below * 26.0) + 0.35 * exp(-below * 7.0));
                half ahead = _Front * (1.0 - lit) * root * exp(-max(u - reach, 0.0) * 11.0) * Ridge(wide, 9.0);

                // The sword's own picture and relief.
                half3 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half grey = dot(own, half3(0.3, 0.59, 0.11));
                half colourful = max(own.r, max(own.g, own.b)) - min(own.r, min(own.g, own.b));
                half2 slope = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv)).xy;
                half cut = saturate(length(slope) * 2.0 - 0.12 + colourful * 0.15);

                half3 n = normalize(input.normalWS), v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(abs(dot(n, v)));
                half rim = pow(1.0 - facing, 2.5);
                // A soft sky light from above over the dark metal, so it keeps the blade's planes.
                half sky = 0.55 + 0.45 * n.y;

                // Waves up to the point when full.
                float beat = frac(u * 0.9 - t * 1.7);
                half wave = _Charge * pow(beat, 6.0) * smoothstep(1.0, 0.96, beat);

                half3 hue = _Color.rgb, deep = hue * (0.12 + 0.88 * hue) * 0.26;
                half3 metal = deep * (0.35 + 1.3 * grey) * (0.55 + 0.75 * sky) + hue * 0.05 * pow(facing, 6.0);

                half power = veins * _Veins * (0.8 + 0.25 * _Charge)
                    + cut * _Relief * (0.3 + 0.8 * wide)
                    + rim * (0.7 + 0.3 * _Charge)
                    + wave * 0.9
                    + front * 1.8
                    + _Flash * (0.25 + 1.3 * wide * wide)
                    + 0.12 * saturate(u) * _Charge;
                // Held under what the tonemapper turns pale: the veins keep their colour where they cross.
                power = 1.45 * (1.0 - exp(-power * 0.75));
                // Weak light is the hue, strong light the core: the middle of each vein is hotter than its sides.
                half hot = saturate(power * 1.1 - 0.75);
                half3 light = lerp(hue, _CoreColor.rgb, hot) * power;

                half alpha = lit * _Cover * _Fade;
                half3 col = metal * alpha + light * lit * _Intensity * _Fade + hue * ahead * 1.6 * _Intensity * _Fade;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
