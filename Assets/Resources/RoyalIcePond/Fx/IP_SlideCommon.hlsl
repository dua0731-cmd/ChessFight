// R1120 12-22 - the ice house's avalanche (RoyalIcePondSlide.cs): where the snow of the drift and the roof lies at a moment of
// the obstacle clock, shared by the surface (IP_Slide.compute "Surface", IP_SlideCover.shader) and its particles. The band
// that sweeps the roof - its toe, its tail, its two lanes - is RoyalIcePondTimes' SlideToeR / SlideTailR: what is drawn
// is what carries a pawn off. The frame: the pond's middle on the ice, y up. r metres from it, s metres along the roof (at r 46.5).
#ifndef IP_SLIDE_COMMON_INCLUDED
#define IP_SLIDE_COMMON_INCLUDED
#include "IP_SnowCommon.hlsl"

float4 _SlideU;      // seconds since each lane's snow let go (0 - cycle), a clock that goes round (s), 1 / 0: anything drawn
float4 _SlideLane;   // lane 0's s from, to, lane 1's
float4 _SlideRun;    // its pull (m/s2), its speed (m/s), the toe's and the tail's r at rest
float4 _SlideMore;   // the tail's lag (s), the roof's r at s, the roof's first angle (rad), the cycle (s)

#define SLIDE_ROOF 6.6           // the roof's top (m)
#define SLIDE_IN 43.0            // its edge over the pond
#define SLIDE_FOOT 50.0          // the drift's foot
#define SLIDE_TOP 55.0           // the drift's top
#define SLIDE_TAN 0.7002         // 35 degrees
#define SLIDE_S0 -0.45           // the drawn field
#define SLIDE_S1 18.25
#define SLIDE_R0 43.0
#define SLIDE_R1 55.7
#define SLIDE_WARN 1.3           // s before it lets go that it cracks
#define SLIDE_SCAR 54.75         // where it tears
#define WATER_Y -0.29

float SlideD(float u) { float a = _SlideRun.x, v = _SlideRun.y, t = max(u, 0), t1 = v / a; return t < t1 ? 0.5 * a * t * t : v * (t - 0.5 * t1); }
float SlideV(float u) { return min(_SlideRun.x * max(u, 0), _SlideRun.y); }
float SlideToe(float u) { return _SlideRun.z - SlideD(u); }
float SlideTail(float u) { return _SlideRun.w - SlideD(u - _SlideMore.x); }
float SlideWarn(float u) { return saturate((u - (_SlideMore.w - SLIDE_WARN)) / SLIDE_WARN); }
float SlideS(float2 xz) { return (atan2(xz.y, xz.x) - _SlideMore.z) * _SlideMore.y; }
float2 SlideOut(float s) { float a = s / _SlideMore.y + _SlideMore.z; return float2(cos(a), sin(a)); }
float SlideBase(float r) { return SLIDE_ROOF + (clamp(r, SLIDE_FOOT, SLIDE_TOP) - SLIDE_FOOT) * SLIDE_TAN; }

// nearest and second nearest corner of a crazed sheet; the nearest one's own number
float3 SlideCells(float2 p)
{
    float2 c = floor(p); float best = 9, second = 9, id = 0;
    [loop] for (int j = -1; j <= 1; j++)
        [loop] for (int i = -1; i <= 1; i++)
        {
            float2 at = c + float2(i, j);
            float h = SnowHash(at);
            float2 d = at + 0.12 + 0.76 * float2(h, SnowHash(at + 17.3)) - p;
            float q = dot(d, d);
            if (q < best) { second = best; best = q; id = h; } else second = min(second, q);
        }
    return float3(sqrt(best), sqrt(second), id);
}

