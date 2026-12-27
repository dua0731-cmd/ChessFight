// R1191 (the grand stair hall, whose sun comes in low through the great windows): how brightly a polished floor may
// shine. Where the sun or a lamp mirrors in wide polished stone, the light sent back is many times the stone's own: the
// screen burns white (gilding: a neon yellow, the colour of the arrows that show the way) over a patch as wide as a
// pawn's run, and takes the pattern on the floor with it. Here the light levels off near a limit that goes by the
// stone's own brightness, so a dark square beside a light one, a vein and an inlay stay as readable there as beside it.
//   light  the lit colour; own  the stone's colour there;
//   glare  the most it shines, times its own brightness; sheen  what it may shine over that, whatever its colour (a
//          black stone's own brightness is next to nothing).
// Below 0.7 of the limit nothing changes; at a glare of 100 nothing ever does.
// The three channels go down together. Cut one by one, each at its own limit, they turned a white marble yellow wherever
// the sun fell on it and the sky's blue in it green. The light leans to the stone's own colour the more is held back.
#ifndef CF_GLARE_INCLUDED
#define CF_GLARE_INCLUDED

// The same light, no brighter and no dimmer, leant towards the stone's own colour by `lean` (0 to 1). Gilding let into a
// floor needs it: seen at a slant it mirrors the pale walls, and lay there like brown paper beside the hall's other gold.
half3 CFOwnHue(half3 light, half3 own, half lean)
{
    half most = max(light.r, max(light.g, light.b));
    half stone = max(own.r, max(own.g, own.b));
    return lerp(light, own * (most / max(stone, 0.001)), lean);
}

half3 CFGlare(half3 light, half3 own, half glare, half sheen)
{
    half most = max(light.r, max(light.g, light.b));
    half stone = max(own.r, max(own.g, own.b));
    half bright = most / max(stone * glare + sheen, 0.001);
    half level = min(bright, 0.7) + 0.3 * (1 - exp(-max(bright - 0.7, 0) / 0.3));
    half kept = level / max(bright, 0.001);
    return CFOwnHue(light, own, 0.5 * (1 - kept)) * kept;
}

#endif
