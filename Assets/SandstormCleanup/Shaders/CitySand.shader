Shader "Sandstorm/City Sand"
{
 Properties {
  _BaseMap("Clean texture",2D)="white"{}
  _BaseColor("Clean color",Color)=(1,1,1,1)
  _SandMask("Sand mask",2D)="white"{}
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
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 TEXTURE2D(_SandMask); SAMPLER(sampler_SandMask);
 float _SandRevealAmount;
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST; half4 _BaseColor; half4 _SandColor;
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
 half amount=SAMPLE_TEXTURE2D(_SandMask,sampler_SandMask,i.sandUV).r;
 // Vertical facades retain recognizable building colors; horizontal roofs hold the thick coating.
 amount*=lerp(.38h,1.0h,saturate(normalize(i.normalWS).y));
 half grain=frac(sin(dot(floor(i.positionWS.xz*22),float2(12.9898,78.233)))*43758.5453);
 half ripple=sin(i.positionWS.x*3.1+i.positionWS.z*.8+sin(i.positionWS.z*.7))*.035;
 half3 clean=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 half3 sand=_SandColor.rgb*(.93+grain*.12+ripple);
 half3 albedo=lerp(clean,sand,smoothstep(0,1,amount));
 half3 n=normalize(i.normalWS);Light light=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
 half3 lighting=SampleSH(n)+light.color*(saturate(dot(n,light.direction))*light.shadowAttenuation);
 half3 lit=albedo*lighting;
 lit=lerp(lit,half3(.1,1,.8),saturate(_SandRevealAmount)*smoothstep(.01,.16,amount));
 return half4(MixFog(lit,i.fog),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
