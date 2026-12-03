// Shared by the planet, colony light and protoplanet shaders:
// the slow in-place spin and the radial defocus. Include after UnityCG.cginc.
#ifndef UNICOM_PLANET_SURFACE_INCLUDED
#define UNICOM_PLANET_SURFACE_INCLUDED

// Radians per second: about one revolution every four minutes.
#define PLANET_SPIN_SPEED .026
// Distance from the sprite center to the edge of the painted globe.
#define PLANET_LIMB .477
#define PLANET_TAPS 48
// Defocus, tuned by the owner in play (#12).
// Blur radius at the limb, as a fraction of the sprite width.
#define PLANET_LIMB_BLUR .01
// Blur at the visible pole, as a fraction of the limb blur.
#define PLANET_CENTER_SHARE .20
// 1 grows evenly from pole to limb; higher keeps the middle clear for longer.
#define PLANET_BLUR_FALLOFF 2.0

float2 PlanetRotate(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(c*p.x-s*p.y, s*p.x+c*p.y);
}

float2 PlanetSpinUV(float2 uv)
{
    return PlanetRotate(uv-.5, -_Time.y*PLANET_SPIN_SPEED)+.5;
}

// r is the distance from the globe center; rotation does not change it.
float PlanetBlurRadius(float r, float limb, float strength)
{
    float t = clamp(r/limb, .0001, 1);
    return strength*PLANET_LIMB_BLUR*
        lerp(PLANET_CENTER_SHARE, 1, pow(t, PLANET_BLUR_FALLOFF));
}

// Evenly spread points on a disc of radius 1.
float2 PlanetTapOffset(int tap)
{
    float s, c;
    sincos(tap*2.39996, s, c);
    return float2(c, s)*sqrt((tap+.5)/PLANET_TAPS);
}

// Nearer points count for more, which gives a smooth, lens-like softness.
float PlanetTapWeight(int tap)
{
    return exp(-2.0*(tap+.5)/PLANET_TAPS);
}

float PlanetInside(float2 uv)
{
    float2 inside = step(0, uv)*step(uv, 1);
    return inside.x*inside.y;
}

// The planet textures have no mipmaps, so level 0 is the only level.
float4 PlanetSample(sampler2D tex, float2 uv)
{
    return tex2Dlod(tex, float4(uv, 0, 0));
}

// Colour is weighted by alpha so transparent pixels do not darken the edges.
float4 PlanetBlur(sampler2D tex, float2 uv, float radius)
{
    float4 sum = 0;
    float total = 0;
    [loop]
    for (int tap = 0; tap < PLANET_TAPS; tap++)
    {
        float2 at = uv+PlanetTapOffset(tap)*radius;
        float4 c = PlanetSample(tex, at);
        c.a *= PlanetInside(at);
        float weight = PlanetTapWeight(tap);
        sum += float4(c.rgb*c.a, c.a)*weight;
        total += weight;
    }
    return float4(sum.rgb/max(sum.a, .0001), sum.a/total);
}
#endif
