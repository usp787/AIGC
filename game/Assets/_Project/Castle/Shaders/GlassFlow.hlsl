#ifndef AIGC_GLASS_FLOW
#define AIGC_GLASS_FLOW

float2 GlassHash(float2 p)
{
    float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

// Two smooth random values from 0 to 1.
float2 GlassNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(GlassHash(i), GlassHash(i + float2(1, 0)), f.x), lerp(GlassHash(i + float2(0, 1)), GlassHash(i + 1), f.x), f.y);
}

float2 GlassTurn(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

// How bright the fire behind a round window is, around 1. It turns slowly like a whirlpool, winds up toward the middle and
// wells up from there. p goes from -1 to 1 across the window. The window and the light that falls through it share this,
// so the colours on the floor move with the glass.
half GlassFlow(float2 p, float speed, half depth)
{
    // Wrapped, so the noise stays smooth in a long session.
    float time = fmod(_Time.y, 7200) * speed, r = length(p);
    float2 q = GlassTurn(p, -time - r * 2.2);
    half slow = GlassNoise(q * 2.3 + float2(0, time * 0.4) + 11).x;
    half fast = GlassNoise(GlassTurn(p, time * 0.6 - r * 3.1) * 5.1 - float2(time * 0.7, 0) + 47).y;
    half wave = sin(r * 7.5 - time * 5.0);
    return 1 + depth * ((slow - 0.5) * 1.7 + (fast - 0.5) * 0.8 + wave * 0.16);
}

#endif
