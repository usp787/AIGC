Shader "AIGC/Fading Rock"
{
    // The plain mode of AIGC/Astra Surface (paint by UV, vertex tint, the same light) with a dithered fade. It stays opaque,
    // so depth of field and ambient occlusion treat it like the rock around it. HiddenRoom drives _Fade.
    Properties
    {
        _BaseMap ("Paint", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.12
        _Paint ("Paint contribution", Range(0,1)) = 0.48
        _Fade ("Cover", Range(0,1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Smoothness, _Paint, _Fade;
        CBUFFER_END

        struct Vertex
        {
            float3 pos : POSITION;
            float3 n : NORMAL;
            float2 uv : TEXCOORD0;
            half4 tint : COLOR;
        };
        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half4 tint : COLOR;
            half fog : TEXCOORD3;
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.normal = TransformObjectToWorldNormal(v.n);
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = v.uv;
            o.tint = v.tint;
            o.fog = ComputeFogFactor(o.clipPos.z);
            return o;
        }

        // Keeps every pixel at 1 and none at 0.
        void Dither(float4 clipPos)
        {
            clip(_Fade - 0.001 - 0.998 * InterleavedGradientNoise(clipPos.xy, 0));
        }

        half4 Depth(Pixel p) : SV_Target
        {
            Dither(p.clipPos);
            return half4(PackNormalWSToTexture(normalize(p.normal)), 0);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Shade
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Shade(Pixel p) : SV_Target
            {
                Dither(p.clipPos);
                InputData d = (InputData)0;
                d.positionWS = p.world;
                d.normalWS = normalize(p.normal);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p.world);
                d.shadowCoord = TransformWorldToShadowCoord(p.world);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                d.shadowMask = 1;
                SurfaceData srf = (SurfaceData)0;
                srf.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).rgb * p.tint.rgb * _BaseColor.rgb;
                srf.smoothness = _Smoothness;
                srf.normalTS = half3(0,0,1);
                srf.occlusion = 1;
                srf.alpha = 1;
                half3 lit = UniversalFragmentPBR(d, srf).rgb;
                lit = lerp(lit, srf.albedo * half3(.78,.89,1), _Paint);
                return half4(MixFog(lit, p.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
