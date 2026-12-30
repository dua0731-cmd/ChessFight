// Royal alchemy lab (R1122): a steam circle's warning and its throw (2026-12-30, the user: "슈퍼 점프 나오는 연출이랑 예고를 좀 더 다듬어줘").
// Everything of all eleven circles in one draw. Before a throw the melt comes up under the grate: light fills the pit from its middle to
// its wall, stands between the bars and spills over the rim, steam creeps out of the grate; in the last fifth of a second all of it is
// drawn in again. With the throw a flash, a ring of light and a roll of steam run out over the floor and the column stands up out of the pit.
// _AlchemyJumps[k] (RoyalAlchemyLabDressing.Jumps.cs) = s since the circle's last throw, how far its warning is (0 .. 1), how strong the last
// throw was, how far the breath is drawn in (0 .. 1). _AlchemyJets[k] = the column's or the wisp's height (m), width, strength, how far
// gone from below. position = the circle's middle on the floor; uv0 = round, along, the piece (0 the pit, 1 the floor round the rim, 2 the light
// between the bars, 3 the roll of steam, 4 the column, 5 its core), the circle; uv1 = the circle's radius, a chance. colour = its metal's (linear).
Shader "ChessFight/AlchemyJump"
{
    Properties
    {
        _Smoke ("Clouds (r, g), finer ones (b), round heads (a)", 2D) = "grey" {}
        _Thick ("How much the steam covers", Range(0, 1)) = .86
        _Glow ("The melt's light", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+13" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Jump"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AlchemyZone.hlsl"
            float4 _AlchemyJets[48];
            float4 _AlchemyJumps[11];
            TEXTURE2D(_Smoke); SAMPLER(sampler_Smoke);
            CBUFFER_START(UnityPerMaterial)
            float4 _Smoke_ST;
            float _Thick, _Glow;
            CBUFFER_END
            struct Attributes { float4 at : POSITION; half4 colour : COLOR; float4 a : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Varyings
            {
                float4 at : SV_POSITION;
                float4 own : TEXCOORD0;                // round, along, the piece, metres along
                float4 now : TEXCOORD1;                // how bright the melt is, how strong this piece is, how far gone from below, s since the throw
                float3 side : TEXCOORD2;
                float4 eye : TEXCOORD3;                // to the eye; fog
                half4 colour : TEXCOORD4;
                float4 more : TEXCOORD5;               // eye depth, a chance, how far the light has come, how strong the throw was
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                int k = (int)(v.a.w + .5);
                float4 j = _AlchemyJumps[k], s = _AlchemyJets[k];
                float2 warn = j.yw;
                float piece = v.a.z, along = v.a.y, turn = 6.2832 * v.a.x, R = v.b.x, hole = (R + .09) * .775;
                float2 way = float2(cos(turn), sin(turn)), flat2 = float2(v.a.x, along);
                float beat = _AlchemyClock * 6.2832 / 240.0;
                float melt = warn.x * (.12 + .95 * warn.x * warn.x) * (1 + .10 * sin(beat * 720.0 + v.b.y * 40)) + warn.y * .9 + j.z * 2.4 * exp(-j.x * 4.5);
                float much = 1, m = 0, r = 0, y = 0;
                float3 n = float3(way.x, 0, way.y);
                if (piece < .5) { r = hole * along; y = -.36; much = melt; }
                else if (piece < 1.5) { r = lerp(R * .80, R * 1.95, along); y = .055; much = max(melt, step(j.x, .5) * j.z); m = r; }
                else if (piece < 2.5)
                {
                    float tall = .25 + .75 * warn.x + .5 * warn.y + 1.2 * j.z * exp(-j.x * 4.5);
                    r = hole * (.90 + .06 * along); m = along * tall; y = m - .10; much = melt;
                }
                else if (piece < 3.5)
                {
                    float tube = 6.2832 * along, thick, out_, flat_ = .30, still = 0;
                    if (j.x < 1.0)                                                                       // rolls out over the floor
                    {
                        float gone = 1 - exp(-j.x * 5.0);
                        out_ = R * (.78 + .74 * gone); thick = .24 + .78 * gone; still = out_ - R * .8;
                        much = .80 * j.z * smoothstep(0.0, .04, j.x) * (1 - smoothstep(.12, .85, j.x));
                    }
                    else                                                                                 // creeps out of the grate, and is drawn in
                    {
                        // (a low layer over all of the grate, not a ring)
                        out_ = hole * .53 * (1 - .4 * warn.y); thick = hole * lerp(.38, .53, warn.x) * (1 - .4 * warn.y);
                        flat_ = lerp(.10, .30, warn.x) * (1 - .5 * warn.y);
                        much = .85 * smoothstep(.05, .75, warn.x) * (1 - .45 * warn.y);
                    }
                    thick *= 1 + .12 * sin(turn * 5 + beat * 120.0 + v.b.y * 30) + .08 * sin(turn * 9 - beat * 180.0);
                    r = out_ + cos(tube) * thick; y = max((sin(tube) + .5) * thick * flat_, -.05); m = tube;
                    flat2 = way * (r - still);                                                           // (its clouds lie in the floor's plane and go out with it)
                    m = sin(tube);                                                                       // (1 its crest .. 0 where it lies on the floor)
                    n = normalize(float3(way.x * cos(tube) * flat_, sin(tube), way.y * cos(tube) * flat_));
                }
                else
                {
                    float core = step(4.5, piece);
                    m = along * s.x;
                    // out of the whole pit, drawn together over it, then wider and wider
                    r = R * (.52 + .25 * exp(-m * 2.6) + .40 * pow(along, 1.4)) * s.y * lerp(1, .58, core);
                    r *= 1 + (.05 + .10 * along) * (sin(turn * 2 + m * 1.7 - beat * 1200.0 + v.b.y * 40) + .7 * sin(turn * 3 - m * 2.6 - beat * 1860.0));
                    y = m - .30 * (1 - along);
                    much = s.z;
                }
                if (much <= .004) { o.at = float4(2, 2, 2, 1); return o; }
                float3 world = TransformObjectToWorld(v.at.xyz + float3(way.x * r, y, way.y * r));
                o.at = TransformWorldToHClip(world);
                o.own = float4(flat2, piece, m);
                o.now = float4(melt, much, s.w, j.x);
                o.side = TransformObjectToWorldDir(n);
                o.eye = float4(_WorldSpaceCameraPos - world, ComputeFogFactor(o.at.z));
                o.colour = v.colour;
                o.colour.a = v.b.x;
                o.more = float4(-mul(UNITY_MATRIX_V, float4(world, 1)).z, v.b.y, lerp(.20, 1.25, warn.x) + step(j.x, .6), j.z);
                return o;
            }

            half4 Steam(Varyings i, float piece)
            {
                half3 v = normalize(i.eye.xyz), n = normalize(i.side);
                half facing = abs(dot(n, v));
                bool roll = piece < 3.5;
                float core = step(4.5, piece), m = i.own.w, along = i.own.y;
                // three clouds of different sizes going up at different speeds (whole turns of the 240 s clock), the big one bends the others
                float2 a, b, c;
                if (roll)
                {
                    float2 p = i.own.xy * .30 + float2(i.more.y, 0);
                    a = p + float2(_AlchemyClock * .10, _AlchemyClock * .15); b = p * 2.1 + float2(.37 - _AlchemyClock * .15, _AlchemyClock * .25); c = p * 4.3 + float2(.71, _AlchemyClock * .5);
                }
                else
                {
                    float2 p = float2(i.own.x, m);
                    a = float2(p.x * 3.0 + i.more.y, p.y * .26 - _AlchemyClock * 2.5);
                    b = float2(p.x * 5.0 + i.more.y * 3 + .37, p.y * .52 - _AlchemyClock * 4.5);
                    c = float2(p.x * 9.0 + .71, p.y * 1.05 - _AlchemyClock * 8.0);
                }
                half big = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, a).r;
                float2 bend = (big - .5) * float2(.22, .30);
                half mid = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, b + bend).g, fine = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, c + bend * 1.7).b;
                half d = big * .46 + mid * .32 + fine * .22;
                // lit from over it: what is thicker a little higher up lies in that one's shade
                half over = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, a + float2(.03, .07)).r * .46 + SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, b + bend + float2(.05, .12)).g * .32 + fine * .22;
                half lit = saturate(.52 + (d - over) * 2.6);
                half cover = roll ? smoothstep(.0, .95, facing + (d - .5) * .8) * smoothstep(.05, .90, m + (d - .5) * .9) : smoothstep(.02, .72, facing + (d - .5) * 1.0) * lerp(.40, 1.0, smoothstep(.30, .70, d));
                if (!roll)
                {
                    cover *= 1 - smoothstep(.52, 1.0, along + (d - .5) * .55);                                  // a ragged, round head
                    cover *= smoothstep(i.now.z * 1.35 - .60, i.now.z * 1.35 + .02, along + (d - .5) * .35);    // it thins from below, no edge
                    cover *= lerp(.72, 1.0, core);
                }
                cover *= saturate(i.now.y);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)), _ZBufferParams);
                cover *= saturate((scene - i.more.x) / (roll ? .22 : .12)) * smoothstep(.8, 3.0, i.more.x) * _Thick;
                half sunny = saturate(dot(n, _MainLightPosition.xyz) * .5 + .5);
                // (what lies on the floor is torn open as it spreads)
                if (roll) { float torn = i.now.w < 1.0 ? lerp(.10, .42, smoothstep(.05, .8, i.now.w)) : .22; cover *= smoothstep(torn, torn + .50, d); }
                half3 metal = i.colour.rgb;
                half3 bright = lerp(half3(1, 1, 1), metal, .16), dark = lerp(half3(.30, .33, .38), metal * .55, .45) * (roll ? 1.5 : 1.0);
                half3 colour = lerp(dark, bright, lit * (.45 + .55 * sunny)) * (.80 + .20 * _MainLightColor.rgb);
                // the melt lights it from the pit
                float up = roll ? 0.0 : m;
                colour += metal * (_Glow * _AlchemyQuarters * (exp(-up * .9) * (.55 + .5 * core) * (.35 + .65 * d) + .05) * (roll ? .35 + .5 * i.now.x : 1.0));
                return half4(MixFog(colour, i.eye.w) * cover, cover);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float piece = i.own.z;
                if (piece > 2.5) return Steam(i, piece);
                half3 metal = i.colour.rgb;
                half much = i.now.y * _Glow;
                float t = i.now.w;
                if (piece < .5)
                {
                    // the pit: melt turning under the bars, white where it is hottest
                    float2 p = float2(cos(6.2832 * i.own.x), sin(6.2832 * i.own.x)) * i.own.y;
                    half d = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, p * .55 + float2(_AlchemyClock * .25, i.more.y)).r * .6 + SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, p * 1.1 - float2(i.more.y, _AlchemyClock * .5)).b * .4;
                    half there = 1 - smoothstep(i.more.z - .35, i.more.z + .05, i.own.y + (d - .5) * .35);
                    half heat = there * (.35 + 1.3 * smoothstep(.35, .75, d));
                    half3 c = (metal * heat * 1.5 + lerp(metal, 1, .6) * pow(saturate(heat - .55), 2) * 1.6) * much;
                    return half4(c, saturate(there * much * .7));
                }
                if (piece < 1.5)
                {
                    // the floor round the rim: the pit's light on it, and the ring that runs out with the throw
                    half fade = exp(-i.own.y * 4.2) * (1 - smoothstep(.75, 1.0, i.own.y));
                    half3 c = metal * (fade * .26 * i.now.x);
                    if (t < .36)
                    {
                        float q = t / .36, at = lerp(.06, .96, 1 - pow(1 - q, 3)), wide = lerp(.045, .11, q);
                        half line_ = exp(-pow((i.own.y - at) / wide, 2.0));
                        c += lerp(metal, 1, .35) * (line_ * (1 - q) * (1 - q) * (1 - q) * 1.5 * i.more.w);
                    }
                    return half4(c * _Glow, 0);
                }
                // the light that stands between the bars
                half streak = SAMPLE_TEXTURE2D(_Smoke, sampler_Smoke, float2(i.own.x * 6.0 + i.more.y, i.own.w * .10 - _AlchemyClock * .15)).b;
                half up = 1 - i.own.y;
                half3 n = normalize(i.side), v = normalize(i.eye.xyz);
                half c = up * up * smoothstep(.25, .75, streak) * (.25 + .75 * abs(dot(n, v))) * .42 * much * smoothstep(.8, 2.6, i.more.x);
                return half4(metal * c, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
