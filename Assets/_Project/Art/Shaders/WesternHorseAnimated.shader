Shader "Dustland/WesternHorseAnimated"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _NeckPivot ("Neck Pivot OS", Vector) = (0.0, 1.04, 0.30, 0.0)
        _HeadPitchRad ("Head Pitch (Rad)", Float) = 0.0
        _HeadYawRad ("Head Yaw (Rad)", Float) = 0.0
        _HeadRollRad ("Head Roll (Rad)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _NeckPivot;
                float _HeadPitchRad;
                float _HeadYawRad;
                float _HeadRollRad;
            CBUFFER_END

            float3 RotateAroundAxis(float3 v, float pitch, float yaw, float roll)
            {
                // Roll around Z
                float sr, cr;
                sincos(roll, sr, cr);
                v = float3(v.x * cr - v.y * sr, v.x * sr + v.y * cr, v.z);

                // Pitch around X (positive pitches nose downward toward grass)
                float sp, cp;
                sincos(pitch, sp, cp);
                v = float3(v.x, v.y * cp - v.z * sp, v.y * sp + v.z * cp);

                // Yaw around Y (side-to-side fly-shake)
                float sy, cy;
                sincos(yaw, sy, cy);
                v = float3(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy);

                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;

                // Smooth weight isolating neck & head (+Z front, upper Y) while keeping legs/hooves 100% grounded
                float zMask = smoothstep(0.18, 0.56, posOS.z);
                float yMask = smoothstep(0.80, 1.14, posOS.y);
                float headWeight = zMask * yMask;

                if (headWeight > 0.0001)
                {
                    float3 pivot = _NeckPivot.xyz;
                    float3 rel = posOS - pivot;
                    float3 rotatedPos = RotateAroundAxis(rel, _HeadPitchRad * headWeight, _HeadYawRad * headWeight, _HeadRollRad * headWeight);
                    posOS = pivot + rotatedPos;
                    normOS = normalize(RotateAroundAxis(normOS, _HeadPitchRad * headWeight, _HeadYawRad * headWeight, _HeadRollRad * headWeight));
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(normOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float3 N = normalize(IN.normalWS);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(N, mainLight.direction));
                half3 diffuse = mainLight.color * (NdotL * mainLight.shadowAttenuation);

                // Warm desert trilight ambient fill
                half3 ambient = SampleSH(N) * 0.95h;

                half3 color = albedo.rgb * (diffuse + ambient);
                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
