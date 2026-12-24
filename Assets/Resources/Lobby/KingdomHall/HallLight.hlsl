// R1136: what the kingdom hall's surfaces and glass share (HallSurface.shader, HallGlass.shader). The values are the hall's
// own, set once by LobbyStage.Hall.Paint.cs, the flames and the gate each frame.
#ifndef CF_HALL_LIGHT_INCLUDED
#define CF_HALL_LIGHT_INCLUDED

TEXTURECUBE(_HallRoom);    SAMPLER(sampler_HallRoom);
TEXTURECUBE(_HallMirror);  SAMPLER(sampler_HallMirror);
TEXTURE2D(_HallRose);      SAMPLER(sampler_HallRose);

float4 _HallRoomFrom, _HallMirrorFrom;  // where the two pictures of the hall were taken, their strength
float4 _HallBoxMin, _HallBoxMax;        // the hall's walls, floor and vault (world)
half4 _HallLampColor;                   // the lanterns' light
float4 _HallFlames[4];                  // the lanterns on the +x side, from the stairs to the gate: place, size
half4 _HallFlicker[2];                  // how bright each burns now: the four at -x, the four at +x
float4 _HallGate;                       // the bright end of the passage behind the gate: its z, half its width, its height; the doorway's z
float4 _HallGateDoor;                   // the doorway as far as the leaves have swung: half its width, its height
half4 _HallGateColor;                   // that end's light; a: how far the gate stands open (0: shut)
half4 _HallHaze;                        // the air's colour, how much a metre
float4 _HallSunDir;                     // the way the sunbeam travels, the sun's half width (rad)
half4 _HallSunColor;                    // its colour, its strength on a surface
float4 _HallWindow;                     // the great rose: its middle, its half width
float4 _HallWindowInfo;                 // its picture's pixels, how much the glass colours the light
float4 _HallSideZ[2];                   // the eight side windows the low sun comes through: their middles along the hall
float4 _HallSideWay;                    // that light, a metre of x: its fall, its lean along the hall; the wall's x, half a window
float4 _HallSideOpen;                   // the windows' sill and head, 1 / how far the beams reach before they have melted (m)
half4 _HallSideColor;                   // its colour in the air, a metre

// The baked light as hall_finish.py keeps it: the root of l / (l + 1).
half4 Unpacked(half4 k)
{
    k *= k;
    return k / max(1.004 - k, 0.02);
}

// The lantern whose light reaches this place, its size, and how bright it burns.
void NearestFlame(float3 p, out float3 flame, out float size, out half flicker)
{
    int k = p.z > 4.65 ? 0 : p.z > -7.9 ? 1 : p.z > -20.15 ? 2 : 3;
    flame = _HallFlames[k].xyz;
    size = _HallFlames[k].w;
    flame.x *= p.x < 0 ? -1 : 1;
    flicker = _HallFlicker[p.x < 0 ? 0 : 1][k];
}

// The way most of the baked light comes from: from the vault above, from the hall's open middle and its gate end.
half3 Towards(float3 p, half3 n)
{
    return normalize(n * 0.55 + half3(-p.x * 0.04, 0.62, -0.34));
}

// How much brighter or darker the relief is than the flat face the light was baked for.
half Relief(half3 to, half3 n, half3 flat_)
{
    half was = dot(to, flat_);
    return clamp(1 + (dot(to, n) - was) / max(was, 0.38), 0.25, 2.0);
}

// What a place gets of the sun through the great rose: black behind the stone, else the pane's colour (as RoseShafts).
half3 RoseLight(float3 p)
{
    float3 rel = p - _HallWindow.xyz;
    float k = rel.z / _HallSunDir.z;                                // back along the light to the window's plane (z)
    if (k <= 0) return 0;
    float2 w = rel.xy - _HallSunDir.xy * k;
    if (dot(w, w) > _HallWindow.w * _HallWindow.w) return 0;
    float blur = (0.004 + k * _HallSunDir.w) * _HallWindowInfo.x / (2 * _HallWindow.w);
    half4 t = SAMPLE_TEXTURE2D_LOD(_HallRose, sampler_HallRose, w / (2 * _HallWindow.w) + 0.5, log2(max(blur, 1)));
    return lerp(_HallSunColor.rgb, t.rgb / max(t.a, 1e-3), _HallWindowInfo.y) * t.a;
}

