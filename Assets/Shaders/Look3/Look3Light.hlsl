// The palace's look, "one step more real" (JY, 2026-12-27): light baked from the approved picture's own scene.
// What a surface gets: the sky, the lamps and every bounce (RGB, baked), the sun through the glass roof (baked, with its
// true soft edge), the shadows of whatever moves (live), the glow of hazards (live), and a reflection.
#ifndef LOOK3_LIGHT_INCLUDED
#define LOOK3_LIGHT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// Where the hall's rooms are, one after the other (Look3Rooms.cs): the same for all its materials, so it lies on the card once and is not
// sent along with every draw (arrays among a material's own numbers would also keep the shaders out of the batcher).
#define LOOK3_ROOMS 8
CBUFFER_START(Look3RoomBoxes)
float4 _RoomAt[LOOK3_ROOMS], _RoomLow[LOOK3_ROOMS], _RoomHigh[LOOK3_ROOMS];
float4 _RoomCount;
CBUFFER_END

// How the baked light is lit now, without baking it anew (JY, 2026-12-28; GrandStairHallLight.cs). The sun lies apart from all the rest in the light
// pictures, so each may have another strength and colour. All are differences: nothing told is the light as it was baked.
float4 _Look3SunMore;    // rgb: the sun times 1 + this; w: how much of the colour that red cloth and warm stone throw into the shade is taken out
float4 _Look3ShadeMore;  // rgb: the sky, the lamps and every bounce times 1 + this; w: how far it is evened out (0 as baked, 1 the same everywhere)
float4 _Look3RoomMore;   // rgb: what the reflections show of the room times 1 + this
float4 _Look3Air;        // rgb: added to the haze's colour; w: to its thickness per metre
float4 _Look3Calm;       // the last corridor, with a window at every step, has sun enough: from there along the hall (m), 1 / over how many metres, how much of what the sun is more goes

// The blue of the shade (dy, 2027-01-01; GrandStairHallLight.cs). It is not laid over the picture: of the baked light it is the sky's share alone that
// turns blue, as bright as it was, and only on what has no colour of its own.
float4 _Look3Blue;       // rgb: the sky's share times 1 + this; w: how much of it the reflections of shaded stone take
float4 _Look3BlueWay;    // x: how much of it the light takes that sunlit stone throws back; y, z: between these brightnesses of the shade, w: this much of it goes
// The air between here and far away: nothing near by, then more and more.
float4 _Look3Far;        // x: metres without it; y: 1 / over how many metres it comes; z: the most of it; w: how much of its own light what lies behind it keeps
float4 _Look3FarColour;  // rgb: its light; w: how much of their own colour far things lose

#define LOOK3_LUM half3(0.2126, 0.7152, 0.0722)

// What the sun is multiplied by, z metres along the hall.
half3 Look3SunTimes(float z) { return 1 + _Look3SunMore.rgb * (1 - _Look3Calm.z * smoothstep(0, 1, (z - _Look3Calm.x) * _Look3Calm.y)); }

TEXTURE2D(_LightPicture); SAMPLER(sampler_LightPicture);
TEXTURE2D(_SunPicture);   SAMPLER(sampler_SunPicture);
TEXTURECUBE(_Room0); TEXTURECUBE(_Room1); TEXTURECUBE(_Room2); TEXTURECUBE(_Room3); TEXTURECUBE(_Room4); TEXTURECUBE(_Room5); TEXTURECUBE(_Room6); TEXTURECUBE(_Room7);
SAMPLER(sampler_Room0);

struct Look3Baked
{
    half3 around;   // sky, lamps and bounce: times albedo it is the light that leaves the surface
    half sun;       // how much sun arrives, N.L and shadow together
    half open;      // 1 in the open, 0 in a deep corner (30 cm)
    half sky;       // how much of around is the sky's own light (1), and not what sunlit stone throws back (0)
};

// The light pictures keep three smaller sizes only: smaller still, one stone's light would run into the next one's.
half4 Look3Picture(TEXTURE2D_PARAM(tex, smp), float2 uv)
{
    float lod = min(tex.CalculateLevelOfDetailUnclamped(smp, uv), 2.0);
    return SAMPLE_TEXTURE2D_LOD(tex, smp, uv, max(lod, 0));
}

// The shade as the hall is lit now (see _Look3ShadeMore).
half3 Look3Relit(half3 around)
{
    around = lerp(around, dot(around, half3(0.2126, 0.7152, 0.0722)), _Look3SunMore.w);
    return around * ((1 + _Look3ShadeMore.rgb) * pow(max(dot(around, 0.3333), 0.03), -_Look3ShadeMore.w));
}

