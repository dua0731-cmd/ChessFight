// R1144: the depth of what the king's sword broke into the wall. SkillBreach.shader paints the crater on the whole wall's face,
// which stays the nearest thing in the depth buffer, so nothing inside it could be seen. This runs right after it on the same
// quads: where the crater shows (stencil bit 32) it puts the depth of the broken stone the eye's ray meets, and clears the bit.
// The sword drawn next (its own material, its own model) then stands in the crater and goes into the stone. No colour.
Shader "ChessFight/Skill Breach Depth"
{
    Properties
    {
        _Origin ("Where the sword went in (world, on the face)", Vector) = (0, 0, 0, 0)
        _Normal ("Out of the face (world, flat)", Vector) = (1, 0, 0, 0)
        _Box ("The platform: top (world y), bottom (world y)", Vector) = (0, -0.6, 0, 0)
        _Crater ("Crater: radius (m), depth (m), grown (0..1), seed", Vector) = (0.3, 0.17, 1, 0)
        _Surface ("Which quad: 0 the face, 1 the top", Float) = 0
        _Heal ("Healed (0 broken .. 1 gone)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-498" "RenderType" = "Opaque" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            ColorMask 0
            ZWrite On
            ZTest Always
            Cull Off
            Stencil { Ref 32 ReadMask 32 WriteMask 32 Comp Equal Pass Zero }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SkillBreach.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float ClipDepth(float3 world)
            {
                float4 c = mul(UNITY_MATRIX_VP, float4(world, 1));
                float z = c.z / c.w;
            #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES) || defined(SHADER_API_GLES3)
                z = z * 0.5 + 0.5;
            #endif
                return z;
            }

            float4 frag(v2f i, out float depth : SV_Depth) : SV_Target
            {
                gN = normalize(float3(_Normal.x, 0, _Normal.z));
                gU = normalize(cross(float3(0, 1, 0), gN));
                bool top = _Surface > 0.5;
                float3 P0 = i.world;
                if (top) P0.y = _Box.x;
                else P0 -= gN * dot(P0 - _Origin.xyz, gN);
                float3 f0 = Frame(P0);
                // Whole stone (a crack, the grit): its depth is the surface's own.
                float t = 0;
                if ((top ? f0.z >= 0 : (P0.y <= _Box.x && P0.y >= _Box.y)) && Depth(f0.xy) > f0.z + 0.002)
                {
                    bool hit, gone;
                    IntoBreak(P0, normalize(i.world - _WorldSpaceCameraPos), t, hit, gone);
                }
                depth = ClipDepth(P0 + normalize(i.world - _WorldSpaceCameraPos) * t);
                return 0;
            }
            ENDCG
        }
    }
}
