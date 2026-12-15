Shader "Sandstorm/City Sand"
{
 Properties {
  _BaseMap("Clean texture",2D)="white"{}
  _BaseColor("Clean color",Color)=(1,1,1,1)
  _SandMask("Sand mask",2D)="white"{}
  [HideInInspector] _PavingCoverage("Remaining paving dust",2D)="white"{}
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
 #include_with_pragmas "CitySandForward.hlsl"
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