// The sky's share of the shade. The bake still tells it by its cast: bluish where the sky lights the stone, yellowish and reddish where sunlit stone and
// carpets do. What came blue out of the bake takes less, or it would look painted.
half Look3SkyShare(half3 baked)
{
    half cast = (baked.b - baked.r) / max(dot(baked, LOOK3_LUM), 0.02);
    return saturate(0.5 + 3.5 * cast) * (1 - 0.55 * smoothstep(0.12, 0.40, cast));
}

// 1 for white, grey and black; 0 for what has a colour of its own (cloth, wood, gold, flowers), which keeps it.
half Look3Plain(half3 albedo)
{
    half high = max(albedo.r, max(albedo.g, albedo.b)), low = min(albedo.r, min(albedo.g, albedo.b));
    return saturate(1.25 - 2.5 * (high - low) / max(high, 0.02));
}

// The shade with the sky's share of it blue. plain: Look3Plain; sun: how much sun lies there, which stays white.
half3 Look3BlueShade(half3 around, half sky, half plain, half sun)
{
    half share = plain * (1 - 0.8 * saturate(2 * sun)) * lerp(_Look3BlueWay.x, 1, sky) * (1 - _Look3BlueWay.w * smoothstep(_Look3BlueWay.y, _Look3BlueWay.z, dot(around, LOOK3_LUM)));
    return around * (1 + _Look3Blue.rgb * share);
}

// Where a warning glows on the floor (Look3Contact.cs) the stone keeps its own white: orange light on the blue of the shade would be pink.
#define LOOK3_WARNED 6
float4 _Look3WarnAt[LOOK3_WARNED];    // its middle, and how far its light reaches (m)
float _Look3WarnCount;

// 1 where no warning glows, 0 in the middle of one. up: how far the surface looks up, for they lie on floors only.
half Look3Unwarned(float3 positionWS, half up)
{
    float most = 0;
    int count = min((int)_Look3WarnCount, LOOK3_WARNED);
    [loop] for (int i = 0; i < count; i++)
    {
        float3 d = positionWS - _Look3WarnAt[i].xyz;
        most = max(most, abs(d.y) < 1 ? saturate(1 - (length(d.xz) - _Look3WarnAt[i].w) / 0.7) : 0);
    }
    return 1 - most * saturate(4 * up - 2);
}

// What a polished thing shows of the room: its shaded stone is blue too, its sunlit stone is not.
half3 Look3BlueRoom(half3 seen, half plain)
{
    return seen * (1 + _Look3Blue.rgb * (_Look3Blue.w * plain * (1 - smoothstep(0.9, 2.2, dot(seen, LOOK3_LUM)))));
}

Look3Baked Look3Bake(float2 place, half4 corner, half cornerOpen, half inPicture)
{
    Look3Baked b;
    UNITY_BRANCH if (inPicture > 0.5)
    {
        b.around = Look3Picture(TEXTURE2D_ARGS(_LightPicture, sampler_LightPicture), place).rgb;
        half2 m = Look3Picture(TEXTURE2D_ARGS(_SunPicture, sampler_SunPicture), place).rg;
        b.sun = m.r * m.r;
        b.open = m.g;
        b.around *= cornerOpen; b.sun *= cornerOpen; b.open *= cornerOpen;      // 1 but on the rounded rim of a slab, down in the joint
    }
    else
    {
        b.around = corner.rgb;
        b.sun = corner.a;
        b.open = cornerOpen;
    }
    b.sky = Look3SkyShare(b.around);
    b.around = Look3Relit(b.around);
    return b;
}

// Live shadows of what is near the surface: residents and moving things. The roof's own simple stand-ins are in the same
// shadow map for the residents' sake; their hard edges are left out here, the baked sun already has them, soft as they are.
half Look3Near(float3 positionWS)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    half cascade = ComputeCascadeIndex(positionWS);
    float4 at = TransformWorldToShadowCoord(positionWS);
    half shade = MainLightRealtimeShadow(at);
    half fade = GetMainLightShadowFade(positionWS);
    UNITY_BRANCH if (shade < 0.999 && fade < 0.999 && cascade < 4)
    {
        float4x4 m = _MainLightWorldToShadow[(int)cascade];
        float metres = 1.0 / max(length(m[2].xyz), 1e-6);
        float2 t = _MainLightShadowmapSize.xy * 1.5;
        float near = 0;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float2 o = float2((k & 1) ? t.x : -t.x, (k & 2) ? t.y : -t.y);
            float4 d = GATHER_TEXTURE2D(_MainLightShadowmapTexture, sampler_PointClamp, at.xy + o);
#if UNITY_REVERSED_Z
            float4 gap = (d - at.z) * metres;
#else
            float4 gap = (at.z - d) * metres;
#endif
            near = max(near, max(max(gap.x > 0 && gap.x < 9.0, gap.y > 0 && gap.y < 9.0), max(gap.z > 0 && gap.z < 9.0, gap.w > 0 && gap.w < 9.0)));
        }
        return lerp(1.0, shade, near * (1.0 - fade));
    }
