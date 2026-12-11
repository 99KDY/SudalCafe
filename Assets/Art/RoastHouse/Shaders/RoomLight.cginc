#ifndef ROAST_HOUSE_ROOM_LIGHT_INCLUDED
#define ROAST_HOUSE_ROOM_LIGHT_INCLUDED

// Values are filled by CRoomLighting. Positions are in "paint space" (world * _RoomUnit) so falloff matches the
// art scale the room was painted at.
#define ROOM_MAX_WINDOWS 8
#define ROOM_MAX_PATCHES 8
#define ROOM_MAX_LAMPS 14

float4 _RoomSunDir;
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
float4 _RoomCut;

sampler2D _RoomSunDepth;
float4x4 _RoomSunMatrix;
float _RoomSunDepthReady;

float RoomLuma(float3 c)
{
    return dot(c, float3(.2126, .7152, .0722));
}

float3 ToPaintSpace(float3 world)
{
    return world * _RoomUnit;
}

// x = 1 while a top-down camera draws, y = height above which the room is cut away.
void ClipAboveRoomCut(float worldY)
{
    if (_RoomCut.x > .5) clip(_RoomCut.y - worldY);
}

// Sun visibility at any world point, read from the static sun depth map (1 = lit).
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

    return step(c.z - bias, tex2Dlod(_RoomSunDepth, float4(c.xy, 0, 0)).r);
}

// Water ripple light thrown up onto the faces above the bench tank.
float RoomPoolShimmer(float3 p, float3 n)
{
    if (_RoomPool.w <= 0)
    {
        return 0;
    }

    float height = p.y - _RoomPool.y;

    if (height < .08)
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

// Every light except the sun: floor/ceiling ambient, window sky panels, sun pools on the floor, lamps.
float3 RoomIndirect(float3 p, float3 n)
{
    float3 e = lerp(_RoomAmbBottom.rgb, _RoomAmbTop.rgb, saturate(n.y * .5 + .5));

    for (int i = 0; i < ROOM_MAX_WINDOWS; i++)
    {
        if (i >= (int)_RoomWindowCount) break;

        float3 d = _RoomWindows[i].xyz - p;
        float d2 = max(dot(d, d), 1e-3);
        float3 l = d * rsqrt(d2);
        float area = _RoomWindows[i].w;
        float receive = max(dot(n, l) * .72 + .28, 0);
        float send = max(dot(_RoomWindowNormals[i].xyz, -l), 0) * .85 + .15;
        e += _RoomSkyColor.rgb * _RoomWindowNormals[i].w * area * receive * send / (3.14159 * d2 + area);
    }

    for (int j = 0; j < ROOM_MAX_PATCHES; j++)
    {
        if (j >= (int)_RoomPatchCount) break;

        float3 d = _RoomPatches[j].xyz - p;
        float d2 = max(dot(d, d), 1e-3);
        float3 l = d * rsqrt(d2);
        float area = _RoomPatches[j].w;
        float receive = max(dot(n, l) * .8 + .2, 0);
        float send = max(-l.y, 0);
        e += _RoomPatchColor.rgb * area * receive * send / (3.14159 * d2 + area);
    }

    for (int k = 0; k < ROOM_MAX_LAMPS; k++)
    {
        if (k >= (int)_RoomLampCount) break;

        float3 d = _RoomLamps[k].xyz - p;
        float d2 = dot(d, d);
        float3 l = d * rsqrt(max(d2, 1e-4));
        float cone = lerp(1, .22 + .78 * smoothstep(.05, .75, l.y), _RoomLampColors[k].w);
        e += _RoomLampColors[k].rgb * _RoomLamps[k].w * cone * max(dot(n, l) * .8 + .2, 0) / (d2 + .35);
    }

    return e;
}

// What metal and glaze reflect: floor colour below, wall colour, ceiling colour above, bright bands at windows.
float3 RoomEnv(float3 r, float3 p)
{
    float3 e = lerp(_RoomEnvLow.rgb, _RoomEnvMid.rgb, smoothstep(-.35, .05, r.y));
    e = lerp(e, _RoomEnvHigh.rgb, smoothstep(.25, .8, r.y));

    for (int i = 0; i < ROOM_MAX_WINDOWS; i++)
    {
        if (i >= (int)_RoomWindowCount) break;

        float3 d = normalize(_RoomWindows[i].xyz - p);
        float g = smoothstep(.94, .968, dot(r, d)) * step(0, dot(_RoomWindowNormals[i].xyz, -d));
        e += _RoomSkyColor.rgb * 1.5 * g * _RoomWindowNormals[i].w;
    }

    return e;
}

#endif
