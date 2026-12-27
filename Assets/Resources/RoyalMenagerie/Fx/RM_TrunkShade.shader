// R1121 12-27 - the shade of a hunting elephant's trunk on the chess floor (RoyalMenagerieFx.Devices.cs), the warning of its
// grab in place of the grey box's red ring. A flat quad: a round shade whose edge is exactly how far the trunk reaches in
// (_Edge of the quad's half: T.GrabR), wide and faint while it follows somebody, close and dark once it has stopped, with
// the trunk's own shape in it: a band from the elephant's side (_From) that winds up in the middle.
Shader "ChessFight/VFX/Menagerie Trunk Shade"
{
    Properties
    {
        _Color ("What is left of the floor's light (rgb), how much of it (a)", Color) = (0.20, 0.25, 0.37, 0.5)
        _Edge ("The reach's edge (of the quad's half)", Float) = 0.8
        _Soft ("How soft that edge is", Float) = 0.3
        _From ("Where the trunk comes from (x, z), how far in it is", Vector) = (0, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shade"
            Tags { "LightMode" = "UniversalForward" }
            // taken from the floor's light as a shadow does: a dark film over sunlit marble stayed white
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _From;
                float _Edge;
                float _Soft;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.xyz);
                o.p = v.xz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 p = i.p;
                float r = length(p);
                float disc = 1 - smoothstep(_Edge - _Soft, _Edge + 0.02, r);
                // the trunk over it: from the elephant's side in to the middle, thinner to its end, and the coil it makes there
                float2 d = _From.xy;
                float along = dot(p, d), across = abs(p.x * d.y - p.y * d.x), blur = 0.03 + _Soft * 0.5;
                float wide = lerp(0.10, 0.20, saturate(along / _Edge));
                float band = (1 - smoothstep(wide, wide + blur, across)) * smoothstep(-0.02, 0.10, along);
                float coil = 1 - smoothstep(0.10, 0.10 + blur, abs(r - 0.17));
                float body = max(band, coil) * _From.z;
                // darkest at the edge's inside once it is close: the reach reads as a line
                float rim = smoothstep(_Edge - 0.20, _Edge - 0.03, r) * saturate(1 - _Soft * 4);
                float a = disc * saturate(0.86 + body * 0.14 + rim * 0.10);
                clip(a - 0.004);
                return half4(lerp(half3(1, 1, 1), _Color.rgb, _Color.a * a * ComputeFogIntensity(i.fog)), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
