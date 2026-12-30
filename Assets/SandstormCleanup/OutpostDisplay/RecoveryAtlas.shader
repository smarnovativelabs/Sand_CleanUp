Shader "Edge/Recovery Atlas" {
 Properties {
 _MainTex("Finds", 2D)="white" {}
 _Color("Tint",Color)=(1,1,1,1) }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Color;
 CBUFFER_END
 TEXTURE2D(_MainTex);
 SAMPLER(sampler_MainTex);
 struct Input { float4 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0; };
 struct Output { float4 p:SV_POSITION; half3 c:COLOR; float3 uv:TEXCOORD0; };
 Output vert(Input v) {
    Output o;
    o.p=TransformObjectToHClip(v.p.xyz);
    half3 rgb=v.c.rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
    rgb=rgb*rgb;
    #endif
    // Blender studio lighting is encoded in vertex alpha at half intensity.
    o.c=rgb*_Color.rgb*(2.0h*v.c.a);
    // Untextured finds use their vertex colors directly.
    o.uv=float3(v.uv,step(0.0001, dot(v.uv, v.uv)));
    return o;
 }
 half4 frag(Output i):SV_Target {
    half3 map=SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).rgb;
    return half4(i.c*lerp(half3(1,1,1),map,i.uv.z),1); }
 ENDHLSL
 }
 }
}
