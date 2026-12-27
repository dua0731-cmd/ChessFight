// R1211: a plain see-through picture lying on the floor: what was drawn with Sprites/Default or URP's particle shader
// (the queen's squares of light, a star's inside, the shade of what is about to land, the plain lines and discs of
// SkillMarks). Texture times colour times vertex colour, blended by its alpha, and it is not lost under a carpet
// (SkillFloor.cginc). Both sets of property names, so the same blocks drive it.
Shader "ChessFight/Skill Flat"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _BaseMap ("Picture (URP's name)", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _BaseColor ("Colour (URP's name)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SkillFloor.cginc"

            sampler2D _MainTex, _BaseMap;
            float4 _MainTex_ST, _BaseMap_ST;
            float4 _Color, _BaseColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 floorAt : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = SkillFloorClip(mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz, o.floorAt);
                o.color = v.color;
                o.uv = float4(TRANSFORM_TEX(v.uv, _MainTex), TRANSFORM_TEX(v.uv, _BaseMap));
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                SkillFloorCut(i.floorAt, i.pos.xy);
                float4 c = tex2D(_MainTex, i.uv.xy) * tex2D(_BaseMap, i.uv.zw) * _Color * _BaseColor * i.color;
                c.a = saturate(c.a);
                return float4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
}
