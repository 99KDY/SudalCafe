#ifndef ROAST_HOUSE_ROOM_LIGHT_INCLUDED
#define ROAST_HOUSE_ROOM_LIGHT_INCLUDED

#define ROOM_MAX_WINDOWS 8
#define ROOM_MAX_PATCHES 8
#define ROOM_MAX_LAMPS 14

float4 _RoomSunDir;
float _RoomCeilingHeight;
float4 _RoomSunColor;
float4 _RoomSkyColor;
float4 _RoomAmbTop;
float4 _RoomAmbBottom;
float4 _RoomPatchColor;
float4 _RoomEnvLow;
float4 _RoomEnvMid;
float4 _RoomEnvHigh;
float4 _RoomWindows[ROOM_MAX_WINDOWS];
float4 _RoomWindowNormals[ROOM_MAX_WINDOWS];
float4 _RoomPatches[ROOM_MAX_PATCHES];
float4 _RoomLamps[ROOM_MAX_LAMPS];
float4 _RoomLampColors[ROOM_MAX_LAMPS];
float _RoomWindowCount;
float _RoomPatchCount;
float _RoomLampCount;
float4 _RoomPool;
float4 _RoomPoolShape;
float _RoomBand;
float _RoomShadowCool;
float _RoomUnit;
float _RoomEvening;
float3 _RoomTram;
float2 _RoomCenter;
float4 _RoomFloorBounds;
sampler2D _RoomEveningFloor;
float4 _RoomCut;

float4x4 _RoomSunMatrix;
float _RoomSunDepthReady;
float _RoomSunDepthSize;
float _RoomMoverReady;
float4 _RoomMoverBounds;
float2 _RoomMoverUV;

#if defined(ROOM_HEIGHT_CUT) && defined(SHADER_API_D3D11) && !defined(SHADER_API_MOBILE)
    #define ROOM_CLIP_DISTANCE
#endif

#if defined(ROOM_SHADOW_GATHER) && defined(SHADER_API_VULKAN)
    #define ROOM_GATHER_PAIRS
    UNITY_DECLARE_TEX2D(_RoomSunDepth);
    UNITY_DECLARE_TEX2D(_RoomMoverDepth);
#elif defined(ROOM_SHADOW_GATHER) && defined(SHADER_API_D3D11)
    #define ROOM_COMBINED_DEPTH
    sampler2D _RoomSunDepth;
    UNITY_DECLARE_TEX2D(_RoomMoverDepth);
#else
    sampler2D _RoomSunDepth;
    sampler2D _RoomMoverDepth;
#endif

float4 EncodeRoomInk(float3 normal, float inkClass)
{
    return float4(normal * 127 + 128, inkClass) / 255;
}

float RoomLuma(float3 c)
{
    return dot(c, float3(.2126, .7152, .0722));
}

float3 ToPaintSpace(float3 world)
{
    return world * _RoomUnit;
}

void ClipAboveRoomCut(float worldY)
{
    if (_RoomCut.x > .5) clip(_RoomCut.y - worldY);
}

float RoomCeilingWeight()
{
    return _RoomCeilingHeight > 0 ? (1 - _RoomEvening) * (1 - _RoomCut.x) : 0;
}

float RoomSunVisibility(float3 world, float bias)
{
    if (_RoomSunDepthReady < .5)
    {
        return 1;
    }

    float3 c = mul(_RoomSunMatrix, float4(world, 1)).xyz;

    if (c.x < 0 || c.y < 0 || c.x > 1 || c.y > 1 || c.z > 1)
    {
        return 1;
    }

    #if defined(ROOM_GATHER_PAIRS)
        return step(c.z - bias, UNITY_SAMPLE_TEX2D_LOD(_RoomSunDepth, c.xy, 0).r);
    #else
        return step(c.z - bias, tex2Dlod(_RoomSunDepth, float4(c.xy, 0, 0)).r);
    #endif
}

float2 MoverUV(float2 uv)
{
    return uv * _RoomMoverUV.x + _RoomMoverUV.y;
}

float RoomSunDepthAt(float2 uv, bool includeMovers)
{
    #if defined(ROOM_COMBINED_DEPTH)
        return UNITY_SAMPLE_TEX2D_LOD(_RoomMoverDepth, uv, 0).r;
    #elif defined(ROOM_GATHER_PAIRS)
        float room = UNITY_SAMPLE_TEX2D_LOD(_RoomSunDepth, uv, 0).r;

        if (!includeMovers) return room;

        float mover = UNITY_SAMPLE_TEX2D_LOD(_RoomMoverDepth, MoverUV(uv), 0).r;

        return min(room, mover);
    #else
        float room = tex2Dlod(_RoomSunDepth, float4(uv, 0, 0)).r;

        if (!includeMovers) return room;

        float mover = tex2Dlod(_RoomMoverDepth, float4(MoverUV(uv), 0, 0)).r;

        return min(room, mover);
    #endif
}

