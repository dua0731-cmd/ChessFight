// R1072 12-17 · the knight stables' bucking stalls straw as particles (KnightStablesStraw.cs): what the passes of
// KS_StrawBed.shader share - one strand from the buffer, bent down and splayed where a piece stands on it.
//
// The frame is the straw object's own space (the course content's: x along the bridge, y up, z across, metres).
// Each strand is 6 vertices of a fixed index mesh (2 pieces, 3 cross-sections of 2 sides): strand = vertex / 6.
#ifndef KS_STRAW_COMMON_INCLUDED
#define KS_STRAW_COMMON_INCLUDED

// One strand (KnightStablesStraw.Stride = 48 bytes).
struct KS_Strand
{
    float4 a;   // root xyz, length
    float4 b;   // direction xyz (unit), width at the root
    float4 c;   // arch (m), twist (rad over the strand), colour band v, shade (how deep in the litter it lies)
};

StructuredBuffer<KS_Strand> _Strands;
TEXTURE2D(_PressMap);   SAMPLER(sampler_PressMap);   // + pressed down (0 .. 1), - heaved up round a dent
float4 _PressRect;      // x0, z0, 1 / width, 1 / depth: object xz -> the map's uv
float4 _PressTexel;     // 1 / cells x, 1 / cells z, the cell's size (m)
float _FloorY;          // the collider's top: a pressed strand is laid down onto it
float _Splay;           // metres a strand is pushed out of a dent per unit of the dent's slope (1 / m)
float _Rim;             // metres the litter heaves up round a dent at full rim

#define KS_STRAW_BANDS 8.0

struct KS_StrawPoint
{
    float3 positionOS;
    float3 normalOS;
    float2 uv;
    float shade;
    float press;
};

float KS_Press(float2 uv)
{
    return SAMPLE_TEXTURE2D_LOD(_PressMap, sampler_PressMap, uv, 0).r;
}

KS_StrawPoint KS_StrawVertex(uint vid)
{
    uint sid = vid / 6;
    uint local = vid - sid * 6;
    uint k = local >> 1;
    float sd = (float)(local & 1);
    KS_Strand S = _Strands[sid];
    float t = k * 0.5;

    float3 d = S.b.xyz;
    float3 up = float3(0, 1, 0);
    float3 side = cross(up, d);
    float sl = length(side);
    side = sl > 1e-4 ? side / sl : float3(1, 0, 0);
    float3 n = cross(d, side);
    n = n.y < 0 ? -n : n;
    float tw = S.c.y * t;
    float3 across = side * cos(tw) + n * sin(tw);
    float3 c = S.a.xyz + d * (S.a.w * t) + up * (S.c.x * sin(3.14159265 * t));

    // The dent under this point: pressed (+) lays the strand down on the floor, the rim (-) heaves it up, and the
    // dent's slope pushes it out of the dent (the litter shoved aside by a foot).
    float2 uv = (c.xz - _PressRect.xy) * _PressRect.zw;
    float p = KS_Press(uv);
    float2 g = float2(KS_Press(uv + float2(_PressTexel.x, 0)) - KS_Press(uv - float2(_PressTexel.x, 0)),
                      KS_Press(uv + float2(0, _PressTexel.y)) - KS_Press(uv - float2(0, _PressTexel.y))) / (2.0 * _PressTexel.z);
    float2 push = -g * _Splay;
    float pl = length(push);
    push = pl > 0.06 ? push * (0.06 / pl) : push;
    c.xz += push * saturate(abs(p) * 2.0 + 0.25);
    float pressed = saturate(p);
    c.y = lerp(c.y, min(c.y, _FloorY + 0.004 + 0.006 * t), pressed);
    c.y += saturate(-p) * _Rim;

    float wdt = S.b.w * (1.0 - 0.45 * t);
    float3 face = cross(across, d);
    face = dot(face, up) < 0 ? -face : face;
    KS_StrawPoint o;
    o.positionOS = c + across * (wdt * (sd - 0.5));
    o.normalOS = normalize(lerp(normalize(face), up, 0.35));
    o.uv = float2(sd, S.c.z + (0.3 / KS_STRAW_BANDS) * t);
    o.shade = S.c.w;
    o.press = p;
    return o;
}

#endif
