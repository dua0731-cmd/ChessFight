// R1120 12-22 - the grains of the pond's smaller works (RoyalIcePondWorks.cs): laid out by C#, moved by IP_Works.compute.
#ifndef IP_WORKS_COMMON_INCLUDED
#define IP_WORKS_COMMON_INCLUDED
struct IP_Bit
{
    float3 p;
    float age;
    float3 v;
    float life;
    float size;
    float seed;
    float kind;     // 0 a drop, 1 mist, 2 sand, 3 snow or shaved ice, 4 powder snow, 5 a splinter of ice, 6 sand dust
    float rest;     // 1 lying, 2 splashed
    float4 ground;  // the floor under it: y = x + y * p.x + z * p.z; w 1 water
};
bool IP_Cloud(float kind) { return kind > 0.5 && kind < 1.5 || kind > 3.5 && kind < 4.5 || kind > 5.5; }
#endif