float RoomSunDepthAt(float2 uv)
{
    return RoomSunDepthAt(uv, true);
}

float RoomSunCompare(float2 uv, float z, bool includeMovers)
{
    float2 p = uv * _RoomSunDepthSize - .5;
    float2 f = frac(p);

    #if defined(ROOM_COMBINED_DEPTH)
        #if defined(ROOM_FULL_SHADOW_FILTER)
            uv = (floor(p) + 1) / _RoomSunDepthSize;
        #endif

        float4 lit = step(z, _RoomMoverDepth.GatherRed(sampler_RoomMoverDepth, uv));
    #elif defined(ROOM_GATHER_PAIRS)
        float2 center = (floor(p) + 1) / _RoomSunDepthSize;
        float4 room = _RoomSunDepth.GatherRed(sampler_RoomSunDepth, center);

        if (includeMovers)
        {
            room = min(room, _RoomMoverDepth.GatherRed(sampler_RoomMoverDepth, MoverUV(center)));
        }

        float4 lit = step(z, room);
    #else
        float2 b = (floor(p) + .5) / _RoomSunDepthSize;
        float t = 1. / _RoomSunDepthSize;
        float a = step(z, RoomSunDepthAt(b, includeMovers));
        float c = step(z, RoomSunDepthAt(b + float2(t, 0), includeMovers));
        float d = step(z, RoomSunDepthAt(b + float2(0, t), includeMovers));
        float e = step(z, RoomSunDepthAt(b + t, includeMovers));
        float4 lit = float4(d, e, c, a);
    #endif

    return lerp(lerp(lit.w, lit.z, f.x), lerp(lit.x, lit.y, f.x), f.y);
}

float FilterSunShadow(float2 center, float z, float search, float uvPerMeter, float depthPerMeter, bool includeMovers)
{
    float sum = 0, count = 0;

    const float2x2 turn = float2x2(.921, -.389, .389, .921);

    #if defined(SHADER_API_MOBILE) && defined(ROOM_SHADOW_LITE)
        const int searchSize = 3;
        const uint filterSize = 2u;
    #elif defined(SHADER_API_MOBILE)
        const int searchSize = 4;
        const uint filterSize = 3u;
    #else
        const int searchSize = 6;
        const uint filterSize = 7u;
    #endif

    const float searchRadius = (searchSize - 1) * .5;

    UNITY_UNROLL
    for (int y = 0; y < searchSize; y++)
    {
        UNITY_UNROLL
        for (int x = 0; x < searchSize; x++)
        {
            float2 offset = (float2(x, y) - searchRadius) / searchRadius;
            float d = RoomSunDepthAt(center + mul(turn, offset) * search, includeMovers);

            if (d < z)
            {
                sum += d;
                count += 1;
            }
        }
    }

    float visibility = 1;

    UNITY_BRANCH
    if (count > .5)
    {
        float gap = (z - sum / count) / depthPerMeter;
        float pen = clamp(gap * .0279 * uvPerMeter, 1.2 / _RoomSunDepthSize, search * 1.3);
        float lit = 0;
        bool refine = true;

        #if defined(ROOM_COMBINED_DEPTH) && !defined(ROOM_FULL_SHADOW_FILTER)
            for (int row = -1; row <= 1; row++)
            {
                UNITY_UNROLL
                for (int column = -1; column <= 1; column++)
                {
                    lit += RoomSunCompare(center + mul(turn, float2(column, row)) * pen, z, includeMovers);
                }
            }

            visibility = lit / 9;
            refine = lit > 0 && lit < 9;
        #endif

        UNITY_BRANCH
        if (refine)
        {
            const float filterRadius = (filterSize - 1u) * .5;

            for (uint v = 0; v < filterSize; v++)
            {
                UNITY_UNROLL
                for (uint u = 0; u < filterSize; u++)
                {
                    #if defined(ROOM_COMBINED_DEPTH) && !defined(ROOM_FULL_SHADOW_FILTER)
                        if (v % 3u == 0u && u % 3u == 0u) continue;
                    #endif

                    float2 offset = (float2(u, v) - filterRadius) / filterRadius;
                    lit += RoomSunCompare(center + mul(turn, offset) * pen, z, includeMovers);
                }
            }

            visibility = lit / (filterSize * filterSize);
        }
    }

    return visibility;
}

