Shader "AIGC/Painted Flow"
{
    // Sets a painted flame or a painted plume of smoke in motion. Noise that travels upward bends the picture, more so the
    // higher above _Pin, and can break up its opacity. Fire adds light, smoke is blended. Unlit.
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint, alpha may exceed 1", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity, set by FireFlicker", Float) = 1
        _Pin ("Height below which nothing moves", Range(0, 1)) = 0.2
        _Full ("Height of full movement", Range(0, 1)) = 0.7
        _Cells ("Noise cells across and up", Vector) = (3, 3, 0, 0)
        _Rise ("Noise cells per second, upward", Float) = 1
        _Sway ("Largest shift across and up, share of the picture", Vector) = (0.05, 0.05, 0, 0)
        _Echo ("Strength of a second, mirrored picture", Range(0, 1)) = 0
        _Breakup ("How much the noise thins the picture", Range(0, 1)) = 0
        _SrcBlend ("SrcBlend", Float) = 5
        _DstBlend ("DstBlend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Cells;
                float4 _Sway;
                half4 _BaseColor;
                float _Intensity;
                float _Pin;
                float _Full;
                float _Rise;
                float _Echo;
                float _Breakup;
            CBUFFER_END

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

            float2 Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            // Two smooth random values from 0 to 1.
            float2 Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float2 Drift(float2 uv, float seed)
            {
                // Wrapped, so the noise stays smooth in a long session.
                float rise = fmod(_Time.y * _Rise, 1000);
                float2 p = float2(uv.x, uv.y) * _Cells.xy + float2(seed, -rise);
                return Noise(p) * 0.68 + Noise(p * 2.1 + float2(7.7, -rise * 0.9)) * 0.32;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float grow = smoothstep(_Pin, _Full, IN.uv.y);
                float2 drift = Drift(IN.uv, 0);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv + (drift * 2 - 1) * _Sway.xy * grow);
                if (_Echo > 0)
                {
                    float2 other = Drift(IN.uv, 31.7);
                    float2 mirrored = float2(1 - IN.uv.x, IN.uv.y) + (other * 2 - 1) * _Sway.xy * grow;
                    c = max(c, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, mirrored) * (_Echo * grow));
                }
                // Dense and thin puffs, carried up by the same noise.
                c.a *= lerp(1, clamp(drift.x * 3.2 - 0.85, 0, 1.4), _Breakup * grow);
                return half4(c.rgb * _BaseColor.rgb * _Intensity, saturate(c.a * _BaseColor.a));
            }
            ENDHLSL
        }
    }
}
