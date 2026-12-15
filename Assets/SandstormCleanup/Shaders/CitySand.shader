Shader "Sandstorm/City Sand"
{
 Properties {
  _BaseMap("Clean texture",2D)="white"{}
  _BaseColor("Clean color",Color)=(1,1,1,1)
  _SandMask("Sand mask",2D)="white"{}
  _WallCoverage("Wall sand coverage",Range(0,1))=.38
  [Toggle(_DUNE_SURFACE)] _MatchDunes("Match terrain sand",Float)=0
  [Toggle(_PATH_DUST)] _PathDust("Residual dust on paving",Float)=0
  [Toggle(_RAIL_DUST)] _RailDust("Light dust on rails and sleepers",Float)=0
  [Toggle(_ROAD_PAINT)] _RoadPaint("Road markings under sand",Float)=0
  [Toggle(_ROAD_BED)] _RoadBed("Sand over road",Float)=0
  _TrackBed("Track bed (centre Z, inner width, fade rate, dust)",Vector)=(0,0,0,0)
  _RailProfile("Rail dust (sleeper top Y, falloff, sleeper dust, rail dust)",Vector)=(0.614,24,0.42,0.24)
  _DuneMap("Dune texture",2D)="white"{}
  [Normal] _DuneNormal("Dune normal",2D)="bump"{}
  _SandColor("Sand color",Color)=(0.72,0.51,0.27,1)
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
 Name "ForwardLit"
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma shader_feature_local_fragment _ _DUNE_SURFACE _PATH_DUST _RAIL_DUST _ROAD_PAINT _ROAD_BED
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
 #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 TEXTURE2D(_SandMask); SAMPLER(sampler_SandMask);
 TEXTURE2D(_DuneMap); SAMPLER(sampler_DuneMap);
 TEXTURE2D(_DuneNormal); SAMPLER(sampler_DuneNormal);
 float _SandRevealAmount;
 #include "SandBrushRing.hlsl"
 float4 _MeshDigRing;
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST; float4 _DuneMap_ST; half4 _BaseColor; half4 _SandColor;
 half _WallCoverage;
 float4 _TrackBed, _RailProfile;
 CBUFFER_END
 struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float2 sandUV:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Varyings {float4 positionCS:SV_POSITION;float3 normalWS:TEXCOORD0;float3 positionWS:TEXCOORD1;float2 uv:TEXCOORD2;float2 sandUV:TEXCOORD3;float fog:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
 Varyings vert(Attributes a){
 Varyings o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 VertexPositionInputs p=GetVertexPositionInputs(a.positionOS.xyz);
 o.positionCS=p.positionCS;o.positionWS=p.positionWS;o.normalWS=TransformObjectToWorldNormal(a.normalOS);
 o.uv=TRANSFORM_TEX(a.uv,_BaseMap);o.sandUV=a.sandUV;o.fog=ComputeFogFactor(p.positionCS.z);return o;
 }
 half4 frag(Varyings i):SV_Target{
 #if defined(_PATH_DUST)
 // The paving atlas repeats across blocks. Keep the residual stain continuous across UV seams.
 half amount=SAMPLE_TEXTURE2D(_SandMask,sampler_SandMask,i.positionWS.xz/128.0).r;
 // Fade the extra gravel dust out before the adjacent paths.
 half edge=abs(i.positionWS.z-_TrackBed.x);
 half bed=saturate(1.0h-(edge-_TrackBed.y)*_TrackBed.z);
 amount=saturate(amount+bed*_TrackBed.w*lerp(.65h,1.0h,saturate(edge*.3h)));
 #else
 half amount=SAMPLE_TEXTURE2D(_SandMask,sampler_SandMask,i.sandUV).r;
 #endif
 #if defined(_ROAD_PAINT)
 // Reveal the road underneath covered paint. SandSurface supplies the live mask during cleaning.
 half4 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
 // Each narrow dash shares one valid texel with the asphalt directly beneath it.
 clip(min(paint.a-.5h,.65h-amount));
 half3 normal=NormalizeNormalPerPixel(i.normalWS);
 Light sun=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
 half3 color=paint.rgb*(SampleSH(normal)+sun.color*saturate(dot(normal,sun.direction))*sun.shadowAttenuation);
 return half4(MixFog(color,i.fog),1);
 #else
 // Vertical facades retain recognizable building colors; horizontal roofs hold the thick coating.
 #if !defined(_ROAD_BED)
 amount*=lerp(_WallCoverage,1.0h,saturate(normalize(i.normalWS).y));
 #endif
 #if defined(_RAIL_DUST)
 // Keep the running surfaces readable even when the cleaning mask is full.
 half rail=saturate((i.positionWS.y-_RailProfile.x)*_RailProfile.y);
 amount*=lerp(_RailProfile.z,_RailProfile.w,rail);
 #endif
 #if defined(_DUNE_SURFACE) || defined(_ROAD_BED)
 float2 duneUV=TRANSFORM_TEX(i.positionWS.xz,_DuneMap);
 half3 sand=SAMPLE_TEXTURE2D(_DuneMap,sampler_DuneMap,duneUV).rgb;
 #else
 // Include height on vertical faces so grains don't stretch into stripes.
 float2 sandPos=i.positionWS.xz+i.positionWS.y*float2(.47,.83)*(1-saturate(i.normalWS.y));
 half3 sand=_SandColor.rgb*SAMPLE_TEXTURE2D(_DuneMap,sampler_DuneMap,TRANSFORM_TEX(sandPos,_DuneMap)).rgb;
 #endif
 half3 clean=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 half3 albedo=lerp(clean,sand,smoothstep(0,1,amount));
 half3 n=NormalizeNormalPerPixel(i.normalWS);
 #if defined(_ROAD_BED)
 // Shading from the ramp joint should return gradually as the sand is removed.
 n=normalize(lerp(n,half3(0,1,0),smoothstep(.55h,.98h,amount)));
 #endif
 #if defined(_DUNE_SURFACE)
 // Match the matte Terrain/Lit layer and its per-pixel fog on the large meadow triangles.
 half3 fine=UnpackNormal(SAMPLE_TEXTURE2D(_DuneNormal,sampler_DuneNormal,duneUV));
 half3 tangent=normalize(cross(n,half3(0,0,1)));
 half3 detail=TransformTangentToWorld(fine,half3x3(tangent,cross(tangent,n),n));
 n=normalize(lerp(n,detail,smoothstep(0,1,amount)));
 InputData data=(InputData)0;
 data.positionWS=i.positionWS;
 data.normalWS=n;
 data.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
 data.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
 data.bakedGI=SampleSH(n);
 data.shadowMask=half4(1,1,1,1);
 data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
 albedo=lerp(albedo,half3(.1,1,.8),saturate(_SandRevealAmount)*smoothstep(.01,.16,amount));
 half3 lit=UniversalFragmentPBR(data,albedo,0,half3(0,0,0),0,1,half3(0,0,0),1).rgb;
 lit=MixFog(lit,InitializeInputDataFog(float4(i.positionWS,1),i.fog));
 #else
 Light light=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
 half3 lighting=SampleSH(n)+light.color*(saturate(dot(n,light.direction))*light.shadowAttenuation);
 half3 lit=albedo*lighting;
 #if !defined(_PATH_DUST)
 lit=lerp(lit,half3(.1,1,.8),saturate(_SandRevealAmount)*smoothstep(.01,.16,amount));
 #endif
 lit=MixFog(lit,i.fog);
 #endif
 #if !defined(_PATH_DUST)
 if(_MeshDigRing.w!=0)
     lit=SandBrushTint(lit,SandBrushOpacity(i.positionWS-_MeshDigRing.xyz,_MeshDigRing)*saturate(amount*24),_MeshDigRing.w);
 #endif
 return half4(lit,1);
 #endif
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
