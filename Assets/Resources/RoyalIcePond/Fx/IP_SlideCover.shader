// R1120 12-22 - the snow of the ice house's drift and roof (RoyalIcePondSlide.cs), lifted off them by IP_Slide.compute's field:
// it lies, tears along the crest, lets go in sheets that break into blocks as they ride down, and leaves the way scraped.
// Vertices with y > 0 are the snow that has gone over the roof's edge: a torn, falling curtain of the same blocks (y - 1 =
// how far down its fall, 0 - 1). Lit as the pavilion's snow (IP_SnowCover.shader).
Shader "ChessFight/Royal Ice Pond Avalanche"
{
    Properties
    {
        _BaseMap ("Snow", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Hollow ("Light through it", Color) = (0.10, 0.17, 0.30, 1)
        [HideInInspector][NoScaleOffset] _FieldNow ("Field", 2D) = "black" {}
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "IP_SlideCommon.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    Texture2D<float4> _FieldNow, _Grain;
    SamplerState snow_trilinear_repeat_sampler;
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BumpMap_ST;
        half4 _BaseColor, _Hollow;
    CBUFFER_END
    #define FALL_S 1.19              // s from the roof's edge to the water
    float4 Field(float s, float r) { return _FieldNow.SampleLevel(snow_linear_clamp_sampler, SlideUV(s, r), 0); }

    // v: x = s, z = r, y = 0 the snow, -1 the skirt under its edges, 1 - 2 the falling curtain
    // cut: < 0 nothing there
    float3 Lift(float3 v, out float cut, out float2 mat)
    {
        cut = 1; mat = float2(v.x, v.z);
        if (v.y < 0.5)
        {
            float4 f = Field(v.x, v.z);
            float2 o2 = SlideOut(v.x);
            float y = SlideBase(v.z) + f.x;
            return float3(o2.x * v.z, v.y < -0.5 ? SlideBase(v.z) - 0.25 : y, o2.y * v.z).xyz;
        }
        float tau = (v.y - 1) * FALL_S;
        int k = v.x < 0.5 * (_SlideLane.y + _SlideLane.z) ? 0 : 1;
        float u = (k == 0 ? _SlideU.x : _SlideU.y) - tau;
        float s0 = k == 0 ? _SlideLane.x : _SlideLane.z, s1 = k == 0 ? _SlideLane.y : _SlideLane.w;
        float toe = SlideToe(u) + SlideLobes(v.x, k, u), tail = SlideTail(u);
        float q = (SLIDE_IN - toe) / max(tail - toe, 0.2);
        float lane = min(v.x - s0, s1 - v.x) + (SnowNoise(float2(u * 6, k * 9)) - 0.5) * 0.5;
        cut = min(min(q * 6, (0.93 - q) * 6), lane * 4);
        if (u < 0 || u > 2.6) cut = -1;
        mat = float2(v.x, SLIDE_IN + SlideD(u) + 0.10);
        float body = SlideBody(saturate(q), 1);
        // (smooth: a cell's own number would tear the sheet's triangles into shards)
        float own = SnowNoise(mat * 1.9) * 0.7 + SnowNoise(mat * 4.7 + 3) * 0.3;
        float speed = SlideV(u) * 0.92 + (own - 0.5) * 1.6 * saturate(tau * 3);
        float r = SLIDE_IN - speed * tau * (1 - 0.04 * tau);
        float2 o2 = SlideOut(v.x + (v.x - 0.5 * (s0 + s1)) * 0.06 * tau);
        float y = SLIDE_ROOF + body * lerp(1, 0.45 + 0.6 * own, saturate(tau * 4)) - 4.905 * tau * tau;
        return float3(o2.x * r, y, o2.y * r);
    }
    // The way the drawn triangle faces, from its position's change across the pixel, turned to the eye. Along the line where
    // the skirt meets the snow that change came out as nothing for some pixels, and normalize() of it is not a number: the
    // bloom reads one such pixel as 65472 and it burst into a white ball over the screen (12-23, "눈뽕"). Those face the eye.
    float3 FaceOf(float3 dx, float3 dy, float3 V)
    {
        float3 c = cross(dy, dx);
        float l = dot(c, c);
        c = l > 1e-20 ? c / sqrt(l) : V;
        return dot(c, V) < 0 ? -c : c;
    }
    // the curtain comes apart as it falls
    void Tear(float fall, float2 mat, float cut)
    {
        if (fall < 0.5) return;
        clip(cut - 0.02);
        float t = fall - 1;
        float3 b = SlideCells(mat * 1.9), c = SlideCells(mat * 5.3 + 7);
        float hold = lerp(1.15, -0.02, smoothstep(0.0, 0.80, t + (b.z - 0.5) * 0.34));
        clip(hold - b.x * 1.25 - (c.x - 0.35) * 0.5);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            struct Varyings { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 v : TEXCOORD1; float4 mat : TEXCOORD2; float3 os : TEXCOORD3; };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o; float cut; float2 mat;
                float3 p = Lift(v.xyz, cut, mat);
                o.os = p;
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.v = v.xyz;
                o.mat = float4(mat, cut, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                Tear(i.v.y, i.mat.xy, i.mat.z);
                bool falling = i.v.y > 0.5;
                float s = i.v.x, r = i.v.z;
                float4 f = falling ? float4(0.6, 0, 8, 0) : Field(s, r);
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);
                float3 face = FaceOf(ddx(i.ws), ddy(i.ws), V);
                float3 n;
                float2 o2 = SlideOut(s), a2 = float2(-o2.y, o2.x);
                if (falling || i.v.y < -0.01) n = face;
                else
                {
                    const float e = 0.05;
                    float ds = (Field(s + e, r).x - Field(s - e, r).x) / (2 * e);
                    float dr = (Field(s, r + e).x + SlideBase(r + e) - Field(s, r - e).x - SlideBase(r - e)) / (2 * e);
                    n = float3(0, 1, 0);
                    n.xz -= a2 * ds * _SlideMore.y / r + o2 * dr;
                    n = TransformObjectToWorldNormal(normalize(n));
                }
                // the snow's grain goes with it as it slides
                float2 uv = float2(s, r);
                float D = f.z > 0.05 || falling ? 1 : 0;
                if (falling) uv = i.mat.xy;
                else if (D > 0) { int k = s < 0.5 * (_SlideLane.y + _SlideLane.z) ? 0 : 1; uv.y += SlideD(k == 0 ? _SlideU.x : _SlideU.y); }
                if (!falling) uv.y += f.x * 0.6;                                  // (its steep faces have grain too)
                // 12-25: the cut under its edge (the skirt) took one line of the snow all the way down and read as corrugated
                // sheet: there it is laid along the edge (s or r, the other stays) and up it
                if (i.v.y < -0.01) uv = float2(s + r, i.os.y);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy).rgb * _BaseColor.rgb;
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv * _BumpMap_ST.xy * 2));
                float seen = distance(_WorldSpaceCameraPos, i.ws), px = seen * 2.0 / abs(UNITY_MATRIX_P._m11) / _ScreenParams.y;
                float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8);
                float2 ua = mul(turn, uv) * 17, ub = mul(turn, ua) * 2.17 + 7;
                float ka = saturate(1.4 - px * 17 * 1.6), kb = saturate(1.4 - px * 37 * 1.6) * 0.5;
                // (12-26: read from a tile, IP_Slide.compute "Grain": worked out here it was eight noises a pixel. The finer
                // octave's step was 0.76 of a cell for the tile's 0.35: twice as steep)
                float2 crumb = _Grain.Sample(snow_trilinear_repeat_sampler, ua / 64).gb * ka
                             + _Grain.Sample(snow_trilinear_repeat_sampler, ub / 64).gb * (kb * 1.75);
                float rough = falling ? 1.5 : 0.20 + 1.5 * saturate(f.z * 0.4) + 0.25 * f.w;
                float3 along = TransformObjectToWorldDir(float3(a2.x, 0, a2.y)), out_ = TransformObjectToWorldDir(float3(o2.x, 0, o2.y));
                n = normalize(n - (along * (crumb.x * rough - nt.x * 0.4) + out_ * (crumb.y * rough - nt.y * 0.4)));

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = V;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.mat.w;
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;
                SurfaceData sd = (SurfaceData)0;
                // cracks go blue and dark, the scraped way is pressed, greyer and a little glossy
                half3 deep = half3(0.40, 0.55, 0.78);
                sd.albedo = base * lerp(1, deep, saturate(f.y) * 0.75) * lerp(1, half3(0.84, 0.90, 0.97), f.w * 0.8);
                sd.smoothness = lerp(0.18, 0.26, f.w);
                sd.occlusion = 1 - 0.55 * saturate(f.y);
                sd.alpha = 1;
                sd.normalTS = half3(0, 0, 1);
                Light sun = GetMainLight(d.shadowCoord);
                half away = saturate(0.55 - 0.55 * dot(n, sun.direction));
                sd.emission = _Hollow.rgb * away * sun.color * lerp(0.35, 0.8, sun.shadowAttenuation) * (1 - 0.7 * saturate(f.y));
                float2 cell = floor(uv * 90);
                float h = SnowHash(cell);
                float3 facet = normalize(float3(SnowHash(cell + 3.1) - 0.5, 0.7, SnowHash(cell + 7.7) - 0.5));
                half spark = step(0.93, h) * pow(saturate(dot(facet, normalize(sun.direction + V))), 90) * sun.shadowAttenuation;
                sd.emission += sun.color * spark * 1.4 * saturate(8 / max(seen, 1));
                half4 c = UniversalFragmentPBR(d, sd);
                c.rgb = MixFog(c.rgb, i.mat.w);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct V2 { float4 cs : SV_POSITION; float4 m : TEXCOORD0; };
            V2 vert (float4 v : POSITION)
            {
                V2 o; float cut; float2 mat;
                float3 ws = TransformObjectToWorld(Lift(v.xyz, cut, mat));
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, float3(0, 1, 0), _LightDirection)));
                o.m = float4(mat, cut, v.y);
                return o;
            }
            half4 frag (V2 i) : SV_Target { Tear(i.m.w, i.m.xy, i.m.z); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V2 { float4 cs : SV_POSITION; float4 m : TEXCOORD0; };
            V2 vert (float4 v : POSITION)
            {
                V2 o; float cut; float2 mat;
                o.cs = TransformObjectToHClip(Lift(v.xyz, cut, mat));
                o.m = float4(mat, cut, v.y);
                return o;
            }
            half frag (V2 i) : SV_Target { Tear(i.m.w, i.m.xy, i.m.z); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V2 { float4 cs : SV_POSITION; float4 m : TEXCOORD0; float3 ws : TEXCOORD1; };
            V2 vert (float4 v : POSITION)
            {
                V2 o; float cut; float2 mat;
                o.ws = TransformObjectToWorld(Lift(v.xyz, cut, mat));
                o.cs = TransformWorldToHClip(o.ws);
                o.m = float4(mat, cut, v.y);
                return o;
            }
            half4 frag (V2 i) : SV_Target
            {
                Tear(i.m.w, i.m.xy, i.m.z);
                return half4(FaceOf(ddx(i.ws), ddy(i.ws), GetWorldSpaceNormalizeViewDir(i.ws)), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
