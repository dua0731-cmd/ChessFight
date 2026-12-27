// R1123 12-25 · the workshop's own sunlight as a picture: what of the sun gets in through the glass roof and the east
// windows, seen along the sun's way (RoyalJewelWorkshopLighting draws it once with Light/JewelSunMask.shader and hangs it on
// the scene's sun as its cookie, which every lit shader reads; the workshop's own water, gems and sand read it here).
#ifndef JEWEL_SUN_INCLUDED
#define JEWEL_SUN_INCLUDED

TEXTURE2D(_JWSunTex);
float4x4 _JWSunMatrix;      // world -> the picture's uv
float _JWSunOn;             // 0: not there (outside the workshop), the sun as it is

half3 JW_SunIn(float3 positionWS, float lod)
{
    if (_JWSunOn < 0.5) return 1;
    float2 uv = mul(_JWSunMatrix, float4(positionWS, 1)).xy;
    return SAMPLE_TEXTURE2D_LOD(_JWSunTex, sampler_LinearClamp, uv, lod).rgb;
}
#endif
