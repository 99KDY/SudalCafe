Shader "SudalCafe/Heyseong/Cup Surface"
{
    Properties
    {
        [HideInInspector] _LayerCount ("Ingredients", Float) = 0
        [HideInInspector] _SurfaceWaves ("Height and slopes", 2D) = "gray" {}
        [HideInInspector] _RoomLight ("Room reflection", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "BasinWaves.cginc"
            sampler2D _RoomLight;
            float _LayerCount;
            float4 _DrinkDeep, _DrinkShallow, _DrinkState;
            float2 _ImpactDir;
            struct Input
            {
                float4 vertex : POSITION;
                float4 tangent : TANGENT;
                float2 disc : TEXCOORD0;
                float3 up : TEXCOORD1;
                float3 radius : TEXCOORD2;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 disc : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 axisX : TEXCOORD2;
                float3 up : TEXCOORD3;
            };
            float3 cupWave(float2 disc)
            {

                return basinWave((disc * .38 + float2(.71, .29)) / .87, _WaveClock * 30.) *
                       float3(1., 1. / .87, 1. / .87);
            }
            float slosh(float2 disc)
            {
                return sin(11. * _DrinkState.y - 2.7 * dot(disc, _ImpactDir)) * exp(-2.6 * _DrinkState.y);
            }
            Output vert(Input v)
            {
                Output o;
                float height = .076 + .069 * _DrinkState.x;
                float radius = height < .09   ? lerp(.048, .073, (height - .076) / .014)
                               : height < .11 ? lerp(.073, .089, (height - .09) / .02)
                                              : lerp(.089, .094, (height - .11) / .035);
                radius += .0005;
                float relief = (cupWave(v.disc).x * .32 * _DrinkState.w + .026 * slosh(v.disc)) *
                               (1. - smoothstep(.78, 1., length(v.disc)));
                v.vertex.xyz += (radius - .0945) * v.radius + (height - .076 + relief * radius) * v.up;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.disc = v.disc;
                o.axisX = UnityObjectToWorldDir(v.tangent.xyz);
                o.up = UnityObjectToWorldDir(v.up);

                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                clip(_LayerCount - .5);
                float radius = length(i.disc);
                float2 slope = cupWave(i.disc).yz * .52 * _DrinkState.w + _ImpactDir * .24 * slosh(i.disc) +
                               i.disc * (.10 + .26 * pow(radius, 4.));
                float3 axisY = normalize(cross(i.axisX, i.up));
                float3 n = normalize(i.up - i.axisX * slope.x - axisY * slope.y);
                float3 eye =
                    normalize(lerp(_WorldSpaceCameraPos - i.world, UNITY_MATRIX_V[2].xyz, unity_OrthoParams.w));
                float3 ray = reflect(-eye, n);
                float seeRim = smoothstep(.22, 1., saturate(length(i.disc + slope * .11)));
                float3 body = lerp(_DrinkDeep.rgb, _DrinkShallow.rgb, _DrinkState.z * (.08 + .85 * seeRim));
                float2 uv = float2(atan2(-ray.z, ray.x) / 6.283185 + .5, 1. - acos(clamp(ray.y, -1., 1.)) / 3.141593);

                float3 probe = tex2Dbias(_RoomLight, float4(uv, 0, 2.)).rgb;
                float fresnel = .028 + .38 * pow(1. - saturate(dot(n, eye)), 4.);
                float3 color = lerp(body, 4. * probe * probe, fresnel);
                float2 light = float2(dot(ray, i.axisX), dot(ray, axisY)) - float2(.18, -.15);
                float2 lobe = float2(dot(light, float2(.93, .37)), dot(light, float2(-.37, .93)));
                float sheen = exp(-dot(lobe * lobe, float2(16., 105.)));
                float glint = exp(-dot(lobe * lobe, float2(27., 1350.)));
                color += float3(1., .737910, .496933) * (sheen * .075 + glint * (.28 + .14 * _DrinkState.z));

                return float4(color, 1.);
            }
            ENDCG
        }
    }
}
