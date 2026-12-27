// R1123 12-22 · the royal jewel workshop's waters (RoyalJewelWorkshopWater.cs): what JW_WaterSWE.compute, JW_Water.shader and
// JW_WaterParticles.shader share. A basin's frame: x and z metres from its low corner, y over its still level.
#ifndef JW_WATER_COMMON_INCLUDED
#define JW_WATER_COMMON_INCLUDED

// RoyalJewelWorkshopWater.ParticleStride = 48 bytes; dead when age >= life
struct JW_Particle
{
    float3 p;
    float age;
    float3 v;       // a drop's velocity; a bubble: where it is drawn from p (the wave's swing)
    float life;
    float size;
    float shade;
    float2 slope;   // a bubble: the surface's slope there
};
#endif
