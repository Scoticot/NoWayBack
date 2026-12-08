Shader "NoWayBack/CameraLCDScreen"
{
    Properties
    {
        _BaseMap ("Live RenderTexture", 2D) = "black" {}
        _Tint ("Screen Tint", Color) = (0.92, 0.98, 0.94, 1)
        _Brightness ("Night Gain / Brightness", Range(0.6, 2.5)) = 1.45
        _Contrast ("Gamma Lift", Range(0.6, 1.4)) = 0.90
        _ScanlineIntensity ("Scanline Intensity", Range(0, 0.5)) = 0.08
        _NoiseIntensity ("Sensor Noise", Range(0, 0.15)) = 0.022
        _ChromaticOffset ("Chromatic Aberration", Range(0, 0.015)) = 0.0028
        _VignetteStrength ("Lens Vignette", Range(0, 1.5)) = 0.38
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Brightness;
                float _Contrast;
                float _ScanlineIntensity;
                float _NoiseIntensity;
                float _ChromaticOffset;
                float _VignetteStrength;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float2 centered = uv - 0.5;
                float dist2 = dot(centered, centered);

                // Subtle barrel lens curvature toward edges
                float2 curvedUV = 0.5 + centered * (1.0 + dist2 * 0.14);

                // Chromatic aberration stronger near corners
                float2 caDir = centered * _ChromaticOffset * (0.6 + dist2 * 2.5);
                half r = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, curvedUV + caDir).r;
                half g = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, curvedUV).g;
                half b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, curvedUV - caDir).b;
                half3 col = half3(r, g, b);

                // Gentle night shadow lift (keeps dark forest clearly readable!) + subtle cool LCD tint
                col = pow(max(col, 0.0001), _Contrast) * _Brightness * _Tint.rgb;

                // Very subtle ISO sensor grain (never washes out dark areas)
                float2 grainGrid = floor(uv * float2(240.0, 180.0));
                float n = hash21(grainGrid + floor(_Time.y * 24.0) * 0.37) - 0.5;
                col += n * _NoiseIntensity * (0.25 + saturate(dot(col, half3(0.3, 0.6, 0.1))));

                // Delicate horizontal LCD scanlines
                float scan = sin(uv.y * 240.0 * 3.14159) * 0.5 + 0.5;
                col *= 1.0 - (1.0 - scan) * _ScanlineIntensity;

                // Soft optical lens vignette around corners
                float vig = saturate(1.0 - dist2 * _VignetteStrength * 1.8);
                col *= vig;

                // --- CAMERA VIEWFINDER OVERLAY (Drawn crisply on the LCD glass) ---
                half3 hudCol = half3(0.88, 0.94, 0.90);
                float hudAlpha = 0.0;

                // 4 Corner framing brackets
                float mX = 0.08, mY = 0.10, lenX = 0.10, lenY = 0.12, th = 0.011;
                float2 a = abs(centered);
                bool inCornerX = (a.x > (0.5 - mX - lenX) && a.x < (0.5 - mX)) && (abs(a.y - (0.5 - mY)) < th);
                bool inCornerY = (a.y > (0.5 - mY - lenY) && a.y < (0.5 - mY)) && (abs(a.x - (0.5 - mX)) < th * 0.72);
                if (inCornerX || inCornerY) hudAlpha = 0.72;

                // Center focus crosshair (split reticle with clear center gap)
                bool chH = (abs(centered.y) < 0.006) && (abs(centered.x) > 0.024 && abs(centered.x) < 0.068);
                bool chV = (abs(centered.x) < 0.0045) && (abs(centered.y) > 0.032 && abs(centered.y) < 0.090);
                if (chH || chV) hudAlpha = 0.65;

                col = lerp(col, hudCol, hudAlpha);

                // Blinking red REC / Ready LED dot in top-left corner
                float2 dotPos = float2(0.14, 0.84);
                float2 dVec = (uv - dotPos) * float2(1.6, 1.0);
                float blink = step(0.45, frac(_Time.y * 0.9));
                if (length(dVec) < 0.028)
                {
                    col = lerp(col, half3(0.95, 0.12, 0.10), 0.35 + 0.65 * blink);
                }

                // Battery / Film bar indicator in top-right corner
                if (uv.x > 0.76 && uv.x < 0.88 && uv.y > 0.82 && uv.y < 0.87)
                {
                    bool border = (uv.x < 0.768 || uv.x > 0.872 || uv.y < 0.828 || uv.y > 0.862);
                    bool fill = (uv.x > 0.776 && uv.x < 0.845 && uv.y > 0.834 && uv.y < 0.856);
                    if (border) col = lerp(col, hudCol, 0.7);
                    else if (fill) col = lerp(col, half3(0.35, 0.85, 0.45), 0.75);
                }

                // Subtle diagonal LCD glass reflection sheen
                float sheen = smoothstep(0.18, 0.0, abs((uv.x * 0.7 + uv.y) - 1.15)) * 0.06;
                col += sheen;

                // Slight black mask outside curved frame
                if (curvedUV.x < 0.0 || curvedUV.x > 1.0 || curvedUV.y < 0.0 || curvedUV.y > 1.0)
                    col = half3(0.01, 0.01, 0.01);

                return half4(saturate(col), 1.0);
            }
            ENDHLSL
        }
    }
}
