#ifndef SUDAL_CREMA_COMMON
#define SUDAL_CREMA_COMMON

sampler2D _CremaGrain;
sampler2D _CremaLight;
sampler2D _CremaField;
float4 _CremaPool;
float4 _CremaClock;
float4 _CremaCup;
float2 _CremaDrop;
float4 _CremaRuns[4];
float4 _CremaTimes[4];

#if defined(SUDAL_CUP_WAKE)
#define CREMA_TIME (_CremaClock.x + 3.0)
#else
#define CREMA_TIME (_CremaClock.x + 2.01)
#endif
#define CREMA_COUNT ((int)_CremaClock.z)
#define CREMA_HALF _CremaPool.w

static const half3 HONEY = half3(1.406, 0.461, 0.063);
static const half3 CREAM = half3(1.298, 1.052, 0.644);
static const half3 SKY = half3(0.123, 0.863, 1.186);

half Falloff(float x)
{
    return exp2(-x * x);
}

float2 Perpendicular(float2 v)
{
    return float2(-v.y, v.x);
}

float2 BankNormal(float2 p)
{
    return abs(p.x) > abs(p.y) ? float2(-sign(p.x), 0) : float2(0, -sign(p.y));
}

half Temperature(float2 p, float t)
{
    float shift = 0.27 * sin(1.79 * p.y + 0.91 * t) + 0.116 * cos(3.82 * p.y - t);

    return smoothstep(-0.62, 0.62, -p.x + 0.38 * p.y + shift);
}

half3 LightTile(float2 p, half2 tilt)
{
    float2 uv = p / (2.0 * CREMA_HALF) + 0.5 + tilt;
    uv = 1.0 - abs(frac(uv * 0.5) * 2.0 - 1.0);
    uv.y = 1.0 - uv.y;
    half c = tex2Dbias(_CremaLight, float4(uv, 0, 1.15)).r;
    half broad = tex2Dbias(_CremaLight, float4(uv, 0, 2.81)).r;

    return half3(smoothstep(0.94, 3.68, c), smoothstep(1.52, 5.86, c), smoothstep(0.41, 2.22, broad));
}

half SunWindow(float2 p, float time)
{
    float u = dot(p, float2(0.574, 0.819)) + 0.062 * sin(0.67 * time);
    half beam = Falloff((u + 0.41) * 0.796) + 0.71 * Falloff((u - 2.36) * 1.52);
    float seam = abs(frac((u + 0.18) / 0.876) - 0.5) * 0.876;
    half wood = smoothstep(0.013, 0.092, seam) * smoothstep(0.02, 0.14, abs(dot(p, float2(0.819, -0.574)) - 0.73));

    return beam * (0.26 + 0.74 * wood);
}

half Arrival(float2 p)
{
    float age = CREMA_TIME - 1.975;

    if (age >= 0.72) return 0;

    return Falloff((length(p - _CremaDrop) - 0.15 - 6.24 * age) * 3.69) * (1.0 - smoothstep(0.37, 0.72, age));
}

half Impact(float radius, float age)
{
    if (age >= 0.478) return 0;

    half beat = 1.0 - smoothstep(0.09, 0.478, age);

    return beat * (0.58 * Falloff(2.52 * radius) + Falloff((radius - 0.139 - 2.78 * age) * 7.37));
}

half3 RippleFan(float2 p, float time, half2 tilt)
{
    float2 d = p + tilt * 0.054;
    float2 v = d * rsqrt(max(dot(d, d), 0.00001));
    float2 square = d * d;
    float bank = CREMA_HALF - sqrt(sqrt(dot(square, square)));
    float bend = 3.1 * v.x * v.y + 0.62 * sin(5.0 * d.x - 2.2 * d.y + 1.84 * time);
    float phase = time * 2.79 + 2.94 * bank + 0.475 * bend;
    float2 axis = float2(v.x * v.x - v.y * v.y, 2.0 * v.x * v.y);
    float arc = dot(axis, float2(cos(phase), sin(phase)));
    float reach = bank - 0.103 + 0.099 * arc + 0.031 * bend + 0.064 * tilt.x;
    half satin = Falloff(reach * (8.4 - 2.7 * arc)) * (0.54 - 0.425 * arc);
    half curl = Falloff((reach - 0.034 + 0.025 * tilt.y) * 45.0) + 0.43 * Falloff((reach + 0.056) * 56.0);
    half nearBank = 1.0 - smoothstep(0.095, 0.436, abs(bank));

    return half3(satin, curl * (0.32 + 0.45 * satin), (0.5 + 0.5 * arc) * nearBank);
}

#endif
