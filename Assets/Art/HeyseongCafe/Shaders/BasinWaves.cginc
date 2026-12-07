#ifndef HEYSEONG_BASIN_WAVES
#define HEYSEONG_BASIN_WAVES
sampler2D _SurfaceWaves;
float _WaveClock;
float3 waveLayer(float2 within, float layer)
{
    layer = fmod(layer + 240., 240.);
    float2 cell = float2(fmod(layer, 16.), floor(layer / 16.));
    float2 uv = (130. * cell + within * 128. + 1.5) / float2(2080., 1950.);

    return tex2Dlod(_SurfaceWaves, float4(uv.x, 1. - uv.y, 0, 0)).rgb;
}
float3 basinWave(float2 q, float frame)
{
    float2 within = frac(q * (.87 / 3.32));
    float i = floor(frame), f = frac(frame);
    float3 a = waveLayer(within, i - 1.), b = waveLayer(within, i), c = waveLayer(within, i + 1.),
           d = waveLayer(within, i + 2.);
    float3 v = b + .5 * f * (c - a + f * (2. * a - 5. * b + 4. * c - d + f * (3. * (b - c) + d - a)));

    return (v * 255. - 128.) / 127. * float3(.12, .8265, .8265);
}
#endif
