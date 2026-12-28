// R1123 12-27 · riding a light, as its rider sees it (RoyalJewelWorkshopRideView.cs). The user: "빛을 탈 때 플레이어 화면에도 빛을 타는
// 것 같은 화면이 나오게 해줘". The light itself lets go within 4 m of the camera (LightLine), so the ride looked like flying beside
// nothing. Drawn over the whole picture (before the grade and its bloom), added only:
//  - the light's own wall round the eye: three tubes about the way the light goes, threads of white and gold on them that the
//    ride leaves behind, so they run out of where one is going and past the edges of the picture, white with
//    a gold rim as the light is;
//  - the light in the air at the picture's edges, drifting back the same way; a short swell as one is caught up.
// The middle is left clear: the polishing arms and whoever is ahead are read there.
Shader "ChessFight/Jewel Ride"
{
    Properties
    {
        [HDR] _White ("White", Color) = (1.0, 0.95, 0.84, 1)
        [HDR] _Gold ("Gold", Color) = (1.0, 0.70, 0.30, 1)
        _Threads ("Threads", Float) = 0.9
        _Air ("Light at the edges", Float) = 0.24
        _On ("How far in the light", Range(0, 1)) = 1
        _Swell ("Just caught up", Range(0, 1)) = 0
        _Rush ("Sprinting", Range(0, 1)) = 0
        _Gone ("Way gone (m)", Float) = 0
        _Along ("The way it goes (world)", Vector) = (0, 0, 1, 0)
        _Eye ("Whose picture (world)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+450" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Name "Ride"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "JewelLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _White, _Gold;
                float4 _Along, _Eye;
                float _Threads, _Air, _On, _Swell, _Rush, _Gone;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
                float2 at : TEXCOORD1;   // -1 .. 1 over the picture
            };

            // the quad's corners (-.5 .. .5) put straight on the picture; nothing in any other camera's
            Varyings vert (float4 positionOS : POSITION)
            {
                Varyings o;
                float2 c = sign(positionOS.xy);
                bool mine = distance(_WorldSpaceCameraPos, _Eye.xyz) < 1.5;
                o.positionCS = mine ? float4(c, UNITY_NEAR_CLIP_VALUE, 1) : float4(0, 0, 0, 0);
                float4 far = mul(UNITY_MATRIX_I_VP, float4(c, 0.5, 1));
                o.ray = far.xyz / far.w - _WorldSpaceCameraPos;
                o.at = float2(c.x, c.y);
                return o;
            }

            // The threads on a tube r m round the eye, `n` round it. go: metres the ride has left behind.
            half3 Threads(float cosA, float sinA, float turn, float r, float n, float run, float go, float perPixel, float seed)
            {
                float t = r / max(sinA, 0.02), z = t * cosA;
                float a = turn * n, id = floor(a);
                float h0 = JW_Hash(id + seed), h1 = JW_Hash(id * 1.7 + seed * 3.1 + 2.3);
                float zz = (z + go * (0.8 + 0.5 * h1)) / run + h0 * 7, cell = floor(zz), f = zz - cell;
                float h2 = JW_Hash(id * 2.9 + cell * 5.3 + seed), h3 = JW_Hash(id * 4.1 + cell * 1.9 + seed * 1.3);
                float there = step(h2, 0.42 + 0.2 * _Rush);
                float mid = 0.25 + 0.5 * h3;
                float across = (a - id - mid) * 6.2831853 * r / n;                    // m, round the tube
                float own = 0.005 + 0.010 * h3, wide = max(own, perPixel * t * 1.1);
                float q = across * across / (wide * wide);
                float3 body = exp(-q * float3(0.62, 0.85, 1.35)) * (own / wide);      // red reaches out furthest, blue least: a gold rim, as the light's
                float along = smoothstep(0, 0.12, f) * smoothstep(1, 0.35, f);       // a bright head, a long tail behind
                float far = exp(-max(z, 0) / 14) * smoothstep(-2.5, -0.5, z);
                half3 tone = lerp(_White.rgb, _Gold.rgb, saturate(h3 * 1.3 - 0.1));
                return tone * body * (there * along * far * (0.5 + h0));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 rd = normalize(i.ray), u = normalize(_Along.xyz);
                float3 side = normalize(cross(float3(0, 1, 0), u)), up = cross(u, side);
                float cosA = dot(rd, u), sinA = sqrt(saturate(1 - cosA * cosA));
                float2 round = float2(dot(rd, side), dot(rd, up));
                float turn = atan2(round.y, round.x) / 6.2831853 + 0.5;
                float perPixel = 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float edge = length(i.at * float2(0.86, 0.80));
                float clear = smoothstep(0.26, 0.85, edge);
                if (clear <= 0 && _Swell <= 0) return 0;

                half3 threads = Threads(cosA, sinA, turn, 1.1, 22, 5.0, _Gone, perPixel, 1.7)
                              + Threads(cosA, sinA, turn, 2.0, 34, 7.0, _Gone, perPixel, 5.9) * 0.8
                              + Threads(cosA, sinA, turn, 3.4, 46, 9.0, _Gone, perPixel, 11.3) * 0.6;

                float2 way = round / max(sinA, 1e-3);
                float z = 1.6 / max(sinA, 0.05) * cosA;
                float veil = JW_Noise(float3(way * 3.6, (z + _Gone * 0.8) * 0.42));
                float air = smoothstep(0.42, 1.18, edge);
                air = air * air * (0.15 + 1.25 * veil * veil);

                half3 col = threads * (_Threads * clear * (1 + 0.5 * _Rush))
                          + lerp(_Gold.rgb, _White.rgb, 0.35) * (air * _Air * (1 + 0.35 * _Rush) + _Swell * _Swell * (0.10 + 0.55 * air));
                return half4(col * _On, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
