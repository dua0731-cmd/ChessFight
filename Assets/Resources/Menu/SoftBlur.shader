// R1135: a wide soft blur in a few small steps (dual filter): pass 0 halves a picture, pass 1 doubles it again. The hall behind the
// lobby's pages (LobbyStage.Backdrop.cs).
Shader "ChessFight/Menu Soft Blur"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always
        ZWrite Off
        Cull Off
        Blend Off

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        half3 Take(float2 uv) { return tex2D(_MainTex, uv).rgb; }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target
            {
                float2 h = _MainTex_TexelSize.xy;
                half3 c = Take(i.uv) * 4 + Take(i.uv - h) + Take(i.uv + h) + Take(i.uv + float2(h.x, -h.y)) + Take(i.uv - float2(h.x, -h.y));
                return half4(c / 8, 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            half4 frag(v2f_img i) : SV_Target
            {
                float2 h = _MainTex_TexelSize.xy * 0.5;
                half3 c = Take(i.uv + float2(-h.x * 2, 0)) + Take(i.uv + float2(h.x * 2, 0)) + Take(i.uv + float2(0, h.y * 2)) + Take(i.uv + float2(0, -h.y * 2))
                        + (Take(i.uv + h) + Take(i.uv - h) + Take(i.uv + float2(h.x, -h.y)) + Take(i.uv - float2(h.x, -h.y))) * 2;
                return half4(c / 12, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
