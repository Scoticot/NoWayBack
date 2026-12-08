Shader "NoWayBack/NightSkyStars"
{
    Properties
    {
        _ZenithColor ("Zenith Color (Top Night)", Color) = (0.008, 0.012, 0.028, 1)
        _HorizonColor ("Horizon Color (Night Mist)", Color) = (0.025, 0.038, 0.068, 1)
        _StarDensity ("Star Grid Density", Float) = 180.0
        _StarThreshold ("Star Threshold", Range(0.95, 0.999)) = 0.986
        _StarBrightness ("Star Brightness", Float) = 1.65
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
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
                float3 dirWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                float _StarDensity;
                float _StarThreshold;
                float _StarBrightness;
            CBUFFER_END

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirWS);
                float h = saturate(dir.y);

                // Smooth deep night sky gradient
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(h, 0.55));

                // Procedural crisp night stars above horizon
                if (dir.y > 0.04)
                {
                    float3 grid = floor(dir * _StarDensity);
                    float rnd = hash31(grid);
                    if (rnd > _StarThreshold)
                    {
                        float3 local = frac(dir * _StarDensity) - 0.5;
                        float dist = length(local);
                        float starShape = smoothstep(0.32, 0.04, dist);
                        float twinkle = 0.72 + 0.28 * sin(_Time.y * (1.8 + frac(rnd * 97.1) * 3.5) + rnd * 62.8);
                        float horizonFade = smoothstep(0.04, 0.24, dir.y);
                        float intensity = ((rnd - _StarThreshold) / (1.0 - _StarThreshold)) * _StarBrightness;
                        half3 starTint = lerp(half3(0.82, 0.88, 1.0), half3(1.0, 0.94, 0.84), frac(rnd * 41.7));
                        sky += starTint * (starShape * twinkle * horizonFade * intensity);
                    }
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
