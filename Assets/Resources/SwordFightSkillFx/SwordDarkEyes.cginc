// 암전 (the reworked queen's E, SwordVariant.Trio): the eyes, one drawing for the two places they are seen - in the world
// (SwordDark.shader) and on the black screen of whoever is caught in it (SwordDarkScreen.shader).
// Nothing here may come out as NaN: every pow() and sqrt() is of a clamped number, every length that is divided by is kept off
// zero (the bloom spreads one such pixel over the whole screen, PITFALLS 247).
#ifndef CHESSFIGHT_SWORD_DARK_EYES
#define CHESSFIGHT_SWORD_DARK_EYES

float DkSq(float x) { return x * x; }

float DkHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float DkNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(DkHash(i), DkHash(i + float2(1.0, 0.0)), f.x),
                lerp(DkHash(i + float2(0.0, 1.0)), DkHash(i + float2(1.0, 1.0)), f.x), f.y);
}

float DkFbm(float2 p)
{
    float n = DkNoise(p) * 0.55;
    p = p * 2.03 + float2(17.1, 9.2);
    n += DkNoise(p) * 0.29;
    p = p * 2.01 + float2(5.7, 31.4);
    return n + DkNoise(p) * 0.16;
}

// The pair. p: the middle between the eyes at 0, an eye's centre half a unit to either side, y up.
// open 0..1: the lids; fierce 0..1: the brow comes down and the pupils close to slits; look: where the irises are turned;
// aa: a pixel's size in these units. Out: rgb its light (premultiplied), a how much of what is behind it covers.
float4 DkEyes(float2 p, float open, float fierce, float2 look, float clock, float aa, float3 edge, float3 hot, float3 deep)
{
    float side = p.x < 0.0 ? -1.0 : 1.0;
    float2 q = float2(abs(p.x) - 0.5, p.y);
    // Slanted: the outer corners up, more as she closes in.
    float tilt = 0.24 + 0.14 * fierce;
    float2 e = float2(q.x * cos(tilt) + q.y * sin(tilt), q.y * cos(tilt) - q.x * sin(tilt));
    float u = e.x / 0.36;
    float arch = saturate(1.0 - u * u);
    float up = open * (0.150 - 0.070 * fierce) * arch * (1.0 + 0.40 * clamp(u, -1.0, 1.0));
    float down = open * 0.105 * arch * (1.0 - 0.35 * clamp(u, -1.0, 1.0));
    float d = min(up - e.y, e.y + down);
    float eye = smoothstep(0.0, aa * 1.5 + 0.002, d) * step(abs(u), 1.0) * smoothstep(0.0, 0.06, open);

    // The iris: a burning ring round a slit, its fibres running out from it.
    float2 look2 = float2(look.x * side, look.y);
    float2 i = e - look2;
    float r = max(length(i), 1e-4);
    float around = atan2(i.y, i.x + 1e-5);
    float fibre = 0.72 + 0.28 * sin(around * 23.0 + DkNoise(float2(around * 3.0, r * 14.0)) * 5.0);
    float iris = 1.0 - smoothstep(0.108, 0.128, r);
    float ring = exp(-DkSq((r - 0.064) / 0.030));
    float slitW = lerp(0.034, 0.011, fierce);
    float slit = 1.0 - smoothstep(0.75, 1.1, length(float2(i.x / slitW, i.y / 0.115)));
    float limbus = exp(-DkSq((r - 0.120) / 0.012));

    float3 inside = deep * (0.55 + 0.6 * DkNoise(e * 26.0));                    // the ball: dark red, clotted
    inside = lerp(inside, edge * fibre * (0.55 + 0.45 * ring), iris);
    inside += hot * ring * iris * fibre * 0.95;
    inside *= 1.0 - 0.75 * limbus * iris;
    inside *= 1.0 - slit;
    inside += edge * exp(-max(d, 0.0) / 0.014) * 0.85;                          // the lids' lit edge
    inside *= 0.55 + 0.45 * smoothstep(-0.02, 0.09, up - e.y);                  // the brow's shadow over it

    // Round it: its light in the dark, and fire drawn off the outer corner.
    float m = length(float2(u * 0.82, e.y / max(0.16 * open + 0.05, 0.02)));
    float glow = exp(-max(m - 0.55, 0.0) * 1.9) * open;
    float along = e.x - 0.22;
    float wave = (DkFbm(float2(e.x * 5.0 - clock * 4.2, clock * 1.3 + side * 3.0)) - 0.5) * 0.30 * saturate(along * 2.2);
    float thick = 0.050 * saturate(1.0 - along / 0.80) + 0.004;
    float flame = exp(-DkSq((e.y - 0.10 * saturate(along) - wave) / thick)) * smoothstep(0.0, 0.14, along) * (1.0 - smoothstep(0.30, 0.82, along));
    flame *= (0.45 + 0.85 * DkFbm(float2(e.x * 9.0 - clock * 7.0, e.y * 16.0 + side))) * smoothstep(0.35, 1.0, open);

    float flick = 0.93 + 0.07 * sin(clock * 27.0) * sin(clock * 11.0 + 1.0);
    float3 light = inside * eye + (edge * (glow * 0.34 + flame * 0.95) + hot * flame * flame * 0.35) * (1.0 - eye);
    return float4(light * flick, saturate(eye + glow * 0.25 + flame * 0.45));
}

#endif
