// R1123 12-25 · what JewelRaw.shader and JewelSand.shader share: the corner they pass on and their passes without colour
// (shadow, depth, depth and normals). The shader includes Core.hlsl and its own UnityPerMaterial (with _BaseMap_ST) first.
#ifndef JEWEL_PASSES_INCLUDED
#define JEWEL_PASSES_INCLUDED

struct JewelIn
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
};

struct JewelOut
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 p : TEXCOORD1;
    float3 n : TEXCOORD2;
    float4 t : TEXCOORD3;
    half4 color : COLOR;
    float fog : TEXCOORD4;
};

JewelOut JewelVert(JewelIn i)
{
    JewelOut o;
    o.p = TransformObjectToWorld(i.positionOS.xyz);
    o.n = TransformObjectToWorldNormal(i.normalOS);
    o.t = float4(TransformObjectToWorldDir(i.tangentOS.xyz), i.tangentOS.w * GetOddNegativeScale());
    o.positionCS = TransformWorldToHClip(o.p);
    o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
    o.color = i.color;
    o.fog = ComputeFogFactor(o.positionCS.z);
    return o;
}

float3 _LightDirection;

float4 JewelShadowVert(JewelIn i) : SV_POSITION
{
    float3 p = TransformObjectToWorld(i.positionOS.xyz), n = TransformObjectToWorldNormal(i.normalOS);
    float4 cs = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
    return ApplyShadowClamping(cs);
}
half4 JewelShadowFrag(float4 p : SV_POSITION) : SV_Target { return 0; }

float4 JewelDepthVert(JewelIn i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
half JewelDepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }

struct JewelNormalOut { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
JewelNormalOut JewelNormalVert(JewelIn i)
{
    JewelNormalOut o;
    o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
    o.n = TransformObjectToWorldNormal(i.normalOS);
    return o;
}
half4 JewelNormalFrag(JewelNormalOut i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
#endif
