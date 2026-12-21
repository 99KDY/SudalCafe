Shader "SudalCafe/RoastHouse/Room Paint"
{
    Properties
    {
        _Color ("Base Color", Color) = (1,1,1,1)
        _MainTex ("Surface Pattern", 2D) = "white" {}
        [HDR] _Emission ("Glow", Color) = (0,0,0,1)
        _Spec ("Sun Highlight", Float) = 0
        _Gloss ("Highlight Tightness", Range(0, 1)) = .965
        _Metal ("Metal Mix", Range(0, 1)) = 0
        _Sheen ("Edge Sheen", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle(_FLOOR_LIGHT)] _FloorLight ("Floor Lighting", Float) = 0
        _InkClass ("Outline Class", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodynlightmap novertexlight
            #pragma multi_compile_fragment _ ROOM_SHADOW_LITE
            #pragma shader_feature_local_fragment _FLOOR_LIGHT
            #pragma multi_compile_fragment _ ROOM_HEIGHT_CUT
            #pragma multi_compile_fragment _ ROOM_SHADOW_GATHER
            #pragma target 4.5 ROOM_SHADOW_GATHER
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "RoomLight.cginc"

            sampler2D _MainTex;
            sampler2D _RoomFloorLight;
            float4 _RoomFloorBounds;
            float4 _MainTex_ST;
            float4 _Color;
            float4 _Emission;
            float _Spec;
            float _Gloss;
            float _Metal;
            float _Sheen;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);

                return o;
            }

            float4 frag(v2f i, float facing : VFACE) : SV_Target
            {
            #if defined(ROOM_HEIGHT_CUT)
                ClipAboveRoomCut(i.world.y);
            #endif

                float3 p = ToPaintSpace(i.world);
                float3 n = normalize(i.normal) * (facing > 0 ? 1 : -1);
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 albedo = _Color.rgb * tex2D(_MainTex, i.uv).rgb;
                float3 sunDir = _RoomSunDir.xyz;
                float3 sunColor = _RoomSunColor.rgb;
                float nl = dot(n, sunDir);
                float shadow = 0;

                UNITY_BRANCH
                if (nl > .015)
                {
                    shadow = RoomSunShadow(i.world, n, SHADOW_ATTENUATION(i));
                }

                float lit = smoothstep(.015, .11, nl) * smoothstep(.28, .72, shadow);
                float form = lerp(.72, 1, smoothstep(.06, .62, nl));

                float3 e;

            #if defined(_FLOOR_LIGHT)
                UNITY_BRANCH
                if (_RoomFloorBounds.z > 0 && abs(i.world.y) < .0001 && n.y > .9999)
                {
                    float2 uv = (i.world.xz - _RoomFloorBounds.xy) / _RoomFloorBounds.zw;
                    e = tex2Dlod(_RoomFloorLight, float4(uv, 0, 0)).rgb;
                }

                else
            #endif
                {
                    e = RoomIndirect(p, n);
                }
                float le = max(RoomLuma(e), 1e-4);
                float lg = log2(le) * 2;
                float lq = floor(lg) + smoothstep(.3, .7, frac(lg));
                e *= lerp(1, exp2((lq - lg) * .5), _RoomBand * .72);
                e *= lerp(lerp(float3(1, 1, 1), float3(.86, .85, 1.05), _RoomShadowCool), float3(1.03, 1, .95),
                          smoothstep(.06, .55, le));

                float3 s = sunColor * lit * form;
                float3 col = albedo * (e + s);
                float edge = lit * (1 - lit) * 4;
                col += albedo * albedo * sunColor * edge * .32;

                UNITY_BRANCH
                if (_Spec != 0)
                {
                    float3 h = normalize(sunDir + v);
                    float g = smoothstep(_Gloss - .012, _Gloss + .012, max(dot(n, h), 0));
                    float3 specColor = lerp(float3(1, .95, .86), albedo * 1.7 + .08, _Metal);
                    col += specColor * sunColor * g * lit * _Spec;
                }

                UNITY_BRANCH
                if (_Metal > 0 || _Sheen != 0)
                {
                    float3 env = RoomEnv(reflect(-v, n), p);

                    if (_Metal > 0)
                    {
                        float lv = max(RoomLuma(env), 1e-4);
                        float lvq = floor(lv * 4) / 4 + smoothstep(.35, .65, frac(lv * 4)) / 4;
                        float3 banded = env * lerp(1, lvq / lv, .6);
                        float3 metal = albedo * (banded * 1.15 + e * .35 + s * .55);
                        col = lerp(col, metal, _Metal);
                    }

                    float rim = 1 - saturate(dot(n, v));
                    float rimSquared = rim * rim;
                    col += env * (rimSquared * rimSquared * _Sheen);
                }

                col += albedo * (_RoomSkyColor.rgb * .55 + sunColor * .25) * RoomPoolShimmer(p, n);
                col += _Emission.rgb;

                return float4(col, 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]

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

        Pass
        {
            Name "RoomDepth"
            Tags { "LightMode"="RoomDepth" }
            Cull [_Cull]
            ColorMask 0
            ZWrite On

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoomLight.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float worldY : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.worldY = mul(unity_ObjectToWorld, vertex).y;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                ClipAboveRoomCut(i.worldY);

                return 0;
            }
            ENDCG
        }
    }
}
