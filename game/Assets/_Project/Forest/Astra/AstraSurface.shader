Shader "AIGC/Astra Surface"
{
    Properties
    {
        _BaseMap ("Paint", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Relief", Float) = 0.35
        _Tiling ("Tiles per metre", Float) = 1
        _Smoothness ("Smoothness", Range(0,1)) = 0.12
        _Metallic ("Metal", Range(0,1)) = 0
        _Paint ("Paint contribution", Range(0,1)) = 0.3
        [Toggle(_BARK)] _Bark ("World projection", Float) = 0
        [Toggle(_ACTOR)] _Actor ("Costume", Float) = 0
        [Toggle(_CUTOUT)] _Cutout ("Foliage", Float) = 0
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
            float4 _BaseColor;
            float _Tiling, _BumpScale, _Smoothness, _Metallic, _Paint;
            float4 _Foot0, _Foot1, _Foot2;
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
            float3 local : TEXCOORD3;
            half fog : TEXCOORD4;
        };

        Pixel Vert(Vertex v)
        {
            Pixel o;
            o.world = TransformObjectToWorld(v.pos);
            o.normal = TransformObjectToWorldNormal(v.n);
            o.clipPos = TransformWorldToHClip(o.world);
            o.uv = v.uv;
            o.tint = v.tint;
            o.local = v.pos;
            o.fog = ComputeFogFactor(o.clipPos.z);
            return o;
        }

        half4 Depth(Pixel p) : SV_Target
        {
            #if defined(_CUTOUT)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv).a - 0.42);
            #endif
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
            #pragma shader_feature_local_fragment _ _BARK _ACTOR _CUTOUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half Contact(float3 world, float4 foot)
            {
                float2 delta = (world.xz-foot.xy)*float2(1.94,1.3);
                return foot.z * exp2(-3.0*dot(delta,delta));
            }

            half4 Shade(Pixel p) : SV_Target
            {
                float3 n = normalize(p.normal);
                half3 paint;
                half3 view = GetWorldSpaceNormalizeViewDir(p.world);
                #if defined(_BARK) || defined(_ACTOR)
                    // Keep paint anchored to the articulated part as it rotates.
                    #if defined(_ACTOR)
                        float3 pos = p.local * _Tiling;
                        float3 w = abs(TransformWorldToObjectNormal(n));
                    #else
                        float3 pos = p.world * _Tiling;
                        float3 w = abs(n);
                    #endif
                    w = w*w; w = w*w;
                    w /= max(dot(w,float3(1,1,1)), 0.0001);
                    paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, pos.zy).rgb * w.x
                          + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, pos.xz).rgb * w.y
                          + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, pos.xy).rgb * w.z;
                    #if defined(_ACTOR)
                        paint = clamp(1 + (paint.g - 0.22) * 3.3, 0.64, 1.48);
                    #else
                        // Project only the slope onto the tangent plane. A flat map leaves n unchanged.
                        half2 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,pos.zy),_BumpScale).xy;
                        half2 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,pos.xz),_BumpScale).xy;
                        half2 c = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,pos.xy),_BumpScale).xy;
                        float3 s = float3(0,a.yx)*w.x + float3(b.x,0,b.y)*w.y + float3(c,0)*w.z;
                        n = normalize(n + s - dot(s,n)*n);
                        paint *= p.tint.rgb;
                    #endif
                #else
                    half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.uv);
                    #if defined(_CUTOUT)
                        clip(texel.a - 0.42);
                    #endif
                    paint = texel.rgb * p.tint.rgb;
                #endif
                paint *= _BaseColor.rgb;
                InputData d = (InputData)0;
                d.positionWS = p.world;
                d.normalWS = n;
                d.viewDirectionWS = view;
                d.shadowCoord = TransformWorldToShadowCoord(p.world);
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(p.clipPos);
                d.shadowMask = 1;
                SurfaceData srf = (SurfaceData)0;
                srf.albedo = paint;
                srf.metallic = _Metallic;
                srf.smoothness = _Smoothness;
                srf.normalTS = half3(0,0,1);
                srf.occlusion = 1;
                srf.alpha = 1;
                half3 lit = UniversalFragmentPBR(d,srf).rgb;
                #if defined(_ACTOR)
                    half key = dot(n, GetMainLight().direction);
                    half band = smoothstep(0.03,0.22,key);
                    half edge = pow(1-saturate(dot(n,view)),3) * saturate(n.y+0.5);
                    half3 fill = lerp(half3(.26,.33,.43),half3(1.26,1.18,1.10),band);
                    lit = lerp(lit, paint * fill, _Paint) + edge * half3(.085,.15,.20);
                #else
                    // Preserve the brushwork under the cool directional lights.
                    lit = lerp(lit, paint * half3(.78,.89,1), _Paint);
                    #if !defined(_CUTOUT)
                        half shade = max(Contact(p.world,_Foot0), max(Contact(p.world,_Foot1),Contact(p.world,_Foot2)));
                        lit *= 1 - .79 * shade;
                    #endif
                #endif
                return half4(MixFog(lit, p.fog),1);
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
            #pragma shader_feature_local_fragment _CUTOUT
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
            #pragma shader_feature_local_fragment _CUTOUT
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Depth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma shader_feature_local_fragment _CUTOUT
            float3 _LightDirection, _LightPosition;
            Pixel ShadowVert(Vertex v)
            {
                Pixel p = Vert(v);
                float3 l = _LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    l = normalize(_LightPosition - p.world);
                #endif
                p.clipPos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p.world,p.normal,l)));
                return p;
            }
            ENDHLSL
        }
    }
}
