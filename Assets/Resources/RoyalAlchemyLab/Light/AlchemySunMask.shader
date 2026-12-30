// R1122 12-30 (the user: "연금술실 전용 조명 세팅해"): the royal alchemy lab's sunlight seen along the sun's way, one texel a ray (the jewel
// workshop's JewelSunMask way): white where the ray misses the hall, dark where the ring wall stops it, white again where it
// comes in over the wall through the open top, with the shade of the still, the two towers and their flues in it. The hall is
// 80 m across and a shadow is drawn only 40 m far: past that the sun shone through the wall.
//   0 Mask   drawn once (again only if the sun or the hall turns)
//   1 Fade   that picture `_Weight` of the way from plain white: the way in and out of the hall
Shader "Hidden/ChessFight/VFX/Alchemy Sun Mask"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Out { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Out vert(uint id : SV_VertexID)
        {
            Out o;
            o.uv = float2((id << 1) & 2, id & 2);
            o.positionCS = float4(o.uv * 2 - 1, 0, 1);
            #if UNITY_UV_STARTS_AT_TOP
            o.positionCS.y = -o.positionCS.y;
            #endif
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Mask"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            float4 _At, _Right, _Up, _Way;     // the hall's frame: the picture's middle, its half sides (m), the sun's way (length 1)
            float4 _Hall;                      // x, z, inner radius, the wall's top y
            float4 _Look;                      // softness (m) of the wall's rim, of what stands in the hall; the wall's thickness; how many posts
            float4 _Posts[8], _Ends[8];        // x, z, radius; foot y, top y

            // Where the ray p + d t goes by an upright post: t in and out, metres it misses by (below 0: through it).
            float3 By(float3 p, float3 d, float2 c, float r)
            {
                float flat_ = max(length(d.xz), 1e-4);
                float2 n = d.xz / flat_, q = p.xz - c;
                float miss = abs(q.x * n.y - q.y * n.x), half_ = sqrt(max(r * r - miss * miss, 0)), mid = -dot(q, n);
                return float3((mid - half_) / flat_, (mid + half_) / flat_, miss - r);
            }

            half4 frag(Out i) : SV_Target
            {
                float2 q = i.uv * 2 - 1;
                float3 p = _At.xyz + _Right.xyz * q.x + _Up.xyz * q.y, d = _Way.xyz;
                float level = length(d.xz);                                 // a height's share across the ray
                float3 hall = By(p, d, _Hall.xy, _Hall.z + _Look.z);
                if (hall.z > 0 || p.y + d.y * hall.y > _Hall.w) return 1;   // beside the hall, or over all of it
                float2 over = p.xz + d.xz * ((_Hall.w - p.y) / min(d.y, -1e-3)) - _Hall.xy;
                float lit = 1 - smoothstep(-_Look.x, _Look.x, length(over) - _Hall.z);
                [loop] for (int k = 0; k < (int)_Look.w; k++)
                {
                    float3 by = By(p, d, _Posts[k].xy, _Posts[k].z);
                    float clear_ = max(by.z, level * max(p.y + d.y * by.y - _Ends[k].y, _Ends[k].x - (p.y + d.y * by.x)));
                    lit = min(lit, smoothstep(-_Look.y, _Look.y, clear_));
                }
                return half4(lit.xxx, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Fade"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_Mask);
            float _Weight;
            half4 frag(Out i) : SV_Target { return half4(lerp(half3(1, 1, 1), SAMPLE_TEXTURE2D_LOD(_Mask, sampler_LinearClamp, i.uv, 0).rgb, _Weight), 1); }
            ENDHLSL
        }
    }
    Fallback Off
}
