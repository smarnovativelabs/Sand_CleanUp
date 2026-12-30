Shader "CanEmAll/Vacuum Airflow"
{
    Properties { _BaseColor("Tint", Color) = (1, 0.98, 0.92, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                output.uv=input.uv; output.color=input.color*_BaseColor;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half edge=saturate(1-abs(input.uv.y*2-1));
                half tip=smoothstep(0,.12,input.uv.x)*smoothstep(0,.18,1-input.uv.x);
                // A wider soft core stays readable against the bright factory floor.
                return half4(input.color.rgb*2.2h,input.color.a*smoothstep(0,.7h,edge)*tip);
            }
            ENDHLSL
        }
    }
}
