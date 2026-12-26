// R1123 12-22 · the royal jewel workshop's lights, as numbers: what JewelBeam.shader draws and JW_Water.shader mirrors.
// A light is a segment with a gaussian of glowing haze round it; what an eye sees along a ray through it is that haze's
// integral, which has a closed form: r sqrt(pi) exp(-d^2 / r^2) / sin(angle), d the ray's nearest approach.
#ifndef JEWEL_LIGHT_INCLUDED
#define JEWEL_LIGHT_INCLUDED

#define JW_LINES 16
float4 _JWLineA[JW_LINES];   // where a light starts (world), its core's radius
float4 _JWLineB[JW_LINES];   // where it ends, its strength
float _JWLineCount;

// The nearest a ray (ro, rd) comes to the segment a..b: t along the ray, s along the segment (m), d apart, the sine of the
// angle between them, and which side of it the ray goes by (signed, m).
void JW_Nearest(float3 ro, float3 rd, float3 a, float3 b, out float t, out float s, out float d, out float sinT, out float side)
{
    float3 u = b - a;
    float len = max(length(u), 1e-4);
    u /= len;
    float3 w = ro - a;
    float c = dot(rd, u), e = dot(u, w), f = dot(rd, w);
    float den = max(1 - c * c, 1e-5);
    s = clamp((e - c * f) / den, 0, len);
    float3 q = a + u * s;
    t = max(dot(q - ro, rd), 0);
    float3 off = ro + rd * t - q;
    d = length(off);
    sinT = sqrt(den);
    float3 across = cross(rd, u);
    side = dot(off, across) / max(length(across), 1e-4);
}

// The workshop's lights as a mirrored ray meets them: white in the middle, gold at the rim. `most`: how far the ray goes
// before something opaque.
half3 JW_LightsAlong(float3 ro, float3 rd, float most, float blur)
{
    half3 sum = 0;
    int n = (int)_JWLineCount;
    [loop] for (int i = 0; i < n && i < JW_LINES; i++)
    {
        float t, s, d, sinT, side;
        JW_Nearest(ro, rd, _JWLineA[i].xyz, _JWLineB[i].xyz, t, s, d, sinT, side);
        if (t <= 0.05 || t > most) continue;
        float r = _JWLineA[i].w + blur * t, h = r * 4;
        float bright = _JWLineB[i].w * _JWLineA[i].w / r;
        sum += bright * (half3(1, 0.95, 0.86) * 3.2 * exp(-d * d / (r * r)) + half3(1, 0.84, 0.58) * 0.4 * exp(-d * d / (h * h)));
    }
    return sum;
}

float JW_Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

float JW_Noise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float n = dot(i, float3(1, 57, 113));
    return lerp(lerp(lerp(JW_Hash(n), JW_Hash(n + 1), f.x), lerp(JW_Hash(n + 57), JW_Hash(n + 58), f.x), f.y),
                lerp(lerp(JW_Hash(n + 113), JW_Hash(n + 114), f.x), lerp(JW_Hash(n + 170), JW_Hash(n + 171), f.x), f.y), f.z);
}
#endif
