Shader "AIGC/Stained Glass"
{
    // A round window of coloured glass with fire behind it. The glass shines by itself, and the light behind it moves. The
    // lead between the panes stays dark. WindowGlow sets _Rise.
    Properties
    {
        _BaseMap ("Painting", 2D) = "white" {}
        _Tint ("Tint of the light", Color) = (1, 1, 1, 1)
        _Light ("Brightness of the glass", Float) = 1.5
        _Hot ("Extra light of the yellow panes", Float) = 0.8
        _Gold ("Largest share of green in yellow. More looks like lemon", Range(0.3, 1)) = 0.58
        _Most ("Brightest light of a pane", Float) = 1.35
        _Pure ("Purity of the colours", Range(0.5, 2)) = 1.2
        _Lead ("Brightness where the lead ends and the glass begins", Vector) = (0.02, 0.09, 0, 0)
        _LeadLight ("Light on the lead", Color) = (0.6, 0.5, 0.6, 1)
        _Speed ("Speed of the light behind it", Float) = 0.12
        _Depth ("How much it changes", Range(0, 1)) = 0.6
        _Rise ("Strength of the light", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }

        Pass
        {
            Name "Glass"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GlassFlow.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Lead;
                half4 _LeadLight;
                half4 _Tint;
                float _Speed;
                half _Light, _Hot, _Gold, _Most, _Pure, _Depth, _Rise;
            CBUFFER_END

            struct Vertex
            {
                float3 pos : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Pixel
            {
                float4 clipPos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.clipPos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Pixel p) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv);
                clip(paint.a - 0.01h);
                half most = max(paint.r, max(paint.g, paint.b));
                half glass = smoothstep(_Lead.x, _Lead.y, most);
                half grey = dot(paint.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 pure = max(0, lerp(grey.xxx, paint.rgb, _Pure)) * _Tint.rgb;
                half flow = GlassFlow(p.uv * 2 - 1, _Speed, _Depth) * _Rise;
                half hot = smoothstep(0.35, 0.95, min(pure.r, pure.g * 1.4)) * _Hot;
                half3 light = pure * (_Light + hot) * flow;
                light.g = min(light.g, max(light.r * _Gold, light.b));
                // Panes that are brighter than the screen keep their colour and their brushwork.
                half top = max(light.r, max(light.g, light.b)), over = max(0, top - 0.8h), room = _Most - 0.8h;
                light *= (min(top, 0.8h) + room * over / (over + room)) / max(top, 0.001h);
                return half4(lerp(paint.rgb * _LeadLight.rgb, light, glass), paint.a);
            }
            ENDHLSL
        }
    }
}
