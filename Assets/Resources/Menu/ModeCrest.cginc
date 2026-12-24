// R1143 (the user 2026-12-23, over the mode screen's two cards: "쉐이더를 좀 더 그래픽 좋게 해봐"): the light on a mode's crest.
// Shared by ModeCrest.shader and by the preview page beside the crest's source (ArtSource/Lobby/ModeLogo/preview_crest.py),
// which reads this file as GLSL: float literals only, no implicit casts, CREST_TEX / CREST_LOD for the pictures.
// The relief comes from ArtSource/Lobby/ModeLogo/bake_crest.py. Lengths are in crest widths unless said otherwise; y is up.

#define PI 3.14159265
#define DEEP 0.125          // the height map's white, in crest widths
// How much of each effect there is; 1.0 is R1143's first look (the user, the same day, over that: "쉐이더나 이런 부분을 약간만 다운그래이드").
#define WALL 0.60           // the light on the wall behind
#define RAYS 0.45           // its rays
#define BOARD 0.45          // the chessboard in the wall
#define DUST 0.45           // the motes
#define SPILL 0.50          // the bloom round what is bright
#define SHINE 0.82          // what the metal mirrors, and its highlights
#define DIAL 0.65           // the brushed fans of the dial
#define GLEAM 0.50          // the gleam that crosses the metal, and the glints

float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(Hash1(i), Hash1(i + 1.0), f); }
float Bell(float x, float w) { x /= w; return exp(-x * x); }
// Noise round a circle of `n` steps, without a seam.
float Around(float turns, float n, float seed)
{
    float x = turns * n, i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(Hash1(fmod(i, n) + seed), Hash1(fmod(i + 1.0, n) + seed), f);
}

// The room the metal mirrors: a dark hall, a large window high on the light's side, a narrow one across from it, a warm floor.
float3 Room(float3 r, float rough, float3 light, float3 key, float3 sky, float3 ground)
{
    float soft = 0.05 + rough * 0.9;
    float3 c = lerp(ground, sky, smoothstep(-0.55, 0.75, r.y));
    c *= 1.0 - (0.82 - rough * 0.5) * Bell(r.y - 0.02 - light.y * 0.12, 0.15 + rough * 0.4);      // the dark line where wall meets floor
    float2 a = r.xy - light.xy * 1.15;
    float window = smoothstep(0.40 + soft, 0.40 - soft, abs(a.x + a.y * 0.25)) * smoothstep(0.30 + soft, 0.30 - soft, abs(a.y - a.x * 0.2));
    window *= 1.0 - 0.5 * Bell(a.x + a.y * 0.25, 0.035) * saturate(1.0 - rough * 4.0);            // its mullion
    float strip = smoothstep(0.10 + soft, 0.10 - soft * 0.5, abs(r.x + light.x * 1.45)) * smoothstep(-0.75, -0.1, r.y) * smoothstep(0.95, 0.4, r.y);
    float low = smoothstep(0.16 + soft, 0.0, abs(r.y + 0.78));
    return c + (key * (window * 2.9 + strip * 1.5) + ground * low * 2.2) * SHINE;
}

float Spec(float3 n, float3 h, float rough)
{
    float a = max(rough * rough, 0.004), d = saturate(dot(n, h));
    float k = d * d * (a * a - 1.0) + 1.0;
    return a * a / (PI * k * k) * 0.25;
}

// How much of the light reaches a place, over the crest's own relief.
float Reach(float2 uv, float h, float3 light, float jitter)
{
    float len = max(length(light.xy), 0.05);
    float2 step_ = light.xy / len * 0.0085;
    float rise = light.z / len * 0.0085 * 0.62, dark = 0.0;
    for (int i = 0; i < 12; i++)
    {
        float k = float(i) + 0.4 + jitter;
        float there = CREST_LOD(_Relief, uv + step_ * k, 0.5).z * DEEP;
        dark = max(dark, saturate((there - h * DEEP - rise * k - 0.0025) / (0.006 + 0.0016 * k)));
    }
    return 1.0 - dark;
}