#endif
    return 1.0;
}

// Whoever stands, rolls or lies there keeps the room's light off the stone it touches (Look3Contact.cs): the nearest residents and rolling
// things, each a long ball. at: its middle, 1 / half length squared; axis: its way, 1 / radius squared. Gives what is left of the light.
#define LOOK3_WHO 16
float4 _Look3WhoAt[LOOK3_WHO], _Look3WhoAxis[LOOK3_WHO];
float _Look3WhoCount;

half Look3Contact(float3 positionWS, float3 normalWS)
{
    float open = 1;
    int count = min((int)_Look3WhoCount, LOOK3_WHO);
    [loop] for (int i = 0; i < count; i++)
    {
        float3 d = _Look3WhoAt[i].xyz - positionWS, a = _Look3WhoAxis[i].xyz;
        float far = dot(d, d);
        if (far > 16) continue;                                                  // past 4 m there is nothing left to see
        float kl = _Look3WhoAt[i].w, kr = _Look3WhoAxis[i].w;
        // measured in lengths and radii it is a ball of one, and the surface's normal turns with the measure
        float t = dot(d, a), h2 = max(t * t * kl + (far - t * t) * kr, 1), s = dot(normalWS, a);
        float up = dot(normalWS, d) / sqrt(max(s * s / kl + (1 - s * s) / kr, 1e-6));   // how high over the surface its middle is
        // the share of the light it keeps off (a ball over a plane, and its fit where the ball reaches below the plane)
        float share = up >= 1 ? up / (h2 * sqrt(h2)) : pow(saturate(0.5 * (up + 1) / h2), 1.5);
        open *= 1 - 0.92 * share;
    }
    return open;
}

// ---- reflections: pictures of the rooms along the hall, each fitted to its room's box. lo.w: the floor that what is higher stands on
// (the box itself goes down to the foyer beside the stair; with that for a floor, a crown over the landing showed the red stairs)
float3 Look3BoxWay(float3 p, float3 r, float4 at, float4 lo, float4 hi)
{
    float ground = lerp(lo.y, lo.w, saturate((p.y - lo.w) * 20));
    float3 k = (float3(r.x > 0 ? hi.x : lo.x, r.y > 0 ? hi.y : ground, r.z > 0 ? hi.z : lo.z) - p) / (abs(r) < 1e-4 ? 1e-4 : r);
    float d = max(min(min(k.x, k.y), k.z), 0.01);
    return p + r * d - at.xyz;
}

half3 Look3RoomPicture(int k, float3 way, half lod)
{
    [branch] switch (k)
    {
        case 0: return SAMPLE_TEXTURECUBE_LOD(_Room0, sampler_Room0, way, lod).rgb;
        case 1: return SAMPLE_TEXTURECUBE_LOD(_Room1, sampler_Room0, way, lod).rgb;
        case 2: return SAMPLE_TEXTURECUBE_LOD(_Room2, sampler_Room0, way, lod).rgb;
        case 3: return SAMPLE_TEXTURECUBE_LOD(_Room3, sampler_Room0, way, lod).rgb;
        case 4: return SAMPLE_TEXTURECUBE_LOD(_Room4, sampler_Room0, way, lod).rgb;
        case 5: return SAMPLE_TEXTURECUBE_LOD(_Room5, sampler_Room0, way, lod).rgb;
        case 6: return SAMPLE_TEXTURECUBE_LOD(_Room6, sampler_Room0, way, lod).rgb;
        default: return SAMPLE_TEXTURECUBE_LOD(_Room7, sampler_Room0, way, lod).rgb;
    }
}

