Shader "NoWayBack/SoftAmbientMist"
{
    Properties
    {
        _MistColorDark ("Shadow Smoke Color", Color) = (0.09, 0.098, 0.102, 1)
        _MistColorLight ("Ash-Grey Wisp Color", Color) = (0.34, 0.355, 0.355, 1)
        _Opacity ("Overall Opacity", Range(0.0, 0.6)) = 0.20
        _SoftFade ("Depth Soft Particles Fade", Range(0.3, 8.0)) = 2.6
        _NearFadeStart ("Near Camera Clear Radius", Range(0.5, 6.0)) = 2.2
        _NearFadeEnd ("Near Camera Full Radius", Range(2.0, 14.0)) = 7.0
        _NoiseScale ("Swirl Scale", Range(0.05, 0.5)) = 0.14
        _SwirlSpeed ("Swirl Drift Speed", Range(0.0, 1.0)) = 0.14
        _LightScatter ("Flashlight Scatter", Range(0.0, 2.0)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SilentHillSwirlingMist"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 posWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColorDark;
                half4 _MistColorLight;
                float _Opacity;
                float _SoftFade;
                float _NearFadeStart;
                float _NearFadeEnd;
                float _NoiseScale;
                float _SwirlSpeed;
                float _LightScatter;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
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

            float fbm3(float2 p)
            {
                float v = 0.0;
                float a = 0.54;
                for (int i = 0; i < 3; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.07 + float2(11.3, 6.7);
                    a *= 0.48;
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
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Soft circular puff mask (zero square edges)
                float2 centered = IN.uv * 2.0 - 1.0;
                float r = length(centered);
                float radial = 1.0 - smoothstep(0.08, 0.98, r);
                radial = radial * radial;

                // Silent Hill 2 signature: two counter-drifting turbulent ash-grey smoke layers!
                float t = _Time.y * _SwirlSpeed;
                float2 uvA = (IN.uv * 2.6 + float2(IN.posWS.x, IN.posWS.z) * _NoiseScale) + float2(t, -t * 0.35);
                float2 uvB = (IN.uv * 3.8 + float2(IN.posWS.z, -IN.posWS.x) * (_NoiseScale * 1.15)) + float2(-t * 0.75, -t * 0.55);

                float nA = fbm3(uvA);
                float nB = fbm3(uvB + float2(nA * 0.65, -nA * 0.45)); // domain-warped swirling smoke!
                float smoke = smoothstep(0.24, 0.84, nA * 0.48 + nB * 0.62);

                // Soft intersection fade against ground & trees
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.eyeDepth) / max(0.1, _SoftFade));

                // Keep immediate radius around hero clear (not thick right in front of face!)
                float nearFade = smoothstep(_NearFadeStart, _NearFadeEnd, IN.eyeDepth);

                float alpha = radial * (0.28 + 0.85 * smoke) * _Opacity * IN.color.a * depthFade * nearFade;
                if (alpha < 0.002) discard;

                // Mottled dark-ash to pale-grey smoke gradient exactly like Silent Hill 2 graveyard fog
                half3 col = lerp(_MistColorDark.rgb, _MistColorLight.rgb, smoke) * IN.color.rgb;

                // Subtle scatter in flashlight cone
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                half3 scatter = half3(0, 0, 0);
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light light = GetAdditionalLight(li, IN.posWS);
                    scatter += light.color * (light.distanceAttenuation * 0.18);
                }
                col += scatter * _LightScatter * (0.5 + 0.6 * smoke);
                #endif

                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
