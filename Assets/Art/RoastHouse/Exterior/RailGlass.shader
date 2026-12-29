Shader "SudalCafe/RoastHouse/Rail Glass"
{
    Properties
    {
        [NoScaleOffset] _Environment ("Environment", Cube) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-5" }

        Pass
        {
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _RoomEvening;
            samplerCUBE _Environment;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.position = UnityWorldToClipPos(o.world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;

                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 eye = normalize(_WorldSpaceCameraPos - i.world);
                float3 normal = normalize(i.normal);
                float3 ray = reflect(-eye, normal);
                float rim = 1 - saturate(dot(normal, eye));
                float fresnel = rim * rim * rim * rim * rim;
                float2 edge = min(i.uv, 1 - i.uv);
                float seal = 1 - smoothstep(0.001, 0.046, min(edge.x, edge.y));
                float slope = dot(ray.xz, float2(-normal.z, normal.x)) - ray.y * 0.52;
                float band = min(abs(slope - 0.38), abs(slope + 0.23));
                float width = max(fwidth(slope), 0.001);
                half gleam = 1 - smoothstep(0.02, 0.041 + width, band);
                gleam += 0.63 * (1 - smoothstep(0.003, 0.008 + width, abs(band - 0.059)));
                gleam *= smoothstep(-0.18, 0.14, ray.y) * 0.5 + 0.45;
                half3 view = texCUBEbias(_Environment, float4(ray, -0.4)).rgb;
                half3 sky = lerp(half3(0.072, 0.132, 0.133), half3(0.58, 0.85, 0.9), smoothstep(-0.19, 0.48, ray.y));
                half3 reflection = view * 0.84 + sky * 0.34 + half3(0.46, 0.55, 0.59) * gleam;
                half light = smoothstep(-0.18, 0.32, ray.y);
                half3 night = half3(.089, .18, .379) * (.31 + .87 * light) + half3(.094, .18, .25) * gleam;
                reflection = lerp(reflection, night + view * .09, _RoomEvening);
                half alpha = 0.135 + 0.15 * light + 0.56 * fresnel + 0.092 * seal + 0.11 * gleam;

                return half4(reflection * (1 - 0.72 * seal), min(alpha, 0.84));
            }
            ENDCG
        }
    }
}