#if defined(_FLOOR_LIGHT) && defined(ROOM_HEIGHT_CUT)
    Texture2D<float> _FloorShadow;
    float4 _FloorMovers;
    float _FloorCapture;
#endif

float RoomSunSoft(float3 world, float3 n, float2 pixel)
{
    float uvPerMeter = length(_RoomSunMatrix[0].xyz);
    float depthPerMeter = length(_RoomSunMatrix[2].xyz);
    float texel = 1 / (uvPerMeter * _RoomSunDepthSize);
    float3 c = mul(_RoomSunMatrix, float4(world + n * (.02 + texel * 2), 1)).xyz;

    if (c.x < 0 || c.y < 0 || c.x > 1 || c.y > 1 || c.z > 1)
    {
        return 1;
    }

    float z = c.z - (.006 + texel * 2) * depthPerMeter;
    float search = .42 * uvPerMeter;

    #if defined(SHADER_API_MOBILE) || (defined(_FLOOR_LIGHT) && defined(ROOM_HEIGHT_CUT))
        float reach = max(search * 1.3, 1.2 / _RoomSunDepthSize) * sqrt(2.0) + 2 / _RoomSunDepthSize;
    #endif

    #if defined(_FLOOR_LIGHT) && defined(ROOM_HEIGHT_CUT)
        UNITY_BRANCH
        if (_FloorCapture < 0 && (any(c.xy < _FloorMovers.xy - reach) || any(c.xy > _FloorMovers.zw + reach)))
        {
            return _FloorShadow.Load(int3(pixel, 0));
        }
    #endif

    #if defined(SHADER_API_MOBILE)
        UNITY_BRANCH
        if (any(c.xy < _RoomMoverBounds.xy - reach) || any(c.xy > _RoomMoverBounds.zw + reach))
        {
            return FilterSunShadow(c.xy, z, search, uvPerMeter, depthPerMeter, false);
        }
    #endif

    return FilterSunShadow(c.xy, z, search, uvPerMeter, depthPerMeter, true);
}

float RoomSunShadow(float3 world, float3 n, float unityShadow, float2 pixel = 0)
{
    if (_RoomSunDepthReady < .5 || _RoomMoverReady < .5)
    {
        return unityShadow;
    }

    return RoomSunSoft(world, n, pixel);
}

float RoomPoolShimmer(float3 p, float3 n)
{
    if (_RoomPool.w <= 0)
    {
        return 0;
    }

    float height = p.y - _RoomPool.y;

    UNITY_BRANCH
    if (height < .08 || n.y * 1.2 >= -.1)
    {
        return 0;
    }

    float2 d = p.xz - _RoomPool.xz;
    float2 axis = _RoomPoolShape.xy;
    float2 l = float2(dot(d, axis), dot(d, float2(-axis.y, axis.x)));
    float blur = 1 + height * .35;
    float2 q = max(abs(l) - _RoomPoolShape.zw * .8, 0);
    float fall = exp(-dot(q, q) * 2.2 / blur) / blur;
    float face = saturate(-n.y * 1.2 - .1);

    UNITY_BRANCH
    if (fall * face < .003)
    {
        return 0;
    }

    float2 w = l * 6.5 / (1 + height * .18);
    float t = _Time.y * .8;
    float a = sin(w.x * 1.7 + sin(w.y * 1.3 + t * .9) * 1.5 + t * .55);
    float b = sin(w.y * 1.9 + sin(w.x * 1.1 - t * .7) * 1.6 - t * .45);
    float c = sin((w.x - w.y) * 1.25 + sin(w.x * .6 + t * .8) * 1.3 + t * .6);
    float e = sin((w.x + w.y) * 1.45 + sin(w.y * .8 - t * .6) * 1.4 - t * .5);
    float width = .07 + height * .09;
    float l1 = smoothstep(width * 2.2, 0, abs(a + b + c) / 3);
    float l2 = smoothstep(width * 2.2, 0, abs(a - b + e) / 3);
    float lines = max(l1, l2 * .7);
    float spots = .55 + .45 * sin(l.x * 1.4 + t * .25) * sin(l.y * 1.2 - t * .2 + 1.3);

    return lines * spots * fall * face * _RoomPool.w * 1.8;
}

