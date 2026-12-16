Shader "NoWayBack/FearsVhsPostProcess"
{
    Properties
    {
        _ScanlineCount ("Scanline Count", Range(160, 600)) = 320.0
        _ScanlineStrength ("Scanline Strength", Range(0, 0.35)) = 0.11
        _ChromaBleed ("VHS Chroma Bleed", Range(0, 0.008)) = 0.0022
        _Softness ("VHS Horizontal Softness", Range(0, 0.004)) = 0.0009
        _GrainIntensity ("Analog Grain Intensity", Range(0, 0.25)) = 0.055
        _JitterAmount ("Tape Micro Jitter", Range(0, 0.003)) = 0.0004
        _TrackingStrength ("Tracking Band Strength", Range(0, 0.008)) = 0.0018
        _TapeSpeckIntensity ("Tape Static Specks", Range(0, 0.15)) = 0.025
        _CornerDarken ("CRT Corner Darken", Range(0, 0.5)) = 0.12
        _AnalogWarmth ("Subtle Analog Tint", Color) = (1.01, 1.00, 0.97, 1.0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "FearsVHS_Pass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ScanlineCount;
                float _ScanlineStrength;
                float _ChromaBleed;
                float _Softness;
                float _GrainIntensity;
                float _JitterAmount;
                float _TrackingStrength;
                float _TapeSpeckIntensity;
                float _CornerDarken;
                half4 _AnalogWarmth;
            CBUFFER_END

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // RGB <-> YIQ for authentic analog VHS horizontal chroma bleed (sharp luma, bleeding chroma!)
            half3 rgb2yiq(half3 c)
            {
                return half3(
                    dot(c, half3(0.299,  0.587,  0.114)),
                    dot(c, half3(0.596, -0.274, -0.322)),
                    dot(c, half3(0.211, -0.523,  0.312))
                );
            }

            half3 yiq2rgb(half3 yiq)
            {
                return half3(
                    dot(yiq, half3(1.0,  0.956,  0.621)),
                    dot(yiq, half3(1.0, -0.272, -0.647)),
                    dot(yiq, half3(1.0, -1.106,  1.703))
                );
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                // Animated VHS frame clock (~24 fps analog cadence)
                float tFrame = floor(_Time.y * 24.0);
                float lineId = floor(uv.y * _ScanlineCount);

                // 1. Subtle per-line horizontal VHS micro-jitter
                float lineJitter = (hash12(float2(lineId, tFrame)) - 0.5) * 2.0 * _JitterAmount;

                // 2. Gentle periodic rolling VHS tracking band (soft & atmospheric, never distracting)
                float bandCenter = frac(-_Time.y * 0.13);
                float bandDist = abs(uv.y - bandCenter);
                float bandMask = smoothstep(0.035, 0.0, bandDist);
                float trackingWave = sin(uv.y * 190.0 + _Time.y * 22.0) * _TrackingStrength * bandMask;
                float trackingNoise = (hash12(float2(lineId, tFrame + 17.0)) - 0.5) * _TrackingStrength * 1.4 * bandMask;

                float2 sampleUV = float2(saturate(uv.x + lineJitter + trackingWave + trackingNoise), uv.y);

                // 3. Authentic VHS Luma + Horizontal Chroma Bleed
                //    Sample crisp center luma + slightly horizontally softened neighbors, while shifting chroma horizontally!
                half3 colC = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV).rgb;
                half3 colL = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, float2(saturate(sampleUV.x - _Softness), sampleUV.y)).rgb;
                half3 colR = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, float2(saturate(sampleUV.x + _Softness), sampleUV.y)).rgb;
                half3 lumaSrc = colC * 0.64 + (colL + colR) * 0.18;

                float chromaShift = _ChromaBleed * (1.0 + bandMask * 1.8);
                half3 colChromaR = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, float2(saturate(sampleUV.x + chromaShift), sampleUV.y)).rgb;
                half3 colChromaB = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, float2(saturate(sampleUV.x - chromaShift * 1.15), sampleUV.y)).rgb;

                half yVal = rgb2yiq(lumaSrc).x;
                half iVal = lerp(rgb2yiq(colC).y, rgb2yiq(colChromaR).y, 0.72);
                half qVal = lerp(rgb2yiq(colC).z, rgb2yiq(colChromaB).z, 0.72);
                half3 col = max(yiq2rgb(half3(yVal, iVal, qVal)), 0.0);

                // Subtle edge RGB separation on top of YIQ bleed (signature Fears to Fathom tape fringe)
                col.r = lerp(col.r, colChromaR.r, 0.22);
                col.b = lerp(col.b, colChromaB.b, 0.22);

                // 4. Pure neutral-warm analog tape tone (ZERO blue tint!)
                col *= _AnalogWarmth.rgb;

                // 5. Fine CRT / VHS horizontal scanlines
                float scan = sin(uv.y * _ScanlineCount * 3.14159265) * 0.5 + 0.5;
                col *= 1.0 - (1.0 - scan) * _ScanlineStrength;

                // 6. Monochrome analog VHS tape grain (applied cleanly in perceptual space so dark night stays deep, NOT snowy!)
                float2 grainCoord = floor(uv * float2(460.0, 270.0));
                float grain = hash12(grainCoord + float2(tFrame * 13.37, tFrame * 7.91)) - 0.5;
                half3 srgbCol = pow(max(col, 0.00001), 1.0 / 2.2);
                float perceptualLuma = dot(srgbCol, half3(0.299, 0.587, 0.114));
                // Subtle authentic VHS grit strongest in dim midtones/lit surfaces, very quiet on pure black sky
                float grainMask = 0.16 + smoothstep(0.03, 0.35, perceptualLuma) * 0.84;
                srgbCol += grain * _GrainIntensity * grainMask;

                // 7. Rare subtle horizontal tape static specks (soft perceptual amplitude, mostly inside rolling tracking band)
                float2 speckCoord = floor(uv * float2(150.0, _ScanlineCount));
                float speckRoll = hash12(speckCoord + float2(tFrame * 3.1, tFrame * 19.7));
                float speck = step(0.9975 - bandMask * 0.012, speckRoll) * _TapeSpeckIntensity * (0.25 + bandMask * 1.15);
                srgbCol += speck;

                // 8. Very gentle neutral dark CRT corner falloff
                float2 c = uv - 0.5;
                float corner = saturate(1.0 - dot(c, c) * _CornerDarken * 2.0);
                srgbCol *= corner;

                half3 outLinear = pow(saturate(srgbCol), 2.2);
                return half4(outLinear, 1.0);
            }
            ENDHLSL
        }
    }
}
