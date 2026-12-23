Shader "ChessFight/CourtStamp"
{
    Properties
    {
        _MainTex ("Art", 2D) = "white" {}
        _Opacity ("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Opacity;
            struct vertexInput { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct fragmentInput { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            fragmentInput vert(vertexInput v)
            {
                fragmentInput o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            half4 frag(fragmentInput i):SV_Target
            {
                half4 color = tex2D(_MainTex,i.uv);
                color.a *= _Opacity;
                return color;
            }
            ENDHLSL
        }
    }
}