// The evening behind the gate once it opens: the passage's far end is one bright wall, and a place gets the light of as much of
// it as it sees through the doorway. So the light on the floor grows with the gap between the leaves and is softer farther off.
half3 GateLight(float3 p, half3 n)
{
    float back = max(p.z - _HallGate.x, 0.05), into = p.z - _HallGate.w;
    float2 lo = float2(-_HallGate.y, 0), hi = _HallGate.yz;
    if (into > 0)                                                  // in the hall: past the doorway's edges
    {
        float k = back / max(into, 0.05);
        lo = max(lo, p.xy + (float2(-_HallGateDoor.x, 0) - p.xy) * k);
        hi = min(hi, p.xy + (_HallGateDoor.xy - p.xy) * k);
    }
    float2 size = max(hi - lo, 0);
    float3 to = float3((lo + hi) * 0.5 - p.xy, -back);
    float a = size.x * size.y, d2 = dot(to, to);
    to *= rsqrt(d2);
    return _HallGateColor.rgb * (a * -to.z * saturate(dot(n, to) * 0.85 + 0.15) / (3.14 * d2 + a));
}

// That end as it is looked at: the evening itself, white-hot where the party runs to, then honey, amber at the passage's walls.
half3 GateEnd(float2 p)
{
    float2 q = float2(p.x, p.y - 1.9) * 0.30;
    float r = dot(q, q);
    return dot(_HallGateColor.rgb, half3(0.2126, 0.7152, 0.0722))
         * (half3(0.055, 0.024, 0.007) + half3(0.30, 0.16, 0.05) * exp(-r) + half3(0.22, 0.21, 0.155) * exp(-4 * r));
}

// The same bright end mirrored in the polished floor, the gold and the wood.
half3 GateMirrored(float3 p, half3 dir, half rough)
{
    if (dir.z > -0.02) return 0;
    float2 k = (float2(_HallGate.x, _HallGate.w) - p.z) / dir.z;       // the way to that end, and to the doorway before it
    float2 end = p.xy + dir.xy * k.x, door = p.xy + dir.xy * k.y;
    float2 soft = 0.08 + abs(k) * rough * 0.5;
    float2 m = saturate((_HallGate.yz - float2(abs(end.x), end.y)) / soft.x + 0.5);
    if (k.y > 0) m *= saturate((_HallGateDoor.xy - float2(abs(door.x), door.y)) / soft.y + 0.5);
    return GateEnd(end) * (0.7 * m.x * m.y);
}

// And in the air before it: how much of that light the way from the eye to a place passes through.
half GateHalo(float3 way, float far)
{
    float3 to = float3(0, _HallGateDoor.y * 0.36, _HallGate.w + 0.6) - GetCameraPositionWS();
    float b = dot(to, way) / far, over = rsqrt(max(dot(to, to) - b * b, 0) + 2.4);
    return (atan((far - b) * over) + atan(b * over)) * over;
}

// How far it is from a place to the hall's walls along a direction.
float ToWall(float3 p, half3 dir)
{
    float3 k = (lerp(_HallBoxMin.xyz, _HallBoxMax.xyz, step(0, dir)) - p) / (abs(dir) < 1e-4 ? 1e-4 : dir);
    return max(min(k.x, min(k.y, k.z)), 0);
}

half Mip(half rough) { return rough * (1.7 - 0.7 * rough) * 6; }

// How much a surface mirrors, looked at like this (graze2: the square of how much along it); f0: straight on.
half3 Share(half graze2, half smooth, half3 f0)
{
    half a = (1 - smooth) * (1 - smooth);
    return lerp(f0, saturate(smooth + max(f0.r, max(f0.g, f0.b))), graze2 * graze2) / (a * a + 1);
}

// The hall mirrored in gold and wood: from the picture taken in its middle, 256 pixels a side: 163 a radian. Where the mirror
// turns fast from pixel to pixel (a carved edge, a thin moulding, anything small and far away) it is read as much softer: the
// chequered floor drew fine stripes in the gate's gold.
half3 Mirrored(float3 p, half3 dir, half rough)
{
    float3 at = p + dir * ToWall(p, dir) - _HallRoomFrom.xyz;
    at *= rsqrt(dot(at, at));
    float3 turn = fwidth(at) * 163;
    half mip = max(Mip(rough), 0.5 * log2(dot(turn, turn) + 1e-4));
    half3 c = SAMPLE_TEXTURECUBE_LOD(_HallRoom, sampler_HallRoom, at, mip).rgb;
    c = lerp(dot(c, half3(0.2126, 0.7152, 0.0722)), c, 0.5);                               // the red runner must not turn the gate's gold red
    return _HallRoomFrom.w > 0 ? c : _HallHaze.rgb * 0.5;          // until it is taken: about the hall's mean
}

// The low sun on gold that stands in the great rose's light: a bright line along what turns towards it. As broad as the shape
// turns within a pixel, so that it neither breaks up into dots nor crawls.
half3 SunGlint(float3 p, half3 n, half3 toEye, half smooth, half3 f0)
{
    half nl = dot(n, -_HallSunDir.xyz), nv = saturate(dot(n, toEye));
    float3 h = normalize(toEye - _HallSunDir.xyz), dx = ddx(n), dy = ddy(n);
    float a = (1 - smooth) * (1 - smooth), a2 = a * a + min(0.5 * (dot(dx, dx) + dot(dy, dy)), 0.25);
    float nh = saturate(dot(n, h)), d = nh * nh * (a2 - 1) + 1, lh = saturate(dot(toEye, h)), g = 1 - lh;
    half3 f = f0 + (1 - f0) * (g * g * g * g * g);
    return RoseLight(p) * f * (_HallSunColor.a * saturate(nl) * a2 / (4 * d * d * max(lh * lh, 0.1) * (sqrt(a2) + 0.5)) * saturate(nv * 6));
}

