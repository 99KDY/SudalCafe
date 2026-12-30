Shader "Hidden/SudalCafe/Crema Current"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off

            CGPROGRAM
            #pragma target 3.5
            #pragma multi_compile __ SUDAL_CUP_WAKE
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CremaCommon.cginc"

            #if defined(SUDAL_CUP_WAKE)
            float3 _CupWake;
            static const float WAKE_WIDTH = 0.69;
            static const float WAKE_TIME = 0.261;
            static const float WAKE_START = 0.095;
            static const float WAKE_END = 0.12;
            static const float SPLASH_RADIUS = 1.43;
            static const float SPLASH_INSET = 0.128;
            static const float SPLASH_DRIFT = 0.19;
            static const float SPLASH_STRETCH = 0.085;
            static const float SPLASH_SPEED = 6.0;

            struct v2f_wake
            {
                float4 pos : SV_POSITION;
                half2 uv : TEXCOORD0;
                float4 bounds : TEXCOORD1;
            };

            v2f_wake vert(appdata_img v)
            {
                v2f_wake o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                float2 low = CREMA_HALF;
                float2 high = -low;

                for (int i = 0; i < CREMA_COUNT; i++)
                {
                    float4 timing = _CremaTimes[i];
                    float age = _CremaClock.x - timing.y;

                    if (age >= _CupWake.z) break;

                    if (timing.z < 0.001) continue;

                    float4 run = _CremaRuns[i];
                    float2 dir = (run.zw - run.xy) / timing.z;
                    float speed = timing.z / max(0.001, timing.y - timing.x);

                    if (age < WAKE_TIME)
                    {
                        float head = speed * (_CremaClock.x - timing.x);
                        float tail = head - max(0.001, speed * WAKE_TIME);
                        float2 begin = run.xy + dir * max(-WAKE_START, tail);
                        float2 end = run.zw + dir * WAKE_END;
                        float2 side = abs(Perpendicular(dir)) * WAKE_WIDTH;
                        low = min(low, min(begin, end) - side);
                        high = max(high, max(begin, end) + side);
                    }

                    if (timing.w == 0 && _CremaClock.x - timing.x < _CupWake.z)
                    {
                        low = min(low, run.xy - SPLASH_RADIUS / (1 - SPLASH_STRETCH));
                        high = max(high, run.xy + SPLASH_RADIUS / (1 - SPLASH_STRETCH));
                    }

                    if (i == 0 && _CremaCup.z > 0) continue;

                    float slide = SPLASH_DRIFT * age * speed / SPLASH_SPEED;
                    float extent = (SPLASH_RADIUS + slide) / (1 - SPLASH_STRETCH) + SPLASH_INSET;
                    low = min(low, run.zw - extent);
                    high = max(high, run.zw + extent);
                }

                o.bounds = float4(low - 0.005, high + 0.005);

                return o;
            }

            void Swirl(float2 p, float2 drift, float4 run, float4 timing, float travel, inout float4 flow)
            {
                float2 dir = (run.zw - run.xy) / timing.z;
                float2 side = Perpendicular(dir);
                float2 local = p - run.xy;
                float along = dot(local, dir);
                float y = dot(local, side);
                float elapsed = _CremaClock.x - timing.x;
                float speed = timing.z / max(0.001, timing.y - timing.x);
                float behind = speed * elapsed - along;

                UNITY_BRANCH
                if (along < -WAKE_START || along > timing.z + WAKE_END
                    || behind < -0.23 || behind > 2.82 || abs(y) > WAKE_WIDTH)
                {
                    return;
                }

                float life = max(0.0, behind) / max(0.001, speed * WAKE_TIME);

                UNITY_BRANCH
                if (life >= 1.0) return;

                float weight = smoothstep(-0.09, 0.11, along);
                weight *= 1.0 - smoothstep(-0.019, WAKE_END, along - timing.z);
                weight *= smoothstep(0.0, 0.032, elapsed) * (1.0 - smoothstep(0.135, 1.0, life));
                float phase = 12.1 * (travel + along) + 3.74 * life + drift.y;
                float flick = 0.5 + 0.5 * cos(phase);
                float jitter = 0.75 * dot(drift, side) + 0.2 * sin(6.8 * along + 1.34 * life + 1.6 * drift.y);
                float offset = y + jitter * (0.013 + 0.067 * life * life);
                float spread = 0.129 * sqrt(life) + 0.043 * life + 0.035 * life * flick;
                float width = 0.166 + clamp(0.182 * speed, 0.76, 1.31) * spread * 0.795;
                width += 0.043 * sin(7.35 * life + sign(offset) * 0.81) * sin(UNITY_PI * life);
                float d = length(float2(min(0.0, behind), offset)) - width;
                half crest = Falloff(d / (0.026 + 0.012 * flick + 0.015 * life));
                half inner = Falloff((d + 0.042) / (0.048 + 0.031 * life));
                half outer = Falloff((d - 0.046 - 0.016 * flick) / 0.012);
                float2 normal = normalize(side * offset + dir * max(0.001, -behind));
                flow.xy += weight * normal * (0.112 * crest - 0.069 * inner + 0.031 * outer);
                half band = weight * smoothstep(-0.075, 0.064, behind) * (crest + 0.27 * outer + 0.217 * inner);
                flow.zw += offset < 0.0 ? half2(0, band) : half2(band, 0);
            }

            void Splash(float2 p, float2 drift, float2 contact, float2 velocity, float age, float power,
                inout float4 flow)
            {
                if (age >= _CupWake.z || age <= 0.0) return;

                float2 axis = BankNormal(contact);
                float2 side = -Perpendicular(axis);
                float slide = dot(velocity, side) / SPLASH_SPEED;
                float inset = SPLASH_INSET * step(0.001, dot(velocity, velocity));
                inset -= 0.108 * step(0.025, abs(dot(velocity, axis)));
                float2 v = p - contact + inset * axis;
                v -= side * (SPLASH_DRIFT * age * slide + SPLASH_STRETCH * dot(v, side));
                float r = length(v);

                UNITY_BRANCH
                if (r < 0.004 || r > SPLASH_RADIUS) return;

                float2 n = v / r;
                float fan = abs(dot(n, side));
                float arc = 0.39 + 0.61 * smoothstep(0.06, 0.67, fan);
                float life = power * smoothstep(0.0, 0.03, age) * (1.0 - smoothstep(0.055, _CupWake.z, age));
                float roll = r - 0.165 - 1.61 * age + 0.117 * dot(drift, n);
                roll += 0.011 * sin(9.0 * fan - 4.76 * age + 2.8 * slide);
                half rim = Falloff(roll / (0.022 + 0.045 * age));
                half lip = Falloff((roll + 0.112) / (0.022 + 0.042 * age));
                half bore = Falloff((roll + 0.052) / 0.068);
                half tap = Falloff((roll - 0.062) / (0.092 + 0.11 * age)) * (1.0 - smoothstep(0.05, 0.34, age));
                flow.xy += life * n * (0.114 * rim - 0.077 * bore + 0.044 * lip + 0.023 * tap);
                half light = life * arc * (0.7 + 0.3 * dot(n, axis));
                flow.zw += light * (0.72 * rim + 0.1 * bore + 0.351 * lip + 0.132 * tap) * half2(0.78, 0.89);
            }

            half4 frag(v2f_wake input) : SV_Target
            {
                float2 p = (input.uv * 2.0 - 1.0) * CREMA_HALF;

                UNITY_BRANCH
                if (any(p < input.bounds.xy) || any(p > input.bounds.zw)) return 0;

                float t = _CremaClock.x;
                float2 drift = float2(0.023 * sin(15.0 * p.y + 3.0 * t), 0.024 * cos(16.0 * p.x - 3.8 * t));
                float4 flow = 0;
                float travel = _CupWake.x;
                float power = 0.65 + 0.35 * _CupWake.y;

                for (int i = 0; i < CREMA_COUNT; i++)
                {
                    float4 timing = _CremaTimes[i];

                    if (t - timing.y >= _CupWake.z) break;

                    if (i > 0) travel -= timing.z;

                    if (timing.z < 0.001) continue;

                    float4 run = _CremaRuns[i];

                    if (t - timing.y < WAKE_TIME) Swirl(p, drift, run, timing, travel, flow);

                    if (timing.w == 0) Splash(p, drift, run.xy, 0, t - timing.x, power * 0.49, flow);

                    if (i == 0 && _CremaCup.z > 0) continue;

                    float2 velocity = (run.zw - run.xy) / max(0.001, timing.y - timing.x);
                    Splash(p, drift, run.zw, velocity, t - timing.y, i == 0 ? power * 0.52 : power, flow);
                }

                return flow;
            }
            #else
            v2f_img vert(appdata_img v)
            {
                return vert_img(v);
            }

            void Pulse(float2 d, float radius, half strength, half width, inout float4 flow)
            {
                float r = length(d);
                float x = (r - radius) / width;
                half crest = Falloff(x);
                half base = Falloff(x + 1.5);
                float slope = x * crest - 0.35 * (x + 1.5) * base;
                flow.xy += d * (slope * strength * 0.55 / max(0.001, r));
                flow.z += strength * (crest * 0.65 + 0.18 * base);
                flow.w += strength * (Falloff(x * 0.36) + 0.42 * base);
            }

            void Trail(int i, float2 p, half3 noise, half2 chop, inout float4 flow)
            {
                float4 run = _CremaRuns[i];
                float4 timing = _CremaTimes[i];
                float age = _CremaClock.x - timing.x;
                float2 q = p - run.xy;

                if (age < 1.22)
                {
                    half beat = 1.0 - smoothstep(0.0, 1.22, age);
                    float radius = age * 1.79 + 0.128;
                    Pulse(q + noise.xy * 0.034, radius, beat, 0.05 + age * 0.064, flow);
                    Pulse(q + noise.xy * 0.034, radius - 0.14, beat * 0.56, 0.032 + age * 0.038, flow);
                }

                float span = timing.z;
                float duration = timing.y - timing.x;

                if (age - duration > 0.96) return;

                float2 along = (run.zw - run.xy) / max(0.002, span);
                float2 side = Perpendicular(along);
                float distanceAlong = dot(q, along);
                float life = age - duration * saturate(distanceAlong / max(0.002, span));

                if (distanceAlong < -0.095 || distanceAlong > span + 0.115 || life > 0.96) return;

                half fade = (1.0 - smoothstep(0.04, 0.96, life)) * smoothstep(-0.026, 0.031, life);
                fade *= smoothstep(-0.095, 0.068, distanceAlong)
                    * (1.0 - smoothstep(span - 0.068, span + 0.115, distanceAlong));
                float across = dot(q, side) + 0.022 * noise.z + 0.013 * chop.x;
                float pace = clamp(span / max(0.001, duration) * 0.183, 0.682, 1.483);
                float offset = 0.159 + life * (0.81 - 0.25 * life) * pace + 0.024 * noise.x + 0.008 * chop.y;
                float k = (abs(across) - offset) / (0.043 + 0.052 * life);
                half crest = Falloff(k);
                half trough = Falloff(k + 1.13);
                half center = Falloff(across * 5.9);
                fade *= pace * (0.934 + 0.056 * min(4.0, timing.w));
                float ridge = 0.265 * crest - 0.202 * trough + 0.055 * sin(k * 3.0) * Falloff(k * 0.37);
                flow.xy += fade * side * sign(across) * ridge;
                flow.w += fade * (0.52 * center + 0.56 * Falloff(k * 0.51) + 0.31 * trough);
                half wake = fade * (0.83 * crest + 0.4 * Falloff(1.7 * (k + 2.28)) + 0.095 * center);
                flow.z = max(wake, lerp(flow.z, max(wake, flow.z * 0.24), smoothstep(0.14, 0.42, fade)
                    * Falloff(across * 0.92)));
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 p = (input.uv * 2.0 - 1.0) * CREMA_HALF;
                float t = CREMA_TIME;
                float2 uv = p * float2(0.38, 0.35);
                half3 f = tex2D(_CremaGrain, uv * 0.45 + t * float2(0.019, 0.026)).rgb - 0.5;
                half2 chop = tex2D(_CremaGrain, uv * 1.86 + f.rg * 0.23 - t * float2(0.109, 0.018)).rg - 0.5;
                float2 ps = p + f.xy * 0.034 + chop * 0.008;
                float2 v = ps / max(0.01, length(ps));
                float bank = CREMA_HALF - max(abs(ps.x), abs(ps.y));
                float phase = t * 2.79 + 2.94 * bank + 1.47 * v.x * v.y;
                float force = dot(float2(v.x * v.x - v.y * v.y, 2.0 * v.x * v.y), float2(cos(phase), sin(phase)));
                float4 flow = 0;
                flow.xy = 0.179 * Falloff((bank - 0.146) * 5.42) * force * (Perpendicular(v) + v * 0.43);
                float2 sun = normalize(float2(0.65, 1.0));
                float tide = dot(ps, sun) * 8.0 - t * 0.87 * 2.36 + 1.02 * f.z;
                flow.xy += sun * (0.042 * sin(tide) + 0.018 * sin(1.74 * tide)) + 0.028 * f.yz;
                float wall = CREMA_HALF - max(abs(p.x), abs(p.y));
                flow.z = 0.38 * Falloff((wall - 0.033 - 0.012 * f.y) * 65.0) + 0.43 * Falloff(wall * 41.0);
                flow.w = 0.35 * exp(-wall * 8.0) + 0.18 * smoothstep(0.65, 1.0, sin(tide));

                if (_CremaClock.x < 1.45)
                {
                    float2 here = ps - _CremaDrop;
                    float age = t - 1.975;

                    if (age < 0.74)
                    {
                        Pulse(here, 0.15 + age * 6.24, 0.83 * (1.0 - smoothstep(0.36, 0.72, age)), 0.128, flow);
                        Pulse(here, 0.06 + age * 5.84, 0.46 * (1.0 - smoothstep(0.39, 0.74, age)), 0.081, flow);
                    }

                    float front = (t - 1.841) * 2.92;
                    Pulse(here, front, 0.88, 0.102, flow);
                    Pulse(here, front - 0.29, 0.47, 0.086, flow);
                }

                if (_CremaCup.z > 0)
                {
                    float2 q = ps - _CremaCup.xy;
                    float radius = length(q);
                    float radial = radius - 0.178;
                    flow.xy += 0.17 * _CremaCup.z * q * Falloff(radial * 24.0) / max(radius, 0.01);
                    flow.z += _CremaCup.z * 0.93 * Falloff(radial * 52.0);
                    flow.w += _CremaCup.z * exp(-abs(radial) * 9.0);
                }

                for (int i = 0; i < CREMA_COUNT; i++)
                {
                    Trail(i, p, f, chop, flow);
                }

                return flow * (0.52 * _CremaClock.y);
            }
            #endif
            ENDCG
        }
    }
}
