#include "CremaCommon.cginc"

float3 _CremaHead;

half LightTransmission(float2 surface, float3 sun)
{
    float2 p = surface / _CremaPool.z;
    float3 ray = float3(p.x, 0, p.y);
    float3 head = _CremaHead - ray;
    float3 cup = float3(_CremaCup.x, 0.08, -_CremaCup.y) - ray;
    head -= sun * max(0, dot(sun, head));
    cup -= sun * max(0, dot(sun, cup));
    half actor = smoothstep(0.102, 0.182, dot(head, head));
    half saucer = smoothstep(0.008, 0.019, dot(cup, cup));
    half edge = smoothstep(-0.025, 0.03, CREMA_HALF - max(abs(p.x), abs(p.y)));

    return lerp(1.0, actor * saucer * edge, _CremaClock.y);
}

half Glimmer(float2 p, float t)
{
    float2 cell = floor(p);
    float2 id = frac(cell * float2(0.3721, 0.7561) + dot(cell, float2(0.3063, -0.6341)));
    half flash = pow(saturate(sin(15.1 * id.x + 3.38 * t)), 16.0) * smoothstep(0.13, 0.66, id.y);
    float2 f = abs(frac(p) - 0.5 + (id - 0.5) * 0.58);
    half core = exp2(-256.0 * dot(f, f));
    half rays = Falloff(f.x * 28.0) * Falloff(f.y * 4.9) + Falloff(f.y * 29.0) * Falloff(f.x * 5.6);

    return flash * (core + 0.44 * rays);
}

half4 Skim(float2 p, half2 tilt)
{
    const float skimTime = 0.293;
    half4 foam = 0;

    for (int i = 0; i < CREMA_COUNT; i++)
    {
        float4 timing = _CremaTimes[i];

        if (_CremaClock.x - timing.y > skimTime) break;

        float4 run = _CremaRuns[i];
        float span = max(0.001, timing.z);
        float2 axis = (run.zw - run.xy) / span;
        float s = dot(p - run.xy, axis);
        float age = _CremaClock.x - lerp(timing.x, timing.y, saturate(s / span));

        if (age < -0.03 || age > skimTime || s < -0.16 || s > span + 0.12) continue;

        float x = dot(p - run.xy, Perpendicular(axis));
        float life = saturate(age / skimTime);
        half fade = smoothstep(-0.022, 0.016, age) * (1.0 - smoothstep(0.143, 1.0, life));
        fade *= smoothstep(-0.064, 0.172, s) * (1.0 - smoothstep(span - 0.026, span + 0.12, s));
        half endFade = smoothstep(0.01, 0.124, _CremaClock.x - timing.y);
        fade *= lerp(1.0, smoothstep(0.047, 0.437, span - s), endFade);
        float flick = 0.5 + 0.5 * cos(12.1 * s + 3.74 * life + 0.755 * tilt.y);
        float drift = life * life * 0.052 * sin(6.8 * s + 1.34 * life + 1.6 * tilt.y);
        float water = x + 0.018 * tilt.x + drift;
        float width = 0.153 + 0.129 * sqrt(life) + 0.043 * life + 0.035 * life * flick;
        float remaining = i == 0 && _CremaCup.z > 0.0 ? span : span - s;
        float edge = abs(water) - width * (0.575 + 0.425 * smoothstep(0.0, 0.348, min(s, remaining)));
        half stroke = Falloff(edge / (0.019 + 0.013 * flick + 0.014 * life));
        half fine = Falloff((edge - 0.047 - 0.015 * flick) * 76.0);
        half side = smoothstep(-0.022, 0.022, water);
        half2 stream = half2(side, 1.0 - side) * (stroke + 0.33 * fine);
        foam = max(foam, half4(stream, Falloff((edge + 0.049) * 15.0), Falloff(x * 5.68)) * fade);
    }

    return foam;
}

