Shader "AIGC/Heroine Ink"
{
    // The ink line of the illustrated look: the back faces of a slightly larger shell around the mesh. It is a second
    // material on the same renderer. It also writes depth before the scene is drawn, so that depth of field treats the
    // line as part of her and not as the painted distance behind it.
    Properties
    {
        _BaseMap ("Shadow colours (sRGB)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.96,0.96,0.96,1)
        _InkTint ("Ink over the shadow colours", Color) = (0.42,0.38,0.50,1)
        _FaceSoftness ("Softer line on a drawn face, by the alpha of the map", Range(0,1)) = 0
        _Width ("Width in pixels at 1080p", Range(0,6)) = 1.2
        _Inset ("Pushed back, in metres", Range(0,0.1)) = 0.02
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Front

        HLSLINCLUDE
        #include "HeroineIllustrated.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _InkTint;
            half _Width;
            half _Inset;
            half _FaceSoftness;
        CBUFFER_END

        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 normalWS : TEXCOORD0;
            float2 uv : TEXCOORD1;
            half fog : TEXCOORD2;
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            float3 world = TransformObjectToWorld(v.pos);
            o.normalWS = SmoothNormalWS(v);
            float3 outward = dot(v.hullNormal, v.hullNormal) > 0.25 ? TransformObjectToWorldNormal(v.hullNormal) : o.normalWS;
            // Pushed away from the camera, so the shell shows around her and not in every small crease.
            world -= GetWorldSpaceNormalizeViewDir(world) * _Inset;
            o.clipPos = TransformWorldToHClip(world);
            float2 side = mul((float3x3)UNITY_MATRIX_VP, outward).xy;
            side.x *= _ScreenParams.x / _ScreenParams.y;
            side = side / max(length(side), 1e-4) * _Width / 540.0;
            side.x *= _ScreenParams.y / _ScreenParams.x;
            o.clipPos.xy += side * o.clipPos.w;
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
            Name "ForwardInk"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Ink
            #pragma multi_compile_fog

            half4 Ink(Pixel p) : SV_Target
            {
                half4 under = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv);
                // Her nose is a pixel or two wide in the game. A dark line around it would be a black dot in her face.
                half3 ink = under.rgb * lerp(_InkTint.rgb, half3(1, 1, 1), under.a * _FaceSoftness) * FeedbackTint(_BaseColor.rgb);
                ink = lerp(ink, half3(1.15h, 1.15h, 1.15h), IsFlash(_BaseColor.rgb) * 0.78h);
                return half4(MixFog(ink, p.fog), 1);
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
    }
}