half3 Look3Room(float3 p, float3 r, half rough)
{
    // the two rooms this point lies between, along the hall
    int a = 0, last = clamp((int)_RoomCount.x, 1, LOOK3_ROOMS) - 1;
    [unroll] for (int k = 1; k < LOOK3_ROOMS; k++) if (k <= last && p.z > _RoomAt[k].z) a = k;
    int b = min(a + 1, last);
    float w = b > a ? smoothstep(0.25, 0.75, saturate((p.z - _RoomAt[a].z) / max(_RoomAt[b].z - _RoomAt[a].z, 0.01))) : 0;
    half lod = rough * (1.7 - 0.7 * rough) * 6.0;
    half3 c = 0;
    UNITY_BRANCH if (w < 0.995) c += (1 - w) * Look3RoomPicture(a, Look3BoxWay(p, r, _RoomAt[a], _RoomLow[a], _RoomHigh[a]), lod);
    UNITY_BRANCH if (w > 0.005) c += w * Look3RoomPicture(b, Look3BoxWay(p, r, _RoomAt[b], _RoomLow[b], _RoomHigh[b]), lod);
    return c * (1 + _Look3RoomMore.rgb);
}

// The hall's haze alone: for the sky behind the glass.
half3 Look3HazedSky(half3 c, float far, half haze, half3 colour)
{
    half clear = exp(-(haze + _Look3Air.w) * far);
    return c * clear + (colour + _Look3Air.rgb) * (1 - clear);
}

// How much of the far air lies before what is so many metres away.
half Look3Away(float far)
{
    float w = max(far - _Look3Far.x, 0) * _Look3Far.y;
    return _Look3Far.z * (1 - exp(-w * w));
}

half3 Look3Hazed(half3 c, float far, half haze, half3 colour, half air = 1)
{
    c = Look3HazedSky(c, far, haze, colour);
    half away = Look3Away(far) * air;
    c = lerp(c, dot(c, LOOK3_LUM), away * _Look3FarColour.w);
    return c * (1 - away * (1 - _Look3Far.w)) + _Look3FarColour.rgb * away;
}

// What stands near by in the hall, in half metre cubes of the light that leaves it (look3/field.py), softer the farther it is and the
// rougher the mirror. rgb seen, a = what is left open. Past reach (m) the round picture of the room is the better answer (measured
// against the approved picture: farther on, the cubes swallow what only passes over the stairs). how: the middling distance.
half4 Look3Standing(TEXTURE3D_PARAM(field, smp), float3 p, float3 r, half rough, float4 low, float3 cells, float reach, float grow, out float how)
{
    float3 size = cells * low.w;
    float t = 0.30, cone = max(rough * rough * 1.6, 0.01), sum = 0;
    half3 c = 0;
    half left = 1;
    [loop] for (int i = 0; i < 28; i++)
    {
        float3 q = (p + r * t - low.xyz) / size;
        if (any(q < 0) || any(q > 1) || left < 0.03 || t > reach) break;
        float hop = max(low.w * 0.72, t * grow), wide = max(hop, 2 * cone * t);
        half4 s = SAMPLE_TEXTURE3D_LOD(field, smp, q, max(log2(wide / low.w), 0));
        half a = (1 - pow(saturate(1 - s.a), hop / (low.w * 0.55))) * saturate(3 - 3 * t / reach);
        c += left * a * s.rgb * s.rgb * 4;
        sum += left * a * t;
        left *= 1 - a;
        t += hop;
    }
    how = sum + left * 45;
    return half4(c * (1 + _Look3RoomMore.rgb), left);
}

// The joint between two polished slabs, reckoned instead of drawn, so that it stays a clean line however far away it is.
// d: metres to the joint on each of the slab's four sides. x: the dark middle, y: with the rounded edges beside it (shares of the pixel)
half2 Look3Joint(float4 d)
{
    float4 w = max(fwidth(d), 1e-5);
    float4 a = saturate((min(d + w * 0.5, 0.003) - max(d - w * 0.5, -0.003)) / w), b = saturate((min(d + w * 0.5, 0.0068) - max(d - w * 0.5, -0.0068)) / w);
    return half2(1 - (1 - a.x) * (1 - a.y) * (1 - a.z) * (1 - a.w), 1 - (1 - b.x) * (1 - b.y) * (1 - b.z) * (1 - b.w));
}

float3 Look3Oct(float2 e)
{
    e = e * 2 - 1;
    float3 n = float3(e, 1 - abs(e.x) - abs(e.y));
    if (n.z < 0) n.xy = (1 - abs(n.yx)) * (n.xy >= 0 ? 1.0 : -1.0);
    return normalize(n);
}

