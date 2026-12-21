// R1127 4 The follow camera's round window (ChessFight.Game CameraCutaway): drawn in the follow camera's own frame after
// the transparent things, before post processing. A full-screen triangle (placed by vertex index); inside the circle,
// over every pixel whose surface is nearer than the cut (_CutDepth.x, view depth) and above the floor line
// (_CutDepth.y, world height), it lays the second camera's picture (_CutTex: the square _CutRect of the screen, drawn
// with its near plane at the cut - what lies past the things in front of the piece).
Shader "Hidden/ChessFight/Camera Cutaway"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Window"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CutTex);
            SAMPLER(s_linear_clamp_cutaway);
            float4 _CutRect;    // xy the window's corner on the screen (0..1, from the bottom left), zw its size
            float4 _CutCircle;  // xy the circle's centre on the screen, z its radius (screen heights), w width / height
            float4 _CutDepth;   // x the cut (view depth, m), y the floor line (world height, m), z fade 0..1, w the soft edge (share of the radius)
            float4 _CutRay;     // x the camera's height; the height of: y forward, z right x tan(half width), w up x tan(half height)

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                float2 off = (uv - _CutCircle.xy) * float2(_CutCircle.w, 1.0);
                float r = length(off);
                float edge = max(1e-4, _CutCircle.z * _CutDepth.w);
                float inCircle = 1.0 - smoothstep(_CutCircle.z - edge, _CutCircle.z, r);
                clip(inCircle * _CutDepth.z - 1e-3);

                float eye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                // in front of the cut (soft over 0.15 m), and over the floor line (the pixel's world height from its depth)
                float nearer = 1.0 - smoothstep(_CutDepth.x - 0.15, _CutDepth.x, eye);
                float2 ndc = uv * 2.0 - 1.0;
                float height = _CutRay.x + eye * (_CutRay.y + ndc.x * _CutRay.z + ndc.y * _CutRay.w);
                float above = smoothstep(_CutDepth.y - 0.05, _CutDepth.y + 0.05, height);
                float a = inCircle * nearer * above * _CutDepth.z;
                clip(a - 1e-3);

                float2 windowUV = (uv - _CutRect.xy) / max(_CutRect.zw, 1e-4);
                half3 colour = SAMPLE_TEXTURE2D(_CutTex, s_linear_clamp_cutaway, windowUV).rgb;
                return half4(colour, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
