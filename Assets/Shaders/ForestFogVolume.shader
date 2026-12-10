Shader "NoWayBack/ForestFogVolume"
{
    Properties
    {
        _FogColor ("Fog Tint", Color) = (0.16, 0.175, 0.195, 1)
        _HighlightColor ("Mist Wisp Tint", Color) = (0.24, 0.26, 0.29, 1)
        _Opacity ("Max Fog Opacity", Range(0.05, 0.95)) = 0.42
        _NoiseScale ("Mist Cloud Scale", Range(0.02, 0.5)) = 0.11
        _ScrollSpeed ("Drift Speed", Range(0.0, 0.5)) = 0.045
        _BottomFade ("Bottom Soft Edge", Range(0.01, 0.35)) = 0.08
        _TopFadeStart ("Top Fade Start", Range(0.15, 0.85)) = 0.38
        _SideFade ("Horizontal Edge Fade", Range(0.02, 0.45)) = 0.22
        _AngleFade ("Grazing Angle Fade", Range(0.05, 0.8)) = 0.32
        _NearFadeDist ("Camera Near Soft Dist", Range(0.5, 8.0)) = 2.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForestFogPass"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _HighlightColor;
                float _Opacity;
                float _NoiseScale;
                float _ScrollSpeed;
                float _BottomFade;
                float _TopFadeStart;
                float _SideFade;
                float _AngleFade;
                float _NearFadeDist;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                for (int k = 0; k < 3; k++)
                {
                    v += amp * vnoise(p);
                    p = p * 2.04 + float2(17.1, 31.7);
                    amp *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posWS = posWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 camVec = _WorldSpaceCameraPos - IN.posWS;
                float dist = length(camVec);
                float3 V = camVec / max(dist, 0.0001);
                float3 N = normalize(IN.normalWS);

                // Hide flat plane edge when viewed nearly edge-on
                float ndotv = abs(dot(N, V));
                float angleMask = smoothstep(0.04, _AngleFade, ndotv);

                // Softly fade only right in front of the player's nose so there's no harsh clipping plane
                float nearMask = smoothstep(0.6, _NearFadeDist, dist);

                // Smooth UV masks (soft bottom into terrain, gradual mist taper upward, feathered sides)
                float bottomMask = smoothstep(0.0, _BottomFade, IN.uv.y);
                float topMask = 1.0 - smoothstep(_TopFadeStart, 1.0, IN.uv.y);
                float sideMask = smoothstep(0.0, _SideFade, IN.uv.x) * smoothstep(1.0, 1.0 - _SideFade, IN.uv.x);

                // Seamless world-space drifting night mist clouds
                float t = _Time.y * _ScrollSpeed;
                float2 wCoord = float2(IN.posWS.x + IN.posWS.z, IN.posWS.y * 1.45) * _NoiseScale;
                float n1 = fbm(wCoord + float2(t, -t * 0.25));
                float n2 = fbm(wCoord * 1.65 - float2(t * 0.72, t * 0.18) + float2(5.3, 2.7));
                float mist = saturate(n1 * 0.62 + n2 * 0.52);

                // Denser near ground, wispy tendrils higher up
                float heightCloud = lerp(0.55, 1.0, mist);
                half3 col = lerp(_FogColor.rgb, _HighlightColor.rgb, smoothstep(0.35, 0.85, mist));

                float alpha = _Opacity * heightCloud * bottomMask * topMask * sideMask * angleMask * nearMask;
                return half4(col, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