// Karis' fit of the split sum, and what a rough metal gives back by mirroring in itself again (as the picture's renderer does)
half3 Look3EnvBrdf(half3 f0, half rough, half nv)
{
    half4 r = rough * half4(-1, -0.0275, -0.572, 0.022) + half4(1, 0.0425, 1.04, -0.04);
    half a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
    half2 ab = half2(-1.04, 1.04) * a + r.zw;
    return (f0 * ab.x + ab.y) * (1 + f0 * (1 / max(ab.x + ab.y, 0.05) - 1));
}

half Look3Shine(half3 n, half3 v, half3 l, half rough)
{
    half3 h = normalize(v + l);
    half nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
    half a = max(rough * rough, 0.003), a2 = a * a;
    half d = nh * nh * (a2 - 1) + 1.00001;
    return a2 / (max(0.1, lh * lh) * (a * 4 + 2) * d * d);
}

// ---- the glass roof: the game's sky as the approved picture showed it (brightness, colour: measured against it)
#define LOOK3_SKY 3.2
#define LOOK3_SKY_COLOUR 0.74
TEXTURE2D(_Panorama); SAMPLER(sampler_Panorama);

// Unity (x, y, z) is Blender (x, z, y); then Blender's environment mapping, as in GfxSky. The land below is left out: from a
// window there is only bright haze down there.
half3 Look3Sky(float3 way, half bright, half colour)
{
    float low = saturate((0.05 - way.y) / 0.13);
    way.y = max(way.y, 0.035);
    float2 uv = float2(0.5 - atan2(way.z, way.x) / (2.0 * PI), atan2(way.y, length(way.xz)) / PI + 0.5);
    half3 sky = SAMPLE_TEXTURE2D_LOD(_Panorama, sampler_Panorama, uv, 0).rgb * bright;
    sky = lerp(dot(sky, half3(0.2126, 0.7152, 0.0722)).xxx, sky, colour);
    return lerp(sky, half3(0.86, 0.92, 1.0) * 1.05, low * 0.85);
}

// How much a pane mirrors. solid: the dome of the picture is seen from inside the glass, so past 44 degrees it mirrors all.
half Look3PaneMirror(half nv, half solid)
{
    half thin = 0.04 + 0.96 * pow(1 - nv, 5);
    thin = 2 * thin / (1 + thin);
    half t2 = 1.45 * 1.45 * (1 - nv * nv), ct = sqrt(saturate(1 - t2));
    half rs = (1.45 * nv - ct) / (1.45 * nv + ct), rp = (nv - 1.45 * ct) / (nv + 1.45 * ct + 1e-4);
    return lerp(thin, t2 >= 1 ? 1 : saturate(0.5 * (rs * rs + rp * rp)), solid);
}

// ---- the picture's own film curve (Khronos PBR neutral), then undone for the game's: what reaches the screen is the picture's
half3 Look3Film(half3 c)
{
    half x = min(c.r, min(c.g, c.b));
    half o = x < 0.08 ? x - 6.25 * x * x : 0.04;
    c -= o;
    half peak = max(c.r, max(c.g, c.b));
    if (peak < 0.76) return c;
    half to = 1 - 0.0576 / (peak + 0.24 - 0.76);
    c *= to / peak;
    half g = 1 - 1 / (0.15 * (peak - to) + 1);
    return lerp(c, to.xxx, g);
}

// URP's Neutral curve, backwards (its numbers: a .2 b .29 c .24 d .272 e .02 f .3, white 5.3)
half3 Look3Unfilm(half3 y)
{
    const float a = 0.2, b = 0.29, c = 0.24, d = 0.272, e = 0.02, f = 0.3, white = 5.3;
    const float w = 1.0 / (((white * (a * white + c * b) + d * e) / (white * (a * white + b) + d * f)) - e / f);
    float3 t = min(y, 0.985) / w + e / f;
    float3 A = a * (1 - t), B = b * (c - t), C = d * (e - t * f);
    float3 x = (-B + sqrt(max(B * B - 4 * A * C, 0))) / max(2 * A, 1e-5);
    return x / w;
}

// Two lights sharing a pixel, mixed as the eye will see them (after the curve), given back as light.
half3 Look3Mix(half3 a, half3 b, half w, half exposure)
{
    half3 y = lerp(Look3Film(max(a, 0) * exposure), Look3Film(max(b, 0) * exposure), w);
    half peak = max(y.r, max(y.g, y.b));
    if (peak > 0.76) y *= (0.0576 / max(1.0 - min(peak, 0.985), 0.001) + 0.52) / peak;
    half low = min(y.r, min(y.g, y.b));
    return (y + (low < 0.04 ? sqrt(max(low, 0) / 6.25) - low : 0.04)) / exposure;
}

