Shader "Can Em All/SciFi Barrier"
{
    // Waist-high energy-field panel: translucent blue tint, glowing hex grid,
    // random hex cells that pulse white, bright bottom/top edges and a sweeping scan.
    // Hex size is in metres (uses the object's scale), so panels of any width match.
    Properties
    {
        _Color ("Field Tint (A = opacity)", Color) = (0.22, 0.5, 1, 0.16)
        [HDR] _LineColor ("Hex Line Color", Color) = (0.55, 0.85, 1.6, 1)
        [HDR] _CellColor ("Lit Cell Color", Color) = (1.4, 1.6, 2.0, 1)
        [HDR] _EdgeColor ("Edge Glow Color", Color) = (0.5, 0.9, 2.2, 1)
        _HexSize ("Hex Size (m)", Float) = 0.21
        _LineWidth ("Line Width", Range(0.005, 0.2)) = 0.05
        _CellChance ("Lit Cell Chance", Range(0, 1)) = 0.12
        _PulseSpeed ("Cell Pulse Speed", Float) = 0.45
        _ScrollSpeed ("Vertical Scroll Speed", Float) = 0.0
        _ScanSpeed ("Scan Sweep Speed", Float) = 0.35
        _EdgeGlow ("Edge Glow Height (m)", Float) = 0.1
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.5
        _Alpha ("Master Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _LineColor;
                half4 _CellColor;
                half4 _EdgeColor;
                float _HexSize;
                float _LineWidth;
                float _CellChance;
                float _PulseSpeed;
                float _ScrollSpeed;
                float _ScanSpeed;
                float _EdgeGlow;
                float _FresnelPower;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uvMeters : TEXCOORD0;
                float4 sizeAndUV : TEXCOORD1; // xy = panel size (m), zw = 0..1 uv
                float3 normalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Returns xy = position inside the hex cell, zw = cell id.
            float4 HexGrid(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 hc = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - hc.xy * s, p - (hc.zw + 0.5) * s);
                return dot(h.xy, h.xy) < dot(h.zw, h.zw) ? float4(h.xy, hc.xy) : float4(h.zw, hc.zw + 0.5);
            }

            float HexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, float2(0.5, 0.8660254)), p.x); // 0.5 at the cell border
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float2 size = float2(length(m._m00_m10_m20), length(m._m01_m11_m21));
                OUT.uvMeters = IN.uv * size;
                OUT.sizeAndUV = float4(size, IN.uv);
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 size = IN.sizeAndUV.xy;
                float v01 = IN.sizeAndUV.w;
                float2 uvm = IN.uvMeters;

                // Hex grid
                float2 p = uvm / max(_HexSize, 0.01) + float2(0, _Time.y * _ScrollSpeed);
                float4 hex = HexGrid(p.yx); // flat-top hexes like the reference
                float d = HexDist(hex.xy);
                float edgeDist = 0.5 - d;
                float aa = fwidth(edgeDist) * 1.5;
                float lineMask = 1.0 - smoothstep(_LineWidth * 0.5, _LineWidth * 0.5 + aa, edgeDist);

                // Random pulsing cells
                float h = Hash21(hex.zw);
                float t = _Time.y * _PulseSpeed * (0.6 + h * 0.8) + h * 11.0;
                float cycle = floor(t);
                float f = frac(t);
                float on = step(Hash21(hex.zw + cycle * 7.31), _CellChance);
                float pulse = on * smoothstep(0.0, 0.2, f) * (1.0 - smoothstep(0.55, 1.0, f));
                float inner = 1.0 - smoothstep(0.36, 0.36 + aa, d);
                float cell = pulse * inner;

                // Scan sweep along the length
                float scan = frac(uvm.x * 0.2 - _Time.y * _ScanSpeed);
                scan = smoothstep(0.85, 1.0, scan) * 1.5;

                // Edge glow: strong at the base, thin bright line on top
                float heightM = v01 * size.y;
                float bottom = exp(-heightM / max(_EdgeGlow, 0.001));
                float top = exp(-(size.y - heightM) / max(_EdgeGlow * 0.35, 0.001));

                // Fresnel brightening at grazing angles
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float fres = pow(1.0 - saturate(abs(dot(normalize(IN.normalWS), viewDir))), _FresnelPower);

                float lineFade = lerp(1.0, 0.6, v01);
                float lines = lineMask * lineFade * (1.0 + scan);

                float3 rgb = _Color.rgb * _Color.a
                           + _LineColor.rgb * lines * 0.42
                           + _CellColor.rgb * cell * 0.38
                           + _EdgeColor.rgb * (bottom * 0.9 + top)
                           + _Color.rgb * fres * 0.6;

                float a = saturate(_Color.a + lines * 0.22 + cell * 0.28 + (bottom + top) * 0.35 + fres * 0.25);

                rgb = MixFogColor(rgb, half3(0, 0, 0), IN.fogFactor);
                return half4(rgb * _Alpha, a * _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
