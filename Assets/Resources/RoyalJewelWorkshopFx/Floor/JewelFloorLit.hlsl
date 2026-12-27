// R1123 12-27 · what the floor's lit passes share (JewelFloor.shader): the vertex, the face read at a pixel, what it gives back.
#ifndef JEWEL_FLOOR_LIT_INCLUDED
#define JEWEL_FLOOR_LIT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "JewelFloor.hlsl"
float _JFMirrorOn;

struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 fogDeep : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

Varyings vert(Attributes v)
{
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.fogDeep = float2(ComputeFogFactor(o.positionCS.z), o.positionCS.w);
    return o;
}

JFFace Read(Varyings i, out float height)
{
    float3 n = normalize(i.normalWS), p, nf;
    bool own = _Own > 0.5;
    if (own)
    {
        // a moving piece: the face it shows, laid flat, in metres
        float3 size = float3(length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)), length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21)),
                             length(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22)));
        float3 q = TransformWorldToObject(i.positionWS) * size, a = abs(TransformWorldToObjectNormal(n));
        p = a.x > a.y && a.x > a.z ? q.yxz : a.y > a.z ? q : q.xzy;
        nf = float3(0, 1, 0);
    }
    else { p = mul(_JFFrame, float4(i.positionWS, 1)).xyz; nf = mul((float3x3)_JFFrame, n); }
    float2 dx = ddx(p.xz), dy = ddy(p.xz);
    JFFace f = JFRead(p, nf, dx, dy, own);
    f.n = own ? n : normalize(mul(f.n, (float3x3)_JFFrame));
    height = i.positionWS.y;
    return f;
}

BRDFData Stone(JFFace f, half rough)
{
    BRDFData b;
    half alpha = 1;
    InitializeBRDFData(f.albedo, f.metallic, half3(0, 0, 0), 1 - rough, alpha, b);
    return b;
}

// how much of what it mirrors a floor gives back, from where it is seen
half3 Gives(JFFace f, half3 v)
{
    return EnvironmentBRDFSpecular(Stone(f, f.rough), Pow4(1 - saturate(dot(f.n, v)))) * (1 - f.dull);
}

// the hall's round pictures. Held to a few times white: gold standing in the sun would lie on the floor as a yellow flare, as if it told something.
half3 Round(JFFace f, float3 p, half3 r, float2 uv)
{
    half3 c = GlossyEnvironmentReflection(r, p, f.rough, 1.0h, uv);
    return c * min(1, 3.0 / max(max(c.r, max(c.g, c.b)), 1e-3));
}
#endif
