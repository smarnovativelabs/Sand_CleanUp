Shader "Sandstorm/First Person Vacuum"
{
    Properties
    {
        [MainTexture] _BaseMap("Atlas", 2D)="white" {}
        [MainColor] _BaseColor("Tint", Color)=(1,1,1,1)
        _SpecColor("Specular", Color)=(0.12,0.12,0.12,1)
        _Smoothness("Smoothness", Range(0,1))=0.22
        _Surface("Surface", Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex VacuumVertex
            #pragma fragment LitPassFragmentSimple
            #define BUMP_SCALE_NOT_SUPPORTED 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"
            Varyings VacuumVertex(Attributes input)
            {
                Varyings o=LitPassVertexSimple(input);
                // Reserve a thin slice next to the near plane for the handheld mesh.
                // Preserve XY, perspective, lighting, and depth ordering within the mesh.
                float nearZ=UNITY_NEAR_CLIP_VALUE*o.positionCS.w;
                o.positionCS.z=lerp(nearZ,o.positionCS.z,0.45);
                return o;
            }
            ENDHLSL
        }
    }
}
