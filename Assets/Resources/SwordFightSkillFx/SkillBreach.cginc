// The shape broken into the wall by the king's sword (SkillBreach.shader draws it, SkillBreachDepth.shader writes how deep it
// is): the frame at the sword, the crater's depth, and the eye's ray into it.
#ifndef CHESSFIGHT_SKILL_BREACH
#define CHESSFIGHT_SKILL_BREACH

float _Surface, _Heal;
float4 _Origin, _Normal, _Box, _Crater;

// The frame at the sword: out of the face, along the edge, up.
static float3 gN, gU;

float Hash1(float n) { return frac(sin(n) * 43758.5453); }
float Noise1(float x)
{
    float i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(Hash1(i), Hash1(i + 1.0), f);
}
float Hash2(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}
float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash2(i), b = Hash2(i + float2(1, 0)), c = Hash2(i + float2(0, 1)), d = Hash2(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// The nearest of a jittered grid of points (cell size 1): its id (0..1) and how far the second nearest is past it
// (0 on a border between two cells).
float2 Cells(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float d1 = 8, d2 = 8, id = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 o = float2(Hash2(i + g), Hash2(i + g + 17.3));
        float2 r = g + o - f;
        float d = dot(r, r);
        if (d < d1) { d2 = d1; d1 = d; id = Hash2(i + g + 3.7); }
        else if (d < d2) d2 = d;
    }
    return float2(id, sqrt(d2) - sqrt(d1));
}

// A point in the frame: x along the edge, y up from the sword, z into the stone (metres).
float3 Frame(float3 p)
{
    float3 d = p - _Origin.xyz;
    return float3(dot(d, gU), d.y, -dot(d, gN));
}

// The crater's rim radius that way (broken: wider and narrower round it), grown.
float RimRadius(float2 q)
{
    float r = length(q);
    float2 dir = r > 1e-4 ? q / r : float2(1, 0);
    float seed = _Crater.w;
    return _Crater.x * _Crater.z * (1.0 + 0.18 * dir.y) * (1.0 + 0.26 * (Noise2(dir * 1.7 + seed) - 0.5) + 0.14 * (Noise2(dir * 5.0 + seed + 7.0) - 0.5));
}

// How deep the stone is broken in from the face at q (along the edge, up), 0 where it is whole: a bowl, deepest
// round the blade, broken into flat chunks (each a step deeper or shallower than the next, so the break shows
// planes and sharp edges like split stone, not a smooth scoop), and shallow flakes chipped off round its rim.
float Depth(float2 q)
{
    float keep = 1.0 - _Heal;
    if (keep <= 0) return 0;
    float R = RimRadius(q);
    float r = length(q);
    if (R < 0.01 || r >= R * 1.32) return 0;
    if (r >= R)
    {
        // The rim's flakes: ragged patches just outside it chipped off, a few millimetres deep.
        float n = Noise2(q * 13.0 + _Crater.w + 5.0) * 0.7 + Noise2(q * 31.0 + _Crater.w) * 0.3;
        float out01 = (r - R) / (R * 0.32);
        float cut = 0.5 + 0.35 * out01;
        if (n < cut) return 0;
        return (0.006 + 0.012 * saturate((n - cut) * 6.0)) * (1.0 - out01) * keep;
    }
    float2 cell = Cells(q * 11.0 + _Crater.w);
    float k = r / R;
    float d = _Crater.y * smoothstep(1.0, 0.5, k) * (0.6 + 0.4 * (1.0 - k * k));
    d += 0.014 * (cell.x - 0.5) * smoothstep(1.0, 0.7, k);
    d *= 1.0 - 0.08 * Noise2(q * 40.0 + _Crater.w * 2.0);
    return max(d, 0.004) * keep;
}

// Stone at p: inside the platform's box and not broken out of it.
bool Solid(float3 p)
{
    float3 f = Frame(p);
    if (f.z < 0 || p.y > _Box.x || p.y < _Box.y) return false;
    return f.z >= Depth(f.xy);
}

// Out in the air beyond the face or over the top (the ray has come out of the stone's broken side).
bool Out(float3 p)
{
    return Frame(p).z < -0.004 || p.y > _Box.x + 0.004;
}

// Where the ray from P0 on the surface along V (metres) meets stone, or comes out of the open side (gone); neither: tMax.
void IntoBreak(float3 P0, float3 V, out float tB, out bool hit, out bool gone)
{
    const int STEPS = 64;
    const float tMax = 0.9;
    float tA = 0;
    tB = tMax; hit = false; gone = false;
    [loop] for (int s = 1; s <= STEPS; s++)
    {
        float t = tMax * s / STEPS;
        float3 P = P0 + V * t;
        if (Solid(P)) { tB = t; hit = true; break; }
        if (Out(P)) { tB = t; gone = true; break; }
        tA = t;
    }
    if (hit)
    {
        [unroll] for (int h = 0; h < 6; h++)
        {
            float tm = 0.5 * (tA + tB);
            if (Solid(P0 + V * tm)) tB = tm; else tA = tm;
        }
    }
}

#endif
