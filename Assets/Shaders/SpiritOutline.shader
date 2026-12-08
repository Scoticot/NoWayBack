Shader "NoWayBack/SpiritOutline"
{
    Properties
    {
        _RimColor ("Outline Glow Color", Color) = (0.78, 0.88, 1.0, 1)
        _CoreColor ("Core Mist Color", Color) = (0.04, 0.06, 0.09, 1)
        _RimPower ("Outline Sharpness", Range(0.8, 5.0)) = 2.1
        _RimIntensity ("Outline Brightness", Range(0.4, 3.5)) = 1.65
        _CoreAlpha ("Core Opacity", Range(0.0, 0.4)) = 0.08
        _FlickerSpeed ("Flicker Speed", Range(0.0, 12.0)) = 3.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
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
                float localY : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _RimPower;
                float _RimIntensity;
                float _CoreAlpha;
                float _FlickerSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // Subtle eerie spectral sway & micro-jitter
                float3 pos = IN.positionOS.xyz;
                float wave = sin(_Time.y * 2.2 + pos.y * 4.5) * 0.012 * saturate(pos.y);
                pos.x += wave;

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.localY = pos.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Fresnel silhouette outline (bright along contour, nearly invisible in center!)
                float ndotv = saturate(abs(dot(N, V)));
                float rim = pow(1.0 - ndotv, _RimPower);

                // Eerie irregular spectral flicker
                float flicker = 0.78 + 0.22 * sin(_Time.y * _FlickerSpeed) * sin(_Time.y * (_FlickerSpeed * 2.3) + 1.4);

                // Fade softly at very bottom hem so it blends into forest mist
                float bottomFade = smoothstep(0.02, 0.24, IN.localY);

                half3 col = lerp(_CoreColor.rgb, _RimColor.rgb * _RimIntensity, rim);
                float alpha = saturate((_CoreAlpha + rim * 0.92) * flicker * bottomFade);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
