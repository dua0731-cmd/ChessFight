// R1120 12-22 - the pavilion roof's snow (RoyalIcePondSnow.cs): how deep it lies, shared by the drawn cover (IP_SnowCover.shader)
// and the particles (IP_Snow.compute). A function of the place and the sweep cart's angle on the obstacle clock, so it is
// the same on every PC: it piles up for the cart's round, heaps up before the plough, and is gone behind it.
// The frame: the pavilion's middle on the ice, y up, metres. The cart goes clockwise (its angle falls).
#ifndef IP_SNOW_COMMON_INCLUDED
#define IP_SNOW_COMMON_INCLUDED

#define SNOW_PI 3.14159265
#define ROOF_HALF 6.4            // half the height map's side (m)
#define EAVE 5.33                // the eave's edge
#define LANE_IN 3.16             // the plough's lane
#define LANE_OUT 4.44
#define PLOUGH 0.74              // the plough's face ahead of the cart's middle (m)

Texture2D<float2> _Roof;         // the roof's height (m), 1 where there is a roof
SamplerState snow_linear_clamp_sampler;
float4 _Sweep;                   // the cart's angle (rad), its speed (rad/s, > 0), the seconds of a round, the lane's radius
float4 _Fall;                    // full depth (m), the wind x, z (m/s), a clock that goes round (s)

float2 RoofAt(float2 xz) { return _Roof.SampleLevel(snow_linear_clamp_sampler, xz / (2 * ROOF_HALF) + 0.5, 0); }

float SnowHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float SnowNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(SnowHash(i), SnowHash(i + float2(1, 0)), f.x), lerp(SnowHash(i + float2(0, 1)), SnowHash(i + 1), f.x), f.y);
}

float SnowWrap(float a) { return a - 2 * SNOW_PI * floor(a / (2 * SNOW_PI)); }

// how far round behind the plough's face a place is (rad, 0 - 2 pi)
float BehindPlough(float ang) { return SnowWrap(ang - (_Sweep.x - PLOUGH / _Sweep.w)); }

float SnowDepth(float2 xz)
{
    float r = length(xz), ang = atan2(xz.y, xz.x);
    float behind = BehindPlough(ang);
    float since = behind / _Sweep.y;                             // s since the plough passed
    float ahead = (2 * SNOW_PI - behind) * r;                    // m before it
    float lumps = SnowNoise(xz * 3.1) * 0.6 + SnowNoise(xz * 7.9 + 11) * 0.4;
    float full = _Fall.x;
    // the lane: scraped to the roof with a few streaks left, then falling full again
    float streak = SnowNoise(float2(r * 26, ang * 5)) * 0.03 - 0.028;
    float lane = lerp(streak, full * (0.72 + 0.56 * lumps), 1 - exp(-max(since - 0.1, 0) * 0.42));
    // over the eave: what the plough threw across it slides off, a crust stays
    float brim = full * (0.38 + 0.5 * lumps) * (0.35 + 0.65 * (1 - exp(-since * 0.5)));
    // the crown: always white, thinner where it is steep
    float crown = full * (0.55 + 0.7 * lumps) * smoothstep(0.25, 0.8, r);
    float inLane = smoothstep(LANE_IN - 0.05, LANE_IN + 0.05, r) * (1 - smoothstep(LANE_OUT - 0.04, LANE_OUT + 0.10, r));
    float d = r < 3.8 ? lerp(crown, lane, inLane) : lerp(brim, lane, inLane);
    // the plough's inner edge leaves a little bank
    d += 0.05 * exp(-pow((r - LANE_IN + 0.09) / 0.07, 2)) * exp(-since * 0.35) * (0.6 + 0.8 * lumps);
    // the heap it pushes: higher towards the outside, where it runs over the eave
    float across = saturate((r - LANE_IN) / (LANE_OUT - LANE_IN));
    float reach = 0.30 + 0.42 * across;
    float roll = 0.85 + 0.3 * SnowNoise(float2(ang * 9 + _Fall.w * 2.3, r * 7 - _Fall.w * 3.1));
    float heap = (0.10 + 0.25 * across) * exp(-pow(ahead / reach, 2)) * roll;
    heap *= smoothstep(LANE_IN - 0.08, LANE_IN + 0.14, r) * (1 - 0.72 * smoothstep(LANE_OUT + 0.02, EAVE, r));
    return d + heap;
}

// 12-26: what the characters have trodden (IP_SnowTracks.compute): under 0 pressed (-1: to a thin crust), over 0 a rim (m)
#ifdef SNOW_TRACKS
Texture2D<float> _Tracks;
float Trod(float2 xz) { return _Tracks.SampleLevel(snow_linear_clamp_sampler, xz / (2 * ROOF_HALF) + 0.5, 0); }
float SnowLies(float deep, float trod)
{
    return trod < 0 ? lerp(deep, min(deep, 0.040), min(-trod, 1)) : deep + trod * saturate(deep / 0.05);
}
#endif

struct IP_Flake
{
    float3 p;
    float age;
    float3 v;
    float life;
    float size;
    float seed;
    float kind;     // 1 ploughed snow, 2 a puff of powder, 3 a lump of the sliding mass
    float rest;     // 1 afloat in the moat
};

#endif