// The hall mirrored in the polished floor: from the picture taken where the lobby camera's own mirror image stands. Close to
// what it mirrors a polished floor is sharp, far from it soft; and seen this flat it draws its lights out into streaks.
half3 FloorMirrored(float3 p, half3 dir, half rough)
{
    float far = ToWall(p, dir);
    float3 at = p + dir * far - _HallMirrorFrom.xyz;
    float reach = length(at);
    half soft = rough * saturate(far / max(reach, 0.1) + 0.1), mip = Mip(soft * 1.15);
    float up = reach * soft * soft * 1.8;
    half3 c = SAMPLE_TEXTURECUBE_LOD(_HallMirror, sampler_HallMirror, at + float3(0, up * 0.35, 0), mip).rgb
            + SAMPLE_TEXTURECUBE_LOD(_HallMirror, sampler_HallMirror, at - float3(0, up * 0.35, 0), mip).rgb
            + SAMPLE_TEXTURECUBE_LOD(_HallMirror, sampler_HallMirror, at + float3(0, up * 1.2, 0), mip).rgb * 0.7
            + SAMPLE_TEXTURECUBE_LOD(_HallMirror, sampler_HallMirror, at - float3(0, up * 1.2, 0), mip).rgb * 0.7;
    return c * (_HallMirrorFrom.w / 3.4);
}

// One row of four side windows: how much of the way lies in their beams, weighed by how far from the window that is (the
// beams melt into the air) and by where in the window the light came through (the leading and the stone draw streaks in it).
half4 SideBeam(float4 z, float2 a, float2 k, float2 over, float from, float to, float x0, float dx)
{
    float4 m = (z - a.y) * over.y;
    float w = abs(_HallSideWay.w * over.y);
    float4 lo = max(m - w, from), hi = min(m + w, to), mid = (lo + hi) * 0.5;
    float4 deep = saturate(1 - (_HallSideWay.z - x0 - dx * mid) * _HallSideOpen.z), high = a.x + k.x * mid;
    float4 broad = abs(frac(high * 0.65 + z * 0.27) * 2 - 1), fine = abs(frac(high * 1.48 + z * 0.14) * 2 - 1);
    broad *= broad * (3 - 2 * broad);
    return max(hi - lo, 0) * (0.14 + 0.52 * broad + 0.40 * fine) * (deep * deep);
}

// The low sun through the side windows as it hangs in the air: how many metres of the way from the eye to a place lie inside
// its eight slanted beams. Both ends are drawn back along the light to the windows' wall; there the way is a straight line
// again, and a beam is a window. (No sines and exponentials: every pixel of the hall works this out.)
half SideBeams(float3 way, float far)
{
    float3 eye = GetCameraPositionWS();
    float2 a = eye.yz + _HallSideWay.xy * (_HallSideWay.z - eye.x), k = way.yz - _HallSideWay.xy * way.x;
    k = abs(k) < 1e-3 ? 1e-3 : k;
    float2 over = 1 / k, high = (_HallSideOpen.xy - a.x) * over.x;
    float from = max(min(high.x, high.y), 0), to = min(max(high.x, high.y), 1);
    half4 run = SideBeam(_HallSideZ[0], a, k, over, from, to, eye.x, way.x) + SideBeam(_HallSideZ[1], a, k, over, from, to, eye.x, way.x);
    return dot(run, 1) * far;
}

// The air between the eye and a place (way: from the one to the other, far: its length): a little warm haze, and the side
// windows' beams in it.
half3 Haze(half3 c, float3 way, float far)
{
    c = lerp(_HallHaze.rgb, c, exp(-_HallHaze.a * far));
    if (_HallGateColor.a > 0)
    {
        c += _HallGateColor.rgb * (0.013 * _HallGateColor.a * GateHalo(way, far));
        // behind the doorway the air is full of it: the passage's floor and walls melt into its end
        float3 p = GetCameraPositionWS() + way;
        half deep = saturate((_HallGate.w - p.z) / (_HallGate.w - _HallGate.x));
        c = lerp(c, GateEnd(p.xy), deep * (2 - deep) * 0.94);
    }
    return c + _HallSideColor.rgb * SideBeams(way, far);
}
half3 Haze(half3 c, float3 p)
{
    float3 way = p - GetCameraPositionWS();
    return Haze(c, way, length(way));
}
#endif
