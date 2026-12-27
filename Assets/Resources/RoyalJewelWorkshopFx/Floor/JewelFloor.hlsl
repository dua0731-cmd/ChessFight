// R1123 12-27 · the workshop's polished floor, after the grand stair entrance hall's (JY's look: Shaders/Look3/Look3Floor.hlsl; the user:
// "대계단 현관홀을 참고 해서"). Pale slabs each cut from another place of the block and laid another way round, hair joints, and what is let
// into them: a dark stone band between two brass lines along every floor's edge, a small cut stone where four slabs meet, and the jewel star
// where one stops for breath. All of it is reckoned from where the point lies in the builder's frame (RoyalJewelWorkshopFloor.cs hands over the floors,
// their slabs and the stars), so nothing swims, repeats or steps when a model's far half comes in, and every edge is as soft as its pixel.
#ifndef JEWEL_FLOOR_INCLUDED
#define JEWEL_FLOOR_INCLUDED

#define JF_FLOORS 16
#define JF_STARS 12
float4x4 _JFFrame;               // the world -> the builder's frame (turned, not scaled)
float4 _JFRect[JF_FLOORS];       // a floor's box: x0, z0, x1, z1 (floors that meet overlap, so the band goes round their outline)
float4 _JFRow[JF_FLOORS];        // its height, where its band begins (m in from the edge), the band's width
float4 _JFGrid[JF_FLOORS];       // a corner of a slab x, z; a slab's size x, z
float4 _JFStar[JF_STARS];        // middle x, z, reach (below 0: the star alone, without its ring), height
#define JF_STOREYS 8
float4 _JFSpan[JF_STOREYS];      // a storey's own floors: from, to; its stars: from, to
float _JFStorey;                 // storeys a metre

// JF_BARE before the include: only what is let in where (no picture read) - laying the reflections asks no more. JF_SOFTLY: the pictures
// without the sharp slanting filter - the half-size following does not show the difference.
#if defined(JF_SOFTLY)
    #define JF_SAMPLER sampler_LinearRepeat
#else
    #define JF_SAMPLER sampler_Marble
#endif

TEXTURE2D(_Marble); SAMPLER(sampler_Marble);      // cloud, vein, warm, blot
TEXTURE2D(_Waves);

struct JFFace { half3 albedo; half metallic, rough, dull; float3 n; };       // dull: how much less it mirrors (joints)

float JFHash(float x) { return frac(sin(x * 127.1 + 11.7) * 43758.5453); }

// the share of a pixel (f wide) that a line of half width h covers, d from its middle; and that the inside (d < 0) covers
half JFLine(float d, float h, float f) { return saturate((min(d + f * 0.5, h) - max(d - f * 0.5, -h)) / f); }
half JFFill(float d, float f) { return saturate(0.5 - d / f); }

half4 JFCut(float2 q, float2 dx, float2 dy, float k)
{
#if defined(JF_BARE)
    return half4(0.5, 0.1, 0.3, 0.4);
#else
    float turn = (JFHash(k + 6.2) - 0.5) * 0.55 + (JFHash(k + 4.4) > 0.68 ? 1.571 : 0), s, c;
    sincos(turn, s, c);
    float2x2 m = float2x2(c, -s, s, c) * _Scale;
    return SAMPLE_TEXTURE2D_GRAD(_Marble, JF_SAMPLER, mul(m, q) + float2(JFHash(k + 1.3), JFHash(k + 8.1)), mul(m, dx), mul(m, dy));
#endif
}

half3 JFPale(half4 m)
{
    half3 c = lerp(_Base.rgb, _Cool.rgb, m.r * 0.70);
    c = lerp(c, _Warm.rgb, m.b * 0.20);
    return lerp(c, _Vein.rgb, m.g * _VeinAmount);
}

// a cut stone: its own clouds, and the pale threads lapis has
half3 JFStone(half3 dark, half3 light, half4 m) { return lerp(dark, light, saturate(m.r * 0.55 + m.a * 0.25)) + m.g * half3(0.10, 0.085, 0.06); }

void JFLay(inout half3 albedo, inout half2 metalRough, half3 with, half metal, half rough, half share)
{
    albedo = lerp(albedo, with, share);
    metalRough = lerp(metalRough, half2(metal, rough), share);
}

