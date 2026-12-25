Shader "AIGC/Village Street"
{
    // The cobbled street of the village. Like the plain branch of AIGC/Astra Surface, with a relief for the stones, so the
    // low sun and the lamps catch their edges. Earth, moss, cracks and stains from tools/pipeline/build_village_wear.py
    // lie over the clean cobbles. AstraGrounding sets _Foot0 to _Foot2.
    Properties
    {
        _BaseMap ("Painting", 2D) = "white" {}
        _ReliefMap ("Slope right and away, height in blue", 2D) = "grey" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Relief ("Strength of the relief", Range(0, 2)) = 0.7
        _Smoothness ("Smoothness of the stones", Range(0, 1)) = 0.4
        _Earth ("Smoothness between the stones", Range(0, 1)) = 0.05
        _Contact ("Darkness under the feet", Range(0, 1)) = 0.79

        [Header(Wear)]
        _EarthMap ("Packed earth", 2D) = "grey" {}
        _WearMap ("Earth, moss, tone of the stones, cracks", 2D) = "black" {}
        _WearArea ("Left, near, width and depth of the wear map", Vector) = (0, 0, 1, 1)
        _EarthTile ("Width and depth of one tile of earth", Vector) = (6.1, 12.2, 0, 0)
        _Wear ("Wear, 0 is the clean street", Range(0, 1)) = 0
        _EarthLevel ("More or less earth", Range(-0.5, 0.5)) = 0
        _Moss ("Strength of the moss", Range(0, 1)) = 0.7
        _MossColor ("Moss", Color) = (0.30, 0.31, 0.17, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ReliefMap);
        TEXTURE2D(_EarthMap);
        TEXTURE2D(_WearMap);
        SAMPLER(sampler_WearMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _Foot0, _Foot1, _Foot2;
            half4 _BaseColor;
            half _Relief;
            half _Smoothness;
            half _Earth;
            half _Contact;
            float4 _WearArea, _EarthTile;
            half4 _MossColor;
            half _Wear, _EarthLevel, _Moss;
        CBUFFER_END

        struct Vertex
        {
            float3 pos : POSITION;
            float3 normal : NORMAL;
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
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.tint = v.tint;
            return o;
        }

        half4 Depth(Pixel p) : SV_Target
        {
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

            half Contact(float3 world, float4 foot)
            {
                float2 delta = (world.xz - foot.xy) * float2(1.94, 1.3) / max(foot.w, 0.01);
                return foot.z * exp2(-3.0 * dot(delta, delta));
            }

            // Mean brightness of the two paintings.
            static const half EarthGreen = 0.097h, StoneGrey = 0.207h;

            // Turns the clean paint into the worn one. Returns how much of the pixel is under earth or moss.
            half Weather(inout half3 paint, half height, float2 ground)
            {
                half3 earth = SAMPLE_TEXTURE2D(_EarthMap, sampler_BaseMap, ground / _EarthTile.xy).rgb;
                half4 wear = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, (ground - _WearArea.xy) / _WearArea.zw);
                half level = saturate(wear.r + _EarthLevel), grain = earth.g / EarthGreen;

                // Every stone has its own tone, grime toward its rim and a film of dust.
                half rim = 1.0h - smoothstep(0.3h, 1.0h, height);
                half3 stone = paint * ((1.0h + (wear.b * 2.0h - 1.0h) * 0.5h) * (0.92h - 0.32h * rim) * wear.a);
                half film = saturate(min(0.14h + 0.5h * level + 0.15h * rim, 0.7h) * min(0.5h + 0.5h * grain, 1.3h));
                half3 dust = earth * (0.45h + dot(stone, 1.0h / 3.0h) / StoneGrey);
                stone = lerp(stone, dust, film);

                // Earth fills the joints first and then climbs the stones. Pebbles in it stick out.
                half cover = smoothstep(-0.16h, 0.16h, level * 1.2h + (grain - 1.0h) * 0.25h - height - 0.06h);
                half3 worn = lerp(stone, earth * (0.8h + 0.2h * wear.a), cover);
                half moss = smoothstep(0.3h, 0.95h, wear.g * 1.3h - height * 0.7h + (grain - 1.0h) * 0.6h) * _Moss;
                worn = lerp(worn, _MossColor.rgb * (0.5h + 0.6h * grain), moss);

                paint = lerp(paint, worn, _Wear);
                return max(cover, moss) * _Wear;
            }

            half4 Shade(Pixel p) : SV_Target
            {
                half3 relief = SAMPLE_TEXTURE2D(_ReliefMap, sampler_BaseMap, p.uv).rgb;
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).rgb;
                half buried = Weather(paint, relief.z, p.world.xz);
                half2 slope = (relief.xy * 2.0h - 1.0h) * _Relief * (1.0h - 0.8h * buried);

                InputData d = (InputData)0;
                d.positionWS = p.world;
                // The street is level. The picture runs right along X and away from the camera along Z.
                d.normalWS = normalize(half3(slope.x, 1.0h, slope.y));
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p.world);
                d.shadowCoord = TransformWorldToShadowCoord(p.world);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                d.shadowMask = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = paint * p.tint.rgb * _BaseColor.rgb;
                surface.smoothness = lerp(_Earth, _Smoothness, relief.z * (1.0h - buried));
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 lit = UniversalFragmentPBR(d, surface).rgb;
                half feet = max(Contact(p.world, _Foot0), max(Contact(p.world, _Foot1), Contact(p.world, _Foot2)));
                return half4(lit * (1.0h - _Contact * feet), 1);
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
