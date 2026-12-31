#ifndef AIGC_HEROINE_ILLUSTRATED_INCLUDED
#define AIGC_HEROINE_ILLUSTRATED_INCLUDED

// Shared by AIGC/Heroine Illustrated and AIGC/Heroine Ink, so the body and its outline always move together.
// The illustrated goblins use both shaders too. What is said here about her also holds for them.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

struct Vertex
{
    float3 pos : POSITION;
    float3 normal : NORMAL;
    float4 tangent : TANGENT;
    float2 uv : TEXCOORD0;
    #if defined(_FACE_CARD)
    // Where the point lies on the card of a drawn face, from tools/blender/face_heroine.py.
    float2 card : TEXCOORD1;
    #endif
    // Normal of a smoothed copy of the sculpt in this vertex's tangent space, written by SkinnedLookImport.
    // Zero on meshes without it, such as the saber.
    float3 smoothNormal : TEXCOORD3;
    // Object-space direction in which the ink shell of a hard-edged weapon grows, the same for every vertex at a corner,
    // so the shell has no gaps. Written by GoblinIllustrated. Zero on other meshes.
    float3 hullNormal : TEXCOORD4;
};

// The game mirrors her model when she faces left. The sign follows the mirroring, so light that belongs to her can too.
float Facing()
{
    return GetOddNegativeScale();
}

float3 SmoothNormalWS(Vertex v)
{
    float3 n = TransformObjectToWorldNormal(v.normal);
    float3 t = TransformObjectToWorldDir(v.tangent.xyz);
    t = normalize(t - n * dot(n, t));
    float3 b = cross(n, t) * (v.tangent.w * GetOddNegativeScale());
    float3 s = t * v.smoothNormal.x + b * v.smoothNormal.y + n * v.smoothNormal.z;
    return dot(v.smoothNormal, v.smoothNormal) > 0.25 ? normalize(s) : n;
}

// Her materials default to _BaseColor = 0.96. CombatFeedback sets white for the hit flash and other colours for the
// dodge and defeat through a property block.
half IsFlash(half3 tint)
{
    return step(0.995h, min(tint.r, min(tint.g, tint.b)));
}

half3 FeedbackTint(half3 tint)
{
    return lerp(tint / 0.96h, half3(1, 1, 1), IsFlash(tint));
}

#endif
