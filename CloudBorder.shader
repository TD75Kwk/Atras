Shader "Custom/CloudBorder"
{
    Properties
    {
        _CloudColor ("Cloud Color", Color) = (0.92, 0.94, 0.97, 1)
        _MapMin ("Map Min (x,z)", Vector) = (-223.8, -227.5, 0, 0)
        _MapMax ("Map Max (x,z)", Vector) = (223.8, 209.3, 0, 0)
        _FadeWidth ("Fade Width", Float) = 28
        _Scale ("Noise Scale", Float) = 0.012
        _Speed ("Drift Speed", Float) = 0.008
        _Density ("Density", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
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
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            float4 _CloudColor;
            float4 _MapMin;
            float4 _MapMax;
            float _FadeWidth;
            float _Scale;
            float _Speed;
            float _Density;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += a * noise(p);
                    p = p * 2.03 + float2(17.3, 9.1);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.positionWS.xz;

                // マップ矩形の外側までの距離 (内側では負)
                float2 d = max(_MapMin.xy - p, p - _MapMax.xy);
                float outside = max(d.x, d.y);

                // 縁から外へ向けて雲が濃くなる
                float edge = smoothstep(-_FadeWidth * 0.35, _FadeWidth, outside);

                float2 drift = float2(_Time.y * _Speed, _Time.y * _Speed * 0.37);
                float n = fbm(p * _Scale + drift);
                float n2 = fbm(p * _Scale * 2.7 - drift * 1.6);

                float cloud = smoothstep(1.0 - _Density, 1.05 - _Density + 0.45, n * 0.75 + n2 * 0.35);
                float alpha = edge * lerp(0.55, 1.0, cloud);

                // 雲の陰影をノイズで少し付ける
                float shade = 0.82 + 0.18 * n2;
                return half4(_CloudColor.rgb * shade, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
