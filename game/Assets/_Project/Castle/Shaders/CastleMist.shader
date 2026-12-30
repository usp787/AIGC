Shader "AIGC/Castle Mist"
{
    // A sheet of mist. Thickest at its foot, gone at its top, and torn by noise that drifts along the wall.
    Properties
    {
        _Color ("Colour, alpha is the thickness", Color) = (0.4, 0.25, 0.5, 0.6)
        _Top ("Share of the height where it is gone", Range(0.05, 1)) = 1
        _Foot ("Share of the height over which it sets in from below", Range(0, 1)) = 0
        _Cells ("Noise cells across and up", Vector) = (6, 2, 0, 0)
        _Drift ("Cells per second", Float) = 0.05
        _Torn ("How much the noise thins it", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Cells;
                float _Drift;
                half _Top;
                half _Torn;
                half _Foot;
            CBUFFER_END

            struct Vertex
            {
                float3 pos : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            struct Pixel
            {
                float4 clipPos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.clipPos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Pixel p) : SV_Target
            {
                float drift = fmod(_Time.y, 7200) * _Drift;
                float2 q = p.uv * _Cells.xy;
                half noise = Noise(q + float2(drift, 0)) * 0.6 + Noise(q * 2.3 + float2(drift * 1.6, 9)) * 0.4;
                half high = 1 - smoothstep(0, _Top, p.uv.y + (noise - 0.5) * 0.35);
                high *= smoothstep(0, 1, saturate(p.uv.y / max(_Foot, 1e-4)));
                half thick = high * lerp(1, saturate(noise * 1.7 - 0.15), _Torn);
                return half4(_Color.rgb * p.tint.rgb, saturate(thick * _Color.a * p.tint.a));
            }
            ENDHLSL
        }
    }
}
