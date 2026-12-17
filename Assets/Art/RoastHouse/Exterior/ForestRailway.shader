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
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 tint = v.color.rgb * (255.0h / 110.0h);
                o.color = half4(tint * tint, v.color.a);
                o.normal = mul((float3x3)unity_ObjectToWorld, v.normal);
                o.uv = v.uv;

                #if defined(_SURFACE_WATER)
                    o.uv.xy = v.vertex.xz * float2(-SCENE_SCALE, SCENE_SCALE);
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
                o.screen = ComputeScreenPos(o.position);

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
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SURFACE_PAINT _SURFACE_LEAVES _SURFACE_SIGNS _SURFACE_WATER \
                _SURFACE_GLASS _SURFACE_SKY _SURFACE_BRANCHES _SURFACE_MEADOW

            half3 Haze(half3 color, float3 world)
            {
                float d = distance(_WorldSpaceCameraPos, world) * SCENE_SCALE;
                float mist = (1 - exp(-d / 38)) * exp(-max(world.y + 0.85, 0)) * 0.065;

                half3 air = lerp(color, half3(0.627, 0.548, 0.36), saturate(1 - exp(-d / 112) + mist));

                return air * half3(0.943, 0.965, 0.996) + half3(0.008, 0.007, 0.01);
            }

            half3 Foliage(v2f i)
            {
                float2 uv = i.uv.xy;
                half3 n = normalize(i.normal);
                half light = dot(n, SUN_DIRECTION);
                half3 ambient = lerp(GROUND_COLOR, SKY_COLOR, n.y * 0.5 + 0.5);

                if (uv.x < -1.5)
                {
                    half3 bark = half3(0.156, 0.095, 0.063) * (0.9 + 0.2 * sin(i.world.y * 8.43 - i.world.x * 2.81));
                    half lit = smoothstep(-0.05, 0.08, light);

                    return bark * (SUN_COLOR * lit * 0.85 + ambient * 0.75) * i.color.a;
                }

                half4 detail = SampleFoliage(uv);
                half leaf = detail.r;

                half atlasColumn = floor(uv.x * 6);

                if (atlasColumn < 2 || atlasColumn == 3)
                {
                    half shade = i.color.a * 1.6;
                    half tip = leaf - 0.58;
                    half level = light * 0.39 + n.y * 0.13 + shade * 0.56 + tip * 0.44 + 0.042;
                    half middle = smoothstep(0.34, 0.45, level);
                    half sun = smoothstep(0.65, 0.76, level);
                    half rim = smoothstep(0.91, 1.04, level);
                    half3 tint = i.color.rgb;
                    half3 color = tint * lerp(half3(0.42, 0.5, 0.58), half3(0.78, 0.81, 0.72), middle);
                    color = lerp(color, tint * half3(1, 1.04, 0.85), sun);
                    color = lerp(color, tint * 1.16 + half3(0.044, 0.04, 0.009), rim);
                    color *= ambient * 0.74 + SUN_COLOR * (0.34 + 0.45 * sun);

                    return color * (0.78 + tip * 0.49 + 0.33 * shade);
                }

                half weight = saturate((light + 0.3) / 1.3) + (leaf - 0.62) * 0.55 - (1 - i.color.a) * 0.3;
                half petal = step(0.55, detail.b) * step(detail.g, 0.45);
                half3 tint = uv.x > 0.8334 && petal == 0 ? half3(0.047, 0.195, 0.034) : i.color.rgb;
                half3 dark = tint * lerp(half3(0.44, 0.55, 0.62), half3(0.62, 0.58, 0.7), petal);
                half3 lit = tint * half3(1.1, 1.16, 1.02) + half3(0.02, 0.035, 0.01);
                half3 color = lerp(dark, tint, smoothstep(0.3, 0.38, weight));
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

                return color;
            }

            half3 LampColor(half3 color)
            {
                half peak = max(color.r, max(color.g, color.b));

                return color / (1 + 0.45 * max(peak - 1.1, 0));
            }

            half3 Timber(v2f i)
            {
                half3 albedo = i.color.rgb;

                if (i.uv.z < 0) return albedo;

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
                half3 ambient = lerp(GROUND_COLOR, SKY_COLOR, n.y * 0.5 + 0.5);
                half level = dot(ambient, half3(0.2126, 0.7152, 0.0722));
                half band = 2 * log2(level);
                half rounded = floor(band) + smoothstep(0.3, 0.7, frac(band));
                ambient *= lerp(1, exp2((rounded - band) * 0.5), 0.72);
                ambient *= lerp(half3(0.86, 0.85, 1.05), half3(1.03, 1, 0.95), smoothstep(0.06, 0.55, level));
                half3 sun = SUN_COLOR * lit * lerp(0.72, 1, smoothstep(0.06, 0.62, light));
                half3 color = albedo * (ambient + sun);
                half metal = saturate(i.uv.w);
                half halfway = dot(n, normalize(SUN_DIRECTION + view));
                half3 specular = lerp(half3(1, 0.95, 0.86), albedo * 1.7 + 0.08, metal);
                color += specular * SUN_COLOR * smoothstep(0.96, 0.984, halfway) * lit * frac(i.uv.z);

                if (metal > 0)
                {
                    half reflection = reflect(-view, n).y;
                    half3 environment = lerp(GROUND_COLOR * 0.8, SKY_COLOR * 1.1, smoothstep(-0.2, 0.4, reflection));
                    color = lerp(color, albedo * (environment * 1.15 + ambient * 0.35 + sun * 0.55), metal);
                }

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

                    return half4(2.87, 2.74, 2.31, 1);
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

                return half4(tint * alpha * _Brightness, alpha);
            }

            float Wave(float2 p, float time)
            {
                float h = Noise(p * float2(1.75, 0.96) + float2(0.34, 0.19) * time) - 0.5;
                float ripple = Noise(p * float2(5, 1.49) + float2(-0.43, 0.26) * time + h) - 0.5;

                return h * 0.76 + 0.37 * ripple;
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
                float shore = smoothstep(3.86, 6.23, max(abs(p.y), abs(p.x)) + 0.48 * Noise(p * 2));
                float reeds = smoothstep(0.3, 0.84, Noise(p * 0.68 - 3));
                half3 water = lerp(half3(0.042, 0.186, 0.155), half3(0.185, 0.48, 0.388), sun);
                water = lerp(water, half3(0.158, 0.228, 0.113), shore * 0.74);
                water *= 1 - 0.29 * shore * reeds;
                half3 color = lerp(water, reflection * half3(0.79, 0.872, 0.82), 0.16 + 0.52 * fresnel);
                float facets = Noise(p * float2(9, 2.2) + float2(0.53, -0.15) * t + h * 1.1);
                color += half3(0.09, 0.114, 0.092) * smoothstep(0.84, 0.89, facets) * (0.35 + 0.65 * sun);
                float sparkle = smoothstep(0.74, 0.858, facets) * smoothstep(0.095, 0.32, h);
                float glint = smoothstep(0.22, 0.33, h) * smoothstep(0.58, 0.67, Noise(p * float2(19, 2) + t * 0.28));

                return color + half3(1, 0.913, 0.647) * (sparkle + 0.76 * glint);
            }

            half3 Horizon(float3 ray)
            {
                half3 sky = lerp(half3(1.34, 1.13, 0.82), half3(0.32, 0.681, 0.832), smoothstep(0.06, 0.48, ray.y));
                sky += half3(1, 0.77, 0.35) * pow(saturate(dot(ray, normalize(float3(-0.9, 0.48, -0.45)))), 16) * 0.61;

                UNITY_BRANCH
                if (ray.y <= 0.3)
                {
                    float angle = atan2(ray.z, -ray.x);

                    for (int j = 0; j < 3; j++)
                    {
                        float k = angle + 15 * j;
                        float slope = sin(k * 5);
                        float ridge = 0.205 - 0.057 * j + 0.047 * slope + 0.026 * cos(k * 8);
                        ridge += 0.011 * sin(19 * k + slope) + 0.004 * sin(51 * k);
                        half3 hill = lerp(half3(0.64, 0.69, 0.58), half3(0.22, 0.345, 0.28), 0.35 * j);
                        sky = lerp(hill, sky, smoothstep(ridge - 0.004, ridge + 0.004, ray.y));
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
                    return half4(Haze(Foliage(i), i.world) * _Brightness, 1);
                #elif defined(_SURFACE_BRANCHES)
                    return half4(LampColor(i.color.rgb + half3(0.012, 0.008, 0.01)) * _Brightness, 1);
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
            #pragma vertex vert
            #pragma fragment fragNormals
            #pragma shader_feature_local _ _SURFACE_LEAVES _SURFACE_SKY

            float _InkClassDraw;

            half4 fragNormals(v2f i, float facing : VFACE) : SV_Target
            {
                half3 normal = normalize(mul((float3x3)UNITY_MATRIX_V, i.normal));

                #if defined(_SURFACE_LEAVES)
                    SampleFoliage(i.uv.xy);

                    return EncodeRoomInk(normal, i.uv.x < -1.5 ? 5 : 7);
                #else
                    return EncodeRoomInk(normal * (facing > 0 ? 1 : -1), _InkClassDraw);
                #endif
            }
            ENDCG
        }
    }
}