float3 RoomIndirect(float3 p, float3 n, out float4 nearest)
{
    nearest = float4(0, 0, 0, 10000);
    float4 beam = lerp(float4(.05, .75, .22, .78), float4(.588, .89, .061, .919), _RoomEvening);
    float3 e = lerp(_RoomAmbBottom.rgb, _RoomAmbTop.rgb, saturate(n.y * .5 + .5));

    float windowLight = 0;

    for (int i = 0; i < ROOM_MAX_WINDOWS; i++)
    {
        if (i >= (int)_RoomWindowCount) break;

        float3 d = _RoomWindows[i].xyz - p;
        float d2 = max(dot(d, d), 1e-3);
        float3 l = d * rsqrt(d2);
        float area = _RoomWindows[i].w;
        float receive = max(dot(n, l) * .72 + .28, 0);
        float send = max(dot(_RoomWindowNormals[i].xyz, -l), 0) * .85 + .15;
        windowLight += _RoomWindowNormals[i].w * area * receive * send / (3.14159 * d2 + area);
    }

    float patchLight = 0;

    for (int j = 0; j < ROOM_MAX_PATCHES; j++)
    {
        if (j >= (int)_RoomPatchCount) break;

        float3 d = _RoomPatches[j].xyz - p;
        float d2 = max(dot(d, d), 1e-3);
        float3 l = d * rsqrt(d2);
        float area = _RoomPatches[j].w;
        float receive = max(dot(n, l) * .8 + .2, 0);
        float send = max(-l.y, 0);
        patchLight += area * receive * send / (3.14159 * d2 + area);
    }

    e += _RoomSkyColor.rgb * windowLight + _RoomPatchColor.rgb * patchLight;

    for (int k = 0; k < ROOM_MAX_LAMPS; k++)
    {
        if (k >= (int)_RoomLampCount) break;

        float3 d = _RoomLamps[k].xyz - p;
        float d2 = dot(d, d);
        float3 l = d * rsqrt(max(d2, 1e-4));
        nearest = d2 < nearest.w ? float4(d, d2) : nearest;
        float cone = lerp(1, beam.z + beam.w * smoothstep(beam.x, beam.y, l.y), _RoomLampColors[k].w);

    #if defined(ROOM_FLOOR_BAKE)
        float3 lamp = _RoomLamps[k].xyz;

        if (_RoomEvening > 0 && lamp.x < _RoomCenter.x && _RoomLampColors[k].w > .5)
        {
            float2 shade = abs(d.xz) * (lamp.y - .76) / max(.1, d.y);
            float2 size = _RoomCenter.x - lamp.x > 6 ? float2(.46, .76) : float2(.69, .445);
            float gap = lamp.z - _RoomCenter.y > 2 ? length(shade) - .465 : max(shade.x - size.x, shade.y - size.y);
            cone *= lerp(.106, 1, smoothstep(-.09, .17, gap));
        }
    #endif

        float falloff = cone * max(dot(n, l) * .8 + .2, 0) / (d2 + .35);
        e += _RoomLampColors[k].rgb * falloff;
    }

    return e;
}

float3 RoomIndirect(float3 p, float3 n)
{
    float4 nearest;

    return RoomIndirect(p, n, nearest);
}

#if defined(SHADER_API_MOBILE)
float RoomLampReflection(float3 p, float3 ray)
{
    if (_RoomFloorBounds.z <= 0 || abs(ray.y) < .001) return 0;

    float distance = (2.56 - p.y) / ray.y;
    float2 world = (p.xz + ray.xz * distance) / _RoomUnit;
    float2 uv = (world - _RoomFloorBounds.xy) / _RoomFloorBounds.zw;
    float spot = tex2Dlod(_RoomEveningFloor, float4(uv, 0, 0)).a;

    return spot * smoothstep(.1, 1, distance) / (1 + .045 * distance * distance);
}
#endif

float3 RoomEnv(float3 r, float3 p)
{
    float3 e = lerp(_RoomEnvLow.rgb, _RoomEnvMid.rgb, smoothstep(-.35, .05, r.y));
    e = lerp(e, _RoomEnvHigh.rgb, smoothstep(.25, .8, r.y));

    float windowLight = 0;

    for (int i = 0; i < ROOM_MAX_WINDOWS; i++)
    {
        if (i >= (int)_RoomWindowCount) break;

        float3 d = normalize(_RoomWindows[i].xyz - p);
        float g = smoothstep(.94, .968, dot(r, d)) * step(0, dot(_RoomWindowNormals[i].xyz, -d));
        windowLight += g * _RoomWindowNormals[i].w;
    }

    return e + _RoomSkyColor.rgb * 1.5 * windowLight;
}

#endif
