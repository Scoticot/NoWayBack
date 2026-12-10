Shader "NoWayBack/VolumetricFogWall"
{
    Properties
    {
        _FogColorDeep ("Deep Night Fog Color", Color) = (0.032, 0.044, 0.068, 1)
        _FogColorMist ("Mist Wisp Color", Color) = (0.125, 0.155, 0.205, 1)
        _Opacity ("Fog Density", Range(0.0, 1.0)) = 0.86
        _SoftFade ("Depth Soft Fade", Range(0.2, 8.0)) = 2.6
        _NoiseScale ("Wisp Scale", Range(0.02, 0.5)) = 0.085
        _DriftSpeed ("Drift Speed", Range(0.0, 1.5)) = 0.16
        _TopFadeStart ("Top Fade Start (UV.y)", Range(0.2, 0.95)) = 0.55
        _EdgeFade ("Horizontal Edge Fade", Range(0.0, 0.35)) = 0.14
        _LightScatter ("Flashlight / Headlight Scatter", Range(0.0, 2.0)) = 0.55
        _NearCameraFade ("Near Camera Soft Fade", Range(0.0, 5.0)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VolumetricFogWallPass"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColorDeep;
                half4 _FogColorMist;
                float _Opacity;
                float _SoftFade;
                float _NoiseScale;
                float _DriftSpeed;
                float _TopFadeStart;
                float _EdgeFade;
                float _LightScatter;
                float _NearCameraFade;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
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

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.52;
                for (int i = 0; i < 3; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.04 + float2(13.7, 7.3);
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.screenPos = ComputeScreenPos(vpi.positionCS);
                OUT.eyeDepth = -vpi.positionVS.z;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Seamless world-space Silent Hill swirling fog wisps (domain-warped FBM!)
                float2 coordA = float2((IN.posWS.x + IN.posWS.z) * _NoiseScale + _Time.y * _DriftSpeed,
                                        IN.posWS.y * _NoiseScale * 1.15 - _Time.y * _DriftSpeed * 0.25);
                float n1 = fbm(coordA);
                float2 coordB = float2((IN.posWS.x - IN.posWS.z) * _NoiseScale * 1.35 - _Time.y * _DriftSpeed * 0.72,
                                        IN.posWS.y * _NoiseScale * 1.50 - _Time.y * _DriftSpeed * 0.18)
                                + float2(n1 * 0.75, -n1 * 0.45);
                float n2 = fbm(coordB);
                float cloud = smoothstep(0.22, 0.86, n1 * 0.48 + n2 * 0.62);

                // Denser near ground (low UV.y), wispy & dissolving softly toward night sky (high UV.y)
                float topMask = 1.0 - smoothstep(_TopFadeStart, 1.0, IN.uv.y);
                float bottomGroundFill = lerp(1.18, 0.72, saturate(IN.uv.y));
                float sideMask = smoothstep(0.0, max(0.001, _EdgeFade), IN.uv.x) *
                                 smoothstep(1.0, 1.0 - max(0.001, _EdgeFade), IN.uv.x);

                // Depth soft-particle fade so fog hugs ground & trees seamlessly
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthDiff = sceneEyeDepth - IN.eyeDepth;
                float depthFade = saturate(depthDiff / max(0.05, _SoftFade));

                // Gentle fade right at the camera lens so walking close feels enveloping, never harsh
                float nearFade = saturate((IN.eyeDepth - 0.35) / max(0.1, _NearCameraFade));

                // Subtle organic alpha with thick base + drifting wispy veil
                float density = saturate((0.52 + cloud * 0.68) * bottomGroundFill);
                float alpha = saturate(_Opacity * density * topMask * sideMask * depthFade * nearFade);

                // Base night fog color + brighter misty wisps
                half3 col = lerp(_FogColorDeep.rgb, _FogColorMist.rgb, saturate(cloud * 1.15 - 0.15));

                // Real dynamic scatter from player's Flashlight & Pickup Headlights (URP Additional Lights!)
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                half3 scatter = half3(0, 0, 0);
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light light = GetAdditionalLight(li, IN.posWS);
                    scatter += light.color * (light.distanceAttenuation * 0.22);
                }
                col += scatter * _LightScatter * (0.65 + 0.55 * cloud);
                #endif

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
