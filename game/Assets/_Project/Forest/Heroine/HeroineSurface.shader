Shader "AIGC/Heroine Surface"
{
    Properties
    {
        _BaseMap ("Albedo (sRGB)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.96,0.96,0.96,1)
        _BumpMap ("Normal (Linear)", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0,2)) = 0.65
        _Smoothness ("Smoothness", Range(0,1)) = 0.16
        _Metallic ("Metallic", Range(0,1)) = 0
        _Paint ("Painted Wrap", Range(0,1)) = 0.34
        _RimStrength ("Moon Rim", Range(0,1)) = 0.45
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half _Paint;
            half _RimStrength;
        CBUFFER_END

        struct Vertex
        {
            float3 pos : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
        };

        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half fog : TEXCOORD4;
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.normalWS = TransformObjectToWorldNormal(v.normal);
            float3 tWS = TransformObjectToWorldDir(v.tangent.xyz);
            o.tangentWS = float4(tWS, v.tangent.w * GetOddNegativeScale());
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.clipPos.z);
            return o;
        }

        half4 DepthNormalsFrag(Pixel p) : SV_Target
        {
            return half4(PackNormalWSToTexture(normalize(p.normalWS)), 0);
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
                half3 texAlbedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.uv), _BumpScale);

                float3 nWS = normalize(p.normalWS);
                float3 tWS = normalize(p.tangentWS.xyz);
                float3 bWS = cross(nWS, tWS) * p.tangentWS.w;
                float3 n = normalize(tWS * normalTS.x + bWS * normalTS.y + nWS * normalTS.z);
                half3 view = GetWorldSpaceNormalizeViewDir(p.world);

                // Materials default to _BaseColor = (0.96, 0.96, 0.96, 1). CombatFeedback flashes pure white (1, 1, 1)
                // on damage and darkens/tints on defeat or dodge via MaterialPropertyBlock.
                half minC = min(_BaseColor.r, min(_BaseColor.g, _BaseColor.b));
                half isFlash = step(0.995h, minC);
                half3 tintScale = lerp(_BaseColor.rgb / 0.96h, half3(1, 1, 1), isFlash);
                half3 albedo = saturate(texAlbedo * tintScale);

                InputData d = (InputData)0;
                d.positionWS = p.world;
                d.normalWS = n;
                d.viewDirectionWS = view;
                d.shadowCoord = TransformWorldToShadowCoord(p.world);
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                d.shadowMask = 1;

                SurfaceData srf = (SurfaceData)0;
                srf.albedo = albedo;
                srf.metallic = _Metallic;
                srf.smoothness = _Smoothness;
                srf.normalTS = half3(0, 0, 1);
                srf.occlusion = 1;
                srf.alpha = 1;

                half3 lit = UniversalFragmentPBR(d, srf).rgb;

                // Astra-harmonized painted wrap shading that preserves full UV RGB detail.
                Light mainLight = GetMainLight(d.shadowCoord);
                half key = dot(n, mainLight.direction) * mainLight.shadowAttenuation;
                half band = smoothstep(-0.08h, 0.34h, key);
                half3 wrapFill = lerp(half3(0.32h, 0.38h, 0.47h), half3(1.18h, 1.13h, 1.07h), band);
                half edge = pow(1.0h - saturate(dot(n, view)), 3.0h) * saturate(n.y + 0.55h);
                lit = lerp(lit, albedo * wrapFill, _Paint) + edge * half3(0.11h, 0.17h, 0.22h) * _RimStrength;

                // Crisp hit-flash response for CombatFeedback.
                lit = lerp(lit, half3(1.15h, 1.15h, 1.15h), isFlash * 0.78h);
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
            #pragma fragment DepthNormalsFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormalsFrag
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Pixel ShadowVert(Vertex v)
            {
                Pixel p = Vert(v);
                float3 l = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    l = normalize(_LightPosition - p.world);
                #endif
                p.clipPos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p.world, p.normalWS, l)));
                return p;
            }
            ENDHLSL
        }
    }
}
