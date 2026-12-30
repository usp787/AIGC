Shader "AIGC/Castle Floor"
{
    // Level paving that mirrors the room. The room consists of upright pictures at known depths, so a mirrored ray meets
    // them at a known point, and the finished picture of that point is already on screen. Characters stand at the depth of
    // the lane, or where AstraGrounding says they walk. The floor is drawn after everything solid, because it reads it.
    // It takes sun, lamps and shadows. AstraGrounding sets _Foot0 to _Foot2.
    Properties
    {
        _BaseMap ("Painting", 2D) = "white" {}
        _ReliefMap ("Slope right and away, polish or height in blue", 2D) = "grey" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Relief ("Strength of the relief", Range(0, 2)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Contact ("Darkness under the feet", Range(0, 1)) = 0.7
        [Header(Mirror)]
        _Mirror ("Strength", Range(0, 1)) = 0.4
        _MirrorTint ("Tint", Color) = (1, 1, 1, 1)
        _MirrorRest ("Where nothing is known", Color) = (0, 0, 0, 1)
        _Planes ("Depth of the thing in front of the wall, and of the wall", Vector) = (2, 5, 0, 0)
        _Blur ("Blur per metre of the way, share of the screen", Float) = 0.004
        _Fade ("Height where the picture is gone (m)", Float) = 8
        [Toggle(_PUDDLES)] _Puddles ("Only wet patches mirror", Float) = 0
        _Wet ("Size of a patch (m), how much is wet", Vector) = (3.5, 0.5, 0, 0)
    }

    SubShader
    {
        // The first queue after the copy of the solid picture.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-490" "RenderType"="Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Shade
            #pragma shader_feature_local_fragment _PUDDLES
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ReliefMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Foot0, _Foot1, _Foot2;
                float4 _Planes;
                float4 _Wet;
                half4 _BaseColor;
                half4 _MirrorTint;
                half4 _MirrorRest;
                float _Blur;
                float _Fade;
                half _Relief;
                half _Smoothness;
                half _Contact;
                half _Mirror;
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
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 tint : COLOR;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.tint = v.tint;
                return o;
            }

            half Contact(float3 world, float4 foot)
            {
                float2 delta = (world.xz - foot.xy) * float2(1.94, 1.3) / max(foot.w, 0.01);
                return foot.z * exp2(-3.0 * dot(delta, delta));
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

            static const int Taps = 7;

            // What the mirrored ray meets at a depth. Alpha is how much of it belongs to that depth: things nearer than
            // before or further than behind are something else that covers it, or the gap beside it.
            half4 Mirrored(float3 from, float3 ray, float depth, float before, float behind, float2 noise)
            {
                float way = (depth - from.z) / ray.z;
                if (way <= 0.001)
                    return 0;
                float3 at = from + ray * way;
                float4 clipPos = TransformWorldToHClip(at);
                float2 uv = clipPos.xy / clipPos.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                float blur = _Blur * (0.35 + way * 0.35);
                half4 sum = 0;
                for (int i = 0; i < Taps; i++)
                {
                    // Polished stone stretches what it mirrors toward the viewer, so mostly up and down.
                    float t = (i + noise.x) / Taps * 2 - 1;
                    float2 tap = uv + float2(frac(i * 0.618 + noise.y) * 2 - 1, t * 2.6) * blur * float2(_ScreenParams.y / _ScreenParams.x, 1);
                    float scene = LinearEyeDepth(SampleSceneDepth(tap), _ZBufferParams);
                    half fits = step(clipPos.w - before, scene) * step(scene, clipPos.w + behind);
                    sum += half4(min(SampleSceneColor(tap), 4), 1) * fits;
                }
                sum /= Taps;
                return sum * (1 - smoothstep(_Fade * 0.35, _Fade, at.y));
            }

            half3 Mirror(Pixel p, half2 slope)
            {
                float3 ray = p.world - _WorldSpaceCameraPos;
                ray = float3(ray.x + slope.x * ray.z * 0.1, -ray.y, ray.z);
                float2 noise = InterleavedGradientNoise(p.clipPos.xy, 0) * float2(1, 7.13);
                half4 wall = Mirrored(p.world, ray, _Planes.y, 0.6, 400, noise);
                half3 colour = wall.rgb + _MirrorRest.rgb * (1 - wall.a);
                half4 thing = Mirrored(p.world, ray, _Planes.x, 0.45, 0.45, noise);
                colour = colour * (1 - thing.a) + thing.rgb;
                // Characters, at the depth where the first of them walks.
                half4 body = Mirrored(p.world, ray, _Foot0.y, 0.8, 0.8, noise);
                return (colour * (1 - body.a) + body.rgb) * _MirrorTint.rgb;
            }

            half4 Shade(Pixel p) : SV_Target
            {
                half3 relief = SAMPLE_TEXTURE2D(_ReliefMap, sampler_BaseMap, p.uv).rgb;
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).rgb;
                half polish = relief.z;
                #if defined(_PUDDLES)
                // Water stands in the joints and in hollows over several stones.
                float2 q = p.world.xz / _Wet.x * float2(1, 1.6);
                half hollow = Noise(q) * 0.65 + Noise(q * 2.7 + 5.3) * 0.35;
                polish = smoothstep(0.02, 0.2, hollow - (1 - _Wet.y) - (relief.z - 0.6) * 0.22);
                paint *= 1 - 0.45 * polish;
                relief.xy = lerp(relief.xy, 0.5, polish * 0.85);
                #endif
                half2 slope = (relief.xy * 2 - 1) * _Relief;

                InputData d = (InputData)0;
                d.positionWS = p.world;
                d.normalWS = normalize(half3(slope.x, 1, slope.y));
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p.world);
                d.shadowCoord = TransformWorldToShadowCoord(p.world);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                d.shadowMask = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = paint * p.tint.rgb * _BaseColor.rgb;
                surface.smoothness = _Smoothness * lerp(0.4, 1, polish);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 lit = UniversalFragmentPBR(d, surface).rgb;

                half feet = max(Contact(p.world, _Foot0), max(Contact(p.world, _Foot1), Contact(p.world, _Foot2)));
                lit *= 1 - _Contact * feet;
                // Stone mirrors more at a low angle.
                half low = 1 - saturate(d.viewDirectionWS.y);
                half strength = _Mirror * polish * lerp(0.35, 1, low * low * low) * p.tint.a;
                if (strength > 0.004)
                    lit = lit * (1 - strength * 0.5) + Mirror(p, slope) * strength;
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
}
