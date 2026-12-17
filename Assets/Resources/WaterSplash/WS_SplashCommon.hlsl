// R1072 12-17 · the water splash particles (WaterSplashParticles.cs, WaterSplashModel.cs): what the step
// (WS_Splash.compute) and the drawing (WS_SplashParticles.shader) share. Keep equal to WaterSplashModel.Particle.
#ifndef WS_SPLASH_COMMON_INCLUDED
#define WS_SPLASH_COMMON_INCLUDED

#define WS_DROP 0
#define WS_SHEET 1
#define WS_MIST 2
#define WS_FOAM 3
#define WS_JET 4

struct WS_Particle
{
    float3 p;      // where (world)
    float r;       // its radius for the air's drag (m)
    float3 v;      // velocity
    float age;     // seconds; negative: not born yet
    float life;    // dies at life
    float kind;
    float floorY;  // the water's surface under it
    float shown;   // the radius it is drawn at (m)
};

#endif
