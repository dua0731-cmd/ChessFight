// The polished floor's face, shared by the surface pass and the mirror pass so both see the same stone.
#ifndef LOOK3_FLOOR_INCLUDED
#define LOOK3_FLOOR_INCLUDED

float Look3Hash(float x) { return frac(sin(x * 127.1 + 11.7) * 43758.5453); }

// each slab is cut from another place of the block and laid another way round
float2 Look3Slab(float3 p, float k, float scale)
{
    float turn = (Look3Hash(k + 6.2) - 0.5) * 0.55 + (Look3Hash(k + 4.4) > 0.68 ? 1.571 : 0);
    float s, c; sincos(turn, s, c);
    float2 q = p.xz * scale / 6.0;
    return float2(q.x * c - q.y * s, q.x * s + q.y * c) + float2(Look3Hash(k + 1.3), Look3Hash(k + 8.1));
}

half Look3FloorRough(half4 marble, float k, half polish, half drift, half side)
{
    return lerp(max(polish + marble.a * drift + (Look3Hash(k + 1.9) - 0.5) * 0.07 + marble.g * 0.06, 0.02), 0.62, side);
}

// the polish is never quite flat: slow waves, and every slab lies a hair askew
half3 Look3FloorFace(half3 n, half2 wave, float k, half side)
{
    wave -= 0.5;
    return normalize(n + half3(-wave.x / 40.0 + (Look3Hash(k + 9.1) - 0.5) * 0.010, 0, -wave.y / 40.0 + (Look3Hash(k + 4.9) - 0.5) * 0.010) * (1 - side));
}
#endif
