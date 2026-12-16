Shader "NoWayBack/SilentHillDriftingFog"
{
    Properties
    {
        _MainTex ("Billowing Cloud Puff Texture (R=Puff, G=Wisp, B=SelfShade)", 2D) = "white" {}
        _FogColor ("Mist Tint Color", Color) = (0.18, 0.20, 0.22, 0.48)
        _CloudShadowColor ("Cloud Underside Shadow Tint", Color) = (0.06, 0.07, 0.09, 1.0)
        _FlashlightTint ("Flashlight Scatter Color", Color) = (0.90, 0.85, 0.76, 1.0)
        _FlashlightScatter ("Flashlight Scatter Strength", Range(0, 3)) = 0.65
        _ScrollSpeed1 ("Layer 1 Scroll (XY) & Scale (Z)", Vector) = (0.048, 0.012, 1.15, 0.0)
        _ScrollSpeed2 ("Layer 2 Scroll (XY) & Scale (Z)", Vector) = (-0.032, 0.019, 1.85, 0.0)
        _CloudThreshold ("Cloud Carve Threshold", Range(0.0, 0.6)) = 0.16
        _CloudSoftness ("Cloud Edge Softness", Range(0.15, 1.0)) = 0.56
        _DepthFade ("Scene Depth Soft Fade", Range(0.1, 6.0)) = 1.6
        _NearFadeStart ("Camera Near Fade Start", Float) = 1.0
        _NearFadeEnd ("Camera Near Fade End", Float) = 3.4
        _FarFadeStart ("Camera Far Fade Start", Float) = 30.0
        _FarFadeEnd ("Camera Far Fade End", Float) = 48.0
        _VerticalSoftness ("Vertical Edge Softness", Range(0.1, 1.0)) = 0.36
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
                half4 _CloudShadowColor;
                half4 _FlashlightTint;
                half _FlashlightScatter;
                float4 _ScrollSpeed1;
                float4 _ScrollSpeed2;
                half _CloudThreshold;
                half _CloudSoftness;
                float _DepthFade;
                float _NearFadeStart;
                float _NearFadeEnd;
                float _FarFadeStart;
                float _FarFadeEnd;
                half _VerticalSoftness;
            CBUFFER_END

            float4 _SHFlashlightPos;
            float4 _SHFlashlightDir;
            float4 _SHFlashlightParams;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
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

                // 1. Organic cloud-cluster radial envelope (no rectangular box edges)
                float2 centered = IN.uv * 2.0 - 1.0;
                float radial = length(centered * float2(1.02, 1.12));
                float radialMask = smoothstep(1.0, 0.20, radial);
                float bottomSoft = smoothstep(0.0, _VerticalSoftness, IN.uv.y);
                float topSoft    = smoothstep(1.0, 1.0 - _VerticalSoftness, IN.uv.y);
                float shapeMask  = radialMask * bottomSoft * topSoft;
                if (shapeMask <= 0.001) discard;

                // 2. Smooth grazing-angle fade for independent world-space clouds
                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float camDist = length(toCam);
                float3 viewDirWS = toCam / max(camDist, 0.0001);
                float ndotv = abs(dot(normalize(IN.normalWS), viewDirWS));
                float angleFade = smoothstep(0.08, 0.50, ndotv);

                // 3. Multi-layer billowing cloud puffs (Worley puffs + wispy fBm carving!)
                float t = _Time.y;
                float2 seedOff = float2(IN.cloudSeed * 2.13, IN.cloudSeed * 3.47);
                float2 uv1 = IN.uv * _ScrollSpeed1.z + seedOff + _ScrollSpeed1.xy * t;
                float2 uv2 = IN.uv * _ScrollSpeed2.z - seedOff * 0.73 + _ScrollSpeed2.xy * t;

                half3 tex1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv1).rgb;
                half3 tex2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv2).rgb;

                // Combine puffy Worley domes (R) carved by swirling wispy detail (G) -> unmistakable fluffy rolling clouds!
                half basePuffs = tex1.r * 0.62 + tex2.r * 0.38;
                half wispCarve = lerp(tex1.g * tex2.g * 1.75, (tex1.g + tex2.g) * 0.5, 0.35);
                half rawCloud  = basePuffs * (0.48 + 0.72 * wispCarve) * shapeMask;

                // Carve crisp yet feathery wispy openings between individual cloud puffs!
                half cloudDensity = smoothstep(_CloudThreshold, _CloudThreshold + _CloudSoftness, rawCloud);
                if (cloudDensity <= 0.002) discard;

                // 3D volumetric cloud puff shading (fluffy brighter tops/cores, moodier shadowed undersides!)
                half puffHighlight = saturate((tex1.b * 0.65 + tex2.b * 0.35) * 0.75 + IN.uv.y * 0.35 + cloudDensity * 0.25);
                half3 finalRGB = lerp(_CloudShadowColor.rgb, _FogColor.rgb * 1.25, puffHighlight) * IN.color.rgb;

                // 4. Soft Scene Depth Fade
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float fragEyeDepth = IN.screenPos.w;
                float depthDiff = max(0.0, sceneEyeDepth - fragEyeDepth);
                float depthFade = saturate(depthDiff / max(_DepthFade, 0.05));

                // 5. Smooth near & far camera distance fade
                float nearFade = smoothstep(_NearFadeStart, _NearFadeEnd, camDist);
                float farFade  = 1.0 - smoothstep(_FarFadeStart, _FarFadeEnd, camDist);

                // 6. Dynamic Flashlight Volumetric Scatter on puffy cloud billows!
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
                    finalRGB += _FlashlightTint.rgb * scatterBoost * (0.28 + puffHighlight * 0.85) * cloudDensity;
                }

                half alpha = _FogColor.a * IN.color.a * cloudDensity * (half)(angleFade * depthFade * nearFade * farFade);
                alpha = saturate(alpha * (1.0 + scatterBoost * 0.28));

                return half4(finalRGB, alpha);
            }
            ENDHLSL
        }
    }
}
