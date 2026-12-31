Shader "AIGC/Heroine Illustrated"
{
    // Two painted colour maps, one for light and one for shadow, chosen by a key light that belongs to the heroine.
    // The room's own lamps only add on top, so she keeps the same clear values everywhere on the road.
    Properties
    {
        _BaseMap ("Lit colours (sRGB), alpha is the share of the rim light", 2D) = "white" {}
        _ShadeMap ("Shadow colours (sRGB)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.96,0.96,0.96,1)
        _ShadeTint ("Shadow tint", Color) = (1,1,1,1)
        _Brightness ("Brightness", Range(0,2)) = 1
        [Toggle] _TintReplaces ("Feedback colour replaces the paint", Float) = 0
        [Header(Key light)]
        _KeyDirection ("Toward it: forward, up, to the camera", Vector) = (0.62,0.62,0.62,0)
        _KeyEdge ("Shadow edge", Range(-1,1)) = 0.18
        _KeySoftness ("Edge softness", Range(0.001,1)) = 0.12
        [Header(Rim light)]
        [HDR] _RimColor ("Colour", Color) = (0.16,0.24,0.33,1)
        _RimDirection ("Toward it: forward, up, to the camera", Vector) = (-0.8,0.6,-0.15,0)
        _RimStart ("Where it starts, 1 is the silhouette", Range(0,1)) = 0.42
        [Header(Face card)]
        [Toggle(_FACE_CARD)] _FaceCard ("Lay a drawn face over the skin", Float) = 0
        [NoScaleOffset] _FaceMap ("Forelocks, brows, eyes and mouth (sRGB), alpha is their cover", 2D) = "black" {}
        _FaceShade ("Face card in shadow", Color) = (0.77,0.68,0.74,1)
        [Header(Room)]
        _RoomLight ("Share of the room's lamps", Range(0,1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Back

        HLSLINCLUDE
        #include "HeroineIllustrated.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ShadeMap);
        TEXTURE2D(_FaceMap);
        SAMPLER(sampler_FaceMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeTint;
            half4 _RimColor;
            half4 _KeyDirection;
            half4 _RimDirection;
            half4 _FaceShade;
            half _Brightness;
            half _KeyEdge;
            half _KeySoftness;
            half _RimStart;
            half _RoomLight;
            half _TintReplaces;
        CBUFFER_END

        // Set for the whole room by SunlitTone. Zero, as in a room without it, changes nothing.
        half4 _StageTone;   // Change of her own light, 0.2 is a fifth brighter.
        half4 _StageRim;    // Added to the rim light.

        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            #if defined(_FACE_CARD)
            float2 card : TEXCOORD4;
            #endif
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.normalWS = SmoothNormalWS(v);
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.clipPos.z);
            #if defined(_FACE_CARD)
            o.card = v.card;
            #endif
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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma shader_feature_local _FACE_CARD

            // A direction given as (forward, up, toward the camera), turned to the side she faces. The camera looks along +Z.
            half3 HeroDirection(half4 d)
            {
                return normalize(half3(d.x * Facing(), d.y, -d.z));
            }

            // Lamps, pools of moonlight, the campfire and the strike light. The moon is left out: her key replaces it.
            half3 RoomLight(Pixel p, half3 n)
            {
                half3 sum = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = p.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, p.world, half4(1, 1, 1, 1));
                    half wrap = saturate(dot(n, light.direction) * 0.6h + 0.4h);
                    sum += light.color * (light.distanceAttenuation * light.shadowAttenuation * wrap);
                LIGHT_LOOP_END
                #endif
                return sum;
            }

            half4 Shade(Pixel p) : SV_Target
            {
                half3 n = normalize(p.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(p.world);
                half3 tint = FeedbackTint(_BaseColor.rgb) * _Brightness;
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv);
                half4 under = SAMPLE_TEXTURE2D(_ShadeMap, sampler_BaseMap, p.uv);
                #if defined(_FACE_CARD)
                // Her features are a picture of their own, so an expression only needs another picture. The alpha of the
                // shadow map keeps it on the front of her head.
                half4 card = SAMPLE_TEXTURE2D(_FaceMap, sampler_FaceMap, p.card);
                half cover = card.a * under.a;
                paint.rgb = lerp(paint.rgb, card.rgb, cover);
                under.rgb = lerp(under.rgb, card.rgb * _FaceShade.rgb, cover);
                #endif
                half3 lit = paint.rgb * tint;
                half3 shade = under.rgb * _ShadeTint.rgb * tint;
                // An attack warning on a dark weapon must show in its own colour. Multiplied with iron it would vanish.
                // The resting tint of 0.96 arrives here in linear space.
                half3 change = abs(_BaseColor.rgb - 0.912h);
                half replace = _TintReplaces * step(0.03h, max(change.r, max(change.g, change.b)));
                lit = lerp(lit, _BaseColor.rgb, replace);
                shade = lerp(shade, _BaseColor.rgb * 0.62h, replace);

                half key = smoothstep(_KeyEdge, _KeyEdge + _KeySoftness, dot(n, HeroDirection(_KeyDirection)));
                half3 colour = lerp(shade, lit, key) * (1.0h + _StageTone.rgb);
                colour += lit * RoomLight(p, n) * _RoomLight;

                half edge = smoothstep(_RimStart, _RimStart + 0.25h, 1.0h - saturate(dot(n, view)));
                half behind = smoothstep(0.10h, 0.35h, dot(n, HeroDirection(_RimDirection)));
                // Partly in the surface's own colour, so her hair catches a warm edge and not a grey one. None on a warning:
                // the flat side of a raised blade counts as an edge, and a cool rim turns its orange white. None on the mantle
                // either, by the alpha of its paint: hanging cloth is nearly flat, so a whole fold would light up at once.
                colour += (_RimColor.rgb + _StageRim.rgb) * saturate(0.5h + 2.0h * lit) * (edge * behind * paint.a * (1.0h - replace));

                colour = lerp(colour, half3(1.15h, 1.15h, 1.15h), IsFlash(_BaseColor.rgb) * 0.78h);
                return half4(MixFog(colour, p.fog), 1);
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
