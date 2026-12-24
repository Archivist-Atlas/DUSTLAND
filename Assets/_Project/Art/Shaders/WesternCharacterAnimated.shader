Shader "Dustland/WesternCharacterAnimated"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.95, 0.90, 0.85, 1)
        _WalkPhase ("Walk Phase", Float) = 0.0
        _WalkAmplitude ("Walk Amplitude (Rad)", Float) = 0.0
        _LeftArmDropRad ("Left Arm Drop (Rad)", Float) = -1.25
        _RightArmDropRad ("Right Arm Drop (Rad)", Float) = -1.25
        _RightArmForwardRad ("Right Arm Forward (Rad)", Float) = 0.0
        _RightForearmBendRad ("Right Forearm Bend (Rad)", Float) = 0.0
        _AimPitchRad ("Aim Downward Pitch (Rad)", Float) = 0.0
        _CrouchAmount ("Crouch Amount", Float) = 0.0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0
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
                float _WalkPhase;
                float _WalkAmplitude;
                float _LeftArmDropRad;
                float _RightArmDropRad;
                float _RightArmForwardRad;
                float _RightForearmBendRad;
                float _AimPitchRad;
                float _CrouchAmount;
                float _HitFlash;
            CBUFFER_END

            float3 RotateX(float3 v, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float3(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
            }

            float3 RotateY(float3 v, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
            }

            float3 RotateZ(float3 v, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 normOS = IN.normalOS;

                float armYMask = smoothstep(0.42, 0.56, posOS.y) * (1.0 - smoothstep(0.81, 0.90, posOS.y));

                // 1. LEFT ARM (X < -0.11): drop naturally from T-pose down along torso + gentle walking swing
                float leftArmW = smoothstep(-0.10, -0.20, posOS.x) * armYMask;
                if (leftArmW > 0.001)
                {
                    float3 lShoulder = float3(-0.13, 0.77, 0.0);
                    float3 rel = posOS - lShoulder;
                    // Positive Z rotation drops a -X arm downward toward the left hip
                    float dropA = -_LeftArmDropRad * leftArmW;
                    float swingA = sin(_WalkPhase) * _WalkAmplitude * 0.78 * leftArmW;
                    rel = RotateX(RotateZ(rel, dropA), swingA);
                    posOS = lShoulder + rel;
                    normOS = RotateX(RotateZ(normOS, dropA), swingA);
                }

                // 2. RIGHT ARM (X > +0.11): natural drop at side OR smooth bent-elbow reach/aim (with downward rooftop pitch!)
                float rightArmW = smoothstep(0.10, 0.20, posOS.x) * armYMask;
                if (rightArmW > 0.001)
                {
                    float3 rShoulder = float3(0.13, 0.77, 0.0);
                    float forearmW = smoothstep(0.24, 0.34, posOS.x) * rightArmW;
                    float3 rel = posOS - rShoulder;

                    // Subtle natural elbow bend on forearm before shoulder rotation
                    if (abs(_RightForearmBendRad) > 0.001 && forearmW > 0.001)
                    {
                        float3 elbowLocal = float3(0.15, 0.0, 0.0);
                        rel = elbowLocal + RotateY(rel - elbowLocal, -_RightForearmBendRad * forearmW);
                    }

                    float dropA = _RightArmDropRad * rightArmW;
                    float fwdA = -_RightArmForwardRad * rightArmW;
                    float swingA = -sin(_WalkPhase) * _WalkAmplitude * 0.78 * rightArmW * (1.0 - saturate(abs(_RightArmForwardRad)));
                    float pitchDownA = _AimPitchRad * rightArmW;

                    rel = RotateX(RotateY(RotateZ(rel, dropA), fwdA), swingA + pitchDownA);
                    posOS = rShoulder + rel;
                    normOS = RotateX(RotateY(RotateZ(normOS, dropA), fwdA), swingA + pitchDownA);
                }

                // 3. Full-body natural walking/running stride (legs + forward sprint lean + hip sway + shoulder twist + bounce)
                if (_WalkAmplitude > 0.001)
                {
                    float strideNorm = saturate(_WalkAmplitude / 0.45);
                    float legWeight = 1.0 - smoothstep(0.36, 0.50, posOS.y);
                    if (legWeight > 0.001)
                    {
                        float sideSign = (posOS.x >= 0.0) ? 1.0 : -1.0;
                        float legAngle = sin(_WalkPhase) * _WalkAmplitude * 1.65 * sideSign * legWeight;
                        float3 hipPivot = float3(sideSign * 0.08, 0.48, 0.0);
                        posOS = hipPivot + RotateX(posOS - hipPivot, legAngle);
                        normOS = RotateX(normOS, legAngle);
                    }
                    else
                    {
                        // Natural forward athletic lean + shoulder counter-rotation (yaw), hip roll (Z), sway (X), stride bounce (Y)
                        float torsoW = smoothstep(0.45, 0.78, posOS.y);
                        float headStability = 1.0 - smoothstep(0.80, 0.92, posOS.y) * 0.50;
                        float forwardLeanX = 0.16 * strideNorm * torsoW;
                        float twistY = -sin(_WalkPhase) * 0.22 * strideNorm * torsoW * headStability;
                        float rollZ = cos(_WalkPhase) * 0.075 * strideNorm * torsoW;
                        float3 spinePivot = float3(0.0, 0.49, 0.0);
                        float3 relTorso = posOS - spinePivot;
                        relTorso = RotateX(RotateZ(RotateY(relTorso, twistY), rollZ), forwardLeanX);
                        posOS = spinePivot + relTorso;
                        posOS.x += cos(_WalkPhase) * 0.024 * strideNorm * torsoW;
                        posOS.y += abs(sin(_WalkPhase)) * 0.040 * strideNorm * torsoW;
                        normOS = RotateX(RotateZ(RotateY(normOS, twistY), rollZ), forwardLeanX);
                    }
                }

                // 3b. Subtle upper-torso downward lean when aiming down from a rooftop
                if (abs(_AimPitchRad) > 0.01)
                {
                    float aimTorsoW = smoothstep(0.48, 0.82, posOS.y);
                    if (aimTorsoW > 0.001)
                    {
                        float3 spinePivot = float3(0.0, 0.50, 0.0);
                        float leanA = _AimPitchRad * 0.35 * aimTorsoW;
                        posOS = spinePivot + RotateX(posOS - spinePivot, leanA);
                        normOS = RotateX(normOS, leanA);
                    }
                }

                // 4. Tactical Crouch behind cover
                if (_CrouchAmount > 0.001)
                {
                    float crouchW = smoothstep(0.08, 0.55, posOS.y);
                    posOS.y -= _CrouchAmount * 0.34 * crouchW;
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(normalize(normOS));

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
                half3 ambient = SampleSH(N) * 0.95h;

                half3 color = albedo.rgb * (diffuse + ambient);
                color = lerp(color, half3(1.0h, 0.24h, 0.14h), saturate(_HitFlash));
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return output;
            }
            half4 ShadowPassFragment(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
