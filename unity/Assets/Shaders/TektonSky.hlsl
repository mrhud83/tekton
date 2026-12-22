// Shared by the surface shader and the mist pass: the sky as a colour by direction (docs/LIGHTING.md) and the
// cloud-gap map (tools/lookdev/mist.py sun_through), which shades the ground and lights the mist alike.
#ifndef TEKTON_SKY_INCLUDED
#define TEKTON_SKY_INCLUDED
float3 _TekSkyHor, _TekSkyZen, _TekSkyGround, _TekAmbTint;
float4 _TekGapShift;   // xy shift in metres, z tile size, w cloud height
float _TekGapOn;
TEXTURE2D(_TekGaps); SAMPLER(sampler_TekGaps);

float3 TekSky(float3 d)
{
    float3 up = _TekSkyHor + (_TekSkyZen - _TekSkyHor) * pow(saturate(d.y), 1.2);
    return lerp(up, _TekSkyGround, saturate(-d.y / 0.1219));   // the ground colour is reached 7 degrees below
}

// Sun reaching a world point through the cloud (1 where there is no cloud map).
float TekSun(float3 p, float3 toSun)
{
    if (_TekGapOn < 0.5) return 1.0;
    float t = (_TekGapShift.w - p.y) / max(toSun.y, 0.02);
    float2 uv = (p.xz + toSun.xz * t - _TekGapShift.xy) / _TekGapShift.z;
    return SAMPLE_TEXTURE2D_LOD(_TekGaps, sampler_TekGaps, uv, 0).r;
}
#endif
