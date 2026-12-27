// Marble that runs through the block (JY's look, 2026-12-27): clouds, a few long open veins and the change of gloss, reckoned in space
// from one small block of noise, so that nothing breaks at a corner and a vein stays a clean line however near one stands.
// After the approved picture's recipe (marble_core in ArtSource/PawnRush/GrandStairHall/look3/mats.py).
#ifndef LOOK3_STONE_INCLUDED
#define LOOK3_STONE_INCLUDED

TEXTURE3D(_Noise); SAMPLER(sampler_Noise);

// four fields round 0 (each as wide as the recipe's noise, less one half); q in cells of the noise
half4 Look3Noise(float3 q) { return (SAMPLE_TEXTURE3D(_Noise, sampler_Noise, q / 8.0) - 0.5) * 0.58; }

half Look3Ramp(half x, half a, half b) { half t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }

// one family of veins: straight parallel sheets, gently bent, that swell, thin out and stop. x: the vein, y: the paler band round it
half2 Look3Veins(float s, half bend, half gate, half swell, float apart, half width, half2 open, float foot)
{
    float ph = s / apart + bend, sheet = floor(ph);
    half g = Look3Ramp(gate + 0.5 + (frac(sin(sheet * 12.9898 + 4.1) * 43758.5453) - 0.5) * 0.22, open.x, open.y);
    float d = abs(ph - sheet - 0.5) * apart, w = 0.0012 + g * (0.85 + swell) * width;
    // never thinner than what a pixel covers, and as much fainter
    half core = (1 - Look3Ramp(d, 0, max(w, foot))) * min(1, w / foot), soft = (1 - Look3Ramp(d, 0, max(w * 5, foot))) * min(1, w * 5 / foot);
    return half2((core * 0.62 + soft * 0.38) * min(g * 2, 1), (1 - Look3Ramp(d, 0, 0.22 * apart)) * g);
}

// r clouds, g veins, b warm patches, a gloss (0.5 the middle); slow: the change of tone over metres
half4 Look3Marble(float3 p, float size, out half slow)
{
    p = p.xzy;                                                   // the recipe's axes
    float apart = 1.02 / size, foot = max(length(fwidth(p)) * 0.6, 1e-4), thin = pow(size, -0.6);
    half4 a = Look3Noise(p * (0.5 / apart)), b = Look3Noise(p * (1.9 / apart) + 3.3), c = Look3Noise(p * (7.0 / apart) + 1.7);
    float3 q = float3(dot(p, float3(0.741, -0.576, -0.344)), dot(p, float3(0.538, 0.817, -0.208)), dot(p, float3(0.401, -0.031, 0.916)));
    half4 k = Look3Noise(q * float3(0.42, 1.5, 1.0) * (0.75 * size) + 5.1);
    slow = a.b * 0.8 + b.b * 0.25 + 0.5;
    half2 v1 = Look3Veins(dot(p, float3(0.56, 0.74, 0.37)), a.r * 1.25 + b.r * 0.26 + c.r * 0.03, a.g, b.g, apart, 0.021 * thin, half2(0.34, 0.60), foot);
    half2 v2 = Look3Veins(dot(p, float3(0.90, 0.28, 0.33)) + 7.0, a.b * 1.0 + b.b * 0.21 + c.g * 0.024, a.a, b.a, apart * 0.70, 0.0070 * thin, half2(0.48, 0.66), foot);
    half cloud = Look3Ramp(k.r * 0.8 + k.g * 0.4 + b.r * 0.25 + 0.5, 0.36, 0.70);
    half4 m;
    m.r = saturate(0.46 * cloud + 0.42 * v1.y * (1 - 0.46 * cloud)) / 0.70;
    m.g = saturate(v1.x * 0.66 + v2.x * 0.40);
    m.b = Look3Ramp(k.b * 1.1 + 0.5, 0.60, 0.76);
    m.a = saturate(b.a * 1.0 + c.b * 0.5 + 0.5);
    return m;
}
#endif
