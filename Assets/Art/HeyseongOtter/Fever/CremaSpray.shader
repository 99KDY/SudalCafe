Shader "Hidden/SudalCafe/Crema Spray"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Off
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "CremaCommon.cginc"

            float4 _DropMotion[24];
            float4 _DropShape[24];

            struct v2f
            {
                float4 position : SV_POSITION;
                float4 glaze : TEXCOORD0;
                float4 plane : TEXCOORD1;
                half2 kind : TEXCOORD2;
            };

            float2 BankNormal(float2 p)
            {
                return abs(p.x) > abs(p.y) ? float2(-sign(p.x), 0) : float2(0, -sign(p.y));
            }

            v2f Drop(int index, bool ambient, float2 uv, float4 run, float4 timing)
            {
                v2f output = (v2f)0;
                int hit = ambient ? 0 : (int)timing.w;

                if (hit > 0 && index >= 15) return output;

                int id = (index + 5 * hit) % 24;
                float4 motion = _DropMotion[id];
                float3 shape = _DropShape[id].xyz;
                float side = (index % 2 == 0) ? 1.0 : -1.0;
                float2 p, dir;
                float lift, radius, stretch;

                if (ambient)
                {
                    float phase = frac(CREMA_TIME * 0.716 + shape.y / 6.283);
                    float angle = (index + 0.16 * phase) * UNITY_PI / 6.0;
                    dir = float2(cos(angle), sin(angle));
                    p = dir * ((CREMA_HALF - 0.066 - 0.056 * phase) / max(abs(dir.x), abs(dir.y)));
                    float height = sin(UNITY_PI * phase);
                    lift = height * (0.043 + 0.193 * motion.z);
                    radius = (0.005 + 0.007 * motion.z + 0.005 * (index % 2)) * height;
                    stretch = 1.1;
                }

                else
                {
                    float age = _CremaClock.x - timing.x - motion.x;
                    float life = motion.w / 4.905;

                    if (age <= 0 || age >= life) return output;

                    float2 heading = (run.zw - run.xy) / max(0.001, timing.z);
                    float2 normal = hit == 0 ? heading : BankNormal(run.xy);
                    float angle = hit == 0 ? side * (0.64 + 0.19 * (index % 4) + motion.z)
                        : side * (0.59 + 0.14 * (index % 5) + motion.z) + 0.14 * dot(heading, Perpendicular(normal));
                    dir = normal * cos(angle) + Perpendicular(normal) * sin(angle);
                    float2 limit = (CREMA_HALF - 0.065 - sign(dir) * run.xy) / max(0.001, abs(dir));
                    float reach = min(limit.x, limit.y);

                    if (reach < 0.25) return output;

                    float origin = hit == 0 ? 0.165 : 0.085;
                    float velocity = clamp(0.184 * timing.z / max(0.001, timing.y - timing.x), 0.77, 1.29);
                    float speed = min(motion.y * velocity, (reach - origin) / life);
                    p = run.xy + dir * (origin + speed * age);
                    float f = age / life;
                    lift = age * (motion.w - 4.905 * age);
                    float vertical = motion.w - 9.81 * age;
                    radius = shape.x * velocity * 0.821 * smoothstep(0, 0.025, age) * (1.0 - smoothstep(0.75, 1.0, f));
                    stretch = 1.4 * (1.0 + shape.z * (1.0 - smoothstep(0.03, 0.46, f))
                        + 0.23 * f + 0.09 * sin(shape.y + f * 11.0));
                    radius *= pow(stretch, -0.33333);
                    stretch = sqrt(1.0 + (stretch * stretch - 1.0) * speed * speed
                        / max(0.0001, speed * speed + vertical * vertical));
                }

                p += (uv.x * stretch * dir + uv.y * Perpendicular(dir)) * radius;
                output.position = UnityObjectToClipPos(float4(p.x, lift + 0.013, -p.y, 1));
                output.plane = float4(p, dir);
                output.glaze = float4(uv, 0, 1);
                output.kind = half2(0, 1);

                return output;
            }

            v2f vert(appdata_base input)
            {
                v2f output = (v2f)0;
                int i = (int)input.vertex.x;
                int kind = (int)input.vertex.y;
                float flank = input.vertex.z;
                float2 uv = input.texcoord.xy;

                if (kind == 5) return Drop((int)flank, true, uv * 2.0 - 1.0, 0, 0);

                if (i >= CREMA_COUNT) return output;

                float4 run = _CremaRuns[i];
                float4 timing = _CremaTimes[i];
                float age = _CremaClock.x - timing.x;
                float duration = timing.y - timing.x;

                if (age <= 0 || timing.z < 0.001 || duration < 0.001) return output;

                if (kind == 4) return Drop((int)flank, false, uv * 2.0 - 1.0, run, timing);

                float u = uv.x;
                float v = uv.y * 2.0 - 1.0;
                float fine = kind % 2;
                float seed = 1.37 * flank + timing.w * 2.12 + fine * 0.49;
                float2 d = (run.zw - run.xy) / timing.z;
                float2 p, axis;
                float s, phase, lift, fade;

                if (kind < 2)
                {
                    const float TRAIL_LIFETIME = 0.232;

                    if (age >= duration + TRAIL_LIFETIME) return output;

                    float speed = timing.z / duration;
                    float elapsed = lerp(max(0, age - duration), min(age, TRAIL_LIFETIME), u);
                    float along = (age - elapsed) * speed;
                    s = saturate(elapsed / TRAIL_LIFETIME);
                    float root = smoothstep(0, 0.068, s);
                    float ends = smoothstep(0, 0.185, along);

                    if (i > 0 || _CremaCup.z == 0) ends *= smoothstep(-0.04, 0.118, timing.z - along);

                    float weight = pow(1.0 - s, 0.84) * root * ends;
                    phase = seed + along * 7.8 - CREMA_TIME * 5.9 + s * 2.45;
                    float roll = 0.5 + 0.5 * cos(phase + 0.7 * sin(phase * 0.57 + s * 5.0));
                    float fold = roll * roll;
                    float radius = 0.134 + 0.15 * sqrt(s) + 0.113 * s + (0.028 + 0.065 * fold) * sin(UNITY_PI * s);
                    float width = (0.089 + 0.044 * fold) * (1.0 + 0.14 * _CremaClock.w);
                    float sweep = 0.14 * (1.0 - smoothstep(0, 0.153, s));

                    if (fine > 0)
                    {
                        radius += (0.053 + 0.074 * sin(4.5 * s + seed) + 0.046 * s) * root;
                        width = 0.024 * (0.82 + 0.28 * roll);
                        sweep -= 0.19 * s;
                        weight *= smoothstep(0.024, 0.18, s) * (1.0 - smoothstep(0.64, 0.99, s));
                    }

                    float motion = clamp(speed * 0.182, 0.76, 1.31);
                    radius = lerp(0.148, radius, 0.538 * motion);
                    axis = Perpendicular(d) * flank;
                    p = run.xy + d * (along + sweep * 0.48 - v * weight * 0.048);
                    p += axis * (radius + v * width * weight * 0.604 * motion);
                    lift = (0.033 + 0.061 * fold + 0.039 * (1.0 - v * v)) * weight;
                    fade = ends * root * (1.0 - smoothstep(0.43, 1.0, s)) * (1.0 - 0.21 * fine);
                }

                else
                {
                    float f = (age - duration - fine * 0.048) / (0.321 + 0.026 * flank - 0.034 * fine);

                    if (f <= 0 || f >= 1) return output;

                    float2 normal = BankNormal(run.zw);
                    float2 side = Perpendicular(normal) * flank;
                    float reach = f * (2.0 - f);
                    float energy = 0.57 + 0.11 * dot(d, side) + 0.136 * fine;
                    s = u;
                    phase = seed + u * 6.7 - f * 4.0;
                    float petal = pow(saturate(sin(UNITY_PI * u)), 0.78);
                    float turn = 1.26 * u + 0.32 + 0.19 * reach + fine * 0.32 + 0.058 * sin(seed);
                    axis = normal * cos(turn) + side * sin(turn);
                    float2 tangent = side * cos(turn) - normal * sin(turn);
                    float ripple = 0.5 + 0.5 * sin(phase * 2.23);
                    float radius = (0.136 + reach * energy * 0.82) * (0.56 + 0.45 * u) + 0.035 * ripple * petal;
                    float width = lerp(0.083, 0.025, fine) * petal * (1.0 - f * 0.7) * (0.84 + 0.41 * ripple);
                    p = run.zw - normal * 0.108 + axis * (radius + width * v) - tangent * v * width * 0.62;
                    lift = 4.0 * f * (1.0 - f) * petal * (0.095 + 0.14 * u + 0.038 * ripple - 0.035 * v * v);
                    fade = smoothstep(0, 0.081, f) * (1.0 - smoothstep(0.32, 0.98, f));
                }

                output.position = UnityObjectToClipPos(float4(p.x, lift + 0.009, -p.y, 1));
                output.plane = float4(p, axis);
                output.glaze = float4(s, v, phase, fade);
                output.kind = half2(fine, 0);

                return output;
            }

            half4 Glass(float2 uv, float2 dir)
            {
                clip(1.0 - dot(uv, uv));
                float2 n = dir * uv.x + Perpendicular(dir) * uv.y;
                float2 q = float2(0.84 * n.x - 0.54 * n.y, -0.54 * n.x - 0.84 * n.y);
                half rim = smoothstep(0.79, 0.98, dot(q, q));
                half pool = smoothstep(0.22, 0.7, -q.y) * (1.0 - rim);
                half glow = 1.0 - smoothstep(0.9, 1.08, length((q - float2(-0.06, 0.58)) * float2(2.8, 6.0)));
                glow += 1.0 - smoothstep(0.075, 0.124, length(q - float2(0.46, 0.36)));
                half curl = (1.0 - smoothstep(0.038, 0.112, abs(length(q + 0.08) - 0.72)))
                    * smoothstep(0.28, 0.61, -q.y);
                half3 color = lerp(half3(0.018, 0.38, 0.42), half3(0.016, 0.17, 0.238), smoothstep(0.08, 0.51, q.y));
                color = lerp(color, half3(1, 0.565, 0.188), pool);
                color = lerp(color, half3(0.008, 0.085, 0.098), rim);
                color += half3(0.62, 0.81, 0.79) * curl + half3(1.23, 1.38, 1.30) * glow;
                half alpha = 0.28 + 0.29 * abs(q.y) + 0.54 * rim + 0.21 * pool + glow + curl;

                return half4(color, saturate(alpha) * _CremaClock.y);
            }

            half Stroke(float x, float width, float aa)
            {
                return 1.0 - smoothstep(max(0, width - aa), width + aa, abs(x));
            }

            half4 frag(v2f input) : SV_Target
            {
                float2 p = input.plane.xy;
                float2 axis = input.plane.zw;
                float rail = CREMA_HALF - max(abs(p.x), abs(p.y));

                if (input.kind.y > 0.5) return Glass(input.glaze.xy, axis);

                float s = input.glaze.x;
                float v = input.glaze.y;
                float phase = input.glaze.z;
                half fine = input.kind.x;
                float gap = distance(p, _CremaCup.xy) + _CremaCup.w;
                half fade = input.glaze.w * _CremaClock.y * smoothstep(0.013, 0.086, rail)
                    * smoothstep(0.174, 0.206, gap);
                float2 uv = float2(0.143 * phase + 0.19 * s, 0.203 * v + 0.021 * CREMA_TIME) * 0.45;
                half2 grain = tex2D(_CremaGrain, uv).rg - 0.5;
                half spark = tex2Dbias(_CremaLight, float4(0.5 + p * float2(1, -1) / (2.0 * CREMA_HALF), 0, 1.4)).r;
                half flame = sin(phase + 2.3 * grain.x + 0.8 * s) + 0.58 * cos(phase * 1.74);
                float x = v - 0.34 - 0.18 * sin(phase * 0.85) - 0.152 * grain.y;
                float aa = clamp(0.58 * fwidth(v), 0.033, 0.35);
                half tip = smoothstep(-0.83, 0.79, flame);
                half silk = Stroke(x, 0.083 + 0.155 * tip + fine * 0.11, aa);
                half glint = Stroke(x + 0.47 + 0.13 * cos(phase), 0.061, aa) * smoothstep(0.04, 0.66, -flame);
                half fleck = Stroke(x - 0.38 + 0.1 * sin(phase * 2.0), 0.074, aa) * smoothstep(0.38, 0.91, flame);
                half edge = Stroke(v, 0.945, aa);
                half2 slope = axis * (1.42 * v + 0.22 * grain.x) + Perpendicular(axis) * (0.14 * flame);
                half3 n = normalize(half3(slope.x, 1.0 - 0.31 * abs(v), slope.y));
                half3 r = reflect(half3(0, -1, 0), n);
                half bend = smoothstep(0.21, 0.75, dot(r, half3(0.551, 0.693, -0.465)));
                half heat = smoothstep(-0.55, 0.55, -p.x + 0.37 * p.y + 0.28 * sin(1.81 * p.y + 0.91 * CREMA_TIME));
                half3 shade = half3(0.054, 0.234, 0.175);
                half3 mint = lerp(half3(0.192, 0.892, 1.044), half3(1.256, 0.531, 0.133), heat);
                half3 sun = lerp(half3(0.692, 1.13, 1.33), half3(1.457, 0.861, 0.321), heat);
                half glass = smoothstep(-0.71, 0.23, v + 0.16 * flame);
                half3 col = lerp(shade, mint, glass * (0.47 + 0.28 * bend + 0.21 * tip));
                col += (0.073 + 0.099 * abs(v)) * (bend + 0.18) * CREAM + 0.104 * mint * smoothstep(0.51, 2.6, spark);
                col = lerp(col, shade, smoothstep(0.52, 0.84, v) * 0.49);
                half shine = silk + glint * 0.76 + fleck * 0.91;
                col += sun * (shine * (0.91 + 0.47 * tip + 0.29 * _CremaClock.w) + 0.32 * glass * glass * fine);
                col += half3(1, 0.95, 0.79) * silk * smoothstep(0.58, 1.13, flame) * 1.82;
                half alpha = 0.47 + glass * 0.17 + shine * 0.49;

                return half4(col, saturate(alpha) * fade * edge * 0.54);
            }
            ENDCG
        }
    }
}
