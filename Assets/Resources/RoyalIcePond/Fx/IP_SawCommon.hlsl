// R1120 12-22 - the ice saws (RoyalIcePondSaws.cs): the clock's functions the strip's ice (IP_SawStrip.shader) and the chips
// (IP_SawChips.compute) share. The same as RoyalIcePondTimes.SincePass / StripOpen: a picture that shows the judgment.
// The rail's frame: x across (metres from the cut), y up from the ice's top, z out along the rail.
#ifndef IP_SAW_COMMON_INCLUDED
#define IP_SAW_COMMON_INCLUDED

#define SAW_WATER (-0.3)      // RoyalIcePondTimes.WaterY
#define SAW_HALF 0.98         // half the strip's width
#define SAW_THICK 0.6

float4 _Rail0;   // seconds into the saw's cycle, the pause at each end, a run's seconds, the cycle
float4 _Rail1;   // the cart's speed, the rail's length, OpenDelay, SawOpen
float4 _Rail2;   // the cart now (m along), its way (+1 out, -1 in), how hard it cuts (0 - 1), the blade ahead of the cart (m)

float SawWrap(float d) { return d - _Rail0.w * floor(d / _Rail0.w); }

// seconds since the cart's last two passes over `s` (x the last, y the one before)
float2 SawPasses(float s)
{
    float out_ = _Rail0.y + s / _Rail1.x;
    float in_ = 2 * _Rail0.y + _Rail0.z + (_Rail1.y - s) / _Rail1.x;
    float a = SawWrap(_Rail0.x - out_), b = SawWrap(_Rail0.x - in_);
    return float2(min(a, b), max(a, b));
}

float SawEase(float k) { k = saturate(k); return k * k * (3 - 2 * k); }

float SawOpenAfter(float since)
{
    float delay = _Rail1.z, open = _Rail1.w;
    if (since < delay || since >= open) return 0;
    return min(SawEase((since - delay) / 0.25), SawEase((open - since) / 0.6));
}

float SawOpen(float s)
{
    float2 p = SawPasses(s);
    return max(SawOpenAfter(p.x), SawOpenAfter(p.y));
}

struct IP_Chip
{
    float3 p;
    float age;
    float3 v;
    float life;
    float size;
    float seed;
    float kind;     // 0 a chip, 1 a drop, 2 a puff of frost
    float rest;     // 1 lying on the ice, 2 floating
};

#endif
