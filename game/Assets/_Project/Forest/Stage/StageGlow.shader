Shader "AIGC/Stage Glow"
{
    // Additive round glow for particles and cards: dust in the moon shafts, flames, embers and the ember bed. The disc
    // falloff is computed from the quad's UVs, so no texture is needed. Vertex colour carries the particle colour.
    Properties
    {
        _Intensity ("Intensity", Float) = 1
        _Core ("Core sharpness", Range(0.5, 6)) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
                half _Core;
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
                half fog : TEXCOORD1;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.clipPos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                o.tint = v.tint;
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }

            half4 Frag(Pixel p) : SV_Target
            {
                float2 d = p.uv * 2.0 - 1.0;
                half disc = pow(saturate(1.0 - dot(d, d)), _Core);
                half3 c = p.tint.rgb * (p.tint.a * disc * _Intensity);
                return half4(MixFogColor(c, half3(0, 0, 0), p.fog), 0);
            }
            ENDHLSL
        }
    }
}
