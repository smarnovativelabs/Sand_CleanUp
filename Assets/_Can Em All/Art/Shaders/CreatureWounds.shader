// Progressive skin-loss overlay for creatures (reference: Rec 1.mp4 ~0:41-0:50 — skull and ribcage show through
// torn, bloody skin, growing with every punch).
//
// Mobile design: the creature keeps its normal URP/Lit material; this shader is appended as an extra material
// only once a creature is hurt. It redraws the same skinned mesh on top (ZTest LEqual, ZWrite Off) and discards
// every pixel that is not wounded, so undamaged creatures cost nothing and there is no extra skeleton mesh,
// render texture or mesh cutting. Region data is baked per vertex by Can Em All > Bake Creature Wound Masks:
//   TEXCOORD2 (uv3): x = region (1 skull, 2 torso, 0 keeps skin), y = rib coordinate, z = lateral (sternum/spine)
//   TEXCOORD3 (uv4): xyz = rest-pose position / mesh height, w = eye/nose socket (< 1 inside)
// Up to four separate wounds (_WoundA-D: xyz = centre in the same rest space, w = radius, 0 = none) are driven
// per creature through a MaterialPropertyBlock; each hit opens a new one somewhere else and widens the old ones.
Shader "CanEmAll/Creature Wounds"
{
    Properties
    {
        _WoundA ("Wound A (centre, radius)", Vector) = (0, 0, 0, 0)
        _WoundB ("Wound B (centre, radius)", Vector) = (0, 0, 0, 0)
        _WoundC ("Wound C (centre, radius)", Vector) = (0, 0, 0, 0)
        _WoundD ("Wound D (centre, radius)", Vector) = (0, 0, 0, 0)
        _BoneColor ("Bone", Color) = (0.94, 0.91, 0.83, 1)
        _FleshColor ("Torn Flesh", Color) = (0.55, 0.04, 0.05, 1)
        _GapColor ("Between Ribs", Color) = (0.16, 0.015, 0.02, 1)
        _EdgeWidth ("Torn Edge Width", Range(0.002, 0.1)) = 0.02
        _NoiseScale ("Edge Noise Scale", Float) = 14
        _NoiseAmount ("Edge Noise Amount", Range(0, 0.1)) = 0.032
        _RibCount ("Rib Frequency", Float) = 3.2
        _SocketColor ("Socket", Color) = (0.13, 0.03, 0.03, 1)
        _CrackColor ("Crack", Color) = (0.42, 0.33, 0.27, 1)
        _CrackScale ("Crack Scale", Float) = 9
        _CrackAmount ("Crack Amount", Range(0, 1)) = 0.6
        _Roundness ("Edge Darkening (roundness)", Range(0, 1)) = 0.35
        _CrushProgress ("Crushing Skin Removal", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+1" }
        Pass
        {
            Name "Wounds"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WoundA;
                float4 _WoundB;
                float4 _WoundC;
                float4 _WoundD;
                half4 _BoneColor;
                half4 _FleshColor;
                half4 _GapColor;
                float _EdgeWidth;
                float _NoiseScale;
                float _NoiseAmount;
                float _RibCount;
                half4 _SocketColor;
                half4 _CrackColor;
                float _CrackScale;
                float _CrackAmount;
                float _Roundness;
                float _CrushProgress;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 region : TEXCOORD2;
                float4 rest : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float4 region : TEXCOORD1;
                float4 rest : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.region = input.region;
                output.rest = input.rest;
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            float WoundOpen(float4 wound, float3 p)
            {
                // Distance inside the wound's ragged rim (> 0 = skin gone). Radius 0 = unused slot.
                return wound.w > 0.0 ? wound.w - distance(p, wound.xyz) : -1.0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Two octaves of rest-space noise make the torn edge ragged but stable while the creature moves.
                float n = ValueNoise(input.rest.xyz * _NoiseScale) * 0.65 + ValueNoise(input.rest.xyz * _NoiseScale * 2.7) * 0.35;
                float jitter = (n - 0.5) * 2.0 * _NoiseAmount;

                float3 p = input.rest.xyz;
                float open = max(max(WoundOpen(_WoundA, p), WoundOpen(_WoundB, p)), max(WoundOpen(_WoundC, p), WoundOpen(_WoundD, p))) + jitter;
                // Punch wounds stay on skull/torso. Crushing strips every surface, including limbs.
                if (input.region.x < 0.5) open = -1.0;
                float peelNoise = ValueNoise(p * 7.0 + 3.1) * 0.7 + n * 0.3;
                float peel = _CrushProgress - (0.1 + 0.8 * saturate((peelNoise - .25) * 2.0));
                open = max(open, peel);
                clip(open);

                bool torso = input.region.x > 1.5;
                half3 color;
                if (open < _EdgeWidth)
                {
                    // Ragged raw skin around the hole, darker right at the tear.
                    color = _FleshColor.rgb * lerp(0.55, 1.0, open / _EdgeWidth);
                }
                else if (torso)
                {
                    // Ribs all round the torso; sternum in front and vertebrae behind sit on the centre line.
                    float rib = frac(input.region.y * _RibCount + 0.3);
                    float lateral = abs(input.region.z);
                    bool bone = (rib < 0.5 && lateral > 0.07) || lateral < 0.06;
                    color = bone ? _BoneColor.rgb : _GapColor.rgb;
                }
                else
                {
                    // Mottled bone, a little darker just inside the torn skin so the skull reads as recessed.
                    color = _BoneColor.rgb * lerp(0.78, 1.0, n) * lerp(0.78, 1.0, saturate((open - _EdgeWidth) * 25.0));

                    // Hairline cracks: thin ridges of a low-frequency noise, kept sparse by a second mask.
                    float ridge = 1.0 - abs(ValueNoise(input.rest.xyz * _CrackScale) * 2.0 - 1.0);
                    float crackLine = smoothstep(0.9, 0.975, ridge) * step(1.0 - _CrackAmount, ValueNoise(input.rest.xyz * _CrackScale * 0.45 + 7.3));
                    color = lerp(color, _CrackColor.rgb, crackLine * 0.85);

                    // Eye and nose sockets: dark holes with a soft shaded rim (the eyeballs stay on top).
                    float socket = input.rest.w;
                    float rim = 1.0 - smoothstep(1.0, 1.35, socket);
                    color *= lerp(1.0, 0.72, rim);
                    color = lerp(color, _SocketColor.rgb, 1.0 - smoothstep(0.82, 1.0, socket));
                }

                // Broad ragged patches expose fibrous flesh; at progress 1 no skin or bone remains.
                float fibers = pow(saturate(sin(p.y * 170.0 + ValueNoise(p * 19.0) * 8.0) * .5 + .5), 5.0);
                half3 flesh = lerp(_GapColor.rgb, _FleshColor.rgb, .55 + .45 * n);
                flesh = lerp(flesh, _FleshColor.rgb * 1.45, fibers * .35);
                float fleshBlend = max(smoothstep(-.015, .025, peel), saturate(_CrushProgress * 1.5));
                color = lerp(color, flesh, fleshBlend);

                float3 normalWS = normalize(input.normalWS);
                // Fake roundness: bone darkens towards the silhouette so the skull reads as a volume.
                half facing = saturate(dot(normalWS, normalize(input.viewDirWS)));
                color *= lerp(1.0 - _Roundness, 1.0, facing);
                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half3 lighting = SampleSH(normalWS) + mainLight.color * ndotl;
                return half4(color * lighting, 1);
            }
            ENDHLSL
        }
    }
}
