Shader "Edge/OutpostTint" {
 Properties { _Color("Tint",Color)=(1,1,1,1) }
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
 struct Input { float4 p:POSITION; half3 n:NORMAL; half4 c:COLOR; };
 struct Output { float4 p:SV_POSITION; half3 c:COLOR; };
 Output vert(Input v) {
    Output o;
    o.p=TransformObjectToHClip(v.p.xyz);
    half3 rgb=v.c.rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
    rgb=rgb*rgb;
    #endif
    o.c=rgb*_Color.rgb*(0.57+0.51*saturate(dot(TransformObjectToWorldNormal(v.n),half3(.36,.8,-.47))));
    return o;
 }
 half4 frag(Output i):SV_Target { return half4(i.c,1); }
 ENDHLSL
 }
 }
}
