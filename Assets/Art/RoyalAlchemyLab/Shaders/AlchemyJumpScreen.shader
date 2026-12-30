// Royal alchemy lab (R1122): what a super jump looks like to whoever is thrown (2026-12-30, the user: "슈퍼 점프 할 때 각 플레이어 화면에 보이는
// 드로우콜 넣어줘"): on the player's own screen only, in one draw (AlchemyJumpScreen.cs turns it on and off). uv0.z = 0 a sheet over the
// screen: steam shooting up past its edges with the throw, a breath of the metal's light at the edges on the way, a puff from below with
// the landing; 1 flecks that hang in the air round the camera and go by as lines, the longer the faster (uv0.xy = the corner, uv1 = its
// place in a box that goes with the camera, a chance). The middle of the screen stays clear: the landing has to be seen.
// _Flight = the pawn's speed (m/s, the world's), how much of it all shows; _Ages = s since the throw, s since the landing, the flash's share (0.3 with less
// flashing), the lines' strength.
Shader "ChessFight/AlchemyJumpScreen"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        [HideInInspector] _Flight ("Flight", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Ages ("Ages", Vector) = (99, 99, 1, 0)
        [HideInInspector] _Metal ("Metal", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+900" "IgnoreProjector" = "True" }
        Pass
        {
            Name "JumpScreen"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST, _Flight, _Ages;
            half4 _Metal;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings { float4 at : SV_POSITION; float4 own : TEXCOORD0; half4 colour : TEXCOORD1; };
            static const float Box = 11.0;
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.own = float4(v.a.xyz, v.b.w);
                if (v.a.z < .5)
                {
                    o.at = float4(v.a.x, v.a.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1);
                    return o;
                }
                float fast = length(_Flight.xyz);
                if (_Ages.w <= .004 || fast < .5) { o.at = float4(2, 2, 2, 1); return o; }
                float3 eye = _WorldSpaceCameraPos, way = _Flight.xyz / fast;
                float3 p = (frac(v.b.xyz - eye / Box) - .5) * Box;                                        // from the eye; it stands still in the air
                float away = length(p), long_ = clamp(fast * .055, .14, .85) * (.6 + .8 * v.b.w);
                float least = away * 1.3 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), size = .0045 + .006 * frac(v.b.w * 7.3), wide = max(size, least);
                float3 side = cross(way, p / max(away, 1e-3));
                side /= max(length(side), 1e-3);
                float4 middle = TransformWorldToHClip(eye + p);
                float2 on = middle.xy / max(middle.w, 1e-3);
                float shown = smoothstep(.42, .95, length(on * float2(.92, 1.0))) * smoothstep(.9, 1.7, away) * (1 - smoothstep(3.6, Box * .5, away)) * step(.05, middle.w);
                shown *= _Ages.w * size / wide * (.65 + .55 * frac(v.b.w * 3.1));
                if (shown <= .004) { o.at = float4(2, 2, 2, 1); return o; }
                o.at = TransformWorldToHClip(eye + p + way * (v.a.x * long_ * .5) + side * (v.a.y * wide));
                o.colour = half4(lerp(half3(1, 1, 1), _Metal.rgb, .25 + .6 * step(.6, frac(v.b.w * 5.7))), shown);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                if (i.own.z > .5)
                {
                    half across = 1 - i.own.y * i.own.y, along = 1 - i.own.x * i.own.x;
                    half a = across * along * i.colour.a;
                    return half4(i.colour.rgb * a, a * .35);
                }
                float2 p = i.own.xy;
                float wide = _ScreenParams.x / _ScreenParams.y;
                float2 q = abs(p);
                half edge = pow(pow(q.x, 3.0) + pow(q.y, 3.0), 1.0 / 3.0);                                        // 0 the middle .. 1 the edges
                half rim = smoothstep(.55, 1.05, edge);
                float t = _Ages.x, land = _Ages.y;
                half3 c = 0;
                half cover = 0;
                // up past the edges with the throw
                if (t < .75)
                {
                    float2 u = float2(p.x * wide * .42, p.y * .30);
                    half d = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, u - float2(0, t * 2.6), 0).r * .55 + SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, u * float2(2.3, 1.6) + float2(.37, .11 - t * 4.1), 0).b * .45;
                    half front = smoothstep(0.0, .9, (-1.3 + 5.5 * t) - p.y + d * .8);                            // it comes up from below
                    half gone = 1 - smoothstep(.14, .62, t);
                    half a = smoothstep(.26, .92, d + rim * .24) * smoothstep(.62, 1.10, edge) * front * gone * .50;
                    c += lerp(half3(.92, .95, 1.0), _Metal.rgb, .28) * a;
                    cover += a;
                    c += _Metal.rgb * (rim * exp(-t * 9.0) * .55 * _Ages.z);
                }
                // on the way: a little of the metal's light at the edges, as fast as it goes
                c += _Metal.rgb * (rim * rim * .07 * _Ages.w * lerp(.6, 1, _Ages.z));
                // a puff from below as it lands
                if (land < .6)
                {
                    float2 u = float2(p.x * wide * .26 + sign(p.x) * -land * .3, p.y * .30 - land * .4);
                    half d = SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, u + .23, 0).g * .6 + SAMPLE_TEXTURE2D_LOD(_Smoke, sampler_Smoke, u * 2.1 + .61, 0).b * .4;
                    half low = smoothstep(-.35, -1.05, p.y - land * .5) * smoothstep(.15, .85, q.x + .25 * d);
                    half a = low * smoothstep(.22, .92, d) * (1 - smoothstep(.10, .58, land)) * smoothstep(0.0, .05, land) * .42;
                    c += half3(.80, .78, .74) * a;
                    cover += a * (1 - cover);
                }
                half much = _Flight.w;
                return half4(c * much, saturate(cover) * much);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
