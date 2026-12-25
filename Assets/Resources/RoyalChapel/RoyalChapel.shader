// The Royal Chapel's one shader (R1131 v4, 12-23, "맵이 조명의 영향을 받지 않고 모든 구간이 어둡지 않게 잘 보이도록"). Every surface
// of the chapel gives its own colour: no light, shadow, ambient, fog or occlusion is read, so no lamp, sun or roof can darken
// it. What tells the shapes apart is a fixed, faint shade by which way a face looks (Shade), a little haze with distance, and
// the round shadow straight under each pawn, drawn from the pawns' places (_ChapelPawns, ChapelPawnShade), not from a light.
//   _Kind picks the pattern; patterns lie in the section's frame (_ChapelFrame), or in the object's own (_Local, a moving piece),
//   in metres; Glass and Stars read the mesh's uv (metres too: ChapelMason). Sky shows by where one looks, as through a window.
//   Flood (the waves down the stairs, ChapelWaveSheet) ends where uv.z falls below 0 and is blended over what lies behind it (_SrcBlend,
//   _DstBlend, _ZWrite; its depth is written just before by a second material, _ColorMask 0): the thinner close to the camera and
//   before the player's own pawn (_ChapelOwn), so that nobody loses sight of himself in it.
Shader "ChessFight/Royal Chapel"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ColorB ("Second colour", Color) = (0.9, 0.9, 0.9, 1)
        _ColorC ("Third colour", Color) = (0.8, 0.8, 0.8, 1)
        _Kind ("Pattern", Float) = 0
        _Size ("Pattern size (m)", Vector) = (1, 1, 0, 0)
        _Center ("Pattern's middle (section frame)", Vector) = (0, 0, 0, 0)
        _Local ("Pattern in the object's own frame", Float) = 0
        _Glow ("Glows by itself (0 shaded, 1 not)", Range(0, 1)) = 0
        _Flow ("Flow (m/s)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Writes depth", Float) = 1
        _ColorMask ("Colour mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _ColorB, _ColorC;
        float4 _Size, _Center;
        float _Kind, _Local, _Glow, _Flow, _Cull;
        CBUFFER_END

        // The section's frame (world to section), the pawns' ground points (xyz: under the hips, w: their radius) and how many.
        float4x4 _ChapelFrame;
        float _ChapelFramed;
        float4 _ChapelPawns[24];
        float _ChapelPawnCount;
        // The player's own pawn (xyz: about its middle; w: 1 if there is one).
        float4 _ChapelOwn;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float3 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 p : TEXCOORD0;      // where the pattern lies
            float3 n : TEXCOORD1;
            float3 ws : TEXCOORD2;
            float3 nws : TEXCOORD3;
            float3 uv : TEXCOORD4;
            half4 color : COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.ws = TransformObjectToWorld(v.positionOS.xyz);
            o.nws = TransformObjectToWorldNormal(v.normalOS);
            o.positionCS = TransformWorldToHClip(o.ws);
            o.uv = v.uv;
            o.color = v.color;
            if (_Local > 0.5)
            {
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.p = v.positionOS.xyz * scale;
                o.n = v.normalOS;
            }
            else if (_ChapelFramed > 0.5)
            {
                o.p = mul(_ChapelFrame, float4(o.ws, 1)).xyz;
                o.n = mul((float3x3)_ChapelFrame, o.nws);
            }
            else
            {
                o.p = o.ws;
                o.n = o.nws;
            }
            return o;
        }

        // Where there is no water (every pass alike).
        void CutFlood(Varyings i)
        {
            if (_Kind > 14.5) clip(i.uv.z);
        }

        // How much of it is left to be seen, 0 .. 1.
        float FloodShows(Varyings i)
        {
            float3 d = i.ws - _WorldSpaceCameraPos, own = _ChapelOwn.xyz - _WorldSpaceCameraPos;
            float show = smoothstep(0.5, 1.7, length(d)), far1 = length(own);
            if (_ChapelOwn.w > 0.5 && far1 > 0.1)
            {
                // `along`: how far on the way from the eye to him; `off`: how far beside that line, as it looks where he is.
                float along = dot(d, own) / (far1 * far1);
                if (along > 0.02 && along < 0.97) show = min(show, 0.30 + 0.70 * smoothstep(0.55, 1.15, length(d - own * along) / along));
            }
            return show;
        }
        ENDHLSL

        Pass
        {
            Name "Chapel"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ColorMask [_ColorMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            float hash1(float2 p) { p = frac(p * float2(0.1031, 0.1030) + 0.07); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13); }

            float noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash1(i), hash1(i + float2(1, 0)), f.x), lerp(hash1(i + float2(0, 1)), hash1(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float s = 0, a = 0.5;
                [unroll] for (int k = 0; k < 4; k++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            // How much of a pixel a line w wide either side covers, d from it, a pixel fw across; it thins away as it gets small.
            float ink(float d, float w, float fw) { fw = max(fw, 1e-5); return saturate((w - d) / fw + 0.5) * saturate(2 * w / fw); }

            float2 plane(float3 p, float3 n)
            {
                float3 a = abs(n);
                return a.y > 0.72 ? p.xz : a.x > a.z + 0.01 ? float2(p.z, p.y) : float2(p.x, p.y);   // the 0.01: a wall that stands at 45 degrees takes one of the two all over
            }

            float star(float2 p, float r, float points)
            {
                float a = atan2(p.x, p.y), part = 6.2831853 / points;
                a = abs(frac(a / part + 0.5) - 0.5) * part;
                float2 q = length(p) * float2(cos(a), sin(a));
                float2 tip = float2(r, 0), notch = r * 0.45 * float2(cos(part * 0.5), sin(part * 0.5));
                float2 e = notch - tip, d = q - tip;
                return (d.x * e.y - d.y * e.x) / length(e);           // below 0 inside
            }

            half3 Ashlar(float3 p, float3 n)
            {
                float2 uv = plane(p, n), fw = fwidth(uv), size = _Kind > 2.5 ? float2(1.9, 0.95) : _Size.xy, cell = uv / size;
                float row = floor(cell.y);
                cell.x += 0.5 * fmod(abs(row), 2);
                float2 id = float2(floor(cell.x), row), f = frac(cell), d = min(f, 1 - f) * size;
                float joint = max(ink(d.x, 0.022, fw.x), ink(d.y, 0.022, fw.y));
                half3 c = lerp(_BaseColor.rgb, _ColorB.rgb, hash1(id) * 0.8 * saturate(1 - max(fw.x, fw.y) * 0.8));
                c *= 0.985 + 0.03 * noise(uv * 2.3);
                return lerp(c, _ColorC.rgb, joint * 0.75);
            }

            // Fine, sparse veins over a faintly clouded stone: from afar it is plain.
            half3 Marble(float3 p, float3 n)
            {
                float2 uv = plane(p, n) * _Size.x;
                float2 warp = float2(fbm(uv * 1.1 + 3.1), fbm(uv * 1.1 + 9.4)) - 0.5;
                float f = abs(fbm(uv * float2(1.5, 0.8) + warp * 1.5) - 0.5), fw = fwidth(f) + 1e-4;
                float vein = saturate((0.0055 - f) / fw + 0.5) * saturate(0.012 / fw) * smoothstep(0.42, 0.62, fbm(uv * 0.9 + 33.0));
                return lerp(lerp(_BaseColor.rgb, _ColorB.rgb, smoothstep(0.35, 0.7, fbm(uv * 0.6 + 21.0)) * 0.6), _ColorC.rgb, vein * 0.45);
            }

            // Two colours of square tiles, _Size.x each, turned _Size.y degrees; a fine joint.
            half3 Checker(float3 p, float3 n)
            {
                float2 uv = plane(p, n);
                if (abs(n.y) < 0.6) return Ashlar(p, n);      // a floor's sides are stone
                float s, c; sincos(radians(_Size.y), s, c);
                uv = float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c) / _Size.x;
                float2 w = fwidth(uv) + 1e-4, i = 2 * (abs(frac((uv - 0.5 * w) * 0.5) - 0.5) - abs(frac((uv + 0.5 * w) * 0.5) - 0.5)) / w;
                float even = 0.5 - 0.5 * i.x * i.y;
                float2 f = frac(uv), d = min(f, 1 - f);
                float joint = max(ink(d.x, 0.012, w.x), ink(d.y, 0.012, w.y));
                float tone = hash1(floor(uv) + 5.0) * 0.05 * saturate(1 - max(w.x, w.y) * 1.5);
                return lerp(lerp(_BaseColor.rgb, _ColorB.rgb, even), _ColorC.rgb, joint * 0.7) * (1 - tone);
            }

            half3 Wood(float3 p, float3 n)
            {
                float2 uv = plane(p, n);
                float across = uv.x / _Size.x, fw = fwidth(across), id = floor(across), f = frac(across);
                float joint = ink(min(f, 1 - f), 0.03, fw);
                float grain = noise(float2(uv.x * 14 + id * 7.3, uv.y * 0.9 + id * 3.1)) * 0.6 + noise(float2(uv.x * 40, uv.y * 2.2)) * 0.4;
                half3 c = lerp(_BaseColor.rgb, _ColorB.rgb, saturate(grain * 0.7 + hash1(float2(id, 3.0)) * 0.3) * saturate(1.2 - fwidth(uv.x) * 6));
                return lerp(c, _ColorC.rgb, joint * 0.7);
            }

            // Gold and tin: how it shines depends on which way it faces the eye, never on a lamp.
            half3 Metal(float3 nws)
            {
                float3 v = normalize(mul((float3x3)UNITY_MATRIX_V, nws));
                half3 c = lerp(_ColorB.rgb, _BaseColor.rgb, smoothstep(-0.55, 0.45, v.y * 0.8 + v.x * -0.25));
                c = lerp(c, _ColorC.rgb, smoothstep(0.80, 0.97, dot(v, normalize(float3(-0.4, 0.62, 0.68)))) * 0.85);
                return lerp(c, _ColorC.rgb, pow(saturate(1 - abs(v.z)), 3) * 0.25);
            }

            half3 Velvet(float3 nws, float3 ws)
            {
                float rim = 1 - saturate(abs(dot(normalize(nws), normalize(_WorldSpaceCameraPos - ws))));
                return lerp(_BaseColor.rgb, _ColorB.rgb, rim * rim * 0.9);
            }

            // The vaults: gold stars scattered over blue, one in most squares of _Size.x.
            half3 Stars(float2 uv, float3 p)
            {
                float2 cell = uv / _Size.x, id = floor(cell), f = frac(cell) - 0.5;
                float r = hash1(id + 1.7);
                float2 at = float2(hash1(id + 11.3), hash1(id + 27.9)) * 0.5 - 0.25;
                float d = star(f - at, 0.10 + 0.09 * r, 5), fw = fwidth(cell.x) + fwidth(cell.y) + 1e-4;
                float on = step(0.22, hash1(id + 40.1)) * saturate(-d / (fw * 0.7) + 0.5) * saturate(0.3 / fw);
                half3 c = lerp(_BaseColor.rgb, _ColorC.rgb, saturate(fbm(uv * 0.16) * 1.4 - 0.4));
                return lerp(c, _ColorB.rgb, on);
            }

            half3 Hue(float k)
            {
                // The windows' glass: rose, sky, mint, lilac, a little lemon. No strong gold: that is the rose window's light.
                k = frac(k) * 5;
                return k < 1 ? half3(0.95, 0.33, 0.47) : k < 2 ? half3(0.25, 0.60, 0.95) : k < 3 ? half3(0.27, 0.78, 0.60) : k < 4 ? half3(0.58, 0.40, 0.90) : half3(0.99, 0.84, 0.42);
            }

            // Stained glass in a light _Size.x wide: a border of small panes, lozenges in pale tints, a medallion every _Size.y with
            // a star, a crown or a sun in it; dark lilac leads.
            half3 Glass(float2 uv)
            {
                float2 fw = fwidth(uv) + 1e-4;
                float half1 = _Size.x * 0.5, w = max(fw.x, fw.y), side = half1 - abs(uv.x);
                float2 lz = float2(uv.x + uv.y * 0.6, uv.x - uv.y * 0.6) / 0.55, id = floor(lz), f = min(frac(lz), 1 - frac(lz)) * 0.45;
                half3 c = lerp(lerp(half3(0.99, 0.70, 0.80), half3(0.56, 0.82, 1.0), saturate(uv.y / _Size.z)), Hue(hash1(id) * 3.7), 0.34 + 0.36 * hash1(id + 9.0));
                float lead = ink(min(f.x, f.y), 0.018, w);
                // The medallions.
                float row = floor(uv.y / _Size.y), r = min(half1 * 0.62, _Size.y * 0.4);
                float2 m = float2(uv.x, uv.y - (row + 0.5) * _Size.y);
                float d = length(m), a = atan2(m.x, m.y) / 6.2831853;
                if (d < r + 0.05)
                {
                    float ring = r * 0.72;
                    half3 rim = Hue(floor(a * 12 + 0.5) * 0.4 + row * 0.2);
                    c = d > ring ? rim : lerp(Hue(row * 0.41 + 0.25), half3(1, 1, 1), 0.35);
                    float fig;
                    float turn = fmod(abs(row), 3);
                    if (turn < 1) fig = star(m, ring * 0.72, 5);
                    else if (turn < 2)
                    {
                        // a crown: a band and three points
                        float2 q = m / ring;
                        float band = max(abs(q.x) - 0.52, abs(q.y + 0.34) - 0.13);
                        float saw = abs(frac(q.x / 0.52 * 0.96 + 0.5) - 0.5) * 2;
                        float points = max(max(abs(q.x) - 0.52, -0.3 - q.y), q.y - (0.42 - saw * 0.62));
                        fig = min(band, points) * ring;
                    }
                    else fig = min(d - ring * 0.3, star(m, ring * 0.8, 12));
                    c = lerp(c, half3(1.0, 0.97, 0.86), saturate(-fig / w + 0.5));
                    float spokes = abs(frac(a * 12 + 0.5 + 0.5) - 0.5) / 12 * 6.2831853 * d;
                    lead = max(max(ink(abs(d - r), 0.03, w), ink(abs(d - ring), 0.022, w)), d > ring ? ink(spokes, 0.014, w) : ink(abs(fig), 0.014, w));
                }
                // The border.
                float edge = min(0.34, half1 * 0.3);
                if (side < edge)
                {
                    float y = uv.y / 0.42;
                    c = Hue(floor(y) * 0.6 + step(0, uv.x) * 0.2);
                    lead = max(ink(abs(side - edge), 0.02, fw.x), ink(min(frac(y), 1 - frac(y)) * 0.42, 0.014, fw.y));
                }
                c *= 1.02 + 0.06 * noise(uv * 3.1);
                return lerp(c, half3(0.27, 0.23, 0.42), lead * 0.9);
            }

            // The palace's great square as the fountain court sees it: pale flags between white walks, in every bay of 30 m (`f`, metres from
            // its middle) a sun within a ring; no grass and no flowers. gw: how many metres a pixel is across.
            half3 Square(float2 f, float2 id, float gw)
            {
                float2 flag = floor(f / 3.75);
                half3 c = lerp(half3(0.88, 0.80, 0.67), half3(0.66, 0.74, 0.89), lerp(0.5, fmod(abs(flag.x + flag.y), 2), saturate(1.6 - gw * 0.5)));
                float e = max(abs(f.x), abs(f.y)), r = length(f), turned = hash1(id + 5.0);
                c = lerp(c, half3(0.96, 0.92, 0.83), saturate((e - 13.0) / gw + 0.5));
                c = lerp(c, half3(0.40, 0.54, 0.84), ink(abs(e - 11.8), 0.55, gw));
                c = lerp(c, turned < 0.5 ? half3(0.46, 0.59, 0.87) : half3(0.93, 0.88, 0.78), saturate((7.6 - r) / gw + 0.5));
                c = lerp(c, half3(0.93, 0.74, 0.40), max(ink(abs(r - 7.6), 0.4, gw), saturate(0.5 - star(f, 5.6, 8) / gw) * 0.85));
                return c;
            }

            // The sky and the palace, by where one looks: they stand far off behind every window. With _Size.z the palace's square lies
            // below, not its garden.
            half3 Sky(float3 ws)
            {
                float3 d = ws - _WorldSpaceCameraPos;
                if (_ChapelFramed > 0.5) d = mul((float3x3)_ChapelFrame, d);
                float flat1 = max(length(d.xz), 1e-3), h = d.y / flat1, a = atan2(d.x, d.z) / 6.2831853 + 0.5, fh = fwidth(h) + 1e-4;
                half3 c = lerp(_ColorB.rgb, _BaseColor.rgb, smoothstep(0.02, 1.1, h));
                float2 q = d.xz / (abs(d.y) + 0.42 * flat1) * 1.15 + float2(_Time.y * 0.006, 0);
                float cloud = smoothstep(0.50, 0.66, fbm(q * 1.9) + 0.06);
                c = lerp(c, half3(1, 1, 1), cloud * 0.9 * smoothstep(0.03, 0.3, h));
                // Two rows of the palace: far pale towers, nearer ones with blue roofs.
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float n = k == 0 ? 46 : 27, cell = a * n + k * 0.37, id = floor(cell), f = frac(cell) - 0.5;
                    float r1 = hash1(float2(id, 3.0 + k)), r2 = hash1(float2(id, 11.0 + k));
                    float x = abs(f - (r2 - 0.5) * 0.3), wide = 0.13 + 0.13 * r2, tall = (k == 0 ? 0.17 : 0.10) + 0.17 * r1;
                    float roof = tall + (wide * 1.25 - x) * (k == 0 ? 0.75 : 0.95), wall = k == 0 ? 0.13 : 0.075;
                    float body = x < wide ? tall : wall + 0.012 * step(0.5, frac(cell * 9));
                    float top = x < wide * 1.25 ? max(body, roof) : body;
                    half3 stone = k == 0 ? lerp(_ColorB.rgb, half3(0.93, 0.89, 0.94), 0.7) : half3(0.97, 0.92, 0.86);
                    half3 slate = k == 0 ? half3(0.68, 0.77, 0.93) : half3(0.44, 0.58, 0.86);
                    bool lit = x < wide * 0.28 && frac(h * 22) > 0.45 && h > wall && h < tall - 0.02;
                    half3 t = h > body ? slate : lit ? half3(0.72, 0.76, 0.90) : stone;
                    c = lerp(c, t, saturate((top - h) / fh + 0.5));
                }
                // The palace's garden below them, laid out flat Below metres under the eye: lawns between pale walks, clipped hedges and
                // beds, round trees at the corners; trees along the horizon.
                const float Below = 24;
                float edge = 0.045 + 0.012 * sin(a * 31), under = max(0.028, edge + 0.02 - h), away = Below / under;
                float2 g = d.xz / flat1 * away, cell2 = g / 30, id2 = floor(cell2), f2 = (frac(cell2) - 0.5) * 30;
                float gw = fwidth(g.x) + fwidth(g.y) + 1e-3, e = max(abs(f2.x), abs(f2.y)), r3 = hash1(id2 + 5.0), near1 = saturate(1.3 - away / 330);
                half3 lawn = lerp(half3(0.53, 0.77, 0.46), half3(0.63, 0.83, 0.52), step(0.5, frac((f2.x + f2.y) / 6)) * saturate(1.5 - gw));
                half3 soil = lerp(lawn, half3(0.97, 0.91, 0.79), saturate((e - 13.2) / gw + 0.5));
                soil = lerp(soil, half3(0.31, 0.60, 0.38), ink(abs(e - 11.6), 0.75, gw));
                float bed = r3 < 0.5 ? abs(length(f2) - 5.5) - 1.1 : max(abs(f2.x) + abs(f2.y) - 7.5, 5.2 - abs(f2.x) - abs(f2.y));
                soil = lerp(soil, r3 < 0.33 ? half3(0.93, 0.55, 0.68) : r3 < 0.66 ? half3(0.98, 0.83, 0.45) : half3(0.68, 0.57, 0.90), saturate(-bed / gw + 0.5));
                float2 t2 = abs(f2) - 9.2;
                soil = lerp(soil, lerp(half3(0.27, 0.55, 0.36), half3(0.42, 0.70, 0.44), saturate(0.5 - (t2.x * sign(f2.x) + t2.y * sign(f2.y)) * 0.3)), saturate((1.7 - length(t2)) / gw + 0.5));
                bool square = _Size.z > 0.5;
                if (square) soil = Square(f2, id2, gw);
                soil = lerp(square ? half3(0.76, 0.80, 0.89) : half3(0.70, 0.84, 0.66), soil, near1);
                c = lerp(c, soil, saturate((edge - h) / fh + 0.5));
                float row2 = a * 150, id3 = floor(row2), x3 = frac(row2) - 0.5, crown2 = edge + 0.012 + (0.016 + 0.016 * hash1(float2(id3, 7.0))) * sqrt(saturate(1 - 4 * x3 * x3));
                float tree = step(0.35, hash1(float2(floor(row2 / 7), 2.0))) * saturate((crown2 - h) / fh + 0.5) * step(edge - 0.004, h);
                // Trees along the horizon; round the square low domes.
                half3 dark = square ? half3(0.48, 0.61, 0.87) : half3(0.36, 0.62, 0.45), pale = square ? half3(0.64, 0.75, 0.94) : half3(0.52, 0.76, 0.53);
                return lerp(c, lerp(dark, pale, saturate((h - edge) * 40)), tree);
            }

            half3 Water(float3 p)
            {
                float2 q = p.xz - _Center.xz;
                float r = length(q), turn = _Center.w + r * 0.22, s, c1;     // (_Center.w: how far the whirl has turned it, ChapelFont)
                sincos(turn, s, c1);
                q = float2(q.x * c1 - q.y * s, q.x * s + q.y * c1);
                float f = abs(fbm(q * 0.75 + _Time.y * 0.05) - 0.5), g = abs(noise(q * 1.7 - _Time.y * 0.11) - 0.5), fw = fwidth(q.x) + 1e-3;
                float line1 = smoothstep(0.045 + fw * 0.2, 0.0, f) * 0.75 + smoothstep(0.05, 0.0, g) * 0.25;
                return lerp(lerp(_BaseColor.rgb, _ColorC.rgb, smoothstep(2, 12, r)), _ColorB.rgb, saturate(line1) * 0.7);
            }

            half3 Wax(float3 p)
            {
                float2 q = float2(p.x * 1.1, (p.z - _Time.y * _Flow) * 0.24);
                float s = fbm(q + float2(fbm(q * 0.6) * 1.2, 0));
                half3 c = lerp(_BaseColor.rgb, _ColorB.rgb, smoothstep(0.38, 0.62, s));
                float fw = fwidth(q.x) + 1e-3;
                return lerp(c, _ColorC.rgb, smoothstep(0.030 + fw * 0.3, 0.0, abs(s - 0.55)) * 0.55);
            }

            // A great sun laid in the floor: _Size.x across to its rim, rays, rings, a checker outside.
            half3 Mosaic(float3 p)
            {
                float2 q = p.xz - _Center.xz;
                float r = length(q), a = atan2(q.x, q.y) / 6.2831853, R = _Size.x, fw = fwidth(q.x) + fwidth(q.y) + 1e-4;
                float ray = abs(frac(a * 16) - 0.5) * 2, tip = lerp(0.42, 0.92, ray);
                half3 c = lerp(_BaseColor.rgb, _ColorC.rgb, saturate((tip * R - r) / fw + 0.5));
                c = lerp(c, _ColorB.rgb, saturate((R * 0.36 - r) / fw + 0.5));
                c = lerp(c, _BaseColor.rgb, saturate((R * 0.30 - r) / fw + 0.5));
                c = lerp(c, _ColorC.rgb, saturate(-star(q, R * 0.27, 8) / fw + 0.5));
                c = lerp(c, _ColorB.rgb, max(ink(abs(r - R), 0.22, fw), ink(abs(r - R * 0.94), 0.07, fw)));
                if (r > R + 0.2)
                {
                    float2 w = fw / 2.0, uv = q / 2.0, i = 2 * (abs(frac((uv - 0.5 * w) * 0.5) - 0.5) - abs(frac((uv + 0.5 * w) * 0.5) - 0.5)) / w;
                    c = lerp(_BaseColor.rgb, _ColorB.rgb, (0.5 - 0.5 * i.x * i.y) * 0.45);
                }
                return c;
            }

            // A votive candle's glass, lit from within: deep at its foot, light towards the flame, its edges dark where one looks
            // through the thick of it, a streak where it shines. uv.y runs up it, _Size.z its height.
            half3 Votive(float2 uv, float3 nws, float3 ws)
            {
                float3 eye = normalize(_WorldSpaceCameraPos - ws), v = normalize(mul((float3x3)UNITY_MATRIX_V, nws));
                float h = saturate(uv.y / _Size.z), facing = saturate(abs(dot(nws, eye)));
                float flicker = 1 + 0.05 * sin(_Time.y * 7 + ws.x * 3) + 0.03 * sin(_Time.y * 19 + ws.z * 2);
                half3 c = lerp(_ColorB.rgb, _BaseColor.rgb, saturate(smoothstep(0.12, 0.95, h) * flicker));
                c = lerp(_ColorB.rgb * 0.82, c, smoothstep(0.05, 0.62, facing));
                float shine = smoothstep(0.90, 0.985, dot(normalize(v.xz), normalize(float2(-0.55, 0.83)))) * smoothstep(0.04, 0.12, h) * smoothstep(0.96, 0.86, h);
                return lerp(c, _ColorC.rgb, shine * 0.55);
            }

            // Clear water on the move (ChapelWave): a body one sees through, deeper where it stands low (`high` 0 .. 1) and where one looks
            // along its face, streaks of light drawn out along uv.y, and `foam` 0 .. 1 of it white.
            half4 Flood(float2 uv, float high, float foam, float3 nws, float3 ws)
            {
                float2 q = float2(uv.x * 1.5, uv.y * 0.6 + _Time.y * _Flow);
                float s = fbm(q + float2(fbm(q * 0.7 + 4.0) * 1.3, 0)), fw = fwidth(q.x) + 1e-3;
                float along = 1 - saturate(abs(dot(nws, normalize(_WorldSpaceCameraPos - ws))));
                half3 c = lerp(_ColorB.rgb, _BaseColor.rgb, saturate(high * 0.75 + (s - 0.35) * 1.2));
                float streak = smoothstep(0.035 + fw * 0.3, 0.0, abs(s - 0.5)) * 0.55;
                float edge = 0.74 - 0.66 * foam, froth = fbm(uv * float2(3.4, 2.2) + float2(0, _Time.y * _Flow * 3.1));
                float white = max(smoothstep(edge, edge + 0.16, froth), streak * (1 - along * 0.5));
                return half4(lerp(c, _ColorC.rgb, white), lerp(0.40 + 0.38 * along * along, 0.94, white));
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                CutFlood(i);
                float3 nws = normalize(i.nws) * (front ? 1 : -1), n = normalize(i.n) * (front ? 1 : -1);
                int kind = (int)(_Kind + 0.5);
                half3 c = _BaseColor.rgb;
                [branch] if (kind == 1) c = Ashlar(i.p, n);
                else if (kind == 2) c = Marble(i.p, n);
                else if (kind == 3) c = Checker(i.p, n);
                else if (kind == 4) c = Wood(i.p, n);
                else if (kind == 5) c = Metal(nws);
                else if (kind == 6) c = Velvet(nws, i.ws);
                else if (kind == 7) c = Stars(i.uv.xy, i.p);
                else if (kind == 8) c = Glass(i.uv.xy);
                else if (kind == 9) return half4(Sky(i.ws), 1);
                else if (kind == 10) c = Water(i.p);
                else if (kind == 11) c = Wax(i.p);
                else if (kind == 12) c = Mosaic(i.p);
                else if (kind == 14) c = Votive(i.uv.xy, nws, i.ws);
                else if (kind == 15)
                {
                    half4 w = Flood(i.uv.xy, 1 - i.color.a, i.color.r, nws, i.ws);
                    float lit = saturate(0.72 + 0.28 * nws.y + 0.10 * nws.x);
                    return half4(w.rgb * lerp(half3(0.80, 0.86, 0.95), half3(1, 1, 1), lit), w.a * FloodShows(i));
                }
                else if (kind == 13) c = lerp(_BaseColor.rgb, _ColorB.rgb, noise(i.p.xz * 7 + _Time.y * 0.7) * 0.6 + 0.4 * noise(i.p.zx * 3 - _Time.y * 0.4));
                c *= i.color.rgb;
                // Shade: up 1, sideways a little less (walls that meet differ), down least - never darker than that.
                float t = saturate(0.60 + 0.40 * nws.y + (1 - abs(nws.y)) * (0.17 * nws.x - 0.11 * nws.z));
                half3 shade = lerp(half3(0.60, 0.57, 0.71), half3(1, 1, 1), t);
                c *= lerp(shade, half3(1, 1, 1), _Glow);
                // The shadow straight under each pawn.
                [branch] if (nws.y > 0.5)
                {
                    float dark = 0;
                    int count = min(24, (int)_ChapelPawnCount);
                    for (int k = 0; k < count; k++)
                    {
                        float3 d = _ChapelPawns[k].xyz - i.ws;
                        float under = d.y, r = _ChapelPawns[k].w * (1 + saturate(under / 6) * 0.35);
                        if (under < -0.35 || under > 7) continue;
                        dark = max(dark, (1 - smoothstep(r * 0.45, r, length(d.xz))) * (1 - 0.55 * saturate(under / 7)));
                    }
                    c *= lerp(half3(1, 1, 1), half3(0.42, 0.38, 0.52), dark * 0.85);
                }
                // Far things grow a little paler.
                float far1 = length(_WorldSpaceCameraPos - i.ws);
                c = lerp(c, half3(0.96, 0.95, 0.98), saturate((far1 - 14) / 90) * 0.30 * (1 - _Glow * 0.6));
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half DepthFrag(Varyings i) : SV_Target { CutFlood(i); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment NormalFrag
            #pragma multi_compile_instancing
            half4 NormalFrag(Varyings i) : SV_Target { CutFlood(i); return half4(NormalizeNormalPerPixel(i.nws), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
