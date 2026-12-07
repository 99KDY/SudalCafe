#ifndef HEYSEONG_BASIN_SURFACE
#define HEYSEONG_BASIN_SURFACE

#include "BasinWaves.cginc"
sampler2D _TileRelief, _PhotonField, _RoomLight;
float _LivePhotons;
UNITY_DECLARE_TEX2DARRAY(_LightCycle);
static const float HalfBasin = 1.475, BasinDepth = .823;
static const float3 DarkWash = float3(.064803, .144128, .130136);
static const float3 MidWash = float3(.171441, .318547, .254152);
static const float3 LitWash = float3(.412543, .496933, .313989);
static const float3 Crest = float3(.775822, .617207, .341914);
static const float3 WindowTint = float3(1., .737910, .496933);
static const float3 Sun = float3(-.526847, .615821, -.585830);
static const float3 WindowCenter = float3(3.02, 1.345, 0.);
float2 lightField(float2 q, float frame)
{
    float2 uv = saturate(q / 2.95 + .5);
    float i = floor(frame), f = frac(frame);
    float2 a = UNITY_SAMPLE_TEX2DARRAY(_LightCycle, float3(uv, i)).rg;
    float2 b = UNITY_SAMPLE_TEX2DARRAY(_LightCycle, float3(uv, fmod(i + 1., 240.))).rg;

    return lerp(a, b, f) * 12.;
}
float clearance(float2 q)
{
    return HalfBasin - max(abs(q.x), abs(q.y));
}
float band(float x, float edge, float width)
{
    float w = max(fwidth(x) * .8, width);

    return smoothstep(edge - w, edge + w, x);
}
float aperture(float3 p, float3 ray, float blur, float bars)
{
    if (abs(ray.x) < .025)
        return 0.;
    float t = (WindowCenter.x - p.x) / ray.x;

    if (t <= 0.)
        return 0.;
    float3 rel = p + t * ray - WindowCenter;
    float cap = .93 - .26 * (1. - sqrt(saturate(1. - rel.z * rel.z / (1.625 * 1.625))));
    float edge = min(1.625 - abs(rel.z), min(rel.y + .93, cap - rel.y));
    float mullion = abs(frac((rel.z + 1.625) / .8125 + .5) - .5) * .8125;

    return smoothstep(-blur, blur, edge) * (1. - bars * (1. - smoothstep(.018, .018 + blur, mullion)));
}
float3 roomLight(float3 ray)
{
    float2 uv = float2(atan2(ray.z, ray.x) / 6.283185 + .5, 1. - acos(clamp(ray.y, -1., 1.)) / 3.141593);
    float3 encoded = tex2Dlod(_RoomLight, float4(uv, 0, 0)).rgb;

    return encoded * encoded * 4.;
}
float3 overheadBasin(float2 q, float3 incoming, float2 cupCenter, float enabled)
{
    float phase = _WaveClock * 30.;
    float3 wave = basinWave(q, phase);
    float2 delta = q - cupCenter;
    float r = length(delta);
    float2 radial = delta / max(.01, r);
    float cycle = (r - .18) * 65. - 6.283185 * _WaveClock;
    float envelope = exp(-9. * max(r - .18, 0.)) * smoothstep(.16, .20, r) * enabled;
    float2 slope = wave.yz + radial * .16 * envelope * cos(cycle);
    float3 n = normalize(float3(-slope.x, 1., -slope.y));
    float3 p = float3(q.x, wave.x, q.y);
    float3 ray = refract(incoming, n, 1. / 1.333);
    float dist = (-BasinDepth - p.y) / min(-.001, ray.y);
    float2 edgeDistance = (sign(ray.xz) * HalfBasin - p.xz) * sign(ray.xz) / max(abs(ray.xz), .000001);
    edgeDistance += step(abs(ray.xz), .000001) * 1e5;
    float sideDist = min(edgeDistance.x, edgeDistance.y);
    bool hitsFloor = dist <= sideDist;
    dist = min(dist, sideDist);
    float3 hit = p + dist * ray;
    float2 bed = hit.xz;
    float day = aperture(hit, normalize(WindowCenter - float3(.32, -.22, -.21)), .42, .16);
    float lod = clamp(log2(max(1., length(fwidth(bed)) * 384. / 2.95)) + .95, .95, 4.);
    float bottomLight;

    if (_LivePhotons > .5)
        bottomLight =
            12. * dot(tex2Dlod(_PhotonField, float4(saturate(bed / 2.95 + .5), 0, lod)).rgb, float3(.25, .55, .20));
    else
        bottomLight = lightField(bed, phase).x;
    float flux = bottomLight * lerp(.77, 1.09, day);
    float plane = dot(basinWave(bed, phase).yz, float2(-.80, .60));
    float broad = band(flux + .8 * plane, .78, .18), mark = band(flux, 1.08, .18);
    float3 color = lerp(lerp(DarkWash, MidWash, .27 + .70 * broad), LitWash, .81 * mark);
    color = lerp(color, DarkWash, .56 * mark * (1. - band(flux, 1.26, .18)));
    color = lerp(color, Crest, band(flux, 2., .26) * lerp(.58, .90, day));

    if (hitsFloor)
    {
        float cupShadow = length(bed + Sun.xz * BasinDepth * .68 - cupCenter);
        color *= lerp(1., lerp(.72, 1., smoothstep(.14, .22, cupShadow)), enabled);
        float3 under = lerp(DarkWash, MidWash, .62);
        float relief = clamp(tex2D(_TileRelief, saturate(bed / 2.95 + .5)).r * 1.5, .4, 1.24);
        color = lerp(color, under, .36) * lerp(1., relief, .72);
        float2 drain = bed - float2(.88, -.91);
        float rd = length(drain);
        float hole = (1. - smoothstep(.003, .006, length(frac((drain + .013) / .026) * .026 - .013))) *
                     (1. - smoothstep(.074, .079, rd));
        float3 bronze = lerp(lerp(float3(.29, .19, .105), float3(.49, .36, .20), smoothstep(.078, .084, rd)),
                             float3(.043, .041, .036), hole);
        color =
            lerp(color, lerp(under, bronze, .72) * (.65 + .34 * min(flux, 2.)), .75 * (1. - smoothstep(.095, .10, rd)));
        float3 beam = refract(-Sun, float3(0, 1, 0), 1. / 1.333);
        color *= lerp(.64, 1., smoothstep(-.06, .19, clearance(bed + beam.xz * BasinDepth / beam.y)));
        color *= lerp(.71, 1., smoothstep(-.02, .26, clearance(bed)));
        float2 middle = lerp(q, bed, .48);
        float mid = _LivePhotons > .5 ? 12. * tex2Dlod(_PhotonField, float4(saturate(middle / 2.95 + .5), 0, 1.9)).a
                                      : lightField(middle, phase).y;
        float3 scatter = lerp(MidWash, LitWash, .22) * (.74 + .40 * clamp(mid, 0., 2.));
        color = lerp(scatter, color, exp(-float3(.898469, .309062, .275796) * dist * .63));
    }
    else
    {
        float3 face = edgeDistance.x < edgeDistance.y ? float3(sign(ray.x), 0, 0) : float3(0, 0, sign(ray.z));
        float3 exitRay = refract(ray, -face, 1.333);
        bool leaves = dot(exitRay, exitRay) > .001;
        float3 room = roomLight(leaves ? normalize(exitRay) : reflect(ray, -face));
        color = lerp(lerp(MidWash, color, .34), room, .62 * exp(-.31 * dist) * (leaves ? 1. : .56));
    }
    color = lerp(color, DarkWash, .14 * saturate(-.5 * (p.y + hit.y) / BasinDepth));
    float3 toPane = normalize(WindowCenter - p);
    float2 pane = normalize(toPane.xz);
    float sheen = pow(1. - saturate(abs(dot(-incoming, n))), 3.);
    color = lerp(color, roomLight(reflect(incoming, n)), .16 * (.12 + .88 * sheen));
    float fresnel = .027 + .76 * pow(1. - abs(dot(-incoming, n)), 4.);
    color += WindowTint * 1.35 * fresnel * aperture(p, reflect(incoming, n), .13, .82) * lerp(Crest, 1., .55);
    float facing = dot(n, normalize(normalize(toPane + float3(0, 1.55, 0)) - incoming));
    float glint = band(facing, .994, .003) * lerp(.12, .63, smoothstep(-.46, .92, dot(q / HalfBasin, pane)));
    float arc =
        band(cos(cycle + 8. * dot(delta, n.xz)), .63, .24) * smoothstep(.18, .21, r) * exp(-8.5 * max(r - .19, 0.));
    arc *= smoothstep(-.25, .82, dot(radial, pane)) * enabled;
    float c = clearance(q);
    float2 wall = abs(q.x) > abs(q.y) ? float2(sign(q.x), 0) : float2(0, sign(q.y));
    float lip = (1. - smoothstep(.005, .025, c)) * (.025 + .13 * (.5 + .5 * dot(wall, toPane.xz)));
    color *= 1. - .12 * (1. - smoothstep(.01, .095, c));
    color += lerp(Crest, WindowTint, .45) * (.28 * glint + .28 * arc + lip);

    return color;
}
#endif
