// R1121 12-21 · the royal menagerie's water (RoyalMenagerieWater.cs): what the compute shader and the water's shaders
// share. Everything is in the section's frame (the water object sits at Content's origin): x east, y up, z north.
#ifndef RM_WATER_COMMON_INCLUDED
#define RM_WATER_COMMON_INCLUDED

// One particle, 48 bytes (RoyalMenagerieWater.ParticleStride). Kinds by index: spray, sheet drops, foam flecks, mist
// (RoyalMenagerieWater.SprayCount ...; the ends in _Counts).
struct RM_Particle
{
    float3 p;       // where it is
    float age;      // s; dead when age >= life
    float3 v;       // m/s
    float life;
    float size;     // radius, m
    float seed;     // 0..1, fixed while it lives
    float body;     // 0 the waterfall pool, 1 the crocodiles' pond (foam flecks)
    float spare;
};

#define RM_G 9.81
#define RM_IMPULSE_SCALE 1000000.0   // the impulse buffers' fixed point: micrometres of water

uint RM_Hash(uint x)
{
    x ^= x >> 16; x *= 0x7feb352dU;
    x ^= x >> 15; x *= 0x846ca68bU;
    x ^= x >> 16;
    return x;
}

float RM_Rand(uint a, uint b)
{
    return (RM_Hash(a * 0x9E3779B9U + RM_Hash(b + 0x632BE5ABU)) & 0xFFFFFF) / 16777216.0;
}

float RM_Hash31(float3 p)
{
    uint3 q = (uint3)(int3)floor(p) * uint3(1597334673U, 3812015801U, 2798796415U);
    return (RM_Hash(q.x ^ q.y ^ q.z) & 0xFFFFFF) / 16777216.0;
}

// value noise in 3 dimensions, smooth (quintic), 0..1
float RM_Noise3(float3 p)
{
    float3 i = floor(p), f = p - i;
    float3 u = f * f * f * (f * (f * 6 - 15) + 10);
    float n000 = RM_Hash31(i), n100 = RM_Hash31(i + float3(1, 0, 0));
    float n010 = RM_Hash31(i + float3(0, 1, 0)), n110 = RM_Hash31(i + float3(1, 1, 0));
    float n001 = RM_Hash31(i + float3(0, 0, 1)), n101 = RM_Hash31(i + float3(1, 0, 1));
    float n011 = RM_Hash31(i + float3(0, 1, 1)), n111 = RM_Hash31(i + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
}

// the same noise with its gradient (.yzw: d/dx, d/dy, d/dz) - a slope without three more lookups
float4 RM_NoiseD(float3 p)
{
    float3 i = floor(p), f = p - i;
    float3 u = f * f * f * (f * (f * 6 - 15) + 10);
    float3 du = 30 * f * f * (f * (f - 2) + 1);
    float n000 = RM_Hash31(i), n100 = RM_Hash31(i + float3(1, 0, 0));
    float n010 = RM_Hash31(i + float3(0, 1, 0)), n110 = RM_Hash31(i + float3(1, 1, 0));
    float n001 = RM_Hash31(i + float3(0, 0, 1)), n101 = RM_Hash31(i + float3(1, 0, 1));
    float n011 = RM_Hash31(i + float3(0, 1, 1)), n111 = RM_Hash31(i + float3(1, 1, 1));
    float k1 = n100 - n000, k2 = n010 - n000, k3 = n001 - n000;
    float k4 = n000 - n100 - n010 + n110, k5 = n000 - n010 - n001 + n011, k6 = n000 - n100 - n001 + n101;
    float k7 = -n000 + n100 + n010 - n110 + n001 - n101 - n011 + n111;
    float v = n000 + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z;
    float3 g = du * float3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z,
                           k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x,
                           k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y);
    return float4(v, g);
}

// The menagerie's bearings (RoyalMenagerieTimes.P): x = r sin b, z = CZ + r cos b, b in degrees, 0 = north.
#define RM_CZ 54.0
float RM_Radius(float2 xz) { return length(float2(xz.x, xz.y - RM_CZ)); }
float RM_Bearing(float2 xz) { return degrees(atan2(xz.x, xz.y - RM_CZ)); }
float2 RM_At(float b, float r) { float a = radians(b); return float2(r * sin(a), RM_CZ + r * cos(a)); }
float2 RM_Out(float b) { float a = radians(b); return float2(sin(a), cos(a)); }

