Shader "SudalCafe/RoastHouse/Forest Railway"
{
    Properties
    {
        [KeywordEnum(Paint, Leaves, Signs, Water, Glass, Sky, Branches, Meadow)] _Surface ("Surface", Float) = 0
        [NoScaleOffset] _MainTex ("Detail", 2D) = "white" {}
        [HideInInspector] _ReflectionTex ("Reflection", 2D) = "black" {}
        _Brightness ("Brightness", Range(0, 2)) = 1
        _Wind ("Wind", Range(0, 0.08)) = 0
        [HideInInspector] _InkClass ("Outline Class", Float) = -1
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }

        CGINCLUDE
            #include "UnityCG.cginc"
            #include "../Shaders/RoomLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _ReflectionTex;
            half _Brightness;
            float _Wind;
            static const float SCENE_SCALE = 0.9367682;
            static const half3 SUN_DIRECTION = half3(-0.84186, 0.48641, -0.23385);
            static const half3 SUN_COLOR = half3(1.85, 1.474, 1.043);
            static const half3 SKY_COLOR = half3(0.981, 0.863, 0.653);
            static const half3 GROUND_COLOR = half3(0.442, 0.289, 0.181);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                half4 color : COLOR0;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float4 screen : TEXCOORD3;
                half light : TEXCOORD4;
                #if defined(_SURFACE_LEAVES)
                    float haze : TEXCOORD5;
                #endif
            };

            half Spill(float3 delta, half3 normal, float range)
            {
                float d = dot(delta, delta);
                half power = 0;

                UNITY_BRANCH
                if (d < range * range)
                {
                    half fade = saturate(1 - d / (range * range));
                    half incidence = max(0, dot(normal, delta) * rsqrt(.01 + d));
                    power = fade * fade * (.26 + .74 * incidence) / (.38 + d);
                }

                return power;
            }

            half PlatformLight(float3 world, half3 normal)
            {
                float3 p = world * SCENE_SCALE;
                p.xz -= _RoomCenter;

                half power = 0;

                if (p.x < -8.8)
                {
                    float3 local = (world - _RoomTram) * SCENE_SCALE;
                    float3 axis = float3(-.3986, 0, .9171);
                    float along = dot(axis, local);
                    float3 cabin = float3(0, 1.69, 0) + axis * clamp(along, -1.98, 1.98);
                    float3 lamp = axis * (sign(along) * 2.68) + float3(0, .946, 0);
                    float3 beam = local - axis * along - float3(0, .946 - max(0, abs(along) - 2.5) * .29, 0);
                    half reach = smoothstep(2.44, 2.74, abs(along)) * (1 - smoothstep(3.37, 6.57, abs(along)));
                    power = .73 * Spill(cabin - local, normal, 3.4) + 1.05 * Spill(lamp - local, normal, 3.65);
                    power += 1.97 * exp2(-4.04 * dot(beam, beam)) * reach;
                    power += 1.68 * Spill(float3(-11.67, 1.106, p.z < -2.1 ? -4.201 : .003) - p, normal, 3.31);

                    power += .67 * Spill(float3(-9, 1.7, p.z < -1.07 ? -2.8 : .67) - p, normal, 4.1);
                }

                else if (p.x < .2)
                {
                    float3 station = float3(-3.955, 2.51, -12.49);
                    float side = sign(dot(p - station, float3(-.991, 0, .137)));
                    float3 lamp = station + float3(-1.346, 0, .185) * side;
                    power = 3.4 * Spill(lamp - p, normal, 4.2);
                    power += 1.21 * Spill(float3(-4.07, 1.69, -12.78) - p, normal, 5);

                    power += .95 * Spill(float3(-3.89, 3.07, -11.19) - p, normal, 3.2);
                }

                else
                {
                    power = 2.6 * Spill(float3(14.88, 2.05, .14) - p, normal, 4.85)
                        + 1.8 * Spill(float3(7.07, 2.11, -8.85) - p, normal, 3.7);
                }

                return power;
            }

            v2f vertGeometry(appdata v)
            {
                v2f o = (v2f)0;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                o.uv = v.uv;

                #if defined(_SURFACE_LEAVES)
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;

                    if (v.uv.x > 1.5)
                    {
                        right = normalize(float3(right.x, 0, right.z));
                        up = float3(0, 1, 0);
                        o.uv.x -= 2;
                    }

                    world += right * v.uv.z + up * v.uv.w;
                #endif

                #if defined(_SURFACE_LEAVES) || defined(_SURFACE_BRANCHES)
                    float sway = sin(world.x * 1.2 + world.z * 1.58 + _Time.y);
                    world.xz += float2(1, 0.4) * sway * _Wind * saturate(world.y * 0.5);
                #endif

                o.world = world;
                o.position = UnityWorldToClipPos(world);

                #if defined(_SURFACE_SKY)
                    #if defined(UNITY_REVERSED_Z)
                        o.position.z = 0;
                    #else
                        o.position.z = o.position.w;
                    #endif
                #endif

                return o;
            }

            half4 SampleFoliage(float2 uv)
            {
                if (uv.x < 0) return 1;

                half4 detail = tex2Dbias(_MainTex, float4(uv, 0, -0.5));
                float2 pixel = uv * _MainTex_TexelSize.zw;
                float2 dx = ddx(pixel);
                float2 dy = ddy(pixel);
                float lod = 0.5 * log2(max(2, max(dot(dx, dx), dot(dy, dy)))) - 0.5;
                clip(detail.a * (1 + lod * 0.28) - 0.5);

                return detail;
            }
        ENDCG

        Pass
        {
            Cull [_Cull]
            Blend One [_DstBlend]
            ZWrite [_ZWrite]

            CGPROGRAM
            #pragma target 3.0
            #pragma use_dxc vulkan
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SURFACE_PAINT _SURFACE_LEAVES _SURFACE_SIGNS _SURFACE_WATER \
                _SURFACE_GLASS _SURFACE_SKY _SURFACE_BRANCHES _SURFACE_MEADOW

            float HazeDensity(float3 world)
            {
                float d = distance(_WorldSpaceCameraPos, world) * SCENE_SCALE;
                float mist = (1 - exp(-d / 38)) * exp(-max(world.y + 0.85, 0)) * lerp(.065, .175, _RoomEvening);

                return saturate(1 - exp(-d / lerp(112, 72, _RoomEvening)) + mist);
            }

            v2f vert(appdata v)
            {
                v2f o = vertGeometry(v);

                #if defined(_SURFACE_LEAVES)
                    o.haze = HazeDensity(o.world);
                #endif

                half3 tint = v.color.rgb * (255.0h / 110.0h);
                o.color = half4(tint * tint, v.color.a);

                #if defined(_SURFACE_WATER)
                    o.uv.xy = v.vertex.xz * float2(-SCENE_SCALE, SCENE_SCALE);
                    o.screen = ComputeScreenPos(o.position);
                #endif

                #if defined(_SURFACE_PAINT)
                    if (v.uv.z < 0 && v.uv.w > 0)
                    {
                        o.color.rg += v.uv.xy * sin(_Time.y * v.uv.w);
                    }

                    else if (v.uv.z < 0)
                    {
                        o.color.rgb = min(o.color.rgb, 1.56h);
                    }
                #endif

                #if defined(_SURFACE_PAINT) || defined(_SURFACE_MEADOW) || defined(_SURFACE_LEAVES)
                    UNITY_BRANCH
                    if (_RoomEvening > 0) o.light = PlatformLight(o.world, o.normal) * _RoomEvening;
                #endif

                return o;
            }

            half3 ApplyHaze(half3 color, float density)
            {
                half3 haze = lerp(half3(.627, .548, .36), half3(.024, .101, .23), _RoomEvening);
                half3 air = lerp(color, haze, density);

                return air * half3(0.943, 0.965, 0.996) + half3(0.008, 0.007, 0.01);
            }

            half3 Haze(half3 color, float3 world)
            {
                return ApplyHaze(color, HazeDensity(world));
            }

            half3 Foliage(v2f i)
            {
                float2 uv = i.uv.xy;
                half4 detail = SampleFoliage(uv);
                half3 n = normalize(i.normal);
                half light = dot(n, SUN_DIRECTION);
                half3 ambient = lerp(GROUND_COLOR, SKY_COLOR, n.y * 0.5 + 0.5);

                half3 warm = half3(1.24, .504, .125) * i.light;
                half3 moon = half3(.063, .273, .612);

                half leaf = detail.r;
                half atlasColumn = floor(uv.x * 6);
                half3 result = 0;

                UNITY_BRANCH
                if (uv.x < -1.5)
                {
                    half3 bark = half3(0.156, 0.095, 0.063) * (0.9 + 0.2 * sin(i.world.y * 8.43 - i.world.x * 2.81));
                    half lit = smoothstep(-0.05, 0.08, light);

                    half3 shade = (SUN_COLOR * lit * .85 + ambient * .75) * i.color.a;

                    result = bark * (lerp(shade, moon, _RoomEvening) + warm);
                }

                else if (atlasColumn < 2 || atlasColumn == 3)
                {
                    half shade = i.color.a * 1.6;
                    half tip = leaf - 0.58;
                    half level = light * 0.39 + n.y * 0.13 + shade * 0.56 + tip * 0.44 + 0.042;
                    half sun = smoothstep(0.65, 0.76, level);
                    half rim = smoothstep(0.91, 1.04, level);
                    half3 tint = i.color.rgb;
                    float3 color = 0;

                    UNITY_BRANCH
                    if (_RoomEvening < 1)
                    {
                        half middle = smoothstep(0.34, 0.45, level);
                        half3 day = tint * lerp(half3(0.42, 0.5, 0.58), half3(0.78, 0.81, 0.72), middle);
                        day = lerp(day, tint * half3(1, 1.04, 0.85), sun);
                        day = lerp(day, tint * 1.16 + half3(0.044, 0.04, 0.009), rim);
                        day *= ambient * 0.74 + SUN_COLOR * (0.34 + 0.45 * sun);
                        color = day * (.78 + tip * .49 + .33 * shade);
                    }

                    UNITY_BRANCH
                    if (_RoomEvening > 0)
                    {
                        half value = dot(tint, half3(.299, .588, .113));
                        half3 night = lerp(tint, value, .68) * moon * (.3 + .59 * sun + .35 * rim);
                        night += half3(.007, .024, .063) * (.22 + rim * .55);
                        color = lerp(color, night, _RoomEvening) + (tint + .028) * warm * .72;
                    }

                    result = color;
                }

                else
                {
                    half weight = saturate((light + 0.3) / 1.3) + (leaf - 0.62) * 0.55 - (1 - i.color.a) * 0.3;
                    half petal = step(0.55, detail.b) * step(detail.g, 0.45);
                    half3 tint = uv.x > 0.8334 && petal == 0 ? half3(0.047, 0.195, 0.034) : i.color.rgb;
                    float3 night = tint * moon * (.55 + .38 * weight);

                    half3 color = 0;

                    UNITY_BRANCH
                    if (_RoomEvening < 1)
                    {
                        half3 dark = tint * lerp(half3(0.44, 0.55, 0.62), half3(0.62, 0.58, 0.7), petal);
                        half3 lit = tint * half3(1.1, 1.16, 1.02) + half3(0.02, 0.035, 0.01);
                        color = lerp(dark, tint, smoothstep(0.3, 0.38, weight));
                        color = lerp(color, lit, smoothstep(0.66, 0.74, weight));
                        color *= SUN_COLOR * (0.35 + 0.55 * smoothstep(0.3, 0.45, weight)) + ambient * 0.62;
                        half3 view = normalize(_WorldSpaceCameraPos - i.world);
                        half back = saturate(dot(-view, SUN_DIRECTION));
                        back = back * back * back * (1 - leaf * 0.6);
                        color += tint * half3(1, 1, 0.7) * SUN_COLOR * back * 0.45 * (1 - abs(dot(n, view)) * 0.6);

                        if (detail.r - detail.g >= 0.3 && detail.b <= 0.3)
                        {
                            color = half3(0.3, 0.18, 0.1) * (SUN_COLOR + ambient) * 0.6;
                        }
                    }

                    result = lerp(color, night, _RoomEvening) + (tint + .028) * warm;
                }

                return result;
            }

            half3 LampColor(half3 color)
            {
                half peak = max(color.r, max(color.g, color.b));

                return color / (1 + 0.45 * max(peak - 1.1, 0));
            }

            half3 Timber(v2f i)
            {
                half3 albedo = i.color.rgb;

                if (i.uv.z < 0) return albedo * lerp(1, half3(2.42, 1.68, .95), _RoomEvening);

                half3 sky = lerp(SKY_COLOR, half3(.074, .17, .329), _RoomEvening);
                half3 ground = lerp(GROUND_COLOR, half3(.046, .041, .102), _RoomEvening);
                half3 direct = lerp(SUN_COLOR, half3(.058, .133, .314), _RoomEvening);

                float tile = floor(i.uv.z);

                if (tile > 0)
                {
                    float2 origin = tile < 3 ? float2(0, (tile - 1) * 0.25) : float2(0.5, (tile - 3) * 0.5);
                    float2 size = tile < 3 ? float2(0.5, 0.25) : 0.5;

                    if (tile == 5)
                    {
                        origin = float2(0, 0.5);
                        size = 0.25;
                    }

                    float2 uv = origin + clamp(frac(i.uv.xy), 0.004, 0.996) * size;
                    albedo *= tex2Dgrad(_MainTex, uv, ddx(i.uv.xy) * size, ddy(i.uv.xy) * size).rgb;
                }

                half3 n = normalize(i.normal);
                half3 view = normalize(_WorldSpaceCameraPos - i.world);
                half light = dot(n, SUN_DIRECTION);
                half lit = smoothstep(0.015, 0.11, light);
                half3 ambient = lerp(ground, sky, n.y * 0.5 + 0.5);
                half level = dot(ambient, half3(0.2126, 0.7152, 0.0722));
                half band = 2 * log2(level);
                half rounded = floor(band) + smoothstep(0.3, 0.7, frac(band));
                ambient *= lerp(1, exp2((rounded - band) * 0.5), 0.72);
                ambient *= lerp(half3(0.86, 0.85, 1.05), half3(1.03, 1, 0.95), smoothstep(0.06, 0.55, level));
                half3 sun = direct * lit * lerp(0.72, 1, smoothstep(0.06, 0.62, light));
                half3 color = albedo * (ambient + sun);
                half metal = saturate(i.uv.w);
                half halfway = dot(n, normalize(SUN_DIRECTION + view));
                half3 specular = lerp(half3(1, 0.95, 0.86), albedo * 1.7 + 0.08, metal);
                color += specular * direct * smoothstep(0.96, 0.984, halfway) * lit * frac(i.uv.z);

                if (metal > 0)
                {
                    half reflection = reflect(-view, n).y;
                    half3 environment = lerp(ground * 0.8, sky * 1.1, smoothstep(-0.2, 0.4, reflection));
                    color = lerp(color, albedo * (environment * 1.15 + ambient * 0.35 + sun * 0.55), metal);
                }

                color += (albedo + .028) * i.light * half3(1.24, .504, .125);
                color = Haze(color, i.world);

                if (i.uv.w < 0) color += half3(0.7, 0.306, 0.07);

                return color;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.103, 0.0973));
                q += dot(q, q.yzx + 33.33);

                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f *= f * (3 - 2 * f);
                float a = lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x);
                float b = lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x);

                return lerp(a, b, f.y);
            }

            half4 WindowGlass(v2f i)
            {
                if (_RoomCut.x > 0.5)
                {
                    clip(_RoomCut.y - i.world.y);

                    return half4(lerp(half3(2.87, 2.74, 2.31), half3(.09, .18, .38), _RoomEvening), 1);
                }

                float2 uv = i.uv.xy;
                half3 view = normalize(_WorldSpaceCameraPos - i.world);
                half angle = 1 - saturate(abs(dot(normalize(i.normal), view)));
                half angleSquared = angle * angle;
                half fresnel = 0.04 + 0.96 * angleSquared * angleSquared * angle;
                float band = frac((uv.x + uv.y * 0.75) * 0.34);
                half streak = 1 - smoothstep(0, 0.03, abs(band - 0.42));
                streak += (1 - smoothstep(0, 0.012, abs(band - 0.5))) * 0.8;
                half grain = smoothstep(0.55, 0.85, Noise(uv * 3.1 + 7)) * 0.6 + Noise(uv * 19) * 0.2;
                half alpha = min(fresnel * 0.6 + 0.03 + grain * 0.03 + streak * 0.06, 0.65);
                half3 tint = half3(0.16657, 0.18199, 0.16874) + half3(0.5, 0.49, 0.475) * streak;

                UNITY_BRANCH
                if (_RoomEvening > 0)
                {
                    float3 ray = reflect(-view, normalize(i.normal));
                    float3 p = i.world * SCENE_SCALE;
                #if defined(SHADER_API_MOBILE)
                    float glow = RoomLampReflection(p, ray);
                #else
                    float glow = 0;

                    for (int k = 0; k < ROOM_MAX_LAMPS; k++)
                    {
                        if (k >= (int)_RoomLampCount) break;

                        float3 delta = _RoomLamps[k].xyz - p;
                        float projection = dot(delta, ray);
                        float3 offset = delta - projection * ray;
                        float d = dot(offset, offset);
                        glow += (1.19 * exp2(-30.3 * d) + .17 * exp2(-3.32 * d)) * smoothstep(.1, 1, projection)
                            * _RoomLampColors[k].w / (1 + .045 * projection * projection);
                    }

                #endif
                    tint *= lerp(1, half3(.65, .72, .97), _RoomEvening);
                    tint += half3(1.44, .68, .19) * glow * _RoomEvening;
                    alpha += .045 * glow * _RoomEvening;
                }

                return half4(tint * alpha * _Brightness, alpha);
            }

            float Wave(float2 p, float time)
            {
                float h = Noise(p * float2(1.75, 0.96) + float2(0.34, 0.19) * time) - 0.5;
                float ripple = Noise(p * float2(5, 1.49) + float2(-0.43, 0.26) * time + h) - 0.5;

                return h * 0.76 + 0.37 * ripple;
            }

            float LightTrail(float3 source, float2 surface, float width, float chop)
            {
                float3 eye = _WorldSpaceCameraPos * SCENE_SCALE;
                float2 delta = source.xz - eye.xz;
                float lengthSquared = max(.01, dot(delta, delta));
                float2 toSurface = surface - eye.xz;
                float cross = dot(float2(delta.y, -delta.x), toSurface) * rsqrt(lengthSquared) + chop * .26;
                float reach = dot(delta, toSurface) / lengthSquared;
                float fall = reach - (eye.y + .42) / max(.1, eye.y + source.y + .84);

                return exp2(-1.443 * (cross * cross / (width * width) + fall * fall * 24)) * smoothstep(0, .18, reach);
            }

            half3 Creek(v2f i)
            {
                float2 p = i.uv.xy;
                float t = _Time.y;
                float h = Wave(p, t);
                float2 uv = i.screen.xy / i.screen.w;
                uv.y = 1 - uv.y;
                uv += float2(0.021 * Wave(p.yx * 1.5, t), -h * 0.11);
                half3 reflection = tex2D(_ReflectionTex, saturate(uv)).rgb;
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float fresnel = saturate(1 - view.y);
                fresnel = fresnel * fresnel * fresnel;
                float light = Noise(p * 0.47 + 0.32) + 0.22 * sin(p.x + 0.41 * p.y + 0.3);
                float sun = smoothstep(0.23, 0.74, light + 0.23 * h);
                float facets = Noise(p * float2(9, 2.2) + float2(0.53, -0.15) * t + h * 1.1);
                float sparkle = smoothstep(0.74, 0.858, facets) * smoothstep(0.095, 0.32, h);
                float glint = smoothstep(0.22, 0.33, h);

                UNITY_BRANCH
                if (glint > 0) glint *= smoothstep(0.58, 0.67, Noise(p * float2(19, 2) + t * 0.28));

                half3 color = 0;

                UNITY_BRANCH
                if (_RoomEvening < 1)
                {
                    float shore = smoothstep(3.86, 6.23, max(abs(p.y), abs(p.x)) + 0.48 * Noise(p * 2));
                    float reeds = smoothstep(0.3, 0.84, Noise(p * 0.68 - 3));
                    half3 water = lerp(half3(0.042, 0.186, 0.155), half3(0.185, 0.48, 0.388), sun);
                    water = lerp(water, half3(0.158, 0.228, 0.113), shore * 0.74);
                    water *= 1 - 0.29 * shore * reeds;
                    color = lerp(water, reflection * half3(0.79, 0.872, 0.82), 0.16 + 0.52 * fresnel);
                    color += half3(0.09, 0.114, 0.092) * smoothstep(0.84, 0.89, facets) * (0.35 + 0.65 * sun);
                    color += half3(1, .913, .647) * (sparkle + .76 * glint);
                }

                UNITY_BRANCH
                if (_RoomEvening > 0)
                {
                    half3 deep = lerp(half3(.005, .033, .087), half3(.011, .123, .19), sun * .79 + facets * .17);
                    half3 lake = lerp(deep, reflection * half3(.84, .83, .88), .27 + .52 * fresnel);
                    half glimmer = smoothstep(.53, .81, facets + .28 * h);
                    lake += half3(.019, .055, .105) * (sparkle + glint + glimmer * .31);
                    float2 ripple = i.world.xz * SCENE_SCALE + float2(-h * .192, (facets - .5) * .156);
                    float3 tram = _RoomTram * SCENE_SCALE;
                    float gold = LightTrail(tram + float3(-.998, .94, -2.32), ripple, .22, h);
                    gold += LightTrail(tram + float3(.998, .94, 2.32), ripple, .22, h);
                    float cabin = LightTrail(tram + float3(.8, 1.9, .36), ripple, 1.27, h);
                    float3 moonPosition = _WorldSpaceCameraPos * SCENE_SCALE + float3(-11, 3.85, -1.33);
                    float moon = LightTrail(moonPosition, ripple, .375, h);
                    float streak = smoothstep(.43, .81, facets + h * .5);
                    lake += half3(1.48, .594, .118) * (gold + .23 * cabin) * (.056 + .61 * streak + .86 * glint);
                    lake += half3(.36, .74, 1.02) * moon * (.13 + .88 * streak + glint);
                    color = lerp(color, lake, _RoomEvening);
                }

                return color;
            }

            float Starlight(float2 uv)
            {
                float2 cell = floor(uv);
                float seed = Hash(cell);
                float light = 0;

                UNITY_BRANCH
                if (seed >= .83)
                {
                    float2 local = frac(uv) - .16 - .68 * float2(Hash(cell + 6.3), Hash(cell - 2.3));
                    float d = length(local);
                    float core = 1 - smoothstep(.005, .059, d);
                    light = (.76 + .24 * sin(1.65 * _Time.y + 387 * seed))
                        * (core + exp2(-23 * d) * (.49 + .54 * exp2(-1587 * abs(local.x * local.y))));
                }

                return light;
            }

            half3 NightSky(float3 ray, float angle)
            {
                float2 p = float2(angle, asin(clamp(ray.y, -1, 1)));
                half3 sky = lerp(half3(.032, .133, .334), half3(.006, .013, .068), smoothstep(.16, .63, p.y));
                sky += half3(.224, .063, .072) * (1 - smoothstep(.12, .29, p.y));
                float2 uv = p * float2(2.9, 14) + float2(.009 * _Time.y, 9);
                float cloud = .68 * Noise(uv) + .32 * Noise(uv * 2.05);
                sky += half3(.1, .07, .093) * smoothstep(.51, .79, cloud) * (1 - smoothstep(.24, .57, p.y));
                sky += half3(.7, .9, 1.1) * Starlight(p * 36) * smoothstep(.14, .34, p.y);
                float d = length(ray - normalize(float3(-1, .35, -.086)));
                sky += half3(.33, .43, .51) * exp2(-18.75 * d) + half3(.49, .43, .29) * exp2(-49 * d);

                if (d < .045)
                {
                    float rock = .62 * Noise(p * 53) + .38 * Noise(p * 122);
                    half3 disc = half3(1.63, 1.71, 1.45) * (1 - .51 * smoothstep(.39, .68, rock));
                    sky = lerp(disc, sky, smoothstep(.043, .0445, d));
                }

                return sky;
            }

            half3 Horizon(float3 ray)
            {
                half3 sky = 0;

                UNITY_BRANCH
                if (_RoomEvening < 1)
                {
                    sky = lerp(half3(1.34, 1.13, 0.82), half3(0.32, 0.681, 0.832), smoothstep(0.06, 0.48, ray.y));
                    float sun = saturate(dot(ray, normalize(float3(-0.9, 0.48, -0.45))));
                    sky += half3(1, 0.77, 0.35) * pow(sun, 16) * 0.61;
                }

                float angle = atan2(ray.z, -ray.x);

                UNITY_BRANCH
                if (_RoomEvening > 0) sky = lerp(sky, NightSky(ray, angle), _RoomEvening);

                UNITY_BRANCH
                if (ray.y <= .3)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        float k = angle + 15 * j;
                        float slope = sin(k * 5);
                        float ridge = 0.205 - 0.057 * j + 0.047 * slope + 0.026 * cos(k * 8);
                        ridge += 0.011 * sin(19 * k + slope) + 0.004 * sin(51 * k);
                        half3 hill = lerp(half3(0.64, 0.69, 0.58), half3(0.22, 0.345, 0.28), 0.35 * j);

                        UNITY_BRANCH
                        if (_RoomEvening > 0)
                        {
                            half3 night = lerp(half3(.064, .083, .183), half3(.012, .038, .085), .5 * j);
                            night += half3(.019, .026, .051) * exp2(-62 * abs(ridge - ray.y));
                            hill = lerp(hill, night, _RoomEvening);
                        }

                        sky = lerp(hill, sky, smoothstep(ridge - .004, ridge + .004, ray.y));
                    }
                }

                return sky;
            }

            half4 frag(v2f i) : SV_Target
            {
                #if defined(_SURFACE_SKY)
                    return half4(Horizon(normalize(i.world - _WorldSpaceCameraPos)), 1);
                #elif defined(_SURFACE_GLASS)
                    return WindowGlass(i);
                #elif defined(_SURFACE_LEAVES)
                    return half4(ApplyHaze(Foliage(i), i.haze) * _Brightness, 1);
                #elif defined(_SURFACE_BRANCHES)
                    half3 day = LampColor(i.color.rgb + half3(.012, .008, .01));

                    UNITY_BRANCH
                    if (_RoomEvening <= 0) return half4(day * _Brightness, 1);

                    half3 leaf = i.color.rgb * half3(.37, .302, .53) + half3(.012, .024, .065) * (i.color.r + .2);
                    half3 bulb = half3(1.65, 1.47, 1.19) * i.color.rgb;
                    half3 night = lerp(leaf, bulb, smoothstep(1.75, 2.94, i.color.r));

                    return half4(lerp(day, night, _RoomEvening) * _Brightness, 1);
                #elif defined(_SURFACE_SIGNS)
                    return half4(tex2D(_MainTex, i.uv.xy).rgb * _Brightness, 1);
                #elif defined(_SURFACE_WATER)
                    return half4(Creek(i) * _Brightness, 1);
                #else
                    #if defined(_SURFACE_MEADOW)
                        i.uv = 0;
                    #endif

                    return half4(Timber(i) * _Brightness, 1);
                #endif
            }
            ENDCG
        }

        Pass
        {
            Name "InkNormals"
            Tags { "LightMode"="InkNormals" }
            Cull [_Cull]

            CGPROGRAM
            #pragma target 3.0
            #pragma use_dxc vulkan
            #pragma vertex vertGeometry
            #pragma fragment fragNormals
            #pragma shader_feature_local _ _SURFACE_LEAVES _SURFACE_SKY

            float _InkClassDraw;

            half4 fragNormals(v2f i, bool facing : SV_IsFrontFace) : SV_Target
            {
                #if defined(_SURFACE_LEAVES)
                    SampleFoliage(i.uv.xy);
                #endif

                half3 normal = normalize(mul((float3x3)UNITY_MATRIX_V, i.normal));

                #if defined(_SURFACE_LEAVES)
                    return EncodeRoomInk(normal, i.uv.x < -1.5 ? 5 : 7);
                #else
                    return EncodeRoomInk(normal * (facing ? 1 : -1), _InkClassDraw);
                #endif
            }
            ENDCG
        }
    }
}
