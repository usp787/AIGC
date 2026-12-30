Shader "AIGC/Thermal Sky"
{
    // Clouds as a thermal camera sees them. The map holds the heat of the painted clouds, and the palette turns heat into
    // violet, red and yellow. The heat drifts, boils and slowly shifts its colours, so the sky never holds still.
    Properties
    {
        _HeatMap ("Heat of the clouds, repeats across", 2D) = "grey" {}
        _Palette ("Colours from cold to hot", 2D) = "white" {}
        _Drift ("Drift, pictures per second", Float) = 0.0012
        _Boil ("Largest shift of the clouds, share of the picture", Vector) = (0.012, 0.016, 0, 0)
        _BoilSpeed ("Speed of that", Float) = 0.12
        _Pulse ("How far the colours shift", Range(0, 0.4)) = 0.12
        _Contrast ("Contrast of the heat", Range(0.5, 2)) = 1.1
        _Level ("Hotter or colder", Range(-0.5, 0.5)) = 0
        _Brightness ("Brightness", Float) = 1
        [HDR] _Glow ("Extra light of the hottest parts", Color) = (0.5, 0.25, 0, 1)
        [Header(Lower edge)]
        _Mist ("Mist under the clouds", Color) = (0.2, 0.12, 0.3, 1)
        _MistSpan ("Height where only mist is left, and where it ends", Vector) = (0.25, 0.42, 0, 0)
        [Header(A patch of it. The vertex alpha is its share)]
        _SrcBlend ("SrcBlend", Float) = 1
        _DstBlend ("DstBlend", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        ZWrite [_ZWrite]
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_HeatMap);
            SAMPLER(sampler_HeatMap);
            TEXTURE2D(_Palette);
            SAMPLER(sampler_Palette);

            CBUFFER_START(UnityPerMaterial)
                float4 _HeatMap_ST;
                float4 _Boil;
                float4 _MistSpan;
                half4 _Glow;
                half4 _Mist;
                float _Drift;
                float _BoilSpeed;
                half _Pulse;
                half _Contrast;
                half _Level;
                half _Brightness;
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
                half share : TEXCOORD1;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.clipPos = TransformObjectToHClip(v.pos);
                o.uv = TRANSFORM_TEX(v.uv, _HeatMap);
                o.share = v.tint.a;
                return o;
            }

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
                f = f * f * f * (f * (f * 6 - 15) + 10);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Pixel p) : SV_Target
            {
                // Wrapped, so the noise stays smooth in a long session.
                float time = fmod(_Time.y, 7200);
                float boil = time * _BoilSpeed;
                float2 slow = Noise(p.uv * float2(7, 4) + float2(boil * 0.3, -boil)) - 0.5;
                float2 fast = Noise(p.uv * float2(19, 11) + float2(-boil * 0.5, -boil * 1.7) + 31) - 0.5;
                float2 uv = p.uv + (slow * 1.4 + fast * 0.6) * _Boil.xy;
                uv.x += frac(time * _Drift);
                half heat = SAMPLE_TEXTURE2D(_HeatMap, sampler_HeatMap, uv).r;
                half shift = Noise(p.uv * float2(4, 3) + float2(boil * 0.4, boil * 0.25) + 77).x - 0.5;
                heat = saturate((heat - 0.5) * _Contrast + 0.5 + _Level + shift * _Pulse);
                // Half a texel in from both ends of the palette.
                half3 colour = SAMPLE_TEXTURE2D_LOD(_Palette, sampler_Palette, float2(heat * 0.996 + 0.002, 0.5), 0).rgb;
                colour = colour * _Brightness + _Glow.rgb * smoothstep(0.72, 1.0, heat);
                half mist = 1 - smoothstep(_MistSpan.x, _MistSpan.y, p.uv.y);
                return half4(lerp(colour, _Mist.rgb, mist), p.share);
            }
            ENDHLSL
        }
    }
}