float3 CremaSurface(float3 base, float2 p, float2 g, float3 reflected, half2 swell)
{
    float t = CREMA_TIME;
    float2 q = p * float2(1, -1) / _CremaPool.z;
    g.y = -g.y;
    reflected.z = -reflected.z;
    half3 sparkle = tex2D(_CremaGrain, q * 1.12 + g * 0.22 + float2(t * 0.073, 0.015)).rgb;
    half2 tilt = sparkle.gr - 0.5 + g * 0.93;
    float2 pos = q + 0.029 * tilt;
    float shelf = max(0.0, CREMA_HALF - max(abs(q.x), abs(q.y)));
    half sun = SunWindow(q + 0.17 * reflected.xz + 0.054 * tilt, t);
    half3 tile = LightTile(pos, 0.013 * tilt);
    half glint = smoothstep(0.052, 0.16, dot(g, float2(-0.85, 0.62)) + 0.04 * sparkle.b);
    float2 uv = (q / (2.0 * CREMA_HALF) + g * 0.031) * float2(1, -1) + 0.5;
    half focus = smoothstep(0.7, 3.5, tex2Dbias(_CremaLight, float4(uv, 0, 1.1)).r);
    half energy = min(1.3, 0.39 * tile.x + 0.4 * tile.y + 0.24 * focus + 0.327 * glint);
    half f = 0.5 + 0.5 * sin(3.58 * pos.x + 2.34 * pos.y + g.y * 3.42 + 1.12 * t);
    half body = 0.16 + 0.42 * tile.z + 0.39 * glint + 0.27 * f;
    half3 tint = lerp(SKY, HONEY, Temperature(pos + 0.079 * tilt, t));
    half3 eddy = RippleFan(pos, t, tilt);
    half channel = Falloff((shelf - 0.146 - 0.081 * f - 0.031 * tilt.x) * 6.0);
    half syrup = smoothstep(0.21, 0.92, body + 0.087 * tilt.x);
    float3 pool = base * half3(0.826, 0.818, 0.826) * (1.0 - 0.267 * eddy.x);
    pool += tint * (0.482 * eddy.x + 0.113 * eddy.z) * (0.808 + 0.638 * energy);
    pool += lerp(CREAM, tint, 0.53) * eddy.y * (0.154 + 0.421 * tile.x);
    pool += tint * (channel * (0.091 + 0.233 * syrup) + 0.191 * exp(-shelf * 4.83) * body);
    pool += half3(0.188, 1.018, 0.797) * 0.124 * tile.x + CREAM * 0.038 * sun;
    half4 run = Skim(pos, tilt);
    pool = lerp(pool, half3(0.657, 0.221, 0.037), min(0.43, 0.286 * run.x + 0.132 * run.z));
    half3 foam = HONEY * (0.609 * run.x + 0.172 * run.w) + SKY * (0.614 * run.y + 0.069 * run.z);
    half surge = saturate(max(0.0, swell.x - 0.06) * 0.69 + 0.21 * swell.y);
    foam += tint * 0.12 * surge + CREAM * Glimmer(pos * 3.94 + 0.052 * reflected.xz, t) * 0.672;

    if (CREMA_COUNT > 0)
    {
        float age = _CremaClock.x - _CremaTimes[0].x;
        float r = length(pos - _CremaRuns[0].xy);
        half curl = Falloff((r - 0.164 - 1.846 * age) * 34.0) * (1.0 - smoothstep(0.043, 0.426, age));
        foam += tint * (0.45 * curl + 0.1 * Impact(r, age));
    }

    float dist = length(pos - _CremaCup.xy);
    half allow = smoothstep(0.165, 0.229, dist + 1.0 - _CremaCup.z);
    half foot = Falloff((dist - 0.186) * 65.0) * _CremaCup.z;
    half crest = smoothstep(0.411, 0.636, swell.x + dot(sparkle.gb - 0.5, half2(0.78, 0.49)));
    half gleam = pow(saturate(dot(reflected, normalize(float3(0.17, 0.93, -0.31)))), 375.0);
    pool += lerp(CREAM, tint, 0.57) * (0.238 + 0.442 * body) * Arrival(pos);
    pool += CREAM * (0.038 * crest * smoothstep(0.036, 0.32, swell.x) + 0.111 * foot + 0.092 * gleam);
    pool *= 1.0 - 0.245 * _CremaCup.z * Falloff((dist - 0.196) * 23.0);

    return lerp(base, pool + foam * allow, _CremaClock.y);
}
