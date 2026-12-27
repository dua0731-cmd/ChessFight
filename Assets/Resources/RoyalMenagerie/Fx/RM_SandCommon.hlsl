// R1121 12-27 - the crabs' beach (RoyalMenagerieSand.cs): how high its sand lies, shared by the drawn sand (RM_Sand.shader),
// its loose grains (RM_SandGrains.shader), what the feet throw up (RM_SandKick.shader) and the map of what they press
// (RM_SandTracks.compute). The frame: the beach's middle on its judged floor (T.L2), +z out from the cage's middle, metres.
#ifndef RM_SAND_COMMON_INCLUDED
#define RM_SAND_COMMON_INCLUDED

#define SAND_HALF float2(4.0, 9.2)      // half the maps' sides (m); RoyalMenagerieSand.HalfX, HalfZ
#define SAND_CELLS int2(320, 736)       // the tracks' cells, 2.5 cm; CellsX, CellsZ
#define SAND_LEAST 0.031                // nothing is pressed under this: the beach's model lies at 0.025

SamplerState rm_sand_linear_clamp_sampler;

float SandHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 43.17); }
float SandNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(SandHash(i), SandHash(i + float2(1, 0)), f.x), lerp(SandHash(i + float2(0, 1)), SandHash(i + 1), f.x), f.y);
}
uint SandPcg(uint v) { uint s = v * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
float SandRnd(inout uint s) { s = SandPcg(s); return (s >> 8) / 16777216.0; }

#ifndef RM_SAND_COMPUTE
Texture2D<float2> _Bed;                 // the sand at rest: its height (m), how far it can be pressed there (m; 0: no sand)
Texture2D<float> _Tracks;               // what the feet did: under 0 pressed in, over 0 heaped up (m)
float2 SandUV(float2 xz) { return xz / (2 * SAND_HALF) + 0.5; }
float2 Bed(float2 xz) { return _Bed.SampleLevel(rm_sand_linear_clamp_sampler, SandUV(xz), 0); }
float Trod(float2 xz) { return _Tracks.SampleLevel(rm_sand_linear_clamp_sampler, SandUV(xz), 0); }
// what the feet did to it, where there is sand to press
float Dent(float2 bed, float trod) { return clamp(trod, -bed.y, bed.y); }
#endif
#endif
