// R1120 12-26 - the shallow snow on the sled hill's chute (RoyalIcePondChuteSnow.cs): how deep it lies now, a small map the script
// keeps (sliders plough it, it comes back). The frame: the gate's sill, x across, y off the boards, z down the chute, metres.
#ifndef IP_CHUTE_SNOW_COMMON_INCLUDED
#define IP_CHUTE_SNOW_COMMON_INCLUDED
Texture2D<float> _Deep;
SamplerState chute_linear_clamp_sampler;
float4 _Chute;                   // half width, length, one cell across, one cell down
#define BOARDS 0.012             // the model's boards stand this much off the frame's plane

float SnowHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float SnowNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(SnowHash(i), SnowHash(i + float2(1, 0)), f.x), lerp(SnowHash(i + float2(0, 1)), SnowHash(i + 1), f.x), f.y);
}
float DeepAt(float2 xz) { return _Deep.SampleLevel(chute_linear_clamp_sampler, float2(xz.x / (2 * _Chute.x) + 0.5, xz.y / _Chute.y), 0); }
// four taps half a cell apart: no creases along the map's cells
float SnowDepth(float2 xz)
{
    float2 h = _Chute.zw * 0.5;
    float d = 0.25 * (DeepAt(xz + float2(h.x, h.y)) + DeepAt(xz + float2(-h.x, h.y)) + DeepAt(xz + float2(h.x, -h.y)) + DeepAt(xz - h));
    float lumps = SnowNoise(xz * 6.3) * 0.65 + SnowNoise(xz * 14.7 + 5) * 0.35 - 0.5;
    return d + lumps * 0.022 * saturate(d / 0.02);
}
// how deep it reads up close: under 0 it is worn through, its edge broken into crumbs
// (deep: SnowDepth from the vertices - every 5 cm, enough, and a third of the cost)
float SnowCrumbs(float2 xz, float deep) { return deep + (SnowNoise(xz * 41 + 3) * 0.6 + SnowNoise(xz * 97) * 0.4 - 0.62) * 0.013; }
#endif
