// R1123 12-27 · softens the followed reflections (JewelFloor.shader), as Shaders/Look3/Look3Mirror.shader does the hall's.
#ifndef JEWEL_FLOOR_SOFT_INCLUDED
#define JEWEL_FLOOR_SOFT_INCLUDED
struct Whole { float4 positionCS : SV_POSITION; };
Whole whole(uint id : SV_VertexID) { Whole o; o.positionCS = GetFullScreenTriangleVertexPosition(id); return o; }
TEXTURE2D(_JFFrom); TEXTURE2D(_JFWhere);
float4 _JFSize;

// taps out to `reach` times the lobe's half width, weighted by its long tails; only over the same floor
half4 Soften(float2 at, float2 way, float share, int taps, float reach)
{
    int2 p = (int2)at, last = (int2)_JFSize.xy - 1;
    half4 c = LOAD_TEXTURE2D(_JFFrom, p);
    if (c.a < 0.5) return c;
    float2 w0 = LOAD_TEXTURE2D(_JFWhere, p).rg;
    if (share < 0.5 && taps > 5)
    {
        // a lone pixel that met something its neighbours did not is a speck, not a reflection
        half3 low = 100, high = 0;
        [unroll] for (int m = 0; m < 4; m++)
        {
            half4 t = LOAD_TEXTURE2D(_JFFrom, clamp(p + int2(m == 0 ? 1 : m == 1 ? -1 : 0, m == 2 ? 1 : m == 3 ? -1 : 0), 0, last));
            if (t.a > 0.5) { low = min(low, t.rgb); high = max(high, t.rgb); }
        }
        if (high.r + high.g + high.b > 0) c.rgb = clamp(c.rgb, low, high);
    }
    float s = (c.a - 1) * lerp(1, w0.y, share);
    if (s < 0.3) return c;
    float grain = frac(52.9829189 * frac(dot(floor(at * float2(1.7, 1.3) + 11.0), float2(0.06711056, 0.00583715)))) - 0.5, n = 1;
    float3 sum = c.rgb;
    [loop] for (int k = 1; k <= taps; k++)
    {
        [unroll] for (int side = -1; side <= 1; side += 2)
        {
            float x = max((k + grain * 0.8) * reach / taps, 0.2);
            int2 q = p + (int2)round(way * (x * s * side));
            if (any(q < 0) || any(q > last)) continue;
            half4 t = LOAD_TEXTURE2D(_JFFrom, q);
            float w = t.a > 0.5 && abs(LOAD_TEXTURE2D(_JFWhere, q).r - w0.x) < 0.06 ? pow(1 + x * x, -1.5) : 0;
            sum += t.rgb * w;
            n += w;
        }
    }
    return half4(sum / n, c.a);
}
#endif
