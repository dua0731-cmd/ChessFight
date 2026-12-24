// R1142: the challenge banner's medal (GoalMedal): the light and the dark behind it (pass 0), its gold ring, beads and blue enamel
// (pass 1). Straight alpha, as UI Toolkit lays a picture. Lengths are the page's px, from the medal's middle, y up.
Shader "ChessFight/Goal Medal"
{
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    #define TURN 6.2831853
    // the element's width and height, the medal's middle from its left and bottom; time, swell, the medal's radius
    float4 _Frame, _Time4;
    #define T _Time4.x
    #define SWELL _Time4.y
    #define R _Time4.z

    float H1(float n) { return frac(sin(n * 127.1 + 11.7) * 43758.5453); }
    float H2(float x, float y) { return frac(sin(x * 127.1 + y * 311.7) * 43758.5453); }
    // smooth chance around the circle, n of them
    float Around(float turns, float n, float seed)
    {
        float x = frac(turns) * n, i = floor(x), f = x - i;
        return lerp(H1(fmod(i, n) + seed), H1(fmod(i + 1.0, n) + seed), f * f * (3.0 - 2.0 * f));
    }

    float4 Light(float2 p)
    {
        float r = length(p), a = atan2(p.y, p.x) / TURN, o = max(r - R + 4.0, 0.0) / 150.0;
        // broad beams and fine threads, turning against each other, each as long as it likes
        float beam = smoothstep(0.42, 0.80, Around(a + T * 0.010, 17.0, 3.0) * 0.6 + Around(a - T * 0.014, 11.0, 41.0) * 0.4);
        float thread = smoothstep(0.50, 0.88, Around(a - T * 0.018, 53.0, 17.0) * 0.55 + Around(a + T * 0.012, 37.0, 71.0) * 0.45);
        float reach = 0.45 + 0.55 * Around(a - T * 0.014, 11.0, 23.0);
        float rays = (beam * 0.85 + thread * (0.18 + 0.5 * beam)) * exp(-o * 1.5 / reach) * (1.0 - smoothstep(0.35 + 0.45 * reach, 0.55 + 0.6 * reach, o));
        float halo = 0.55 * exp(-o * 5.0) + 0.13 * exp(-o * 1.8), rim = 0.55 * exp(-o * 30.0);
        // dust carried outward
        float dust = 0.0;
        for (int k = 0; k < 2; k++)
        {
            float n = 22.0 + k * 8.0, v = 3.4 + k * 1.5;
            float2 q = float2((a + 0.5) * n, o * v - T * (0.20 + 0.07 * k)), c = floor(q);
            float w = fmod(c.x, n), s = H2(w + k * 37.0, c.y);
            float2 at = 0.25 + 0.5 * float2(H2(w + 9.0, c.y + k * 5.0), H2(w + 23.0, c.y + k * 7.0));
            float2 d = (q - c - at) * float2(TURN * r / n, 150.0 / v);
            dust += step(0.60, s) * exp(-dot(d, d) / (1.5 - 0.5 * k)) * (0.5 + 0.5 * sin(T * 2.6 + s * 40.0));
        }
        dust *= smoothstep(0.0, 0.12, o) * (1.0 - smoothstep(0.55, 1.05, o));
        float edge = 1.0 - smoothstep(0.72, 1.0, max(abs(p.x) / 320.0, abs(p.y) / 150.0));
        float power = (rays * 0.62 + halo * (1.0 + 0.5 * SWELL) + rim + dust * 1.1) * (1.0 + 0.35 * SWELL) * edge;
        float lit = 1.0 - exp(-power * 1.15);
        float3 c3 = lerp(float3(1.0, 0.47, 0.10), float3(1.0, 0.74, 0.30), smoothstep(0.0, 0.75, power));
        c3 = lerp(c3, float3(1.0, 0.93, 0.72), smoothstep(0.75, 1.9, power));
        // the dark it shines in
        float2 far = float2(p.x / 300.0, (p.y + 18.0) / 150.0);
        float all = 1.0 - (1.0 - lit) * (1.0 - 0.72 * (1.0 - smoothstep(0.15, 1.0, length(far))));
        return float4(c3 * lit / max(all, 1e-4), saturate(all + (H2(p.x, p.y) - 0.5) / 255.0));
    }

    float4 Medal(float2 p, float px)
    {
        float2 q = p / R, u;
        float r = length(q), aa = 0.75 * px / R;
        u = q / max(r, 1e-4);
        // the enamel: lit from the upper left, a chessboard under it, the ring's shadow on it, a glass over it
        float2 l = q - float2(-0.15, 0.35);
        float3 face = lerp(float3(0.007, 0.015, 0.045), float3(0.085, 0.175, 0.37), exp(-dot(l, l) * 1.5));
        float2 b = floor(float2(q.x + q.y, q.x - q.y) * 0.7071 * 4.2);
        face *= 1.0 + 0.18 * abs(fmod(b.x + b.y, 2.0)) * (1.0 - smoothstep(0.35, 0.85, r));
        face *= 1.0 - 0.75 * smoothstep(0.62, 0.86, r + 0.10 * u.y);
        face += 0.10 * float3(0.7, 0.85, 1.0) * smoothstep(0.0, 0.25, 0.70 - length(q - float2(0.0, 0.12))) * smoothstep(-0.02, 0.12, length(float2(q.x * 0.92, q.y + 0.42)) - 0.86);
        // the ring: a round bar, and beads in the groove within it
        float s = clamp((r - 0.925) / 0.075, -1.0, 1.0) * 0.92, groove = step(r, 0.85), metal = 1.0;
        float3 n = float3(u * s, sqrt(1.0 - s * s));
        if (groove > 0.5)
        {
            float at = (floor(atan2(q.y, q.x) / TURN * 72.0) + 0.5) / 72.0 * TURN;
            float2 d = (q - 0.815 * float2(cos(at), sin(at))) / 0.032;
            float in2 = 1.0 - dot(d, d);
            n = in2 > 0.0 ? float3(d, sqrt(in2)) : float3(u * 0.3, 0.4);
            metal = lerp(0.22, 1.0, smoothstep(0.0, 0.35, in2));
        }
        n = normalize(n);
        float2 back = 2.0 * n.z * n.xy;
        float env = 0.12 + 1.0 * smoothstep(-0.1, 0.75, back.y - 0.35 * back.x) + 0.30 * smoothstep(0.35, 0.9, -back.y);
        float3 h = normalize(normalize(float3(-0.45, 0.75, 0.62)) + float3(0.0, 0.0, 1.0));
        float3 gold = (float3(0.98, 0.58, 0.17) * env + float3(1.0, 0.88, 0.62) * 1.6 * pow(saturate(dot(n, h)), 60.0)) * metal;
        // a gleam across it now and then
        float g = (q.x * 0.8 + q.y * 0.6 - (fmod(T, 3.6) * 1.9 - 1.6)) * 7.0, gleam = exp(-g * g);
        gold *= 1.0 + 1.6 * gleam;
        face += 0.10 * gleam * float3(0.8, 0.9, 1.0);
        return float4(saturate(lerp(face, gold, smoothstep(0.775 - aa, 0.775 + aa, r))), 1.0 - smoothstep(1.0 - 2.0 * aa, 1.0, r));
    }
    ENDCG
    SubShader
    {
        ZTest Always
        ZWrite Off
        Cull Off
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return Light(i.uv * _Frame.xy - _Frame.zw); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return Medal(i.uv * _Frame.xy - _Frame.zw, _Time4.w); }
            ENDCG
        }
    }
    Fallback Off
}