// Four points along the axes, each split down its middle into a dark and a light cut. v from the middle, w the pixel's size along x and z.
void JFPoints(float2 v, float2 w, float tip, float waist, half3 dark, half3 light, half3 brass, inout half3 albedo, inout half2 metalRough, inout half covered)
{
    float2 a = abs(v);
    bool up = a.y > a.x;
    float2 b = up ? a.yx : a, wb = up ? w.yx : w;                       // folded onto one half of one point
    float2 n = normalize(float2(waist, tip - waist));                   // the edge from the tip to the notch
    float d = dot(b - float2(tip, 0), n), f = dot(abs(n), wb);
    float side = up ? -v.x * sign(v.y) : v.y * sign(v.x);
    half3 cut = lerp(light, dark, JFFill(side, wb.y));
    JFLay(albedo, metalRough, cut, 0, 0.05, JFFill(d, f));
    JFLay(albedo, metalRough, brass, 1, 0.26, JFLine(d, 0.008, f));
    covered = max(covered, JFFill(d - 0.008, f));
}

// p: the point in the builder's frame (or on a moving piece its own flat face), n: its face there, dx, dy: a pixel's step.
JFFace JFRead(float3 p, float3 n, float2 dx, float2 dy, bool own)
{
    JFFace o;
    float2 q = p.xz, w = max(abs(dx) + abs(dy), 1e-5);
    half side = own ? 0 : 1 - smoothstep(0.86, 0.995, n.y);

    // which floor, and how far in from its outline
    float e = -0.05;
    int at = -1;
    float4 span = _JFSpan[clamp((int)round(p.y * _JFStorey), 0, JF_STOREYS - 1)];
    if (!own)
        [loop] for (int i = (int)span.x; i < (int)span.y; i++)
        {
            float2 t = min(q - _JFRect[i].xy, _JFRect[i].zw - q);
            float into = min(t.x, t.y);
            if (into > e && abs(p.y - _JFRow[i].x) < 0.2) { e = into; at = i; }
        }
    float4 row = at >= 0 ? _JFRow[at] : 0, grid = at >= 0 ? _JFGrid[at] : float4(0, 0, 2, 2);

    float2 u = (q - grid.xy) / grid.zw, cell = floor(u), c = (u - cell - 0.5) * grid.zw;
    float k = own ? 3 : cell.x * 7.13 + cell.y * 31.7 + row.x * 3.1;
    half4 m = JFCut(q, dx, dy, k);
    half3 albedo = JFPale(m) * lerp(half3(0.84, 0.838, 0.855), half3(1.03, 1.015, 0.995), JFHash(k + 3.1));
    half2 mr = half2(0, max(_Rough + m.a * _RoughDrift + (JFHash(k + 1.9) - 0.5) * 0.07 + m.g * 0.06, 0.02));

    half3 brass = _Brass.rgb * lerp(0.86, 1.06, m.r);
    half3 sapphire = JFStone(_SapphireDark.rgb, _SapphireDark.rgb * 2.2, m), amethyst = JFStone(_AmethystDark.rgb, _AmethystDark.rgb * 2.2, m);
    half joint = 0;
    UNITY_BRANCH if (at >= 0)
    {
        float2 j = grid.zw * 0.5 - abs(c);
        half2 l = half2(JFLine(j.x, 0.004, w.x), JFLine(j.y, 0.004, w.y)) * saturate(2.5 - 5 * w / grid.zw);
        joint = 1 - (1 - l.x) * (1 - l.y);

        // the star's place takes the slabs' joints and stones away
        float2 v = 0;
        float reach = 0;
        bool ringed = true;
        [loop] for (int s = (int)span.z; s < (int)span.w; s++)
        {
            float2 t = q - _JFStar[s].xy;
            if (abs(p.y - _JFStar[s].w) < 0.2 && dot(t, t) < _JFStar[s].z * _JFStar[s].z * 1.1) { v = t; reach = abs(_JFStar[s].z); ringed = _JFStar[s].z > 0; }
        }
        float edge = row.y + row.z, field = e - edge;

        // where four slabs meet
        float2 t = c - (c > 0 ? 0.5 : -0.5) * grid.zw;
        float2 knot = cell + (c > 0 ? 1 : 0);
        float d = (abs(t.x) + abs(t.y) - _Knot) * 0.7071, f = (w.x + w.y) * 0.7071;
        half shown = reach > 0 ? 0 : JFFill(-field, w.x + w.y);
        bool other = frac((floor(knot.x * 0.5) + knot.y) * 0.5) > 0.25;
        JFLay(albedo, mr, other ? amethyst : sapphire, 0, 0.05, JFFill(d, f) * shown);
        JFLay(albedo, mr, brass, 1, 0.26, JFLine(d, 0.008, f) * shown);
        joint *= 1 - JFFill(d, f) * shown;

        // the band round the floor: dark stone between two brass lines
        UNITY_BRANCH if (row.z > 0)
        {
            float fe = max(w.x, w.y) * 0.5 + min(w.x, w.y) * 0.5, mid = abs(field + row.z * 0.5) - row.z * 0.5;
            fe = min(fe, 0.25);
            half band = JFFill(mid, fe);
            JFLay(albedo, mr, sapphire, 0, 0.05, band);
            JFLay(albedo, mr, brass, 1, 0.26, JFLine(mid, 0.011, fe));
            joint *= 1 - band * 0.5;
        }

        UNITY_BRANCH if (reach > 0)
        {
            float r = length(v), fr = dot(abs(v) / max(r, 1e-4), w);
            half disc = JFFill(r - reach, fr);
            half4 ms = JFCut(q, dx, dy, 57 + reach);
            half3 sD = JFStone(_SapphireDark.rgb, _SapphireDark.rgb * 1.8, ms), sL = JFStone(_SapphireLight.rgb * 0.8, _SapphireLight.rgb * 1.2, ms);
            half3 aD = JFStone(_AmethystDark.rgb, _AmethystDark.rgb * 1.8, ms), aL = JFStone(_AmethystLight.rgb * 0.8, _AmethystLight.rgb * 1.2, ms);
            half3 b = ringed ? JFPale(ms) * 1.02 : albedo;
            half2 bm = ringed ? half2(0, max(_Rough + ms.a * _RoughDrift, 0.02)) : mr;
            half covered = ringed ? 1 : 0;
            float star = ringed ? 0.86 : 0.98;
            // the rim: dark stone between brass
            UNITY_BRANCH if (ringed)
            {
                float rim = abs(r - reach * 0.945) - reach * 0.055;
                JFLay(b, bm, sD, 0, 0.05, JFFill(rim, fr));
                JFLay(b, bm, brass, 1, 0.26, JFLine(rim, 0.011, fr));
                JFLay(b, bm, brass, 1, 0.26, JFLine(r - reach * 0.80, 0.006, fr));
            }
            float2 turned = float2(v.x + v.y, v.y - v.x) * 0.7071, wt = (w.x + w.y) * 0.7071;
            JFPoints(turned, wt, reach * star * 0.767, reach * star * 0.174, aD, aL, brass, b, bm, covered);
            JFPoints(v, w, reach * star, reach * star * 0.192, sD, sL, brass, b, bm, covered);
            float heart = r - reach * 0.10;
            JFLay(b, bm, aL, 0, 0.05, JFFill(heart, fr));
            JFLay(b, bm, brass, 1, 0.26, JFLine(heart, 0.011, fr));
            joint *= 1 - disc * covered;
            albedo = lerp(albedo, b, disc);
            mr = lerp(mr, bm, disc);
        }
    }
    joint *= 1 - side;
    o.albedo = albedo * (1 - joint * 0.62);
    o.metallic = mr.x * (1 - side);
    o.rough = lerp(lerp(mr.y, 0.45, joint), 0.40, side);
    o.dull = joint * 0.6;

    // the polish is never quite flat: slow waves, and every slab lies a hair askew
#if defined(JF_BARE)
    half2 wave = 0;
#else
    half2 wave = SAMPLE_TEXTURE2D_GRAD(_Waves, sampler_LinearRepeat, q / 5.0, dx / 5.0, dy / 5.0).rg - 0.5;
#endif
    float2 lean = (-wave * _Wave + (float2(JFHash(k + 9.1), JFHash(k + 4.9)) - 0.5) * 0.010) * (1 - side);
    o.n = own ? n : normalize(n + float3(lean.x, 0, lean.y));
    return o;
}
#endif
