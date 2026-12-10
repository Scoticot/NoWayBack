Shader "NoWayBack/SpiritOutline"
{
    Properties
    {
        _RimColor ("Ghost Rim Color", Color) = (0.82, 0.90, 0.98, 1)
        _CoreColor ("Ghost Mist Color", Color) = (0.58, 0.68, 0.78, 1)
        _RimPower ("Outline Sharpness", Range(0.8, 5.0)) = 1.95
        _RimIntensity ("Outline Brightness", Range(0.4, 3.0)) = 1.45
        _CoreAlpha ("Mist Body Opacity", Range(0.05, 0.65)) = 0.22
        _RimAlpha ("Rim Opacity", Range(0.2, 1.0)) = 0.76
        _GlitchStrength ("VHS Horizontal Slice Shift", Range(0.0, 0.08)) = 0.024
        _ScanlineDensity ("VHS Scanline Density", Range(40.0, 300.0)) = 155.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }

        // Pass 1: Depth Pre-Pass so internal mesh intersections (sleeves/thighs/hair) never double-blend!
        Pass
        {
            Name "SpiritDepthPrePass"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _RimPower;
                float _RimIntensity;
                float _CoreAlpha;
                float _RimAlpha;
                float _GlitchStrength;
                float _ScanlineDensity;
            CBUFFER_END

            float hash11_d(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings vertDepth(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;

                // Subtle ghostly hover sway
                pos.x += sin(_Time.y * 1.4 + pos.y * 3.2) * 0.005 * saturate(pos.y);

                // Horizontal VHS slice jitter (matches main pass identically)
                float tStep = floor(_Time.y * 10.0);
                float sliceId = floor(pos.y * 22.0);
                float sliceRand = hash11_d(sliceId + tStep * 0.37);
                float activeSlice = step(0.84, sliceRand);
                float shift = (hash11_d(sliceId * 3.1 + tStep) - 0.5) * 2.0 * _GlitchStrength * activeSlice;
                pos.x += shift * saturate(pos.y * 1.2);

                OUT.positionHCS = TransformObjectToHClip(pos);
                return OUT;
            }

            half4 fragDepth(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Pass 2: Main Pale Translucent Ghost Body + VHS Scanlines & Soft Foot Dissolve
        Pass
        {
            Name "SpiritMainBody"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float3 localPos : TEXCOORD2;
                float sliceEnergy : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _RimPower;
                float _RimIntensity;
                float _CoreAlpha;
                float _RimAlpha;
                float _GlitchStrength;
                float _ScanlineDensity;
            CBUFFER_END

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;

                pos.x += sin(_Time.y * 1.4 + pos.y * 3.2) * 0.005 * saturate(pos.y);

                float tStep = floor(_Time.y * 10.0);
                float sliceId = floor(pos.y * 22.0);
                float sliceRand = hash11(sliceId + tStep * 0.37);
                float activeSlice = step(0.84, sliceRand);
                float shift = (hash11(sliceId * 3.1 + tStep) - 0.5) * 2.0 * _GlitchStrength * activeSlice;
                pos.x += shift * saturate(pos.y * 1.2);

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.localPos = pos;
                OUT.sliceEnergy = activeSlice;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Soft ghostly Fresnel + faint top-down shading so child face/hair/clothing creases read clearly!
                float ndotv = saturate(abs(dot(N, V)));
                float rim = pow(1.0 - ndotv, _RimPower);
                float softForm = 0.65 + 0.35 * saturate(N.y * 0.5 + 0.5);

                // Gentle ethereal mist drift
                float mist = 0.84 + 0.16 * sin(IN.localPos.y * 14.0 - _Time.y * 1.8 + sin(IN.localPos.x * 12.0));

                // Dissolve feet/ankles softly into forest ground (matches reference!)
                float bottomFade = smoothstep(0.03, 0.32, IN.localPos.y);

                // Horizontal VHS scanline banding + subtle static sparkle
                float scan = 0.80 + 0.20 * sin(IN.localPos.y * _ScanlineDensity + _Time.y * 9.0);
                float bandNoise = hash11(floor(IN.localPos.y * 55.0) + floor(_Time.y * 16.0) * 0.13);
                float glitchBand = step(0.88, bandNoise) * 0.28 + IN.sliceEnergy * 0.25;

                // Pale translucent mist interior + crisp ghostly white-blue rim (NO dark/black core!)
                half3 bodyCol = _CoreColor.rgb * softForm * mist;
                half3 rimCol = _RimColor.rgb * (rim * _RimIntensity + glitchBand * 0.55);
                half3 col = bodyCol + rimCol;

                float alpha = (_CoreAlpha * mist + rim * _RimAlpha + glitchBand * 0.22) * bottomFade * scan;
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
