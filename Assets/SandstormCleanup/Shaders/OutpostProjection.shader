Shader "Edge/Outpost Projection"
{
    Properties
    {
        _Color ("Projection",Color)=(.18,.95,1,1)
        _Rate ("Scan speed",Range(0,2))=.52
        _Spacing ("Lines per metre",Range(1,60))=19
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Rate;
                float _Spacing;
            CBUFFER_END
            struct Varying { float4 position:SV_POSITION; float height:TEXCOORD0; half light:TEXCOORD1; };
            Varying Vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Varying v;
                float3 w=TransformObjectToWorld(p);
                v.position=TransformWorldToHClip(w);
                v.height=w.y;
                v.light=.54h+.38h*saturate(dot(TransformObjectToWorldNormal(n),half3(.45,.81,-.36)));
                return v;
            }
            half4 Frag(Varying v):SV_Target
            {
                float phase=v.height-_Time.y*_Rate;
                half band=saturate(1-abs(frac(phase)-.5)*10);
                float stripe=v.height*_Spacing;
                half stripeFade=saturate(1-fwidth(stripe)*2);
                half scanLine=step(.78,frac(stripe))*stripeFade;
                return half4(_Color.rgb*(v.light+.19h*scanLine)+band*half3(.28,.39,.43),1);
            }
            ENDHLSL
        }
    }
}