// The waterfall's sheet (RoyalMenagerieWater.Fall*): it leaves the crocodiles' pond's brink at radius _Fall.x, height
// _Fall.y, moving in (toward the cage's middle) at _Fall.z and down at _Fall.w, and falls freely (a sheet this thick
// barely feels the air); bearings _Fall2.xy, it reaches the pool after _Fall2.z s; _Fall2.w its discharge a metre of
// weir (m^2/s), whose thickness the sheet is (q / speed).
float3 RM_SheetAt(float4 fall, float b, float t)
{
    float2 xz = RM_At(b, fall.x - fall.z * t);
    return float3(xz.x, fall.y - fall.w * t - 0.5 * RM_G * t * t, xz.y);
}

float3 RM_SheetVelocity(float4 fall, float b, float t)
{
    float2 o = RM_Out(b);
    return float3(-o.x * fall.z, -fall.w - RM_G * t, -o.y * fall.z);
}

// a line of smooth values, 0..1
float RM_Line(float x, uint seed)
{
    float i = floor(x), f = x - i;
    f = f * f * (3 - 2 * f);
    return lerp(RM_Rand((uint)(int)i, seed), RM_Rand((uint)(int)(i + 1), seed), f);
}

// The falling water gathered in ropes standing side by side: round backs with sharp hollows between them - half
// cylinders about `width` apart, each wandering slowly along the brink, its girth swelling and thinning as the water
// (t0 = when it left the brink) rides down it. x the height 0..1, y its slope along the brink (1/m).
float2 RM_Ropes(float s, float t0, float width, uint seed)
{
    float x = s / width, cell = floor(x);
    float2 best = 0;
    for (int k = -1; k <= 1; k++)
    {
        uint id = RM_Hash((uint)(int)(cell + k) * 7919u + seed);
        float c = cell + k + 0.5 + (RM_Rand(id, 1u) - 0.5) * 0.5 + 0.3 * (RM_Line(t0 * 1.3, id + 2u) - 0.5);
        float w = 0.62 + 0.3 * RM_Rand(id, 3u);
        float d = (x - c) / w;
        if (abs(d) >= 1) continue;
        float up = 0.5 + 0.5 * RM_Line(t0 * 2.6, id + 4u), rise = sqrt(1 - d * d);
        if (up * rise > best.x) best = float2(up * rise, -up * d / (max(rise, 0.2) * w * width));
    }
    return best;
}

// The wind over the menagerie's water - the hill's grass bends to the same wind (WindDir, 26 deg from east). It comes in
// gusts: patches some metres across racing over the water at 2.4 m/s and ruffling it, the water between them nearly
// glassy - what makes real water look real: calm and ruffled at once, the reflections whole in one patch and broken in
// the next. 0 calm .. 1 in a gust. The waves (RM_Water.compute WindPush: the waves the wind raises, 0.3 - 1.5 m, solved
// like every other wave) and the surface's fine ripples (RM_PoolWater.shader: 2 - 20 cm, too short for the grid) both.
// (Until 12-21 evening: six fixed trains of ripples everywhere - their sum a regular lattice on the water.)
#define RM_WIND_DIR float2(0.89879, 0.43837)
float2 RM_WindFrame(float2 xz) { return float2(dot(xz, RM_WIND_DIR), dot(xz, float2(-RM_WIND_DIR.y, RM_WIND_DIR.x))); }
float RM_Gusts(float2 xz, float t)
{
    float2 a = RM_WindFrame(xz);
    return smoothstep(0.32, 0.72, RM_Noise3(float3((a.x - 2.4 * t) / 6.5, a.y / 4.0, t * 0.06)));
}

// Snell's law, from the incoming direction d through a surface of normal n (toward d's side), eta = n1 / n2
float3 RM_Refract(float3 d, float3 n, float eta)
{
    float c = -dot(n, d);
    float k = 1 - eta * eta * (1 - c * c);
    return k < 0 ? reflect(d, n) : eta * d + (eta * c - sqrt(k)) * n;
}

#endif
