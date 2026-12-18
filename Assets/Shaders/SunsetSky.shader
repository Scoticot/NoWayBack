Shader "NoWayBack/SunsetSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color (Upper Dusk)", Color) = (0.095, 0.095, 0.185, 1)
        _MidSkyColor ("Mid Sky Color (Sunset Rose)", Color) = (0.46, 0.22, 0.24, 1)
        _HorizonColor ("Horizon Color (Burnt Orange)", Color) = (0.88, 0.41, 0.17, 1)
        _GroundColor ("Below Horizon Color", Color) = (0.14, 0.09, 0.09, 1)
        _SunDir ("Sun Direction (Normalized)", Vector) = (-0.556, 0.242, 0.795, 0)
        _SunColor ("Sun Glow Color", Color) = (1.0, 0.76, 0.38, 1)
        _SunSize ("Sun Disk Size", Range(0.990, 0.9998)) = 0.9985
        _SunGlowPower ("Sun Halo Tightness", Float) = 12.0
        _SunGlowIntensity ("Sun Halo Intensity", Float) = 0.85
        _CloudDark ("Cloud Shadow Tint", Color) = (0.17, 0.11, 0.17, 1)
        _CloudWarm ("Cloud Lit Underside Tint", Color) = (0.90, 0.43, 0.20, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.0, 1.0)) = 0.52
        _StarBrightness ("Faint Zenith Stars", Float) = 0.22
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
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float4 _SunDir;
                half4 _SunColor;
                float _SunSize;
                float _SunGlowPower;
                float _SunGlowIntensity;
                half4 _CloudDark;
                half4 _CloudWarm;
                float _CloudCoverage;
                float _StarBrightness;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbmClouds(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise2D(p);
                    p = p * 2.07 + float2(13.7, 7.3);
                    a *= 0.5;
                }
                return v;
            }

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
                float3 sunDir = normalize(_SunDir.xyz);

                float h = dir.y;
                float hPos = saturate(h);

                // 3-band atmospheric sunset gradient: glowing orange horizon -> rose mid-sky -> moody indigo zenith
                float midT = smoothstep(0.0, 0.24, hPos);
                float zenT = smoothstep(0.18, 0.78, hPos);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midT);
                sky = lerp(sky, _ZenithColor.rgb, zenT);

                // Stronger warm orange belt on the western/sunward half of the horizon
                float sunHorizDot = saturate(dot(normalize(float3(dir.x, 0.0, dir.z) + 1e-4), normalize(float3(sunDir.x, 0.0, sunDir.z) + 1e-4)));
                float horizonBand = exp(-hPos * 6.5);
                sky += _SunColor.rgb * (horizonBand * pow(sunHorizDot, 1.8) * 0.42);

                // Below horizon fade
                if (h < 0.0)
                {
                    sky = lerp(_HorizonColor.rgb * 0.55, _GroundColor.rgb, saturate(-h * 4.5));
                }

                // Setting sun atmospheric halo + crisp glowing orb
                float sunDot = saturate(dot(dir, sunDir));
                float sunHalo = pow(sunDot, _SunGlowPower) * _SunGlowIntensity;
                float sunInner = pow(sunDot, 140.0) * 1.15;
                float sunDisk = smoothstep(_SunSize - 0.0012, _SunSize + 0.0004, sunDot) * 2.2;
                float aboveGround = smoothstep(-0.02, 0.03, h);
                sky += _SunColor.rgb * (sunHalo + sunInner + sunDisk) * aboveGround;

                // Painterly PS1 horizontal sunset cloud bands (lit warm orange underneath near sun, dusky violet above)
                if (h > 0.015)
                {
                    float2 cloudUV = dir.xz / (h + 0.16);
                    // Stretch along horizon + subtle gentle evening drift
                    cloudUV = float2(cloudUV.x * 0.55 + _Time.y * 0.003, cloudUV.y * 1.15);
                    float n = fbmClouds(cloudUV * 1.35);
                    float cloudMask = smoothstep(1.0 - _CloudCoverage, 0.92, n);
                    // Fade clouds smoothly near horizon and zenith
                    cloudMask *= smoothstep(0.015, 0.12, h) * smoothstep(0.95, 0.25, h);

                    float sunLit = pow(sunDot, 2.2) * 0.85 + horizonBand * 0.45;
                    half3 cloudCol = lerp(_CloudDark.rgb, _CloudWarm.rgb, saturate(sunLit));
                    sky = lerp(sky, cloudCol, cloudMask * 0.68);
                }

                // Subtle earliest twilight stars high near the dark zenith (away from the setting sun)
                if (h > 0.32 && _StarBrightness > 0.01)
                {
                    float3 grid = floor(dir * 180.0);
                    float rnd = hash31(grid);
                    if (rnd > 0.991)
                    {
                        float3 local = frac(dir * 180.0) - 0.5;
                        float starShape = smoothstep(0.30, 0.04, length(local));
                        float zFade = smoothstep(0.32, 0.68, h) * (1.0 - saturate(sunDot * 1.4));
                        sky += half3(0.95, 0.92, 1.0) * (starShape * zFade * _StarBrightness);
                    }
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
