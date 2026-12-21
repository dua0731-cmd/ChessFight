// R1120 12-21 · the royal ice pond's open water (RoyalIcePondWater.cs): what the shallow water solver (IP_PondSWE.compute)
// and the two draw shaders (IP_PondWater.shader, IP_PondParticles.shader) share.
//
// The pond's frame is the water object's own space: x and z metres from the grid's corner (the pond's middle at
// (IP_HALF, IP_HALF)), y metres over the still water's level (RoyalIcePondTimes.WaterY).
#ifndef IP_POND_COMMON_INCLUDED
#define IP_POND_COMMON_INCLUDED

#define IP_HALF 44.0        // the grid is 88 m square round the pond's middle (the bank wall's inner face at r 42.7)
#define IP_DEPTH 1.4        // the still water's depth over the pond's (flat) bed
#define IP_SHEET_STEP 0.5   // RoyalIcePondWater.SheetStep: the drawn sheet's grid (its vertices on the surface, flat between)

// One particle (RoyalIcePondWater.ParticleStride = 48 bytes): p and v in the pond's frame; dead when age >= life.
struct IP_Particle
{
    float3 p;
    float age;
    float3 v;
    float life;
    float size;
    float shade;
    float2 slope;   // grains and bubbles (12-21): the surface's slope where they are drawn (x, z); v is where they are
                    // drawn from p (the wave's swing, up to the drawn sheet there); spray: v is its velocity, slope 0
};

#endif
