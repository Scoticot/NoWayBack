Shader "NoWayBack/SpiritGlitchEcho"
{
    Properties
    {
        _EchoColor ("VHS Echo Color", Color) = (0.78, 0.88, 0.98, 1)
        _EchoAlpha ("Echo Opacity", Range(0.0, 0.6)) = 0.24
        _SliceShift ("Horizontal Glitch Spread", Range(0.01, 0.14)) = 0.068
        _BandDensity ("Glitch Band Density", Range(8.0, 45.0)) = 20.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+11" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            Name "SpiritVHSEcho"
            Tags { "LightMode"="UniversalForward" }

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
                float bandMask : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _EchoColor;
                float _EchoAlpha;
                float _SliceShift;
                float _BandDensity;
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

                // Displace horizontal strips outward along X (creating VHS tearing/ghosting around head & shoulders!)
                float tQuant = floor(_Time.y * 8.0);
                float bandId = floor(pos.y * _BandDensity);
                float r1 = hash11(bandId * 1.91 + tQuant * 0.29);
                float r2 = hash11(bandId * 4.37 + tQuant * 0.71);

                // Only show echo strips in sporadic horizontal bands (concentrated around torso/shoulders/head)
                float active = step(0.42, r1);
                float dir = (r2 > 0.5) ? 1.0 : -1.0;
                float spread = (0.35 + 0.65 * r2) * _SliceShift * active;
                pos.x += dir * spread * smoothstep(0.18, 0.55, pos.y);

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.localPos = pos;
                OUT.bandMask = active;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(N, V)));
                float rim = pow(1.0 - ndotv, 1.35);

                // Sharp horizontal VHS interference lines
                float tStep = floor(_Time.y * 12.0);
                float fineBand = hash11(floor(IN.localPos.y * 68.0) + tStep * 0.19);
                float strip = step(0.45, fineBand);
                float scan = 0.55 + 0.45 * sin(IN.localPos.y * 240.0 + _Time.y * 15.0);
                float bottomFade = smoothstep(0.15, 0.45, IN.localPos.y);

                float a = _EchoAlpha * (0.35 + rim * 0.95) * IN.bandMask * strip * scan * bottomFade;
                return half4(_EchoColor.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
