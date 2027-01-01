// 암전 (the reworked queen's E, SwordVariant.Trio) in the world, for everyone who is not caught in it: she herself, her side,
// and foes outside (2026-12-31, the user: "암전 vfx 이펙트를 멋있게 해주고"). Whoever is caught sees SwordDarkScreen.shader
// instead. SwordFightSkillFx.QueenDark.cs drives it. Five looks, a keyword each:
// DARK_FLOOR - ink spreading over the board from the enemy's feet, its front in fingers, turning slowly; in it the reach of
//              the cut that is coming, scratched round the eyes' spot by a point of light (_Spot: where, and how far, in the
//              quad's own -1..1; w how much of the ring is drawn). Once she has cut it runs back into the blade (_Turn 0..1).
// DARK_SHELL - the dark standing over it: a low dome of smoke (uv.x once round, uv.y up). _Turn: her cut goes through it level
//              at _Spot.w (share of its height), and the two halves come apart and burn off.
// DARK_TRAIL - her shadow running from where she stood to where the eyes are (a strip, +y along it).
// DARK_EYES  - the eyes (SwordDarkEyes.cginc), on an upright quad.
// DARK_CUT   - the cut: a black crescent going round once, out to exactly its reach, a hot lip on its outer edge.
// _Deep is black here on purpose. The colours are properties, so a foe's turns red by itself (SkillTeamTint).
// Nothing may come out as NaN (PITFALLS 247): see SwordDarkEyes.cginc.
// Built-in render pipeline pass (drawn as SRPDefaultUnlit under URP), as the other skill shaders here.
Shader "ChessFight/Sword Dark"
{
    Properties
    {
        [HDR] _Edge ("Red", Color) = (1.6, 0.08, 0.05, 1)
        [HDR] _Lip ("Hot", Color) = (2.2, 1.5, 0.7, 1)
        _Deep ("Deep", Color) = (0.2, 0, 0, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Fill ("Progress", Range(0, 1)) = 0
        _Turn ("Undone", Range(0, 1)) = 0
        _Solid ("How much it hides", Range(0, 1)) = 0.5
        _Spot ("Spot: x, y, reach, ring drawn or cut height", Vector) = (0, 0, 0.5, 0.35)
        _Look ("Eyes: look x, y, narrowed", Vector) = (0, 0, 0, 0)
        _Clock ("Clock (s)", Float) = 0
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+12" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local DARK_FLOOR DARK_SHELL DARK_TRAIL DARK_EYES DARK_CUT
            #include "UnityCG.cginc"
            #include "SwordDarkEyes.cginc"

            float4 _Edge, _Lip, _Deep, _Spot, _Look;
            float _Alpha, _Fill, _Turn, _Solid, _Clock, _Seed;

            static const float Pi = 3.14159265;
            static const float TwoPi = 6.2831853;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 at = v.vertex;
            #if defined(DARK_SHELL)
                // Cut: what is over the cut lifts off, what is under it sinks.
                float over = v.uv.y - _Spot.w;
                at.y += sign(over + 1e-4) * _Turn * 0.22 * step(0.0, over) - _Turn * 0.10 * step(over, 0.0) * at.y;
                at.xz *= 1.0 + 0.10 * _Turn * step(0.0, over);
            #endif
                o.world = mul(unity_ObjectToWorld, float4(at.xyz, 1.0)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0));
                o.uv = v.uv;
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                return o;
            }

            // Noise that comes round again after wide cells across (no seam where the dome closes).
            float Round(float2 p, float wide)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = i.x - wide * floor(i.x / wide), b = i.x + 1.0 - wide * floor((i.x + 1.0) / wide);
                return lerp(lerp(DkHash(float2(a, i.y)), DkHash(float2(b, i.y)), f.x),
                            lerp(DkHash(float2(a, i.y + 1.0)), DkHash(float2(b, i.y + 1.0)), f.x), f.y);
            }

            float4 Floor(v2f i)
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                float2 way = p / max(r, 1e-4);
                float fill = saturate(_Fill), undone = saturate(_Turn);
                // The front in fingers: long ones by the way out, small ones over them; long while it runs, drawn in to the
                // dark's own edge (0.88 of the quad: the script's DarkShare) once it is there.
                float fingers = DkFbm(way * 3.4 + float2(_Seed, r * 1.3)) * 0.62 + DkFbm(p * 7.0 + float2(-_Clock * 0.5, _Seed)) * 0.38;
                float reach = r + (fingers - 0.5) * lerp(0.60, 0.22, fill);
                float front = 0.92 * fill;
                float ink = 1.0 - smoothstep(front - 0.10, front, reach);
                // Undone: it is drawn back to the blade, the furthest first, in shreds.
                float2 toSpot = p - _Spot.xy;
                float far = length(toSpot);
                ink *= 1.0 - smoothstep(0.0, 0.22, far * 0.55 + fingers * 0.75 - (1.0 - undone) * 1.35) * step(0.0001, undone);
                ink *= 1.0 - smoothstep(0.75, 1.0, undone);
                ink *= saturate(_Solid);   // (0: only the ring, on a quad of its own that goes with her)

                // It turns: threads of a little light in it, wound toward the eyes.
                float ang = atan2(toSpot.y, toSpot.x + 1e-5);
                float2 wound = float2(cos(ang + far * 4.2 - _Clock * 1.1), sin(ang + far * 4.2 - _Clock * 1.1)) * (1.4 + far * 3.0);
                float threads = smoothstep(0.52, 0.86, DkFbm(wound + _Seed));
                float rim = exp(-DkSq((reach - front + 0.05) / 0.035)) * (1.0 - smoothstep(0.7, 1.0, undone));

                // The cut's reach: scratched round by a point of light, whole just as she cuts.
                float spotR = max(_Spot.z, 0.01), aa = fwidth(far) + 1e-4;
                float went = saturate(_Spot.w);
                float at = frac(ang / TwoPi + 0.25 + _Seed * 0.13);
                float scratch = 0.55 + 0.45 * DkNoise(float2(at * 90.0, _Seed));
                float mark = (1.0 - smoothstep(0.004, 0.004 + aa * 1.6, abs(far - spotR))) * step(at, went) * scratch;
                float behind = went - at;
                float point01 = exp(-DkSq((far - spotR) / 0.022)) * exp(-DkSq(behind / 0.018)) * step(0.001, went) * (1.0 - smoothstep(0.97, 1.0, went));
                float keep = 1.0 - smoothstep(0.0, 0.35, undone);

                float3 col = _Edge.rgb * (threads * 0.070 * ink + rim * 0.24 * ink + mark * 0.75 * keep) + _Lip.rgb * (point01 * 1.1 + mark * exp(-max(behind, 0.0) * 9.0) * 0.5) * keep;
                float a = saturate(ink * 0.94 + mark * 0.3 * keep);
                return float4(col, a);
            }

            float4 Shell(v2f i)
            {
                float u = i.uv.x, v = saturate(i.uv.y);
                float rise = saturate(_Fill), undone = saturate(_Turn);
                // Smoke going up and slowly round.
                float n = Round(float2(u * 9.0 + v * 1.1 + _Clock * 0.35, v * 2.6 - _Clock * 0.85), 9.0) * 0.60
                        + Round(float2(u * 23.0 - v * 1.7 - _Clock * 0.5, v * 6.5 - _Clock * 1.7), 23.0) * 0.40;
                float dens = smoothstep(0.22, 0.70, n);
                // It comes up out of the ink, torn at its top.
                float top = rise * 1.30;
                float up = 1.0 - smoothstep(top - 0.34, top, v + (n - 0.5) * 0.55);
                float3 view = _WorldSpaceCameraPos - i.world;
                float3 normal = i.normal / max(length(i.normal), 1e-4);
                float facing = abs(dot(normal, view / max(length(view), 1e-4)));
                float soft = smoothstep(0.02, 0.42, facing);
                float body = lerp(dens * 0.55, 0.80 + 0.20 * dens, saturate(_Solid)) * soft * up;

                // Her cut through it.
                float over = v - _Spot.w + (n - 0.5) * 0.10;
                float gap = undone * 0.30;
                float open = step(0.0001, undone) * (1.0 - smoothstep(gap - 0.02, gap + 0.04, abs(over)));
                float hot = step(0.0001, undone) * exp(-DkSq((abs(over) - gap - 0.03) / 0.022)) * (1.0 - smoothstep(0.35, 0.9, undone)) * soft;
                float burn = smoothstep(undone * 1.35 - 0.30, undone * 1.35, n + 0.10);
                body *= (1.0 - open) * (undone > 0.0001 ? burn : 1.0);
                // Close to the view it would only be a yellow wash over the picture.
                float close = smoothstep(1.2, 4.0, length(view));
                hot *= close;
                body *= lerp(0.35, 1.0, close);

                // Whose it is: its outline and its foot in her light.
                float outline = DkSq(1.0 - facing) * soft * up * (0.45 + 0.55 * dens) * (1.0 - undone);
                float foot = exp(-v / 0.10) * (0.35 + 0.65 * dens) * up * (1.0 - undone);
                float3 col = _Edge.rgb * (0.020 * body * (1.0 - v) + hot * 0.45 + (outline * 0.10 + foot * 0.08) * close) + _Lip.rgb * hot * 0.55;
                return float4(col, saturate(body + hot * 0.25));
            }

            float4 Trail(v2f i)
            {
                float x = (i.uv.x - 0.5) * 2.0, v = saturate(i.uv.y);
                float fill = saturate(_Fill), undone = saturate(_Turn);
                float sway = (DkFbm(float2(v * 3.0 - _Clock * 1.6, _Seed)) - 0.5) * 0.55 * sin(v * Pi);
                float wide = 0.16 + 0.34 * DkFbm(float2(v * 6.0 - _Clock * 2.4, _Seed + 3.0)) + 0.25 * exp(-DkSq((v - fill) / 0.10));
                float body = 1.0 - smoothstep(wide * 0.45, wide, abs(x - sway));
                float drawn = 1.0 - smoothstep(fill - 0.02, fill + 0.02, v);
                float left = smoothstep(undone * 1.2 - 0.2, undone * 1.2, v + 0.0001);
                float a = body * drawn * left * smoothstep(0.0, 0.08, v);
                return float4(_Edge.rgb * exp(-DkSq((v - fill) / 0.05)) * body * 0.10 * drawn * left, a * 0.92);
            }

            float4 Eyes(v2f i)
            {
                // The quad is 2.6 of the eyes' units across and 1.3 up.
                float2 p = (i.uv - 0.5) * float2(2.6, 1.3);
                float aa = fwidth(p.y) + 1e-4;
                float4 e = DkEyes(p, saturate(_Fill), saturate(_Look.z), _Look.xy, _Clock, aa, _Edge.rgb, _Lip.rgb, _Deep.rgb);
                // Nothing at the quad's own edge.
                float2 off = abs(i.uv - 0.5) * 2.0;
                float keep = (1.0 - smoothstep(0.80, 1.0, off.x)) * (1.0 - smoothstep(0.72, 1.0, off.y));
                return e * keep;
            }

            float4 Cut(v2f i)
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p), R = max(_Spot.z, 0.05);
                float t = saturate(_Fill);
                float ang = atan2(p.y, p.x + 1e-5);
                // Once round, fast, from her right; the crescent thins out behind the blade.
                float swept = saturate(t / 0.34);
                swept = 1.0 - (1.0 - swept) * (1.0 - swept);
                float head = swept * 1.04;
                float at = frac(0.5 - ang / TwoPi);
                float behind = head - at;
                float passed = step(0.0, behind) * step(0.0001, t);
                float tail = saturate(1.0 - behind / 0.96) * passed;
                float n = DkFbm(p * 6.0 + _Seed);
                float thick = R * (0.06 + 0.50 * tail * sqrt(saturate(tail)));
                float inner = R - thick;
                float wear = 1.0 - smoothstep(t * 1.5 - 0.62, t * 1.5 - 0.42, 0.15 + n);
                wear = 1.0 - wear;
                float shape = smoothstep(inner - 0.02, inner + thick * 0.65, r + (n - 0.5) * 0.07) * (1.0 - smoothstep(R - 0.006, R + 0.006, r)) * passed;
                float body = shape * wear * (1.0 - smoothstep(0.80, 1.0, t));
                float aa = fwidth(r) + 1e-4;
                float lip = (1.0 - smoothstep(0.006, 0.012 + aa * 1.5, abs(r - R + 0.010))) * passed * tail * (1.0 - smoothstep(0.30, 0.85, t));
                float streak = smoothstep(0.55, 0.9, DkNoise(float2(r * 46.0, at * 5.0 + _Seed))) * shape * tail * (1.0 - smoothstep(0.25, 0.7, t));
                float3 col = _Lip.rgb * lip * 1.15 + _Edge.rgb * (streak * 0.35 + lip * 0.35);
                return float4(col, saturate(body * 0.90 + lip * 0.6));
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 c;
            #if defined(DARK_SHELL)
                c = Shell(i);
            #elif defined(DARK_TRAIL)
                c = Trail(i);
            #elif defined(DARK_EYES)
                c = Eyes(i);
            #elif defined(DARK_CUT)
                c = Cut(i);
            #else
                c = Floor(i);
            #endif
                return max(c, 0.0) * saturate(_Alpha);
            }
            ENDCG
        }
    }
}
