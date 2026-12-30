// Shiny creatures and their cans (reference: Shinny creatures.mp4 / Shinny Cans.mp4): the object keeps its own
// texture but glows - a hot yellow-white rim around the silhouette, a warm fill over the whole body and a slow
// pulse, so the label/face shows through when the glow dips.
//
// Same trick as CanEmAll/Creature Wounds: the renderer keeps its normal URP/Lit material and this one is appended
// as an extra material only on shiny objects. It redraws the mesh on top additively (ZWrite Off), so normal
// creatures and cans pay nothing.
Shader "CanEmAll/Shiny Glow"
{
    Properties
    {
        [HDR] _RimColor ("Rim Glow", Color) = (1.9, 1.35, 0.35, 1)
        [HDR] _FillColor ("Body Glow", Color) = (0.55, 0.42, 0.08, 1)
        _RimPower ("Rim Sharpness", Range(0.5, 8)) = 2.2
        _PulseSpeed ("Pulse Speed", Float) = 3.2
        _PulseAmount ("Pulse Depth", Range(0, 1)) = 0.55
        _PulseWave ("Pulse Wave (per metre)", Float) = 2.5
        _TintColor ("Tint (multiplies the object first)", Color) = (1, 0.82, 0.22, 1)
        _TintAmount ("Tint Amount", Range(0, 1)) = 0
    }
    SubShader
    {
        // Drawn right after the opaque pass; kept below 2450 so the pickup outline still treats the object as opaque.
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+400" }
        // 1) Tint: multiplies what is already drawn (the label) towards gold, so the glow stays saturated instead of washing out.
        Pass
        {
            Name "ShinyTint"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend DstColor Zero
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _FillColor;
                half _RimPower;
                half _PulseSpeed;
                half _PulseAmount;
                half _PulseWave;
                half4 _TintColor;
                half _TintAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }
            half4 frag(Varyings input) : SV_Target { return half4(lerp(half3(1, 1, 1), _TintColor.rgb, _TintAmount), 1); }
            ENDHLSL
        }
        // 2) Glow: additive rim + body light with a slow pulse.
        Pass
        {
            Name "ShinyGlow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend One One
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _FillColor;
                half _RimPower;
                half _PulseSpeed;
                half _PulseAmount;
                half _PulseWave;
                half4 _TintColor;
                half _TintAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1 - saturate(dot(normal, view)), _RimPower);
                // Glow breathes and a soft band travels up the body.
                half wave = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed - input.positionWS.y * _PulseWave);
                half pulse = 1 - _PulseAmount * wave;
                half3 glow = (_FillColor.rgb + _RimColor.rgb * rim) * pulse;
                return half4(glow, 1);
            }
            ENDHLSL
        }
    }
}
