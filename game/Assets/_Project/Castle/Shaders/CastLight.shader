Shader "AIGC/Cast Light"
{
    // The light that falls through a window into the room. Every surface with this material shows the part of the window
    // from which light arrives there. Flat on the floor, that is the picture of the window. On upright sheets one behind
    // the other, it is the shaft of light in the dust. The colours come from the panes, or with _SKY from the burning sky
    // behind clear panes. The vertex alpha is the share of a sheet. WindowGlow sets _Rise.
    Properties
    {
        _Picture ("Coloured glass, or where the panes are", 2D) = "black" {}
        _Window ("Middle of the picture and half its size (m)", Vector) = (0, 5, 3, 3)
        _Way ("Shift per metre toward the camera, depth of the window", Vector) = (0, -1, 5, 0)
        _Colour ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 0.5
        _Blur ("Mip level at the window, and what every metre adds", Vector) = (3, 0.3, 0, 0)
        _Fall ("Loss per metre", Float) = 0.08
        _Pure ("Purity of the colours", Range(0.5, 2)) = 1.2
        _Dust ("Streaks of dust", Range(0, 1)) = 0
        _Rise ("Strength of the light", Float) = 1
        [Header(Coloured glass)]
        _Speed ("Speed of the light behind it", Float) = 0.12
        _Depth ("How much it changes", Range(0, 1)) = 0.6
        [Header(Clear panes)]
        [Toggle(_SKY)] _Sky ("Colours of the sky", Float) = 0
        _HeatMap ("Heat of the clouds", 2D) = "grey" {}
        _Palette ("Colours from cold to hot", 2D) = "white" {}
        _SkyArea ("Left, bottom, width and height of the sky (m)", Vector) = (0, 0, 40, 20)
        _Drift ("Drift, pictures per second", Float) = 0.0012
        [Header(Blending)]
        _SrcBlend ("One adds light. DstColor lights up what is there", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Light"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _SKY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GlassFlow.hlsl"

            TEXTURE2D(_Picture);
            SAMPLER(sampler_Picture);
            TEXTURE2D(_HeatMap);
            SAMPLER(sampler_HeatMap);
            TEXTURE2D(_Palette);
            SAMPLER(sampler_Palette);

            CBUFFER_START(UnityPerMaterial)
                float4 _Picture_ST;
                float4 _HeatMap_ST;
                float4 _Window;
                float4 _Way;
                float4 _Blur;
                float4 _SkyArea;
                half4 _Colour;
                float _Speed;
                float _Drift;
                float _Fall;
                half _Intensity, _Pure, _Dust, _Rise, _Depth;
            CBUFFER_END

            struct Vertex
            {
                float3 pos : POSITION;
                half4 tint : COLOR;
            };

            struct Pixel
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half share : TEXCOORD1;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.share = v.tint.a;
                return o;
            }

            half4 Frag(Pixel p) : SV_Target
            {
                float way = _Way.z - p.world.z;
                float2 from = p.world.xy - _Way.xy * way;           // Where the light came through the window
                float2 q = (from - _Window.xy) / _Window.zw;
                half4 glass = SAMPLE_TEXTURE2D_LOD(_Picture, sampler_Picture, q * 0.5 + 0.5, _Blur.x + _Blur.y * way);
                #if defined(_SKY)
                float2 above = (from - _SkyArea.xy) / _SkyArea.zw + float2(frac(fmod(_Time.y, 7200) * _Drift), 0);
                half heat = saturate(SAMPLE_TEXTURE2D_LOD(_HeatMap, sampler_HeatMap, above, 5).r * 1.25 + 0.05);
                half3 light = SAMPLE_TEXTURE2D_LOD(_Palette, sampler_Palette, float2(heat * 0.996 + 0.002, 0.5), 0).rgb * glass.r;
                #else
                half3 light = glass.rgb * glass.a * GlassFlow(q, _Speed, _Depth);
                #endif
                half grey = dot(light, half3(0.2126, 0.7152, 0.0722));
                light = max(0, lerp(grey.xxx, light, _Pure));
                // Dust shows the way of the light, so its streaks belong to places in the window and hardly change on the way.
                float time = fmod(_Time.y, 7200);
                half dust = GlassNoise(from * float2(1.9, 0.30) + float2(time * 0.05, time * 0.06)).x * 0.6
                          + GlassNoise(from * float2(4.7, 0.55) + float2(-time * 0.04, way * 0.15 + time * 0.1) + 19).y * 0.4;
                light *= lerp(1.0h, 0.3h + 1.4h * dust, _Dust);
                return half4(light * _Colour.rgb * (_Intensity * _Rise * p.share * exp(-way * _Fall)), 0);
            }
            ENDHLSL
        }
    }
}
