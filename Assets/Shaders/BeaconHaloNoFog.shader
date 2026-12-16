Shader "NoWayBack/BeaconHaloNoFog"
{
    Properties
    {
        [HDR] _Color ("Halo Color", Color) = (2.8, 0.12, 0.06, 1.0)
        _CoreBoost ("Core Boost", Float) = 3.2
        _Falloff ("Outer Falloff", Float) = 6.2
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+100"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _CoreBoost;
                half _Falloff;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv * 2.0 - 1.0;
                float r2 = dot(centered, centered);
                float r = sqrt(r2);

                // Smooth Gaussian atmospheric glow + crisp hot core, fading strictly to 0 before quad edge
                float edgeMask = smoothstep(1.0, 0.65, r);
                float outerGlow = exp(-r2 * _Falloff) * edgeMask;
                float hotCore = exp(-r2 * 42.0);

                half3 col = _Color.rgb * (outerGlow * 0.65 + hotCore * _CoreBoost);
                // Add slight warm white-orange tint in the very center bulb
                col += half3(1.0, 0.38, 0.16) * (hotCore * hotCore * 1.4);

                half alpha = saturate((outerGlow * 0.85 + hotCore) * _Color.a);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
