Shader "Dustland/WesternGoldenSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.16, 0.34, 0.56, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.58, 0.62, 0.66, 1)
        _HorizonColor ("Horizon Dust Color", Color) = (0.96, 0.68, 0.38, 1)
        _GroundHazeColor ("Ground Haze Color", Color) = (0.54, 0.35, 0.21, 1)
        _SunColor ("Sun Core Color", Color) = (1.0, 0.94, 0.74, 1)
        _SunHaloColor ("Sun Halo Color", Color) = (1.0, 0.66, 0.28, 1)
        _SunDirection ("Sun Direction", Vector) = (-0.72, 0.14, 0.68, 0)
        _SunSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.022
        _SunHaloPower ("Sun Halo Power", Range(2.0, 32.0)) = 9.0
        _SunHaloIntensity ("Sun Halo Intensity", Range(0.0, 2.5)) = 1.15
        _CloudTint ("Cloud Lit Tint", Color) = (1.0, 0.86, 0.66, 1)
        _CloudShadowTint ("Cloud Shadow Tint", Color) = (0.64, 0.48, 0.42, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.42
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.1)) = 0.008
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 viewDirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundHazeColor;
                half4 _SunColor;
                half4 _SunHaloColor;
                float4 _SunDirection;
                float _SunSize;
                float _SunHaloPower;
                float _SunHaloIntensity;
                half4 _CloudTint;
                half4 _CloudShadowTint;
                float _CloudCoverage;
                float _CloudSpeed;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FbmClouds(float2 p)
            {
                float v = 0.0;
                float a = 0.52;
                float2 shift = float2(37.2, 17.8);
                for (int i = 0; i < 4; i++)
                {
                    v += a * Noise2D(p);
                    p = p * 2.05 + shift;
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDirWS);
                float3 sunDir = normalize(_SunDirection.xyz);

                float y = dir.y;
                // Smooth atmospheric sky gradient from horizon up to zenith
                float horizonBand = saturate(1.0 - abs(y) * 3.8);
                float midT = saturate(pow(saturate(y), 0.55));
                float zenithT = saturate(pow(saturate(y), 1.35));

                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midT);
                sky = lerp(sky, _ZenithColor.rgb, zenithT);

                // Warm dusty glow along the horizon belt
                sky = lerp(sky, _HorizonColor.rgb * 1.06, horizonBand * 0.45);

                // Below horizon blends smoothly into warm desert ground haze
                if (y < 0.0)
                {
                    float downT = saturate(-y * 5.0);
                    sky = lerp(_HorizonColor.rgb * 0.85, _GroundHazeColor.rgb, downT);
                }

                // Low-angle golden sun scattering + disc
                float sunDot = max(dot(dir, sunDir), 0.0);
                float broadGlow = pow(sunDot, 2.2) * 0.42;
                float tightHalo = pow(sunDot, _SunHaloPower) * _SunHaloIntensity;
                float sunDisc = smoothstep(1.0 - _SunSize * 0.045, 1.0 - _SunSize * 0.012, sunDot);

                sky += _SunHaloColor.rgb * (broadGlow + tightHalo) * saturate(y * 4.0 + 0.65);
                sky = lerp(sky, _SunColor.rgb * 1.45, sunDisc * saturate(y * 8.0 + 0.4));

                // Subtle high-altitude Western cirrus / desert stratus clouds
                if (y > 0.03)
                {
                    float2 cloudUV = dir.xz / (y + 0.22) * 0.85;
                    cloudUV.x += _Time.y * _CloudSpeed;
                    cloudUV.y += _Time.y * (_CloudSpeed * 0.28);

                    float c1 = FbmClouds(cloudUV * float2(1.1, 2.4));
                    float c2 = FbmClouds(cloudUV * float2(2.6, 4.2) + float2(4.2, -1.7));
                    float cloudDensity = saturate((c1 * 0.72 + c2 * 0.28 - (1.0 - _CloudCoverage)) * 2.6);

                    // Fade clouds gracefully near horizon and zenith
                    float horizonFade = smoothstep(0.03, 0.20, y);
                    float zenithFade = 1.0 - smoothstep(0.68, 0.98, y) * 0.45;
                    cloudDensity *= horizonFade * zenithFade * 0.58;

                    float sunRim = pow(sunDot, 3.0) * 0.65 + 0.35;
                    half3 cloudCol = lerp(_CloudShadowTint.rgb, _CloudTint.rgb, saturate(c2 * 0.75 + sunRim * 0.55));
                    cloudCol += _SunHaloColor.rgb * pow(sunDot, 6.0) * 0.5;

                    sky = lerp(sky, cloudCol, cloudDensity);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
