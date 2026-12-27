// The royal jewel workshop's claw shadow on the causeway (R1123, 2026-12-22): the warning of the claws that pick players, in
// place of the grey box's red mark. A flat quad under each claw (RoyalJewelWorkshopFx sizes it and sets these each frame):
// a round shade whose edge is exactly the reach of the jaws (_Edge of the quad's half), soft and faint while the claw hangs
// high, sharp and dark as it stops and falls, with the claw's own shape in it (its hub and three jaws, _Jaws long). Nothing
// is drawn past the causeway's sides (_Side: the quad's x from .. to, in uv). Plain alpha blend, pulled towards the camera.
Shader "ChessFight/VFX/Jewel Shade"
{
    Properties
    {
        _Color ("Shade (rgb) and how dark (a)", Color) = (0, 0, 0, .5)
        _Edge ("The reach's edge (of the quad's half)", Float) = .8
        _Soft ("How soft that edge is", Float) = .3
        _Jaws ("How far the jaws reach", Float) = .5
        _Side ("Drawn from / to (uv x)", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shade"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Side;
                float _Edge;
                float _Soft;
                float _Jaws;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings v;
                v.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                v.uv = a.uv;
                return v;
            }

            // one jaw: a tapering bar from the middle out along d
            float Jaw(float2 p, float2 d, float soft)
            {
                float along = dot(p, d), across = abs(p.x * d.y - p.y * d.x);
                float wide = lerp(.13, .05, saturate(along / max(_Jaws, .01)));
                return (1 - smoothstep(wide, wide + .04 + soft * .4, across)) * step(0, along) * (1 - smoothstep(_Jaws, _Jaws + .03 + soft * .4, along));
            }

            half4 frag(Varyings v) : SV_Target
            {
                clip(min(v.uv.x - _Side.x, _Side.y - v.uv.x));
                float2 p = v.uv * 2 - 1;
                float r = length(p);
                float disc = 1 - smoothstep(_Edge - _Soft, _Edge + .015, r);
                // the edge itself reads as a line once it is sharp
                float rim = smoothstep(_Edge - .13, _Edge - .03, r) * (1 - smoothstep(_Edge - .01, _Edge + .015, r)) * saturate(1 - _Soft * 5);
                float body = 1 - smoothstep(.24, .3 + _Soft * .5, r);
                body = max(body, Jaw(p, float2(0, 1), _Soft));
                body = max(body, Jaw(p, float2(.866, -.5), _Soft));
                body = max(body, Jaw(p, float2(-.866, -.5), _Soft));
                float a = saturate(disc * .55 + body * disc * .4 + rim * .35);
                return half4(_Color.rgb, _Color.a * a);
            }
            ENDHLSL
        }
    }
}