// ---- the grade of the place the camera is in (Look3Ends.cs): 2^exposure, contrast, saturation; w 1 when it does anything. Seen from the room
// before or behind it, that room's grade is taken back and the hall gets its own (_Look3Hall, w 1 when the two are not the same), so that it
// stays as it is; in the hall they are the same and this costs nothing.
float4 _Look3Grade, _Look3Hall;

float3 Look3Graded(float3 c, float3 g)                  // as URP does it: exposure, contrast (in log, round its middle grey), saturation
{
    c = max(LogCToLinear((LinearToLogC(max(c, 0) * g.x) - 0.4135884) * g.y + 0.4135884), 0);
    return max(lerp(Luminance(c).xxx, c, g.z), 0);
}

float3 Look3Ungraded(float3 c, float3 g)
{
    c = max(lerp(Luminance(c).xxx, c, 1 / g.z), 0);
    return max(LogCToLinear((LinearToLogC(c) - 0.4135884) / g.y + 0.4135884), 0) / g.x;
}

// ---- what stands outside the hall's two doorways while the hall's light is in: that light is many times a room's of the game, and without
// a grade: a neighbour is washed out in it. It gets its own light and grade back.
float4 _Look3Ends;                                      // the hall's share of the light; how many times too bright it makes the room before, the room behind; metres of the change
float4 _Look3Doors;                                     // where the doorways are along the hall; the first one's half width and height
float4 _Look3Own;                                       // the neighbours' grade; how far the hall's own end wall reaches beyond the first doorway

// metres beyond a doorway; none in the hall and on its own wall round the first doorway
float Look3Outside(float3 p)
{
    float before = _Look3Doors.x - p.z;
    if (before < _Look3Own.w && (abs(p.x) > _Look3Doors.z || p.y > _Look3Doors.w)) before = 0;
    return max(before, p.z - _Look3Doors.y);
}

// 1 in the hall, 0 a metre beyond its doorways (z metres along it): what stands there is not in the hall's own air and shade.
half Look3Within(float z) { return 1 - saturate(max(_Look3Doors.x - z, z - _Look3Doors.y)); }

float3 Look3Neighbour(float3 c, float3 p)
{
    float out_ = Look3Outside(p);
    if (out_ <= 0 || _Look3Ends.x <= 0) return c;
    float3 own = Look3Graded(c / (1 + (p.z < _Look3Doors.x ? _Look3Ends.y : _Look3Ends.z) * _Look3Ends.x), _Look3Own.xyz);
    if (_Look3Grade.w > 0.5) own = Look3Ungraded(own, _Look3Grade.xyz);
    return lerp(c, own, smoothstep(0, _Look3Ends.w, out_) * saturate(_Look3Ends.x * 8));
}

// The game's curve forwards, and the picture's backwards: from a colour already in the frame to the light it stands for.
float3 Look3Unscreen(float3 x, float exposure)
{
    const float a = 0.2, b = 0.29, c = 0.24, d = 0.272, e = 0.02, f = 0.3, white = 5.3;
    const float w = 1.0 / (((white * (a * white + c * b) + d * e) / (white * (a * white + b) + d * f)) - e / f);
    if (_Look3Hall.w > 0.5) x = Look3Ungraded(Look3Graded(x, _Look3Grade.xyz), _Look3Hall.xyz);
    x = max(x, 0) * w;
    float3 y = saturate((((x * (a * x + c * b) + d * e) / (x * (a * x + b) + d * f)) - e / f) * w);
    float peak = max(y.r, max(y.g, y.b));
    if (peak > 0.76) y *= (0.0576 / max(1.0 - min(peak, 0.985), 0.001) + 0.52) / peak;
    float low = min(y.r, min(y.g, y.b));
    return (y + (low < 0.04 ? sqrt(max(low, 0) / 6.25) - low : 0.04)) / exposure;
}

half3 Look3Screen(half3 c, half exposure, half curve)
{
    float3 light = Look3Unfilm(Look3Film(max(c, 0) * exposure));
    UNITY_BRANCH if (_Look3Hall.w > 0.5) light = Look3Ungraded(Look3Graded(light, _Look3Hall.xyz), _Look3Grade.xyz);
    return lerp(c * exposure, light, curve);
}
#endif
