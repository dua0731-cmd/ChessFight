// Garden waterfalls (R279 sheets; R281: a thin curtain plus round streams, build_v25.py). Vertex colour carries the
// fall data so nothing depends on a second UV channel: r = across the lip 0..1, g = lip -> landing 0..1, b = a seed
// per stream, a = 1 for a stream, 0 for the curtain. UV0 = (metres across or round, metres along the flow).
// The water is clear at the lip (the scene behind is refracted) and takes in air as it falls, so streaks of white
// run down it; the curtain thins into strands while the streams stay whole and catch the light at their edges.
// R283 (승규 11-02: "where the fall meets the water it looks unnatural"): drawn after the water, so the water's depth
// hides what is under the surface; over the last half metre above the moat (_GardenFoot from
// GardenWaterInteraction) the water spreads, slows its streaks, takes the pool's turquoise and thins out unevenly.
// Also drawn with this shader: the carriage yard's and the tutorial moat's falling water (YardWaterfall, a copy of
// PR_GardenFallSheet), the plaza's jets (GC_jet) and the island fountain (PR_GardenFallFountain) - all with _Brink 0,
// the look above, unchanged.
//
// 12-04 (user, four pictures of the garden's weirs: "the falling layer looks empty in the water", "it floats", "it
// looks apart", "make it look like real water falling; now it is split into edges and boxes"): the weirs' and the
// spillway's falls (PR_GardenFallLower / Upper: _Brink 1 and its keyword _NAPPE, a variant of its own, so every other
// user of the shader compiles and draws exactly as before) are drawn by Nappe() below. Their mesh is water_tiers.py's:
// the drawdown over the crest (g = 0, 7 rows) and then the nappe, a projectile from the brink (g = the drop below the
// brink over the whole drop, UV0.y = _Speed x the water's time of flight from the brink, UV0.x metres across the bay,
// r 0..1 across the bay). The drawdown is not drawn here: RoyalWaterGardenBuilder.CrestWater lays the pool's own water
// over it, so the pool runs on to the brink; the nappe starts at the brink as that water bending over and falls on as
// ribbed clear water, then aerated, white where it strikes the pool.
Shader "ChessFight/Garden Fall Sheet"
{
    Properties
    {
        _Tint ("Clear water tint", Color) = (0.80, 0.95, 1.0, 1)
        _FoamColor ("Aerated water", Color) = (0.92, 0.97, 1.0, 1)
        _Speed ("Flow (m/s)", Float) = 3.4
        _Refraction ("Refraction", Range(0, 0.1)) = 0.03
        _Wobble ("Wobble (m)", Float) = 0.025
        _Aeration ("Aeration", Range(0, 1)) = 0.6
        _PoolTint ("Pool water at the foot", Color) = (0.66, 0.86, 1.0, 1)
        _FootHeight ("Foot blend height (m)", Float) = 0.55
        _FallHeight ("Own drop for the foot (m; 0 = the moat height _GardenFoot)", Float) = 0
        [Toggle(_NAPPE)] _Brink ("Weir nappe (the garden's weirs and spillway; 0 = the look above)", Float) = 0
        _ShallowColor ("Nappe: clear water (the pool's shallow tint)", Color) = (0.75, 0.92, 1.0, 1)
        _DeepColor ("Nappe: the pool's deep colour", Color) = (0.08, 0.42, 0.72, 1)
        _SkyColor ("Nappe: sky tint", Color) = (0.70, 0.86, 1.0, 1)
        _Reflection ("Nappe: reflection", Range(0, 1)) = 0.7
        _FresnelPower ("Nappe: fresnel power", Float) = 5
        _BrinkBody ("Nappe: pool colour carried over the brink", Range(0, 1)) = 0.5
        _Bend ("Nappe: how much its ribs bend what is behind", Range(0, 0.1)) = 0.03
        _Ribs ("Nappe: rib depth (m)", Float) = 0.01
        _Sheen ("Nappe: silver along the ribs", Range(0, 1)) = 0.3
        _NappeAir ("Nappe: air drawn in", Range(0, 1)) = 0.8
        _Tear ("Nappe: lower sheet torn into strands", Range(0, 1)) = 0.35
        _StrikeHeight ("Nappe: white water over the pool (m)", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _NAPPE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _FoamColor, _PoolTint;
                float _Speed, _Refraction, _Wobble, _Aeration, _FootHeight, _FallHeight;
                half4 _ShallowColor, _DeepColor, _SkyColor;
                float _Brink, _Reflection, _FresnelPower, _BrinkBody, _Bend, _Ribs, _Sheen, _NappeAir, _Tear, _StrikeHeight;
            CBUFFER_END
            float4 _GardenFoot;   // x: world height of the moat surface, w: 1 when set (GardenWaterInteraction)
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv0:TEXCOORD0; float4 color:COLOR; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float4 data:TEXCOORD3;
                float fog:TEXCOORD4;
            };
            float FallHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            // R440: a fall given its own drop (_FallHeight, the garden's tiered falls) finds its foot from its data - g, 0 at
            // the brink and 1 at the pool, times the drop - so it works in whichever pool it lands and wherever the zone is
            // placed (PITFALLS 36); the others use the moat height _GardenFoot as before.
            float FootAbove(float wsY, float fall) { return _FallHeight > 0 ? (1 - fall) * _FallHeight : wsY - _GardenFoot.x; }
            float FootOn() { return _FallHeight > 0 ? 1 : _GardenFoot.w; }
            float FallNoise(float2 p)
            {
                float2 a=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(FallHash(a),FallHash(a+float2(1,0)),f.x),lerp(FallHash(a+float2(0,1)),FallHash(a+1),f.x),f.y);
            }
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n=TransformObjectToWorldNormal(v.normalOS);
                float3 ws=TransformObjectToWorld(v.positionOS.xyz);
                // Ripples run down the water and grow as it falls. A nappe (_Brink) keeps still at the brink, where it
                // meets the pool's strip edge to edge.
                float wobble=_Wobble*(0.2+v.color.g)*lerp(1.0,saturate(v.color.g*25.0),_Brink);
                ws+=n*sin(v.uv0.x*2.1+v.uv0.y*1.9-_Time.y*_Speed*1.3+v.color.b*6.2831853)*wobble;
                // At the foot the water breaks up and pushes outward a little as it hits the pool.
                float low=FootOn()*saturate(1-FootAbove(ws.y,v.color.g)/max(_FootHeight,0.05));
                ws+=n*low*low*0.12*sin(v.uv0.x*5.3-_Time.y*7.0+v.color.b*11.0);
                o.positionWS=ws; o.normalWS=n;
                o.positionCS=TransformWorldToHClip(ws);
                o.uv=v.uv0; o.data=v.color;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // The weirs' and the spillway's nappe (_Brink 1, 12-04; see the header). Top to bottom:
            //  - the brink: the pool's water bending over - its colours (the pool's deep colour over the shallow tint of
            //    what lies behind, the sky by fresnel), so it goes on from the strip without an edge;
            //  - the sheet: clear water thinning as it speeds up (4 cm at the brink, under 1 cm at the pool), ribbed along
            //    the flow (a height field turned into the normal with screen derivatives - the mesh has no tangents), what
            //    stands close behind it (the weir's own wall) seen through it bent by the ribs, silver along the ribs;
            //  - lower down: air drawn in, white streaks riding with the water, the thinnest sheet torn into strands;
            //  - the foot: white water over the last _StrikeHeight; the pool's depth cuts it off at its moving surface.
            // Everything scrolled by _Time x _Speed rides with the water (UV0.y is _Speed x the time of flight), so the
            // streaks stretch as the water speeds up. Only what stands close behind the sheet is refracted: the opaque
            // texture has no transparent water in it, so where a pool lies behind, the sheet is a veil over what is
            // really drawn there instead.
            half4 Nappe(Varyings i, bool front)
            {
                float side=i.data.r, fall=i.data.g, seed=i.data.b;
                if (fall<1e-4) discard;                                    // the drawdown: CrestWater's strip is there
                float d=saturate(fall);
                float ux=i.uv.x;
                float flow=i.uv.y-_Time.y*_Speed;                          // rides with the water
                float fw=max(fwidth(ux),1e-5);                             // metres across a pixel: fade the fine detail
                float lod3=saturate(1.5-fw*17.0*2.0), lod4=saturate(1.5-fw*40.0*2.0);
                float n1=FallNoise(float2(ux*1.7+seed*17.0,flow*0.8));     // broad patches: air, tearing
                float n2=FallNoise(float2(ux*6.5+seed*31.0,flow*0.6));     // ribs, long from the brink down
                float n3=lerp(0.5,FallNoise(float2(ux*17.0+seed*7.0,flow*1.5)),lod3);
                float n4=lerp(0.5,FallNoise(float2(ux*40.0+seed*3.0,flow*3.5)),lod4);
                float nt=FallNoise(float2(ux*4.0+seed*5.0,flow*1.3));
                // The surface: ribs along the flow, deeper as the sheet stretches; small waves crossing it near the brink.
                float rib=(n2-0.5)*0.55+(n3-0.5)*0.3+(n4-0.5)*0.15;
                float crossing=sin(flow*18.0+n1*5.0+ux*0.7)*(1-smoothstep(0.0,0.3,d));
                float h=rib*_Ribs*lerp(0.3,1.0,smoothstep(0.0,0.4,d))+crossing*_Ribs*0.15;
                float3 ng=normalize(i.normalWS)*(front?1:-1);
                float3 dpdx=ddx(i.positionWS), dpdy=ddy(i.positionWS);
                float3 r1=cross(dpdy,ng), r2=cross(ng,dpdx);
                float det=dot(dpdx,r1);
                float3 grad=(det<0?-1.0:1.0)*(ddx(h)*r1+ddy(h)*r2);
                float3 n=normalize(abs(det)*ng-grad);
                // Light, as the pool's shader lights its water.
                Light sun=GetMainLight();
                half shade=1.0;   // no shadows here (the pool darkens its own by at most a fifth)
                half3 V=normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndv=saturate(dot(n,V));
                half fres=0.02+0.98*pow(1-ndv,_FresnelPower);
                half3 env=GlossyEnvironmentReflection(reflect(-V,n),0.06h,1.0h);
                half3 sky=lerp(_SkyColor.rgb,env,0.65);
                half lambert=saturate(dot(n,sun.direction))*0.3+0.7;
                half3 deep=_DeepColor.rgb*lambert*shade*sun.color;
                // What is behind: bent by the ribs when it stands close behind the sheet, never something in front of it.
                float2 suv=GetNormalizedScreenSpaceUV(i.positionCS);
                float surface=LinearEyeDepth(i.positionCS.z,_ZBufferParams);
                float3 bend=TransformWorldToViewDir(n-ng);
                float2 ruv=suv+bend.xy*_Bend*saturate(4.0/surface);
                float rscene=LinearEyeDepth(SampleSceneDepth(ruv),_ZBufferParams);
                if (rscene<surface) { ruv=suv; rscene=LinearEyeDepth(SampleSceneDepth(suv),_ZBufferParams); }
                half nearBehind=1-smoothstep(0.6,1.4,rscene-surface);
                half3 behind=SampleSceneColor(ruv);
                // Clear water: as thick as the strip's at the brink (the pool's colour goes on over it), thinning fast.
                half body=_BrinkBody*(1-smoothstep(0.0,0.25,d))+0.08;
                half ribLine=smoothstep(0.62,0.85,n2*0.5+n3*0.5)*smoothstep(0.03,0.35,d);
                half reflectW=saturate(fres*_Reflection+_Sheen*ribLine);
                half3 clearNear=lerp(lerp(behind*_ShallowColor.rgb,deep,body),sky,reflectW);
                half3 clearFar=lerp(_ShallowColor.rgb*0.85,sky,saturate(reflectW+0.15));
                half3 clear=lerp(clearFar,clearNear,nearBehind);
                // Air drawn in as it falls, in streaks that ride down with the water; frothier along the piers.
                float across=i.uv.x/max(side,1e-3);
                float toPier=min(i.uv.x,max(across-i.uv.x,0.0));
                float air=smoothstep(0.2,0.85,d+(n1-0.5)*0.45)*_NappeAir;
                air=max(air,(1-smoothstep(0.0,0.3,toPier))*smoothstep(0.1,0.6,d)*0.6);
                float streak=smoothstep(0.5,0.85,n2*0.5+n3*0.3+n4*0.2);
                float white=saturate(air*(0.35+0.9*streak));
                // White water where it strikes the pool, frayed upward.
                float above=FootAbove(i.positionWS.y,fall);                // metres over the pool
                float strike=1-smoothstep(0.0,_StrikeHeight,above+(n2-0.5)*0.12+(n4-0.5)*0.06);
                white=max(white,strike*(0.7+0.3*n3));
                half3 aerated=_FoamColor.rgb*(0.78+0.22*saturate(dot(n,sun.direction)))*lerp(0.85,1.0,shade);
                half3 c=lerp(clear,aerated,white);
                half spec=pow(saturate(dot(n,normalize(sun.direction+V))),200)*3.0*shade;
                c+=sun.color*spec*(1-0.7*white);
                // Close behind (the weir's own wall) the sheet draws it, so it is all but opaque; far behind it is a veil.
                half clearA=lerp(saturate(0.25+0.5*fres+0.5*reflectW),0.94,nearBehind);
                // The thinnest, lowest sheet tears into strands.
                half tear=smoothstep(0.6,0.95,d)*_Tear*smoothstep(0.6,0.78,n1*0.45+nt*0.55)*(1-strike);
                half alpha=lerp(clearA,1.0,white)*(1-tear);
                return half4(MixFog(c,i.fog),alpha);
            }
            half4 frag(Varyings i, bool front:SV_IsFrontFace):SV_Target
            {
                #if defined(_NAPPE)
                    return Nappe(i,front);
                #else
                float side=i.data.r, fall=i.data.g, seed=i.data.b, jet=i.data.a;
                float flow=i.uv.y-_Time.y*_Speed*(0.85+0.3*seed);            // features travel down
                float n1=FallNoise(float2(i.uv.x*3.5+seed*17.0,flow*0.45));
                float n2=FallNoise(float2(i.uv.x*9.0+seed*31.0,flow*1.2));
                float n3=FallNoise(float2(i.uv.x*23.0+seed*7.0,flow*3.1));
                // Air is drawn in as the water falls: clear at the lip, streaked white lower down.
                float air=saturate(fall*1.1-0.12+(n1-0.5)*0.6)*_Aeration;
                float streak=smoothstep(0.5,0.9,n2*0.6+n3*0.4);
                float white=saturate(air*(0.45+0.7*streak));
                // The curtain thins into strands as it falls; the streams stay whole.
                float strands=lerp(1.0,smoothstep(0.38,0.62,n1*0.65+n2*0.35),(1-jet)*smoothstep(0.1,0.55,fall));
                half3 normal=normalize(i.normalWS)*(front?1:-1);
                float2 suv=GetNormalizedScreenSpaceUV(i.positionCS);
                half3 behind=SampleSceneColor(suv+(float2(n2,n3)-0.5)*_Refraction);
                Light sun=GetMainLight();
                half3 V=normalize(GetWorldSpaceViewDir(i.positionWS));
                half fres=pow(1-saturate(abs(dot(normal,V))),3);
                half spec=pow(saturate(dot(normal,normalize(sun.direction+V))),80)*(0.4+0.6*n3);
                half3 glass=behind*_Tint.rgb+_Tint.rgb*fres*0.35;
                half3 aerated=_FoamColor.rgb*(0.78+0.22*saturate(dot(normal,sun.direction)));
                half3 c=lerp(glass,aerated,white)+sun.color*spec*0.6;
                // Near the pool the water takes its colour and thins out unevenly into it, instead of ending on a line.
                float above=FootAbove(i.positionWS.y,fall)/max(_FootHeight,0.05);
                half footOn=FootOn();
                half pool=footOn*saturate(1-above);
                c=lerp(c,behind*_PoolTint.rgb+_PoolTint.rgb*0.12,pool*0.7);
                half sink=lerp(1.0,smoothstep(0.0,0.35+0.5*n2,above+(n1-0.5)*0.3),footOn);
                // A veil of a curtain, fuller streams; frayed curtain sides and a soft foot.
                half edge=lerp(smoothstep(0.0,0.06+n3*0.05,side)*smoothstep(1.0,0.94-n3*0.05,side),1.0,jet);
                half foot=(1-smoothstep(0.94,1.0,fall+(n2-0.5)*0.04))*sink;
                half body=lerp(0.35,0.92,jet);
                half alpha=saturate(body*strands*edge*foot*lerp(0.8,1.0,white)+fres*jet*0.1);
                return half4(MixFog(c,i.fog),alpha);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
