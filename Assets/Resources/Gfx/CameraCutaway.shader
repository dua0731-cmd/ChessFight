// R1127 4 The follow camera's round window (ChessFight.Game CameraCutaway): drawn in the follow camera's own frame after
// the transparent things, before post processing. A full-screen triangle (placed by vertex index); inside the circle,
// over every pixel whose surface is nearer than the piece (_CutDepth.x, view depth), it lays the second camera's picture
// (_CutTex: the square _CutRect of the screen, drawn with the obstacles that hide the piece taken out).
// R1127 5: no more near-plane cut nor floor line - the second camera draws the floor itself.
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
            float4 _CutDepth;   // x the piece's depth and a little behind it (view depth, m), y unused, z fade 0..1, w the soft edge (share of the radius)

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
                // nearer than the piece (soft over 0.1 m): what stands in front of it, and the floor in front of it, which
                // the second camera draws as well
                float nearer = 1.0 - smoothstep(_CutDepth.x - 0.1, _CutDepth.x, eye);
                float a = inCircle * nearer * _CutDepth.z;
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
