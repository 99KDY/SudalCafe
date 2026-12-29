Shader "SudalCafe/RoastHouse/Window Glow"
{
    Properties
    {
        [HDR] _Top ("Upper Sky", Color) = (1,1,1,1)
        [HDR] _Bottom ("Lower Sky", Color) = (1,1,1,1)
        [HDR] _Hint ("Leaf Hint", Color) = (.5,.6,.3,1)
        _Power ("Brightness", Float) = 2.4
        _InkClass ("Outline Class", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest+49" }

        Pass
        {
            Cull Off
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            float4 _Top;
            float4 _Bottom;
            float4 _Hint;
            float _Power;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half reflection : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);

                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 view = normalize(UnityWorldSpaceViewDir(o.world));
                float angle = 1 - saturate(abs(dot(view, UnityObjectToWorldNormal(v.normal))));
                o.reflection = .06 + .65 * angle * angle * angle;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                ClipAboveRoomCut(i.world.y);

                float3 w = ToPaintSpace(i.world);
                float y = saturate((w.y - .8) / 2.8);
                float3 c = lerp(_Bottom.rgb, _Top.rgb, smoothstep(0, 1, y));
                float leaves = Noise(w.xz * 1.3 + w.y * .9) * .6 + Noise(w.xz * 3.1 - w.y * 2) * .4;
                float low = 1 - smoothstep(.15, .75, y);
                c = lerp(c, _Hint.rgb, smoothstep(.45, .8, leaves) * low * .28);

                float daylight = 1 - _RoomEvening;
                float opacity = lerp(1, i.reflection, _RoomEvening);
                float3 glass = lerp(_RoomEnvMid.rgb, _RoomSkyColor.rgb, y) * .36;
                float3 color = c * _Power * daylight * daylight + glass * i.reflection * _RoomEvening;

                return float4(color, opacity);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Off

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float worldY : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.worldY = mul(unity_ObjectToWorld, v.vertex).y;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (all(unity_LightShadowBias == 0)) ClipAboveRoomCut(i.worldY);

                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
