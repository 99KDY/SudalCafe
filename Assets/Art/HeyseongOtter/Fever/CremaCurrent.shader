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
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CremaCommon.cginc"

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
                    Pulse(here, 0.15 + age * 6.24, 0.83 * (1.0 - smoothstep(0.36, 0.72, age)), 0.128, flow);
                    Pulse(here, 0.06 + age * 5.84, 0.46 * (1.0 - smoothstep(0.39, 0.74, age)), 0.081, flow);
                    float front = (t - 1.841) * 2.92;
                    Pulse(here, front, 0.88, 0.102, flow);
                    Pulse(here, front - 0.29, 0.47, 0.086, flow);
                }

                float2 q = ps - _CremaCup.xy;
                float radius = length(q);
                float radial = radius - 0.178;
                flow.xy += 0.17 * _CremaCup.z * q * Falloff(radial * 24.0) / max(radius, 0.01);
                flow.z += _CremaCup.z * 0.93 * Falloff(radial * 52.0);
                flow.w += _CremaCup.z * exp(-abs(radial) * 9.0);

                for (int i = 0; i < CREMA_COUNT; i++)
                {
                    Trail(i, p, f, chop, flow);
                }

                return flow * (0.52 * _CremaClock.y);
            }
            ENDCG
        }
    }
}
