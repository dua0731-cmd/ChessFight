// R1072 12-17 · the knight stables' loft ramp as a water chute (KnightStablesFlume.cs): what the shallow water solver
// (KS_FlumeSWE.compute) and the two draw shaders (KS_FlumeWater.shader, KS_FlumeParticles.shader) share.
//
// The chute's frame is the flume object's own space: x = s down the slope from the deck's top edge, y = n out of the
// deck from the grey box's line, z = w across from the south foot rail's inner face, metres. The boards' sizes are the
// model's (ArtSource/PawnRush/KnightStables/Rules/Z1/r1095/b09_ramp.py, flume()): keep them equal.
#ifndef KS_FLUME_COMMON_INCLUDED
#define KS_FLUME_COMMON_INCLUDED

#define KS_DECK_TOP 0.015          // the boards' top over the line (b09_ramp.py: PROUD)
#define KS_BOARD 0.2               // board pitch across, from the slab's south edge (w = -0.015)
#define KS_JOINT 4.0               // board lengths along the slope
#define KS_STAGGER 1.37            // board k's first joint at (1.37 k mod 4) m

// The bed under the water, metres over the deck's top: each board cupped 1.2 mm (the water gathers along its middle,
// streaks a wet board shows), and the next length's end 1 mm proud at every joint (a step the sheet trips over).
float KS_Bed(float s, float w)
{
    float zb = w + 0.015;
    float c = sin(3.14159265 * zb / KS_BOARD);
    float bed = -0.0012 * c * c;
    float k = floor(zb / KS_BOARD);
    float off = k * KS_STAGGER - KS_JOINT * floor(k * KS_STAGGER / KS_JOINT);
    float d = s - off;
    d -= KS_JOINT * floor(d / KS_JOINT);
    return bed + 0.001 * saturate(1.0 - d / 0.06);
}

// One particle (KnightStablesFlume.ParticleStride = 48 bytes): p and v in the chute's frame; dead when age >= life.
struct KS_Particle
{
    float3 p;
    float age;
    float3 v;
    float life;
    float size;
    float shade;
    float2 pad;
};

#endif
