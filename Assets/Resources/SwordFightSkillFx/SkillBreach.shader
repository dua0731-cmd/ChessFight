// The king's sword breaks into the platform's edge (Sword Fight, the king's edge skill; 승규 님 10-14: "킹 왕의 귀환 때
// 실제로 칼이 박히는 연출이랑 그에 따라 벽도 실제로 부서지고 그 주변에 금이 가있게"). The way the Queen of the Hill bishop's
// strike digs the floor (Skill Dig, R134), turned onto the platform's side: a crater broken into the wall face round the
// sword, reaching up through the lip so the top is bitten out too, cracks running out over the face and on over the lip.
// - Two quads draw it, one on the face and one on the top by the lip (_Surface 0 / 1); both follow the eye's ray into the
//   same broken stone (the box minus a bowl dug in from the face), so the far walls show and the near ones hide from any
//   angle. A ray that comes out through the open side of the bitten lip shows what is beyond the edge.
// - The sword stuck in it is the real one (R1144): this marks the broken pixels in the stencil, SkillBreachDepth.shader puts
//   the broken stone's own depth there, and the sword he carries is drawn once more after it, down to where the stone takes it
//   (SwordFightSkillFx.Breach). It was two boxes drawn here, the prototype's blade and guard.
// - What the wall is made of comes from the wall itself (the screen grabbed under the quad, softened): darker and rougher
//   inside, lit by how each broken face turns to the sun, shadowed where the stone is in the way, darker the deeper; a pale
//   chipped band at the break; a fresh break glows a moment (_Glow); it all heals (_Heal).
// Pixels of untouched stone with no crack are dropped. URP, right after the opaque world.
Shader "ChessFight/Skill Breach"
{
    Properties
    {
        _Origin ("Where the sword went in (world, on the face)", Vector) = (0, 0, 0, 0)
        _Normal ("Out of the face (world, flat)", Vector) = (1, 0, 0, 0)
        _Box ("The platform: top (world y), bottom (world y)", Vector) = (0, -0.6, 0, 0)
        _Crater ("Crater: radius (m), depth (m), grown (0..1), seed", Vector) = (0.3, 0.17, 1, 0)
        _Cracks ("Cracks: count, length (m), width (m), darkness", Vector) = (9, 0.55, 0.013, 0.7)
        _Surface ("Which quad: 0 the face, 1 the top", Float) = 0
        _Heal ("Healed (0 broken .. 1 gone)", Range(0, 1)) = 0
        _Tint ("Inside the stone (times the wall's colour)", Color) = (0.86, 0.85, 0.84, 1)
        _Inside ("Under the face's skin (alpha: how much; 0 = the grabbed wall all the way in)", Color) = (1, 1, 1, 0)
        _Skin ("How deep the face's own skin goes before _Inside (m)", Float) = 0
        [HDR] _Glow ("A fresh break's glow (alpha: how much)", Color) = (2.2, 1.5, 0.45, 0)
        _GlowFront ("How far out past the crater's rim the cracks' glow has run (m)", Float) = 100
        _GlowInside ("Share of the glow the crater's broken stone takes", Float) = 1
        _Debug ("Debug: 1 paints the broken part red, the rest of the quad blue", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-499" "RenderType" = "Opaque" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        // URP: the wall under it comes from the camera's copy of the opaque picture (_CameraOpaqueTexture), which is only
        // ready after the opaque pass, so it is drawn first thing after it (Transparent-499) instead of at Geometry+100.
        Pass
        {
            // Its own lighting from the main light (URP's _MainLightPosition); an untagged pass draws in URP.
            ZWrite Off
            ZTest LEqual
            Cull Off
            // Bit 32: a pixel of this quad that shows (SkillBreachDepth.shader reads it and clears it).
            Stencil { Ref 32 WriteMask 32 Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SkillBreach.cginc"

            float _Debug;
            float4 _Cracks, _Tint, _Glow, _Inside;
            float _Skin, _GlowFront, _GlowInside;
            sampler2D _CameraOpaqueTexture;
            float4 _MainLightPosition;
            #define _SkillBreachGrab_TexelSize float4(1.0 / _ScreenParams.xy, _ScreenParams.xy)

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 grab : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.grab = ComputeScreenPos(o.pos);
                return o;
            }

            // The face's cracks run on over the lip: a point on the top unfolds to (along, height of the lip + how far in).
            float2 Unfold(float3 p)
            {
                float3 f = Frame(p);
                return _Surface > 0.5 ? float2(f.x, (_Box.x - _Origin.y) + max(f.z, 0)) : f.xy;
            }

            // A crack's sideways offset (m) at o metres out along it: straight runs with sharp kinks every few centimetres.
            float Kinked(float o, float seed)
            {
                const float seg = 0.055;
                float j = floor(o / seg), f = frac(o / seg);
                float a = (Hash1(j * 3.7 + seed) - 0.5) * 0.045, b = (Hash1((j + 1.0) * 3.7 + seed) - 0.5) * 0.045;
                return lerp(a, b, f);
            }

            // Cracks running out from the crater's rim (0 .. 1): thin, straight between sharp kinks, tapering, some forked.
            float Cracks(float2 q, float R0)
            {
                float r = length(q), n = _Cracks.x, len = _Cracks.y;
                if (n < 1 || R0 < 0.02 || r > R0 + len || r < R0 * 0.9) return 0;
                float ang = atan2(q.y, q.x);
                float best = 0;
                [loop] for (int k = 0; k < 12; k++)
                {
                    if (k >= n) break;
                    float h1 = Hash1(k * 7.31 + _Crater.w), h2 = Hash1(k * 3.17 + _Crater.w + 1.7), h3 = Hash1(k * 5.77 + _Crater.w + 3.1);
                    float a0 = 6.2831853 * (k + 0.15 + 0.7 * h1) / n;
                    float l = len * (0.35 + 0.65 * h2);
                    float o = r - R0 * 0.9;
                    if (o > l) continue;
                    // Distance across it: the angle away from its line, times the radius, less its kinks.
                    float da = ang - a0;
                    da = da - 6.2831853 * floor(da / 6.2831853 + 0.5);
                    float side = abs(da * r - Kinked(o, k * 13.1 + _Crater.w));
                    float w = _Cracks.z * (1.0 - 0.8 * o / l) + 0.0008;
                    best = max(best, 1.0 - smoothstep(w * 0.35, w, side));
                    // A fork from a kink a third of the way out, splitting off at an angle.
                    float bo = o - l * (0.25 + 0.2 * h3);
                    if (bo > 0 && bo < l * 0.45)
                    {
                        float turn = (h3 > 0.5 ? 1.0 : -1.0) * (0.55 + 0.35 * h2);
                        float bside = abs(da * r - Kinked(o, k * 13.1 + _Crater.w) - turn * bo - Kinked(bo, k * 29.3 + 4.0) * 0.6);
                        float bw = _Cracks.z * 0.65 * (1.0 - bo / (l * 0.45)) + 0.0006;
                        best = max(best, 0.85 * (1.0 - smoothstep(bw * 0.35, bw, bside)));
                    }
                }
                return best;
            }

            // The wall's colour round here, softened (a few texels, so its grid lines do not show inside).
            float3 GrabSoft(float2 uv)
            {
                float2 px = _SkillBreachGrab_TexelSize.xy * 5.0;
                return (tex2D(_CameraOpaqueTexture, uv).rgb * 2.0
                    + tex2D(_CameraOpaqueTexture, uv + float2(px.x, px.y)).rgb + tex2D(_CameraOpaqueTexture, uv + float2(-px.x, px.y)).rgb
                    + tex2D(_CameraOpaqueTexture, uv + float2(px.x, -px.y)).rgb + tex2D(_CameraOpaqueTexture, uv + float2(-px.x, -px.y)).rgb) / 6.0;
            }

            float4 frag(v2f i) : SV_Target
            {
                gN = normalize(float3(_Normal.x, 0, _Normal.z));
                gU = normalize(cross(float3(0, 1, 0), gN));
                bool top = _Surface > 0.5;
                // The pixel on the stone's surface it lies on.
                float3 P0 = i.world;
                if (top) P0.y = _Box.x;
                else P0 -= gN * dot(P0 - _Origin.xyz, gN);
                float3 f0 = Frame(P0);
                if (top ? f0.z < 0 : (P0.y > _Box.x || P0.y < _Box.y)) discard;

                float2 uv = i.grab.xy / i.grab.w;
                float3 under = tex2D(_CameraOpaqueTexture, uv).rgb;
                float keep = 1.0 - _Heal;
                float d0 = Depth(f0.xy);
                bool broken = d0 > f0.z + 0.002;
                if (_Debug > 0.5) return broken ? float4(1, 0, 0, 1) : float4(0, 0, 1, 1);

                float2 c0 = Unfold(P0);
                float R0 = RimRadius(c0);
                if (!broken)
                {
                    // Unbroken stone: the cracks, the grit thrown out round the crater, a dark line where it breaks off.
                    float crack = Cracks(c0, R0) * keep;
                    float r = length(c0);
                    float grit = smoothstep(R0 * 1.8, R0 * 1.02, r) * (0.5 + 0.5 * Noise2(c0 * 7.0 + 3.0)) * keep;
                    const float e = 0.012;
                    float near = 0;
                    if (top)
                    {
                        near = max(max(Depth(f0.xy + float2(e, 0)) - f0.z, Depth(f0.xy - float2(e, 0)) - f0.z), Depth(f0.xy) - (f0.z - e));
                    }
                    else
                    {
                        near = max(max(Depth(f0.xy + float2(e, 0)), Depth(f0.xy - float2(e, 0))), max(Depth(f0.xy + float2(0, e)), Depth(f0.xy - float2(0, e))));
                    }
                    float edge = near > 0.002 ? lerp(0.35, 1.0, saturate(near / 0.03)) : 0.0;
                    if (crack <= 0.01 && grit <= 0.02 && edge <= 0.0) discard;
                    float3 col = under * (1.0 - 0.18 * grit);
                    col = lerp(col, under * 0.28, crack * _Cracks.w);
                    col = lerp(col, under * 0.3, edge * 0.8);
                    // A fresh crack glows a moment, as far out along it as the glow has run (R196, the king's E1: it seeps
                    // out from the rim; the default runs all the way).
                    col += _Glow.rgb * _Glow.a * crack * 0.6 * saturate((_GlowFront - (r - R0 * 0.9)) / 0.06);
                    return float4(col, 1);
                }

                // Into the break: where the eye's ray meets stone (steps, then halving), or comes out of the open side.
                float3 V = normalize(i.world - _WorldSpaceCameraPos);
                float tB;
                bool hit, gone;
                IntoBreak(P0, V, tB, hit, gone);

                if (!hit)
                {
                    // Out through the bitten lip's open side (seen from above): the shadowed broken stone deep in the bite (what is
                    // past the edge there is not on the screen; sampling the screen elsewhere showed sky through the floor).
                    return float4(lerp(GrabSoft(uv), _Inside.rgb, _Inside.a) * _Tint.rgb * 0.42, 1);
                }

                float3 Ph = P0 + V * tB;
                float3 fh = Frame(Ph);
                float depth = max(0, fh.z);
                // The broken face's slope there, turned to the world (out of the stone: the face's way plus the bowl's).
                const float ee = 0.008;
                float gx = (Depth(fh.xy + float2(ee, 0)) - Depth(fh.xy - float2(ee, 0))) / (2.0 * ee);
                float gy = (Depth(fh.xy + float2(0, ee)) - Depth(fh.xy - float2(0, ee))) / (2.0 * ee);
                float3 Nw = normalize(gN + gU * gx + float3(0, 1, 0) * gy);

                // Lit as each broken face turns to the sun, against the surface it broke out of (the grabbed colour is
                // already lit), never brighter than it; shadowed where the stone is in the way.
                float3 L = normalize(_MainLightPosition.xyz + float3(0, 1e-4, 0));
                float3 Nsurf = top ? float3(0, 1, 0) : gN;
                float faceLit = saturate(dot(Nsurf, L) * 0.75 + 0.25);
                float lit = clamp(saturate(dot(Nw, L) * 0.75 + 0.25) / max(faceLit, 0.05), 0.62, 1.15);
                float sunShade = 1.0;
                [loop] for (int k = 1; k <= 10; k++)
                {
                    float3 Sp = Ph + L * (k * 0.03) + Nw * 0.004;
                    if (Out(Sp)) break;
                    if (Solid(Sp)) { sunShade = 0.78; break; }
                }
                // How deep in it is: in from the face, and (seen from above) down from the top too.
                float deep = saturate(depth / max(_Crater.y, 0.05));
                if (top) deep = max(deep, saturate((_Box.x - Ph.y) / 0.2));
                float ao = lerp(1.0, 0.66, pow(deep, 0.8));
                // 10-25 (승규 님: "밖에 금색으로 칠해진 부분도 부서지고"): a face with a skin of its own (the board's brass
                // trim) shows what is under it past its thickness (the square's wood).
                float under2 = top ? (_Box.x - Ph.y) : depth;
                float3 mat = lerp(GrabSoft(uv), _Inside.rgb, _Inside.a * saturate((max(depth, under2) - _Skin) / 0.012)) * _Tint.rgb;
                float grain = 0.74 + 0.5 * Noise2(fh.xy * 26.0 + 5.1) * (0.55 + 0.45 * Noise2(fh.xy * 9.0 + 1.3));
                float3 col = mat * grain * lit * sunShade * ao;
                // The chipped edge of the break: a thin pale band right inside the surface.
                float lip = 1.0 - smoothstep(0.003, 0.018, top ? (_Box.x - Ph.y) : depth);
                col = lerp(col, under * 0.95, lip * 0.7);
                // A fresh break glows a moment, deep in round the blade.
                col += _Glow.rgb * _Glow.a * deep * deep * _GlowInside;
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
