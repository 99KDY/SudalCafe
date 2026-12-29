Shader "SudalCafe/RoastHouse/Autumn Breeze"
{
    Properties
    {
        _Glow ("Lamp Glow", Range(0, 2)) = 1
        _Speed ("Speed", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }

        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _RoomEvening;
            float3 _RoomTram;
            float _Glow;
            float _Speed;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 corner : TEXCOORD0;
                float4 seed : TEXCOORD1;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                half4 tint : COLOR0;
                float2 uv : TEXCOORD0;
                float kind : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 r = v.seed.xyz;
                float kind = v.seed.w;
                float t = _Time.y * _Speed;
                float radius;
                float2 corner = v.corner;

                if (kind > 6.5)
                {
                    float phase = r.x + t * (.48 + r.z * .42);
                    float life = smoothstep(.24, .98, sin(7 * r.x + phase * 1.55));
                    radius = (.135 + .192 * r.y) * step(.001, life);

                    UNITY_BRANCH
                    if (radius > 0)
                    {
                        world += float3(-.28 * sin(phase), .123 * cos(1.87 * phase) + .034 * sin(phase * 4),
                            .224 * cos(.9 * phase)) * 1.0675;
                    }

                    o.tint = half4(1, .79, .204, .79 * life * _RoomEvening);
                }

                else if (kind > 4.5)
                {
                    if (kind > 5.5) world += _RoomTram;

                    world += normalize(_WorldSpaceCameraPos - world) * r.z;
                    radius = r.x;
                    o.tint = half4(1, .422, .096, r.y * _RoomEvening);
                }

                else if (kind < 1.5)
                {
                    radius = kind < 0.5 ? 0.106 : 0.6;
                    world += UNITY_MATRIX_V[2].xyz * (kind < 0.5 ? 0.035 : 0.16);
                    o.tint = half4(1, 0.58, 0.2, _Glow * (kind < 0.5 ? 0.44 : 0.48));
                }

                else if (kind < 3.5)
                {
                    bool riverside = kind < 2.5;
                    float cycle = frac(t * (riverside ? 0.057 + 0.042 * r.x : 0.088 + 0.037 * r.x) + r.y);
                    float phase = t * (1.31 + r.z) + r.x * (riverside ? 44 : 39);
                    float3 offset;

                    UNITY_BRANCH
                    if (riverside)
                    {
                        float phaseSin, phaseCos;
                        sincos(phase, phaseSin, phaseCos);
                        offset.x = -0.39 * phaseCos;
                        offset.y = -4.5 * cycle + 0.08 * sin(1.37 * phase);
                        offset.z = 1.92 * cycle + 0.27 * phaseSin;
                    }

                    else
                    {
                        float drift = cycle * 0.77 + 0.35 * sin(phase);
                        offset = r.x >= 0.36 && r.x < 0.68 ? float3(0, 0, drift) : float3(-drift, 0, 0);
                        offset.y = -cycle * 4.12 + 0.1 * cos(phase * 1.35);
                    }

                    world += offset * 1.0675;
                    radius = riverside ? 0.039 * (0.45 + 0.51 * r.z) : 0.045 * (0.45 + 0.49 * r.y);
                    float angle = phase + 0.6 * cos(0.81 * phase);
                    float sine, cosine;
                    sincos(angle, sine, cosine);
                    corner.y /= 1.23 + 1.47 * abs(sine);
                    corner = mul(float2x2(cosine, -sine, sine, cosine), corner);
                    half3 leaf = lerp(half3(0.97, 0.235, 0.049), half3(1.42, 0.81, 0.17), r.z);
                    o.tint = half4(leaf, 0.85 * smoothstep(0, 0.18, cycle) * (1 - smoothstep(0.79, 1, cycle)));
                }

                else
                {
                    float cycle = frac(0.165 * t + r.y);
                    float drift = 1.67 * cycle * cycle + 0.157 * cycle * sin(12 * cycle + t);
                    world += float3(-drift, 2.26 * cycle, 0.138 * drift);
                    radius = 0.324 * (0.33 + 1.76 * cycle);
                    o.tint = half4(1.18, 1.07, 0.97, 0.24 * smoothstep(0, 0.13, cycle) * pow(1 - cycle, 1.45));
                }

                world += radius * (UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y);
                o.position = UnityWorldToClipPos(world);
                o.uv = v.corner;
                o.kind = kind;

                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float distanceSquared = dot(i.uv, i.uv);
                float d = sqrt(distanceSquared);

                if (i.kind > 4.5)
                {
                    half falloff;

                    UNITY_BRANCH
                    if (i.kind > 6.5)
                    {
                        falloff = .51 * exp2(-7.36 * d) + 3.4 * (1 - smoothstep(.024, .102, d));
                    }

                    else
                    {
                        falloff = exp2(-8.08 * d) + .45 * exp2(-25.97 * distanceSquared)
                            + .15 * exp2(-8.66 * distanceSquared);
                    }

                    return half4(i.tint.rgb * (i.tint.a * falloff), 0);
                }

                if (i.kind < 1.5)
                {
                    float falloff = saturate(1 - d);
                    half light = falloff * falloff * falloff * i.tint.a;

                    return half4(i.tint.rgb * light, 0);
                }

                half alpha = i.tint.a * (1 - smoothstep(i.kind > 3.5 ? 0.1 : 0.55, 1, d));

                return half4(i.tint.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
