Shader "AIGC/Village Painted Lit"
{
    // A flat painting that takes the light of the room, for the stage lighting pass of the village. The sun stands behind
    // the pictures, so their fronts lie in the shade of the evening. Lamps light them back up, with a relief read off the
    // brushwork. Panes and lanterns shine by themselves, and edges that face the sunset get a thin rim of light.
    // Pictures are blended back to front by render queue. They stay in the opaque range and write depth, so the depth of
    // field can tell them from the distance behind them.
    Properties
    {
        _BaseMap ("Painting", 2D) = "white" {}
        _BaseColor ("Tint, also set by SwingDoor", Color) = (1, 1, 1, 1)
        _ReliefMap ("Slope right and up, own light in blue", 2D) = "grey" {}
        _Relief ("Strength of the relief", Range(0, 2)) = 0
        [Header(Evening shade)]
        _Shade ("Light at the foot", Color) = (1, 1, 1, 1)
        _ShadeTop ("Light at the top", Color) = (1, 1, 1, 1)
        _ShadeSpan ("Height of foot and top (m)", Vector) = (0, 8, 0, 0)
        [Header(Light of its own)]
        [HDR] _OwnLight ("Panes and lanterns", Color) = (0, 0, 0, 1)
        _Boost ("Extra brightness of the brightest paint", Float) = 0
        _BoostStart ("Brightness where it starts", Range(0, 1)) = 0.6
        [Header(Lamps)]
        _LampShare ("Share of the room's lamps", Float) = 0
        _LampKnee ("How soon a near lamp stops getting brighter", Float) = 0.8
        [Header(Sun on the painted pavement)]
        _Pavement ("Height of its upper edge (m), depth where the shade is looked up, strength", Vector) = (0, 0, 0, 0)
        [Header(Rim toward the sunset)]
        [HDR] _RimColor ("Colour", Color) = (0, 0, 0, 1)
        _RimWidth ("Width in texels", Float) = 5
        _RimReach ("Distance from the sun where it fades (m), least share", Vector) = (18, 0.35, 0, 0)
        _Sun ("Place of the sun in the room", Vector) = (0, 5, 60, 0)
        [Header(Blending)]
        _SrcBlend ("SrcBlend", Float) = 5
        _DstBlend ("DstBlend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ReliefMap);
        SAMPLER(sampler_ReliefMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseMap_TexelSize;
            float4 _Sun;
            float4 _ShadeSpan;
            float4 _RimReach;
            float4 _Pavement;
            half4 _BaseColor;
            half4 _Shade;
            half4 _ShadeTop;
            half4 _RimColor;
            half4 _OwnLight;
            half _Relief;
            half _Boost;
            half _BoostStart;
            half _LampShare;
            half _LampKnee;
            float _RimWidth;
        CBUFFER_END

        struct Vertex
        {
            float3 pos : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct Pixel
        {
            float4 clipPos : SV_POSITION;
            float3 world : TEXCOORD0;
            float2 uv : TEXCOORD1;
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            return o;
        }

        // The pictures face the camera, whatever the winding of their mesh.
        half4 Depth(Pixel p) : SV_Target
        {
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).a * _BaseColor.a - 0.5);
            return half4(PackNormalWSToTexture(float3(0, 0, -1)), 0);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite On
            // Flames and smoke lie in the same plane and are drawn later.
            Offset 1, 1

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Shade
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            // The pavement is level ground painted on an upright picture. It takes the sun of the street in front of it, so
            // the light that falls through a gap in the walls crosses the kerb.
            half3 Pavement(Pixel p)
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(float3(p.world.x, 0, _Pavement.y)));
                half edge = 1.0h - smoothstep(_Pavement.x * 0.75, _Pavement.x, p.world.y);
                return sun.color * (sun.shadowAttenuation * saturate(sun.direction.y) * edge * _Pavement.z);
            }

            half3 Lamps(Pixel p, half3 n)
            {
                half3 sum = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = p.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, p.world);
                    half facing = saturate(dot(n, light.direction) * 0.8h + 0.2h);
                    sum += light.color * (light.distanceAttenuation * facing);
                LIGHT_LOOP_END
                #endif
                sum *= _LampShare;
                return sum / (1.0h + _LampKnee * max(sum.r, max(sum.g, sum.b)));
            }

            // Edges with open sky behind them, on the side of the sun and a little from above.
            half Rim(Pixel p, half alpha)
            {
                float3 eye = _WorldSpaceCameraPos, ray = _Sun.xyz - eye;
                float2 sun = eye.xy + ray.xy * ((p.world.z - eye.z) / ray.z);
                float2 way = sun - p.world.xy;
                float far = length(way);
                float2 toward = normalize(way / max(far, 0.01) + float2(0, 0.9));
                float2 texels = toward * _RimWidth * _BaseMap_TexelSize.xy;
                half beyond = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv + texels).a * 0.5h
                            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv + texels * 0.5).a * 0.5h;
                return saturate(alpha - beyond) * lerp(_RimReach.y, 1.0, exp(-far / _RimReach.x));
            }

            half4 Shade(Pixel p) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv) * _BaseColor;
                clip(paint.a - 0.01h);
                half3 relief = SAMPLE_TEXTURE2D(_ReliefMap, sampler_ReliefMap, p.uv).rgb;
                half2 slope = (relief.xy * 2.0h - 1.0h) * _Relief;
                half3 n = normalize(half3(slope, -1.0h));

                half up = saturate((p.world.y - _ShadeSpan.x) / (_ShadeSpan.y - _ShadeSpan.x));
                half3 light = lerp(_Shade.rgb, _ShadeTop.rgb, up);
                // The sky is above, so upper edges of stones and beams are a little lighter than lower ones.
                light *= 1.0h + 0.35h * slope.y;
                light += Lamps(p, n);
                if (_Pavement.z > 0 && p.world.y < _Pavement.x)
                    light += Pavement(p);
                half3 own = relief.z * _OwnLight.rgb;
                half bright = smoothstep(_BoostStart, 1.0h, max(paint.r, max(paint.g, paint.b))) * _Boost;
                half3 colour = paint.rgb * (light * (1.0h + bright) + own);
                if (_RimWidth > 0 && any(_RimColor.rgb))
                    colour += _RimColor.rgb * Rim(p, paint.a);
                return half4(colour, saturate(paint.a));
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

        Pass
        {
            // The outline of the houses falls onto the street. Used by the shadow-only copies of the pictures.
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            Pixel ShadowVert(Vertex v)
            {
                Pixel p = Vert(v);
                p.clipPos = ApplyShadowClamping(p.clipPos);
                return p;
            }
            ENDHLSL
        }
    }
}
