// Royal alchemy lab (R1122): the hall's three quarters, silver in the west, gold in the east, green in the north (al_floor.py's
// quarters()): the light that rises from the floor's melt, and what glints in the quarters' own metals. Where two quarters meet the
// colour is a third that belongs to both - aqua between silver and green, lime gold between green and gold, champagne between silver
// and gold - in the light here as in the smoke (AlchemyMist.shader). Nothing while _AlchemyQuarters is 0
// (AlchemyQuarters in RoyalAlchemyLabDressing.Quarters.cs).
#ifndef CHESSFIGHT_ALCHEMY_ZONE_INCLUDED
#define CHESSFIGHT_ALCHEMY_ZONE_INCLUDED
float4x4 _AlchemyHall;
float _AlchemyQuarters;
float4 _AlchemyCharges[3];                 // the still's (AlchemyCharge.shader): s till it is out of the exit's spout, 1 full or 0 spent, a chance
float _AlchemyClock;                       // s of the device clock, 0 .. 240: whatever moves here is back where it was after 240 s

// How much of the west, the east and the north at a place (metres round the hall's middle).
half3 AlchemyAmounts(float2 p)
{
    half north = smoothstep(7.0, 26.0, p.y);
    half side = smoothstep(-29.0, -9.0, p.y) * (1 - north);
    return half3(smoothstep(5.0, 22.0, -p.x) * side, smoothstep(3.0, 19.0, p.x) * side, north);
}

half3 AlchemyMix(half3 a, half3 west, half3 east, half3 north, half3 westNorth, half3 eastNorth, half3 westEast)
{
    a /= a.x + a.y + a.z + 1e-4;
    return a.x * a.x * west + a.y * a.y * east + a.z * a.z * north + 2 * (a.x * a.z * westNorth + a.y * a.z * eastNorth + a.x * a.y * westEast);
}

half3 AlchemyHue(half3 a)
{
    return AlchemyMix(a, half3(.74, .86, 1.10), half3(1.22, .70, .14), half3(.07, .80, .38), half3(.34, .98, .92), half3(.72, .92, .15), half3(1.10, .84, .56));
}

half3 AlchemyZone(float3 positionWS, half3 normalWS)
{
    float3 p = mul(_AlchemyHall, float4(positionWS, 1)).xyz;
    half3 n = mul((float3x3)_AlchemyHall, normalWS);
    half3 a = AlchemyAmounts(p.xz);
    // strongest at the floor, the walls keep their own stone higher up; what looks to the melt takes the most
    half reach = .06 + .94 * exp(-max(0.0, p.y + 9.0) / 8.5);
    float3 to = float3((a.y - a.x) * 24.0, -9.0, 26.0 * a.z - 4.0 * (a.x + a.y)) - p;
    half facing = .5 + .5 * dot(n, normalize(to + float3(0, .01, 0)));
    half light = reach * (.25 + .75 * facing);
    // the niches behind the wall's face are lit from their own shelves (concept C): up to each arch, 6.2 m and 20.2 m
    float r = length(p.xz), h = p.y - (p.y > 19.9 ? 20.2 : 6.2);
    light += smoothstep(39.9, 41.2, r) * (1 - smoothstep(43.6, 44.2, r)) * step(-.3, h) * .55 * exp(-max(0.0, h) / 4.5);
    return AlchemyHue(a) * ((a.x + a.y + a.z) * light * _AlchemyQuarters);
}

// What the quarters' own metals do (al_mineral.py; `amount` is the material's _ClearCoatSmoothness, a number of URP's this Lit has no
// other use for): light runs along the veins (a smoothness over .9 is metal in a crack), and grains glint as the eye moves.
half3 AlchemyGlint(float2 uv, float3 positionWS, half3 viewWS, half smooth, half amount)
{
    float3 p = mul(_AlchemyHall, float4(positionWS, 1)).xyz;
    half3 a = AlchemyAmounts(p.xz);
    half there = a.x + a.y + a.z;
    half vein = smoothstep(.89, .95, smooth);
    // 6.2832 / 240 = .02618: whole turns in the clock's 240 s
    half run = .5 + .5 * sin(p.x * .55 + 1.7 * sin(p.z * .31) + p.y * .7 - _AlchemyClock * .02618 * 41);
    half run2 = .5 + .5 * sin(p.z * .47 + 1.9 * sin(p.x * .27) + _AlchemyClock * .02618 * 29);
    half k = vein * (.10 + 1.5 * run * run * run * run2);
    // grains: cells of the picture, always about three pixels wide, so that they glint near and far and never crawl
    float2 q = uv * 96;
    float wide = max(max(length(ddx(q)), length(ddy(q))) * 3.0, 1e-4);
    q /= exp2(max(0.0, ceil(log2(wide))));
    float2 c = floor(q), f = q - c;
    float3 hash = frac(float3(dot(c, float2(.1271, .3117)), dot(c, float2(.2695, .1833)), dot(c, float2(.4195, .2719))) * float3(43.7585, 22.5781, 19.6423));
    hash = frac(hash * (hash.yzx + 33.33) * 7.13);
    half spot = saturate(1 - length(f - .3 - .4 * hash.xy) * 3.2);
    half turn = frac(hash.x * 7.0 + dot(viewWS, hash * 34.0 - 17.0) + _AlchemyClock * (floor(hash.y * 5.0) - 2.0) * 12.0 / 240.0);
    half glint = spot * step(.86, hash.z) * smoothstep(.93, 1.0, 1 - abs(2 * turn - 1));
    return AlchemyHue(a) * (there * (k + glint * 5.0) * amount * _AlchemyQuarters);
}
#endif