// Light added to the page behind: rays from behind the crest, a faint board, dust in the light.
float3 Behind(float2 q, float px, float time, float on, float over, float3 warm, float3 key, float sword)
{
    float r = length(q), turns = atan2(q.y, q.x) / (2.0 * PI) + 0.5;
    float fall = exp(-r * r * 2.6);
    float a = Around(frac(turns + time * 0.006), 26.0, 3.0), b = Around(frac(turns - time * 0.0045), 17.0, 11.0), c = Around(frac(turns + time * 0.002), 61.0, 29.0);
    float rays = pow(saturate(a * 0.62 + b * 0.55 - 0.16), 2.6) * (0.65 + 0.6 * c);
    float power = lerp(0.62, 1.0, on) + 0.35 * over;
    float3 light = warm * ((0.34 * fall + 1.15 * exp(-r * r * 7.0)) * WALL + 1.9 * RAYS * rays * exp(-r * r * 2.9) * smoothstep(0.10, 0.50, r)) * power;
    // squares of a chessboard set in the wall, seen only where the light grazes them
    float2 g = float2(q.x + q.y, q.x - q.y) * 5.4;
    float2 e = abs(frac(g) - 0.5) - 0.5;
    float line_ = saturate(1.0 + max(e.x, e.y) / (5.4 * px * 1.3));
    float square = fmod(floor(g.x) + floor(g.y) + 100.0, 2.0);
    light *= 1.03 + 0.26 * BOARD * (square - 0.5);
    light += warm * line_ * 0.10 * BOARD * exp(-r * r * 3.4) * power;
    return light;
}

float3 Dust(float2 q, float px, float time, float front, float over, float3 key, float sword)
{
    float3 light = float3(0.0, 0.0, 0.0);
    for (int i = 0; i < 15; i++)
    {
        float n = float(i) + front * 40.0 + sword * 90.0;
        float speed = 0.035 + 0.05 * Hash1(n + 0.3), life = frac(Hash1(n) + time * speed);
        float2 at = float2((Hash1(n + 5.0) - 0.5) * 1.55, -0.62 + life * 1.45);
        at.x += sin(time * (0.4 + Hash1(n + 9.0)) + n) * 0.03;
        float far = Hash1(n + 13.0), size = lerp(0.0035, 0.0095, far * far) * (1.0 + front * 0.6);
        float d = length(q - at);
        float twinkle = 0.55 + 0.45 * sin(time * (1.3 + 2.0 * Hash1(n + 21.0)) + n * 7.0);
        light += key * (Bell(d, max(size, px * 0.9)) * 1.5 + Bell(d, size * 4.0) * 0.10) * twinkle * smoothstep(0.0, 0.18, life) * smoothstep(1.0, 0.6, life);
    }
    return light * (0.7 + 0.6 * over) * lerp(1.0, 0.55, front) * DUST;
}

// A four-pointed glint.
float Star(float2 d, float size)
{
    d = abs(d) / size;
    return exp(-dot(d, d) * 14.0) * 1.4 + exp(-d.x * 5.5) * exp(-d.y * 70.0) + exp(-d.y * 5.5) * exp(-d.x * 70.0);
}

