Shader "AIGC/Stage Beam"
{
    // Additive shaft of moonlight on a camera-facing card. u runs across the shaft, v from the canopy (0) to the ground
    // (1). Scene depth softens the foot where the card meets the road, and drifting noise reads as dust in the air.
    Properties
    {
        _Color ("Colour", Color) = (0.72, 0.86, 1, 1)
        _Intensity ("Intensity", Float) = 0.16
        _Soft ("Soft intersection (m)", Float) = 0.9
        _Dust ("Dust variation", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _Soft;
                half _Dust;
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
                float3 world : TEXCOORD1;
                half4 tint : COLOR;
                half fog : TEXCOORD2;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.tint = v.tint;
                o.fog = ComputeFogFactor(o.clipPos.z);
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
                half across = sin(PI * saturate(p.uv.x));
                across *= across;
                half along = smoothstep(0.0, 0.22, p.uv.y) * (1.0 - 0.55 * smoothstep(0.55, 1.0, p.uv.y));
                // Long streaks along the shaft drift slowly downward.
                float2 q = float2(p.world.x * 1.7 - p.world.y * 0.55, p.world.y * 0.22 + _Time.y * 0.045);
                half dust = lerp(1.0, 0.45 + 1.1 * (0.65 * Noise(q) + 0.35 * Noise(q * 3.1 + 7.3)), _Dust);
                float2 screen = GetNormalizedScreenSpaceUV(p.clipPos);
                float scene = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float self = LinearEyeDepth(p.clipPos.z, _ZBufferParams);
                half soft = saturate((scene - self) / _Soft);
                half3 c = _Color.rgb * p.tint.rgb * (_Intensity * p.tint.a * across * along * dust * soft);
                return half4(MixFogColor(c, half3(0, 0, 0), p.fog), 0);
            }
            ENDHLSL
        }
    }
}
