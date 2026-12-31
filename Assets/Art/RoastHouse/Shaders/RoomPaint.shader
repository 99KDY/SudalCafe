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
        Tags { "RenderType"="Opaque" "RoomCut"="Height" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]

            CGPROGRAM
            #pragma target 3.5
            #pragma use_dxc vulkan
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodynlightmap novertexlight
            #pragma skip_variants LIGHTPROBE_SH
        #if defined(SHADER_API_MOBILE)
            #pragma multi_compile_fragment _ ROOM_SHADOW_LITE
        #endif
            #pragma shader_feature_local_fragment _FLOOR_LIGHT
            #pragma multi_compile _ ROOM_HEIGHT_CUT
            #pragma multi_compile_fragment _ ROOM_SHADOW_GATHER
            #pragma target 4.5 ROOM_SHADOW_GATHER
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "RoomLight.cginc"

            sampler2D _MainTex;
            sampler2D _RoomFloorLight;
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
            #if defined(ROOM_CLIP_DISTANCE)
                float ceiling : SV_ClipDistance0;
            #endif
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
            #if defined(ROOM_CLIP_DISTANCE)
                o.ceiling = _RoomCut.y - o.world.y;
            #endif

                return o;
            }

            float3 PendantLight(float3 p, float3 n, float3 v, float4 lamp, float3 albedo)
            {
                float3 l = lamp.xyz * rsqrt(max(.001, lamp.w));
                float h = saturate(dot(reflect(-v, n), l));
                float highlight = .43 * smoothstep(.94, .996, h) + smoothstep(.992, .997, h);
                float shine = (.57 * _Spec + .038 + .43 * _Metal) * highlight * saturate(dot(n, l));
                float3 light = float3(1, .57, .25) * shine * (5 / (.55 + lamp.w));
                light += float3(.514, .295, .128) * albedo * exp2(-.315 * lamp.w);

                if (lamp.w < .108 && p.y > 2.3 && p.y < 2.93)
                {
                    float glow = (1 - smoothstep(.089, .108, lamp.w)) * smoothstep(.14, .63, -n.y);
                    light += float3(.77, .303, .087) * glow * smoothstep(0, .32, -v.y);
                }

                float2 local = p.xz - _RoomCenter;
                float2 gap = max(abs(local - float2(2.35, .16)) - float2(.39, 2.75), 0);
                float counter = exp2(-.952 * dot(gap, gap) - .693 * abs(p.y - .96));
                light += float3(.64, .414, .203) * counter * saturate(.72 + .34 * n.y - .15 * n.x) * (albedo + .01);

                if (local.x > 1.9 && local.x < 2.06 && p.y < .91)
                {
                    float strip = exp2(-7.5 * abs(p.y - .855)) * (1 - smoothstep(3.4, 3.68, abs(local.y - .15)));
                    light += (albedo + .014) * float3(1.25, .61, .202) * strip * saturate(-n.x);
                }

                return light;
            }

            float4 frag(v2f i, bool facing : SV_IsFrontFace) : SV_Target
            {
            #if defined(ROOM_HEIGHT_CUT) && !defined(ROOM_CLIP_DISTANCE) && !defined(_FLOOR_LIGHT)
                ClipAboveRoomCut(i.world.y);
            #endif

                float3 p = ToPaintSpace(i.world);
                float3 n = normalize(i.normal) * (facing ? 1 : -1);
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 albedo = _Color.rgb * tex2D(_MainTex, i.uv).rgb;
                float3 sunDir = _RoomSunDir.xyz;
                float sunlight = 1 - smoothstep(1, 2.3, p.y) * RoomCeilingWeight();
                float3 sunColor = _RoomSunColor.rgb * sunlight;
                float nl = dot(n, sunDir);
                float shadow = 0;

                UNITY_BRANCH
                if (nl > .015 && sunlight > 0)
                {
                    shadow = RoomSunShadow(i.world, n, SHADOW_ATTENUATION(i), i.pos.xy);
                }

            #if defined(_FLOOR_LIGHT) && defined(ROOM_HEIGHT_CUT)
                if (_FloorCapture > 0) return shadow;
            #endif

                float lit = smoothstep(.015, .11, nl) * smoothstep(.28, .72, shadow);
                float form = lerp(.72, 1, smoothstep(.06, .62, nl));

                float3 e;
                float4 lamp = 0;

            #if defined(_FLOOR_LIGHT)
                UNITY_BRANCH
                if (_RoomFloorBounds.z > 0 && abs(i.world.y) < .0001 && n.y > .9999)
                {
                    float2 uv = (i.world.xz - _RoomFloorBounds.xy) / _RoomFloorBounds.zw;
                    UNITY_BRANCH
                    if (_RoomEvening >= 1)
                    {
                        e = tex2Dlod(_RoomEveningFloor, float4(uv, 0, 0)).rgb;
                    }

                    else
                    {
                        e = tex2Dlod(_RoomFloorLight, float4(uv, 0, 0)).rgb;

                        UNITY_BRANCH
                        if (_RoomEvening > 0)
                        {
                            float3 night = tex2Dlod(_RoomEveningFloor, float4(uv, 0, 0)).rgb;
                            e = lerp(e, night, _RoomEvening);
                        }
                    }
                }

                else
            #endif
                {
                    e = RoomIndirect(p, n, lamp);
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
                UNITY_BRANCH
                if (_RoomEvening > 0 && lamp.w > 0)
                {
                    col += PendantLight(p, n, v, lamp, albedo) * _RoomEvening;
                }

                col += _Emission.rgb;
                col += _RoomEvening * smoothstep(1.1, 1.4, _Emission.g) * float3(4.3, 1.68, 0);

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
    }
}
