// R1121 12-27 - the tigers' meat ropes (RoyalMenagerieDressing.Z1Rope.cs): a laid rope of three strands along a line of points
// the clock gives each frame. The mesh is the same for all: rings (x: how far along, 0 the winch - 1 the post; y: the angle
// round; z: how far out of the middle, + a ring that winds with the strands, - a round one for far off); the vertex shader
// lays them round the line, the pixels work out the strands themselves (their round backs, the creases between them, the yarns
// they are spun of), so it is a rope up close and no flicker far off. Its lay is counted from the lump (_Points' w, metres):
// it runs along with the meat. The zoo's own rope map (RM_Rope.mat), as on the winch's drum and the meat's knot.
Shader "ChessFight/Royal Menagerie Meat Rope"
{
    Properties
    {
        _BaseMap ("Rope", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1.16, 1.13, 1.06, 1)
        _Radius ("Half its thickness (m)", Float) = 0.065
        _Lay ("One turn of the strands (m)", Float) = 0.44
        _Crease ("Left of the light in the creases", Range(0, 1)) = 0.42
        _Soak ("Where the meat has soaked it", Color) = (0.72, 0.47, 0.40, 1)
        _SoakLong ("... how far up the rope (m)", Float) = 0.55
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #define WINCH 96          // points from the winch to the lump, across it, on to the post (MeatLineRope's numbers)
    #define HAM 3
    #define RAIL 61
    #define POINTS 160
    #define WARP 0.45         // the points of a stretch lie closer at its ends
    #define TAU 6.2831853
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _Soak;
        float _Radius, _Lay, _Crease, _SoakLong;
    CBUFFER_END
    float4 _Points[POINTS];   // the rope's middle in the zoo's frame; w: metres up the rope from the lump's tie
    float4 _Cut;              // x, y: the shares of the length where the lump's two ties are

    float Unwarp(float f)
    {
        float t = f;
        for (int n = 0; n < 4; n++) t -= (t - WARP * sin(TAU * t) / TAU - f) / (1 - WARP * cos(TAU * t));
        return saturate(t);
    }
    float Along(float f)
    {
        if (f < _Cut.x) return Unwarp(f / _Cut.x) * (WINCH - 1);
        if (f < _Cut.y) return WINCH - 1 + (f - _Cut.x) / (_Cut.y - _Cut.x) * HAM;
        return WINCH - 1 + HAM + Unwarp(saturate((f - _Cut.y) / (1 - _Cut.y))) * RAIL;
    }
    // The rope's middle at a share f of its length, which way it goes there (toward the winch), and its metres. A smooth curve
    // through the points whose bends do not depend on how far apart they are.
    void Middle(float f, out float3 p, out float3 way, out float m)
    {
        float u = Along(f);
        int i = min((int)u, POINTS - 2);
        float x = u - i;
        float4 a = _Points[max(i - 1, 0)], b = _Points[i], c = _Points[i + 1], d = _Points[min(i + 2, POINTS - 1)];
        float3 bc = c.xyz - b.xyz, ab = b.xyz - a.xyz, cd = d.xyz - c.xyz;
        float len = length(bc) + 1e-6;
        float3 dir = bc / len;
        float3 tb = normalize(dir + (dot(ab, ab) > 1e-10 ? normalize(ab) : dir) + 1e-5 * dir) * len;
        float3 tc = normalize(dir + (dot(cd, cd) > 1e-10 ? normalize(cd) : dir) + 1e-5 * dir) * len;
        float x2 = x * x, x3 = x2 * x;
        p = (2 * x3 - 3 * x2 + 1) * b.xyz + (x3 - 2 * x2 + x) * tb + (3 * x2 - 2 * x3) * c.xyz + (x3 - x2) * tc;
        way = -normalize((6 * x2 - 6 * x) * (b.xyz - c.xyz) + (3 * x2 - 4 * x + 1) * tb + (3 * x2 - 2 * x) * tc);
        m = lerp(b.w, c.w, x);
    }
    float Thick(float m) { return _Radius * lerp(0.74, 1, smoothstep(0.02, 0.34, abs(m))); }    // drawn in where it is tied

    struct Laid { float3 os, side, up, n; float theta, m; };
    Laid Lay(float3 v)
    {
        Laid o;
        float3 p, way;
        Middle(v.x, p, way, o.m);
        o.side = normalize(cross(way, float3(0, 1, 0)) + float3(1e-5, 0, 0));
        o.up = cross(o.side, way);
        float turn = TAU * o.m / _Lay;
        bool winds = v.z > 0;
        float a = winds ? v.y + turn : v.y;
        o.theta = winds ? v.y : v.y - turn;
        o.n = o.side * cos(a) + o.up * sin(a);
        o.os = p + o.n * Thick(o.m) * abs(v.z);
        return o;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back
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
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 side : TEXCOORD1;
                float3 up : TEXCOORD2;
                float3 thetaMFog : TEXCOORD3;
            };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                Laid l = Lay(v.xyz);
                o.ws = TransformObjectToWorld(l.os);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.side = TransformObjectToWorldDir(l.side);
                o.up = TransformObjectToWorldDir(l.up);
                o.thetaMFog = float3(l.theta, l.m, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float theta = i.thetaMFog.x, m = i.thetaMFog.y;
                float px = distance(_WorldSpaceCameraPos, i.ws) * 2.0 / abs(UNITY_MATRIX_P._m11) / _ScreenParams.y;
                // the strand this pixel is on: d how far round from its back, psi the same seen from its own middle
                float s = theta * 3 / TAU, id = floor(s), d = (s - id - 0.5) * TAU / 3;
                const float off = 0.48, own = 0.56;
                float r = off * cos(d) + sqrt(max(own * own - off * off * sin(d) * sin(d), 1e-4));      // of the rope's half thickness
                float psi = atan2(r * sin(d), r * cos(d) - off);
                float a = theta + TAU * m / _Lay;
                float3 side = normalize(i.side), up = normalize(i.up), way = normalize(cross(up, side));
                float3 outward = side * cos(a) + up * sin(a), round_ = up * cos(a) - side * sin(a);
                float shape = saturate(1.6 - px * 22);                  // the strands run together far off
                float lean = clamp(tan(clamp(psi - d, -1.35, 1.35)), -2.6, 2.6) * shape;
                // the yarns the strands are spun of lie along the rope
                float fine = saturate(1.5 - px * 420), yarn = a * 5.4 + 0.35 * sin(m * 23 + id * 2.1);
                float ridge = cos(yarn * TAU), slope = -sin(yarn * TAU) * 0.30 * fine;
                float3 n = normalize(outward + round_ * (lean + slope) - way * lean * r * _Radius * TAU / _Lay);

                float2 uv = float2(m * 0.25 + id * 0.31, psi / PI * 0.06);
                half4 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 base = map.rgb * _BaseColor.rgb;
                base *= 1 + 0.10 * ridge * fine;
                base *= 0.95 + 0.09 * sin(m * 5.3 + id * 2.4) * sin(m * 1.7 + 1.3);      // not one colour all along
                float crease = lerp(1, lerp(_Crease, 1, smoothstep(0.60, 0.80, r)), saturate(1.35 - px * 14));
                base *= lerp(1, crease, 0.55);
                float soak = exp(-abs(m) / _SoakLong) * (0.72 + 0.28 * sin(m * 31 + id * 1.9 + a));
                base *= lerp(half3(1, 1, 1), _Soak.rgb, saturate(soak) * 0.85);

                InputData u = (InputData)0;
                u.positionWS = i.ws;
                u.positionCS = i.positionCS;
                u.normalWS = n;
                u.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                u.shadowCoord = TransformWorldToShadowCoord(i.ws);
                u.fogCoord = i.thetaMFog.z;
                u.bakedGI = SampleSH(n);
                u.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                u.shadowMask = 1;
                SurfaceData t = (SurfaceData)0;
                t.albedo = base;
                t.smoothness = map.a + 0.22 * saturate(soak - 0.25);
                t.occlusion = crease;
                t.alpha = 1;
                t.normalTS = half3(0, 0, 1);
                half4 c = UniversalFragmentPBR(u, t);
                c.rgb = MixFog(c.rgb, i.thetaMFog.z);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            float4 vert (float4 v : POSITION) : SV_POSITION
            {
                Laid l = Lay(v.xyz);
                float3 ws = TransformObjectToWorld(l.os), n = TransformObjectToWorldDir(l.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 to = normalize(_LightPosition - ws);
                #else
                float3 to = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, to)));
            }
            half4 frag (float4 p : SV_POSITION) : SV_Target { return 0; }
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
            float4 vert (float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(Lay(v.xyz).os); }
            half frag (float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V2 { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V2 vert (float4 v : POSITION)
            {
                V2 o; Laid l = Lay(v.xyz); o.cs = TransformObjectToHClip(l.os); o.n = TransformObjectToWorldDir(l.n); return o;
            }
            half4 frag (V2 i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