// uv: the picture's, 0..1. Out: light, premultiplied by how much of the page behind it covers; brighter than white where it shines.
float4 Crest(float2 uv)
{
    float px = 1.0 / _Place.z;                                   // a pixel, in crest widths
    float2 q = (uv * _Size.xy - _Place.xy) * px;                 // from the crest's middle
    float sword = _Mode.x, on = _Mode.y, over = _Mode.z, time = _Mode.w;
    float3 key = _Key.rgb, warm = _Glow.rgb;
    float3 light = normalize(float3(_Light.xy, 0.62));

    float foot = smoothstep(0.02, 0.36, uv.y);                    // the light dies away before the picture ends
    float2 behind = q - float2(0.0, -0.02);
    float3 back = Behind(behind, px, time, on, over, warm, key, sword) + Dust(q, px, time, 0.0, over, lerp(key, warm, 0.45), sword);
    back *= foot;
    // the crest's own shade on the wall behind it
    float2 thrown = q + 0.5 + light.xy * 0.055;
    float shade = CREST_LOD(_Colour, thrown, 4.5).w * 0.6 + CREST_LOD(_Colour, thrown, 5.8).w * 0.4;
    float2 rim = abs(thrown - 0.5);
    shade *= smoothstep(0.62, 0.42, max(rim.x, rim.y));

    // the crest leans after the pointer: what stands higher moves further
    // (by the relief with its cliffs smoothed off, or the edges would tear)
    float lift = CREST_LOD(_Relief, q + 0.5, 4.6).z;
    float2 at = q + 0.5 - _Light.zw * (lift - 0.25) * 0.034;
    float4 colour = CREST_TEX(_Colour, at), relief = CREST_TEX(_Relief, at), stuff = CREST_TEX(_Stuff, at);
    float2 inside = step(abs(at - 0.5), float2(0.5, 0.5));
    float alpha = colour.w * inside.x * inside.y;

    float3 n = float3(relief.xy * 2.0 - 1.0, 0.0);
    float metal = relief.w, rough = 1.0 - stuff.x, open_ = stuff.y;
    float2 d = at - float2(0.5, 0.4727);                         // the ring's middle
    float r = length(d), turns = atan2(d.y, d.x) / (2.0 * PI) + 0.5;
    float2 dir = d / max(r, 0.001);
    // the ring is turned on a lathe: fine marks round it
    float ring = metal * step(0.32, r) * (1.0 - step(0.363, r)) * step(relief.z, 0.32);
    n.xy += dir * (Noise1(r * 900.0) - 0.5) * 0.10 * ring;
    n.xy += _Light.zw * 0.16;
    n.z = sqrt(saturate(1.0 - dot(n.xy, n.xy)));
    n = normalize(n + float3(0.0, 0.0, 0.02));

    float3 eye = float3(0.0, 0.0, 1.0), h = normalize(light + eye);
    float3 mirror = 2.0 * n.z * n - eye;
    float reach = Reach(at, relief.z, light, Hash2(uv * _Size.xy) - 0.5);
    float facing = saturate(dot(n, light));
    float edge = pow(1.0 - saturate(n.z), 5.0);
    float3 base = colour.xyz;

    // the dial under the glass: brushed from its middle outwards, so the light lies on it as two fans
    float brush = Around(turns, 190.0, 7.0) * 0.6 + Around(turns, 73.0, 19.0) * 0.4;
    float2 fan = normalize(light.xy + float2(0.001, 0.0));
    float across = abs(dot(dir, fan));
    float sun = pow(across, 7.0) * 1.35 + pow(1.0 - across, 6.0) * 0.30;
    float3 dial = base * (0.95 + (sun * (1.1 + 1.6 * brush) * smoothstep(0.0, 0.05, r) + 0.5 * brush) * DIAL) * lerp(key, warm / max(max(warm.x, warm.y), max(warm.z, 0.001)), 0.35) + warm * sun * brush * 0.09 * DIAL;

    float3 sky = _Sky.rgb, ground = _Ground.rgb;
    float3 room = Room(mirror, rough, light, key, sky, ground);
    float3 f0 = lerp(float3(0.045, 0.045, 0.045), base, metal);
    float3 shine = f0 + (1.0 - f0) * edge * (1.0 - rough);
    float hidden = lerp(0.42, 1.0, reach) * lerp(1.0, open_, 0.75);
    float3 lit = base * (1.0 - metal) * (key * facing * reach * 1.75 + lerp(ground, sky, n.y * 0.5 + 0.5) * open_ * 1.6);
    lit += room * shine * hidden * lerp(0.75, 1.12, metal);
    lit += key * shine * Spec(n, h, rough + 0.12) * reach * 2.2 * SHINE * lerp(1.0, 1.6, metal);
    lit = lerp(lit, dial * (0.35 + 0.65 * reach) * open_, stuff.w);

    // a gleam that crosses the metal every few seconds, sooner when the pointer comes
    float sweep = frac(time / 6.5) * 6.5, gleam = Bell(dot(at - 0.5, float2(0.88, -0.47)) + n.x * 0.12 - (sweep * 1.25 - 0.85), 0.075);
    lit += lerp(key, base, 0.55) * gleam * GLEAM * _Glow.w * (0.25 + 0.75 * metal) * hidden * (1.0 - stuff.w) * (0.45 + 0.55 * n.z);

    // the glass over the dial: a shallow dome that mirrors the window
    float2 bend = d / 0.29;
    float3 dome = normalize(float3(bend * 0.80 + _Light.zw * 0.16, sqrt(saturate(1.0 - dot(bend, bend) * 0.64)) + 0.02));
    float3 in_ = 2.0 * dome.z * dome - eye;
    float thin = 0.035 + 0.55 * pow(1.0 - dome.z, 2.6);
    float2 pane = in_.xy - light.xy * float2(1.0, 1.05);
    float glass = smoothstep(0.50, 0.36, abs(pane.x + pane.y * 0.2)) * smoothstep(0.40, 0.20, abs(pane.y - pane.x * 0.25 + pane.x * pane.x * 0.5));
    glass *= 1.0 - 0.85 * smoothstep(0.05, 0.03, abs(pane.x + pane.y * 0.2));
    glass *= 0.35 + 0.65 * smoothstep(-0.35, 0.3, pane.y);
    float3 over_ = Room(in_, 0.12, light, key * 0.35, sky, ground) * thin * lerp(float3(1.0, 1.0, 1.0), warm, 0.4) + lerp(key, warm, 0.45) * glass * 0.085;
    over_ += key * Bell(length(d + fan * 0.205), 0.085) * 0.075;                                   // light gathered on the far side
    lit = lit * lerp(1.0, 0.94, stuff.z) + over_ * stuff.z * smoothstep(0.35, 0.8, open_ + 0.2);

    // the light behind wraps the outline a little
    lit += warm * pow(1.0 - saturate(n.z), 3.0) * 0.55 * (0.6 + 0.4 * on);

    float3 c = back * (1.0 - alpha) + lit * alpha;
    c += Dust(q, px, time, 1.0, over, lerp(key, warm, 0.25), sword) * 0.8 * foot;
    // glints on what is cut and polished, each in its own time
    float glint = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float2 where_ = i == 0 ? float2(-0.0625, 0.429) : i == 1 ? float2(-0.243, 0.243) : i == 2 ? float2(0.003, -0.313) : lerp(float2(0.262, 0.262), float2(0.117, 0.186), sword);
        float beat = frac(time * 0.17 + float(i) * 0.27), up = Bell(beat - 0.5, 0.055);
        glint += Star(q - where_ + _Light.zw * 0.012, 0.085 * (0.6 + 0.4 * up)) * up;
    }
    c += key * glint * 0.9 * GLEAM * _Glow.w;
    float cover = saturate(alpha + (1.0 - alpha) * shade * 0.60);
    return float4(c, cover);
}

// The picture and the light that spills from it, for the card to lie on: colour not multiplied by its cover.
float4 Finish(float4 crest, float3 spill, float2 pixel)
{
    float3 c = max(crest.xyz, float3(0.0, 0.0, 0.0)) + spill * 0.55 * SPILL;
    // bright light bends to white and does not clip
    float top = max(c.x, max(c.y, c.z)), bent = top / (1.0 + top * 0.38) * 1.10;
    c = lerp(c, float3(top, top, top), saturate((top - 1.0) * 0.16)) * (bent / max(top, 0.0001));
    c = saturate(c);
    float cover = saturate(crest.w + (1.0 - crest.w) * max(c.x, max(c.y, c.z)));
    c /= max(cover, 0.0001);
    c += (Hash2(pixel) - 0.5) / 255.0 * 0.8;
    return float4(saturate(c), cover);
}
