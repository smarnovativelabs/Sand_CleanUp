Shader "Sandstorm/City Flags"
{
    Properties
    {
        _BaseMap("Clean texture", 2D) = "white" {}
        _BaseColor("Clean color", Color) = (1,1,1,1)
        _SandMask("Sand mask", 2D) = "white" {}
        _WallCoverage("Wall sand coverage", Range(0,1)) = .38
        _DuneMap("Dune texture", 2D) = "white" {}
        _SandColor("Sand color", Color) = (1,1,1,1)
        [Toggle(_RIDGE_FLAG)] _Ridge("Ridge Mining atlas", Float) = 0
        _WindStrength("Wave amplitude (fraction of width)", Range(0,.12)) = .067
        _WindSpeed("Wind speed", Range(0,3)) = 1
        _WindPhase("Phase offset", Range(0,6.283)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _DuneMap_ST;
            half4 _BaseColor, _SandColor;
            half _WallCoverage;
            float _WindStrength, _WindSpeed, _WindPhase;
        CBUFFER_END

        // UV islands select only fabric. Both meshes use local Z up and extend along -X.
        // The Ridge back face has mirrored U, so use local X for identical motion on both sides.
        void ApplyFlagWind(inout float3 pos, float2 uv)
        {
            #if defined(_RIDGE_FLAG)
                const float4 island = float4(.7508, .3545, .9992, .4992);
                const float poleX = -.067;
                const float width = 3.39;
            #else
                const float4 island = float4(.0065, .5081, .0924, .5513);
                const float poleX = .0367;
                const float width = 6.186;
            #endif
            UNITY_BRANCH
            if (all(uv >= island.xy) && all(uv <= island.zw))
            {
                float u = saturate((poleX - pos.x - .001) / width);
                float v = (uv.y - island.y) / (island.w - island.y);
                float time = _Time.y * _WindSpeed;
                float phase = 7.8 * u - 4.6 * time + .65 * v + _WindPhase;
                float gust = .8 + .2 * sin(1.17 * time + _WindPhase);
                float amplitude = width * _WindStrength * u * gust;
                pos.y += amplitude * (sin(phase) + .22 * sin(phase * 1.9 + v));
                pos.z += amplitude * .17 * sin(phase + 1.3);
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #define CITY_FLAG
            #pragma shader_feature_local _RIDGE_FLAG
            #include_with_pragmas "CitySandForward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex FlagShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _RIDGE_FLAG
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings FlagShadowVertex(Attributes a)
            {
                ApplyFlagWind(a.positionOS.xyz, a.texcoord);
                return ShadowPassVertex(a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex FlagDepthVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _RIDGE_FLAG
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings FlagDepthVertex(Attributes a)
            {
                ApplyFlagWind(a.position.xyz, a.texcoord);
                return DepthOnlyVertex(a);
            }
            ENDHLSL
        }
    }
}
