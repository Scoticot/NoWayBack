Shader "NoWayBack/SpiritOutline"
{
    Properties
    {
        _RimColor ("Outline Glow Color", Color) = (0.76, 0.88, 1.0, 1)
        _CoreColor ("Void Core Color", Color) = (0.015, 0.02, 0.035, 1)
        _RimPower ("Outline Sharpness", Range(1.0, 6.0)) = 2.6
        _RimIntensity ("Outline Brightness", Range(0.5, 4.0)) = 2.1
        _CoreAlpha ("Dark Core Opacity", Range(0.0, 0.85)) = 0.48
        _GlitchStrength ("VHS Glitch Twitch", Range(0.0, 0.08)) = 0.028
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
                float3 localPos : TEXCOORD2;
                float glitchFlash : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _RimPower;
                float _RimIntensity;
                float _CoreAlpha;
                float _GlitchStrength;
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

                // Slow eerie spectral breathing/drifting sway
                float sway = sin(_Time.y * 1.9 + pos.y * 4.0) * 0.010 * saturate(pos.y);
                pos.x += sway;

                // Sudden unsettling horror VHS twitch every ~3 seconds (head/upper body snaps slightly)
                float tSlice = floor(_Time.y * 14.0);
                float burst = step(0.955, hash11(floor(_Time.y * 2.5)));
                float band = step(0.5, frac(pos.y * 5.0 + hash11(tSlice)));
                float twitch = (hash11(tSlice * 1.7 + band) - 0.5) * 2.0 * _GlitchStrength * burst;
                pos.x += twitch * saturate(pos.y * 0.9);
                pos.z += twitch * 0.4;

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.localPos = pos;
                OUT.glitchFlash = burst;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Sharp haunting Fresnel contour along dress folds, hair, hands & hollow eye sockets
                float ndotv = saturate(abs(dot(N, V)));
                float rim = pow(1.0 - ndotv, _RimPower);
                float fineRim = pow(1.0 - ndotv, _RimPower * 2.2);

                // Rising spectral mist wisps moving gently upward
                float wisp = 0.72 + 0.28 * sin(IN.localPos.y * 16.0 - _Time.y * 2.4 + sin(IN.localPos.x * 14.0) * 1.8);

                // Soft dissolve at bottom hem into forest fog
                float bottomFade = smoothstep(0.03, 0.26, IN.localPos.y);

                // Combine dark light-absorbing void core + glowing spectral contour + subtle glitch flare
                float rimBoost = _RimIntensity * (1.0 + IN.glitchFlash * 0.65);
                half3 rimCol = _RimColor.rgb * (rim * rimBoost * wisp + fineRim * 0.85);
                half3 col = lerp(_CoreColor.rgb, rimCol, saturate(rim * 1.15));

                // Subtle VHS horizontal scan distortion lines on the ghost itself
                float scan = 0.90 + 0.10 * sin(IN.localPos.y * 180.0 + _Time.y * 12.0);
                float alpha = saturate((_CoreAlpha * wisp + rim * 0.92) * bottomFade * scan);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
