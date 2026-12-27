// WayLineBake's: the world position of what is drawn, seen from above. Editor only.
Shader "Hidden/ChessFight/WayLineHeight"
{
    SubShader
    {
        Pass
        {
            Cull Back ZTest LEqual ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            v2f vert(float4 v : POSITION)
            {
                v2f o;
                float4 w = mul(unity_ObjectToWorld, float4(v.xyz, 1));
                o.world = w.xyz;
                o.pos = mul(UNITY_MATRIX_VP, w);
                return o;
            }
            float4 frag(v2f i) : SV_Target { return float4(i.world, 1); }
            ENDHLSL
        }
    }
}
