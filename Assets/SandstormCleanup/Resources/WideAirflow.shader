Shader "Sandstorm/Wide Airflow"
{
    Properties
    {
        _Direction("Flow",Float)=1
        _Tint("Ring tint",Color)=(0.94,0.74,0.46,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Direction;
            CBUFFER_END
            struct Varyings { float4 positionCS:SV_POSITION; float4 flow:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION,float4 uv:TEXCOORD0)
            {
                Varyings o;
                float clock=_Time.y*_Direction*(1.25+uv.z*.7);
                p.x+=sin(clock*4+uv.z*17+uv.y*5)*.022*uv.y;
                o.positionCS=TransformObjectToHClip(p);
                o.flow=float4(uv.xy,uv.y+uv.z*4+clock,uv.w);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half2 st=i.flow.xy;
                half edge=1-st.x*st.x;
                half fade=saturate(st.y*12)*saturate((1-st.y)*2);
                half wave=frac(i.flow.z)*2-1;
                half pulse=1-wave*wave;
                // Match the dune tint of the Standard and Disc rings (sRGB).
                return half4(_Tint.rgb,edge*edge*fade*i.flow.w*(.12+.88*pulse*pulse));
            }
            ENDHLSL
        }
    }
}
