Shader "SudalCafe/RoastHouse/Crema Wave"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "CremaCommon.cginc"

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 pool : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            v2f vert(appdata_base input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                float2 local = mul(unity_ObjectToWorld, input.vertex).xz - _CremaPool.xy;
                output.pool = local * float2(1, -1) / _CremaPool.z;
                output.uv = input.texcoord.xy;

                return output;
            }

            half4 frag(v2f input) : SV_Target
            {
                float2 p = input.pool;
                float2 distance = abs(p) - CREMA_HALF;
                float bank = max(distance.x, distance.y);
                clip(bank - 0.003);
                bank = length(max(distance, 0.0));
                float t = CREMA_TIME;
                half2 tilt = tex2D(_CremaGrain, p * 0.247 + float2(0.012, -0.019) * t).gb - 0.5;
                float2 mirror = clamp(p, -CREMA_HALF, CREMA_HALF) * 2.0 - p;
                half3 tile = LightTile(mirror, 0.039 * tilt);
                half3 eddy = RippleFan(mirror, t, tilt);
                half inside = exp(-bank * 3.84);
                half lean = 0.5 + 0.5 * sin(0.815 * t - 2.53 * p.x + 0.93 * p.y);
                half pane = SunWindow(p, t);
                float swept = dot(p, float2(0.765, 0.644)) + 0.14 * bank + 0.062 * tilt.x;
                half trace = Falloff(3.08 * sin(1.53 * swept + 0.72 * t));
                half shine = Falloff(9.0 * sin(swept * 1.973 - 1.894 * t));
                half warm = Temperature(p, t);
                half3 hue = lerp(half3(0.109, 0.718, 1.006), half3(1.308, 0.417, 0.072), warm);
                half rim = 0.236 + 0.407 * trace + 0.221 * lean + 0.164 * eddy.y + 0.358 * eddy.x;
                half edge = exp(-bank * 10.0);
                half reflectance = 0.32 * inside + 0.36 * edge + 0.363 * exp(-bank * 49.0);
                half glaze = (0.127 + 0.147 * lean) * (0.78 + 0.48 * eddy.z);
                half grain = tex2D(_CremaGrain, p * float2(0.477, 3.1) + 0.08 * tilt).g;
                half porous = (0.59 + 0.36 * grain) * (0.388 + 0.612 * inside);
                half caustic = 0.51 * (tile.x + 0.55 * tile.y) + 0.26 * tile.z;
                half3 wet = lerp(hue, CREAM, 0.22) * (0.18 + 1.5 * caustic + 0.19 * trace);
                half3 light = hue * rim * reflectance + wet * glaze * porous * (0.51 + 0.27 * lean + 0.22 * pane);
                half beat = 0.84 * Arrival(p) + 0.41 * _CremaCup.z * Falloff(length(p - _CremaCup.xy) * 2.1);

                if (CREMA_COUNT > 0)
                {
                    beat += Impact(length(p - _CremaRuns[0].xy), _CremaClock.x - _CremaTimes[0].x);
                }

                light += lerp(CREAM, hue, 0.45) * (0.066 * shine + 0.073 * trace) * edge;
                light += lerp(hue, CREAM, 0.26) * beat * (0.14 + 0.18 * caustic) * (0.625 + 0.573 * inside);
                half shade = 1.0 - lerp(0.51, 0.59, warm) * (1.0 - 0.29 * inside);
                float2 margin = min(input.uv, 1.0 - input.uv);
                half strength = _CremaClock.y * smoothstep(0.0, 0.009, min(margin.x, margin.y));

                return half4(light, shade) * strength;
            }
            ENDCG
        }
    }
}
