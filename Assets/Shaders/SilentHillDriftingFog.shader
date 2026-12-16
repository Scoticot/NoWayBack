Shader "NoWayBack/SilentHillDriftingFog"
{
    Properties
    {
        _MainTex ("Billowing Mist Noise (Tileable)", 2D) = "white" {}
        _FogColor ("Mist Tint Color", Color) = (0.165, 0.180, 0.198, 0.36)
        _FlashlightTint ("Flashlight Scatter Color", Color) = (0.86, 0.82, 0.74, 1.0)
        _FlashlightScatter ("Flashlight Scatter Strength", Range(0, 3)) = 0.52
        _ScrollSpeed1 ("Layer 1 Scroll (XY) & Scale (Z)", Vector) = (0.055, 0.014, 1.0, 0.0)
        _ScrollSpeed2 ("Layer 2 Scroll (XY) & Scale (Z)", Vector) = (-0.036, 0.022, 1.55, 0.0)
        _NoiseContrast ("Cloud Contrast", Range(0.5, 3.0)) = 1.16
        _DepthFade ("Scene Depth Soft Fade", Range(0.1, 6.0)) = 1.8
        _NearFadeStart ("Camera Near Fade Start", Float) = 1.2
        _NearFadeEnd ("Camera Near Fade End", Float) = 3.8
        _FarFadeStart ("Camera Far Fade Start", Float) = 30.0
        _FarFadeEnd ("Camera Far Fade End", Float) = 48.0
        _VerticalSoftness ("Vertical Edge Softness", Range(0.1, 1.0)) = 0.44
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SilentHillDriftingFogPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _FlashlightTint;
                half _FlashlightScatter;
                float4 _ScrollSpeed1;
                float4 _ScrollSpeed2;
                half _NoiseContrast;
                float _DepthFade;
                float _NearFadeStart;
                float _NearFadeEnd;
                float _FarFadeStart;
                float _FarFadeEnd;
                half _VerticalSoftness;
            CBUFFER_END

            // Global flashlight uniforms updated by SilentHillDriftingFog.cs each frame
            float4 _SHFlashlightPos;    // xyz = world pos, w = enabled (0 or 1)
            float4 _SHFlashlightDir;    // xyz = world forward dir, w = range
            float4 _SHFlashlightParams; // x = cosOuterAngle, y = cosInnerAngle, z = intensityNorm, w = unused

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1; // x = constant per-cloud seed (never jumps when cloud drifts!)
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                half4 color : COLOR;
                float cloudSeed : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.cloudSeed = IN.uv2.x;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                // 1. Soft oval / cloud silhouette mask (zero hard quad edges!)
                float2 centered = IN.uv * 2.0 - 1.0;
                float radial = length(centered * float2(1.0, 1.08));
                float radialMask = smoothstep(1.0, 0.22, radial);
                float bottomSoft = smoothstep(0.0, _VerticalSoftness, IN.uv.y);
                float topSoft    = smoothstep(1.0, 1.0 - _VerticalSoftness, IN.uv.y);
                float shapeMask  = radialMask * bottomSoft * topSoft;
                if (shapeMask <= 0.001) discard;

                // 2. Smooth grazing-angle fade so non-billboarded world-space clouds never show thin edges when walked past!
                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = toCam / max(camDist, 0.0001);
                float ndotv = abs(dot(normalize(IN.normalWS), viewDirWS));
                float angleFade = smoothstep(0.08, 0.52, ndotv);

                // 3. Two counter-scrolling billowing noise layers -> alive, churning Silent Hill fog!
                float t = _Time.y;
                float2 seedOff = float2(IN.cloudSeed * 2.13, IN.cloudSeed * 3.47);
                float2 uv1 = IN.uv * _ScrollSpeed1.z + seedOff + _ScrollSpeed1.xy * t;
                float2 uv2 = IN.uv * _ScrollSpeed2.z - seedOff * 0.7 + _ScrollSpeed2.xy * t;

                half n1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv2).r;
                half cloud = lerp(n1 * n2 * 1.85, (n1 + n2) * 0.5, 0.42);
                cloud = saturate(pow(saturate(cloud), _NoiseContrast) * 1.45);

                // 4. Soft Scene Depth Fade (no harsh clipping lines against ground, trees, or walls!)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float fragEyeDepth = IN.screenPos.w;
                float depthDiff = max(0.0, sceneEyeDepth - fragEyeDepth);
                float depthFade = saturate(depthDiff / max(_DepthFade, 0.05));

                // 5. Smooth near & far camera distance fade so distant world-space recycling is 100% invisible!
                float nearFade = smoothstep(_NearFadeStart, _NearFadeEnd, camDist);
                float farFade  = 1.0 - smoothstep(_FarFadeStart, _FarFadeEnd, camDist);

                // 6. Dynamic Flashlight Volumetric Scatter!
                half3 finalRGB = _FogColor.rgb * IN.color.rgb;
                half scatterBoost = 0.0;
                if (_SHFlashlightPos.w > 0.5)
                {
                    float3 toFrag = IN.positionWS - _SHFlashlightPos.xyz;
                    float flDist = length(toFrag);
                    float3 flDirToFrag = toFrag / max(flDist, 0.001);
                    float cosAng = dot(flDirToFrag, normalize(_SHFlashlightDir.xyz));
                    float spotMask = smoothstep(_SHFlashlightParams.x, _SHFlashlightParams.y, cosAng);
                    float rangeMask = 1.0 - saturate(flDist / max(_SHFlashlightDir.w, 1.0));
                    rangeMask = rangeMask * rangeMask;
                    scatterBoost = (half)(spotMask * rangeMask * _SHFlashlightParams.z * _FlashlightScatter);
                    finalRGB += _FlashlightTint.rgb * scatterBoost * (0.45 + cloud * 0.85);
                }

                finalRGB *= lerp(0.84, 1.10, IN.uv.y);

                half alpha = _FogColor.a * IN.color.a * shapeMask * cloud * (half)(angleFade * depthFade * nearFade * farFade);
                alpha = saturate(alpha * (1.0 + scatterBoost * 0.35));

                return half4(finalRGB, alpha);
            }
            ENDHLSL
        }
    }
}