// the moving body's thickness: a steep head, a thinner train behind it
float SlideBody(float q, float loose)
{
    float rest = 0.50 * smoothstep(0, 0.10, q) * (1 - smoothstep(0.985, 1, q));
    float flow = 1.10 * sqrt(smoothstep(0, 0.24, q)) * lerp(1, 0.56, smoothstep(0.18, 0.50, q)) * (1 - smoothstep(0.66, 1, q));
    return lerp(rest, flow, loose);
}

// how far the toe runs ahead or hangs back along the roof
float SlideLobes(float s, int k, float u)
{
    return ((SnowNoise(float2(s * 0.8, k * 13 + 2)) - 0.5) * 1.3 + (SnowNoise(float2(s * 2.6, k * 13 + 5)) - 0.5) * 0.55) * smoothstep(0.08, 0.75, u);
}

struct SlideSnow { float depth, crack, speed, bare; };

SlideSnow SlideAt(float s, float r)
{
    SlideSnow o;
    int k = s < 0.5 * (_SlideLane.y + _SlideLane.z) ? 0 : 1;
    float u = k == 0 ? _SlideU.x : _SlideU.y;
    float s0 = k == 0 ? _SlideLane.x : _SlideLane.z, s1 = k == 0 ? _SlideLane.y : _SlideLane.w;
    float lumps = SnowNoise(float2(s, r) * 1.7) * 0.6 + SnowNoise(float2(s, r) * 4.3 + 9) * 0.4;
    // the drift's own snow, and the thin snow on the roof
    float hill = smoothstep(SLIDE_FOOT - 0.15, SLIDE_FOOT + 0.8, r);
    float bed = lerp(0.085 + 0.05 * lumps, 0.15 + 0.05 * lumps, hill);
    float full = 0.50 * smoothstep(SLIDE_FOOT, SLIDE_FOOT + 0.75, r) * (0.86 + 0.28 * lumps);
    full *= 1 - 0.45 * smoothstep(54.9, 55.6, r);
    // torn along ragged flanks
    float rag = (SnowNoise(float2(r * 1.9, k * 31 + 3)) - 0.5) * 0.55 + (SnowNoise(float2(r * 5.7, k * 31 + 8)) - 0.5) * 0.22;
    float lane = smoothstep(s0 - 0.10, s0 + 0.12, s + rag * 0.6) * (1 - smoothstep(s1 - 0.12, s1 + 0.10, s + rag * 0.6));
    float scar = SLIDE_SCAR + (SnowNoise(float2(s * 1.3, k * 7)) - 0.5) * 0.36 + (SnowNoise(float2(s * 4.9, k * 7 + 4)) - 0.5) * 0.14;
    float under = lane * (1 - smoothstep(scar - 0.05, scar + 0.05, r));
    float warn = SlideWarn(u);
    o.speed = 0; o.crack = 0; o.bare = 0;
    float depth = bed;
    float gone = _SlideMore.w - SLIDE_WARN;
    float over = 2.6;                                               // s: it is all off the roof
    if (u < over)
    {
        float D = SlideD(u) + 0.10, loose = smoothstep(0.08, 0.75, u);
        float toe = SlideToe(u) + SlideLobes(s, k, u), tail = min(SlideTail(u), scar);
        float q = (r - toe) / max(tail - toe, 0.2);
        // blocks of the sheet, riding down with it: big ones first, then they grind each other small
        // (12-26: only where the body is; outside it they come to nothing below)
        float2 m = float2(s, r + D);
        float3 big = float3(0, 1, 0.45), small = float3(0, 1, 0.5);
        [branch] if (under > 0 && q >= 0 && q <= 1) { big = SlideCells(m * float2(1.15, 1.35)); small = SlideCells(m * 3.1 + 40); }
        float edgeB = big.y - big.x, edgeS = small.y - small.x;
        float grind = smoothstep(0.35, 1.2, u);
        float inBody = step(0, q) * step(q, 1);
        float body = SlideBody(q, loose);
        float gapB = 1 - smoothstep(0.03, 0.05 + 0.24 * loose, edgeB), gapS = 1 - smoothstep(0.04, 0.26, edgeS);
        float heave = (big.z - 0.45) * 0.40 * loose * (1 - 0.45 * grind) + (small.z - 0.5) * 0.16 * grind;
        float boil = (SnowNoise(float2(s * 1.4, (r + D) * 1.2 - u * 2)) - 0.5) * 0.34 * loose;
        // its head is a rolling heap: no blocks stand out of its face
        float calm = lerp(1, smoothstep(0.02, 0.22, q), loose);
        float thick = body * (1 + (heave + boil) * calm) * (1 - 0.55 * gapB * calm * (1 - 0.8 * grind)) * (1 - 0.14 * gapS * calm * grind);
        // it slopes down to its flanks, as it does to its head
        thick *= lerp(1, sqrt(saturate((min(s - s0, s1 - s) + rag * 0.6 + 0.05) / 1.3)), loose);
        // what it leaves: scraped along its way
        float streak = SnowNoise(float2(s * 6, r * 0.8)) * 0.6 + SnowNoise(float2(s * 3.1, r * 1.7)) * 0.4;
        float passed = saturate((r - toe) * 2);
        float left = lerp(bed, 0.090 + 0.030 * streak, passed);
        // before the slide's toe the roof keeps its snow; the drift outside the torn sheet keeps its own
        float lies = lerp(bed + full, left + max(thick, 0) * inBody, under);
        depth = lies;
        o.speed = SlideV(u - 0.1 * q) * inBody * under * step(0.02, body);
        o.crack = under * inBody * saturate(gapB * (1 - 0.5 * grind) + gapS * 0.5 * grind) * step(0.03, body);
        o.bare = under * (1 - smoothstep(0.02, 0.2, thick * inBody)) * passed;
    }
    else
    {
        // blown in again from the crest down
        float back = smoothstep(0, 1, saturate((u - over) / (gone - over - 0.3) * 1.7 - saturate((SLIDE_SCAR - r) / 4.7) * 0.7));
        float pocks = 0.75 + 0.5 * SnowNoise(float2(s, r) * 2.9 + 3);
        float lies = full * lerp(saturate(back * pocks * 1.15), 1, back);
        o.bare = under * (1 - back);
        float streak = SnowNoise(float2(s * 6, r * 0.8)) * 0.6 + SnowNoise(float2(s * 3.1, r * 1.7)) * 0.4;
        depth = lerp(bed + full, lerp(0.090 + 0.030 * streak, bed, saturate((u - over) / 3)) + lies, under);
        if (warn > 0)
        {
            // it creeps, tears along the crest and shivers into sheets
            float D = 0.10 * warn * warn;
            float2 m = float2(s, r + D);
            float3 big = float3(0, 1, 0.5);
            [branch] if (under * hill > 0) big = SlideCells(m * float2(1.15, 1.35));
            float open = smoothstep(0.25, 1, warn);
            float run = saturate(warn * 1.6 - abs(s - 0.5 * (s0 + s1)) / (s1 - s0) * 1.1);   // the tear runs out from the middle
            float tear = exp(-pow((r - scar + 0.05 * run) / (0.028 + 0.055 * run), 2)) * run * lane;
            float gap = (1 - smoothstep(0.012, 0.02 + 0.075 * open, big.y - big.x)) * open * under * hill;
            depth -= (0.46 * tear + 0.20 * gap) * smoothstep(0.1, 0.4, depth);
            depth += (big.z - 0.5) * 0.10 * open * under * hill;
            o.crack = saturate(tear + gap * 0.8);
        }
    }
    o.depth = max(depth, 0.06);
    return o;
}

// the field as a texture: s across, r up
float2 SlideUV(float s, float r) { return float2((s - SLIDE_S0) / (SLIDE_S1 - SLIDE_S0), (r - SLIDE_R0) / (SLIDE_R1 - SLIDE_R0)); }
#endif
