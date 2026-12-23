// R1143: a mode's crest on the mode screen's card, lit (CrestArt). Four steps: the crest and the light behind it at twice the
// picture's size (0), what is brighter than white taken out small (1) and spread (2), the two put together with their cover (3).
// The light itself is ModeCrest.cginc.
Shader "ChessFight/Mode Crest"
{
    Properties
    {
        _MainTex ("What the step before drew", 2D) = "black" {}
        _Colour ("Colour, alpha", 2D) = "black" {}
        _Relief ("Normal xy, height, metal", 2D) = "gray" {}
        _Stuff ("Smoothness, openness, glass, dial", 2D) = "gray" {}
        _Spill ("The light that spills", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #pragma target 3.0
    sampler2D _MainTex, _Colour, _Relief, _Stuff, _Spill;
    float4 _MainTex_TexelSize, _Size, _Place, _Light, _Mode, _Key, _Glow, _Sky, _Ground, _Step;
    #define CREST_TEX(t, u) tex2D(t, u)
    #define CREST_LOD(t, u, l) tex2Dlod(t, float4(u, 0.0, l))
    #include "ModeCrest.cginc"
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
            float4 frag(v2f_img i) : SV_Target { return Crest(i.uv); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = 0;
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        float3 s = tex2Dlod(_MainTex, float4(i.uv + (float2(x, y) - 1.5) * 2.0 * _MainTex_TexelSize.xy, 0, 0)).rgb;
                        c += s * smoothstep(0.75, 2.2, max(s.r, max(s.g, s.b)));
                    }
                return float4(c / 16.0, 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = 0;
                float all = 0;
                for (int k = -9; k <= 9; k++)
                {
                    float w = exp(-k * k / 28.0) + 0.35 * exp(-k * k / 4.0);
                    c += tex2Dlod(_MainTex, float4(i.uv + _Step.xy * k, 0, 0)).rgb * w;
                    all += w;
                }
                return float4(c / all, 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float4 c = 0;
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++) c += tex2Dlod(_MainTex, float4(i.uv + (float2(x, y) - 0.5) * _MainTex_TexelSize.xy, 0, 0)) * 0.25;
                return Finish(c, tex2D(_Spill, i.uv).rgb, i.pos.xy);
            }
            ENDCG
        }
    }
    Fallback Off
}
