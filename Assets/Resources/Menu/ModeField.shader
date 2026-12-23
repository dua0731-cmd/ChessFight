// R1135: the field behind a mode's medallion on the lobby's mode card and the mode screen's two cards (LobbyArt.ModeEmblem),
// until the user's shots of the game are in: the kingdom's skyline over a chessboard that runs to the horizon. Drawn into a
// small picture of the card's own shape (Graphics.Blit), again as the board runs.
Shader "ChessFight/Mode Field"
{
    Properties
    {
        _High ("Sky, top", Color) = (0.16, 0.09, 0.05, 1)
        _Low ("Sky, at the horizon", Color) = (0.85, 0.52, 0.2, 1)
        _Far ("Towers, far", Color) = (0.42, 0.24, 0.12, 1)
        _Near ("Towers, near", Color) = (0.2, 0.11, 0.06, 1)
        _Light ("Board, light squares", Color) = (0.95, 0.84, 0.64, 1)
        _Dark ("Board, dark squares", Color) = (0.36, 0.2, 0.11, 1)
        _Size ("Picture (px)", Vector) = (500, 168, 0, 0)
        _Focus ("Medallion's middle (xy, 0..1), horizon, board's scale", Vector) = (0.6, 0.5, 0.42, 1)
        _Fade ("Fades in from the left over (xy)", Vector) = (0, 0.45, 0, 0)
        _Run ("How far the board has run", Float) = 0
        _Medal ("Medallion's radius, a share of the height", Float) = 0.6
    }
    SubShader
    {
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            Blend Off

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _High, _Low, _Far, _Near, _Light, _Dark, _Size, _Focus, _Fade;
            float _Run, _Medal;

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            // The squares, averaged over the pixel so the far ones do not shimmer (1 light, 0 dark).
            float Squares(float2 g)
            {
                float2 w = max(abs(ddx(g)), abs(ddy(g))) + 1e-4;
                float2 i = 2.0 * (abs(frac((g - 0.5 * w) / 2.0) - 0.5) - abs(frac((g + 0.5 * w) / 2.0) - 0.5)) / w;
                return 0.5 - 0.5 * i.x * i.y;
            }

            // A castle tower, lengths in medallion radii from the horizon: a parapet a little wider than its body, with
            // battlements or a pointed roof (and a pennant on that). tower: middle, half width, height, 0 battlements / 1 roof.
            float Tower(float2 q, float4 tower, float soft)
            {
                float x = abs(q.x - tower.x), h = tower.z, w = tower.y;
                float body = smoothstep(soft, -soft, max(x - w, q.y - h));
                float lip = smoothstep(soft, -soft, max(x - w * 1.26, max(q.y - h, h - w * 0.9 - q.y)));
                float teeth = step(0.42, abs(frac((q.x - tower.x) / (w * 1.26) * 1.5) - 0.5) * 2.0);
                float top = tower.w < 0.5 ? teeth * smoothstep(soft, -soft, max(x - w * 1.26, max(q.y - h - w * 0.42, h - 0.03 - q.y)))
                                          : smoothstep(soft, -soft, max((x * 2.0 + (q.y - h)) - w * 3.0, h - 0.03 - q.y));
                float pole = 0.0;
                if (tower.w > 1.5)
                {
                    float2 f = q - float2(tower.x, h + w * 3.0);
                    float wave = sin(f.x / w * 2.2 - _Run * 5.0) * 0.12 * w * saturate(f.x / w);
                    pole = smoothstep(soft, -soft, max(abs(f.x) - 0.012, max(-f.y - 0.1, f.y - w * 1.9)));
                    pole = max(pole, smoothstep(soft, -soft, max(abs(f.y - w * 1.45 + wave) - w * 0.45 * (1.0 - f.x / (w * 1.9)), max(-f.x, f.x - w * 1.9))));
                }
                return max(max(body, lip), max(top, pole));
            }

            // The castle round the medallion: near towers and the wall that joins them.
            #define TOWERS 8
            static const float4 Near[TOWERS] =
            {
                float4(-1.22, 0.115, 0.74, 2), float4(-1.62, 0.15, 0.42, 0), float4(-2.05, 0.10, 0.60, 1), float4(-2.62, 0.16, 0.36, 0),
                float4(1.20, 0.13, 0.52, 0), float4(1.52, 0.10, 0.78, 2), float4(0.55, 0.12, 0.9, 1), float4(-0.5, 0.13, 0.8, 0)
            };
            static const float4 Far[TOWERS] =
            {
                float4(-1.42, 0.10, 0.92, 1), float4(-1.86, 0.12, 0.72, 0), float4(-2.36, 0.09, 0.86, 1), float4(-2.95, 0.12, 0.62, 0),
                float4(1.36, 0.11, 0.94, 1), float4(1.72, 0.12, 0.60, 0), float4(1.04, 0.09, 0.66, 1), float4(-1.02, 0.10, 0.58, 0)
            };

            float Castle(float2 q, bool near, float soft)
            {
                float wall = near ? 0.20 : 0.34;
                float teeth = step(0.5, frac(q.x * (near ? 5.5 : 7.5))) * (near ? 0.055 : 0.04);
                float c = smoothstep(soft, -soft, q.y - wall - teeth);
                for (int k = 0; k < TOWERS; k++) c = max(c, Tower(q, near ? Near[k] : Far[k], soft));
                return c;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float aspect = _Size.x / _Size.y;
                float px = 1.0 / _Size.y;
                float2 p = float2(i.uv.x * aspect, i.uv.y);
                float2 focus = float2(_Focus.x * aspect, _Focus.y);
                float horizon = _Focus.z;

                // the sky, brightest low behind the medallion
                float up = saturate((p.y - horizon) / (1.0 - horizon));
                float side = exp(-pow((p.x - focus.x) * 0.95, 2.0));
                float3 c = lerp(_Low.rgb, _High.rgb, smoothstep(0.0, 1.0, up * 1.05 + (1.0 - side) * 0.45));

                // the castle, a paler row behind and the near one, with a few lit windows
                float x = p.x - focus.x, radius = _Medal;
                float2 q = float2(x, p.y - horizon) / radius;
                float soft = 0.75 * px / radius;
                float3 haze = lerp(_Far.rgb, _Low.rgb, 0.42 * side);
                c = lerp(c, lerp(haze, _Low.rgb, saturate(0.45 - q.y * 0.8)), Castle(q, false, soft));
                float near = Castle(q, true, soft);
                float window = 0.0;
                for (int k = 0; k < TOWERS; k++)
                {
                    float4 t = Near[k];
                    float2 a = abs(q - float2(t.x, t.z * 0.68)), b = abs(q - float2(t.x + t.y * 0.36, t.z * 0.36));
                    window = max(window, smoothstep(soft, -soft, max(a.x - t.y * 0.13, a.y - 0.045)));
                    if ((uint(k) & 1u) == 0u) window = max(window, smoothstep(soft, -soft, max(b.x - t.y * 0.12, b.y - 0.035)));
                }
                float3 wall = lerp(_Near.rgb, _Far.rgb, saturate(0.30 - q.y * 0.5));
                c = lerp(c, lerp(wall, _Low.rgb * 1.25, window * 0.85), near);

                // the board, running to the horizon
                float below = horizon - p.y;
                float z = 0.36 / max(below, 0.004);
                float2 g = float2(x * z * 2.2 * _Focus.w, z * 1.75 * _Focus.w + _Run);
                float3 board = lerp(_Dark.rgb, _Light.rgb, Squares(g));
                float lit = exp(-pow(x * 0.85, 2.0)) * 0.72 + 0.28;
                float dim = lerp(1.0, 0.52, smoothstep(0.0, 0.42, below));       // darker towards the viewer
                board *= lit * dim;
                board = lerp(board, _Low.rgb * 0.9, exp(-below * 15.0) * 0.75);   // the horizon's haze
                // the medallion's shade on it
                float2 s = float2((p.x - focus.x) / 0.62, (p.y - _Focus.y + 0.56) / 0.10);
                board *= 1.0 - 0.55 * exp(-dot(s, s));
                c = lerp(c, board, smoothstep(-px * 1.5, px * 1.5, below));

                // a little darker at the edges
                c *= 1.0 - 0.45 * pow(saturate(abs(i.uv.x * 2.0 - 1.0) * 0.55 + abs(i.uv.y * 2.0 - 1.0) * 0.5), 2.5);
                float alpha = _Fade.y > _Fade.x ? smoothstep(_Fade.x, _Fade.y, i.uv.x) : 1.0;
                return float4(c, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
